using algocv_sharp;
using AwesomeAssertions;
using Net.Utilities.Calibration;
using System.IO;
using Xunit.Abstractions;
using AlgoCvImage = algocv_sharp.Image;

namespace CugaCalibrationUnitTest.AlgoCVSharp.LightMatching;

/// <summary>
/// LightMatchEngine 单元测试（algocv_sharp 1.5.1 新增亮点提取引擎，本仓库暂无生产调用）。
/// <para>契约用例覆盖 CheckStructSize / Dispose 状态 / null 与已释放异常口径；</para>
/// <para>回归用例以 2026-11-03 B4 Light Matching Failed 校准捞取的 63 张 raw（PMT05-11 各 9 张，
/// Assets\LightMatching 平铺）按生产口径（物理正向 log 域）做结构/不变量断言并逐图打印实测值，
/// 供后续 golden 取材；图源为 Failed 校准，允许 0 光点，本轮不锁绝对数值。</para>
/// </summary>
public class LightMatchEngineTest(ITestOutputHelper testOutputHelper)
{
    private const string AssetsDirectory = @"Assets\LightMatching";

    /// <summary>结构体内存布局与 C API 一致（config 与 block 56 字节、result 64 字节，Debug.Assert 校验）。</summary>
    [Fact]
    public void TestStructSize() => LightMatchEngine.CheckStructSize();

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("IDisposableAnalyzers", "IDISP017:Prefer using", Justification = "Testing explicit Dispose behavior.")]
    public void Engine_IsDisposed_ShouldReflectDisposeState()
    {
        var engine = new LightMatchEngine(new LightMatchConfig());
        engine.IsDisposed.Should().BeFalse();
        engine.Dispose();
        engine.IsDisposed.Should().BeTrue();
        engine.Dispose();
        engine.IsDisposed.Should().BeTrue();
    }

    /// <summary>LightMatchConfig 为 struct，new 才填引擎默认值，default 全零不可直接交给原生层。</summary>
    [Fact]
    public void Config_DefaultCtor_ShouldCreateUsableEngine()
    {
        var config = new LightMatchConfig();
        using var engine = new LightMatchEngine(config);

        engine.IsDisposed.Should().BeFalse();
    }

    [Fact]
    public void Process_NullImage_ShouldThrowArgumentNullException()
    {
        using var engine = new LightMatchEngine(new LightMatchConfig());
#pragma warning disable CS8625 // 刻意传 null 验证入参契约
        var act = () => engine.Process(null);
#pragma warning restore CS8625

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Process_AfterDispose_ShouldThrowObjectDisposedException()
    {
        var filePath = GetFirstRawFile();
        using AlgoCvImage image = RAWImageFactoryV3.CreateImage(filePath, false);
        var engine = new LightMatchEngine(new LightMatchConfig());
        engine.IsDisposed.Should().BeFalse();
        engine.Dispose();

        engine.IsDisposed.Should().BeTrue();
        var act = () => engine.Process(image);

        act.Should().Throw<ObjectDisposedException>();
    }

    /// <summary>资产守卫：目录非空，防 MemberData 空集时 Theory 静默通过（2026-11-09 基数 63 张）。</summary>
    [Fact]
    public void Assets_ShouldContainRawFiles()
    {
        var files = Directory.EnumerateFiles(AssetsDirectory, "*.raw").ToList();

        files.Count.Should().BeGreaterThan(0);
        testOutputHelper.WriteLine($"rawCount={files.Count}");
    }

    /// <summary>
    /// 63 张 raw 逐图回归：结构/不变量断言 + 实测值打印，不锁绝对数值。
    /// <para>corners 为 patch 左上 (row, col)，coarse 为门限后、精定位前的局部极大 (row, col)；</para>
    /// <para>单实例不可并发，同引擎顺序复跑校验可重现性。</para>
    /// </summary>
    [Theory]
    [MemberData(nameof(GetAllRawFiles))]
    public void Process_ShouldReturnValidResult(string filePath)
    {
        // 生产口径：物理正向 log 域 12bit（raw 直读为竖图，此处经转置，与 HALCON 互为转置属既有约定）
        using AlgoCvImage image = RAWImageFactoryV3.CreateImage(filePath, false);
        image.IsEmpty.Should().BeFalse();

        var config = new LightMatchConfig();
        using var engine = new LightMatchEngine(config);
        var result = engine.Process(image);

        // patch 边长为正奇数（边长 = 2 × patch_radius + 1）
        result.patch_size.Should().BeGreaterThan(0);
        var isPatchSizeOdd = result.patch_size % 2 == 1;
        isPatchSizeOdd.Should().BeTrue($"patch_size={result.patch_size} 应为奇数");

        // corners / coarse 由封装层构造，不为 null
        result.corners.Should().NotBeNull();
        result.coarse.Should().NotBeNull();

        // corners 是 patch 左上角，patch 必须整块落在图内
        var maxCornerRow = image.Height - result.patch_size;
        var maxCornerCol = image.Width - result.patch_size;
        var cornerOutOfBoundsCount = 0;
        foreach (var corner in result.corners)
        {
            var isCornerInside = corner.row >= 0 && corner.row <= maxCornerRow && corner.col >= 0 && corner.col <= maxCornerCol;
            if (isCornerInside) continue;

            cornerOutOfBoundsCount++;
        }

        cornerOutOfBoundsCount.Should().Be(0);

        // coarse 是全图 NMS 后的亮点中心，必须落在图内
        var coarseOutOfBoundsCount = 0;
        foreach (var point in result.coarse)
        {
            var isCoarseInside = point.row >= 0 && point.row < image.Height && point.col >= 0 && point.col < image.Width;
            if (isCoarseInside) continue;

            coarseOutOfBoundsCount++;
        }

        coarseOutOfBoundsCount.Should().Be(0);

        // values 与 corners 对齐；blocks 由封装层构造；计数非负
        result.values.Should().NotBeNull();
        result.values.Should().HaveCount(result.corners.Count);
        result.blocks.Should().NotBeNull();
        result.n_candidates.Should().BeGreaterThanOrEqualTo(0);
        result.n_spots.Should().BeGreaterThanOrEqualTo(0);
        result.n_dropped.Should().BeGreaterThanOrEqualTo(0);

        // 同图同引擎顺序复跑应可重现（单实例不可并发，顺序调用允许）
        var resultAgain = engine.Process(image);
        resultAgain.patch_size.Should().Be(result.patch_size);
        resultAgain.n_candidates.Should().Be(result.n_candidates);
        resultAgain.n_spots.Should().Be(result.n_spots);
        resultAgain.n_dropped.Should().Be(result.n_dropped);
        resultAgain.corners.Should().Equal(result.corners);
        resultAgain.coarse.Should().Equal(result.coarse);
        resultAgain.values.Should().Equal(result.values);
        resultAgain.blocks.Should().HaveCount(result.blocks.Count);

        // 实测值打印：供后续 golden 取材，本轮不锁数值
        testOutputHelper.WriteLine(
            $"{Path.GetFileName(filePath)}: {image.Width}x{image.Height}, patch_size={result.patch_size}, " +
            $"corners={result.corners.Count}, coarse={result.coarse.Count}, blocks={result.blocks.Count}, " +
            $"n_candidates={result.n_candidates}, n_spots={result.n_spots}, n_dropped={result.n_dropped}");
        var previewCount = Math.Min(3, Math.Min(result.corners.Count, result.coarse.Count));
        for (var i = 0; i < previewCount; i++)
        {
            testOutputHelper.WriteLine($"  [{i}] corner=({result.corners[i].row}, {result.corners[i].col}), coarse=({result.coarse[i].row}, {result.coarse[i].col})");
        }
    }

    /// <summary>排序枚举资产目录全部 raw，保证用例顺序稳定可复现。</summary>
    public static IEnumerable<object[]> GetAllRawFiles() =>
        Directory.EnumerateFiles(AssetsDirectory, "*.raw")
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => new object[] { f });

    private static string GetFirstRawFile() =>
        Directory.EnumerateFiles(AssetsDirectory, "*.raw")
            .OrderBy(f => f, StringComparer.Ordinal)
            .First();
}