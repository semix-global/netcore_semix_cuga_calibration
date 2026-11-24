# DEV-265 StageMap 仿真与融合算法合并审查

## 1. 审查范围

| 项目 | 内容 |
| --- | --- |
| 被合并提交 | `19c42b856ee1d995a3bbbf309098f54d6c078913`(`feature/DEV-265-Stagemap` 顶端) |
| 目标提交 | `38ccc6262b64db684456e8c3c1d108131cbb5ac6`(`develop`, #264 合并点) |
| 关系 | merge-base 恰为 `38ccc62`, 属于 fast-forward, 无冲突风险 |
| 提交数 | 15 |
| 文件数 | 61, 新增 2041 行, 删除 1245 行 |
| 主要模块 | 仿真取图, StageMap 融合算法, 仿射误差判定, CIB 取图并行化, 傅里叶 DTO 清理, DVC 数据管理 |

## 2. 审查方法与已验证 / 未验证边界

已验证:

- 逐文件阅读全部 61 个文件的 diff, 包含 C#, XAML, Python, PowerShell, JSON, DVC.
- 全局检索 16 个被删除的傅里叶公共属性, 仓库内引用数为 0.
- 用 Python 3.13 + NumPy 2.5.5 加载 `closed_loop_calibration.py`, 构造合成数据实测 `process_first_measurement`, `fuse_stage_maps`, `finalize_correction_table` 的数值行为(见第 6 节).
- 检索 `Expand`, `IsInWaferMatrix`, `GetAffineThreshold`, `VerifyStageMap` 的完整调用链与对象归属.
- 检索 `IsDevelopment`, `CancelingAsync`, `IOCLifetimeEnum` 的注册与生命周期.

未验证:

- 未编译, 未运行 WPF 程序, 未做实机或 DVC 数据回放. 涉及 UI 布局与 Halcon 运行时的结论均标注为静态判断.
- 未连接 `10.10.11.201` 的 DVC 远端, 未核对数据完整性.

## 3. 开发功能清单

### 3.1 仿真数据管理(DVC)

- 废弃整机 `Simulator/B3.dvc`, `Simulator/B4.dvc` 和 `Simulator/.gitignore`, 改为按校准目录拆分为 10 个 `.dvc`, 每个目录配同级 `.gitignore`, 符合 `AGENTS.md` 新增约定.
- 新增 `Simulator/CREATE_OR_UPDATE_DVC_DATA_LINKS.ps1`, 按 `.dvc` 路径镜像建立 Junction, 删除旧 Junction 但不删数据.
- 新增 `Simulator/UPDATE_DVC_TRACKED_DATA.ps1`, 批量执行 `dvc add`.
- `.dvc/config` 与 `README.md` 的远端从 `192.168.60.201` 迁到 `10.10.11.201`, 并改用 `dvc add --to-remote --remote-jobs 12`.
- `appsettings.Development.json` 的 `SimulatorDirectory` 从 `..\Simulator` 改为 `.\Simulator`.
- `ApplicationCookie.SimulatorDirectoryInformation` 默认值从空串改为 `-\`, 与 `AGENTS.md` 约定一致.

### 3.2 StageMap 仿真取图

- 明场逐点读 `{simDir}/Y{y}_X{col}.jpg`, 暗场逐行读 `Y{y}_X{col}.raw`, 新增 `simulatorDirectory` 参数区分 `Scan`, `Repeat{n}`, `Verify`.
- 模板仿真: `Template/Index{n}.json` 提供 `FindBFMachinePosition`, `Index{n}.jpg/.raw` 提供模板图.
- 台面原点仿真: `BFMachinePosition.json`, `DFMachinePosition.json`.
- 晶圆参数仿真: `WaferMap.json` 覆盖 `WaferRadius`, `DiePitchWidth`, `DiePitchHeight`.
- 像素尺寸仿真: `PixelSize.json` 提供 `xPixelSize`, `yPixelSize`, 开发环境缺失校准数据时只记日志不阻断.
- 暗场取图改为 `Parallel.ForEachAsync` 并行读 RAW(Mock 与 WCF 实现同步改动).
- Mock 台面服务删除全部 `Thread.Sleep(100)`, 新增可切换的 `SimulatorBFMachinePosition` / `SimulatorDFMachinePosition`.

### 3.3 RTA 仿真

- 读取 `ProductivityInformations.json`, `PixelSize.json`, `StageMapConfigDTO.json`, `Forward.raw`, `Reverse.raw`.
- 关闭窗口时恢复默认: 清空仿真图, 台面原点, 产能信息.
- `IsDevelopment` 与 `SimulatorDirectoryInformation` 统一收敛到 `StageMapCommands`, 删除 RTA 视图模型自有的两份属性.

### 3.4 StageMap 算法

- `process_first_measurement` 返回值从 `ndarray` 改为 `(C0, affine)`, `affine = (rotation_deg, gantry_deg, (scale_x, scale_y))`, 共线时返回 NaN.
- `StageMap` 新增 `AlignmentErrorAngle`, `GantryErrorAngle`, `XScale`, `YScale`, 并纳入 `Clone`.
- `Expand` 签名从 `(bfStageMap, bfCircle, dfCircle)` 改为 `(bfStageMap, overlapThreshold, windowSize)`, 内部改为调用 Python `fuse_stage_maps`.
- 融合流程: 两侧按初扫仿射加回 `dEx/dY × Y` 斜率 → 以 BF 原生节点估计常量平移 → 双线性采样到目标网格 → 按行加权二次滚动拟合 → 输出覆盖 mask.
- 新增诊断元组 14 项(状态码, 计数, 阈值, 超限数, 均值, RMS, 最大向量, 最大位置, 对齐前统计, 平移量, 对齐方式, 配对点数, 斜率开关).
- 新增 `finalize_correction_table` 与 `_rolling_quadratic_row`, `_axis_interval`, `_normalize_map_grid`, `_sample_grid` 等支撑函数.
- 索引序列改用 `Generate.LinearRangeInt32`.

### 3.5 验证增强

- 验证判定从"仅最大残差 < 阈值"扩展为"最大残差 + gantry 误差 + X/Y 尺度误差"四项同时通过.
- 新增 `StageMapCommands.GetAffineThreshold`, 把角度换算为长度误差: `H × tan(gantry)`, `2R × |1 - scale|`.
- 6 个页面(Step3, Step7, Step8, Step9, Review, StagemapWindow)新增 4 个仿射只读框.
- 校准日志, 验证对话框, HTML 报告同步输出仿射值与阈值.

### 3.6 其他

- `DarkFieldImageDTO.GetImage` 由 `RAWImageFactoryV3` 改为 `RAWImageFactory`.
- 暗场原始图文件名加入 RAW 基名, 便于追溯.
- 傅里叶结果对象删除 16 个冗余属性, XML 注释补充单位与"绝对位置"语义.
- 扫描日志行号由 1-based 改为 0-based, 与仿真文件名对齐.
- `AGENTS.md` 新增"方法提取", "仿真", "Cursor 署名"等规则.

## 4. 问题清单

### P0 级(建议合并前修复)

**P0-1 开发环境的 Mock 算法引擎整段被注释**

`AlgorithmServiceProvider.cs` 用 `/* ... */` 注释掉 `IsDevelopment()` 分支, 开发环境强制注册真实 `HalconTemplateMatchEngine` 等实现. 后果: 无 Halcon 授权或运行时的开发机启动即失败; 且留下块注释死代码, 与 `// }` 混排, 极易在后续格式化中出错.

建议: 恢复分支, 若确实要临时用真实引擎, 用配置开关(`TemplateMatchSetting.AlgorithmEngineTypeEnum`)而不是注释.

**P0-2 仿真路径靠 Logger 的运行时泛型参数推导**

`StageMapCommands.GetSimulatorDirectoryPath()` 用 `Logger.GetType().GetGenericArguments()[0]` 取页面类型, 再按 `.ViewModels.` 切分拼路径. 它成立的唯一前提是"每个调用方都把 `StageMapCommands.Logger` 换成 `ILogger<自己的页面类型>`". 一旦某入口忘记赋值, 或 Logger 被替换为非泛型/NLog 包装, 路径立刻变成 `...\StageMapCommands\...` 或直接抛 `Simulator logger must be ILogger<T>.`.

建议: 显式传入 `nameof(ChuckStageMapViewModel)` 之类的目录段, 不要把日志对象的类型当业务标识.

**P0-3 RTA 工具窗口未初始化第一个仿真目录**

`RTAWindowViewModel.LoadedAsync` 没有设置 `StageMapCommands.SimulatorDirectoryInformation`, 而下拉框绑定的是它的默认值 `-\`. RTA 的 `Step2Async` 会拼出 `-\Common\Windows\Tools\Stage\RTAWindowViewModel\...`, 读取 `ProductivityInformations.json` 必然失败. `AGENTS.md` 明确要求"工具窗口...在加载时设成第一个目录", 此处遗漏.

另外 `StageMapCommands` 注册为 `Transient`, 而 `StageMapWindowViewModel`, `RTAWindowViewModel`, `ChuckStageMapViewModel` 都是 `Singleton`, 三者各持有一个独立实例. 所谓"统一到 StageMapCommands"实际是三个互不相通的副本, 在 A 窗口选目录不会影响 B 窗口.

**P0-4 gantry 误差判定把 rotation 计入了 gantry 角**

`GantryErrorAngle` 的定义是 `90° - (θ_y - θ_x)`, 本身包含 X 轴残余旋转. `GetAffineThreshold` 直接 `H × tan(GantryErrorAngle)`, 未扣除 `AlignmentErrorAngle`.

实测(合成数据, 见 6.1): 输入 rotation = 0.01°, 真实轴间偏差 0.02°, 输出 `GantryErrorAngle = 0.03°`, 换算误差偏大约 50%. 由于 gantry 缓存阈值通常在几十 µrad 量级, 这会让验证系统性偏严.

需要确认口径: 若判定目标是"机械 gantry 误差", 应改用 `tan(gantry - rotation)`; 若目标是"轴间非正交度", 则应在文档和 UI 上写明包含 rotation.

**P0-5 融合的常量平移无上限, 也无任何告警**

`fuse_stage_maps` 先用 BF 原生节点估计 `shift = mean(BF - DF)`, 把常量失配全部吸收, 再比较对齐后的残差. 实测: 给 BF 人为加 1.0 µm 常量偏移, 诊断仍返回 `status=0, exceed=0`, 只把 `shift=[1, 0]` 记在诊断第 11 项.

C# 侧只读 `diagnostic[0]`, `[3]`, `[7]`, 完全丢弃 `shift` 与 `before_alignment`. 结果: DF/BF 整体错位几个 µm 也能"验证通过", 用户看不到任何提示. 建议给 `|shift|` 设上限并写入日志与 UI.

### P1 级(合并前应确认或排期)

**P1-1 超阈值直接抛异常, 诊断信息浪费**

`Expand` 在 `statusCode == 1` 时抛 `InvalidOperationException`, 只带 `exceedCount` 和 `maxVector`. 异常被 `InvokeCalibrateAsync` 捕获, 用户只看到"Merge 步骤失败", 需要翻 HTML 日志. 14 项诊断里的超限位置 `max_position`, 对齐前统计, 平移量全部丢弃.

建议: 先写日志(含超限点坐标), 再抛; 或返回结果 + `IsVerified` 由页面判定.

**P1-2 无重叠(status = 2)被静默放过**

DF 与 BF 完全无交集时 `status=2`, C# 不做任何处理, 继续用可能全空或单侧的融合结果, 并标记 `IsCalibrated = true`. 建议至少记 error 日志并阻止进入建表.

**P1-3 OverlapThreshold 的语义与 UI 标签不符**

阈值约束的是"扣除常量平移后的形状残差", 不是 DF/BF 的绝对差异. UI 标签 `Overlap Threshold(um)` 会让用户以为是比较绝对偏差. 建议改标签或在说明中写明"对齐后".

**P1-4 WindowSize 允许输入偶数**

UI 只有 `Minimum=3`, `Increment=2`, 手输 4 会一路传到 Python 抛 `ValueError: window_size 必须为不小于 3 的奇数`, 表现为步骤失败加英文堆栈. 建议在模型或命令层校验并给出中文提示.

**P1-5 `finalize_correction_table` 是未使用的新代码**

约 200 行 Python 无任何 C# 调用, 仓库内也无 Python 测试. 实测可运行, 但属于未验证代码. 建议本次不合并, 或补齐调用方与测试后再进.

**P1-6 三处 WaferRadius 口径不一致**

阈值计算用 `ChuckGlobalScaleErrorCache.WaferRadius`, 扫描用 `ChuckStageMapCache.WaferRadius`, 建图用 `WaferMap.json` 覆盖后的值. 三者默认都是 150 mm, 但用户可能只改其中一处, 导致尺度误差阈值与实际扫描范围不匹配.

**P1-7 仿真值会写回持久化缓存**

`GenerateStageMapDocumentAsync` 把 `WaferMap.json` 的半径与 Die pitch 写入 `CacheItem`; RTA 把 `StageMapConfigDTO.json` 写入 `Cache.StageMapConfig`. 这些对象会被 `SaveCache` / `Save` 持久化, 开发环境的仿真值会落进数据库, 下次非仿真启动也沿用. 建议仿真值只放内存, 或标注来源并在退出时还原.

**P1-8 WCF 契约删除 16 个公共属性**

`CalibrationPupilSideChannelFlexibleAperture` 等删除 `CgFFBoxBeginPositionCh1/2`, `CgFFBoxRodWidthListCh1/2`, `CgFFBoxTurnXWidthCh3` 等 16 个属性, 属于跨进程 DTO 的破坏性变更. 仓库内引用已清零(已验证), 但需确认现场旧版本客户端/服务端不存在字段依赖.

**P1-9 两份算法调用指南被删除且无替代**

`closed_loop_calibration_调用指南.md`(528 行)与 `phase_optimizer调用指南.md`(143 行)被直接删除, 没有迁移到其他位置. docstring 虽然详细, 但缺少原指南中的调用示例与排错说明.

### P2 级(优化建议)

- XAML 中 6 处、每处 4 个只读 TextBox 完全重复, 建议抽一个 `StageMapAffineView` UserControl.
- `GetSimulatorDirectoryPath()` 在扫描内层循环逐点调用, 内部有反射, `Split`, `Aggregate`, 建议在进入扫描前算一次.
- Mock 删除全部 `Thread.Sleep`, 仿真时序与真机差异变大, 建议保留可配置延迟.
- `_compare_stage_map_overlap` 在无重叠分支复用同一个 `nan_pair` 实例, 调用方若修改会互相污染.
- `RAWImageFactoryV3` → `RAWImageFactory` 的显示行为变更无说明, 需确认 12/16 bit 显示一致.
- 扫描日志行号改为 0-based, 与真机 1-based 习惯不一致, 建议仅仿真路径使用 0-based.
- `CalibrationCIBServiceMockImpl` 并行度取 `ProcessorCount`, 大 RAW 图内存峰值会 ×N, 建议限 2-4.
- `CalibrationCIBServiceImpl` 在并行循环内重复 `Where` 过滤同一集合, 可预建字典(既有问题, 并行后更明显).
- `pyAddGantrySlope = true` 硬编码在 C#, 无注释说明; 初扫仿射为 NaN 时 Python 抛出的消息不友好.
- `StageMap.IsInWaferMatrix` 在融合结果中与 `IsMatchMatrix` 完全相同, 语义冗余.
- `ChuckStageMapViewModel` 只在取消时清空仿真图, 页面关闭未清空, 与 `AGENTS.md` 的"页面关闭或取消校准"不完全一致.
- `GetAffineThreshold` 返回 7 元组, 可读性差, 建议用 record.
- 验证对话框由硬编码多行字符串拼接, 新增 16 行后维护性差, 建议结构化输出.
- 新增 483 行 Python 与 `Expand` 均无自动化测试.
- 提交信息 `#265 优化`, `#265 优化ok`, `#265 数据全部上次ok` 信息量过低, 无法从历史理解改动.

## 5. 业务审查

### 5.1 校准流程影响

- Step9(Merge)新增两个可编辑参数, 若用户把 `OverlapThreshold` 调得过小, Merge 会直接失败, 但失败原因只在日志里. 建议在参数旁显示上次的 `shift` 与超限数.
- 验证判定新增仿射项后, 旧的 `ChuckStageMapDTO` 没有这四个字段, 反序列化得到默认 0. 若用户在旧缓存上直接查看 Review 页, 会看到 `XScale = 0`, 直到重跑验证. 显示层建议对 0 或 NaN 做占位处理.
- 共线 StageMap 会得到 NaN 仿射, 并随 `Save(Review)` 持久化. Newtonsoft 默认能写读 `"NaN"`, 但下游若做数值比较或格式化会异常. 建议存储前归一化.
- 工具窗口(`StageMapWindowViewModel`)只验证当前 `IsDark` 模式的一张图, 校准页验证 BF/DF 两张. 两处判定口径不同, 且写入不同缓存(`StageMapCache` vs `ChuckStageMapDTO`), 验证结论不共享.

### 5.2 仿真可用性

- 校准页: 目录下拉在欢迎页, `CalibratingAsync` 与 `ReviewingAsync` 才把页面值写入 `StageMapCommands`. `InitializeSimulator()` 在构造时执行, 若 `ApplicationCookie.SimulatorDirectoryInformations` 尚未填充, 页面值保持 `-\`, 需要用户手动选一次.
- 工具窗口: StageMapWindow 在 `LoadedAsync` 设第一个目录 ✓, RTA 未设 ✗(见 P0-3).
- 三份 `StageMapCommands` 实例互不相通, "统一"只是表面的.

### 5.3 数据与仓库

- 仿真数据总量约 274 GB: `DFStageMap` 208.8 GB, `ChuckStageMapViewModel` 52.5 GB, B3 RTA 12.4 GB, BF 0.6 GB. 新机器 `dvc pull` 成本极高, README 未提示.
- 两个 PowerShell 脚本用 `Get-Location` / `-Path .` 而非 `$PSScriptRoot`, 在不同工作目录运行会把数据建到不同位置且不报错.
- `CREATE_OR_UPDATE_DVC_DATA_LINKS.ps1` 会静默创建缺失的数据目录, 空目录会让校准报"文件不存在", 但用户不知道是自己没同步数据.
- `.dvc/config` 远端 IP 变更属于环境配置, 需确认新地址对所有开发者可达.

## 6. 算法审查(含实测)

### 6.1 仿射分解

构造: `θx = 0.01°`, `θy = 89.98°`(轴间偏差 0.02°), `sx = 1.000002`, `sy = 0.999997`.

实测输出: `(0.01, 0.03, (1.000002, 0.999997))`, 去仿射后残差 `2.6e-13`.

结论: rotation 与 scale 分解正确; `gantry` 等于 `90° - (θy - θx)`, 含 `θx`. `_first_scan_y_slope` 用 `scale_y × sin(gantry - rotation)` 还原真实交叉梯度, 数学正确, 说明作者知道这层耦合. 但阈值判定没有扣 rotation(见 P0-4).

### 6.2 融合对齐

构造: DF 网格 x ∈ [0, 4000], BF 网格 x ∈ [2000, 6000], 共同区域 2000-4000, BF 加 `[0.05, -0.03]` 常量偏移.

实测: `status=0, count=15, exceed=0, shift=[0.05, -0.03], alignment_code=2, 配对点=15`, 融合结果与基线偏差 ≤ 0.055 µm(滚动拟合端点效应).

结论: 常量平移估计与原生节点配对正确; 融合在双侧覆盖区取加权均值(旧实现是"重叠区优先 DF"), 属于行为变更, 需确认是否符合工艺预期.

### 6.3 超阈值判定

实测: BF 加 `[1.0, 0]`, 阈值 0.15 → `status=0, exceed=0`.

结论: 常量失配被平移吸收, 不触发超限; 只有去平移后的形状差异才会超限. 与 P0-5 / P1-3 对应.

### 6.4 无重叠

实测: `status=2, count=0, alignment_code=0`, 不抛异常. C# 静默继续(见 P1-2).

### 6.5 finalize_correction_table

5×5 网格可跑通, 输出形状与 mask 正确; `window_size=4` 与负阈值均正确抛 `ValueError`. 但无调用方(见 P1-5).

## 7. 合并建议

分支基于当前 `develop` 顶端, 可 fast-forward, 无冲突. 但从工程风险看, 建议先处理 P0-1 至 P0-5 再合并:

1. 恢复 `AlgorithmServiceProvider` 的 Mock 分支.
2. 把 `GetSimulatorDirectoryPath` 改成显式目录段参数.
3. 补 RTA 的默认仿真目录, 并明确 `StageMapCommands` 为 Transient 带来的实例分裂.
4. 确认 gantry 口径, 决定是否扣 rotation.
5. 给融合 `shift` 加告警.

P1 项中, `finalize_correction_table`(P1-5)与 16 个 DTO 属性删除(P1-8)建议单独提交或在 MR 描述中明确说明, 便于回溯.