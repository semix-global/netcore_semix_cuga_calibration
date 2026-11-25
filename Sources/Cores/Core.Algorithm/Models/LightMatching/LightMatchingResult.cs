using Net.Utilities.Models.Geometries;

namespace Core.Algorithm.Models.LightMatching;

/// <summary>
/// 亮点匹配结果（原生字段与 algocv_sharp.LightMatchResult 一一对应，不做二次过滤或排序）
/// <para>附带引擎按 SampleSize 完成的 patch 取样样本（<see cref="PatchSamples"/>）</para>
/// </summary>
public sealed class LightMatchingResult
{
    /// <summary>
    /// 均值采样框的默认边长, 必须为正奇数
    /// </summary>
    public const int DefaultSampleSize = 9;

    /// <summary>
    /// patch 边长（奇数，= 2 × patch_radius + 1）
    /// </summary>
    public int PatchSize { get; init; }

    /// <summary>
    /// patch 左上角坐标，按残差值降序；patch 中心（见 <see cref="ToPatchCenter"/>）即原生精定位的最亮点，均值取样以它为中心
    /// <para>坐标约定：X = 列号 Col，Y = 行号 Row（原生为 (row, col)，禁止写反）</para>
    /// </summary>
    public PointI[] Corners { get; init; } = [];

    /// <summary>
    /// 全图 NMS 后的亮点中心坐标，按残差值降序
    /// <para>坐标约定：X = 列号 Col，Y = 行号 Row（原生为 (row, col)，禁止写反）</para>
    /// </summary>
    public PointI[] Coarse { get; init; } = [];

    /// <summary>
    /// 与 corners 对齐的残差值
    /// </summary>
    public int[] Values { get; init; } = [];

    /// <summary>
    /// 每块统计
    /// </summary>
    public LightMatchingBlock[] Blocks { get; init; } = [];

    /// <summary>
    /// 过门限的候选像素总数
    /// </summary>
    public int NCandidates { get; init; }

    /// <summary>
    /// 全图 NMS 与支撑过滤后的亮点总数
    /// </summary>
    public int NSpots { get; init; }

    /// <summary>
    /// 精定位丢弃点数
    /// </summary>
    public int NDropped { get; init; }

    /// <summary>
    /// 本次均值采样框边长（与 <see cref="LightMatchingEngineParam.SampleSize"/> 同源, 必须为正奇数）
    /// </summary>
    public int SampleSize { get; init; } = DefaultSampleSize;

    /// <summary>
    /// 全部 patch 取样样本（含越界未取样项, 不重排, 索引与 <see cref="Corners"/> 对应）
    /// </summary>
    public IReadOnlyList<LightMatchingPatchSample> PatchSamples { get; init; } = [];

    /// <summary>
    /// 消费层投影：把 patch 左上角投影为整块 patch 矩形（X/Y 为左上角，右下角不含）
    /// </summary>
    public RectI ToPatchRect(PointI corner) => new(corner.X, corner.Y, PatchSize, PatchSize);

    /// <summary>
    /// 消费层投影：把 patch 左上角投影为 patch 中心（即精定位点）
    /// <para>使用整数除法 corner + PatchSize / 2，禁止使用 <see cref="RectI.Center"/>：
    /// 该方法对奇数边长按 AwayFromZero 取整会偏 1</para>
    /// </summary>
    public PointI ToPatchCenter(PointI corner) => ToPatchCenter(corner, PatchSize);

    /// <summary>
    /// 消费层投影：按给定 patch 边长把左上角投影为 patch 中心（供引擎在构造结果前取样使用）
    /// <para>使用整数除法 corner + patchSize / 2，与实例方法同一口径</para>
    /// </summary>
    /// <param name="corner">patch 左上角</param>
    /// <param name="patchSize">patch 边长</param>
    public static PointI ToPatchCenter(PointI corner, int patchSize) => new(corner.X + patchSize / 2, corner.Y + patchSize / 2);

    /// <summary>
    /// 消费层投影：以 patch 中心为中心的方形采样框，X/Y 为左上角，右下角不含
    /// </summary>
    /// <param name="corner">patch 左上角</param>
    /// <param name="size">采样边长，必须为正奇数</param>
    public RectI ToSampleRect(PointI corner, int size = DefaultSampleSize) => ToSampleRectAtCenter(ToPatchCenter(corner), size);

    /// <summary>
    /// 消费层投影：以给定中心点为中心的方形采样框，X/Y 为左上角，右下角不含
    /// </summary>
    /// <param name="center">采样框中心（patch 中心）</param>
    /// <param name="size">采样边长，必须为正奇数</param>
    public static RectI ToSampleRectAtCenter(PointI center, int size = DefaultSampleSize)
    {
        if (size <= 0 || size % 2 == 0) throw new ArgumentOutOfRangeException(nameof(size), size, "The sampling side length must be a positive odd number.");

        return new RectI(center.X - size / 2, center.Y - size / 2, size, size);
    }

    public object ToHtmlAnonymous() => new
    {
        PatchSize,
        CornerCount = Corners.Length,
        CoarseCount = Coarse.Length,
        ValueCount = Values.Length,
        BlockCount = Blocks.Length,
        NCandidates,
        NSpots,
        NDropped,
        SampleSize,
        PatchSampleCount = PatchSamples.Count
    };
}

/// <summary>
/// 单块统计（字段与 algocv_sharp.LightMatchBlock 一一对应）
/// </summary>
public sealed class LightMatchingBlock
{
    /// <summary>
    /// 块起始行
    /// </summary>
    public int Start { get; init; }

    /// <summary>
    /// 块结束行（不含）
    /// </summary>
    public int Stop { get; init; }

    /// <summary>
    /// 块起始列（含）
    /// </summary>
    public int ColStart { get; init; }

    /// <summary>
    /// 块结束列（不含）
    /// </summary>
    public int ColStop { get; init; }

    /// <summary>
    /// 残差均值
    /// </summary>
    public double Mean { get; init; }

    /// <summary>
    /// 残差标准差
    /// </summary>
    public double Std { get; init; }

    /// <summary>
    /// 门限 = mean + std_ratio * std
    /// </summary>
    public double Threshold { get; init; }

    /// <summary>
    /// 过门限的候选像素数
    /// </summary>
    public int Candidates { get; init; }

    /// <summary>
    /// 全图 NMS 与支撑过滤后落在该块的亮点数
    /// </summary>
    public int Spots { get; init; }

    /// <summary>
    /// 最终属于该块的 patch 数
    /// </summary>
    public int Patches { get; init; }

    /// <summary>
    /// 精定位丢弃点数
    /// </summary>
    public int Dropped { get; init; }
}

/// <summary>
/// LightMatching patch 取样结果
/// </summary>
public sealed class LightMatchingPatchSample
{
    /// <summary>
    /// patch 在 Corners 中的原始索引, 过滤失败 patch 时不重排
    /// </summary>
    public int Index { get; init; }

    /// <summary>
    /// patch 左上角（X = 列号, Y = 行号）
    /// </summary>
    public PointI Corner { get; init; }

    /// <summary>
    /// patch 中心（X = 列号, Y = 行号）
    /// </summary>
    public PointI Center { get; init; }

    /// <summary>
    /// 中心取样均值, 取样失败时为 0
    /// </summary>
    public double Mean { get; init; }

    /// <summary>
    /// 取样是否成功, 采样框越界时为 false
    /// </summary>
    public bool IsSampled { get; init; }
}