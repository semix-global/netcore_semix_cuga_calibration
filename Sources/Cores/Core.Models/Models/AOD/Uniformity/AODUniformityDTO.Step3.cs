using CommunityToolkit.Mvvm.ComponentModel;
using MathNet.Numerics;
using Net.Utilities.Algorithms.Extensions;
using Net.Utilities.Algorithms.Modules;
using Net.Utilities.Helpers.Extensions;
using Net.Utilities.Mapper.Interfaces;
using Net.Utilities.Models.Geometries;

namespace Core.Models.Models.AOD.Uniformity;

public sealed partial class AODUniformityDTO
{
    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial WindowItem StartWindowItem { get; set; } = new();

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial WindowItem StopWindowItem { get; set; } = new();

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial WindowItem MappingWindowItem { get; set; } = new();

    [Newtonsoft.Json.JsonIgnore]
    public bool IsReverse => StartWindowItem.HorizontalProjectMinPixel > StopWindowItem.HorizontalProjectMinPixel;

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<Mapping> Mappings { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<int[]> ImageHorizontalProjectMappings { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IReadOnlyList<int[]> PrescanAODWaveformProfileMappings { get; set; } = [];

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial int PrescanAODWaveformCount { get; set; }

    public partial class WindowItem : CaptureBase, ICloneable<WindowItem>
    {
        [ObservableProperty]
        public partial int HorizontalProjectMinPixel { get; set; }

        [ObservableProperty]
        public partial IReadOnlyList<int> HorizontalProjectMinPixels { get; set; } = [];

        public void CalculateHorizontalProjectMinPixel(int segmentCount)
        {
            Smooth();
            var vShapeWindowBySegments = Generate.LinearVShapeWindowBySegments(
                1d,
                0d,
                segmentCount,
                Generate.LinearRangeInt32(0, segmentCount - 1),
                ImageHorizontalProjects.Count);
            var startIndex = vShapeWindowBySegments.Regions[0].VMiddleIndex;
            var stopIndex = vShapeWindowBySegments.Regions[^1].VMiddleIndex;

            var (indexes, _) = Extremumor.FindMinima(SmoothImageHorizontalProjects.ToPoints());
            HorizontalProjectMinPixel = indexes
                .Where(t => startIndex <= t && t <= stopIndex)
                .OrderBy(t => SmoothImageHorizontalProjects[t])
                .First();
        }

        public void CalculateHorizontalProjectMinPixels(IReadOnlyList<(int VStartIndex, int VMiddleIndex, int VStopIndex)> regions, IReadOnlyList<Point> prescanToImageIndexMappings)
        {
            Smooth();
            var (indexes, _) = Extremumor.FindMinima(SmoothImageHorizontalProjects.ToPoints());

            HorizontalProjectMinPixels = regions
                .Select(t =>
                {
                    var (vStartIndex, vMiddleIndex, vStopIndex) = t;

                    return (VStartIndex: (int)Math.Clamp(Math.Floor(prescanToImageIndexMappings[vStartIndex].Y), 0, ImageHorizontalProjects.Count - 1),
                        VMiddleIndex: (int)Math.Clamp(Math.Round(prescanToImageIndexMappings[vMiddleIndex].Y), 0, ImageHorizontalProjects.Count - 1),
                        VStopIndex: (int)Math.Clamp(Math.Ceiling(prescanToImageIndexMappings[vStopIndex].Y), 0, ImageHorizontalProjects.Count - 1));
                })
                .Select(t =>
                {
                    var (startIndex, _, stopIndex) = t;

                    return indexes
                        .Where(tt => startIndex <= tt && tt <= stopIndex)
                        .OrderBy(tt => SmoothImageHorizontalProjects[tt])
                        .First();
                })
                .ToArray();
        }

        protected virtual WindowItem CreateInstance() => new();

        public WindowItem Clone()
        {
            var instance = CreateInstance();

            CopyBaseTo(instance);
            instance.HorizontalProjectMinPixel = HorizontalProjectMinPixel;
            instance.HorizontalProjectMinPixels = [.. HorizontalProjectMinPixels];

            return instance;
        }
    }

    public sealed partial class Mapping : ObservableObject, ICloneable<Mapping>
    {
        [ObservableProperty]
        public partial bool IsNotLinearSpline { get; set; }

        [ObservableProperty]
        public partial int ImageHorizontalProjectIndex { get; set; }

        [ObservableProperty]
        public partial double LinearSplineMappingIndex { get; set; }

        [Newtonsoft.Json.JsonIgnore]
        public int MappingIndex => (int)Math.Round(LinearSplineMappingIndex, MidpointRounding.AwayFromZero);

        [ObservableProperty]
        public partial IReadOnlyList<int> MappingIndices { get; set; } = [];

        public Mapping Clone() => new()
        {
            IsNotLinearSpline = IsNotLinearSpline,
            ImageHorizontalProjectIndex = ImageHorizontalProjectIndex,
            LinearSplineMappingIndex = LinearSplineMappingIndex,
            MappingIndices = [.. MappingIndices]
        };
    }
}