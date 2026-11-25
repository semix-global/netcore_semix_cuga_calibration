using AwesomeAssertions;
using Core.Algorithm.Implements;
using Core.Algorithm.Implements.AlgoCSharp;
using Core.Algorithm.Implements.Halcon;
using Core.Algorithm.Implements.Mock.AlgoCSharp;
using Core.Algorithm.Implements.Mock.Halcon;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.Focus;
using Core.Algorithm.Models.Focus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Net.Utilities.Calibration;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;
using Xunit.Abstractions;

namespace CugaCalibrationUnitTest.AlgoCVSharp.Focus;

/// <summary>
/// Focus 引擎契约测试：经 IAlgorithmEngines.Focus(engine) 分发，双引擎对同一 BF jpg 执行 Excute。
/// 真实引擎断言得分有限；Mock 引擎断言随机得分（原 CalibrationAlgorithmServiceMockImpl.GetQuality 行为）。
/// 测试走无 Setting 重载（AlgoCSharp 默认 Tenengrad）。
/// </summary>
public class FocusEngineTest(ITestOutputHelper testOutputHelper)
{
    private const string FiveXFilePath = @"Assets\Focus\5X\Index(1)_Ecs(3000.000).jpg";

    [Theory]
    [InlineData(AlgorithmEngineTypeEnum.HAlgorithm)]
    [InlineData(AlgorithmEngineTypeEnum.AlgoCSharp)]
    public void Excute_BothEngines_ShouldReturnFiniteQuality(AlgorithmEngineTypeEnum engineType)
    {
        using var host = CreateEngineHost();
        var engine = host.Services.GetRequiredService<IAlgorithmEngines>().Focus(engineType);

        using var image = new BitmapImage(FiveXFilePath);
        var ret = engine.Excute(image, engineType.ToFocusEngineParam(), Guid.NewGuid());

        ret.Success.Should().BeTrue(ret.ErrorMsg);
        var quality = ret.Data;

        testOutputHelper.WriteLine($"Engine: {engineType}, Quality: {quality:0.####}");

        double.IsInfinity(quality).Should().BeFalse();
        double.IsNaN(quality).Should().BeFalse();
    }

    [Theory]
    [InlineData(AlgorithmEngineTypeEnum.HAlgorithm)]
    [InlineData(AlgorithmEngineTypeEnum.AlgoCSharp)]
    public void MockEngine_Excute_ShouldReturnRandomResult(AlgorithmEngineTypeEnum engineType)
    {
        using var host = CreateMockEngineHost();
        var engine = host.Services.GetRequiredService<IAlgorithmEngines>().Focus(engineType);

        using var image = new BitmapImage(FiveXFilePath);
        var ret = engine.Excute(image, engineType.ToFocusEngineParam(), Guid.NewGuid());

        ret.Success.Should().BeTrue(ret.ErrorMsg);
        ret.Data.Should().BeInRange(100, 999);
    }

    private static IHost CreateEngineHost()
    {
        return Host.CreateDefaultBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices((_, services) =>
            {
                services.AddLogging();
                services.AddKeyedSingleton<IFocusEngine, HalconFocusEngine>(AlgorithmEngineTypeEnum.HAlgorithm);
                services.AddKeyedSingleton<IFocusEngine, AlgoCvFocusEngine>(AlgorithmEngineTypeEnum.AlgoCSharp);
                services.AddSingleton<IAlgorithmEngines, AlgorithmEngines>();
            })
            .Build();
    }

    private static IHost CreateMockEngineHost()
    {
        return Host.CreateDefaultBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices((_, services) =>
            {
                services.AddLogging();
                services.AddKeyedSingleton<IFocusEngine, HalconFocusEngineMock>(AlgorithmEngineTypeEnum.HAlgorithm);
                services.AddKeyedSingleton<IFocusEngine, AlgoCvFocusEngineMock>(AlgorithmEngineTypeEnum.AlgoCSharp);
                services.AddSingleton<IAlgorithmEngines, AlgorithmEngines>();
            })
            .Build();
    }
}