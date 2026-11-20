"""StageMap 对外计算模块，覆盖两阶段校准、最终建表、插值和 DF/BF 融合。

首次测量使用 :func:`process_first_measurement` 生成去仿射后的测量误差表
``C0``；调用方按设备约定处理并下发 ``C0`` 后，在每次阶段2扫描后把截至当前
累计的二维残差和对应的期望位置以及逐扫描有效 mask 传给
:func:`process_stage2_residuals`。阶段2的 mask 必须由调用方显式提供。
阶段2的总扫描次数和外部停止上限也由调用方控制；本模块只按目标有效观测次数
判断是否还需要继续测量。

本模块内部的所有 map 都保持 Python 侧的测量误差/合并符号，不做整体取负；
设备下发所需的符号转换由调用方在下发边界处理。

本文件可单独分发，第三方依赖为 NumPy。公开函数显式接收本次所需的数组、
mask 和配置，输入按只读处理，结果由调用方持有。扫描历史、粗表及各模式的
初扫仿射记录由调用方按批次保存，再传入后续调用。最后一维统一按 X、Y 排列。
C# 通过 Python.NET 按位置调用。初扫和融合用固定顺序的数值元组交付仿射
参数和诊断，用 NumPy 数组交付表和 mask；返回内容不含 JSON 和字符串，
元素只含 NumPy 数组、布尔、整数和浮点数。返回项的个数和顺序固定。
"""

from __future__ import annotations

import warnings
from numbers import Real

import numpy as np


__all__ = (
    "process_first_measurement",
    "process_stage2_residuals",
    "combine_correction_tables",
    "finalize_correction_table",
    "interpolate_residual_table",
    "fuse_stage_maps",
)


def _prepare_boolean_mask(
    mask: np.ndarray | None,
    expected_shape: tuple[int, ...],
    name: str,
) -> np.ndarray:
    """校验并返回指定形状的布尔 mask；未传入时默认为全有效。"""
    if mask is None:
        return np.ones(expected_shape, dtype=bool)

    mask_array = np.asarray(mask)
    if mask_array.shape != expected_shape:
        raise ValueError(f"{name} 的形状必须为 {expected_shape}")
    if mask_array.dtype != np.bool_:
        raise TypeError(f"{name} 必须是布尔数组")
    return mask_array


def _describe_affine_axes(
    measured_axes: np.ndarray,
) -> tuple[float, float, tuple[float, float]]:
    """将变换后的 X、Y 轴方向分解成旋转、gantry 角和两轴尺度。"""
    x_axis, y_axis = measured_axes
    scale_x = float(np.hypot(*x_axis))
    scale_y = float(np.hypot(*y_axis))
    scale = (scale_x, scale_y)
    if scale_x == 0.0 or scale_y == 0.0:
        return float("nan"), float("nan"), scale

    rotation_deg = float(np.degrees(np.arctan2(x_axis[1], x_axis[0])))
    ux, uy = x_axis / scale_x
    vx, vy = y_axis / scale_y
    axis_dot = ux * vx + uy * vy
    axis_cross = ux * vy - uy * vx
    gantry_deg = float(np.degrees(np.arctan2(axis_dot, axis_cross)))
    return rotation_deg, gantry_deg, scale


def process_first_measurement(
    residual: np.ndarray,
    desired_positions: np.ndarray,
    mask: np.ndarray | None = None,
    fill_value: float = 0.0,
) -> tuple[np.ndarray, tuple[float, float, tuple[float, float]]]:
    """处理阶段1的首次测量，生成去仿射后的测量误差表 ``C0``。

    参数:
        residual: 第一次测量得到的二维误差场
            ``E = P_measured - P_desired``，形状为 ``(..., 2)``。最后一维的
            ``[..., 0]``、``[..., 1]`` 依次为 X、Y 残差，前置维度是测量网格。
        desired_positions: 网格点的期望二维坐标，形状为 ``(..., 2)``，必须
            与 ``residual`` 完全相同。最后一维的 ``[..., 0]``、``[..., 1]``
            依次为 X、Y 坐标。
        mask: 可选的单次扫描有效点掩码，形状为 ``residual.shape[:-1]``。
            ``True`` 表示该点参与阶段1拟合，``False`` 表示该点不参与计算；
            无效点在返回的测量误差表中使用 ``fill_value``。
        fill_value: 阶段1 mask=False 点的初始填充值，必须是有限标量，默认
            为 ``0.0``，表示该点暂时没有可用的测量误差值，后续由阶段2测量结果补偿。

    返回:
        ``(C0, affine)``。输入坐标和残差的单位均为 µm。
        处理后的测量误差表 ``C0`` 形状与 ``residual`` 相同。二维非共线网格
        按 ``C0 = E - A0`` 扣除完整 6 参数仿射场；单行等共线点集只分别
        扣除 X、Y 残差均值，不改变符号。mask=False 点使用 ``fill_value``。
        ``affine`` 是 ``(rotation_deg, gantry_deg, (scale_x, scale_y))``。
        忽略平移，以实测位置相对期望位置的线性变换 ``J = I + ∇E`` 定义：
        旋转为变换后的 X 轴方向角，逆时针为正；gantry 为 90° 减去变换后
        从 X 轴到 Y 轴的有向夹角，取结果的主值，正常轴向下锐角为正。
        scale 为 J 的两列长度（无量纲，1 表示无缩放）。共线时三项内的数值均为 NaN。
    """
    # 转为浮点数组，保证后续最小二乘及减法不会发生整数截断；不修改输入。
    values = np.asarray(residual, dtype=float)
    positions = np.asarray(desired_positions, dtype=float)

    # 阶段1没有扫描序号维，数组布局为 (网格维度..., 2)；最后一维的
    # [..., 0]、[..., 1] 分别是 X、Y 分量。
    if values.ndim < 2 or values.shape[-1] != 2:
        raise ValueError("residual 的形状必须为 (网格..., 2)")
    if any(size == 0 for size in values.shape[:-1]):
        raise ValueError("residual 的网格维不能为空")
    fill_value_array = np.asarray(fill_value, dtype=float)
    if fill_value_array.ndim != 0 or not np.isfinite(fill_value_array):
        raise ValueError("fill_value 必须是有限标量")
    fill_value_scalar = float(fill_value_array)
    if positions.shape != values.shape:
        raise ValueError("desired_positions 的形状必须与 residual 相同")
    if not np.all(np.isfinite(positions)):
        raise ValueError("desired_positions 只能包含有限数值")

    valid_mask = _prepare_boolean_mask(mask, values.shape[:-1], "mask")
    finite_values = np.all(np.isfinite(values), axis=-1)
    if mask is None:
        if not np.all(finite_values):
            raise ValueError("residual 只能包含有限数值")
    elif np.any(valid_mask & ~finite_values):
        raise ValueError("mask=True 的 residual 点只能包含有限数值")
    if not np.any(valid_mask):
        raise ValueError("mask 至少需要包含一个有效点")

    # [x, y, 1] 同时拟合 X、Y 残差，满秩时得到线性变换和平移共 6 个参数。
    flat_positions = positions.reshape(-1, 2)
    flat_values = values.reshape(-1, 2)
    flat_valid = valid_mask.reshape(-1)
    affine_design = np.column_stack(
        (flat_positions, np.ones(flat_positions.shape[0], dtype=float))
    )
    valid_affine_design = affine_design[flat_valid]

    if np.linalg.matrix_rank(affine_design) == 3:
        if np.linalg.matrix_rank(valid_affine_design) < 3:
            raise ValueError(
                "阶段1 mask 过滤后有效点不足以拟合完整二维仿射；"
                "至少需要 3 个不共线有效点"
            )
        affine_parameters, _, _, _ = np.linalg.lstsq(
            valid_affine_design, flat_values[flat_valid], rcond=None
        )
        affine_field = affine_design @ affine_parameters
        # 系数矩阵每行对应一个输入坐标轴，加入单位基向量得到实测轴方向。
        affine = _describe_affine_axes(affine_parameters[:2] + np.eye(2))
        residual_without_drift = np.zeros_like(flat_values, dtype=float)
        residual_without_drift[flat_valid] = (
            flat_values[flat_valid] - affine_field[flat_valid]
        )
    else:
        # 单行数据无法区分沿行线性趋势和真实 stage map 误差，因此仅去平移。
        intercept = np.mean(flat_values[flat_valid], axis=0)
        residual_without_drift = np.zeros_like(flat_values, dtype=float)
        residual_without_drift[flat_valid] = (
            flat_values[flat_valid] - intercept
        )
        unavailable = float("nan")
        affine = (unavailable, unavailable, (unavailable, unavailable))

    # 输出去仿射后的测量误差，不转换为与测量误差相反的修正方向。
    processed_residual = residual_without_drift.reshape(values.shape)
    if mask is not None:
        processed_residual[~valid_mask] = fill_value_scalar
    return processed_residual, affine


