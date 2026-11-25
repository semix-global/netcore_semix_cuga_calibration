using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Stage;
using Core.Models.Models.Common.Pattern;
using Core.Models.Models.Setting;
using Net.Utilities.Calibration;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Models.Serializations;
using System.Collections.Concurrent;

namespace Core.Models.Models.Optics.ROOS;

public sealed partial class OpticsROOSCache : CalibrationCacheBase<OpticsROOSCache>
{
    [ObservableProperty]
    public partial MicroscopeLensInformation MicroscopeLensInformation { get; set; } = MicroscopeLensInformation.Default;

    [ObservableProperty]
    public partial CalChipSiteModelEnum CalChipSiteModelEnum { get; set; } = CalChipSiteModelEnum.HazeModel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item))]
    public partial ProductivityInformation ProductivityInformation { get; set; } = ProductivityInformation.Default;

    [Newtonsoft.Json.JsonConverter(typeof(DictionaryConverter<ProductivityInformation, OpticsROOSCacheItem>))]
    public ConcurrentDictionary<ProductivityInformation, OpticsROOSCacheItem> Items { get; init; } = [];

    [Newtonsoft.Json.JsonIgnore]
    public OpticsROOSCacheItem Item => Items.GetOrAdd(ProductivityInformation, _ => new OpticsROOSCacheItem());

    [ObservableProperty]
    public partial double VerifyThreshold { get; set; }

    [ObservableProperty]
    public partial double ExtendCoefficient { get; set; } = 1.05;

    [ObservableProperty]
    public partial double ROOSExtendPixel { get; set; } = 15;

    [ObservableProperty]
    public partial AlgorithmEngineTypeEnum AlgorithmEngineTypeEnum { get; set; } = AlgorithmEngineTypeEnum.HAlgorithm;

    /// <summary>拟合 r² 门槛: 低于该值视为多段函数混段污染, 标定失败</summary>
    [ObservableProperty]
    public partial double FitRSquaredThreshold { get; set; } = 0.99;

    /// <summary>拟合残差门槛 (pix): 初拟合 |y - ŷ| 大于该值的点视为误识别, 剔除后重拟合. 0 关闭</summary>
    [ObservableProperty]
    public partial double FitResidualThreshold { get; set; } = 3d;

    /// <summary>ROOS 引擎参数设置（仿模板匹配范式, 业务层 Cache 增设）, 供 ROOSSettingUserControl 绑定</summary>
    public ROOSSetting ROOSSetting { get; set; } = new();

    public override OpticsROOSCache Clone() => new()
    {
        MicroscopeLensInformation = MicroscopeLensInformation,
        CalChipSiteModelEnum = CalChipSiteModelEnum,
        ProductivityInformation = ProductivityInformation,
        Items = new ConcurrentDictionary<ProductivityInformation, OpticsROOSCacheItem>(Items.Select(t => new KeyValuePair<ProductivityInformation, OpticsROOSCacheItem>(t.Key, t.Value.Clone()))),
        VerifyThreshold = VerifyThreshold,
        ExtendCoefficient = ExtendCoefficient,
        ROOSExtendPixel = ROOSExtendPixel,
        AlgorithmEngineTypeEnum = AlgorithmEngineTypeEnum,
        FitRSquaredThreshold = FitRSquaredThreshold,
        FitResidualThreshold = FitResidualThreshold,
        ROOSSetting = ROOSSetting.Clone(),
        Id = Id,
        Expiration = Expiration
    };
}

public sealed partial class OpticsROOSCacheItem : CalibrationCacheBase<OpticsROOSCacheItem>
{
    [ObservableProperty]
    public partial LaserLightInformation LaserLightInformation { get; set; } = LaserLightInformation.Default;

    [ObservableProperty]
    public partial CIBInformation CIBInformation { get; set; } = CIBInformation.Default;

    [ObservableProperty]
    public partial CIBConfiguration CIBConfiguration { get; set; } = new();

    [ObservableProperty]
    public partial OpticsConfiguration OpticsConfiguration { get; set; } = new();

    [ObservableProperty]
    public partial Point FindBFMachinePosition { get; set; }

    #region Image Param

    [ObservableProperty]
    public partial int ImageWidth { get; set; } = 1000;

    /// <summary>
    /// 图像全高（未裁）
    /// </summary>
    [ObservableProperty]
    public partial double OriginImageYPixelHeight { get; set; }

    [ObservableProperty]
    public partial double IdealImageYUmHeight { get; set; }

    [ObservableProperty]
    public partial double IdealImageYPixelHeight { get; set; }

    #endregion

    #region ROOS Motor

    [ObservableProperty]
    public partial double CurrentConfigROOSPos { get; set; }

    [ObservableProperty]
    public partial double StartROOSPos { get; set; }

    [ObservableProperty]
    public partial double StepROOSPos { get; set; }

    [ObservableProperty]
    public partial double StopROOSPos { get; set; }

    #endregion

    [ObservableProperty]
    public partial double ROOSAlignOffsetThreshold { get; set; } = 1d;

    public override OpticsROOSCacheItem Clone() => new()
    {
        LaserLightInformation = LaserLightInformation,
        CIBInformation = CIBInformation,
        CIBConfiguration = CIBConfiguration,
        OpticsConfiguration = OpticsConfiguration,
        FindBFMachinePosition = FindBFMachinePosition,
        ImageWidth = ImageWidth,
        OriginImageYPixelHeight = OriginImageYPixelHeight,
        IdealImageYUmHeight = IdealImageYUmHeight,
        IdealImageYPixelHeight = IdealImageYPixelHeight,
        CurrentConfigROOSPos = CurrentConfigROOSPos,
        StartROOSPos = StartROOSPos,
        StepROOSPos = StepROOSPos,
        StopROOSPos = StopROOSPos,
        ROOSAlignOffsetThreshold = ROOSAlignOffsetThreshold,
        Id = Id,
        Expiration = Expiration
    };
}