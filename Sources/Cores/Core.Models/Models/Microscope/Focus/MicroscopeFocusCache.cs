using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Recipe.Wafer;
using Core.Models.Models.Common.Pattern;
using Core.Models.Models.Setting;
using Net.Utilities.Calibration;
using Net.Utilities.DataAnnotations;
using Net.Utilities.Models.Enums.Maths;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Models.Serializations;
using System.Collections.Concurrent;

namespace Core.Models.Models.Microscope.Focus;

public sealed partial class MicroscopeFocusCache : CalibrationCacheBase<MicroscopeFocusCache>
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item))]
    public partial MicroscopeLensInformation MicroscopeLensInformation { get; set; } = MicroscopeLensInformation.Default;

    [Comparison(1d, NumberComparisonTypeEnum.GreaterThanOrEqual, ErrorMessage = "Threshold: ")]
    public double Threshold
    {
        get;
        set => SetProperty(ref field, value, validate: true);
    } = 50;

    [ObservableProperty]
    public partial double VerifyResultError { get; set; }

    [ObservableProperty]
    public partial double VerifyResultQuality { get; set; }

    [ObservableProperty]
    public partial int ParfocalThreshold { get; set; }

    [ObservableProperty]
    public partial AlgorithmEngineTypeEnum AlgorithmEngineTypeEnum { get; set; } = AlgorithmEngineTypeEnum.HAlgorithm;

    /// <summary>清晰度引擎参数设置（仿模板匹配范式，业务层 Cache 增设），供 FocusSettingUserControl 绑定</summary>
    public FocusSetting FocusSetting { get; set; } = new();

    [Newtonsoft.Json.JsonConverter(typeof(DictionaryConverter<MicroscopeLensInformation, MicroscopeFocusCacheItem>))]
    public ConcurrentDictionary<MicroscopeLensInformation, MicroscopeFocusCacheItem> Items { get; init; } = [];

    [Newtonsoft.Json.JsonIgnore]
    public MicroscopeFocusCacheItem Item => Items.GetOrAdd(MicroscopeLensInformation, _ => new MicroscopeFocusCacheItem());

    public (bool IsSuccess, string ErrorMessage) CalibrationVerify()
    {
        ClearErrors();
        ValidateProperty(Threshold, nameof(Threshold));
        var (isSuccess, errorMessage) = Item.CacheItemVerify();

        if (HasErrors == false) return (isSuccess, errorMessage);

        var cacheErrorMessage = string.Join(Environment.NewLine, GetErrors());

        return (false, isSuccess ? cacheErrorMessage : $"{cacheErrorMessage}{Environment.NewLine}{errorMessage}");
    }

    public override MicroscopeFocusCache Clone() => new()
    {
        MicroscopeLensInformation = MicroscopeLensInformation.Clone(),
        VerifyResultError = VerifyResultError,
        VerifyResultQuality = VerifyResultQuality,
        Threshold = Threshold,
        ParfocalThreshold = ParfocalThreshold,
        AlgorithmEngineTypeEnum = AlgorithmEngineTypeEnum,
        FocusSetting = FocusSetting.Clone(),
        Items = new ConcurrentDictionary<MicroscopeLensInformation, MicroscopeFocusCacheItem>(Items.Select(t => new KeyValuePair<MicroscopeLensInformation, MicroscopeFocusCacheItem>(t.Key.Clone(), t.Value.Clone()))),
        Id = Id,
        Expiration = Expiration
    };
}

public sealed partial class MicroscopeFocusCacheItem : CalibrationCacheBase<MicroscopeFocusCacheItem>
{
    [ObservableProperty]
    public partial WaferMaskTypeEnum WaferMaskTypeEnum { get; set; } = WaferMaskTypeEnum.Undefined;

    [ObservableProperty]
    public partial Point FindFocusPosition { get; set; }

    [Comparison(3000d, NumberComparisonTypeEnum.GreaterThanOrEqual, ErrorMessage = "FindFocusMin: ")]
    public double StartECS
    {
        get;
        set => SetProperty(ref field, value, validate: true);
    } = 3000;

    [Comparison(10000d, NumberComparisonTypeEnum.LessThanOrEqual, ErrorMessage = "FindFocusMax: ")]
    public double StopECS
    {
        get;
        set => SetProperty(ref field, value, validate: true);
    } = 10000;

    [ComparisonRange(1d, 100d, NumberComparisonRangeTypeEnum.ClosedInterval, ErrorMessage = "FindFocusInterval: ")]
    public double StepECS
    {
        get;
        set => SetProperty(ref field, value, validate: true);
    } = 5;

    [ObservableProperty]
    [Comparison(1d, NumberComparisonTypeEnum.GreaterThanOrEqual, ErrorMessage = "SetVoltageAfErrorThreshold: ")]
    public partial double SetVoltageAfErrorThreshold { get; set; }

    public (bool IsSuccess, string ErrorMessage) CacheItemVerify()
    {
        ClearErrors();
        ValidateProperty(StartECS, nameof(StartECS));
        ValidateProperty(StopECS, nameof(StopECS));
        ValidateProperty(StepECS, nameof(StepECS));
        ValidateProperty(SetVoltageAfErrorThreshold, nameof(SetVoltageAfErrorThreshold));

        return HasErrors ? (false, string.Join(Environment.NewLine, GetErrors())) : (true, string.Empty);
    }

    public override MicroscopeFocusCacheItem Clone() => new()
    {
        WaferMaskTypeEnum = WaferMaskTypeEnum,
        FindFocusPosition = FindFocusPosition,
        StartECS = StartECS,
        StopECS = StopECS,
        StepECS = StepECS,
        SetVoltageAfErrorThreshold = SetVoltageAfErrorThreshold,
        Id = Id,
        Expiration = Expiration
    };
}