def interpolate_residual_table(
    residual_table: np.ndarray,
    desired_positions: np.ndarray,
    target_positions: np.ndarray,
    source_mask: np.ndarray | None = None,
    target_mask: np.ndarray | None = None,
) -> np.ndarray:
    """将规则二维残差源网格双线性插值/外插到另一组坐标网格。

    ``residual_table`` 和 ``desired_positions`` 共同定义源网格：前者给出
    每个源网格节点的 X/Y 残差，后者给出这些节点的期望 X/Y 坐标。函数不
    修改任何输入数组；输入会转为浮点数组后参与计算。

    参数:
        residual_table: 源残差表，形状为 ``(N_y, N_x, 2)``。最后一维的
            ``[..., 0]``、``[..., 1]`` 依次为 X、Y 残差。
        desired_positions: 源网格点的期望二维坐标，形状必须为
            ``(N_y, N_x, 2)``。最后一维的 ``[..., 0]``、``[..., 1]`` 依次
            为 X、Y 坐标；前两个维度对应源表节点。源坐标必须构成轴对齐的
            规则矩形网格：X 只能沿列方向变化，Y 只能沿行方向变化；每个
            方向允许使用非均匀间距，也允许坐标轴递减。
        target_positions: 需要查询的期望二维坐标网格，形状为
            ``(..., 2)``。最后一维的 ``[..., 0]``、``[..., 1]`` 依次为待
            查询点的 X、Y 坐标；其前置维度可以与源网格不同，也不要求本身是
            规则网格。
        source_mask: 可选的源网格有效点掩码，形状必须为
            ``(N_y, N_x)``。``True`` 表示该源节点可用于插值；``False``
            表示该节点无效。未传入时，函数根据 ``residual_table`` 每个节点
            的 X/Y 分量是否均为有限数值自动判断有效性，因此源表允许在无效
            节点包含 ``NaN``。
        target_mask: 可选的目标网格插值掩码，形状必须为
            ``target_positions.shape[:-1]``。``True`` 表示该目标点需要插值；
            ``False`` 表示不需要插值，返回数组中该点的 X/Y 两个分量都设为
            ``0.0``。未传入时所有目标点都需要插值。

    返回:
        形状与 ``target_positions`` 相同的插值残差表。对每个
        ``target_mask=True`` 的目标点，使用其所在源网格单元的四个角点做
        双线性插值。若角点无效，则用距离该角点最近且尚未使用的有效源点
        替代该角点的值，并保留原角点的双线性权重；发生这种补替时发出
        ``RuntimeWarning``。

        目标点落在源网格范围外时，使用最靠近的边界网格单元，并允许双线性
        坐标超出 ``[0, 1]``，因此会沿边界局部趋势外插，同时发出一次
        ``RuntimeWarning``。有效源节点少于 4 个时抛出 ``ValueError``。

    说明:
        源坐标必须是规则矩形网格；目标点可以是任意形状。角点补替只针对
        双线性权重非零的无效角点，并且优先保证同一个目标点使用的四个源点
        不重复。目标 mask 为 ``False`` 的点不会执行源点数量检查，也不会
        触发插值警告。
    """
    # 转为浮点数组，避免整数输入在插值计算中发生截断；不修改调用方数据。
    values = np.asarray(residual_table, dtype=float)
    positions = np.asarray(desired_positions, dtype=float)
    targets = np.asarray(target_positions, dtype=float)

    # 源表必须是“二维网格 + 最后一维两个残差分量”；目标点则可有任意数量
    # 的前置维度，只要求最后一维保存 [X, Y] 两个坐标分量。
    if values.ndim != 3 or values.shape[-1] != 2:
        raise ValueError("residual_table 的形状必须为 (网格行, 网格列, 2)")
    if any(size == 0 for size in values.shape[:-1]):
        raise ValueError("residual_table 的网格维不能为空")
    finite_source_values = np.all(np.isfinite(values), axis=-1)
    if source_mask is None:
        source_valid_mask = finite_source_values
    else:
        source_mask_array = np.asarray(source_mask)
        if source_mask_array.shape != values.shape[:-1]:
            raise ValueError(
                "source_mask 的形状必须与 residual_table 的网格形状相同"
            )
        if source_mask_array.dtype != np.bool_:
            raise TypeError("source_mask 必须是布尔数组")
        source_valid_mask = source_mask_array & finite_source_values
    if positions.shape != values.shape:
        raise ValueError("desired_positions 的形状必须与 residual_table 相同")
    if not np.all(np.isfinite(positions)):
        raise ValueError("desired_positions 只能包含有限数值")
    if targets.ndim < 1 or targets.shape[-1] != 2:
        raise ValueError("target_positions 的形状必须为 (..., 2)")
    if any(size == 0 for size in targets.shape[:-1]):
        raise ValueError("target_positions 的网格维不能为空")
    if not np.all(np.isfinite(targets)):
        raise ValueError("target_positions 只能包含有限数值")

    if target_mask is None:
        target_interpolation_mask = np.ones(targets.shape[:-1], dtype=bool)
    else:
        target_mask_array = np.asarray(target_mask)
        if target_mask_array.shape != targets.shape[:-1]:
            raise ValueError(
                "target_mask 的形状必须与 target_positions 的前置维度相同"
            )
        if target_mask_array.dtype != np.bool_:
            raise TypeError("target_mask 必须是布尔数组")
        target_interpolation_mask = target_mask_array

    # target_mask=False 的点不需要源点检查，也不执行任何插值，输出保持为 0。
    interpolated = np.zeros(targets.shape, dtype=float)
    flat_interpolated = interpolated.reshape(-1, 2)
    flat_target_mask = target_interpolation_mask.reshape(-1)
    active_target_indices = np.flatnonzero(flat_target_mask)
    if active_target_indices.size == 0:
        return interpolated

    # 源表可能按 [Y 行, X 列] 或 meshgrid(indexing="ij") 的 [X 行, Y 列]
    # 布局传入；统一转换为 grid_values[y, x]，不改变调用方数组。
    x_by_column = positions[0, :, 0]
    y_by_row = positions[:, 0, 1]
    canonical_layout = (
        np.allclose(
            positions[:, :, 0],
            x_by_column[None, :],
            rtol=1e-10,
            atol=1e-12,
        )
        and np.allclose(
            positions[:, :, 1],
            y_by_row[:, None],
            rtol=1e-10,
            atol=1e-12,
        )
    )
    x_by_row = positions[:, 0, 0]
    y_by_column = positions[0, :, 1]
    transposed_layout = (
        np.allclose(
            positions[:, :, 0],
            x_by_row[:, None],
            rtol=1e-10,
            atol=1e-12,
        )
        and np.allclose(
            positions[:, :, 1],
            y_by_column[None, :],
            rtol=1e-10,
            atol=1e-12,
        )
    )
    if canonical_layout:
        grid_values = values
        grid_positions = positions
        grid_valid_mask = source_valid_mask
        x_axis = x_by_column
        y_axis = y_by_row
    elif transposed_layout:
        grid_values = np.transpose(values, (1, 0, 2))
        grid_positions = np.transpose(positions, (1, 0, 2))
        grid_valid_mask = np.transpose(source_valid_mask, (1, 0))
        x_axis = x_by_row
        y_axis = y_by_column
    else:
        raise ValueError(
            "desired_positions 必须构成轴对齐的规则矩形源网格；"
            "X 只能沿一个网格轴变化，Y 只能沿另一个网格轴变化"
        )

    source_row_count, source_column_count = grid_values.shape[:-1]
    if source_row_count < 2 or source_column_count < 2:
        raise ValueError("双线性插值要求源网格至少包含 2 行和 2 列")

    # 双线性插值要求源坐标是轴对齐的矩形网格。先验证网格结构，再把
    # 递减坐标轴翻转为递增，便于使用 searchsorted 定位网格单元。
    x_differences = np.diff(x_axis)
    y_differences = np.diff(y_axis)
    if not (np.all(x_differences > 0) or np.all(x_differences < 0)):
        raise ValueError("desired_positions 的 X 轴坐标必须严格单调")
    if not (np.all(y_differences > 0) or np.all(y_differences < 0)):
        raise ValueError("desired_positions 的 Y 轴坐标必须严格单调")

    if x_differences[0] < 0:
        grid_values = grid_values[:, ::-1, :]
        grid_positions = grid_positions[:, ::-1, :]
        grid_valid_mask = grid_valid_mask[:, ::-1]
    if y_differences[0] < 0:
        grid_values = grid_values[::-1, :, :]
        grid_positions = grid_positions[::-1, :, :]
        grid_valid_mask = grid_valid_mask[::-1, :]

    x_axis = grid_positions[0, :, 0]
    y_axis = grid_positions[:, 0, 1]
    flat_positions = grid_positions.reshape(-1, 2)
    flat_values = grid_values.reshape(-1, 2)
    flat_source_valid = grid_valid_mask.reshape(-1)
    valid_flat_indices = np.flatnonzero(flat_source_valid)
    valid_source_count = valid_flat_indices.size
    if valid_source_count < 4:
        raise ValueError(
            "需要至少 4 个有效源点，"
            f"当前只有 {valid_source_count} 个"
        )

    flat_targets = targets.reshape(-1, 2)
    active_targets = flat_targets[active_target_indices]
    # 范围判断使用完整源网格的边界，而不是有效点的包围盒。这样某个边界
    # 节点失效时，仍能把目标点视为同一标定网格内的点，并对缺失角点补替。
    source_min = np.array([x_axis[0], y_axis[0]], dtype=float)
    source_max = np.array([x_axis[-1], y_axis[-1]], dtype=float)
    outside_source_range = np.any(
        (active_targets < source_min) | (active_targets > source_max), axis=1
    )
    if np.any(outside_source_range):
        warnings.warn(
            "target_positions 中至少有一个需要插值的点位于源网格范围外，"
            "将使用边界网格单元进行双线性外插。",
            RuntimeWarning,
            stacklevel=2,
        )

    # searchsorted 的 cell index 在范围外会落到两端之外；clip 到边界单元，
    # 但不裁剪归一化坐标 u/v，使边界单元可以真正外插。
    x_cell_indices = np.searchsorted(x_axis, active_targets[:, 0], side="right") - 1
    y_cell_indices = np.searchsorted(y_axis, active_targets[:, 1], side="right") - 1
    x_cell_indices = np.clip(x_cell_indices, 0, source_column_count - 2)
    y_cell_indices = np.clip(y_cell_indices, 0, source_row_count - 2)

    fallback_used = False
    for target_index, target, x_cell_index, y_cell_index in zip(
        active_target_indices,
        active_targets,
        x_cell_indices,
        y_cell_indices,
    ):
        x_cell_index = int(x_cell_index)
        y_cell_index = int(y_cell_index)
        x0 = x_axis[x_cell_index]
        x1 = x_axis[x_cell_index + 1]
        y0 = y_axis[y_cell_index]
        y1 = y_axis[y_cell_index + 1]
        u = (target[0] - x0) / (x1 - x0)
        v = (target[1] - y0) / (y1 - y0)

        # 角点顺序：左下、右下、左上、右上；数组行对应 Y，列对应 X。
        corner_rows = np.array(
            [y_cell_index, y_cell_index, y_cell_index + 1, y_cell_index + 1],
            dtype=int,
        )
        corner_columns = np.array(
            [x_cell_index, x_cell_index + 1, x_cell_index, x_cell_index + 1],
            dtype=int,
        )
        corner_flat_indices = (
            corner_rows * source_column_count + corner_columns
        )
        corner_values = flat_values[corner_flat_indices].copy()
        corner_valid = grid_valid_mask[corner_rows, corner_columns]
        corner_weights = np.array(
            [(1.0 - u) * (1.0 - v), u * (1.0 - v), (1.0 - u) * v, u * v],
            dtype=float,
        )

        # 角点有效时直接使用；无效角点只在其权重非零时补替。先把当前
        # 单元内的有效角点加入 used，保证替代点不与其他角点重复。
        used_source_indices = {
            int(index)
            for index in corner_flat_indices[corner_valid]
        }
        for corner_index, (is_valid, corner_weight) in enumerate(
            zip(corner_valid, corner_weights)
        ):
            if is_valid:
                continue
            if corner_weight == 0.0:
                corner_values[corner_index] = 0.0
                continue

            candidate_flat_indices = np.array(
                [
                    index
                    for index in valid_flat_indices
                    if int(index) not in used_source_indices
                ],
                dtype=int,
            )
            if candidate_flat_indices.size == 0:
                raise ValueError(
                    "无法为无效网格角点找到不重复的有效源点替代值"
                )
            candidate_distances = np.sum(
                (
                    flat_positions[candidate_flat_indices]
                    - grid_positions[
                        corner_rows[corner_index], corner_columns[corner_index]
                    ]
                )
                ** 2,
                axis=1,
            )
            nearest_order = np.lexsort(
                (candidate_flat_indices, candidate_distances)
            )
            replacement_index = int(candidate_flat_indices[nearest_order[0]])
            corner_values[corner_index] = flat_values[replacement_index]
            used_source_indices.add(replacement_index)
            fallback_used = True

        flat_interpolated[target_index] = np.sum(
            corner_values * corner_weights[:, None],
            axis=0,
        )

    if fallback_used:
        warnings.warn(
            "至少有一个双线性网格角点无效，已使用距离该角点最近的有效源点补替。",
            RuntimeWarning,
            stacklevel=2,
        )

    return interpolated


