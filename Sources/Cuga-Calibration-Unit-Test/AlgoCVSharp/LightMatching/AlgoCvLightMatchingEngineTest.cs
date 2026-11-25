using algocv_sharp;
using AwesomeAssertions;
using Core.Algorithm.Implements.AlgoCSharp;
using Core.Algorithm.Models.LightMatching;
using Core.Algorithm.Models.YPixelSize;
using Core.Models.Models.Common.DarkField;
using Microsoft.Extensions.Logging.Abstractions;
using Net.Utilities.Calibration;
using System.IO;
using AlgoCvImage = algocv_sharp.Image;

namespace CugaCalibrationUnitTest.AlgoCVSharp.LightMatching;

/// <summary>
/// AlgoCvLightMatchingEngine 包装层测试：验证结果字段透传、像素坐标行列映射、patch 取样链路 golden 数值对照与错库参数兜底（底层契约由 LightMatchEngineTest 覆盖）.
/// <para>2026-11-17: patch 取样样本并入 <see cref="LightMatchingResult"/>, 字段断言直接走 <c>ret.Data.PatchSamples</c>;
/// DTO 经 AdaptIn 加载显示图, 保证取样基于真实图而非 1×1 Empty.</para>
/// </summary>
public class AlgoCvLightMatchingEngineTest
{
    private const string AssetsDirectory = @"Assets\LightMatching";

    /// <summary>
    /// 包装层结果字段透传，并校验 corners 为 patch 左上角：X = 列号、Y = 行号，patch 整块落在图内。
    /// </summary>
    [Fact]
    public void Excute_ShouldMapNativeResult()
    {
        var filePath = Directory.EnumerateFiles(AssetsDirectory, "*.raw").OrderBy(t => t, StringComparer.Ordinal).First();
        using var darkFieldImage = new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO { RawImageFilePath = filePath });
        var engine = new AlgoCvLightMatchingEngine(NullLogger<AlgoCvLightMatchingEngine>.Instance);

        var ret = engine.Excute(darkFieldImage, new LightMatchingEngineParam { EngineParams = new AlgoCvLightMatchingParams() }, Guid.NewGuid());

        ret.Success.Should().BeTrue(ret.ErrorMsg);
        var result = ret.Data;
        result.Should().NotBeNull();
        if (result == null) return;

        result.PatchSize.Should().Be(11);

