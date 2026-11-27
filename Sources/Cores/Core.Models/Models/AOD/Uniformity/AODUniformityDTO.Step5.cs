using CommunityToolkit.Mvvm.ComponentModel;
using Net.Utilities.Mapper.Interfaces;
using Net.Utilities.ScottPlot;
using Net.Utilities.ScottPlot.Interfaces;

namespace Core.Models.Models.AOD.Uniformity;

public sealed partial class AODUniformityDTO
{
    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<AODUniformityLevelItem> Levels { get; set; } = [];
}

public sealed partial class AODUniformityLevelItem : ObservableObject, ICloneable<AODUniformityLevelItem>
{
    [ObservableProperty]
    public partial double Level { get; set; }

    [ObservableProperty]
    public partial double CoefficientA { get; set; }

    [ObservableProperty]
    public partial double CoefficientB { get; set; }

    [ObservableProperty]
    public partial double BrightnessMinA { get; set; }

    [ObservableProperty]
    public partial double BrightnessMinB { get; set; }

    [ObservableProperty]
    public partial double[] SegmentMeansA { get; set; } = [];

    [ObservableProperty]
    public partial double[] SegmentMeansB { get; set; } = [];

    [ObservableProperty]
    public partial double[] ImageHorizontalProjectsB { get; set; } = [];

    [ObservableProperty]
    public partial double[] SmoothImageHorizontalProjectsB { get; set; } = [];

    [ObservableProperty]
    public partial double[] ImageHorizontalProjectsA { get; set; } = [];

    [ObservableProperty]
    public partial double[] SmoothImageHorizontalProjectsA { get; set; } = [];

    [ObservableProperty]
    public partial string RawImageFilePathB { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RawImageFilePathA { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double[] ResponseCoefficients { get; set; } = [];

    [ObservableProperty]
    public partial bool IsResponseAbnormal { get; set; }

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource GroupMeansPlotDataSource { get; set; } = new PlotDataSource();

    public AODUniformityLevelItem Clone() => new()
    {
        Level = Level,
        CoefficientA = CoefficientA,
        CoefficientB = CoefficientB,
        BrightnessMinA = BrightnessMinA,
        BrightnessMinB = BrightnessMinB,
        SegmentMeansA = [.. SegmentMeansA],
        SegmentMeansB = [.. SegmentMeansB],
        ImageHorizontalProjectsB = [.. ImageHorizontalProjectsB],
        SmoothImageHorizontalProjectsB = [.. SmoothImageHorizontalProjectsB],
        ImageHorizontalProjectsA = [.. ImageHorizontalProjectsA],
        SmoothImageHorizontalProjectsA = [.. SmoothImageHorizontalProjectsA],
        RawImageFilePathB = RawImageFilePathB,
        RawImageFilePathA = RawImageFilePathA,
        ResponseCoefficients = [.. ResponseCoefficients],
        IsResponseAbnormal = IsResponseAbnormal
    };
}