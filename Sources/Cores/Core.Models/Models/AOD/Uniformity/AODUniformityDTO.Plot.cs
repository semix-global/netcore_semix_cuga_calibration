using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models.Common.Pattern;
using MathNet.Numerics.LinearAlgebra;
using Net.Utilities.Algorithms.Extensions;
using Net.Utilities.Algorithms.Modules.CurveFitting;
using Net.Utilities.Helpers.Extensions;
using Net.Utilities.Models.Geometries;
using Net.Utilities.ScottPlot;
using Net.Utilities.ScottPlot.Extensions;
using Net.Utilities.ScottPlot.Helper;
using Net.Utilities.ScottPlot.Interfaces;
using ScottPlot;
using ScottPlot.MultiplotLayouts;
using Range = ScottPlot.Range;

namespace Core.Models.Models.AOD.Uniformity;

public partial class AODUniformityDTO
{
    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource IsReversePlotDataSource { get; set; } = new PlotDataSource();

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource MappingPlotDataSource { get; set; } = new PlotDataSource();

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource SaturationPlotDataSource { get; set; } = new PlotDataSource();

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource VerifyPlotDataSource { get; set; } = new PlotDataSource();

    public AODUniformityDTO()
    {
        var customGridIsReversePlotDataSource = new CustomGrid();
        IsReversePlotDataSource.Configure(customGridIsReversePlotDataSource, 4,
            plots =>
            {
                customGridIsReversePlotDataSource.Set(plots[0], new GridCell(0, 0, 2, 2));
                customGridIsReversePlotDataSource.Set(plots[1], new GridCell(0, 1, 2, 2));
                customGridIsReversePlotDataSource.Set(plots[2], new GridCell(1, 0, 2, 2));
                customGridIsReversePlotDataSource.Set(plots[3], new GridCell(1, 1, 2, 2));
            });

        IsReversePlotDataSource.SetTitle(0, "Window(Y: Coefficient - X: sa)");
        IsReversePlotDataSource.SetTitle(1, "Horizontal Projects(Y: PMT Value - X: px)");
        IsReversePlotDataSource.SetTitle(2, "Mapping Window(Y: Coefficient - X: sa)");
        IsReversePlotDataSource.SetTitle(3, "Mapping Horizontal Projects(Y: PMT Value - X: px)");

        MappingPlotDataSource.SetTitle("Mapping (Y: Prescan Index - X: Prescan Index)");

        SaturationPlotDataSource.Configure(new Rows(), 2);
        SaturationPlotDataSource.SetTitle(0, "Saturation Horizontal Projects(Y: PMT Value(Log) - X: px)");
        SaturationPlotDataSource.SetTitle(1, "Group Means(Y: PMT Value(Log) - X: Index)");

        VerifyPlotDataSource.Configure(new Rows(), 3);
        VerifyPlotDataSource.SetTitle(0, "Verify Horizontal Projects(Y: PMT Value(Log) - X: px)");
        VerifyPlotDataSource.SetTitle(1, "Verify Group Means(Y: PMT Value(Log) - X: Index)");
        VerifyPlotDataSource.SetTitle(2, "Verify Window(Y: Coefficient - X: px)");
    }

    internal static void ConfigurePhasePlotDataSource(IPlotDataSource plotDataSource)
    {
        var customGrid = new CustomGrid();
        plotDataSource.Configure(customGrid, 4,
            plots =>
            {
                customGrid.Set(plots[0], new GridCell(0, 0, 2, 2));
                customGrid.Set(plots[1], new GridCell(0, 1, 2, 2));
                customGrid.Set(plots[2], new GridCell(1, 0, 2, 2));
                customGrid.Set(plots[3], new GridCell(1, 1, 2, 2));
            });

        plotDataSource.SetTitle(0, "Horizontal Projects(Y: PMT Value(Log) - X: px)");
        plotDataSource.SetTitle(1, "Window(Y: Coefficient - X: px)");
        plotDataSource.SetTitle(2, "Group Means(Y: PMT Value(Log) - X: Index)");
        plotDataSource.SetTitle(3, "Result Window(Y: Coefficient - X: sa)");
    }

