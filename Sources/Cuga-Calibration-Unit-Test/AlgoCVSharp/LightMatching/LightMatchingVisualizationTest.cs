// 2026-11-11 裁定: 人工复核页面生成默认关闭 (每张图输出数 MB 自包含 HTML 并写系统临时目录, 不属于 CI 回归); 需要人工复核时再恢复下一行 #define
// #define LightMatchingHtmlReport

#if LightMatchingHtmlReport
using System.ComponentModel;
using System.IO;
using System.Net;
using AwesomeAssertions;
using Core.Algorithm.Implements.AlgoCSharp;
using Core.Algorithm.Models.LightMatching;
using Core.Models.Models.CIB.LightMatching;
using Core.Models.Models.Common.DarkField;
using Core.Models.Models.Setting;
using Microsoft.Extensions.Logging.Abstractions;
using Net.Utilities.Calibration;
using Net.Utilities.Models.Enums.Loggings;
using Net.Utilities.Nlog.Entities;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Xunit.Abstractions;
using Point = Net.Utilities.Models.Geometries.Point;
using Rect = Net.Utilities.Models.Geometries.Rect;

namespace CugaCalibrationUnitTest.AlgoCVSharp.LightMatching;

/// <summary>
/// LightMatching 单图人工复核页面生成器 (条件编译, 默认关闭).
/// <para>读取 Assets\LightMatching 下全部 raw, 按生产口径走 AlgoCvLightMatchingEngine → 按 SampleSize 取样,
/// 每张图复用项目 HTML 日志框架输出一份复核页面, 并额外生成汇总入口页.</para>
/// <para>页面内容: 摘要, 复核要点与判定标准, 原图叠加 patch 框与 #索引 (列,行) 文本,
/// patch 明细表, 参数与引擎原始字段. 本测试不初始化 Python.NET, 不调用 find_peaks.</para>
/// <para>输出目录默认落在系统临时目录, 可用环境变量 CUGA_LIGHTMATCHING_HTML_REPORT_DIR 覆盖, 不写入仓库工作区.</para>
/// </summary>
public class LightMatchingVisualizationTest(ITestOutputHelper testOutputHelper)
{
    private const string AssetsDirectory = @"Assets\LightMatching";

    private const string OutputDirectoryEnvironmentVariableName = "CUGA_LIGHTMATCHING_HTML_REPORT_DIR";

    private const string IndexPageFileName = "index.html";

    /// <summary>汇总页数据按图片名去重, 串行写入, 避免并发 Theory 用例互相覆盖.</summary>
    private static readonly object SummaryRowsLock = new();

    private static readonly Dictionary<string, SummaryPageRow> SummaryRows = new(StringComparer.Ordinal);

    private static readonly string OutputDirectory = ResolveOutputDirectory();

    /// <summary>资产守卫: 目录为空时直接失败, 避免 Theory 空集静默通过.</summary>
    public static IEnumerable<object[]> GetAllRawFiles()
    {
        var filePaths = Directory.EnumerateFiles(AssetsDirectory, "*.raw").OrderBy(t => t, StringComparer.Ordinal).ToArray();
        if (filePaths.Length == 0) throw new InvalidOperationException($@"No raw asset found under {AssetsDirectory}; cannot generate LightMatching html report.");

        return [.. filePaths.Select(t => new object[] { t })];
    }

    /// <summary>
    /// 单图复核: 真实链路提取亮点并测量峰值, 断言回归口径后输出复核页面与汇总页.
    /// </summary>
    /// <param name="filePath">raw 资产路径</param>
    [Theory]
    [MemberData(nameof(GetAllRawFiles))]
    public void Excute_ShouldGenerateHtmlReport(string filePath)
    {
        var imageName = Path.GetFileNameWithoutExtension(filePath);
        var outputDirectory = OutputDirectory;
        var assetsDirectory = Path.Combine(outputDirectory, "assets");
        Directory.CreateDirectory(assetsDirectory);

        // 显示图与引擎入参同源: DTO 双通道, Image 用于取样与页面展示, RawImageFilePath 用于引擎直读
        var displayImagePath = Path.Combine(assetsDirectory, imageName + ".jpg");
        using var darkFieldImage = new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO { RawImageFilePath = filePath });

