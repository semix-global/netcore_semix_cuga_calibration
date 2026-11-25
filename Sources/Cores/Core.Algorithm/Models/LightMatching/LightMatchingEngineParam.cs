using algocv_sharp;
using Core.Models.Models.Setting;
using Net.Utilities.Calibration;

namespace Core.Algorithm.Models.LightMatching;

public sealed class LightMatchingEngineParam
{
    /// <summary>
    /// 均值采样框边长, 必须为正奇数
    /// </summary>
    public int SampleSize { get; init; } = LightMatchingResult.DefaultSampleSize;

    /// <summary>
    /// 平滑寻峰带宽, 单位为码
    /// </summary>
    public double Bandwidth { get; init; } = 6d;

    /// <summary>
    /// 算法库独有的参数
    /// </summary>
    public EngineParams? EngineParams { get; init; }

    public object ToHtmlAnonymous() => new
    {
        SampleSize,
        Bandwidth,
        EngineParams = EngineParams?.ToHtmlAnonymous()
    };
}

/// <summary>
/// AlgoCv 亮点匹配引擎参数（转换层：不直接暴露底层 LightMatchConfig 结构体）
/// </summary>
public sealed class AlgoCvLightMatchingParams : EngineParams
{
    /// <summary>
    /// 列背景的抽样行数
    /// </summary>
    public int BgSampleRows { get; init; } = 4096;

    /// <summary>
    /// 块内离散度估计：0=std，1=1.4826·MAD
    /// </summary>
    public int SigmaMethod { get; init; } = 1;

    /// <summary>
    /// 前景核心块边长
    /// </summary>
    public int TileSize { get; init; } = 512;

    /// <summary>
    /// 背景相减后的中值核边长，只允许 0/3/5
    /// </summary>
    public int MedianKSize { get; init; } = 0;

    /// <summary>
    /// 全图 NMS 后要求的最小全过阈方块边长，1 关闭
    /// </summary>
    public int SupportSize { get; init; } = 2;

    /// <summary>
    /// 高斯标准差，0 关闭；核半径 = ceil(3σ)
    /// </summary>
    public double GaussSigma { get; init; } = 1d;

    /// <summary>
    /// 门限倍数：块内 mean + std_ratio * sigma
    /// </summary>
    public double StdRatio { get; init; } = 6d;

    /// <summary>
    /// 稀疏 NMS 半径
    /// </summary>
    public int NmsRadius { get; init; } = 20;

    /// <summary>
    /// patch 半径，边长 2r+1
    /// </summary>
    public int PatchRadius { get; init; } = 5;

    /// <summary>
    /// 原图精定位搜索半径
    /// </summary>
    public int RefineRadius { get; init; } = 5;

    /// <summary>
    /// 列块/前景块并行线程数，0 自动，1 串行
    /// </summary>
    public int Workers { get; init; } = 0;

    internal LightMatchConfig ToLightMatchConfig() => new()
    {
        bg_sample_rows = BgSampleRows,
        sigma_method = SigmaMethod,
        tile_size = TileSize,
        median_ksize = MedianKSize,
        support_size = SupportSize,
        gauss_sigma = GaussSigma,
        std_ratio = StdRatio,
        nms_radius = NmsRadius,
        patch_radius = PatchRadius,
        refine_radius = RefineRadius,
        workers = Workers
    };

    public override object ToHtmlAnonymous() => new
    {
        BgSampleRows,
        SigmaMethod,
        TileSize,
        MedianKSize,
        SupportSize,
        GaussSigma,
        StdRatio,
        NmsRadius,
        PatchRadius,
        RefineRadius,
        Workers
    };
}

public static class LightMatchingEngineParamExtensions
{
    extension(AlgorithmEngineTypeEnum engine)
    {
        /// <summary>
        /// 按引擎枚举构造对应亮点匹配引擎参数（引擎专属参数取默认值，不读业务层设置）
        /// </summary>
        public LightMatchingEngineParam ToLightMatchingEngineParam() => new()
        {
            SampleSize = LightMatchingResult.DefaultSampleSize,
            Bandwidth = 6d,
            EngineParams = engine == AlgorithmEngineTypeEnum.AlgoCSharp ? new AlgoCvLightMatchingParams() : null
        };
    }

    extension(LightMatchingSetting setting)
    {
        /// <summary>
        /// 按传入引擎构造对应亮点匹配引擎参数（引擎专属参数由业务层 LightMatchingSetting 提供，错库参数由引擎入口 EngineParams.TryGet 硬失败兜底）
        /// </summary>
        public LightMatchingEngineParam ToLightMatchingEngineParam(AlgorithmEngineTypeEnum engine) => new()
        {
            SampleSize = setting.SampleSize,
            Bandwidth = setting.Bandwidth,
            EngineParams = engine == AlgorithmEngineTypeEnum.AlgoCSharp
                ? setting.AlgoCSharp.ToAlgoCvLightMatchingParams()
                : null
        };
    }
}

/// <summary>
/// 业务层设置 → 引擎参数转换（全字段拷贝，仿 YPixelSize 范式）
/// </summary>
public static class AlgoCSharpLightMatchingSettingExtensions
{
    internal static AlgoCvLightMatchingParams ToAlgoCvLightMatchingParams(this AlgoCSharpLightMatchingSetting setting) => new()
    {
        BgSampleRows = setting.BgSampleRows,
        SigmaMethod = setting.SigmaMethod,
        TileSize = setting.TileSize,
        MedianKSize = setting.MedianKSize,
        SupportSize = setting.SupportSize,
        GaussSigma = setting.GaussSigma,
        StdRatio = setting.StdRatio,
        NmsRadius = setting.NmsRadius,
        PatchRadius = setting.PatchRadius,
        RefineRadius = setting.RefineRadius,
        Workers = setting.Workers
    };
}