def process_stage2_residuals(
    residuals: np.ndarray,
    desired_positions: np.ndarray,
    target_valid_count: int = 7,
    masks: np.ndarray | None = None,
) -> tuple[bool, np.ndarray, np.ndarray]:
    """判断阶段2是否需要再次测量，并计算残余重复信号表。

    参数:
        residuals: 累计二维残差数组，形状为 ``(M, ..., 2)``。其中 ``M`` 是
            最前面的扫描序号维，最后一维的 ``[..., 0]``、``[..., 1]`` 依次为
            X、Y 残差，前置网格维度在每次扫描中必须相同。mask=False 的位置
            允许为 ``NaN`` 或其他非有限数值；mask=True 的位置必须是有限数值。
        desired_positions: 网格点的期望二维坐标，形状为 ``(..., 2)``，必须
            与单次残差的形状完全相同。最后一维的 ``[..., 0]``、``[..., 1]``
            依次为 X、Y 坐标。二维非共线网格执行完整仿射拟合；单行等共线
            点集只扣除 X、Y 分量均值。
        target_valid_count: 每个有效网格点需要达到的最少有效观测次数，记为
            ``N``。总扫描次数和是否在未达到 ``N`` 时强制停止由调用方控制。
        masks: 必须提供的逐扫描有效点掩码，形状必须为
            ``(M, ...)``，其中每个 ``masks[i]`` 与 ``residuals[i, ..., 0]``
            的网格形状相同。``masks[i, ...] == True`` 表示第 ``i`` 次扫描的
            该点可用；不同扫描可以有不同 mask。调用方传入累计历史时，
            ``masks`` 必须与 ``residuals`` 的扫描序号逐一对应。未提供时直接
            抛出错误，不再默认所有点有效。

    返回:
        ``(need_more_measurement, residual_table, stage2_valid_mask)``：

        - ``need_more_measurement`` 为 ``True`` 时，调用方应再次测量。
        - ``residual_table`` 始终是形状 ``(..., 2)`` 且有限的数组，取各点
          mask 有效观测去漂移后的算术均值。没有可用观测的点填为 ``0.0``；
          未达到 ``target_valid_count`` 的点也保留当前均值，是否接受该低
          有效次数结果由调用方决定。
        - ``stage2_valid_mask`` 形状为 ``(...,)``，表示对应点截至当前累计扫描
          是否至少有一次有效观测，可以作为 ``delta C`` 的来源。始终没有有效
           观测的点标记为 ``False``。未达到目标次数但已有可用结果的点仍标记
           为 ``True``。

    说明:
        对二维非共线网格，每次扫描只用该次 mask 有效的点拟合并扣除完整二维
        仿射漂移场（线性变换和平移共 6 个参数）；如果某次扫描的有效点不足
        以拟合完整二维仿射，则直接报错。对于整个输入本来就是单行等共线点
        集的情况，仍只分别扣除 X、Y 残差均值。各点的 ``delta C`` 是其 mask
        有效观测去漂移后的算术均值，不执行任何基于数值分布的时间维异常值
        剔除：匹配读数近似按像素量化时，MAD 类判据会把相邻档位的正常读数
        误判为异常，异常观测的识别完全由调用方的逐扫描 mask 负责。每个点
        的停止条件是其有效观测数达到 ``target_valid_count``；整体收敛只对
        至少有一次有效观测的点判定，始终无效的点（例如持续失配区）不阻塞
        收敛，其 ``delta C`` 为 ``0.0`` 并在 ``stage2_valid_mask`` 中标记为
        无效。调用方可以在外部扫描上限到达时接受当前结果，也可以继续采集。
    """
    # 统一转换为浮点数组：既允许调用方传入 list，也避免整数输入在减去
    # 仿射拟合结果时发生截断。这里只创建数组视图或副本，不修改调用方数据。
    values = np.asarray(residuals, dtype=float)
    positions = np.asarray(desired_positions, dtype=float)

    # 数据布局约定：
    #   values.shape    == (M, 网格维度..., 2)
    #   positions.shape == (网格维度..., 2)
    #   masks.shape     == (M, 网格维度...)
    # 其中 M 是扫描序号维；最后一维的 [..., 0]、[..., 1] 分别代表 X、Y。
    # 前置网格可以是一维点列，也可以是二维网格。
    if values.ndim < 3 or values.shape[-1] != 2:
        raise ValueError("residuals 的形状必须为 (扫描次数, 网格..., 2)")
    if values.shape[0] == 0 or any(size == 0 for size in values.shape[1:-1]):
        raise ValueError("residuals 的扫描维和网格维均不能为空")
    if positions.shape != values.shape[1:]:
        raise ValueError("desired_positions 的形状必须与单次残差的形状相同")
    if not np.all(np.isfinite(positions)):
        raise ValueError("desired_positions 只能包含有限数值")
    if isinstance(target_valid_count, (bool, np.bool_)) or not isinstance(
        target_valid_count, (int, np.integer)
    ):
        raise TypeError("target_valid_count 必须是整数")
    if target_valid_count < 1:
        raise ValueError("target_valid_count 必须是正整数")

    scan_count = values.shape[0]

    finite_values = np.all(np.isfinite(values), axis=-1)
    masks_shape = (scan_count,) + values.shape[1:-1]
    if masks is None:
        raise ValueError(
            "阶段2必须显式提供 masks；每次扫描都需要对应的有效点 mask"
        )
    scan_masks = _prepare_boolean_mask(masks, masks_shape, "masks")
    if np.any(scan_masks & ~finite_values):
        raise ValueError("masks=True 的 residuals 点只能包含有限数值")
    scan_valid = scan_masks & finite_values

    # 将任意形状的网格展平成点列，并构造仿射最小二乘的设计矩阵：
    #
    #     [rx]   [x  y  1] [a11  a21]
    #     [ry] = [x  y  1] [a12  a22]
    #                       [tx   ty ]
    #
    # 矩阵的两列输出同时拟合 X、Y 残差，共得到 6 个仿射参数。
    flat_positions = positions.reshape(-1, 2)
    affine_design = np.column_stack(
        (flat_positions, np.ones(flat_positions.shape[0], dtype=float))
    )
    # 满列秩表示网格至少包含三个不共线点，可以唯一拟合完整二维仿射。
    # 单行或其他共线点集会秩亏；此时不强行拟合沿行线性趋势，而只扣均值，
    # 避免把可能属于真实 stage map 的线性系统误差一并删除。
    use_full_affine = np.linalg.matrix_rank(affine_design) == 3

    # 对二维非共线网格，每次扫描都必须保留至少三个不共线有效点；这是
    # mask 造成的几何退化，按约定直接报错，而不把不同扫描混用不同的去漂移
    # 模型。整个输入若本来就是共线网格，则沿用原有的只扣均值模式。
    for scan_index, scan_valid_mask in enumerate(scan_valid):
        flat_scan_valid = scan_valid_mask.reshape(-1)
        valid_count = int(np.sum(flat_scan_valid))
        if valid_count == 0:
            raise ValueError(
                f"第 {scan_index} 次扫描没有有效点，无法进行阶段2去漂移"
            )
        if use_full_affine:
            valid_design = affine_design[flat_scan_valid]
            if np.linalg.matrix_rank(valid_design) < 3:
                raise ValueError(
                    f"第 {scan_index} 次扫描 mask 过滤后有效点不足以拟合完整二维仿射；"
                    "至少需要 3 个不共线有效点"
                )

    # 每次扫描独立使用自己的 mask 拟合仿射漂移 A_i(x)，计算 r_i(x)-A_i(x)。
    # 无效点不参与拟合，也不进入后续跨扫描统计；数值占位使用 0，是否参与
    # 统计完全由 scan_valid 控制。
    drift_removed = np.zeros(values.shape, dtype=float)
    for scan_index, scan in enumerate(values):
        flat_scan = scan.reshape(-1, 2)
        flat_scan_valid = scan_valid[scan_index].reshape(-1)
        flat_drift = drift_removed[scan_index].reshape(-1, 2)
        if use_full_affine:
            valid_design = affine_design[flat_scan_valid]
            affine_parameters, _, _, _ = np.linalg.lstsq(
                valid_design,
                flat_scan[flat_scan_valid],
                rcond=None,
            )
            affine_field = affine_design @ affine_parameters
            flat_drift[flat_scan_valid] = (
                flat_scan[flat_scan_valid] - affine_field[flat_scan_valid]
            )
        else:
            component_mean = np.mean(flat_scan[flat_scan_valid], axis=0)
            flat_drift[flat_scan_valid] = (
                flat_scan[flat_scan_valid] - component_mean
            )

    # delta C 取各点 mask 有效观测去漂移后的算术均值，沿最前面的扫描序号维
    # 统计。不执行任何基于数值分布的时间维异常值剔除：匹配读数近似按像素
    # 量化时，MAD 类判据会把相邻档位的正常读数误判为异常，异常观测的识别
    # 完全由调用方的逐扫描 mask 负责。np.divide 的 where 防止 0 个有效观测
    # 时触发除零；对应位置填 0，有效性由 stage2_valid_mask 表示。
    observation_count = np.sum(scan_valid, axis=0)
    observation_sum = np.sum(
        np.where(scan_valid[..., None], drift_removed, 0.0),
        axis=0,
    )
    residual_table = np.divide(
        observation_sum,
        observation_count[..., None],
        out=np.zeros(values.shape[1:], dtype=float),
        where=observation_count[..., None] > 0,
    )
    # 有效点定义：截至当前至少有一次有效观测。始终无效的点（例如持续失配
    # 区）没有可用的 delta C，数值保持为 0 并标记为无效。
    stage2_valid_mask = observation_count > 0

    # point_precision_reached 是“是否达到目标有效次数”的严格判定，用于决定
    # 是否还要继续扫描；stage2_valid_mask 只表示“是否存在可用于 delta C 的
    # 结果”。调用方负责累计扫描历史并在外部决定是否强制停止。
    point_precision_reached = observation_count >= target_valid_count
    # 整体收敛只对有效点集判定：始终无效的点无法通过增加扫描获得观测，
    # 不能阻塞整体收敛。
    precision_reached = bool(
        np.all(point_precision_reached[stage2_valid_mask])
    )

    if precision_reached:
        return False, residual_table, stage2_valid_mask
    # 外部程序决定何时达到扫描上限；本函数只报告仍有点未达到目标有效次数。
    return True, residual_table, stage2_valid_mask