        // corners 是 patch 左上角：X 对应列、Y 对应行，patch 不得越界
        using AlgoCvImage image = RAWImageFactoryV3.CreateImage(filePath, false);
        result.Corners.Should().OnlyContain(t => t.X >= 0 && t.X <= image.Width - result.PatchSize);
        result.Corners.Should().OnlyContain(t => t.Y >= 0 && t.Y <= image.Height - result.PatchSize);
        result.Coarse.Should().OnlyContain(t => t.X >= 0 && t.X < image.Width);
        result.Coarse.Should().OnlyContain(t => t.Y >= 0 && t.Y < image.Height);
        result.Values.Should().HaveCount(result.Corners.Length);
        result.Blocks.Should().NotBeNull();
        result.NCandidates.Should().BeGreaterThanOrEqualTo(0);
        result.NSpots.Should().BeGreaterThanOrEqualTo(0);
        result.NDropped.Should().BeGreaterThanOrEqualTo(0);
    }

    /// <summary>
    /// 防转置契约：同一张 raw 同时跑原生层与包装层，逐点断言包装层 PointI(X = 列号, Y = 行号)。
    /// <para>样本必须含 row != col 的点，避免方形或对称图掩盖 X/Y 互换。</para>
    /// </summary>
    [Fact]
    public void Excute_PointMapping_ShouldMatchNative()
    {
        var filePath = FindAssetWithAsymmetricPoint();
        using var darkFieldImage = new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO { RawImageFilePath = filePath });
        var engine = new AlgoCvLightMatchingEngine(NullLogger<AlgoCvLightMatchingEngine>.Instance);

        var ret = engine.Excute(darkFieldImage, new LightMatchingEngineParam { EngineParams = new AlgoCvLightMatchingParams() }, Guid.NewGuid());
        ret.Success.Should().BeTrue(ret.ErrorMsg);
        var result = ret.Data;
        result.Should().NotBeNull();
        if (result == null) return;

        using AlgoCvImage image = RAWImageFactoryV3.CreateImage(filePath, false);
        using var nativeEngine = new LightMatchEngine(new LightMatchConfig());
        var native = nativeEngine.Process(image);

        result.PatchSize.Should().Be(native.patch_size);
        result.Corners.Length.Should().Be(native.corners.Count);
        result.Coarse.Length.Should().Be(native.coarse.Count);
        result.Values.Should().Equal(native.values);
        result.Blocks.Should().HaveCount(native.blocks.Count);
        result.NCandidates.Should().Be(native.n_candidates);
        result.NSpots.Should().Be(native.n_spots);
        result.NDropped.Should().Be(native.n_dropped);

        // 原生为 (row, col) → 包装 PointI(X = Col, Y = Row)
        for (var i = 0; i < native.corners.Count; i++)
        {
            result.Corners[i].X.Should().Be(native.corners[i].col);
            result.Corners[i].Y.Should().Be(native.corners[i].row);
        }

        for (var i = 0; i < native.coarse.Count; i++)
        {
            result.Coarse[i].X.Should().Be(native.coarse[i].col);
            result.Coarse[i].Y.Should().Be(native.coarse[i].row);
        }

        for (var i = 0; i < native.blocks.Count; i++)
        {
            result.Blocks[i].Start.Should().Be(native.blocks[i].start);
            result.Blocks[i].Stop.Should().Be(native.blocks[i].stop);
            result.Blocks[i].ColStart.Should().Be(native.blocks[i].col_start);
            result.Blocks[i].ColStop.Should().Be(native.blocks[i].col_stop);
            result.Blocks[i].Mean.Should().Be(native.blocks[i].mean);
            result.Blocks[i].Std.Should().Be(native.blocks[i].std);
            result.Blocks[i].Threshold.Should().Be(native.blocks[i].threshold);
            result.Blocks[i].Candidates.Should().Be(native.blocks[i].candidates);
            result.Blocks[i].Spots.Should().Be(native.blocks[i].spots);
            result.Blocks[i].Patches.Should().Be(native.blocks[i].patches);
            result.Blocks[i].Dropped.Should().Be(native.blocks[i].dropped);
        }

        // 融合取样契约: 样本数与 corners 对应, patch 整块在图内则取样全部成功
        result.PatchSamples.Should().HaveCount(result.Corners.Length);
        result.PatchSamples.Should().Contain(t => t.IsSampled);
        result.SampleSize.Should().Be(LightMatchingResult.DefaultSampleSize);
    }

    /// <summary>
    /// patch 取样链路 golden 数值测试: 用独立像素遍历按引擎 SampleSize 重算每个 patch 的均值,
    /// 与引擎输出逐项对照, 锁定取样中心与均值语义.
    /// <para>原生保证 patch 整块落在图内, 默认取样框在 patch 内部, 因此全部 patch 应取样成功.</para>
    /// </summary>
    [Fact]
    public void Excute_PatchSampling_ShouldMatchIndependentOracle()
    {
        var filePath = FindFirstAssetWithCorners();
        using var darkFieldImage = new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO { RawImageFilePath = filePath });
        var engine = new AlgoCvLightMatchingEngine(NullLogger<AlgoCvLightMatchingEngine>.Instance);

        var ret = engine.Excute(darkFieldImage, new LightMatchingEngineParam { EngineParams = new AlgoCvLightMatchingParams() }, Guid.NewGuid());

        ret.Success.Should().BeTrue(ret.ErrorMsg);
        var result = ret.Data;
        result.Should().NotBeNull();
        if (result == null) return;

        result.PatchSamples.Should().NotBeEmpty();
        result.PatchSamples.Should().OnlyContain(t => t.IsSampled);
        result.SampleSize.Should().Be(LightMatchingResult.DefaultSampleSize);

        // 独立 oracle: 同一张显示图, 用独立的像素遍历按同一 SampleSize 重算均值
        using var oracleImage = darkFieldImage.Image.ToAlgoCVImage();
        var oracleMeanByPatchIndex = new Dictionary<int, double>();

        if (oracleImage.DataType == ImageDataType.UInt8) CollectOracleMeans(oracleImage.ToSpan<byte>());
        else CollectOracleMeans(oracleImage.ToSpan<ushort>());

        void CollectOracleMeans<T>(Span<T> pixels) where T : struct, IConvertible
        {
            var imageWidth = oracleImage.Width;
            foreach (var sample in result.PatchSamples)
            {
                var rect = LightMatchingResult.ToSampleRectAtCenter(sample.Center, result.SampleSize);
                double sum = 0;
                for (var row = rect.Y; row < rect.Y + rect.Height; row++)
                {
                    for (var col = rect.X; col < rect.X + rect.Width; col++) sum += pixels[row * imageWidth + col].ToDouble(null);
                }

                oracleMeanByPatchIndex[sample.Index] = sum / (rect.Width * rect.Height);
            }
        }

        foreach (var sample in result.PatchSamples)
        {
            sample.Mean.Should().BeApproximately(oracleMeanByPatchIndex[sample.Index], 1e-6, $"patch #{sample.Index} 的均值应与独立读取一致");
        }
    }

    [Fact]
    public void Excute_WithForeignEngineParams_ShouldReturnError()
    {
        using var darkFieldImage = new DarkFieldImageDTO();
        var engine = new AlgoCvLightMatchingEngine(NullLogger<AlgoCvLightMatchingEngine>.Instance);

        var ret = engine.Excute(darkFieldImage, new LightMatchingEngineParam { EngineParams = new AlgoCvYPixelSizeParams() }, Guid.NewGuid());

        ret.Success.Should().BeFalse();
        ret.ErrorMsg.Should().Be("EngineParams must be AlgoCvLightMatchingParams");
    }

    /// <summary>
    /// 选取首个存在 row != col 点的资产，保证行列写反时逐点断言必定失败。
    /// </summary>
    private static string FindAssetWithAsymmetricPoint()
    {
        foreach (var filePath in Directory.EnumerateFiles(AssetsDirectory, "*.raw").OrderBy(t => t, StringComparer.Ordinal))
        {
            using AlgoCvImage image = RAWImageFactoryV3.CreateImage(filePath, false);
            using var nativeEngine = new LightMatchEngine(new LightMatchConfig());
            var native = nativeEngine.Process(image);

            var isAsymmetric = native.corners.Any(t => t.row != t.col) || native.coarse.Any(t => t.row != t.col);
            if (isAsymmetric) return filePath;
        }

        throw new InvalidOperationException(@"No raw asset with asymmetric (row != col) points found under Assets\LightMatching; cannot verify row/col mapping.");
    }

    /// <summary>
    /// 选取首个含亮点（corners 非空）的资产, 保证测量链路的数值断言非平凡。
    /// </summary>
    private static string FindFirstAssetWithCorners()
    {
        foreach (var filePath in Directory.EnumerateFiles(AssetsDirectory, "*.raw").OrderBy(t => t, StringComparer.Ordinal))
        {
            using AlgoCvImage image = RAWImageFactoryV3.CreateImage(filePath, false);
            using var nativeEngine = new LightMatchEngine(new LightMatchConfig());
            var native = nativeEngine.Process(image);

            if (native.corners.Count > 0) return filePath;
        }

        throw new InvalidOperationException(@"No raw asset with light spots (corners) found under Assets\LightMatching; cannot verify the peak measurement chain.");
    }
}