using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;

namespace Core.Algorithm.Models.PeakFind;

/// <summary>
/// 核密度平滑寻峰结果（Unbinned Gaussian KDE）
/// </summary>
public sealed class PeakFindResult
{
    /// <summary>
    /// 参与寻峰的原始样本个数
    /// </summary>
    public int SampleCount { get; init; }

    /// <summary>
    /// 实际使用的带宽, 单位语义由调用方解释
    /// </summary>
    public double Bandwidth { get; init; }

    /// <summary>
    /// 唯一最高峰的响应位置. 输入为空或最高峰并列时为 null.
    /// </summary>
    public double? PeakResponse { get; init; }

    /// <summary>
    /// 全部局部峰, 按密度从高到低.
    /// </summary>
    public IReadOnlyList<PeakItem> Peaks { get; init; } = [];

    /// <summary>
    /// 并列最高峰, 按位置排序.
    /// </summary>
    public IReadOnlyList<PeakItem> TopPeaks { get; init; } = [];

    /// <summary>
    /// 次高峰密度除以最高峰密度. 峰少于 2 个时为 null.
    /// </summary>
    public double? SecondToFirstRatio { get; init; }

    /// <summary>
    /// 最高峰与次高峰的位置差, 与输入响应同单位. 峰少于 2 个时为 null.
    /// </summary>
    public double? PeakSeparation { get; init; }

    public object ToHtmlAnonymous() => new
    {
        SampleCount,
        Bandwidth,
        PeakResponse,
        Peaks = new HtmlPlot2DLinesChart([(string.Empty, [.. Peaks.OrderBy(t => t.Position).Select(t => new Point(t.Position, t.Density))])], string.Empty),
        TopPeaks = new HtmlTable([.. TopPeaks.Select(t => t.ToHtmlAnonymous())]),
        SecondToFirstRatio,
        PeakSeparation
    };
}

/// <summary>
/// 一个平滑峰
/// </summary>
public sealed class PeakItem
{
    /// <summary>
    /// 峰位, 与输入响应同单位
    /// </summary>
    public double Position { get; init; }

    /// <summary>
    /// 峰密度
    /// </summary>
    public double Density { get; init; }

    public object ToHtmlAnonymous() => new
    {
        Position,
        Density
    };
}