        // SaveImage 会先删除同名文件, 复跑时先显式清掉, 避免残留文件占用导致的访问拒绝
        if (File.Exists(displayImagePath)) File.Delete(displayImagePath);
        darkFieldImage.Image.SaveImage(displayImagePath, AlgorithmEngineTypeEnum.AlgoCSharp);

        var setting = new LightMatchingSetting();
        var param = setting.ToLightMatchingEngineParam(AlgorithmEngineTypeEnum.AlgoCSharp);

        var engine = new AlgoCvLightMatchingEngine(NullLogger<AlgoCvLightMatchingEngine>.Instance);
        var ret = engine.Excute(darkFieldImage, param, Guid.NewGuid());
        ret.Success.Should().BeTrue(ret.ErrorMsg);

        var result = ret.Data;
        result.Should().NotBeNull();
        if (result == null) return;

        var samples = result.PatchSamples;
        var imageWidth = darkFieldImage.Image.Width;
        var imageHeight = darkFieldImage.Image.Height;

        // 回归断言 1: patch 整块落在图像范围内 (与包装层测试同口径)
        var maxCornerX = imageWidth - result.PatchSize;
        var maxCornerY = imageHeight - result.PatchSize;
        result.Corners.Should().OnlyContain(t => t.X >= 0 && t.X <= maxCornerX && t.Y >= 0 && t.Y <= maxCornerY, "patch 必须整块落在图像范围内");

        // 回归断言 2: 已取样 patch 的均值落在 12bit 灰度域
        var sampledSamples = samples.Where(t => t.IsSampled).ToArray();
        sampledSamples.Should().OnlyContain(t => t.Mean >= 0 && t.Mean <= 4095, "取样均值必须落在 12bit 灰度域 [0, 4095]");
        sampledSamples.Should().NotBeEmpty();

        var pagePath = Path.Combine(outputDirectory, imageName + ".html");
        File.WriteAllText(pagePath, CreateImagePage(filePath, imageName, displayImagePath, imageWidth, imageHeight, result, setting).ToHtml());

        lock (SummaryRowsLock)
        {
            SummaryRows[imageName] = new SummaryPageRow
            {
                ImageName = Path.GetFileName(filePath),
                ImageSize = $"{imageWidth} x {imageHeight}",
                PatchCount = samples.Count.ToString(),
                SampledCount = sampledSamples.Length.ToString(),
                FailedCount = (samples.Count - sampledSamples.Length).ToString(),
                SampleSize = result.SampleSize.ToString(),
                Page = new HtmlHyperlink(Path.GetFileName(pagePath), imageName + ".html")
            };

            var indexPath = Path.Combine(outputDirectory, IndexPageFileName);
            File.WriteAllText(indexPath, CreateIndexPage(outputDirectory).ToHtml());
        }