def _remove_x_group_bias(
    correction_table: np.ndarray,
    valid_mask: np.ndarray,
    x_group_size: int,
) -> np.ndarray:
    """按 X 列序号 mod N 分组，把各组有效点的平均值统一到组平均值的均值。

    最后一个网格维视为 X 列方向；X/Y 两个分量分别独立修正。组平均值只
    使用 ``valid_mask=True`` 的点，修正也只作用于这些点；没有有效点的组
    不参与统计并发出 ``RuntimeWarning``。
    """
    grid_shape = correction_table.shape[:-1]
    x_count = grid_shape[-1]
    leading_count = 1
    for size in grid_shape[:-1]:
        leading_count *= size
    table = correction_table.reshape(leading_count, x_count, 2)
    valid_grid = valid_mask.reshape(leading_count, x_count)
    column_group = np.arange(x_count) % x_group_size

    group_means = np.zeros((x_group_size, 2))
    group_counts = np.zeros(x_group_size, dtype=np.int64)
    for group_index in range(x_group_size):
        columns = column_group == group_index
        selected = valid_grid[:, columns]
        group_counts[group_index] = int(np.sum(selected))
        if group_counts[group_index] > 0:
            group_means[group_index] = np.sum(
                table[:, columns, :] * selected[..., None], axis=(0, 1)
            ) / group_counts[group_index]

    nonempty_groups = group_counts > 0
    if not np.any(nonempty_groups):
        return correction_table
    if not np.all(nonempty_groups):
        warnings.warn(
            f"x_group_size={x_group_size}，但沿 X 方向有 "
            f"{int(np.sum(~nonempty_groups))} 个组没有任何有效点，"
            "这些组不参与本次平均值修正。",
            RuntimeWarning,
            stacklevel=3,
        )
    grand_mean = np.mean(group_means[nonempty_groups], axis=0)

    column_offsets = np.zeros((x_count, 2))
    for group_index in range(x_group_size):
        if nonempty_groups[group_index]:
            column_offsets[column_group == group_index] = (
                grand_mean - group_means[group_index]
            )
    corrected = table + np.where(
        valid_grid[..., None], column_offsets[None, :, :], 0.0
    )
    return corrected.reshape(correction_table.shape)


