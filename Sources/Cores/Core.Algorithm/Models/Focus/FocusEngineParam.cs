using Core.Models.Enums.Algorithm;
using Core.Models.Models.Setting;
using Net.Utilities.Calibration;

namespace Core.Algorithm.Models.Focus;

/// <summary>
/// 清晰度评价引擎参数
/// </summary>
public sealed class FocusEngineParam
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
/// AlgoCv 清晰度评价引擎参数（转换层：不直接暴露底层 mode 字符串）
/// </summary>
public sealed class AlgoCvFocusParams : EngineParams
{
    /// <summary>
    /// 清晰度评价模式
    /// </summary>
    public AlgorithmFocusModeEnum Mode { get; init; } = AlgorithmFocusModeEnum.Tenengrad;

    public override object ToHtmlAnonymous() => new
    {
        Mode
    };
}

public static class FocusEngineParamExtensions
{
    extension(AlgorithmEngineTypeEnum engine)
    {
        /// <summary>
        /// 按引擎枚举构造对应清晰度引擎参数（引擎专属参数取默认值，不读业务层设置）
        /// </summary>
        public FocusEngineParam ToFocusEngineParam() => new()
        {
            EngineParams = engine == AlgorithmEngineTypeEnum.AlgoCSharp ? new AlgoCvFocusParams() : null
        };
    }

    extension(FocusSetting setting)
    {
        /// <summary>
        /// 按传入引擎构造对应清晰度引擎参数（引擎专属参数由业务层 FocusSetting 提供，错库参数由引擎入口 EngineParams.TryGet 硬失败兜底）
        /// </summary>
        public FocusEngineParam ToFocusEngineParam(AlgorithmEngineTypeEnum engine) => new()
        {
            EngineParams = engine == AlgorithmEngineTypeEnum.AlgoCSharp
                ? setting.AlgoCSharp.ToAlgoCvFocusParams()
                : null
        };
    }
}

/// <summary>
/// 业务层设置 → 引擎参数转换（全字段拷贝）
/// </summary>
public static class AlgoCSharpFocusSettingExtensions
{
    internal static AlgoCvFocusParams ToAlgoCvFocusParams(this AlgoCSharpFocusSetting setting) => new()
    {
        Mode = setting.Mode
    };
}