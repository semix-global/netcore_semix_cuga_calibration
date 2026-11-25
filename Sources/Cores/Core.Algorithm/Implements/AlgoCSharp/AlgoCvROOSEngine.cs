using algocv_sharp;
using Core.Algorithm.Helper;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.ROOS;
using Core.Algorithm.Models;
using Core.Algorithm.Models.ROOS;
using Core.Models.Models.Common.DarkField;
using Microsoft.Extensions.Logging;
using Net.Utilities.Calibration;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;

namespace Core.Algorithm.Implements.AlgoCSharp;

/// <summary>
/// AlgoCSharp ROOS 亮条边缘定位引擎（底库 RossEngine, 命名有误, 实际对应 ROOS）
/// </summary>
public sealed class AlgoCvROOSEngine(ILogger<AlgoCvROOSEngine> logger) : IROOSEngine
{
    /// <summary>
    /// AlgoCSharp 引擎（ROOS 亮条）: raw 底座为 V3 竖图零重排直读（CreateProtocolImage）.
    /// 竖图配 XAxis.Row（写死, 与读图路径绑定, 不进 Setting）: 列向 = 物理 Y = 正向图行向, 与 Halcon FindLineYPosition 的 Y 同空间.
    /// 计算完成后 Transpose 回物理正向图画线输出.
    /// </summary>
    public AlgorithmResultRet<ROOSResult> Excute(DarkFieldImageDTO darkFieldImage, ROOSEngineParam param, Guid guid)
    {
        if (EngineParams.TryGet<AlgoCvROOSParams>(param.EngineParams, out var algoCvParams, out var engineParamsError) == false)
        {
            return AlgorithmResultRet.CreateError<ROOSResult>(engineParamsError);
        }

        Image? algoImage = null;
        try
        {
            algoImage = RAWImageFactoryV3.CreateProtocolImage(darkFieldImage.RawImageFilePath);
            if (darkFieldImage.IsToLiner)
            {
                using var linearImage = ImageProc.LogToLinear(algoImage);
                return ExcuteForward(linearImage, algoCvParams);
            }

            return ExcuteForward(algoImage, algoCvParams);
        }
        catch (Exception ex)
        {
            // Copy: TrySaveErrorImage 会 Dispose factory 返回值, 不能交出 DTO 持有的 Image
            var errorImagePath = AlgorithmLogHelper.TrySaveErrorImage(() => darkFieldImage.Image.Copy(), guid, nameof(Excute));
            AlgorithmLogHelper.LogAlgorithmError(logger, ex, nameof(Excute), guid, errorImagePath, darkFieldImage.RawImageFilePath);

            return AlgorithmResultRet.CreateError<ROOSResult>(ex.Message);
        }
        finally
        {
            algoImage?.Dispose();
        }
    }

    /// <summary>
    /// 竖图定位 + 正向图画线输出.
    /// </summary>
    /// <param name="computeImage">协议竖图（log 域或线性域）</param>
    /// <param name="algoCvParams">AlgoCSharp ROOS 参数</param>
    private static AlgorithmResultRet<ROOSResult> ExcuteForward(Image computeImage, AlgoCvROOSParams algoCvParams)
    {
        using var engine = new RossEngine(algoCvParams.ToRossConfig());
        var rossResult = engine.Process(computeImage, XAxis.Row);
        using var forwardImage = ImageProc.Transpose(computeImage);
        var ys = new List<double>();
        if (rossResult.HasYRise) ys.Add(rossResult.y_rise);
        if (rossResult.HasYFall) ys.Add(rossResult.y_fall);
        var (startImageYPixel, endImageYPixel) = MapEdges(ys, forwardImage.Height);
        var rows = new[] { startImageYPixel, endImageYPixel }
            .Select(t => ClampDrawRow((int)Math.Round(t), forwardImage.Height))
            .ToArray();

        return AlgorithmResultRet.CreateSuccess(new ROOSResult
        {
            StartImageYPixel = startImageYPixel,
            EndImageYPixel = endImageYPixel,
            DrawingImage = DrawResultImage(forwardImage, rows)
        });
    }

    /// <summary>
    /// 对齐 Halcon FindLineYPosition 的 0/1/2 边规则; 两侧都有效时取 min/max.
    /// </summary>
    private static (double Start, double End) MapEdges(IReadOnlyList<double> ys, double height) => ys.Count switch
    {
        0 => (0d, height),
        1 => ys[0] <= height / 2d ? (ys[0], height) : (0d, ys[0]),
        _ => (ys.Min(), ys.Max())
    };

    /// <summary>
    /// MapEdges 可能给出 Height; 夹到最后一行, 使 BlendRedHorizontalLine 仍能画出底边红带.
    /// </summary>
    private static int ClampDrawRow(int row, int height)
    {
        if (row < 0) return 0;
        if (row >= height) return height - 1;

        return row;
    }

    /// <summary>标记线厚度（对齐 HAlgorithm 版 DrawLines 线宽）</summary>
    private const int LineThickness = 5;

    /// <summary>红色横线透明度（0 全透，1 不透明）</summary>
    private const double LineAlpha = 0.5;

    /// <summary>
    /// 在起止 Y 行画横跨全宽、厚度 5 的半透明红线。
    /// 大于 8bit 先拉到 UInt8 再转 BGR，输出显示域 Bgr8888，不按 12/16bit 回写。
    /// </summary>
    /// <param name="forwardImage">物理正向图（竖图计算后 Transpose 产物，不被修改）</param>
    /// <param name="rows">起止 Y 行号（正向图行号=物理 Y）</param>
    /// <returns>带半透明红线的 8bit 彩色显示图</returns>
    private static BitmapImage DrawResultImage(Image forwardImage, int[] rows)
    {
        using var display8 = forwardImage.DataType == ImageDataType.UInt8
            ? null
            : ImageProc.ScaleImageMax(forwardImage, ScaleTargetMax.UInt8, ImageDataType.UInt8);
        var canvas = display8 ?? forwardImage;
        using var bgrImage = canvas.GrayToBgr();

        foreach (var row in rows.Distinct())
        {
            BlendRedHorizontalLine(bgrImage, row);
        }

        return bgrImage.ToBitmapImage();
    }

    /// <summary>
    /// 在指定起始行按 alpha 混合红色横带，行号越界时夹紧。
    /// </summary>
    private static void BlendRedHorizontalLine(Image bgrImage, int startRow)
    {
        var firstRow = startRow < 0 ? 0 : startRow;
        var endRow = startRow + LineThickness;
        if (endRow > bgrImage.Height) endRow = bgrImage.Height;

        if (firstRow >= endRow) return;

        for (var row = firstRow; row < endRow; row++)
        {
            for (var col = 0; col < bgrImage.Width; col++)
            {
                var srcB = bgrImage.GetValue<byte>(col, row, 0);
                var srcG = bgrImage.GetValue<byte>(col, row, 1);
                var srcR = bgrImage.GetValue<byte>(col, row, 2);
                bgrImage.SetValue(col, row, (byte)Math.Round(srcB * (1d - LineAlpha)), 0);
                bgrImage.SetValue(col, row, (byte)Math.Round(srcG * (1d - LineAlpha)), 1);
                bgrImage.SetValue(col, row, (byte)Math.Round(srcR * (1d - LineAlpha) + byte.MaxValue * LineAlpha), 2);
            }
        }
    }
}