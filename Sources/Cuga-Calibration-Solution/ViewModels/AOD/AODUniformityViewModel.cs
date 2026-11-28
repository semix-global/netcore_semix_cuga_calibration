using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models.Enums.CIB;
using Core.Models.Enums.Optics;
using Core.Models.Enums.Stage;
using Core.Models.Models;
using Core.Models.Models.AOD.Uniformity;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Status;
using Core.Models.Models.Laser.OpticalPowerMeter;
using Core.Models.Models.Microscope.CalChip;
using MathNet.Numerics;
using MathNet.Numerics.Interpolation;
using MathNet.Numerics.LinearAlgebra;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Net.Utilities.Algorithms.Extensions;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Extensions;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.ScottPlot.Extensions;
using Net.Utilities.ScottPlot.Interfaces;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.AOD;

[IOCAppService(ServiceType = typeof(AODUniformityViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class AODUniformityViewModel : CalibrationViewModelBase<AODUniformityCache>
{
    #region 属性

    public override string CalibrateDirectoryName => $"{Cache.ProductivityInformation}";

    public override string CalibrateFileName => $"{Cache.ProductivityInformation}";

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "Select Productivity Information" },
        new() { StepName = "Image Param" },
        new() { StepName = "Find Haze Position" },
        new() { StepName = "Forward & Reverse & Mapping" },
        new() { StepName = "Saturation" },
        new() { StepName = "Dual Table" },
        new() { StepName = "Select Laser Light Information" },
        new() { StepName = "Uniformity" }
    ];

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial AODUniformityDTO CalibratingItem { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<ProductivityInformationStatus> CalibratingStatuses { get; set; } = [];

    #endregion Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<AODUniformityDTO> Reviews { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<AODUniformityDTO> SelectedReviewItems { get; set; } = [];

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial AODUniformityCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial AODUniformityDTO[] Calibrations { get; set; } = [];

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<LaserOpticalPowerMeterDTO> LaserOpticalPowerMeters { get; set; } = [];

    #endregion 缓存

    #endregion 属性

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        MicroscopeCalChip = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);
        LaserOpticalPowerMeters = ApplicationCookieService.GetCalibrations<LaserOpticalPowerMeterDTO>(cancellationToken);

        Cache = ApplicationCookieService.GetCache<AODUniformityCache>(cancellationToken);
        Calibrations = ApplicationCookieService.GetCalibrations<AODUniformityDTO>(cancellationToken);

        UpdateEntryStatus(Unsafe.As<CalibrationDTOBase[]>(Calibrations), cancellationToken);

        return true;
    }

    protected override async Task<bool> CalibratingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        return true;
    }

    protected override async Task<bool> ReviewingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        Reviews =
        [
            .. Calibrations
                .Select(t => t.Clone())
                .OrderBy(t => t.ProductivityInformation)
        ];

        return Reviews.Count > 0;
    }

    protected override async Task<bool> PreviousingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 0:
                return true;

            case 1:
                return true;

            case 2:
                return true;

            case 3:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.HazeFindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.HazeModel)
                        : Cache.HazeFindBFMachinePosition), CalChipSiteModelEnum.HazeModel);

                return true;

            case 4:
                return true;

            case 5:
                return true;

            case 6:
                return true;

            case 7:
                return true;

            default:
                return false;
        }
    }

    protected override async Task<bool> NextingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 0:
                return true;

            case 1:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.HazeFindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.HazeModel)
                        : Cache.HazeFindBFMachinePosition), CalChipSiteModelEnum.HazeModel);

                return true;

            case 2:
                CalibratingItem = new AODUniformityDTO();

                return true;

            case 3:
                return true;

            case 4:
                return true;

            case 5:
                return true;

            case 6:
                return true;

            case 7:
                DialogWindowProvider.ShowDialog($"{Name} {CalibrateDirectoryName} Ok!");

                return true;

            default:
                return false;
        }
    }

    protected override async Task<bool> CancelingAsync()
    {
        await base.CancelingAsync().ConfigureAwait(false);

        if (IsDevelopment) CIBViewModel.UseSimulatorImages(null);

        return true;
    }

    #endregion 控制校准业务

    #region 校准

    [RelayCommand]
    private async Task ImportPrecompensationTemplateAsync()
    {
        try
        {
            await Task.Run(() =>
            {
                if (DialogWindowProvider.TryShowSelectFilePathDialog(".csv", out var importPath) == false) return;

                var template = File.ReadAllLines(importPath)
                    .Where(t => string.IsNullOrWhiteSpace(t) == false)
                    .Select(t => double.Parse(t.Trim(), CultureInfo.CurrentCulture))
                    .ToArray();

                Guard.IsEqualTo(template.Length, Cache.ImageHorizontalProjectsSegmentCount);

                CalibratingItem.PrecompensationTemplateSnapshot = template;

                DialogWindowProvider.ShowDialog("Import precompensation template success!");
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Import precompensation template failed!");
            DialogWindowProvider.ShowDialog("Import precompensation template failed!", dialogButtonsEnum: DialogButtonsEnum.OK, dialogIconEnum: DialogIconEnum.Warning);
        }
    }

    [RelayCommand]
    private async Task ExportPrecompensationTemplateAsync()
    {
        try
        {
            await Task.Run(() =>
            {
                if (CalibratingItem.PrecompensationTemplateSnapshot.Count == 0)
                    CalibratingItem.PrecompensationTemplateSnapshot = Generate.Repeat(Cache.ImageHorizontalProjectsSegmentCount, 1d);

                var template = CalibratingItem.PrecompensationTemplateSnapshot;

                if (DialogWindowProvider.TryShowSaveFilePathDialog(".csv", out var exportPath) != true) return;

                File.WriteAllLines(exportPath, template.Select(t => t.ToString(CultureInfo.CurrentCulture)));

                DialogWindowProvider.ShowDialog("Export precompensation template success!");
            });
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Export precompensation template failed!");
            DialogWindowProvider.ShowDialog("Export precompensation template failed!", dialogButtonsEnum: DialogButtonsEnum.OK, dialogIconEnum: DialogIconEnum.Warning);
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step0Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.OpticsMagTypeProductivityInformations.Contains(Cache.ProductivityInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step1Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.MicroscopeLensInformation,
                Cache.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.CIBConfiguration.ToHtmlAnonymous())
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.MicroscopeLensInformations.Contains(Cache.MicroscopeLensInformation)
                   && ApplicationCookie.CIBInformations.Contains(Cache.CIBInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step2Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Guard.IsEqualTo(Cache.MicroscopeLensInformation, MicroscopeViewModel.GetCurrentMicroscopeLensInformation());

            StageViewModel.SetAbsoluteStageTheta(0d);
            Cache.HazeFindBFMachinePosition = StageViewModel.GetMachineStagePosition();

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.MicroscopeLensInformation,
                Cache.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.CIBConfiguration.ToHtmlAnonymous()),
                Cache.HazeFindBFMachinePosition
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step3Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var coefficient = ApplicationCookie.LaserLightInformations.First(t => t.Level.Equals(52)).Coefficient;
            Guard.IsGreaterThanOrEqualTo(Cache.PrescanAODWaveformProfileSegmentCount, 4);
            Guard.IsLessThanOrEqualTo(Cache.ImageHorizontalProjectsSegmentCount, Cache.ProductivityInformation.YPixels);
            Guard.IsGreaterThan(Cache.ImageHorizontalProjectsSegmentCount, 0);

            var (hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum) = BeginDarkFieldCapture();
            var detectImageDirectory = ImageFileDirectory;

            var prescanAODWaveformProfiles = ApplicationCookie.PrescanAODWaveProfiles[Cache.ProductivityInformation];
            var prescanAODWaveformCount = prescanAODWaveformProfiles[0].Shorts.Count;

            var startPrescanAODWaveformSegmentIndex = (Cache.PrescanAODWaveformProfileSegmentCount - 1) / 2;
            var stopPrescanAODWaveformSegmentIndex = startPrescanAODWaveformSegmentIndex + 1;
            var prescanAODWaveformSegmentIndexes = Generate.LinearRangeInt32(0, Cache.PrescanAODWaveformProfileSegmentCount - 1);

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.MicroscopeLensInformation,
                Cache.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.CIBConfiguration.ToHtmlAnonymous()),
                Cache.HazeFindBFMachinePosition,
                Cache.ImageWidth,
                Cache.ImageHorizontalProjectsSegmentCount,
                Cache.PrescanAODWaveformProfileSegmentCount,
                Cache.ImageHorizontalProjectsSkipCount,
                Cache.ImageHorizontalProjectsSkipLastCount,
                PrescanAODWaveformProfiles = new HtmlTable([.. prescanAODWaveformProfiles.Select(t => t.ToHtmlAnonymous())]),
                currentOpticsPolarizationModeEnum,
                currentCollectorPolarizationModeEnum,
                prescanAODWaveformCount,
                startPrescanAODWaveformSegmentIndex,
                stopPrescanAODWaveformSegmentIndex,
                prescanAODWaveformSegmentIndexes,
                detectImageDirectory
            }), HtmlLogUniqueId.LoggingHtml());

            CalibratingItem.ProductivityInformation = Cache.ProductivityInformation;
            CalibratingItem.StartWindowItem = new AODUniformityDTO.WindowItem();
            CalibratingItem.StopWindowItem = new AODUniformityDTO.WindowItem();
            CalibratingItem.MappingWindowItem = new AODUniformityDTO.WindowItem();
            CalibratingItem.Mappings = [];
            CalibratingItem.ImageHorizontalProjectMappings = [];
            CalibratingItem.PrescanAODWaveformProfileMappings = [];
            CalibratingItem.PrescanAODWaveformCount = prescanAODWaveformCount;

            try
            {
                Logger.LogHtmlInformation("Images", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                var (startWindow, startRegion) = CreateSegmentWindow(startPrescanAODWaveformSegmentIndex);
                CalibratingItem.StartWindowItem.Window = startWindow;
                await CatchImageAsync(
                    $"{startPrescanAODWaveformSegmentIndex}",
                    hazeBFPosition,
                    detectImageDirectory,
                    CalibratingItem.StartWindowItem,
                    cancellationToken,
                    isNeedReverse: false,
                    simulatorImagePath: "ForwardAndReverse-9.raw");
                CalibratingItem.StartWindowItem.CalculateHorizontalProjectMinPixel(Cache.PrescanAODWaveformProfileSegmentCount);

                var (stopWindow, stopRegion) = CreateSegmentWindow(stopPrescanAODWaveformSegmentIndex);
                CalibratingItem.StopWindowItem.Window = stopWindow;
                await CatchImageAsync(
                    $"{stopPrescanAODWaveformSegmentIndex}",
                    hazeBFPosition,
                    detectImageDirectory,
                    CalibratingItem.StopWindowItem,
                    cancellationToken,
                    isNeedReverse: false,
                    simulatorImagePath: "ForwardAndReverse-10.raw");
                CalibratingItem.StopWindowItem.CalculateHorizontalProjectMinPixel(Cache.PrescanAODWaveformProfileSegmentCount);

                var linearSplinePrescan = LinearSpline.InterpolateSorted(
                    [
                        startRegion.VMiddleIndex,
                        stopRegion.VMiddleIndex
                    ],
                    [
                        CalibratingItem.IsReverse ? CalibratingItem.StartWindowItem.ImageHorizontalProjects.Count - 1 - CalibratingItem.StartWindowItem.HorizontalProjectMinPixel : CalibratingItem.StartWindowItem.HorizontalProjectMinPixel,
                        CalibratingItem.IsReverse ? CalibratingItem.StopWindowItem.ImageHorizontalProjects.Count - 1 - CalibratingItem.StopWindowItem.HorizontalProjectMinPixel : CalibratingItem.StopWindowItem.HorizontalProjectMinPixel
                    ]);

                var prescanToImageIndexMappings = Generate.LinearRangeInt32(0, prescanAODWaveformCount - 1)
                    .Select(t => new Point(t, linearSplinePrescan.Interpolate(t)))
                    .ToArray();
                var startPrescanAODWaveformIndex = Math.Max(0, (int)prescanToImageIndexMappings.First(t => 0 <= t.Y && t.Y <= CalibratingItem.StartWindowItem.ImageHorizontalProjects.Count - 1).X);
                var stopPrescanAODWaveformIndex = Math.Min(prescanAODWaveformCount - 1, (int)prescanToImageIndexMappings.Last(t => 0 <= t.Y && t.Y <= CalibratingItem.StopWindowItem.ImageHorizontalProjects.Count - 1).X);

                var (mappingWindow, mappingRegions) = CreateMappingWindow();
                CalibratingItem.MappingWindowItem.Window = mappingWindow;
                await CatchImageAsync("All",
                    hazeBFPosition,
                    detectImageDirectory,
                    CalibratingItem.MappingWindowItem,
                    cancellationToken,
                    simulatorImagePath: "ForwardAndReverse-All.raw");

                CalibratingItem.MappingWindowItem.CalculateHorizontalProjectMinPixels(mappingRegions, prescanToImageIndexMappings);

                Logger.LogHtmlInformation("Forward & Reverse", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    CalibratingItem.IsReverse,
                    Plot = new HtmlContainer(CalibratingItem.IsReversePlotDataSource.GetAllHtmlPlot2DLinesCharts())
                }), HtmlLogUniqueId.LoggingHtml());

                var mappingMinIndexes = mappingRegions.Select(t => t.VMiddleIndex).ToArray();
                var imageHorizontalProjectMinIndexes = CalibratingItem.MappingWindowItem.HorizontalProjectMinPixels.ToArray();

                var mappingList = new List<AODUniformityDTO.Mapping>();

                var linearSpline = LinearSpline.InterpolateSorted([.. imageHorizontalProjectMinIndexes], [.. mappingMinIndexes]);
                for (var i = 0; i < CalibratingItem.MappingWindowItem.ImageHorizontalProjects.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var mappingIndex = linearSpline.Interpolate(i);

                    var indexOf = imageHorizontalProjectMinIndexes.IndexOf(i);
                    var isNotLinearSpline = indexOf != -1;

                    mappingList.Add(new AODUniformityDTO.Mapping
                    {
                        IsNotLinearSpline = isNotLinearSpline,
                        ImageHorizontalProjectIndex = i,
                        LinearSplineMappingIndex = mappingIndex
                    });
                }

                var pendingMappingIndices = Generate.LinearRangeInt32(0, mappingList[0].MappingIndex - 1);
                for (var i = 0; i < mappingList.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (i == mappingList.Count - 1)
                        mappingList[i].MappingIndices = [.. pendingMappingIndices, .. Generate.LinearRangeInt32(mappingList[^1].MappingIndex, mappingWindow.Length - 1)];
                    else
                    {
                        var mappingIndexes = Generate.LinearRangeInt32(mappingList[i].MappingIndex, mappingList[i + 1].MappingIndex);
                        mappingIndexes = mappingIndexes.Except((int[])[mappingList[i].MappingIndex, mappingList[i + 1].MappingIndex]).ToArray();

                        var chunks = mappingIndexes.ChunkSplitEvenly(2).ToArray();

                        mappingList[i].MappingIndices = [.. pendingMappingIndices, mappingList[i].MappingIndex, .. chunks[0]];

                        pendingMappingIndices = chunks.Length > 1 ? chunks[1] : [];
                    }
                }

                CalibratingItem.Mappings = mappingList;

                Logger.LogHtmlInformation("Mapping", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    Mappings = new HtmlExpand(string.Empty, new HtmlTable(CalibratingItem.Mappings)),
                    Plot = new HtmlContainer(CalibratingItem.MappingPlotDataSource.GetAllHtmlPlot2DLinesCharts())
                }), HtmlLogUniqueId.LoggingHtml());

                if (HostEnvironment.IsProduction())
                {
                    foreach (var mapping in mappingList)
                    {
                        Guard.IsGreaterThanOrEqualTo(mapping.MappingIndex, 0);
                        Guard.IsLessThanOrEqualTo(mapping.MappingIndex, mappingWindow.Length - 1);
                        if (mapping.IsNotLinearSpline) Guard.IsEqualTo(mappingMinIndexes[imageHorizontalProjectMinIndexes.IndexOf(mapping.ImageHorizontalProjectIndex)], mapping.MappingIndex);
                    }
                }

                Guard.IsLessThan(Cache.ImageHorizontalProjectsSkipCount + Cache.ImageHorizontalProjectsSkipLastCount, CalibratingItem.MappingWindowItem.ImageHorizontalProjects.Count);
                CalibratingItem.ImageHorizontalProjectMappings =
                [
                    .. Generate.LinearRangeInt32(0,
                            CalibratingItem.MappingWindowItem.ImageHorizontalProjects.Count - 1 - Cache.ImageHorizontalProjectsSkipCount - Cache.ImageHorizontalProjectsSkipLastCount)
                        .ChunkSplitEvenly(Cache.ImageHorizontalProjectsSegmentCount)
                ];
                CalibratingItem.PrescanAODWaveformProfileMappings =
                [
                    .. CalibratingItem.ImageHorizontalProjectMappings
                        .Select(t => t
                            .SelectMany(tt => CalibratingItem.Mappings
                                .Single(ttt => ttt.ImageHorizontalProjectIndex == tt + Cache.ImageHorizontalProjectsSkipCount).MappingIndices).ToArray())
                ];

                Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    ImageHorizontalProjectMappings = new HtmlExpand(string.Empty, new HtmlTable([.. CalibratingItem.ImageHorizontalProjectMappings.Index().Select(t => new { t.Index, t.Item })])),
                    PrescanAODWaveformProfileMappings = new HtmlExpand(string.Empty, new HtmlTable([.. CalibratingItem.PrescanAODWaveformProfileMappings.Index().Select(t => new { t.Index, t.Item })]))
                }), HtmlLogUniqueId.LoggingHtml());

                return true;

                (double[] Window, (int VStartIndex, int VMiddleIndex, int VStopIndex) Region) CreateSegmentWindow(int segmentIndex)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var (segmentWindow, region) = Generate.LinearVShapeWindowBySegments(
                        coefficient,
                        coefficient / 1000d,
                        Cache.PrescanAODWaveformProfileSegmentCount,
                        segmentIndex,
                        prescanAODWaveformCount);

                    return (segmentWindow, region);
                }

                (double[] Window, (int VStartIndex, int VMiddleIndex, int VStopIndex)[] Regions) CreateMappingWindow()
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var window = Generate.Repeat(prescanAODWaveformCount, coefficient);

                    var prescanAODWaveformIndexes = Generate.LinearRangeInt32(0, prescanAODWaveformCount - 1).AsSpan()[startPrescanAODWaveformIndex..(stopPrescanAODWaveformIndex + 1)].ToArray();

                    var (windowTemp, regionTemps) = Generate.LinearVShapeWindowBySegments(
                        coefficient,
                        coefficient / 1000d,
                        Cache.PrescanAODWaveformProfileSegmentCount,
                        prescanAODWaveformSegmentIndexes,
                        prescanAODWaveformIndexes.Length);

                    Vector<double>.Build.Dense(window).SetSubVectorRange(
                        prescanAODWaveformIndexes[0],
                        prescanAODWaveformIndexes[^1],
                        Vector<double>.Build.Dense(windowTemp));

                    var regions = regionTemps
                        .Select(t => (VStartIndex: t.VStartIndex + startPrescanAODWaveformIndex, VMiddleIndex: t.VMiddleIndex + startPrescanAODWaveformIndex, VStopIndex: t.VStopIndex + startPrescanAODWaveformIndex))
                        .ToArray();

                    return (window, regions);
                }
            }
            finally
            {
                EndDarkFieldCapture(hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum);
            }
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step4Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            Guard.IsGreaterThan(Cache.SaturationScanUpper, Cache.SaturationScanStart);

            if (CalibratingItem.PrecompensationTemplateSnapshot.Count == 0)
                CalibratingItem.PrecompensationTemplateSnapshot = Generate.Repeat(Cache.ImageHorizontalProjectsSegmentCount, 1d);

            Guard.IsLessThan(ToLog10(Cache.SaturationScanUpper) + ToLog10(CalibratingItem.PrecompensationTemplateSnapshot.Max()), 0);
            var coefficients = Generate.LinearRangeContainsEdge(Cache.SaturationScanStart, Cache.SaturationScanStep, Cache.SaturationScanUpper);
            var detectImageDirectory = ImageFileDirectory;

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.SaturationScanStart,
                Cache.SaturationScanStep,
                Cache.SaturationScanUpper,
                coefficients,
                Template = new HtmlExpand(string.Empty, new HtmlTable([.. CalibratingItem.PrecompensationTemplateSnapshot.Index().Select(t => new { t.Index, Coefficient = t.Item })]))
            }), HtmlLogUniqueId.LoggingHtml());

            CalibratingItem.SaturationTriggerPoint = null;
            CalibratingItem.RemappedLaserLightInformations = [];
            CalibratingItem.SaturationScanItems = [];

            var (hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum) = BeginDarkFieldCapture();

            try
            {
                Logger.LogHtmlInformation("Level", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                double[]? previousGroupMeans = null;
                AODUniformityItem.Round? saturatedRound = null;

                foreach (var coefficient in coefficients)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var capturedRound = new AODUniformityItem.Round
                    {
                        Window = CalibratingItem.CreateIssuedWindow(Generate.Repeat(CalibratingItem.PrescanAODWaveformCount, ToLog10(coefficient))),
                        Coefficient = coefficient
                    };

                    await CatchImageAsync($"{coefficient:0.###}", hazeBFPosition, detectImageDirectory, capturedRound, cancellationToken, isTrimEdges: true, simulatorImagePath: $"Saturation-{coefficient:0.###}.raw");

                    var groupMeans = CalibratingItem.GetGroupMeans(capturedRound.SmoothImageHorizontalProjects);
                    CalibratingItem.SaturationScanItems = [.. CalibratingItem.SaturationScanItems, new(coefficient, [.. capturedRound.ImageHorizontalProjects], [.. capturedRound.SmoothImageHorizontalProjects], [.. groupMeans], capturedRound.RawImageFilePath)];

                    if (previousGroupMeans != null && groupMeans.Index().Any(t => t.Item <= previousGroupMeans[t.Index]))
                    {
                        var (triggerIndex, triggerValue) = groupMeans.Index().First(t => t.Item <= previousGroupMeans[t.Index]);
                        CalibratingItem.SaturationTriggerPoint = new Point(triggerIndex, triggerValue);
                        break;
                    }

                    saturatedRound = capturedRound;
                    previousGroupMeans = groupMeans;
                }

                var saturationCoefficient = saturatedRound?.Coefficient ?? ApplicationCookie.LaserLightInformations.OrderBy(t => t.Level).Last().Coefficient;

                var orderedLaserLightInformations = ApplicationCookie.LaserLightInformations.OrderBy(t => t.Level).ToArray();
                var remapCoefficientMin = orderedLaserLightInformations.First().Coefficient;
                var remapCoefficientMax = orderedLaserLightInformations.Last().Coefficient;
                var sourceCoefficientSpan = remapCoefficientMax - remapCoefficientMin;
                var targetCoefficientSpan = saturationCoefficient - remapCoefficientMin;
                CalibratingItem.SaturationCoefficient = saturationCoefficient;
                CalibratingItem.RemappedLaserLightInformations =
                [
                    .. orderedLaserLightInformations
                        .Select(t => new RemappedLaserLightInformation(t.Level, remapCoefficientMin + (t.Coefficient - remapCoefficientMin) / sourceCoefficientSpan * targetCoefficientSpan))
                ];

                Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    saturationCoefficient,
                    RemappedLaserLightInformations = new HtmlTable([.. CalibratingItem.RemappedLaserLightInformations.Select(t => new { t.Level, t.Coefficient })]),
                    Plot = new HtmlContainer(CalibratingItem.SaturationPlotDataSource.GetAllHtmlPlot2DLinesCharts())
                }), HtmlLogUniqueId.LoggingHtml());

                return true;
            }
            finally
            {
                EndDarkFieldCapture(hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum);
            }
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step5Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var calibratingLaserLightInformations = CalibratingItem.RemappedLaserLightInformations
                .Where(t => t.Coefficient >= Cache.MinimumLevelCoefficient)
                .ToArray();

            Guard.IsNotEmpty(calibratingLaserLightInformations);
            var detectImageDirectory = ImageFileDirectory;

            Logger.LogHtmlInformation("Table", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.AttenuationDelta,
                Cache.MinimumLevelCoefficient
            }), HtmlLogUniqueId.LoggingHtml());

            CalibratingItem.Levels = [];

            var (hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum) = BeginDarkFieldCapture();

            try
            {
                CalibratingItem.Levels = [.. calibratingLaserLightInformations.Select(t => new AODUniformityLevelItem { Level = t.Level })];
                var groupCount = CalibratingItem.ImageHorizontalProjectMappings.Count;
                foreach (var (index, light) in calibratingLaserLightInformations.Index())
                {
                    var item = CalibratingItem.Levels[index];

                    cancellationToken.ThrowIfCancellationRequested();
                    var coefficientB = ToLog10(light.Coefficient);
                    var coefficientA = ToLog10(light.Coefficient) - Cache.AttenuationDelta;
                    item.CoefficientB = light.Coefficient;
                    item.CoefficientA = FromLog10(coefficientA);
                    var roundB = await CaptureAsync("B", light.Level, coefficientB);
                    item.SegmentMeansB = CalibratingItem.GetGroupMeans(roundB.SmoothImageHorizontalProjects);
                    item.ImageHorizontalProjectsB = [.. roundB.ImageHorizontalProjects];
                    item.SmoothImageHorizontalProjectsB = [.. roundB.SmoothImageHorizontalProjects];
                    item.BrightnessMinB = item.SegmentMeansB.Min();
                    item.RawImageFilePathB = roundB.RawImageFilePath;

                    var roundA = await CaptureAsync("A", light.Level, coefficientA);
                    item.SegmentMeansA = CalibratingItem.GetGroupMeans(roundA.SmoothImageHorizontalProjects);
                    item.ImageHorizontalProjectsA = [.. roundA.ImageHorizontalProjects];
                    item.SmoothImageHorizontalProjectsA = [.. roundA.SmoothImageHorizontalProjects];
                    item.BrightnessMinA = item.SegmentMeansA.Min();
                    item.RawImageFilePathA = roundA.RawImageFilePath;

                    var responseCoefficients = new double[groupCount];
                    for (var i = 0; i < groupCount; i++)
                    {
                        var brightnessDrop = item.SegmentMeansB[i] - item.SegmentMeansA[i];
                        var responseCoefficient = brightnessDrop == 0 ? 0 : Cache.AttenuationDelta / brightnessDrop;

                        if (responseCoefficient <= 0d) item.IsResponseAbnormal = true;
                        responseCoefficients[i] = responseCoefficient;
                    }

                    item.ResponseCoefficients = responseCoefficients;
                }

                var abnormalLevels = CalibratingItem.Levels.Where(t => t.IsResponseAbnormal).ToArray();
                var isOk = abnormalLevels.Length == 0;

                var bullet = new HtmlBullet(new
                {
                    Cache.AttenuationDelta,
                    AbnormalLevels = string.Join(", ", abnormalLevels.Select(t => $"{t.Level}")),
                    GroupMeans = new HtmlContainer([.. CalibratingItem.Levels.SelectMany(t => t.GroupMeansPlotDataSource.GetAllHtmlPlot2DLinesCharts())])
                });

                if (isOk) Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, bullet, HtmlLogUniqueId.LoggingHtml());
                else Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, bullet, HtmlLogUniqueId.LoggingHtml());

                return isOk;

                async Task<AODUniformityItem.Round> CaptureAsync(string tableName, double level, double coefficient)
                {
                    var capturedRound = new AODUniformityItem.Round
                    {
                        Window = CalibratingItem.CreateIssuedWindow(Generate.Repeat(CalibratingItem.PrescanAODWaveformCount, coefficient)),
                        Coefficient = coefficient
                    };

                    var simulatorImagePath = $"DualTable-{tableName}{level}.raw";
                    await CatchImageAsync($"{tableName} {level}", hazeBFPosition, detectImageDirectory, capturedRound, cancellationToken, isTrimEdges: true, simulatorImagePath: simulatorImagePath);

                    return capturedRound;
                }
            }
            finally
            {
                EndDarkFieldCapture(hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum);
            }
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step6Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.LaserLightInformations
            }), HtmlLogUniqueId.LoggingHtml());

            var selectedLaserLightInformations = Cache.LaserLightInformations;
            Guard.IsNotEmpty(selectedLaserLightInformations);

            CalibratingItem.Items = [.. selectedLaserLightInformations.Select(t => new AODUniformityItem { LaserLightInformation = t })];
            CalibratingItem.Item = CalibratingItem.Items[0];

            return Cache.LaserLightInformations.All(t => ApplicationCookie.LaserLightInformations.Contains(t));
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step7Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            Guard.IsGreaterThan(CalibratingItem.ImageHorizontalProjectMappings.Count, 0);

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.TargetThreshold,
                Cache.WaitTime,
                Cache.InitialStepCoefficient,
                Cache.OvershootStepShrinkCoefficient,
                Cache.CoarseCalibratingRetryTimes,
                Cache.RefineNoImprovementRetryTimes
            }), HtmlLogUniqueId.LoggingHtml());

            CalibratingItem.IsCalibrated = false;

            var (hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum) = BeginDarkFieldCapture();

            try
            {
                Logger.LogHtmlInformation("Level", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                var result = true;
                foreach (var item in CalibratingItem.Items)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    CalibratingItem.Item = item;
                    CalibratingItem.Item.OpticsPolarizationModeEnumMeasurePowers = [];

                    var savedRound = await CalibrateItemAsync(item, hazeBFPosition, cancellationToken);
                    if (savedRound.IsOk == false)
                    {
                        result = false;
                        Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header5, new HtmlBullet(new
                        {
                            item.Level,
                            Result = "Failed",
                            savedRound.Flatness,
                            savedRound.MaxError,
                            item.IsCoarseConverged
                        }), HtmlLogUniqueId.LoggingHtml());

                        continue;
                    }

                    var powerMeters = LaserOpticalPowerMeters
                        .Where(t => t.ProductivityInformation.OpticsIlluminationModeEnum == Cache.ProductivityInformation.OpticsIlluminationModeEnum
                                    && t.ProductivityInformation.OpticsMagType == Cache.ProductivityInformation.OpticsMagType
                                    && t.IsOk)
                        .ToArray();
                    if (powerMeters.Length < 1)
                    {
                        result = false;
                        Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header5, new HtmlBullet(new
                        {
                            item.Level,
                            PowerMeterCount = powerMeters.Length
                        }), HtmlLogUniqueId.LoggingHtml());

                        continue;
                    }

                    StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(powerMeters[0].MaxMeasurePowerPosition);

                    var pPower = await GetPowerAsync(OpticsPolarizationModeEnum.P);
                    var sPower = await GetPowerAsync(OpticsPolarizationModeEnum.S);
                    var cPower = await GetPowerAsync(OpticsPolarizationModeEnum.C);
                    CalibratingItem.Item.OpticsPolarizationModeEnumMeasurePowers = new ConcurrentDictionary<OpticsPolarizationModeEnum, double>
                    {
                        [OpticsPolarizationModeEnum.P] = pPower,
                        [OpticsPolarizationModeEnum.S] = sPower,
                        [OpticsPolarizationModeEnum.C] = cPower
                    };

                    Logger.LogHtmlInformation("Power", HtmlHeaderLevelEnum.Header5, new HtmlBullet(new
                    {
                        pPower,
                        sPower,
                        cPower
                    }), HtmlLogUniqueId.LoggingHtml());
                }

                var levelBullet = new HtmlBullet(new
                {
                    Levels = new HtmlTable([.. CalibratingItem.Items.Select(t => new { t.Level, t.TargetPMTValue, t.Flatness, t.IsCoarseConverged })])
                });
                if (result) Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, levelBullet, HtmlLogUniqueId.LoggingHtml());
                else Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, levelBullet, HtmlLogUniqueId.LoggingHtml());

                CalibratingItem.IsCalibrated = result;

                Guard.IsTrue(Save([CalibratingItem], cancellationToken));

                return result;

                async Task<double> GetPowerAsync(OpticsPolarizationModeEnum opticsPolarizationModeEnum)
                {
                    try
                    {
                        LaserViewModel.ToggleOpticsAODWorkingMode(OpticsAODWorkingModeEnum.Through);

                        cancellationToken.ThrowIfCancellationRequested();

                        OpticsViewModel.SetPolarizationMode(opticsPolarizationModeEnum);
                        OpticsViewModel.SetCollectorPolarizationMode(OpticsCollectorPolarizationModeEnum.N);

                        await Task.Delay(TimeSpan.FromSeconds(Cache.WaitTime), cancellationToken).ConfigureAwait(false);

                        return LaserViewModel.GetOpticalMeasurePower();
                    }
                    finally
                    {
                        LaserViewModel.ToggleOpticsAODWorkingMode(OpticsAODWorkingModeEnum.Scan);
                    }
                }
            }
            finally
            {
                EndDarkFieldCapture(hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum);
            }
        });
    }

    private async Task<AODUniformityItem.Round> CalibrateItemAsync(AODUniformityItem item, Point hazeBFPosition, CancellationToken cancellationToken)
    {
        var detectImageDirectory = ImageFileDirectory;
        var currentLevel = CalibratingItem.Levels.Single(t => t.Level.Equals(item.Level));
        var levelInformation = CalibratingItem.RemappedLaserLightInformations.Single(t => t.Level.Equals(item.Level));
        var flatCoefficient = levelInformation.Coefficient;

        Logger.LogHtmlInformation($"{item.Level},{flatCoefficient:0.###}", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());

        item.IsCoarseConverged = false;
        item.TargetPMTValue = 0d;
        item.Flatness = 0d;
        item.OpticsPolarizationModeEnum = OpticsPolarizationModeEnum.P;
        item.CoarseRounds = [];
        item.RefineRounds = [];
        item.Window = [];

        Logger.LogHtmlInformation("CoarseCalibrating", HtmlHeaderLevelEnum.Header5, HtmlLogUniqueId.LoggingHtml());

        var window = Generate.Repeat(CalibratingItem.PrescanAODWaveformCount, ToLog10(flatCoefficient)); //Log下辐值
        var initialRound = new AODUniformityItem.Round { Window = [.. CalibratingItem.CreateIssuedWindow(window)] };

        var simulatorImageIndex = 1;
        var simulatorImagePath = $"Uniformity-{levelInformation.Level}-{simulatorImageIndex}.raw";
        await CatchImageAsync($"{simulatorImageIndex}", hazeBFPosition, detectImageDirectory, initialRound, cancellationToken, isNeedReverse: true, isTrimEdges: true, simulatorImagePath: simulatorImagePath, htmlHeaderLevelEnum: HtmlHeaderLevelEnum.Header6);
        initialRound.GroupMeans = CalibratingItem.GetGroupMeans(initialRound.SmoothImageHorizontalProjects);
        item.CoarseRounds = [.. item.CoarseRounds, initialRound];

        var responseCoefficients = currentLevel.ResponseCoefficients;
        var groupCount = CalibratingItem.ImageHorizontalProjectMappings.Count;
        var controlledGroupIndexes = Generate.LinearRangeInt32(0, groupCount - 1).ToArray();

        var targetBrightness = currentLevel.BrightnessMinB;
        var stepCoefficients = Generate.Repeat(groupCount, Cache.InitialStepCoefficient);
        item.TargetPMTValue = targetBrightness;

        AODUniformityItem.Round? savedRound = null;
        double[]? previousGroupBrightness = null;

        #region 粗调

        while (item.IsCoarseConverged == false)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (roundIndex, _, groupMeans, isConverged) = EvaluateConvergence();
            if (isConverged)
            {
                SaveRound(item.CoarseRounds[^1]);
                break;
            }

            if (roundIndex + 1 >= Cache.CoarseCalibratingRetryTimes) break;

            var capturedRound = await AdjustStepSizeAsync(groupMeans);
            item.CoarseRounds = [.. item.CoarseRounds, capturedRound];
        }

        LogRound("CoarseCalibrating Result", item.IsCoarseConverged, item.CoarsePlotDataSource, item.CoarseRounds);

        #endregion

        if (item.IsCoarseConverged == false)
        {
            var bestRound = item.CoarseRounds.MinBy(t => t.Flatness);
            Guard.IsNotNull(bestRound);
            bestRound.IsOk = false;
            bestRound.IsBest = true;
            item.Flatness = bestRound.Flatness;
            item.Window = [.. bestRound.Window];

            return bestRound;
        }

        #region 精修

        Guard.IsNotNull(savedRound);
        Logger.LogHtmlInformation("RefineCalibrating", HtmlHeaderLevelEnum.Header5, HtmlLogUniqueId.LoggingHtml());

        var retryTimes = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (_, flatness, groupMeans, _) = EvaluateConvergence();

            var isFinalCheck = retryTimes >= Cache.RefineNoImprovementRetryTimes;

            if (flatness < savedRound.Flatness)
            {
                SaveRound(item.RefineRounds[^1]);
                retryTimes = 0;
            }

            if (isFinalCheck) break;

            var capturedRound = await AdjustStepSizeAsync(groupMeans);
            retryTimes++;
            capturedRound.RetryTimes = retryTimes;
            item.RefineRounds = [.. item.RefineRounds, capturedRound];
        }

        LogRound("RefineCalibrating Result", item.IsCoarseConverged, item.RefinePlotDataSource, item.RefineRounds);

        #endregion

        item.Window = [.. savedRound.Window];

        var refineIndex = item.RefineRounds.Index().Where(t => ReferenceEquals(t.Item, savedRound)).Select(t => t.Index + 1).FirstOrDefault();
        Logger.LogHtmlInformation("Result", HtmlHeaderLevelEnum.Header5, new HtmlBullet(new
        {
            RefineIndex = refineIndex,
            Level = $"{item.Level}",
            TargetBrightness = item.TargetPMTValue,
            item.Flatness,
            Window = new HtmlPlot2DLinesChart([(string.Empty, item.Window.ToPoints())], string.Empty),
            PrescanAODWaveformProfiles = new HtmlTable([.. savedRound.PrescanAODWaveformProfiles.Select(t => t.ToHtmlAnonymous())]),
            savedRound.RawImageFilePath,
            Image = new HtmlImage(savedRound.ImageFilePath)
        }), HtmlLogUniqueId.LoggingHtml());

        return savedRound;

        void SaveRound(AODUniformityItem.Round round)
        {
            if (savedRound is not null) savedRound.IsBest = false;
            round.IsBest = true;

            savedRound = round;
            item.Flatness = round.Flatness;
            item.IsCoarseConverged = true;

            item.Window = [.. round.Window];
        }

        (int RoundIndex, double Flatness, double[] GroupMeans, bool IsConverged) EvaluateConvergence()
        {
            var roundIndex = item.CoarseRounds.Count + item.RefineRounds.Count - 1;
            var primaryData = item.RefineRounds.Count > 0 ? item.RefineRounds[^1] : item.CoarseRounds[^1];

            var groupMeans = CalibratingItem.GetGroupMeans(primaryData.SmoothImageHorizontalProjects);

            var maximumGroupMean = groupMeans.Max();
            var minimumGroupMean = groupMeans.Min();
            var flatness = maximumGroupMean - minimumGroupMean;
            var maxError = controlledGroupIndexes.Max(index => Math.Abs(groupMeans[index] - targetBrightness));
            var isConverged = maxError < Cache.TargetThreshold;

            primaryData.IsOk = isConverged;
            primaryData.Flatness = flatness;
            primaryData.MaxError = maxError;
            primaryData.MaximumGroupMean = maximumGroupMean;
            primaryData.MinimumGroupMean = minimumGroupMean;

            return (roundIndex, flatness, groupMeans, isConverged);
        }

        void LogRound(string title, bool isConverged, IPlotDataSource plotDataSource, IReadOnlyList<AODUniformityItem.Round> rounds)
        {
            var bullet = new HtmlBullet(new
            {
                IsConverged = isConverged,
                TargetBrightness = targetBrightness,
                Plot = new HtmlContainer(plotDataSource.GetAllHtmlPlot2DLinesCharts()),
                Rounds = new HtmlTable([
                    .. rounds.Select((t, i) => new
                    {
                        Index = i + 1,
                        t.Flatness,
                        t.MaxError,
                        t.MaximumGroupMean,
                        t.MinimumGroupMean
                    })
                ])
            });
            Logger.LogHtmlInformation(title, HtmlHeaderLevelEnum.Header5, bullet, HtmlLogUniqueId.LoggingHtml());
        }

        async Task<AODUniformityItem.Round> AdjustStepSizeAsync(double[] groupMeans)
        {
            if (previousGroupBrightness != null)
            {
                foreach (var groupIndex in controlledGroupIndexes)
                {
                    // 过冲检测: 相邻两轮相比, 某组亮度跨过目标 (两轮偏差异号) 且偏差绝对值扩大时, 缩小该组步长系数: λ_j <- α * λ_j (0 < α < 1); 步长系数只缩小, 不回升.
                    var previousError = previousGroupBrightness[groupIndex] - targetBrightness;
                    var currentError = groupMeans[groupIndex] - targetBrightness;
                    var isCrossTarget = previousError * currentError < 0d;
                    var isAbsoluteErrorLarger = Math.Abs(currentError) > Math.Abs(previousError);
                    if (isCrossTarget && isAbsoluteErrorLarger) stepCoefficients[groupIndex] *= Cache.OvershootStepShrinkCoefficient;
                }
            }

            previousGroupBrightness = groupMeans;
            foreach (var groupIndex in controlledGroupIndexes)
            {
                var sampleIndexes = CalibratingItem.PrescanAODWaveformProfileMappings[groupIndex];
                var groupCoefficient = window[sampleIndexes[0]];
                // 候选值 w_j = w_j + (T - f_j) * λ_j * G_j, 其中 f_j 为本轮该组亮度, λ_j 为该组步长系数.
                var candidate = groupCoefficient + (targetBrightness - groupMeans[groupIndex]) * stepCoefficients[groupIndex] * responseCoefficients[groupIndex];

                foreach (var index in sampleIndexes) window[index] = candidate;
            }

            var capturedRound = new AODUniformityItem.Round { Window = [.. CalibratingItem.CreateIssuedWindow(window)] };
            simulatorImageIndex++;
            simulatorImagePath = $"Uniformity-{levelInformation.Level}-{simulatorImageIndex}.raw";
            await CatchImageAsync($"{simulatorImageIndex}", hazeBFPosition, detectImageDirectory, capturedRound, cancellationToken, isNeedReverse: true, isTrimEdges: true, simulatorImagePath: simulatorImagePath, htmlHeaderLevelEnum: HtmlHeaderLevelEnum.Header6);
            capturedRound.GroupMeans = CalibratingItem.GetGroupMeans(capturedRound.SmoothImageHorizontalProjects);

            return capturedRound;
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task VerifyAsync(CancellationToken cancellationToken)
    {
        var selectedReviewItems = SelectedReviewItems.ToList();

        if (selectedReviewItems.Count == 0)
        {
            DialogWindowProvider.ShowDialog("Please select a review item!", dialogButtonsEnum: DialogButtonsEnum.OK, dialogIconEnum: DialogIconEnum.Warning);

            return;
        }

        await InvokeVerifyAsync(async () =>
        {
            var errorMessageStringBuilder = new StringBuilder();
            var detectImageDirectory = ImageFileDirectory;

            foreach (var selectedReviewItem in selectedReviewItems.OrderBy(t => t.ProductivityInformation))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var title = selectedReviewItem.ProductivityInformation.ToString();

                Cache.ProductivityInformation = selectedReviewItem.ProductivityInformation;

                Logger.LogHtmlInformation(title, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
                {
                    Cache.ProductivityInformation
                }), HtmlLogUniqueId.LoggingHtml());

                selectedReviewItem.VerifyItems = [];

                var calibratedItems = selectedReviewItem.Items.Where(t => t.IsCoarseConverged).OrderBy(t => t.Level).ToArray();
                Guard.IsGreaterThan(calibratedItems.Length, 2);

                var (hazeBFPosition, opticsPolarizationModeEnum, opticsCollectorPolarizationModeEnum) = BeginDarkFieldCapture();
                try
                {
                    Logger.LogHtmlInformation("Verify", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
                    {
                        Cache.VerifyFlatnessThreshold,
                        CalibratedLevels = new HtmlTable([.. calibratedItems.Select(t => new { t.Level, t.LaserLightInformation.Coefficient, t.Flatness, t.IsCoarseConverged })])
                    }), HtmlLogUniqueId.LoggingHtml());

                    var verifyItems = new List<AODUniformityVerifyItem>();
                    for (var index = 0; index < calibratedItems.Length - 1; index++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var lowerItem = calibratedItems[index];
                        var upperItem = calibratedItems[index + 1];

                        var middleWindow = lowerItem.Window.Zip(upperItem.Window, (lower, upper) => FromLog10((ToLog10(lower) + ToLog10(upper)) / 2d)).ToArray();
                        var verifyItem = new AODUniformityVerifyItem
                        {
                            LowerLaserLightInformation = lowerItem.LaserLightInformation.Clone(),
                            UpperLaserLightInformation = upperItem.LaserLightInformation.Clone(),
                            MiddleCoefficient = FromLog10((ToLog10(lowerItem.LaserLightInformation.Coefficient) + ToLog10(upperItem.LaserLightInformation.Coefficient)) / 2d),
                            Window = middleWindow
                        };

                        var verifyTitle = $"{verifyItem.MiddleCoefficient:0.###}";
                        var simulatorImagePath = $"Verify-{verifyItem.MiddleCoefficient:0.###}.raw";
                        await CatchImageAsync(
                            verifyTitle,
                            hazeBFPosition,
                            detectImageDirectory,
                            verifyItem,
                            cancellationToken,
                            isNeedReverse: true,
                            isTrimEdges: true,
                            simulatorImagePath: simulatorImagePath);
                        verifyItem.GroupMeans = selectedReviewItem.GetGroupMeans(verifyItem.SmoothImageHorizontalProjects);

                        verifyItem.Flatness = verifyItem.GroupMeans.Max() - verifyItem.GroupMeans.Min();
                        verifyItem.IsPassed = verifyItem.Flatness <= Cache.VerifyFlatnessThreshold;

                        verifyItems.Add(verifyItem);
                        selectedReviewItem.VerifyItems = [.. verifyItems];
                        selectedReviewItem.VerifyItem = verifyItem;

                        var verifyHtmlBullet = new HtmlBullet(new
                        {
                            verifyItem.LevelPair,
                            verifyItem.MiddleCoefficient,
                            verifyItem.Flatness,
                            verifyItem.IsPassed,
                            Plot = new HtmlContainer(selectedReviewItem.VerifyPlotDataSource.GetAllHtmlPlot2DLinesCharts())
                        });

                        if (verifyItem.IsPassed)
                            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header5, verifyHtmlBullet, HtmlLogUniqueId.LoggingHtml());
                        else
                            Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header5, verifyHtmlBullet, HtmlLogUniqueId.LoggingHtml());
                    }

                    selectedReviewItem.IsVerified = selectedReviewItem.VerifyItems.All(t => t.IsPassed);

                    var verifySummaryHtmlBullet = new HtmlBullet(new
                    {
                        Cache.VerifyFlatnessThreshold,
                        VerifyItems = new HtmlTable([.. selectedReviewItem.VerifyItems.Select(t => new { t.LevelPair, t.MiddleCoefficient, t.Flatness, t.IsPassed })])
                    });
                    if (selectedReviewItem.IsVerified)
                        Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header4, verifySummaryHtmlBullet, HtmlLogUniqueId.LoggingHtml());
                    else
                        Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header4, verifySummaryHtmlBullet, HtmlLogUniqueId.LoggingHtml());
                }
                finally
                {
                    EndDarkFieldCapture(hazeBFPosition, opticsPolarizationModeEnum, opticsCollectorPolarizationModeEnum);
                }
            }

            Guard.IsTrue(Save(selectedReviewItems, cancellationToken));

            var result = selectedReviewItems.All(t => t.IsOk);

            DialogWindowProvider.ShowDialog($"""
                                             Verify : {(result ? "OK" : "Failed")}
                                             {errorMessageStringBuilder}
                                             """,
                dialogButtonsEnum: DialogButtonsEnum.OK,
                dialogIconEnum: result ? DialogIconEnum.Information : DialogIconEnum.Warning);

            return result;
        }).ConfigureAwait(false);
    }

    private (Point HazeBFPosition, OpticsPolarizationModeEnum OpticsPolarizationModeEnum, OpticsCollectorPolarizationModeEnum OpticsCollectorPolarizationModeEnum) BeginDarkFieldCapture()
    {
        var currentOpticsPolarizationModeEnum = OpticsViewModel.GetPolarizationMode();
        var currentCollectorPolarizationModeEnum = OpticsViewModel.GetCollectorPolarizationMode();

        OpticsViewModel.SetPolarizationMode(OpticsPolarizationModeEnum.P);
        OpticsViewModel.SetCollectorPolarizationMode(OpticsCollectorPolarizationModeEnum.N);

        var hazeBFPosition = StageViewModel.MachineToBrightFieldPosition(
            Cache.HazeFindBFMachinePosition == Point.Origin
                ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.HazeModel)
                : Cache.HazeFindBFMachinePosition);
        StageViewModel.SetAbsoluteStageTheta(0d);
        StageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(hazeBFPosition, CalChipSiteModelEnum.HazeModel);

        return (hazeBFPosition, currentOpticsPolarizationModeEnum, currentCollectorPolarizationModeEnum);
    }

    private void EndDarkFieldCapture(Point hazeBFPosition, OpticsPolarizationModeEnum opticsPolarizationModeEnum, OpticsCollectorPolarizationModeEnum opticsCollectorPolarizationModeEnum)
    {
        CIBViewModel.SetAGC(ApplicationCookie.CIBInformations, true);
        CIBViewModel.SetL0K(ApplicationCookie.CIBInformations, true);
        CIBViewModel.SetCIBProfileModeEnum(ApplicationCookie.CIBInformations, CIBProfileModeEnum.PMTLog);
        StageViewModel.SetAbsoluteStageTheta(0d);
        StageViewModel.SetBrightFieldAbsoluteStageXy(hazeBFPosition, CalChipSiteModelEnum.HazeModel);
        OpticsViewModel.SetPolarizationMode(opticsPolarizationModeEnum);
        OpticsViewModel.SetCollectorPolarizationMode(opticsCollectorPolarizationModeEnum);
    }

    private async Task CatchImageAsync(
        string title,
        Point hazeBFPosition,
        string detectImageDirectory,
        CaptureBase item,
        CancellationToken cancellationToken,
        bool isNeedReverse = true,
        bool isTrimEdges = false,
        string simulatorImagePath = "",
        HtmlHeaderLevelEnum htmlHeaderLevelEnum = HtmlHeaderLevelEnum.Header4)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (IsDevelopment)
        {
            CIBViewModel.UseSimulatorImages([
                Path.Combine(
                    SimulatorDirectoryInformation.DirectoryPath,
                    nameof(AOD),
                    nameof(AODUniformityViewModel),
                    simulatorImagePath)
            ]);
        }

        var prescanAODWaveformProfiles = ApplicationCookie.PrescanAODWaveProfiles[Cache.ProductivityInformation];

        foreach (var prescanAODWaveformProfile in prescanAODWaveformProfiles) prescanAODWaveformProfile.ApplyCoefficientWindowList(item.Window);
        LaserViewModel.SetPrescanAODWaveProfiles(Cache.ProductivityInformation.OpticsIlluminationModeEnum, prescanAODWaveformProfiles);

        using var darkFieldImage = await CIBViewModel.GetPMTImageAsync(
            Cache.ProductivityInformation,
            StageCoordinateSystemEnum.Dark,
            hazeBFPosition,
            Cache.ImageWidth,
            Cache.CIBInformation,
            (false, CalChipSiteModelEnum.HazeModel),
            (false, Cache.OpticsConfiguration),
            (false, Cache.CIBConfiguration),
            (true, null),
            false,
            cancellationToken);

        var imageFilePath = Path.Combine(detectImageDirectory, Cache.ProductivityInformation.ToString(), title, $"{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
        darkFieldImage.Image.SaveImage(imageFilePath);

        var imageHorizontalProjects = darkFieldImage.Image.GetHorizontalProjects();
        if (isNeedReverse && CalibratingItem.IsReverse) imageHorizontalProjects = [.. imageHorizontalProjects.Reverse()];
        if (isTrimEdges)
            imageHorizontalProjects =
            [
                .. imageHorizontalProjects.Skip(Cache.ImageHorizontalProjectsSkipCount).Take(imageHorizontalProjects.Length - Cache.ImageHorizontalProjectsSkipCount - Cache.ImageHorizontalProjectsSkipLastCount)
            ];

        item.PrescanAODWaveformProfiles = prescanAODWaveformProfiles;
        item.ImageHorizontalProjects = imageHorizontalProjects;
        item.ImageFilePath = imageFilePath;
        item.RawImageFilePath = darkFieldImage.RawImageFilePath;
        item.Smooth();

        Logger.LogHtmlInformation(title, htmlHeaderLevelEnum, new HtmlBullet(new
        {
            PrescanAODWaveformProfiles = new HtmlTable([.. prescanAODWaveformProfiles.Select(t => t.ToHtmlAnonymous())]),
            darkFieldImage.RawImageFilePath,
            Image = new HtmlImage(imageFilePath)
        }), HtmlLogUniqueId.LoggingHtml());
    }

    private static double ToLog10(double value) => Math.Log10(value);

    private static double FromLog10(double value) => Math.Pow(10d, value);

    private bool Save(IReadOnlyList<AODUniformityDTO> dtos, CancellationToken cancellationToken) => InvokeSave(update =>
    {
        update(Cache);

        foreach (var dto in dtos)
        {
            update(dto);
            Calibrations =
            [
                dto.Clone(),
                .. Calibrations.Where(t => t.ProductivityInformation != dto.ProductivityInformation)
            ];
        }

        ApplicationCookieService.SetCalibrations(Calibrations, cancellationToken);
        ApplicationCookieService.SetCache(Cache, cancellationToken);
    });

    public override void UpdateEntryStatus(CalibrationDTOBase[] calibrations, CancellationToken cancellationToken)
    {
        var temps = Guard.IsAssignableToTypeAndReturn<AODUniformityDTO[]>(calibrations);
        var status = Entry.Status;

        CalibratingStatuses =
        [
            .. ApplicationCookie.OpticsMagTypeProductivityInformations.Select(t => new ProductivityInformationStatus { SelectedItem = t, IsCalibrated = false })
        ];

        Calibrations =
        [
            .. temps
                .Where(t => ApplicationCookie.OpticsMagTypeProductivityInformations.Contains(t.ProductivityInformation))
                .DistinctBy(t => t.ProductivityInformation)
                .Select(t =>
                {
                    CalibratingStatuses.Single(tt => tt.SelectedItem == t.ProductivityInformation).IsCalibrated = t.IsCalibrated;

                    return t;
                })
        ];

        status.TotalCalibrationCount = ApplicationCookie.OpticsMagTypeProductivityInformations.Count;
        status.CalibratedCount = Calibrations.Count(t => t.IsCalibrated);
        status.VerifiedCount = Calibrations.Count(t => t.IsVerified);
        status.Details =
        [
            .. ApplicationCookie.OpticsMagTypeProductivityInformations.Select(productivityInformation =>
            {
                var item = Calibrations.SingleOrDefault(t => t.ProductivityInformation == productivityInformation);

                return new CalibrationViewModelStatus.Detail(
                    productivityInformation.ToString(),
                    item?.IsCalibrated,
                    item?.IsVerified);
            })
        ];
    }

    #endregion 校准
}