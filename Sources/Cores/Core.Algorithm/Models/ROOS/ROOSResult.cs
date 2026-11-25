using Net.Utilities.Graphics.Primitives.Medias.Imaging;

namespace Core.Algorithm.Models.ROOS;

/// <summary>
/// ROOS 亮条边缘定位结果
/// </summary>
public sealed class ROOSResult
{
    /// <summary>
    /// 起点 Y 像素
    /// </summary>
    public double StartImageYPixel { get; init; }

    /// <summary>
    /// 终点 Y 像素
    /// </summary>
    public double EndImageYPixel { get; init; }

    /// <summary>
    /// 结果可视化图像
    /// </summary>
    public required BitmapImage DrawingImage { get; init; }

    public object ToHtmlAnonymous() => new
    {
        StartImageYPixel,
        EndImageYPixel
    };
}