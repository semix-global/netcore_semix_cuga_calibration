using algocv_sharp;
using Core.Algorithm.Helper;
using Core.Algorithm.Interfaces;
using Core.Algorithm.Interfaces.LightMatching;
using Core.Algorithm.Models;
using Core.Algorithm.Models.LightMatching;
using Core.Models.Models.Common.DarkField;
using Microsoft.Extensions.Logging;
using Net.Utilities.Calibration;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;
using Net.Utilities.Models.Geometries;

namespace Core.Algorithm.Implements.AlgoCSharp;

/// <summary>
/// AlgoCSharp 亮点匹配引擎（行列背景 → 分块滤波 → kσ 阈值 → 稀疏 NMS → 支撑过滤 → 原图精定位 → 按 SampleSize 取样均值）
/// </summary>
public sealed class AlgoCvLightMatchingEngine(ILogger<AlgoCvLightMatchingEngine> logger) : ILightMatchingEngine
{
    public AlgorithmResultRet<LightMatchingResult> Excute(DarkFieldImageDTO darkFieldImage, LightMatchingEngineParam param, Guid guid)
    {
        if (EngineParams.TryGet<AlgoCvLightMatchingParams>(param.EngineParams, out var algoCvParams, out var engineParamsError) == false)
        {
            return AlgorithmResultRet.CreateError<LightMatchingResult>(engineParamsError);
        }

        // raw 底座统一走 V3：CreateImage 产物理正向图（raw 直读为竖图）；IsToLiner 决定 log 12bit / 线性 16bit
        using var algoImage = RAWImageFactoryV3.CreateImage(darkFieldImage.RawImageFilePath, darkFieldImage.IsToLiner);
        try
        {
            using var engine = new LightMatchEngine(algoCvParams.ToLightMatchConfig());
            var result = engine.Process(algoImage);

            // 原生为 (row, col)：PointI 约定 X = Col，Y = Row，禁止写反；取样与结果构造共用
            var corners = result.corners.Select(t => new PointI(t.col, t.row)).ToArray();

            var lightMatchingResult = new LightMatchingResult
            {
                PatchSize = result.patch_size,
                Corners = corners,
                Coarse = [.. result.coarse.Select(t => new PointI(t.col, t.row))],
                Values = [.. result.values],
                Blocks =
                [
                    .. result.blocks.Select(t => new LightMatchingBlock
                    {
                        Start = t.start,
                        Stop = t.stop,
                        ColStart = t.col_start,
                        ColStop = t.col_stop,
                        Mean = t.mean,
                        Std = t.std,
                        Threshold = t.threshold,
                        Candidates = t.candidates,
                        Spots = t.spots,
                        Patches = t.patches,
                        Dropped = t.dropped
                    })
                ],
                NCandidates = result.n_candidates,
                NSpots = result.n_spots,
                NDropped = result.n_dropped,
                SampleSize = param.SampleSize,
                PatchSamples = MeasurePeakBrightness(corners, result.patch_size, darkFieldImage.Image, param.SampleSize)
            };

            return AlgorithmResultRet.CreateSuccess(lightMatchingResult);
        }
        catch (Exception ex)
        {
            using var errorImage = algoImage.ToBitmapImage(darkFieldImage.IsToLiner ? 16 : 12);
            var errorImagePath = AlgorithmLogHelper.SaveErrorImage(errorImage, guid, nameof(Excute));
            AlgorithmLogHelper.LogAlgorithmError(logger, ex, nameof(Excute), guid, errorImagePath);
            return AlgorithmResultRet.CreateError<LightMatchingResult>("Algorithm Exception!");
        }
    }

