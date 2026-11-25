using algocv_sharp;
using Core.Models.Models.Setting;
using Net.Utilities.Calibration;

namespace Core.Algorithm.Models.ROOS;

/// <summary>
/// ROOS 亮条边缘定位引擎参数
/// </summary>
public sealed class ROOSEngineParam
{
    /// <summary>
    /// 算法库独有的参数
    /// </summary>
    public EngineParams? EngineParams { get; init; }

    public object ToHtmlAnonymous() => new
    {
        EngineParams = EngineParams?.ToHtmlAnonymous()
    };
}

/// <summary>
/// AlgoCv ROOS 引擎参数（转换层: 不直接暴露底层 RossConfig 结构体; 底层命名有误, 实际为 ROOS）
/// </summary>
public sealed class AlgoCvROOSParams : EngineParams
{
    /// <summary>
    /// 主定位与逐窗统计的窗高
    /// </summary>
    public int RefWin { get; init; } = 64;

    /// <summary>
    /// 中值窗宽, 正奇数; 1 表示不滤波
    /// </summary>
    public int MedWin { get; init; } = 5;

    /// <summary>
    /// 边缘距画幅首末列的最小列数
    /// </summary>
    public int BorderPx { get; init; } = 1;

    /// <summary>
    /// 逐窗搜索半宽
    /// </summary>
    public int SearchRadiusPx { get; init; } = 30;

    /// <summary>
    /// 主剖面两沿间距下限; 0 关闭
    /// </summary>
    public double MinEdgeGapPx { get; init; } = 10d;

    /// <summary>
    /// 逐窗接受比例下限
    /// </summary>
    public double MinAcceptRatio { get; init; } = 0.5;

    /// <summary>
    /// 去趋势残差上限, 像素
    /// </summary>
    public double MaxResidualPx { get; init; } = 2d;

    /// <summary>
    /// 转为底库 RossConfig（底层命名有误, 实际为 ROOS）
    /// </summary>
    internal RossConfig ToRossConfig() => new()
    {
        ref_win = RefWin,
        med_win = MedWin,
        border_px = BorderPx,
        search_radius_px = SearchRadiusPx,
        min_edge_gap_px = MinEdgeGapPx,
        min_accept_ratio = MinAcceptRatio,
        max_residual_px = MaxResidualPx
    };

    public override object ToHtmlAnonymous() => new
    {
        RefWin,
        MedWin,
        BorderPx,
        SearchRadiusPx,
        MinEdgeGapPx,
        MinAcceptRatio,
        MaxResidualPx
    };
}

public static class ROOSEngineParamExtensions
{
    extension(AlgorithmEngineTypeEnum engine)
    {
        /// <summary>
        /// 按引擎枚举构造对应 ROOS 引擎参数（引擎专属参数取默认值, 不读业务层设置）
        /// </summary>
        public ROOSEngineParam ToROOSEngineParam() => new()
        {
            EngineParams = engine == AlgorithmEngineTypeEnum.AlgoCSharp ? new AlgoCvROOSParams() : null
        };
    }

    extension(ROOSSetting setting)
    {
        /// <summary>
        /// 按传入引擎构造对应 ROOS 引擎参数（引擎专属参数由业务层 ROOSSetting 提供, 错库参数由引擎入口 EngineParams.TryGet 硬失败兜底）
        /// </summary>
        public ROOSEngineParam ToROOSEngineParam(AlgorithmEngineTypeEnum engine) => new()
        {
            EngineParams = engine == AlgorithmEngineTypeEnum.AlgoCSharp
                ? setting.AlgoCSharp.ToAlgoCvROOSParams()
                : null
        };
    }
}

/// <summary>
/// 业务层设置 → 引擎参数转换（全字段拷贝）
/// </summary>
public static class AlgoCSharpROOSSettingExtensions
{
    internal static AlgoCvROOSParams ToAlgoCvROOSParams(this AlgoCSharpROOSSetting setting) => new()
    {
        RefWin = setting.RefWin,
        MedWin = setting.MedWin,
        BorderPx = setting.BorderPx,
        SearchRadiusPx = setting.SearchRadiusPx,
        MinEdgeGapPx = setting.MinEdgeGapPx,
        MinAcceptRatio = setting.MinAcceptRatio,
        MaxResidualPx = setting.MaxResidualPx
    };
}