        testOutputHelper.WriteLine($"image={Path.GetFileName(filePath)}, patchCount={samples.Count}, sampled={sampledSamples.Length}, sampleSize={result.SampleSize}, page={pagePath}");
        testOutputHelper.WriteLine($"index={Path.Combine(outputDirectory, IndexPageFileName)}");
    }

    /// <summary>输出目录: 环境变量优先, 否则落在系统临时目录下的固定子目录.</summary>
    private static string ResolveOutputDirectory()
    {
        var overrideDirectory = Environment.GetEnvironmentVariable(OutputDirectoryEnvironmentVariableName);

        return string.IsNullOrWhiteSpace(overrideDirectory)
            ? Path.Combine(Path.GetTempPath(), "CugaCalibration", "LightMatchingHtmlReport")
            : overrideDirectory;
    }

    private static HtmlLog CreateLog(params BaseHtmlElement[] contentList) =>
        new(LogLevelEnum.Info, DateTime.Now, "LightMatching html report", contentList.ToList());

    /// <summary>单图复核页面: 区块顺序与线上日志一致.</summary>
    private static Html CreateImagePage(
        string filePath,
        string imageName,
        string displayImagePath,
        int imageWidth,
        int imageHeight,
        LightMatchingResult result,
        LightMatchingSetting setting)
    {
        var samples = result.PatchSamples;
        var sampledCount = samples.Count(t => t.IsSampled);

        var html = new Html();
        html.Add($"CIB LightMatching 单图人工复核: {imageName}", HtmlHeaderLevelEnum.Header1, LogLevelEnum.Info, CreateLog(
            new HtmlBullet(new SummaryRow
            {
                RawImage = filePath,
                ImageSize = $"{imageWidth} x {imageHeight}",
                AlgorithmEngine = "AlgoCSharp",
                PatchCount = samples.Count.ToString(),
                SampledCount = $"{sampledCount} 成功 / {samples.Count - sampledCount} 失败",
                SampleSize = result.SampleSize.ToString(),
                IndexPage = new HtmlHyperlink(IndexPageFileName, IndexPageFileName)
            })));

        html.Add("复核要点与判定标准", HtmlHeaderLevelEnum.Header2, LogLevelEnum.Info, CreateLog(
            new HtmlTable(new object[]
            {
                new ReviewRow { No = "1", Item = "框是否都落在图内", Criteria = "绿色外框为 patch 整块, 内框为取样框; 所有已取样 patch 的框必须完整位于图像范围内, 越界 patch 只标文本并带 *" },
                new ReviewRow { No = "2", Item = "框是否落在亮点上", Criteria = "每个 patch 的中心取样框应覆盖亮点高亮区域; 若框明显偏移或落在暗区, 说明角点或行列映射异常" },
                new ReviewRow { No = "3", Item = "索引是否重排", Criteria = "图上的 #索引 与表格索引均对应引擎输出 Corners 的原始顺序, 取样失败不会重新编号; 可直接用索引回查 Corners" }
            })));

        html.Add("原图与 patch 取样框", HtmlHeaderLevelEnum.Header2, LogLevelEnum.Info, CreateLog(
            new HtmlImage(displayImagePath, "原始显示图 + patch 框 + 取样框 + 索引标注", CreatePatchOverlays(result)),
            new HtmlBullet(new CaptionRow
            {
                GreenRectangle = $"绿色外框 = patch 整块(边长 {result.PatchSize}), 绿色内框 = 中心 {result.SampleSize}×{result.SampleSize} 取样框",
                TextLabel = "#索引 (列,行) 中 列 = X, 行 = Y, 坐标为 patch 左上角",
                StarMark = "* 表示取样越界失败, 不绘制矩形, 不参与寻峰"
            })));

        html.Add("patch 明细", HtmlHeaderLevelEnum.Header2, LogLevelEnum.Info, CreateLog(
            new HtmlTable(samples
                .Select(t => (object)new PatchRow
                {
                    Index = "#" + t.Index,
                    CornerColumnRow = $"({t.Corner.X}, {t.Corner.Y})",
                    CenterColumnRow = $"({t.Center.X}, {t.Center.Y})",
                    Mean = t.IsSampled ? t.Mean.ToString("F1") : $"未取样(代码记为 {t.Mean:F1})",
                    IsSampled = t.IsSampled ? "是" : "否"
                })
                .ToList())));

        html.Add("本次参数与引擎原始字段", HtmlHeaderLevelEnum.Header2, LogLevelEnum.Info, CreateLog(
            new HtmlBullet(new ParameterRow
            {
                RawImage = filePath,
                SampleSize = result.SampleSize.ToString(),
                Bandwidth = setting.Bandwidth.ToString("0.##"),
                BgSampleRows = setting.AlgoCSharp.BgSampleRows.ToString(),
                SigmaMethod = setting.AlgoCSharp.SigmaMethod.ToString(),
                TileSize = setting.AlgoCSharp.TileSize.ToString(),
                MedianKSize = setting.AlgoCSharp.MedianKSize.ToString(),
                SupportSize = setting.AlgoCSharp.SupportSize.ToString(),
                GaussSigma = setting.AlgoCSharp.GaussSigma.ToString("0.##"),
                StdRatio = setting.AlgoCSharp.StdRatio.ToString("0.##"),
                NmsRadius = setting.AlgoCSharp.NmsRadius.ToString(),
                PatchRadius = setting.AlgoCSharp.PatchRadius.ToString(),
                RefineRadius = setting.AlgoCSharp.RefineRadius.ToString(),
                Workers = setting.AlgoCSharp.Workers.ToString(),
                PatchSize = result.PatchSize.ToString(),
                SampleWindow = $"{result.SampleSize} x {result.SampleSize}",
                NCandidates = result.NCandidates.ToString(),
                NSpots = result.NSpots.ToString(),
                NDropped = result.NDropped.ToString(),
                Corners = result.Corners.Length.ToString(),
                Coarse = result.Coarse.Length.ToString(),
                Values = result.Values.Length.ToString(),
                Blocks = result.Blocks.Length.ToString()
            })));

        return html;
    }

    /// <summary>汇总入口页: 只汇总本次进程已生成的页面, 按图片名排序.</summary>
    private static Html CreateIndexPage(string outputDirectory)
    {
        var rows = SummaryRows
            .OrderBy(t => t.Key, StringComparer.Ordinal)
            .Select(t => (object)t.Value)
            .ToList();

        var html = new Html();
        html.Add("CIB LightMatching 单图人工复核汇总", HtmlHeaderLevelEnum.Header1, LogLevelEnum.Info, CreateLog(
            new HtmlBullet(new IndexSummaryRow
            {
                OutputDirectory = outputDirectory,
                PageCount = rows.Count.ToString(),
                ImageDirectory = AssetsDirectory,
                ParameterSource = "LightMatchingSetting 业务默认值 (AlgoCSharp)",
                Hint = "点击页面列打开单图复核页; 图片默认折叠, 展开后可核对 patch 框与取样框"
            })));

        html.Add("页面列表", HtmlHeaderLevelEnum.Header2, LogLevelEnum.Info, CreateLog(
            new HtmlTable(rows)));

        return html;
    }

    /// <summary>patch 整块框 + 中心取样框 + 索引文本; 未取样 patch 只画文本并加 *.</summary>
    private static HtmlImageOverlay[] CreatePatchOverlays(LightMatchingResult result)
    {
        var overlays = new List<HtmlImageOverlay>();

        foreach (var sample in result.PatchSamples)
        {
            if (sample.IsSampled)
            {
                overlays.Add(new HtmlImageRectangleOverlay(new Rect(sample.Corner.X, sample.Corner.Y, result.PatchSize, result.PatchSize)));

                var sampleRect = LightMatchingResult.ToSampleRectAtCenter(sample.Center, result.SampleSize);
                overlays.Add(new HtmlImageRectangleOverlay(new Rect(sampleRect.X, sampleRect.Y, sampleRect.Width, sampleRect.Height)));
            }

            var suffix = sample.IsSampled ? string.Empty : " *";
            overlays.Add(new HtmlImageTextOverlay(new Point(sample.Center.X, sample.Corner.Y - 12d), $"#{sample.Index} ({sample.Corner.X},{sample.Corner.Y}){suffix}", 16));
        }

        return overlays.ToArray();
    }

    /// <summary>汇总页链接: 框架无超链接构件, 最小派生一个只输出 a 标签的文本元素.</summary>
    private sealed record HtmlHyperlink(string Href, string Text) : BaseHtmlElement
    {
        public override void WriteToHtml(TextWriter writer) =>
            writer.Write($"""<a class="text-blue-600 hover:underline" href="{WebUtility.HtmlEncode(Href)}" target="_blank">{WebUtility.HtmlEncode(Text)}</a>""");

        public override string ToViewString() => Text;
    }

    private sealed class SummaryRow
    {
        [Description("图片路径")] public string RawImage { get; set; } = string.Empty;

        [Description("图像尺寸 (宽 x 高)")] public string ImageSize { get; set; } = string.Empty;

        [Description("算法引擎")] public string AlgorithmEngine { get; set; } = string.Empty;

        [Description("patch 数量")] public string PatchCount { get; set; } = string.Empty;

        [Description("取样结果")] public string SampledCount { get; set; } = string.Empty;

        [Description("取样边长")] public string SampleSize { get; set; } = string.Empty;

        [Description("汇总页")] public BaseHtmlElement IndexPage { get; set; } = new HtmlHyperlink(string.Empty, string.Empty);
    }

    private sealed class ReviewRow
    {
        [Description("序号")] public string No { get; set; } = string.Empty;

        [Description("复核点")] public string Item { get; set; } = string.Empty;

        [Description("判定标准")] public string Criteria { get; set; } = string.Empty;
    }

    private sealed class CaptionRow
    {
        [Description("框含义")] public string GreenRectangle { get; set; } = string.Empty;

        [Description("文本标注")] public string TextLabel { get; set; } = string.Empty;

        [Description("星号含义")] public string StarMark { get; set; } = string.Empty;
    }

    private sealed class PatchRow
    {
        [Description("索引")] public string Index { get; set; } = string.Empty;

        [Description("patch 角点 (列,行)")] public string CornerColumnRow { get; set; } = string.Empty;

        [Description("中心坐标 (列,行)")] public string CenterColumnRow { get; set; } = string.Empty;

        [Description("取样均值")] public string Mean { get; set; } = string.Empty;

        [Description("是否取样成功")] public string IsSampled { get; set; } = string.Empty;
    }

    private sealed class ParameterRow
    {
        [Description("图片路径")] public string RawImage { get; set; } = string.Empty;

        [Description("SampleSize")] public string SampleSize { get; set; } = string.Empty;

        [Description("Bandwidth")] public string Bandwidth { get; set; } = string.Empty;

        [Description("BgSampleRows")] public string BgSampleRows { get; set; } = string.Empty;

        [Description("SigmaMethod")] public string SigmaMethod { get; set; } = string.Empty;

        [Description("TileSize")] public string TileSize { get; set; } = string.Empty;

        [Description("MedianKSize")] public string MedianKSize { get; set; } = string.Empty;

        [Description("SupportSize")] public string SupportSize { get; set; } = string.Empty;

        [Description("GaussSigma")] public string GaussSigma { get; set; } = string.Empty;

        [Description("StdRatio")] public string StdRatio { get; set; } = string.Empty;

        [Description("NmsRadius")] public string NmsRadius { get; set; } = string.Empty;

        [Description("PatchRadius")] public string PatchRadius { get; set; } = string.Empty;

        [Description("RefineRadius")] public string RefineRadius { get; set; } = string.Empty;

        [Description("Workers")] public string Workers { get; set; } = string.Empty;

        [Description("PatchSize")] public string PatchSize { get; set; } = string.Empty;

        [Description("取样窗口")] public string SampleWindow { get; set; } = string.Empty;

        [Description("NCandidates")] public string NCandidates { get; set; } = string.Empty;

        [Description("NSpots")] public string NSpots { get; set; } = string.Empty;

        [Description("NDropped")] public string NDropped { get; set; } = string.Empty;

        [Description("Corners")] public string Corners { get; set; } = string.Empty;

        [Description("Coarse")] public string Coarse { get; set; } = string.Empty;

        [Description("Values")] public string Values { get; set; } = string.Empty;

        [Description("Blocks")] public string Blocks { get; set; } = string.Empty;
    }

    private sealed class IndexSummaryRow
    {
        [Description("输出目录")] public string OutputDirectory { get; set; } = string.Empty;

        [Description("已生成页面数")] public string PageCount { get; set; } = string.Empty;

        [Description("图片目录")] public string ImageDirectory { get; set; } = string.Empty;

        [Description("参数来源")] public string ParameterSource { get; set; } = string.Empty;

        [Description("使用说明")] public string Hint { get; set; } = string.Empty;
    }

    private sealed class SummaryPageRow
    {
        [Description("图片文件")] public string ImageName { get; set; } = string.Empty;

        [Description("图像尺寸 (宽 x 高)")] public string ImageSize { get; set; } = string.Empty;

        [Description("patch 数量")] public string PatchCount { get; set; } = string.Empty;

        [Description("取样成功")] public string SampledCount { get; set; } = string.Empty;

        [Description("取样失败")] public string FailedCount { get; set; } = string.Empty;

        [Description("取样边长")] public string SampleSize { get; set; } = string.Empty;

        [Description("页面")] public BaseHtmlElement Page { get; set; } = new HtmlHyperlink(string.Empty, string.Empty);
    }
}
#endif