    private void RefreshIsReversePlot()
    {
        try
        {
            IsReversePlotDataSource.Clear(0);
            IsReversePlotDataSource.Clear(1);
            IsReversePlotDataSource.Clear(2);
            IsReversePlotDataSource.Clear(3);

            Refresh(StartWindowItem, 0, 1, "Start", Colors.Blue, Colors.DarkBlue);
            Refresh(StopWindowItem, 0, 1, "Stop", Colors.Red, Colors.DarkRed);
            Refresh(MappingWindowItem, 2, 3, "Mapping", Colors.Green, Colors.DarkGreen);
        }
        finally
        {
            IsReversePlotDataSource.AutoScaleRefresh();
        }

        return;

        void Refresh(WindowItem windowItem, int windowIndex, int imageIndex, string title, Color primaryColor, Color secondaryColor)
        {
            if (windowItem.Window.Count > 0)
                IsReversePlotDataSource.GetOrAddScatterLine(
                    windowIndex,
                    title,
                    windowItem.Window.ToPoints(),
                    primaryColor);

            if (windowItem.ImageHorizontalProjects.Count > 0)
                IsReversePlotDataSource.GetOrAddScatterLine(
                    imageIndex,
                    title,
                    windowItem.ImageHorizontalProjects.ToPoints(),
                    primaryColor);

            if (windowItem.SmoothImageHorizontalProjects.Count > 0)
                IsReversePlotDataSource.GetOrAddScatterLine(
                    imageIndex,
                    $"{title} Smooth",
                    windowItem.SmoothImageHorizontalProjects.ToPoints(),
                    secondaryColor);

            if (windowItem.HorizontalProjectMinPixels.Count > 0)
            {
                foreach (var (index, horizontalProjectMinPixel) in windowItem.HorizontalProjectMinPixels.Index())
                {
                    IsReversePlotDataSource.GetOrAddXLine(
                        imageIndex,
                        $"{title} Smooth Min Pixel: {index + 1}",
                        horizontalProjectMinPixel,
                        secondaryColor);
                }
            }
            else
            {
                if (windowItem.SmoothImageHorizontalProjects.Count > 0)
                    IsReversePlotDataSource.GetOrAddXLine(
                        imageIndex,
                        $"{title} Smooth Min Pixel",
                        windowItem.HorizontalProjectMinPixel,
                        secondaryColor);
            }
        }
    }

    private void RefreshMappingPlot()
    {
        try
        {
            MappingPlotDataSource.Clear();

            if (Mappings.Count <= 0) return;

            var isNotLinearSplineImageHorizontalProjectIndexes = Mappings.Where(t => t.IsNotLinearSpline).Select(t => t.ImageHorizontalProjectIndex).ToArray();
            var isNotLinearSplineMappingIndexes = Mappings.Where(t => t.IsNotLinearSpline).Select(t => t.MappingIndex).ToArray();
            var (slope, intercept, rSquared, yPredicted) = PolynomialCurve.Fit1(
                Vector<double>.Build.Dense([.. isNotLinearSplineImageHorizontalProjectIndexes]),
                Vector<double>.Build.Dense([.. isNotLinearSplineMappingIndexes]));

            var scatterLine = MappingPlotDataSource.GetOrAddScatterLine("Origin", [.. isNotLinearSplineImageHorizontalProjectIndexes.Index().Select(t => new Point(t.Item, isNotLinearSplineMappingIndexes[t.Index]))]);
            scatterLine.MarkerSize = 10;

            scatterLine = MappingPlotDataSource.GetOrAddScatterLine($"Fit Curve: y = {slope:0.######}x + {intercept:0.######} r^2 = {rSquared:0.######}",
                [.. isNotLinearSplineImageHorizontalProjectIndexes.Index().Select(t => new Point(t.Item, yPredicted[t.Index]))]);
            scatterLine.MarkerSize = 10;

            var isLinearSplineImageHorizontalProjectIndexes = Mappings.Where(t => t.IsNotLinearSpline == false).Select(t => t.ImageHorizontalProjectIndex).ToArray();
            var isLinearSplineLinearSplineMappingIndexes = Mappings.Where(t => t.IsNotLinearSpline == false).Select(t => t.LinearSplineMappingIndex).ToArray();
            var isLinearSplineMappingIndexes = Mappings.Where(t => t.IsNotLinearSpline == false).Select(t => t.MappingIndex).ToArray();

            var scatterMarkers = MappingPlotDataSource.GetOrAddScatterMarkers("Linear Spline", [.. isLinearSplineImageHorizontalProjectIndexes.Index().Select(t => new Point(t.Item, isLinearSplineLinearSplineMappingIndexes[t.Index]))], Colors.DarkRed,
                MarkerShape.FilledSquare);
            scatterMarkers.MarkerSize = 5;
            scatterMarkers = MappingPlotDataSource.GetOrAddScatterMarkers("Round Linear Spline", [.. isLinearSplineImageHorizontalProjectIndexes.Index().Select(t => new Point(t.Item, isLinearSplineMappingIndexes[t.Index]))], Colors.Red,
                MarkerShape.FilledDiamond);
            scatterMarkers.MarkerSize = 5;
        }
        finally
        {
            MappingPlotDataSource.AutoScaleRefresh();
        }
    }

