using Core.Algorithm.Helper;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.Focus;
using Core.Algorithm.Models.Focus;
using Microsoft.Extensions.Logging;
using Net.Utilities.Graphics.Algorithms.Halcon;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;

namespace Core.Algorithm.Implements.Halcon;

/// <summary>
/// Halcon 清晰度评价引擎（LaplaceDefinition）
/// </summary>
public sealed class HalconFocusEngine(ILogger<HalconFocusEngine> logger) : IFocusEngine
{
    private readonly HAlgorithm.Algorithm _algorithm = new();

    public AlgorithmResultRet<double> Excute(BitmapImage image, FocusEngineParam param, Guid guid)
    {
        try
        {
            using var hImage = image.ToHImage();
            _algorithm.LaplaceDefinition(hImage, out var meanTuple);
            using var _ = meanTuple;

            return AlgorithmResultRet.CreateSuccess(meanTuple.D);
        }
        catch (Exception ex)
        {
            var errorImagePath = AlgorithmLogHelper.SaveErrorImage(image, guid, nameof(Excute));
            AlgorithmLogHelper.LogAlgorithmError(logger, ex, nameof(Excute), guid, errorImagePath);
            throw;
        }
    }
}