def combine_correction_tables(
    initial_correction: np.ndarray,
    residual_table: np.ndarray | None,
    stage1_mask: np.ndarray,
    stage2_valid_mask: np.ndarray | None = None,
    x_group_size: int = 1,
) -> tuple[np.ndarray, np.ndarray]:
    """合并阶段1初始表和阶段2残差表，并生成插值有效 mask。

    参数:
        initial_correction: Python 侧阶段2使用的完整初始 map ``C0``，形状为
            ``(..., 2)``。它应当已经通过
            :func:`process_first_measurement` 的 ``fill_value`` 填补无效点，
            因而所有分量都必须是有限数值。此处不要求、也不执行设备下发方向
            的整体取负；调用方在真正下发时按设备约定转换。
        residual_table: 阶段2输出的 ``delta C``，形状必须与
            ``initial_correction`` 相同。``process_stage2_residuals`` 即使某些
            点未达到目标有效观测次数时也会返回当前均值；调用方必须自行决定
            是否接受低于目标次数的结果。显式传入 ``None`` 仍会报错。无效点的
            数值通常为 ``0.0``，不能仅根据数值判断有效性。
        stage1_mask: 阶段1原始有效点 mask，形状为
            ``initial_correction.shape[:-1]``。``True`` 表示该点的 ``C0``
            来自有效的阶段1测量；``False`` 表示 ``C0`` 是填充值。
        stage2_valid_mask: 必须提供的阶段2结果有效点 mask，形状为
            ``initial_correction.shape[:-1]``。``True`` 表示该点的 ``delta C``
            来自至少一次 mask 有效的观测，可以参与合并；
            ``False`` 表示阶段2没有可用结果。目标有效观测次数未达标但已有
            结果的点仍可以为 ``True``；该 mask 是判断阶段2结果是否可合并的
            唯一依据。
        x_group_size: 沿 X 方向的分组数 N，默认 1 表示不分组、不做修正。
            大于 1 时，在合并完成后把最终表的最后一个网格维视为 X 列方向，
            列序号 mod N 相同的点为一组（共 N 组）；对 X/Y 两个分量分别
            计算各组有效点（``interpolation_mask=True``）的平均值，再以 N 个
            组平均值的等权平均值为目标，把每组有效点整体平移，使各组平均值
            都等于该目标值。用于扣除测量数据中沿 X 方向按 N 点周期出现的
            系统性组间偏差；无效点保持 ``0.0``，不参与统计。调用方需要保证
            列序号与数据的 X 分组相位一致，例如每行按 X 排序的点依次放入
            列 ``0, 1, 2, ...``。

    返回:
        ``(final_correction, interpolation_mask)``：

        - ``final_correction``：阶段2有效点使用
          ``C_final = C0 + delta C``；阶段2无效但阶段1有效的点保留
          ``C0``。阶段1和阶段2都无效的点置为 ``0.0``，并由
          ``interpolation_mask`` 标记为不可用。``x_group_size > 1`` 时，
          有效点在此基础上按组平移，使各组平均值等于组平均值的等权平均值；
          无效点仍为 ``0.0``。该结果仍保持 Python 侧 map 符号，设备下发时
          的符号转换由调用方处理。
        - ``interpolation_mask``：后续插值可使用的源点 mask，定义为
          ``stage1_mask | stage2_valid_mask``。阶段1和阶段2都无效的点在
          ``final_correction`` 中为 ``0.0``，不会参与后续插值。
    """
    initial_values = np.asarray(initial_correction, dtype=float)
    if initial_values.ndim < 2 or initial_values.shape[-1] != 2:
        raise ValueError(
            "initial_correction 的形状必须为 (网格..., 2)"
        )
    if any(size == 0 for size in initial_values.shape[:-1]):
        raise ValueError("initial_correction 的网格维不能为空")
    if not np.all(np.isfinite(initial_values)):
        raise ValueError(
            "initial_correction 必须是完整有限的 Python 侧 map"
        )
    if residual_table is None:
        raise ValueError("residual_table 不能为 None；阶段2尚未形成 delta C")
    if stage2_valid_mask is None:
        raise ValueError(
            "stage2_valid_mask 必须提供；不能根据 deltaC 的数值判断阶段2有效性"
        )

    delta_values = np.asarray(residual_table, dtype=float)
    if delta_values.shape != initial_values.shape:
        raise ValueError(
            "residual_table 的形状必须与 initial_correction 相同"
        )

    stage1_valid = _prepare_boolean_mask(
        stage1_mask,
        initial_values.shape[:-1],
        "stage1_mask",
    )
    stage2_valid = _prepare_boolean_mask(
        stage2_valid_mask,
        initial_values.shape[:-1],
        "stage2_valid_mask",
    )
    if isinstance(x_group_size, (bool, np.bool_)) or not isinstance(
        x_group_size, (int, np.integer)
    ):
        raise TypeError("x_group_size 必须是整数")
    if x_group_size < 1:
        raise ValueError("x_group_size 必须是正整数")
    delta_finite = np.all(np.isfinite(delta_values), axis=-1)
    if np.any(stage2_valid & ~delta_finite):
        raise ValueError(
            "stage2_valid_mask=True 的 residual_table 点必须包含有限数值"
        )

    final_correction = initial_values.copy()
    final_correction[stage2_valid] = (
        initial_values[stage2_valid] + delta_values[stage2_valid]
    )
    interpolation_mask = stage1_valid | stage2_valid
    final_correction[~interpolation_mask] = 0.0
    if x_group_size > 1:
        final_correction = _remove_x_group_bias(
            final_correction, interpolation_mask, int(x_group_size)
        )
    return final_correction, interpolation_mask


