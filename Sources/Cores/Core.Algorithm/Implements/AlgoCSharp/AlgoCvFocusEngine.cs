using algocv_sharp;
using Core.Algorithm.Helper;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.Focus;
using Core.Algorithm.Models;
using Core.Algorithm.Models.Focus;
using Core.Models.Extensions;
using Microsoft.Extensions.Logging;
using Net.Utilities.Calibration;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;

namespace Core.Algorithm.Implements.AlgoCSharp;

/// <summary>
/// AlgoCSharp 清晰度评价引擎（FocusEngine.EvaluateFocus）
/// </summary>
public sealed class AlgoCvFocusEngine(ILogger<AlgoCvFocusEngine> logger) : IFocusEngine
{
    /// <summary>
    /// AlgoCSharp 引擎（Focus 清晰度评价）：显微 BF 图为常规格式（8bit 灰/彩色，jpg 直读），
    /// 桥直搬保持物理正向。
    /// </summary>
    public AlgorithmResultRet<double> Excute(BitmapImage image, FocusEngineParam param, Guid guid)
    {
        if (EngineParams.TryGet<AlgoCvFocusParams>(param.EngineParams, out var algoCvParams, out var engineParamsError) == false)
        {
            return AlgorithmResultRet.CreateError<double>(engineParamsError);
        }

        try
        {
            using var algoImage = image.ToAlgoCVImage();
            using var bgrImage = ImageProc.BgraToBgr(algoImage);
            var quality = FocusEngine.EvaluateFocus(bgrImage, algoCvParams.Mode.ToAlgoCvFocusMode());

            return AlgorithmResultRet.CreateSuccess(quality);
        }
        catch (Exception ex)
        {
            var errorImagePath = AlgorithmLogHelper.SaveErrorImage(image, guid, nameof(Excute));
            AlgorithmLogHelper.LogAlgorithmError(logger, ex, nameof(Excute), guid, errorImagePath);
            throw;
        }
    }
}