    /// <summary>
    /// 小球 patch 取样: 以每个 patch 的最亮点（即 patch 中心, 原生精定位点, 见 <see cref="LightMatchingResult.ToPatchCenter(PointI, int)"/>）为中心,
    /// 按 <paramref name="sampleSize"/> 取方形采样框求灰度均值.
    /// <para>取样框越界的 patch 标记 IsSampled = false 且不参与后续寻峰, 不抛异常.</para>
    /// </summary>
    /// <param name="corners">patch 左上角坐标（X = 列号, Y = 行号）</param>
    /// <param name="patchSize">patch 边长, 用于投影 patch 中心</param>
    /// <param name="image">原图（与引擎入参同一张图）</param>
    /// <param name="sampleSize">均值采样框边长, 必须为正奇数</param>
    private static LightMatchingPatchSample[] MeasurePeakBrightness(PointI[] corners, int patchSize, BitmapImage image, int sampleSize)
    {
        var sampleRects = new List<Rect>(corners.Length);
        var sampleIndexes = new List<int>(corners.Length);

        for (var i = 0; i < corners.Length; i++)
        {
            var sampleRect = LightMatchingResult.ToSampleRectAtCenter(LightMatchingResult.ToPatchCenter(corners[i], patchSize), sampleSize);
            var isInside = sampleRect.X >= 0
                           && sampleRect.Y >= 0
                           && sampleRect.X + sampleRect.Width <= image.Width
                           && sampleRect.Y + sampleRect.Height <= image.Height;

            if (isInside == false) continue;

            sampleRects.Add(new Rect(sampleRect.X, sampleRect.Y, sampleRect.Width, sampleRect.Height));
            sampleIndexes.Add(i);
        }

        // 单次桥接批量求均值, 避免逐 patch 整图转换
        var means = GetRectsAverage(sampleRects);
        var meanByIndex = new Dictionary<int, double>(sampleIndexes.Count);
        for (var i = 0; i < sampleIndexes.Count; i++) meanByIndex[sampleIndexes[i]] = means[i];

        var samples = new LightMatchingPatchSample[corners.Length];
        for (var i = 0; i < corners.Length; i++)
        {
            var corner = corners[i];
            var isSampled = meanByIndex.TryGetValue(i, out var mean);

            samples[i] = new LightMatchingPatchSample
            {
                Index = i,
                Corner = corner,
                Center = LightMatchingResult.ToPatchCenter(corner, patchSize),
                Mean = isSampled ? mean : 0,
                IsSampled = isSampled
            };
        }

        return samples;

        /// <summary>
        /// 批量获取矩形区域灰度均值（单次桥接转换 + 逐区域切片双精度累加, 语义对齐逐个 ToROI + GetIntensity 的 Average）.
        /// <para>2026-11-10: LightMatching patch 取样消费; 越界 rect 不做校验, 由调用方先行过滤.</para>
        /// </summary>
        /// <param name="image">单通道灰度图</param>
        /// <param name="rects">矩形区域集合</param>
        /// <returns>与 rects 同序的区域均值</returns>
        double[] GetRectsAverage(IReadOnlyList<Rect> rects)
        {
            using var algoImage = image.ToAlgoCVImage();

            var imageWidth = algoImage.Width;
            var results = new double[rects.Count];

            if (algoImage.DataType == ImageDataType.UInt8)
            {
                var pixels = algoImage.ToSpan<byte>();
                for (var i = 0; i < rects.Count; i++) results[i] = GetRectAverage(pixels, rects[i]);
            }
            else
            {
                var pixels = algoImage.ToSpan<ushort>();
                for (var i = 0; i < rects.Count; i++) results[i] = GetRectAverage(pixels, rects[i]);
            }

            return results;

            /// <summary>
            /// 区域均值（双精度累加, 对齐 GetIntensityCore 的 Average 语义）.
            /// </summary>
            double GetRectAverage<T>(Span<T> pixels, Rect rect) where T : struct, IConvertible
            {
                var x = (int)rect.X;
                var y = (int)rect.Y;
                var width = (int)rect.Width;
                var height = (int)rect.Height;

                double sum = 0;
                for (var row = y; row < y + height; row++)
                {
                    var offset = row * imageWidth;
                    for (var col = x; col < x + width; col++) sum += pixels[offset + col].ToDouble(null);
                }

                return sum / (width * height);
            }
        }
    }
}