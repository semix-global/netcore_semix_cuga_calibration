using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.Focus;
using Core.Algorithm.Models.Focus;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;

namespace Core.Algorithm.Implements.Mock.AlgoCSharp;

/// <summary>
/// AlgoCSharp 清晰度评价引擎 Mock：返回随机得分（原 CalibrationAlgorithmServiceMockImpl.GetQuality 行为）
/// </summary>
public sealed class AlgoCvFocusEngineMock : IFocusEngine
{
    public AlgorithmResultRet<double> Excute(BitmapImage image, FocusEngineParam param, Guid guid)
    {
        return AlgorithmResultRet.CreateSuccess((double)Random.Shared.Next(100, 1000));
    }
}