using Core.Algorithm.Implements.Halcon;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.ROOS;
using Core.Algorithm.Models.ROOS;
using Core.Models.Models.Common.DarkField;
using Microsoft.Extensions.Logging;

namespace Core.Algorithm.Implements.Mock.Halcon;

/// <summary>
/// Halcon ROOS 引擎 Mock: 委托真实引擎（原 CalibrationAlgorithmServiceMockImpl.GetOpticsROOSResult 行为; 图像替换在 VM GetMockImages）
/// </summary>
public sealed class HalconROOSEngineMock(ILogger<HalconROOSEngine> logger) : IROOSEngine
{
    private readonly HalconROOSEngine _engine = new(logger);

    public AlgorithmResultRet<ROOSResult> Excute(DarkFieldImageDTO darkFieldImage, ROOSEngineParam param, Guid guid) =>
        _engine.Excute(darkFieldImage, param, guid);
}