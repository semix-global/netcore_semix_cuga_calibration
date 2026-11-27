using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Extensions;
using Core.Models.Models.Common.AODWaveform;
using Core.Models.Models.Common.Pattern;
using Core.Wcf.Models.Laser;
using Cuga.Data.DataStruct.Optics;
using Local.SQL.Cache.Providers.Bases;
using Net.Utilities.Algorithms.Modules;
using Net.Utilities.Mapper.Interfaces;

namespace Core.Models.Models.AOD.Uniformity;

[CacheVersion("2.0.0")]
public sealed partial class AODUniformityDTO : CalibrationDTOBase<AODUniformityDTO>, IAdaptTo<CalibrationLaserAODUniformityItemV1>
{
    [ObservableProperty]
    public partial ProductivityInformation ProductivityInformation { get; set; } = ProductivityInformation.Default;

    [ObservableProperty]
    public partial IReadOnlyList<AODUniformityItem> Items { get; set; } = [];

    [ObservableProperty]
    public partial AODUniformityItem Item { get; set; } = new();

    public double[] GetGroupMeans(IReadOnlyList<double> smoothed) =>
        [.. ToLogImage([.. ImageHorizontalProjectMappings.Select(indexes => indexes.Average(index => smoothed[index]))])];

    private static double[] ToLogImage(double[] liner) => [.. liner.Select(t => 128d * Math.Log(t, 2d) + 1500d)];

    #region Mapper

    public override AODUniformityDTO Clone() => new()
    {
        ProductivityInformation = ProductivityInformation.Clone(),
        StartWindowItem = StartWindowItem.Clone(),
        StopWindowItem = StopWindowItem.Clone(),
        MappingWindowItem = MappingWindowItem.Clone(),
        Mappings = [.. Mappings.Select(t => t.Clone())],
        ImageHorizontalProjectMappings = [.. ImageHorizontalProjectMappings.Select<int[], int[]>(t => [.. t])],
        PrescanAODWaveformProfileMappings = [.. PrescanAODWaveformProfileMappings.Select<int[], int[]>(t => [.. t])],
        PrescanAODWaveformCount = PrescanAODWaveformCount,
        PrecompensationTemplateSnapshot = [.. PrecompensationTemplateSnapshot],
        SaturationCoefficient = SaturationCoefficient,
        SaturationTriggerPoint = SaturationTriggerPoint,
        SaturationScanItems = [.. SaturationScanItems.Select(t => new AODUniformitySaturationScanItem(t.Coefficient, [.. t.ImageHorizontalProjects], [.. t.SmoothImageHorizontalProjects], [.. t.GroupMeans], t.RawImageFilePath))],
        RemappedLaserLightInformations = [.. RemappedLaserLightInformations],
        Levels = [.. Levels.Select(t => t.Clone())],
        Items = [.. Items.Select(t => t.Clone())],
        Item = Item.Clone(),
        VerifyItems = [.. VerifyItems.Select(t => t.Clone())],
        VerifyItem = VerifyItem.Clone(),
        IsCalibrated = IsCalibrated,
        IsVerified = IsVerified,
        IsRequiredSelfCheck = IsRequiredSelfCheck,
        Id = Id,
        Expiration = Expiration
    };

    public CalibrationLaserAODUniformityItemV1 AdaptTo()
    {
        return new CalibrationLaserAODUniformityItemV1
        {
            CgNIOITypeEnum = ProductivityInformation != ProductivityInformation.Default ? ProductivityInformation.OpticsIlluminationModeEnum.ToCgNIOITypeEnum() : CgNIOIType.ErrorCgNIOIType,
            CgMagTypeEnum = ProductivityInformation != ProductivityInformation.Default ? ProductivityInformation.AdaptTo().Mag.ToCgMagTypeEnum() : CgMagTypeEnum.ErrorCgMagTypeEnum,
            Items =
            [
                .. Items.Select(t => new CalibrationLaserAODUniformityItemV1.Item
                {
                    Coefficient = t.LaserLightInformation.Coefficient,
                    OpticsPolarizationModeEnumMeasurePowers = [.. t.OpticsPolarizationModeEnumMeasurePowers.Select(pair => new KeyValuePair<CgPolarizationTypeEnum, double>(pair.Key.ToCgPolarizationTypeEnum(), pair.Value))],
                    OpticsPolarizationModeEnum = t.OpticsPolarizationModeEnum.ToCgPolarizationTypeEnum(),
                    Uniformities = [.. t.Window]
                })
            ],
            IsCalibrated = IsCalibrated,
            IsVerified = IsVerified,
            IsRequiredCalibrate = IsRequiredSelfCheck
        };
    }

    #endregion Mapper
}

public abstract partial class CaptureBase : ObservableObject
{
    [ObservableProperty]
    public partial IReadOnlyList<double> Window { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<double> ImageHorizontalProjects { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<double> SmoothImageHorizontalProjects { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<PrescanAODWaveformProfile> PrescanAODWaveformProfiles { get; set; } = [];

    [ObservableProperty]
    public partial string RawImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ImageFilePath { get; set; } = string.Empty;

    public void Smooth() => SmoothImageHorizontalProjects = Filter.MovMean([.. ImageHorizontalProjects], 31);

    protected void CopyBaseTo(CaptureBase instance)
    {
        instance.PrescanAODWaveformProfiles = [.. PrescanAODWaveformProfiles.Select(t => t.Clone())];
        instance.Window = [.. Window];
        instance.ImageHorizontalProjects = [.. ImageHorizontalProjects];
        instance.SmoothImageHorizontalProjects = [.. SmoothImageHorizontalProjects];
        instance.RawImageFilePath = RawImageFilePath;
        instance.ImageFilePath = ImageFilePath;
    }
}
