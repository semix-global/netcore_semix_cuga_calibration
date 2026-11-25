using Core.Algorithm.Implements.AlgoCSharp;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.LightMatching;
using Core.Algorithm.Models.LightMatching;
using Core.Models.Models.Common.DarkField;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO;

namespace Core.Algorithm.Implements.Mock.AlgoCSharp;

/// <summary>
/// AlgoCSharp 亮点匹配引擎 Mock：固定 raw 资产替换输入后走真实引擎
/// <para>经 AdaptIn 初始化显示图, patch 取样同样基于 mock 资产（直构 DTO 的 Image 为 1×1 Empty, 会全量取样越界）.</para>
/// </summary>
public sealed class AlgoCvLightMatchingEngineMock : ILightMatchingEngine
{
    private readonly AlgoCvLightMatchingEngine _engine = new(NullLogger<AlgoCvLightMatchingEngine>.Instance);

    public AlgorithmResultRet<LightMatchingResult> Excute(DarkFieldImageDTO darkFieldImage, LightMatchingEngineParam param, Guid guid)
    {
        var filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\20260508_214_0_0_1_short_011375_PMT08-CH2_8.raw");
        using var mockDarkFieldImage = new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO { RawImageFilePath = filePath });

        return _engine.Excute(mockDarkFieldImage, param, guid);
    }
}