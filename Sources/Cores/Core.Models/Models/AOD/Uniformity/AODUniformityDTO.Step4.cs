using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Net.Utilities.Models.Geometries;

namespace Core.Models.Models.AOD.Uniformity;

public sealed partial class AODUniformityDTO
{
    [ObservableProperty]
    public partial IReadOnlyList<double> PrecompensationTemplateSnapshot { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<AODUniformitySaturationScanItem> SaturationScanItems { get; set; } = [];

    [ObservableProperty]
    public partial double SaturationCoefficient { get; set; }

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial Point? SaturationTriggerPoint { get; set; }

    [ObservableProperty]
    public partial RemappedLaserLightInformation[] RemappedLaserLightInformations { get; set; } = [];

    public double[] CreateIssuedWindow(IReadOnlyList<double> window)
    {
        var template = PrecompensationTemplateSnapshot;
        var mappings = PrescanAODWaveformProfileMappings;
        Guard.IsEqualTo(template.Count, mappings.Count);

        var templateLogsBySample = new double[window.Count];
        for (var groupIndex = 0; groupIndex < mappings.Count; groupIndex++)
        {
            var templateLog = Math.Log10(template[groupIndex]);
            foreach (var sampleIndex in mappings[groupIndex]) templateLogsBySample[sampleIndex] = templateLog;
        }

        var result = new double[window.Count];
        for (var sampleIndex = 0; sampleIndex < window.Count; sampleIndex++)
        {
            result[sampleIndex] = Math.Pow(10d, window[sampleIndex] + templateLogsBySample[sampleIndex]);
        }

        return result;
    }
}

public sealed record RemappedLaserLightInformation(double Level, double Coefficient);

public sealed record AODUniformitySaturationScanItem(double Coefficient, double[] ImageHorizontalProjects, double[] SmoothImageHorizontalProjects, double[] GroupMeans, string RawImageFilePath = "");