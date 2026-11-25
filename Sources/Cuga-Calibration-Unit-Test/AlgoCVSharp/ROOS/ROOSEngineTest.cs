using AwesomeAssertions;
using Core.Algorithm.Implements;
using Core.Algorithm.Implements.AlgoCSharp;
using Core.Algorithm.Implements.Halcon;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.ROOS;
using Core.Algorithm.Models.ROOS;
using Core.Models.Enums.CIB;
using Core.Models.Models.Common.DarkField;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Net.Utilities.Calibration;
using Net.Utilities.Graphics.Primitives.Enums.Medias.Imaging;
using System.Globalization;
using System.IO;
using Xunit.Abstractions;

namespace CugaCalibrationUnitTest.AlgoCVSharp.ROOS;

/// <summary>
/// ROOS 引擎契约测试：经 IAlgorithmEngines.ROOS(engine) 分发，双引擎扫描 Solution Assets/Data/ROOS 整组 Pos_*.raw。
/// Halcon 走显示域 Image.ToHImage + FindLineYPosition；AlgoCSharp 走 V3 协议竖图 + RossEngine（底层命名有误，实际为 ROOS）。
/// </summary>
public class ROOSEngineTest(ITestOutputHelper testOutputHelper)
{
    [Theory]
    [InlineData(AlgorithmEngineTypeEnum.HAlgorithm)]
    [InlineData(AlgorithmEngineTypeEnum.AlgoCSharp)]
    public void Excute_BothEngines_ShouldReturnFiniteYRange(AlgorithmEngineTypeEnum engineType)
    {
        using var host = CreateEngineHost();
        var engine = host.Services.GetRequiredService<IAlgorithmEngines>().ROOS(engineType);
        var files = Directory.GetFiles(@"Assets\ROOS", "*.raw")
            .OrderBy(ParseROOSPos)
            .ToArray();
        files.Length.Should().BeGreaterThan(0);
        files.Should().OnlyContain(t => double.IsNaN(ParseROOSPos(t)) == false);
        testOutputHelper.WriteLine($"Engine: {engineType}, Files: {files.Length}");

        foreach (var rawFilePath in files)
        {
            using var darkFieldImage = CreateDarkFieldImage(rawFilePath);
            var ret = engine.Excute(darkFieldImage, engineType.ToROOSEngineParam(), Guid.NewGuid());
            var fileName = Path.GetFileName(rawFilePath);

            ret.Success.Should().BeTrue($"{fileName}: {ret.ErrorMsg}");
            var result = ret.Data ?? throw new InvalidOperationException($"{fileName}: {ret.ErrorMsg}");
            using var drawingImage = result.DrawingImage;

            testOutputHelper.WriteLine($"{fileName}: Start={result.StartImageYPixel:0.####}, End={result.EndImageYPixel:0.####}");

            double.IsInfinity(result.StartImageYPixel).Should().BeFalse(fileName);
            double.IsNaN(result.StartImageYPixel).Should().BeFalse(fileName);
            double.IsInfinity(result.EndImageYPixel).Should().BeFalse(fileName);
            double.IsNaN(result.EndImageYPixel).Should().BeFalse(fileName);
            result.StartImageYPixel.Should().BeGreaterThanOrEqualTo(0, fileName);
            result.EndImageYPixel.Should().BeGreaterThan(result.StartImageYPixel, fileName);
            result.EndImageYPixel.Should().BeLessThanOrEqualTo(darkFieldImage.Image.Size.Height, fileName);
            drawingImage.Should().NotBeNull(fileName);
        }
    }

    /// <summary>半透明红线判定：红通道相对绿/蓝通道的差值下限</summary>
    private const int MarkedLineRedChannelDelta = 32;

    [Fact]
    public void AlgoCvEngine_Excute_DrawingImageShouldHaveMarkedLines()
    {
        using var host = CreateEngineHost();
        var engine = host.Services.GetRequiredService<IAlgorithmEngines>().ROOS(AlgorithmEngineTypeEnum.AlgoCSharp);

        using var darkFieldImage = CreateDarkFieldImage(@"Assets\ROOS\Pos_1.raw");
        using var image = darkFieldImage.GetImage();
        var ret = engine.Excute(darkFieldImage, AlgorithmEngineTypeEnum.AlgoCSharp.ToROOSEngineParam(), Guid.NewGuid());

        ret.Success.Should().BeTrue(ret.ErrorMsg);
        var result = ret.Data ?? throw new InvalidOperationException(ret.ErrorMsg);
        using var drawingImage = result.DrawingImage;

        drawingImage.Size.Width.Should().Be(image.Size.Width);
        drawingImage.Size.Height.Should().Be(image.Size.Height);
        drawingImage.ImageInfo.PixelFormatEnum.Should().Be(PixelFormatEnum.Bgr8888);

        using var drawingAlgoImage = drawingImage.ToAlgoCVImage();
        var markedRows = new HashSet<int>();
        for (var row = 0; row < drawingAlgoImage.Height; row++)
        {
            var blue = drawingAlgoImage.GetValue<byte>(0, row, 0);
            var green = drawingAlgoImage.GetValue<byte>(0, row, 1);
            var red = drawingAlgoImage.GetValue<byte>(0, row, 2);
            if (red - green < MarkedLineRedChannelDelta) continue;
            if (red - blue < MarkedLineRedChannelDelta) continue;

            markedRows.Add(row);
        }

        markedRows.Should().NotBeEmpty("起止 Y 行应有红色标记线");
        testOutputHelper.WriteLine($"Start={result.StartImageYPixel:0.####}, End={result.EndImageYPixel:0.####}");
        testOutputHelper.WriteLine($"marked rows: {string.Join(", ", markedRows.OrderBy(t => t))}");

        foreach (var yPixel in new[] { result.StartImageYPixel, result.EndImageYPixel })
        {
            var index = (int)Math.Round(yPixel);
            markedRows.Any(t => Math.Abs(t - index) <= 5).Should().BeTrue($"Y {index} 附近应有画线");
        }
    }

    /// <summary>构造 ROOS raw 资产 DTO（AdaptIn 填充显示域 Image 供 Halcon，RawImageFilePath 供 AlgoCSharp 协议竖图）</summary>
    private static DarkFieldImageDTO CreateDarkFieldImage(string rawFilePath)
    {
        return new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO
        {
            Size = RAWImageFactoryV3.GetSize(rawFilePath).Size,
            IsForward = true,
            RawImageCIBProfileModeEnum = CIBProfileModeEnum.PMTLog,
            RawImageFilePath = rawFilePath,
            IsKeepRawImageCIBProfileModeEnum = true
        });
    }

    /// <summary>从 Pos_{n}.raw 解析扫描位置，供整组按位置升序执行。</summary>
    private static double ParseROOSPos(string filePath)
    {
        var name = Path.GetFileNameWithoutExtension(filePath);
        const string prefix = "Pos_";
        return name.StartsWith(prefix, StringComparison.Ordinal) == false
            ? double.NaN
            : double.Parse(name.Substring(prefix.Length), CultureInfo.InvariantCulture);
    }

    private static IHost CreateEngineHost()
    {
        return Host.CreateDefaultBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureServices((_, services) =>
            {
                services.AddLogging();
                services.AddKeyedSingleton<IROOSEngine, HalconROOSEngine>(AlgorithmEngineTypeEnum.HAlgorithm);
                services.AddKeyedSingleton<IROOSEngine, AlgoCvROOSEngine>(AlgorithmEngineTypeEnum.AlgoCSharp);
                services.AddSingleton<IAlgorithmEngines, AlgorithmEngines>();
            })
            .Build();
    }
}