def _rolling_quadratic_row(
    x: np.ndarray,
    values: np.ndarray,
    valid: np.ndarray,
    window_starts: np.ndarray,
    width: int,
    sample_count: np.ndarray | None = None,
) -> np.ndarray:
    """在固定的列窗内用原始有效观测拟合两个分量，在当前列的物理 X 处求值。"""
    fitted = np.where(valid[:, None], values, 0.0)
    for column in np.flatnonzero(valid):
        start = window_starts[column]
        window = slice(start, start + width)
        selected = valid[window]
        dx = x[window][selected] - x[column]
        if np.unique(dx).size < 3 or dx.size == 3:
            # 欠定时保留原值；恰有三个不同位置时二次曲线精确通过原观测。
            continue
        dx /= np.max(np.abs(dx))
        design = np.column_stack((np.ones_like(dx), dx, dx**2))
        # 局部居中使评价位置为 0，并减少原值较大时的舍入误差。
        observations = values[window][selected] - values[column]
        if sample_count is not None:
            # 同一位置两种模式各有一个观测。用均值及次数加权等价于联合最小二乘。
            weights = np.sqrt(sample_count[window][selected, None])
            design = design * weights
            observations = observations * weights
        coefficients, _, rank, _ = np.linalg.lstsq(design, observations, rcond=None)
        if rank == 3:
            fitted[column] = values[column] + coefficients[0]
    return fitted


