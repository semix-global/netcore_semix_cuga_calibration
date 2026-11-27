using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models.Common.Pattern;
using Net.Utilities.Models.Geometries;

namespace Core.Models.Models.AOD.Uniformity;

public sealed partial class AODUniformityCache : CalibrationCacheBase<AODUniformityCache>
{
    [ObservableProperty]
    public partial ProductivityInformation ProductivityInformation { get; set; } = ProductivityInformation.Default;

    [ObservableProperty]
    public partial IReadOnlyList<LaserLightInformation> LaserLightInformations { get; set; } = [];

    [ObservableProperty]
    public partial MicroscopeLensInformation MicroscopeLensInformation { get; set; } = MicroscopeLensInformation.Default;

    [ObservableProperty]
    public partial CIBInformation CIBInformation { get; set; } = CIBInformation.Default;

    [ObservableProperty]
    public partial OpticsConfiguration OpticsConfiguration { get; set; } = new();

    [ObservableProperty]
    public partial CIBConfiguration CIBConfiguration { get; set; } = new();

    [ObservableProperty]
    public partial Point HazeFindBFMachinePosition { get; set; }

    [ObservableProperty]
    public partial int ImageWidth { get; set; } = 1000;

    [ObservableProperty]
    public partial int ImageHorizontalProjectsSegmentCount { get; set; } = 200;

    [ObservableProperty]
    public partial int ImageHorizontalProjectsSkipCount { get; set; }

    [ObservableProperty]
    public partial int ImageHorizontalProjectsSkipLastCount { get; set; }

    [ObservableProperty]
    public partial int CoarseCalibratingRetryTimes { get; set; } = 20;

    [ObservableProperty]
    public partial int RefineNoImprovementRetryTimes { get; set; } = 5;

    [ObservableProperty]
    public partial double TargetThreshold { get; set; } = 10d;

    [ObservableProperty]
    public partial double VerifyFlatnessThreshold { get; set; } = 20d;

    [ObservableProperty]
    public partial int PrescanAODWaveformProfileSegmentCount { get; set; } = 20;

    [ObservableProperty]
    public partial double SaturationScanStart { get; set; } = 0.8;

    [ObservableProperty]
    public partial double SaturationScanStep { get; set; } = 0.01;

    [ObservableProperty]
    public partial double SaturationScanUpper { get; set; } = 0.9;

    [ObservableProperty]
    public partial double AttenuationDelta { get; set; } = 0.05;

    [ObservableProperty]
    public partial double MinimumLevelCoefficient { get; set; }

    [ObservableProperty]
    public partial double WaitTime { get; set; } = 3d;

    [ObservableProperty]
    public partial double InitialStepCoefficient { get; set; } = 1d;

    [ObservableProperty]
    public partial double OvershootStepShrinkCoefficient { get; set; } = 0.5;

    public override AODUniformityCache Clone() => new()
    {
        ProductivityInformation = ProductivityInformation.Clone(),
        LaserLightInformations = [.. LaserLightInformations.Select(t => t.Clone())],
        MicroscopeLensInformation = MicroscopeLensInformation.Clone(),
        CIBInformation = CIBInformation.Clone(),
        OpticsConfiguration = OpticsConfiguration.Clone(),
        CIBConfiguration = CIBConfiguration.Clone(),
        HazeFindBFMachinePosition = HazeFindBFMachinePosition,
        ImageWidth = ImageWidth,
        TargetThreshold = TargetThreshold,
        VerifyFlatnessThreshold = VerifyFlatnessThreshold,
        ImageHorizontalProjectsSegmentCount = ImageHorizontalProjectsSegmentCount,
        ImageHorizontalProjectsSkipCount = ImageHorizontalProjectsSkipCount,
        ImageHorizontalProjectsSkipLastCount = ImageHorizontalProjectsSkipLastCount,
        CoarseCalibratingRetryTimes = CoarseCalibratingRetryTimes,
        RefineNoImprovementRetryTimes = RefineNoImprovementRetryTimes,
        PrescanAODWaveformProfileSegmentCount = PrescanAODWaveformProfileSegmentCount,
        SaturationScanStart = SaturationScanStart,
        SaturationScanStep = SaturationScanStep,
        SaturationScanUpper = SaturationScanUpper,
        AttenuationDelta = AttenuationDelta,
        MinimumLevelCoefficient = MinimumLevelCoefficient,
        WaitTime = WaitTime,
        InitialStepCoefficient = InitialStepCoefficient,
        OvershootStepShrinkCoefficient = OvershootStepShrinkCoefficient,
        Id = Id,
        Expiration = Expiration
    };
}