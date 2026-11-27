using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models.Common.Pattern;
using Net.Utilities.Mapper.Interfaces;

namespace Core.Models.Models.AOD.Uniformity;

public sealed partial class AODUniformityDTO
{
    [ObservableProperty]
    public partial IReadOnlyList<AODUniformityVerifyItem> VerifyItems { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial AODUniformityVerifyItem VerifyItem { get; set; } = new();
}

public sealed partial class AODUniformityVerifyItem : CaptureBase, ICloneable<AODUniformityVerifyItem>
{
    [ObservableProperty]
    public partial LaserLightInformation LowerLaserLightInformation { get; set; } = LaserLightInformation.Default;

    [ObservableProperty]
    public partial LaserLightInformation UpperLaserLightInformation { get; set; } = LaserLightInformation.Default;

    [ObservableProperty]
    public partial double MiddleCoefficient { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<double> GroupMeans { get; set; } = [];

    [ObservableProperty]
    public partial double Flatness { get; set; }

    [ObservableProperty]
    public partial bool IsPassed { get; set; }

    public string LevelPair => $"L{LowerLaserLightInformation.Level}-L{UpperLaserLightInformation.Level}";

    #region Mapper

    public AODUniformityVerifyItem Clone()
    {
        var instance = new AODUniformityVerifyItem
        {
            LowerLaserLightInformation = LowerLaserLightInformation.Clone(),
            UpperLaserLightInformation = UpperLaserLightInformation.Clone()
        };

        CopyBaseTo(instance);
        instance.MiddleCoefficient = MiddleCoefficient;
        instance.GroupMeans = [.. GroupMeans];
        instance.Flatness = Flatness;
        instance.IsPassed = IsPassed;

        return instance;
    }

    #endregion Mapper
}