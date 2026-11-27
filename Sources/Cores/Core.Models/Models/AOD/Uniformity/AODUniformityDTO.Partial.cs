using Net.Utilities.Models.Geometries;
using System.ComponentModel;

namespace Core.Models.Models.AOD.Uniformity;

public partial class AODUniformityDTO
{
    partial void OnStartWindowItemChanged(WindowItem oldValue, WindowItem newValue)
    {
        oldValue.PropertyChanged -= ItemOnPropertyChanged;

        newValue.PropertyChanged -= ItemOnPropertyChanged;
        newValue.PropertyChanged += ItemOnPropertyChanged;

        OnPropertyChanged(nameof(IsReverse));
        RefreshIsReversePlot();

        return;

        void ItemOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(IsReverse));
            RefreshIsReversePlot();
        }
    }

    partial void OnStopWindowItemChanged(WindowItem oldValue, WindowItem newValue)
    {
        oldValue.PropertyChanged -= ItemOnPropertyChanged;

        newValue.PropertyChanged -= ItemOnPropertyChanged;
        newValue.PropertyChanged += ItemOnPropertyChanged;

        OnPropertyChanged(nameof(IsReverse));
        RefreshIsReversePlot();

        return;

        void ItemOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            OnPropertyChanged(nameof(IsReverse));
            RefreshIsReversePlot();
        }
    }

    partial void OnMappingWindowItemChanged(WindowItem oldValue, WindowItem newValue)
    {
        oldValue.PropertyChanged -= ItemOnPropertyChanged;

        newValue.PropertyChanged -= ItemOnPropertyChanged;
        newValue.PropertyChanged += ItemOnPropertyChanged;

        RefreshIsReversePlot();

        return;

        void ItemOnPropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshIsReversePlot();
    }

    partial void OnMappingsChanged(IReadOnlyList<Mapping> oldValue, IReadOnlyList<Mapping> newValue)
    {
        foreach (var item in oldValue) item.PropertyChanged -= ItemOnPropertyChanged;

        foreach (var item in newValue)
        {
            item.PropertyChanged -= ItemOnPropertyChanged;
            item.PropertyChanged += ItemOnPropertyChanged;
        }

        RefreshMappingPlot();

        return;

        void ItemOnPropertyChanged(object? sender, PropertyChangedEventArgs e) => RefreshMappingPlot();
    }

    // ReSharper disable UnusedParameterInPartialMethod

    partial void OnSaturationScanItemsChanged(IReadOnlyList<AODUniformitySaturationScanItem> oldValue, IReadOnlyList<AODUniformitySaturationScanItem> newValue) => RefreshSaturationPlot();

    partial void OnSaturationTriggerPointChanged(Point? oldValue, Point? newValue) => RefreshSaturationPlot();

    partial void OnLevelsChanged(IReadOnlyList<AODUniformityLevelItem> oldValue, IReadOnlyList<AODUniformityLevelItem> newValue)
    {
        foreach (var level in oldValue) level.PropertyChanged -= LevelOnPropertyChanged;

        foreach (var level in newValue)
        {
            level.PropertyChanged -= LevelOnPropertyChanged;
            level.PropertyChanged += LevelOnPropertyChanged;
            RefreshLevelGroupMeansPlot(level);
        }

        return;

        void LevelOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (sender is not AODUniformityLevelItem level) return;

            RefreshLevelGroupMeansPlot(level);
        }
    }

    partial void OnVerifyItemChanged(AODUniformityVerifyItem oldValue, AODUniformityVerifyItem newValue) => RefreshVerifyPlot();

    // ReSharper restore UnusedParameterInPartialMethod

    partial void OnItemChanged(AODUniformityItem oldValue, AODUniformityItem newValue)
    {
        oldValue.PropertyChanged -= ItemOnPropertyChanged;

        newValue.PropertyChanged -= ItemOnPropertyChanged;
        newValue.PropertyChanged += ItemOnPropertyChanged;

        RefreshCoarsePlot();
        RefreshRefinePlot();

        return;

        void ItemOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(AODUniformityItem.CoarseRounds):
                    RefreshCoarsePlot();
                    break;

                case nameof(AODUniformityItem.RefineRounds):
                    RefreshRefinePlot();
                    break;

                case nameof(AODUniformityItem.TargetPMTValue):
                    RefreshCoarsePlot();
                    RefreshRefinePlot();
                    break;
            }
        }
    }
}