    private void RefreshSaturationPlot()
    {
        try
        {
            var scatterLines0 = SaturationPlotDataSource.GetOrAddScatterLines(0, SaturationScanItems.Count * 2);
            var scatterLines1 = SaturationPlotDataSource.GetOrAddScatterLines(1, SaturationScanItems.Count);
            var markers = SaturationPlotDataSource.GetOrAddScatterMarkerses(1, 1);
            var colorRange = new Range(0d, Math.Max(1, SaturationScanItems.Count - 1));

            foreach (var (index, item) in SaturationScanItems.Index())
            {
                if (item.GroupMeans.Length == 0) continue;

                var imageHorizontalProjects = ToLogImage(item.ImageHorizontalProjects);
                var smoothImageHorizontalProjects = ToLogImage(item.SmoothImageHorizontalProjects);
                var color = Constants.Turbo.GetColor(index, colorRange);

                scatterLines0.ElementAtOrDefault(index * 2)?.Update($"{item.Coefficient:0.###}", imageHorizontalProjects.ToPoints(), color);
                scatterLines0.ElementAtOrDefault(index * 2 + 1)?.Update($"{item.Coefficient:0.###} Smooth", smoothImageHorizontalProjects.ToPoints(), color);
                scatterLines1.ElementAtOrDefault(index)?.Update($"{item.Coefficient:0.###}", item.GroupMeans.ToPoints(), color);
            }

            if (SaturationTriggerPoint is { } trigger)
            {
                markers.ElementAtOrDefault(0)?.Update("Saturation Trigger", [trigger], Colors.Red);
            }
        }
        finally
        {
            SaturationPlotDataSource.AutoScaleRefresh();
        }
    }

    private static void RefreshLevelGroupMeansPlot(AODUniformityLevelItem level)
    {
        try
        {
            level.GroupMeansPlotDataSource.SetTitle(0, $"Group Means {level.Level} (Y: PMT Value(Log) - X: Index)");
            var plotDataSource = level.GroupMeansPlotDataSource;
            plotDataSource.Clear(0);
            var scatterLines = plotDataSource.GetOrAddScatterLines(0, 2);

            if (level.SegmentMeansA.Length > 0)
                scatterLines.ElementAtOrDefault(0)?.Update($"A ({level.Level},{level.CoefficientA:0.###})", level.SegmentMeansA.ToPoints(), Colors.Blue);

            if (level.SegmentMeansB.Length > 0)
                scatterLines.ElementAtOrDefault(1)?.Update($"B ({level.Level},{level.CoefficientB:0.###})", level.SegmentMeansB.ToPoints(), Colors.Red);
        }
        finally
        {
            level.GroupMeansPlotDataSource.AutoScaleRefresh();
        }
    }

    private void RefreshCoarsePlot() => RefreshPhasePlot(Item.CoarsePlotDataSource, Item.CoarseRounds, Item.CoarseRounds.Count > 0 ? Item.CoarseRounds[^1].Window : []);

    private void RefreshRefinePlot() => RefreshPhasePlot(Item.RefinePlotDataSource, Item.RefineRounds, Item.Window);

