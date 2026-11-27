using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Optics;
using Core.Models.Models.Common.Pattern;
using Net.Utilities.Mapper.Interfaces;
using Net.Utilities.Models.Serializations;
using Net.Utilities.ScottPlot;
using Net.Utilities.ScottPlot.Interfaces;
using System.Collections.Concurrent;

namespace Core.Models.Models.AOD.Uniformity;

public sealed partial class AODUniformityItem : ObservableObject, ICloneable<AODUniformityItem>
{
    [ObservableProperty]
    public partial LaserLightInformation LaserLightInformation { get; set; } = LaserLightInformation.Default;

    [Newtonsoft.Json.JsonIgnore]
    public double Level => LaserLightInformation.Level;

    [ObservableProperty]
    public partial OpticsPolarizationModeEnum OpticsPolarizationModeEnum { get; set; }

    [ObservableProperty]
    [Newtonsoft.Json.JsonConverter(typeof(DictionaryConverter<OpticsPolarizationModeEnum, double>))]
    public partial ConcurrentDictionary<OpticsPolarizationModeEnum, double> OpticsPolarizationModeEnumMeasurePowers { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<Round> CoarseRounds { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<Round> RefineRounds { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<double> Window { get; set; } = [];

    [ObservableProperty]
    public partial double TargetPMTValue { get; set; }

    [ObservableProperty]
    public partial double Flatness { get; set; }

    [ObservableProperty]
    public partial bool IsCoarseConverged { get; set; }

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource CoarsePlotDataSource { get; set; } = new PlotDataSource();

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource RefinePlotDataSource { get; set; } = new PlotDataSource();

    public AODUniformityItem()
    {
        AODUniformityDTO.ConfigurePhasePlotDataSource(CoarsePlotDataSource);
        AODUniformityDTO.ConfigurePhasePlotDataSource(RefinePlotDataSource);
    }

    #region Mapper

    public AODUniformityItem Clone() => new()
    {
        LaserLightInformation = LaserLightInformation.Clone(),
        OpticsPolarizationModeEnum = OpticsPolarizationModeEnum,
        OpticsPolarizationModeEnumMeasurePowers = new ConcurrentDictionary<OpticsPolarizationModeEnum, double>(OpticsPolarizationModeEnumMeasurePowers.Select(t => new KeyValuePair<OpticsPolarizationModeEnum, double>(t.Key, t.Value))),
        CoarseRounds = [.. CoarseRounds.Select(t => t.Clone())],
        RefineRounds = [.. RefineRounds.Select(t => t.Clone())],
        Window = [.. Window],
        TargetPMTValue = TargetPMTValue,
        Flatness = Flatness,
        IsCoarseConverged = IsCoarseConverged
    };

    #endregion Mapper

    public sealed partial class Round : CaptureBase, ICloneable<Round>
    {
        [ObservableProperty]
        public partial double[] GroupMeans { get; set; } = [];

        [ObservableProperty]
        public partial bool IsOk { get; set; }

        [ObservableProperty]
        public partial double Flatness { get; set; }

        [ObservableProperty]
        public partial double MaxError { get; set; }

        [ObservableProperty]
        public partial double MaximumGroupMean { get; set; }

        [ObservableProperty]
        public partial double MinimumGroupMean { get; set; }

        [ObservableProperty]
        public partial double Coefficient { get; set; }

        [ObservableProperty]
        public partial int RetryTimes { get; set; }

        [ObservableProperty]
        [Newtonsoft.Json.JsonIgnore]
        public partial bool IsBest { get; set; }

        public Round Clone()
        {
            var instance = new Round();

            CopyBaseTo(instance);
            instance.GroupMeans = [.. GroupMeans];
            instance.IsOk = IsOk;
            instance.Flatness = Flatness;
            instance.MaxError = MaxError;
            instance.MaximumGroupMean = MaximumGroupMean;
            instance.MinimumGroupMean = MinimumGroupMean;
            instance.Coefficient = Coefficient;
            instance.RetryTimes = RetryTimes;
            instance.IsBest = IsBest;

            return instance;
        }
    }
}