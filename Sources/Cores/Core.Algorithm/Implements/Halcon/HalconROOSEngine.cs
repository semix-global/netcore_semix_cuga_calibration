using Core.Algorithm.Helper;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.ROOS;
using Core.Algorithm.Models.ROOS;
using Core.Models.Models.Common.DarkField;
using HalconDotNet;
using Microsoft.Extensions.Logging;
using Net.Utilities.Algorithms.Halcon.Extensions;
using Net.Utilities.Graphics.Algorithms.Halcon;

namespace Core.Algorithm.Implements.Halcon;

/// <summary>
/// Halcon ROOS 亮条边缘定位引擎（FindLineYPosition）
/// </summary>
public sealed class HalconROOSEngine(ILogger<HalconROOSEngine> logger) : IROOSEngine
{
    private readonly HAlgorithm.Algorithm _algorithm = new();

    public AlgorithmResultRet<ROOSResult> Excute(DarkFieldImageDTO darkFieldImage, ROOSEngineParam param, Guid guid)
    {
        try
        {
            using var hImage = darkFieldImage.Image.ToHImage();
            _algorithm.FindLineYPosition(hImage, 1, out var resultTuple, out var drawImageObj);

            using var drawImage = new HImage(drawImageObj);
            var size = hImage.GetSize();
            var (startImageYPixel, endImageYPixel) = resultTuple.Length switch
            {
                0 => (0, size.Height),
                1 => resultTuple[0].D <= size.Height / 2d ? (resultTuple[0].D, size.Height) : (0, resultTuple[0].D),
                _ => (resultTuple[0].D, resultTuple[1].D)
            };

            return AlgorithmResultRet.CreateSuccess(new ROOSResult
            {
                StartImageYPixel = startImageYPixel,
                EndImageYPixel = endImageYPixel,
                DrawingImage = drawImage.ToBitmapImage()
            });
        }
        catch (Exception ex)
        {
            var errorImagePath = AlgorithmLogHelper.SaveErrorImage(darkFieldImage.Image, guid, nameof(Excute));
            AlgorithmLogHelper.LogAlgorithmError(logger, ex, nameof(Excute), guid, errorImagePath);
            throw;
        }
    }
}