    private void RefreshPhasePlot(IPlotDataSource plotDataSource, IReadOnlyList<AODUniformityItem.Round> rounds, IReadOnlyList<double> resultWindow)
    {
        try
        {
            var scatterLines0 = plotDataSource.GetOrAddScatterLines(0, rounds.Count * 2);
            var scatterLines1 = plotDataSource.GetOrAddScatterLines(1, rounds.Count);
            var scatterLines2 = plotDataSource.GetOrAddScatterLines(2, rounds.Count);
            var targetLine = plotDataSource.GetOrAddYLines(0, 1);
            var resultLine = plotDataSource.GetOrAddScatterLines(3, 1);

            var colorRange = new Range(0d, Math.Max(1, rounds.Count - 1));
            foreach (var (i, itemItemData) in rounds.Index())
            {
                if (itemItemData.GroupMeans.Length == 0) continue;
                var color = Constants.Turbo.GetColor(i, colorRange);
                var smoothImageHorizontalProjects = ToLogImage([.. itemItemData.SmoothImageHorizontalProjects]);
                var imageHorizontalProjects = ToLogImage([.. itemItemData.ImageHorizontalProjects]);

                scatterLines0.ElementAtOrDefault(i * 2)?.Update($"{i + 1}: {Item.Level}", imageHorizontalProjects.ToPoints(), color);
                scatterLines0.ElementAtOrDefault(i * 2 + 1)?.Update($"{i + 1}: {Item.Level} Smooth", smoothImageHorizontalProjects.ToPoints(), color);

                var window = Mappings
                    .OrderBy(t => t.ImageHorizontalProjectIndex)
                    .Select(t => Vector<double>.Build.Dense([.. itemItemData.Window]).SubVectorIndexes([.. t.MappingIndices]).Distinct().Single())
                    .ToArray();

                scatterLines1.ElementAtOrDefault(i)?.Update($"{i + 1}: {Item.Level}", window.ToPoints(), color);
                scatterLines2.ElementAtOrDefault(i)?.Update($"{i + 1}: {Item.Level}", itemItemData.GroupMeans.ToPoints(), color);
            }

            targetLine.ElementAtOrDefault(0)?.Update("Target", Item.TargetPMTValue, Colors.Red);

            if (resultWindow.Count <= 0) return;

            resultLine.ElementAtOrDefault(0)?.Update("Result Window", resultWindow.ToPoints(), Colors.Red);
            resultLine.ElementAtOrDefault(0)?.LinePattern = LinePattern.Dotted;
            resultLine.ElementAtOrDefault(0)?.LineWidth = 5;
        }
        finally
        {
            plotDataSource.AutoScaleRefresh();
        }
    }

    private void RefreshVerifyPlot()
    {
        try
        {
            if (VerifyItem.LowerLaserLightInformation.Equals(LaserLightInformation.Default) || VerifyItem.UpperLaserLightInformation.Equals(LaserLightInformation.Default)) return;

            var legendPrefix = $"L{VerifyItem.LowerLaserLightInformation.Level:0.###}-{VerifyItem.UpperLaserLightInformation.Level:0.###}";

            var scatterLines0 = VerifyPlotDataSource.GetOrAddScatterLines(0, 2);
            var scatterLines1 = VerifyPlotDataSource.GetOrAddScatterLines(1, 1);
            var scatterLines2 = VerifyPlotDataSource.GetOrAddScatterLines(2, 1);

            var imageHorizontalProjects = ToLogImage([.. VerifyItem.ImageHorizontalProjects]);
            var smoothImageHorizontalProjects = ToLogImage([.. VerifyItem.SmoothImageHorizontalProjects]);

            if (imageHorizontalProjects.Length > 0)
                scatterLines0.ElementAtOrDefault(0)?.Update(legendPrefix, imageHorizontalProjects.ToPoints(), Colors.Blue);

            if (smoothImageHorizontalProjects.Length > 0)
                scatterLines0.ElementAtOrDefault(1)?.Update($"{legendPrefix} Smooth", smoothImageHorizontalProjects.ToPoints(), Colors.DarkBlue);

            if (VerifyItem.GroupMeans.Count > 0)
                scatterLines1.ElementAtOrDefault(0)?.Update($"{legendPrefix} Group Means", VerifyItem.GroupMeans.ToPoints(), Colors.Green);

            if (VerifyItem.Window.Count > 0)
                scatterLines2.ElementAtOrDefault(0)?.Update($"{legendPrefix} Window", VerifyItem.Window.ToPoints(), Colors.Red);
        }
        finally
        {
            VerifyPlotDataSource.AutoScaleRefresh();
        }
    }
}