def finalize_correction_table(
    initial_correction: np.ndarray,
    residual_table: np.ndarray,
    stage1_mask: np.ndarray,
    stage2_valid_mask: np.ndarray,
    desired_positions: np.ndarray,
    x_group_size: int = 1,
    window_size: int = 11,
    residual_threshold_um: float = 0.15,
) -> tuple[np.ndarray, np.ndarray]:
    """合并、分组等化后，生成供最终插值使用的平滑源表和有效 mask。

    四个表及 mask 的含义见 combine_correction_tables。desired_positions 与
    初始表形状相同，提供实际物理 X/Y（µm），通常为 (Y行, X列, 2) 或其转置；
    单条 Y 行也可以是 (X列, 2)。输出保持输入布局及 Python 测量误差符号。

    每行在首末有效点之间按物理 X 排列，窗口按列计，内孔保留其列位。
    端部平移窗口，短行用整行。任一分量的首次拟合残差绝对值严格超过
    residual_threshold_um 即剔除整点。以留下的原始合并值在相同窗口
    重拟合一次。欠定窗口内仍有效的点保留其原值；无效点及剔点输出
    (0, 0)、mask=False，不参与后续插值。
    """
    if isinstance(window_size, (bool, np.bool_)) or not isinstance(
        window_size, (int, np.integer)
    ):
        raise TypeError("window_size 必须是整数")
    if window_size < 3 or window_size % 2 == 0:
        raise ValueError("window_size 必须为不小于 3 的奇数")
    if isinstance(residual_threshold_um, (bool, np.bool_)) or not isinstance(
        residual_threshold_um, (float, int, np.floating, np.integer)
    ):
        raise TypeError("residual_threshold_um 必须是数值")
    if not np.isfinite(residual_threshold_um) or residual_threshold_um < 0:
        raise ValueError("residual_threshold_um 必须为有限非负数")

    positions = np.asarray(desired_positions, dtype=float)
    if positions.shape != np.shape(initial_correction):
        raise ValueError("desired_positions 的形状必须与 initial_correction 相同")
    if positions.ndim not in (2, 3) or positions.shape[-1] != 2 or not positions.size:
        raise ValueError("desired_positions 必须是非空的二维物理网格或单行 X 网格")
    if not np.all(np.isfinite(positions)):
        raise ValueError("desired_positions 只能包含有限数值")

    y = np.atleast_2d(positions[..., 1])
    transposed = not np.allclose(y, y[:, :1], rtol=0, atol=1e-9)
    if transposed and (
        positions.ndim != 3 or not np.allclose(y, y[:1, :], rtol=0, atol=1e-9)
    ):
        raise ValueError("每一条 X 扫描行必须具有相同的物理 Y 坐标")

    def row_layout(array: np.ndarray) -> np.ndarray:
        return np.swapaxes(array, 0, 1) if transposed else array

    combined, source_mask = combine_correction_tables(
        row_layout(initial_correction),
        row_layout(residual_table),
        row_layout(stage1_mask),
        row_layout(stage2_valid_mask),
        x_group_size,
    )
    x_rows = np.atleast_2d(row_layout(positions)[..., 0])
    rows = combined.reshape(*x_rows.shape, 2)
    masks = source_mask.reshape(x_rows.shape)
    result = np.zeros_like(rows)
    result_mask = np.zeros_like(masks)
    for row in range(len(rows)):
        order = np.argsort(x_rows[row], kind="stable")
        x, values, valid = x_rows[row, order], rows[row, order], masks[row, order]
        columns = np.flatnonzero(valid)
        if not columns.size:
            continue
        left, right = columns[0], columns[-1]
        width = min(window_size, right - left + 1)
        starts = np.clip(np.arange(len(x)) - width // 2, left, right - width + 1)
        first_fit = _rolling_quadratic_row(x, values, valid, starts, width)
        keep = valid & np.all(np.abs(values - first_fit) <= residual_threshold_um, axis=1)
        smoothed = first_fit
        if not np.array_equal(keep, valid):
            smoothed = _rolling_quadratic_row(x, values, keep, starts, width)
        result[row, order] = smoothed
        result_mask[row, order] = keep
    return (
        row_layout(result.reshape(combined.shape)),
        row_layout(result_mask.reshape(source_mask.shape)),
    )


def _axis_interval(axis, query):
    """仅为格内部的坐标选相邻两点；精确命中节点时返回同一个下标两次。"""
    inside = (query >= axis[0]) & (query <= axis[-1])
    upper = np.minimum(np.searchsorted(axis, query), len(axis) - 1)
    lower = np.where(query == axis[upper], upper, np.maximum(upper - 1, 0))
    fraction = np.zeros_like(query)
    np.divide(query - axis[lower], axis[upper] - axis[lower], out=fraction,
              where=inside & (lower != upper))
    return lower, upper, fraction, inside


def _normalize_map_grid(values, positions, valid_mask):
    """校验轴对齐物理网格，返回升序 X 轴、升序 Y 轴和按 [Y,X] 排列的表、mask。"""
    values = np.asarray(values, dtype=float)
    positions = np.asarray(positions, dtype=float)
    valid = np.asarray(valid_mask)
    if values.ndim not in (2, 3) or values.shape[-1] != 2 or not values.size:
        raise ValueError("源表必须是非空的矩形网格或一条网格线，最后一维为 X/Y 位移")
    if positions.shape != values.shape or not np.all(np.isfinite(positions)):
        raise ValueError("源坐标必须与位移表同形且为有限值")
    if valid.shape != values.shape[:-1] or valid.dtype != np.bool_:
        raise ValueError("源 mask 必须是与源网格同形的布尔数组")
    if values.ndim == 2:
        values, positions, valid = values[None, ...], positions[None, ...], valid[None, ...]

    x, y = positions[..., 0], positions[..., 1]
    if not (np.allclose(x, x[:1, :], rtol=0, atol=1e-9)
            and np.allclose(y, y[:, :1], rtol=0, atol=1e-9)):
        if not (np.allclose(x, x[:, :1], rtol=0, atol=1e-9)
                and np.allclose(y, y[:1, :], rtol=0, atol=1e-9)):
            raise ValueError("源坐标必须构成轴对齐的矩形网格")
        x, y, values, valid = x.T, y.T, values.swapaxes(0, 1), valid.T
    x_axis, y_axis = x[0, :], y[:, 0]
    if x_axis[-1] < x_axis[0]:
        x_axis, values, valid = x_axis[::-1], values[:, ::-1], valid[:, ::-1]
    if y_axis[-1] < y_axis[0]:
        y_axis, values, valid = y_axis[::-1], values[::-1], valid[::-1]
    if np.any(np.diff(x_axis) <= 0) or np.any(np.diff(y_axis) <= 0):
        raise ValueError("两个物理坐标轴均应严格单调")
    return x_axis, y_axis, values, valid & np.isfinite(values).all(axis=-1)


def _sample_grid(x_axis_um, y_axis_um, normalized_values, normalized_mask, target_positions):
    """在已由 _normalize_map_grid 校验的网格采样，用实际非零权重判断有效域。"""
    targets = np.asarray(target_positions, dtype=float)
    if targets.ndim < 1 or targets.shape[-1] != 2 or not np.all(np.isfinite(targets)):
        raise ValueError("目标坐标必须为有限的 (..., 2) 数组")
    values, valid = normalized_values, normalized_mask
    queries = targets.reshape(-1, 2)
    x0, x1, wx, inside_x = _axis_interval(x_axis_um, queries[:, 0])
    y0, y1, wy, inside_y = _axis_interval(y_axis_um, queries[:, 1])
    supported = (
        inside_x & inside_y & valid[y0, x0] & valid[y0, x1] & valid[y1, x0] & valid[y1, x1]
    )
    # 只在有支撑的位置计算，避开无效源值参与 0 × NaN。
    x0, x1, y0, y1 = (indices[supported] for indices in (x0, x1, y0, y1))
    wx, wy = wx[supported, None], wy[supported, None]
    lower = (1 - wx) * values[y0, x0] + wx * values[y0, x1]
    upper = (1 - wx) * values[y1, x0] + wx * values[y1, x1]
    sampled = np.zeros_like(queries)
    sampled[supported] = (1 - wy) * lower + wy * upper
    return sampled.reshape(targets.shape), supported.reshape(targets.shape[:-1])


def _compare_stage_map_overlap(
    df_sampled, bf_sampled, overlap_mask, positions, threshold_um
) -> tuple[int, int, float, int, np.ndarray, np.ndarray, float, float, np.ndarray]:
    """比较诊断网格共同支持点上的 DF−BF。任一点的二维模严格超阈值即告警。

    统计量按实际参与的诊断节点等权，均值保留符号。返回固定顺序的
    9 元素数值元组 ``(status_code, count, threshold_um, exceed_count,
    mean_xy_um, rms_xy_um, rms_vector_um, max_vector_um, max_position_um)``：
    ``status_code`` 为 0=ok、1=exceeded、2=no_overlap。无共同节点时
    ``status_code=2``、统计量为空值（向量统计为全 ``NaN`` 的 ``(2,)``
    数组，标量统计为 ``NaN``）。重叠告警由调用方读取 ``status_code``
    后展示。
    """
    if isinstance(threshold_um, (bool, np.bool_)) or not isinstance(
        threshold_um, (int, float, np.integer, np.floating)
    ) or not np.isfinite(threshold_um) or threshold_um < 0:
        raise ValueError("重叠差异阈值必须是有限非负数（µm）")
    df = np.asarray(df_sampled, dtype=float)
    bf = np.asarray(bf_sampled, dtype=float)
    coords = np.asarray(positions, dtype=float)
    mask = np.asarray(overlap_mask)
    if df.shape != bf.shape or df.shape != coords.shape or df.ndim < 1 or df.shape[-1] != 2:
        raise ValueError("DF、BF 和坐标必须是相同形状的 (..., 2) 数组")
    if mask.shape != df.shape[:-1] or mask.dtype != np.bool_:
        raise ValueError("重叠 mask 必须是与目标网格同形的布尔数组")
    if not all(np.isfinite(array[mask]).all() for array in (df, bf, coords)):
        raise ValueError("重叠区内的源值和坐标必须有限")

    nan_pair = np.full(2, np.nan, dtype=float)
    count = int(mask.sum())
    if count == 0:
        return (2, 0, float(threshold_um), 0, nan_pair, nan_pair.copy(),
                float("nan"), float("nan"), nan_pair.copy())
    difference = df[mask] - bf[mask]
    magnitude = np.hypot(difference[:, 0], difference[:, 1])
    largest = int(magnitude.argmax())
    exceed_count = int(np.count_nonzero(magnitude > threshold_um))
    return (
        1 if exceed_count else 0,
        count,
        float(threshold_um),
        exceed_count,
        np.asarray(difference.mean(axis=0), dtype=float),
        np.asarray(np.sqrt(np.mean(difference**2, axis=0)), dtype=float),
        float(np.sqrt(np.mean(magnitude**2))),
        float(magnitude[largest]),
        np.asarray(coords[mask][largest], dtype=float),
    )


def _saved_affine_y_slope(affine, mode):
    """读取旧版初扫记录中保存的 X 位移对 Y 的梯度。"""
    is_affine_2d, _, _, saved_gradient = affine
    if not isinstance(is_affine_2d, (bool, np.bool_)):
        raise ValueError(f"{mode} 初扫仿射参数的 is_affine_2d 必须是布尔值")
    if not is_affine_2d:
        raise ValueError(f"加回 gantry 斜率需要 {mode} 初扫的二维仿射参数")
    invalid_gradient = "gradient_um_per_100mm 必须为有效的 2×2 梯度矩阵"
    try:
        # 复数转换为实数会丢弃虚部，先检查原类型。
        gradient = None if np.iscomplexobj(saved_gradient) else np.asarray(saved_gradient, dtype=float)
    except (TypeError, ValueError) as error:
        raise ValueError(invalid_gradient) from error
    if gradient is None or gradient.shape != (2, 2) or not np.isfinite(gradient).all():
        raise ValueError(invalid_gradient)
    return gradient[0, 1] / 100_000


def _first_scan_y_slope(affine, mode):
    if affine is None:
        raise ValueError(f"开启 gantry 斜率时必须提供 {mode} 初扫二维仿射参数")
    if isinstance(affine, (tuple, list)) and len(affine) == 4:
        return _saved_affine_y_slope(affine, mode)
    if not isinstance(affine, (tuple, list)) or len(affine) != 3:
        raise ValueError(f"{mode} 初扫仿射参数必须是三元素元组")
    rotation_deg, gantry_deg, scale = affine
    invalid_parameters = f"{mode} 初扫旋转、gantry 和 X/Y scale 必须为有效的数值"
    if not isinstance(scale, (tuple, list)) or len(scale) != 2:
        raise ValueError(invalid_parameters)
    parameters = (rotation_deg, gantry_deg, *scale)
    if any(not isinstance(value, Real) or isinstance(value, bool) for value in parameters):
        raise ValueError(invalid_parameters)
    try:
        rotation_deg, gantry_deg, scale_x, scale_y = map(float, parameters)
    except OverflowError as error:
        raise ValueError(invalid_parameters) from error
    if (
        not np.isfinite((rotation_deg, gantry_deg, scale_x, scale_y)).all()
        or min(scale_x, scale_y) <= 0.0
    ):
        raise ValueError(invalid_parameters)
    # 恢复原 X 位移对 Y 的交叉梯度 Jxy，保留其中的旋转贡献。
    return scale_y * np.sin(np.deg2rad(gantry_deg) - np.deg2rad(rotation_deg))


def _fusion_source(values, positions, mask, affine, add_slope, mode):
    x, y, values, valid = _normalize_map_grid(values, positions, mask)
    if add_slope:
        slope = _first_scan_y_slope(affine, mode)
        values = values.copy()
        values[..., 0] += slope * y[:, None]
    return x, y, values, valid


def fuse_stage_maps(
    df_map, df_positions, df_mask, bf_map, bf_positions, bf_mask, target_positions,
    overlap_threshold_um: float, window_size: int = 11, add_gantry_slope: bool = False,
    df_affine: tuple | list | None = None, bf_affine: tuple | list | None = None,
) -> tuple[np.ndarray, np.ndarray, tuple]:
    """将已完成单模式筛点的 DF、BF 源表融合到调用方指定的物理矩形网格（µm）。

    可选地在每张表的 X 位移加回自身初扫的 ``dEx/dY × Y``，然后以 BF
    为参考对 DF 作常量平移。输入表应使用相同的 Stage 物理坐标、测量符号。
    开启斜率时按 DF、BF 顺序传回各自的 ``(rotation_deg, gantry_deg,
    (scale_x, scale_y))``，两级元组均可使用等长 list，四个数值必须有限
    且尺度必须为正；关闭时可为 ``None``。斜率由
    ``scale_y × sin(radians(gantry_deg - rotation_deg))`` 还原，Y 使用绝对
    Stage 坐标。已保存的旧版四元素仿射记录也可传入，直接读取其原有梯度。
    返回 ``(融合表, 实际覆盖 mask, 诊断)``，
    其中诊断是 14 元素
    固定顺序数值元组
    ``(status_code, count, threshold_um, exceed_count, mean_xy_um,
    rms_xy_um, rms_vector_um, max_vector_um, max_position_um,
    before_alignment, df_shift_um, alignment_code, alignment_count,
    add_gantry_slope)``：

    - 前 9 个元素是滚动拟合前、对齐后的同位置差统计，布局与
      ``before_alignment`` 相同：``status_code`` 为 0=ok、1=exceeded、
      2=no_overlap；``count``、``exceed_count`` 为整数；
      ``mean_xy_um``、``rms_xy_um``、``max_position_um`` 为形状 ``(2,)``
      的浮点数组；``rms_vector_um``、``max_vector_um`` 为浮点数。对齐后
      任一共同支持节点的二维差严格超过 ``overlap_threshold_um`` 时
      ``status_code=1``，无共同点时 ``status_code=2``；``count=0`` 时
      统计量为空值（向量统计为全 ``NaN`` 的 ``(2,)`` 数组，标量统计为
      ``NaN``）。
    - ``before_alignment`` 是对齐前同位置差统计的 9 元素元组，布局同上。
    - ``df_shift_um`` 是形状 ``(2,)`` 的浮点数组，为实际施加于 DF 的
      常量平移；无配对点时为 ``(0, 0)``。
    - ``alignment_code`` 为 0=none（无共同支持点）、1=common_grid（回退
      共同网格点）、2=bf_nodes（BF 原生节点配对，首选口径）。
    - ``alignment_count`` 为参与平移估计的配对点数；``add_gantry_slope``
      为布尔。

    诊断记录包括滚动拟合前的同位置差、平移量和超限位置，供调用方显示告警。
    """
    if not isinstance(add_gantry_slope, (bool, np.bool_)):
        raise TypeError("add_gantry_slope 必须是布尔值")
    if isinstance(window_size, (bool, np.bool_)) or not isinstance(window_size, (int, np.integer)):
        raise TypeError("window_size 必须是整数")
    if window_size < 3 or window_size % 2 == 0:
        raise ValueError("window_size 必须为不小于 3 的奇数")
    targets = np.asarray(target_positions, dtype=float)
    if (targets.ndim not in (2, 3) or targets.shape[-1] != 2 or not targets.size
            or not np.isfinite(targets).all()):
        raise ValueError("target_positions 必须是有限的矩形物理网格")
    tx, xi = np.unique(targets[..., 0].ravel(), return_inverse=True)
    ty, yi = np.unique(targets[..., 1].ravel(), return_inverse=True)
    if len(tx) * len(ty) != len(xi) or np.unique(yi * len(tx) + xi).size != len(xi):
        raise ValueError("目标坐标应完整覆盖一个矩形物理网格，每个位置恰出现一次")

    df = _fusion_source(df_map, df_positions, df_mask, df_affine, add_gantry_slope, "DF")
    bf = _fusion_source(bf_map, bf_positions, bf_mask, bf_affine, add_gantry_slope, "BF")
    # 在两表相交范围内采用双方所有网格线。输出网格裁剪或过粗时也能检查重叠。
    common_axes = []
    for axis_df, axis_bf in zip(df[:2], bf[:2]):
        axis = np.union1d(axis_df, axis_bf)
        lower, upper = max(axis_df[0], axis_bf[0]), min(axis_df[-1], axis_bf[-1])
        common_axes.append(axis[(axis >= lower) & (axis <= upper)])
    diagnostic_grid = np.stack(np.meshgrid(*common_axes), axis=-1)
    dv, md = _sample_grid(*df, diagnostic_grid)
    bv, mb = _sample_grid(*bf, diagnostic_grid)
    shared = md & mb
    before = _compare_stage_map_overlap(dv, bv, shared, diagnostic_grid, overlap_threshold_um)

    # 优先使用 BF 原生有效节点配对，每点等权，与历史配准口径相同。
    native_bf = np.isin(diagnostic_grid[..., 0], bf[0]) & np.isin(diagnostic_grid[..., 1], bf[1])
    pairs = shared & native_bf
    alignment_code = 2
    if not pairs.any():
        pairs = shared
        alignment_code = 1 if shared.any() else 0
    shift = np.zeros(2)
    if pairs.any():
        shift = (bv[pairs] - dv[pairs]).mean(axis=0)
    after = _compare_stage_map_overlap(dv + shift, bv, shared, diagnostic_grid, overlap_threshold_um)
    diagnostic = (
        *after,
        before,
        np.asarray(shift, dtype=float),
        alignment_code,
        int(pairs.sum()),
        bool(add_gantry_slope),
    )

    grid = np.stack(np.meshgrid(tx, ty), axis=-1)
    df_values, df_valid = _sample_grid(*df, grid)
    bf_values, bf_valid = _sample_grid(*bf, grid)
    df_values[df_valid] += shift
    count = df_valid.astype(int) + bf_valid
    valid = count > 0
    mean = (df_values + bf_values) / np.maximum(count[..., None], 1)
    fused = mean.copy()
    # 目标网格可能跳过整个源表孔洞。沿每条目标行，实际覆盖状态只会在
    # 源列边界改变，探测每个开区间即可判断两目标列之间是否有连续支撑。
    knots = np.unique(np.concatenate((tx, df[0], bf[0])))
    knots = knots[(knots >= tx[0]) & (knots <= tx[-1])]
    midpoints = knots[:-1] + np.diff(knots) / 2
    probes = np.stack(np.meshgrid(midpoints, ty), axis=-1)
    _, df_support = _sample_grid(*df, probes)
    _, bf_support = _sample_grid(*bf, probes)
    gaps = np.cumsum(~(df_support | bf_support), axis=1)
    gaps = np.pad(gaps, ((0, 0), (1, 0)))
    connected_edges = np.diff(gaps[:, np.searchsorted(knots, tx)], axis=1) == 0
    for row in range(len(ty)):
        connected = connected_edges[row] & valid[row, :-1] & valid[row, 1:]
        starts = np.flatnonzero(valid[row] & np.r_[True, ~connected])
        ends = np.flatnonzero(valid[row] & np.r_[~connected, True]) + 1
        for start, stop in zip(starts, ends):
            length = stop - start
            width = min(window_size, length)
            windows = np.clip(np.arange(length) - width // 2, 0, length - width)
            span = slice(start, stop)
            fused[row, span] = _rolling_quadratic_row(
                tx[span], mean[row, span], valid[row, span], windows, width, count[row, span]
            )
    return (
        fused[yi, xi].reshape(targets.shape),
        valid[yi, xi].reshape(targets.shape[:-1]),
        diagnostic,
    )
