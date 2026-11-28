using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Models.Enums.CIB;
using Core.Models.Enums.Optics;
using Core.Models.Enums.Stage;
using Core.Models.Models.Common.Alignment;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.DarkField;
using Core.Models.Models.Common.Pattern;
using Core.Models.Models.Setting;
using CugaCalibration.ViewModels.Common.Windows.Tools.Alignment;
using Local.SQL.Cache.Providers.Bases;
using Local.SQL.Cache.Providers.Services.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Models;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.ScottPlot;
using Net.Utilities.ScottPlot.Extensions;
using Net.Utilities.ScottPlot.Interfaces;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM;
using Net.Utilities.WPF.MVVM.Providers;
using Net.Utilities.WPF.MVVM.Services;
using Net.Utilities.WPF.MVVM.ViewModels.Bases;
using System.IO;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Optics;

public sealed partial class OpticsCrossTalkCache : ObservableCacheBase
{
    [ObservableProperty]
    public partial OpticsIlluminationModeEnum OpticsIlluminationModeEnum { get; set; } = OpticsIlluminationModeEnum.OI;

    [ObservableProperty]
    public partial ProductivityInformation ProductivityInformation { get; set; } = ProductivityInformation.Default;

    [ObservableProperty]
    public partial CalChipSiteModelEnum CalChipSiteModelEnum { get; set; } = CalChipSiteModelEnum.DswModel;

    [ObservableProperty]
    public partial OpticsConfiguration OpticsConfiguration { get; set; } = new();

    [ObservableProperty]
    public partial CIBConfiguration CIBConfiguration { get; set; } = new()
    {
        IsAutoGainControl = true,
        IsL0K = false,
        CIBProfileMode = CIBProfileModeEnum.PMTLog,
        IsKeepRawImageCIBProfileModeEnum = false
    };

    [ObservableProperty]
    public partial LaserLightInformation LaserLightInformation { get; set; } = null!;

    [ObservableProperty]
    public partial IReadOnlyList<CIBInformation> CIBInformations { get; set; } = [];

    [ObservableProperty]
    public partial int ImageWidth { get; set; } = 1000;

    [ObservableProperty]
    public partial Point ScribeFindPosition { get; set; } = Point.Origin;

    [ObservableProperty]
    public partial Point TopSignalFindPosition { get; set; } = Point.Origin;

    [ObservableProperty]
    public partial Point BottomSignalFindPosition { get; set; } = Point.Origin;

    [ObservableProperty]
    public partial double Threshold { get; set; } = 1500d;

    [ObservableProperty]
    public partial Rect SignalROI { get; set; } = Rect.Empty;

    [ObservableProperty]
    public partial Rect QuietROI { get; set; } = Rect.Empty;

    [ObservableProperty]
    public partial AlignmentResultDto AlignmentResult { get; set; } = new();

    [ObservableProperty]
    public partial string CropSignalFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CropQuietFilePath { get; set; } = string.Empty;
}

public sealed partial class OpticsCrossTalkDTO : ObservableObject
{
    [ObservableProperty]
    public partial bool IsOk { get; set; } = false;

    [ObservableProperty]
    public partial CIBInformation CIBInformation { get; set; } = CIBInformation.Default;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CrossTalk))]
    public partial OpticsCrossTalkDTOItem ScribeResult { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AverageSignalGray))]
    public partial OpticsCrossTalkDTOItem TopSignalResult { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AverageSignalGray))]
    public partial OpticsCrossTalkDTOItem BottomSignalResult { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CrossTalk))]
    public partial double QuietGray { get; set; }

    [ObservableProperty]
    public partial Point[] QuietDBPoints { get; set; } = [];

#pragma warning disable IDE0079
#pragma warning disable CS0657

    [ObservableProperty]
    [Newtonsoft.Json.JsonIgnore]
    public partial IPlotDataSource PlotDataSource { get; set; } = new PlotDataSource();

#pragma warning restore CS0657
#pragma warning restore IDE0079

    public double AverageSignalGray => (TopSignalResult.SignalGray + BottomSignalResult.SignalGray) / 2d;

    public double CrossTalk => ScribeResult.SignalGray - QuietGray;

    public double Radio => AverageSignalGray / CrossTalk;

    public OpticsCrossTalkDTO()
    {
        PlotDataSource.SetTitle("Y Projection(Y: dB - X: pix)");
    }

    partial void OnScribeResultChanged(OpticsCrossTalkDTOItem? oldValue, OpticsCrossTalkDTOItem newValue) => RefreshPlot();

    partial void OnTopSignalResultChanged(OpticsCrossTalkDTOItem? oldValue, OpticsCrossTalkDTOItem newValue) => RefreshPlot();

    partial void OnBottomSignalResultChanged(OpticsCrossTalkDTOItem? oldValue, OpticsCrossTalkDTOItem newValue) => RefreshPlot();

    partial void OnQuietDBPointsChanged(Point[] value) => RefreshPlot();

    private void RefreshPlot()
    {
        try
        {
            var scatterLines = PlotDataSource.GetOrAddScatterLines(4);

            scatterLines[0].Update("Scribe Signal", ScribeResult.DBPoints, Net.Utilities.ScottPlot.Helper.Constants.Category10.GetColor(0));
            scatterLines[1].Update("Scribe Quiet", QuietDBPoints, Net.Utilities.ScottPlot.Helper.Constants.Category10.GetColor(1));
            scatterLines[2].Update("Top Signal", TopSignalResult.DBPoints, Net.Utilities.ScottPlot.Helper.Constants.Category10.GetColor(2));
            scatterLines[3].Update("Bottom Signal", BottomSignalResult.DBPoints, Net.Utilities.ScottPlot.Helper.Constants.Category10.GetColor(3));
        }
        finally
        {
            PlotDataSource.AutoScaleRefresh();
        }
    }

    public object ToHtmlAnonymous(Rect quietRoi, Rect signalRoi) => new
    {
        CIBInformation,
        IsOk,
        CrossTalk,
        Radio,
        ScatterPlotControl = new HtmlContainer([.. PlotDataSource.GetAllHtmlPlot2DLinesCharts()]),
        ScribeResult = new HtmlBullet(ScribeResult.ToHtmlAnonymous(quietRoi, signalRoi)),
        TopSignalResult = new HtmlBullet(TopSignalResult.ToHtmlAnonymous(signalRoi)),
        BottomSignalResult = new HtmlBullet(BottomSignalResult.ToHtmlAnonymous(signalRoi)),
        QuietGray,
        SignalGrayAverage = AverageSignalGray
    };
}

public sealed partial class OpticsCrossTalkDTOItem : ObservableObject
{
    [ObservableProperty]
    public partial double SignalGray { get; set; }

    [ObservableProperty]
    public partial string RawImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double[] YProjects { get; set; } = [];

    [ObservableProperty]
    public partial Point[] DBPoints { get; set; } = [];

    public object ToHtmlAnonymous(params Rect[] rois) => new
    {
        SignalGray,
        RawImageFilePath,
        OriginImage = new HtmlImage(ImageFilePath, htmlImageOverlays: [.. rois.Select(t => new HtmlImageRectangleOverlay(t))])
    };
}

[IOCAppService(ServiceType = typeof(OpticsCrossTalkWindowViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class OpticsCrossTalkWindowViewModel(
    MicroscopeViewModel microscopeViewModel,
    ICacheProvider cacheProvider,
    StageViewModel stageViewModel,
    CIBViewModel cibViewModel,
    IOptions<ApplicationSetting> options,
    ApplicationCookie applicationCookie,
    CreateRoiWindowViewModel createRoiWindowViewModel,
    IWindowManagerService windowManagerService,
    IDialogWindowProvider dialogWindowProvider,
    IHostEnvironment hostEnvironment,
    CalibrationSetting calibrationSetting,
    ILogger<OpticsCrossTalkWindowViewModel> logger) : ViewModelBase
{
    private static readonly string RoiSimulatorImageFilePath = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory,
        @"Assets\Data\CrossTalk\Template\scribe.raw");

    public string Name => "Collection Cross Talk";

    public IReadOnlyList<string> Steps { get; } =
    [
        "Step 1 Alignment",
        "Step 2 Quiet Region ROI",
        "Step 3 Signal Region ROI",
        "Step 4 Cross Talk"
    ];

    public string ImageDirectory => Path.Combine(options.Value.AppHomeDirectory, "Images", nameof(OpticsCrossTalkWindowViewModel), DateTime.Now.ToString(Constants.ShortFileDateTimeFormat));

    public ApplicationCookie ApplicationCookie => applicationCookie;

    public Guid HtmlLogUniqueId { get; private set; }

    [ObservableProperty]
    public partial AlignmentUserControlViewModel AlignmentUserControlViewModel { get; set; } = HostApplication.GetRequiredService<AlignmentUserControlViewModel>();

    [DefaultCache]
    [ObservableProperty]
    public partial OpticsCrossTalkCache Cache { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<OpticsCrossTalkDTO> Results { get; set; } = [];

    [RelayCommand]
    private void Loaded()
    {
        Cache = cacheProvider.GetOrDefault<OpticsCrossTalkCache>();

        if (Cache.CIBInformations.All(ApplicationCookie.CIBInformations.Contains) == false) Cache.CIBInformations = [];
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task Step0Async(CancellationToken cancellationToken)
    {
        await InvokeAsync(0, async () =>
        {
            AlignmentUserControlViewModel.CalChipSiteModelEnum = Cache.CalChipSiteModelEnum;
            AlignmentUserControlViewModel.ProductivityInformation = Cache.ProductivityInformation;

            dialogWindowProvider.TryShowDialog("Yes: use dark field alignment? No: to use bright field alignment ?",
                out var dialogResult,
                DialogButtonsEnum.YesNo,
                DialogIconEnum.Question);

            AlignmentUserControlViewModel.IsDarkFieldAlignment = dialogResult == DialogResultEnum.Yes;

            await AlignmentUserControlViewModel.AlignmentAsync(cancellationToken).ConfigureAwait(false);

            var alignmentResult = AlignmentUserControlViewModel.AlignmentResult;

            logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
            {
                Cache.CalChipSiteModelEnum,
                AlignmentUserControlViewModel.IsDarkFieldAlignment,
                AlignmentResult = new HtmlQuote(alignmentResult.ToHtmlAnonymous())
            }), HtmlLogUniqueId.LoggingHtml());

            stageViewModel.SetBrightFieldAbsoluteStageXy(stageViewModel.MachineToBrightFieldPosition((alignmentResult.MarkPoint1 + (Vector)alignmentResult.MarkPoint2) / 2d), CalChipSiteModelEnum.DswModel);

            Cache.AlignmentResult = alignmentResult;

            return true;
        }).ConfigureAwait(false);
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task Step1Async(CancellationToken cancellationToken)
    {
        await InvokeAsync(1, async () =>
        {
            await DrawROIAsync(true, cancellationToken).ConfigureAwait(false);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task Step2Async(CancellationToken cancellationToken)
    {
        await InvokeAsync(2, async () =>
        {
            await DrawROIAsync(false, cancellationToken).ConfigureAwait(false);

            return true;
        });
    }

    private async Task DrawROIAsync(bool isQuietRegion, CancellationToken cancellationToken)
    {
        var isDevelopment = hostEnvironment.IsDevelopment();
        if (isDevelopment) cibViewModel.UseSimulatorImages([RoiSimulatorImageFilePath]);

        DarkFieldImageDTO darkFieldImageDto;
        try
        {
            darkFieldImageDto = await cibViewModel.GetPMTImageAsync(
                Cache.ProductivityInformation,
                StageCoordinateSystemEnum.Bright,
                Cache.ScribeFindPosition,
                Cache.ImageWidth,
                ApplicationCookie.CIBInformations.Single(t => t == calibrationSetting.SettingCommonParam.MainCIBInformation),
                (false, Cache.CalChipSiteModelEnum),
                (false, Cache.OpticsConfiguration),
                (false, new CIBConfiguration
                {
                    CIBProfileMode = CIBProfileModeEnum.PMTLog,
                    IsAutoGainControl = true,
                    IsL0K = false,
                    IsKeepRawImageCIBProfileModeEnum = true
                }),
                (false, Cache.LaserLightInformation),
                false,
                cancellationToken);
        }
        finally
        {
            if (isDevelopment) cibViewModel.UseSimulatorImages(null);
        }

        using var _ = darkFieldImageDto;

        var directory = Path.Combine(ImageDirectory, "ROI", $"{(isQuietRegion ? "Quiet" : "Signal")}");
        var filePath = Path.Combine(directory, $"Origin_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
        darkFieldImageDto.Image.SaveImage(filePath);
        createRoiWindowViewModel.ImageFilePath = filePath;

        if (windowManagerService.ShowDialog(createRoiWindowViewModel) == false) ThrowHelper.ThrowOperationCanceledException<bool>("Generate ROI");

        using var drawImage = darkFieldImageDto.Image.ToROI(createRoiWindowViewModel.Rect);
        var drawFilePath = Path.Combine(directory, $"Draw_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
        drawImage.SaveImage(drawFilePath);

        if (isQuietRegion)
        {
            Cache.QuietROI = createRoiWindowViewModel.Rect;
            Cache.CropQuietFilePath = drawFilePath;
        }
        else
        {
            Cache.SignalROI = createRoiWindowViewModel.Rect;
            Cache.CropSignalFilePath = drawFilePath;
        }

        logger.LogHtmlInformation("Create ROI", HtmlHeaderLevelEnum.Header4, new HtmlBullet(new
        {
            createRoiWindowViewModel.Rect,
            Image = new HtmlImage(filePath, htmlImageOverlays: [new HtmlImageRectangleOverlay(createRoiWindowViewModel.Rect)])
        }), HtmlLogUniqueId.LoggingHtml());
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task Step3Async(CancellationToken cancellationToken)
    {
        await InvokeAsync(3, async () =>
        {
            logger.LogHtmlInformation("Diagnosis Param", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
            {
                Cache.OpticsIlluminationModeEnum,
                Cache.ProductivityInformation,
                Cache.CalChipSiteModelEnum,
                CIBInformations = string.Join(", ", Cache.CIBInformations),
                Cache.ImageWidth,
                Cache.ScribeFindPosition,
                Cache.TopSignalFindPosition,
                Cache.BottomSignalFindPosition,
                Cache.LaserLightInformation,
                Cache.QuietROI,
                Cache.SignalROI,
                Cache.Threshold,
                CibConfiguration = new HtmlQuote(Cache.CIBConfiguration.ToHtmlAnonymous()),
                OpticsConfiguration = new HtmlQuote(Cache.OpticsConfiguration.ToHtmlAnonymous())
            }), HtmlLogUniqueId.LoggingHtml());

            Results = [];

            foreach (var cibInformations in Cache.CIBInformations.GroupBy(t => t.PMTId)
                         .OrderBy(t => t.Key)
                         .Select(gg => gg.OrderBy(t => t).ToArray()))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var scribeResults = await ActionAsync(Cache.ScribeFindPosition, cibInformations, cancellationToken, "scribe").ConfigureAwait(false);
                var topSignalResults = await ActionAsync(Cache.TopSignalFindPosition, cibInformations, cancellationToken, "top").ConfigureAwait(false);
                var bottomSignalResults = await ActionAsync(Cache.BottomSignalFindPosition, cibInformations, cancellationToken, "bottom").ConfigureAwait(false);

                OpticsCrossTalkDTO[] items =
                [
                    .. cibInformations.Select((t, i) =>
                    {
                        var (size, _, _) = RAWImageFactoryV3.GetSize(scribeResults[i].RawImageFilePath);
                        using var originImage = new DarkFieldImageDTO().AdaptIn(new DarkFieldRawScanImageDTO { CIBInformation = t, IsKeepRawImageCIBProfileModeEnum = false, RawImageCIBProfileModeEnum = CIBProfileModeEnum.PMTLog, RawImageFilePath = scribeResults[i].RawImageFilePath, Size = size });
                        using var quietImage = originImage.Image.ToROI(Cache.QuietROI);
                        var (quietGrayValue, _) = quietImage.GetIntensity();
                        var quietYProjects = quietImage.GetHorizontalProjects();
                        var maxGrayValue = new[]
                            {
                                scribeResults[i].YProjects,
                                topSignalResults[i].YProjects,
                                bottomSignalResults[i].YProjects,
                                quietYProjects
                            }
                            .SelectMany(o => o)
                            .DefaultIfEmpty(double.Epsilon)
                            .Max();

                        scribeResults[i].DBPoints = ToDBPoints(scribeResults[i].YProjects, maxGrayValue);
                        topSignalResults[i].DBPoints = ToDBPoints(topSignalResults[i].YProjects, maxGrayValue);
                        bottomSignalResults[i].DBPoints = ToDBPoints(bottomSignalResults[i].YProjects, maxGrayValue);

                        var dto = new OpticsCrossTalkDTO
                        {
                            CIBInformation = t,
                            QuietGray = quietGrayValue,
                            QuietDBPoints = ToDBPoints(quietYProjects, maxGrayValue),
                            ScribeResult = scribeResults[i],
                            TopSignalResult = topSignalResults[i],
                            BottomSignalResult = bottomSignalResults[i]
                        };
                        dto.IsOk = dto.Radio >= Cache.Threshold;
                        return dto;
                    })
                ];

                Results =
                [
                    .. Results,
                    .. items
                ];

                logger.LogHtmlInformation($"PMT{cibInformations[0].PMTId}", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    Details = new HtmlTable([.. items.Select(t => t.ToHtmlAnonymous(Cache.QuietROI, Cache.SignalROI))])
                }), HtmlLogUniqueId.LoggingHtml());
            }

            var result = Results.All(t => t.IsOk);

            var htmlBullet = new HtmlBullet(new
            {
                Images = new HtmlContainer([
                    new HtmlTable([
                        .. Results
                            .Select(o =>
                                new
                                {
                                    o.CIBInformation,
                                    ScribeImage = o.ScribeResult.RawImageFilePath,
                                    TopSignalImage = o.TopSignalResult.RawImageFilePath,
                                    BottomSignalImage = o.BottomSignalResult.RawImageFilePath
                                })
                    ])
                ]),
                Results = new HtmlContainer([
                    new HtmlTable([
                        .. Results
                            .Select(o =>
                                new
                                {
                                    o.CIBInformation,
                                    o.QuietGray,
                                    ScribeSignalGray = o.ScribeResult.SignalGray,
                                    o.CrossTalk,
                                    TopSignalGray = o.TopSignalResult.SignalGray,
                                    BottomSignalGray = o.BottomSignalResult.SignalGray,
                                    SignalGray = o.AverageSignalGray,
                                    o.Radio,
                                    o.IsOk
                                })
                    ])
                ]),
                Plots = new HtmlContainer([.. Results.Select(o => new HtmlExpand(o.CIBInformation.ToString(), new HtmlContainer([.. o.PlotDataSource.GetAllHtmlPlot2DLinesCharts()])))])
            });
            if (result)
                logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, htmlBullet, HtmlLogUniqueId.LoggingHtml());
            else
                logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, htmlBullet, HtmlLogUniqueId.LoggingHtml());

            return result;
        });
    }

    private async Task<IReadOnlyList<OpticsCrossTalkDTOItem>> ActionAsync(
        Point position,
        CIBInformation[] cibInformations,
        CancellationToken cancellationToken,
        string simulatorImageFolderName)
    {
        return await Task.Run(async () =>
        {
            var crossTalkDTOItems = new List<OpticsCrossTalkDTOItem>();
            var currentStartPosition = cibViewModel.GetCIBInformationPosition(
                StageCoordinateSystemEnum.Dark,
                Cache.ProductivityInformation,
                cibInformations[0],
                position,
                microscopeViewModel.GetCurrentMicroscopeLensInformation());

            var isDevelopment = hostEnvironment.IsDevelopment();
            if (isDevelopment) cibViewModel.UseSimulatorImages(GetSimulatorImageFilePaths(simulatorImageFolderName, cibInformations));

            IReadOnlyList<DarkFieldImageDTO> darkFieldImages;
            try
            {
                darkFieldImages = await cibViewModel.GetPMTImagesAsync(
                    Cache.ProductivityInformation,
                    StageCoordinateSystemEnum.Dark,
                    currentStartPosition,
                    Cache.ImageWidth,
                    [.. cibInformations],
                    (false, Cache.CalChipSiteModelEnum),
                    (false, Cache.OpticsConfiguration),
                    (false, Cache.CIBConfiguration),
                    (false, Cache.LaserLightInformation),
                    false,
                    cancellationToken);
            }
            finally
            {
                if (isDevelopment) cibViewModel.UseSimulatorImages(null);
            }

            foreach (var dto in darkFieldImages)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var imageFileName = $"{dto.CIBInformation}_GUID{Guid.NewGuid()}.png";
                var filePath = Path.Combine(ImageDirectory, imageFileName);
                dto.Image.SaveImage(filePath);

                using var signalImage = dto.Image.ToROI(Cache.SignalROI);
                var (signalGrayValue, _) = signalImage.GetIntensity();

                crossTalkDTOItems =
                [
                    .. crossTalkDTOItems, new OpticsCrossTalkDTOItem
                    {
                        SignalGray = signalGrayValue,
                        RawImageFilePath = dto.RawImageFilePath,
                        ImageFilePath = filePath,
                        YProjects = signalImage.GetHorizontalProjects()
                    }
                ];

                using var _ = dto.Image;
            }

            return crossTalkDTOItems;
        }, cancellationToken);
    }

    private static Point[] ToDBPoints(double[] yProjects, double maxGrayValue)
    {
        var reference = maxGrayValue <= 0d ? double.Epsilon : maxGrayValue;

        Point[] dbPoint =
        [
            .. yProjects.Select((t, i) => new Point(i, 10 * Math.Log10((t <= 0d ? double.Epsilon : t) / reference)))
        ];
        return [.. dbPoint.Where(t => double.IsFinite(t.Y))];
    }

    [RelayCommand]
    private void Close()
    {
        try
        {
            using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            cacheProvider.Set(Cache, cancellationTokenSource.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "{@Name}: Failed to save cache", Name);
        }

        CloseView(true);
    }

    private async Task InvokeAsync(int stepIndex, Func<Task<bool>> func)
    {
        await Task.Run(async () =>
        {
            var isEndHtml = stepIndex == Steps.Count - 1;
            var isInitHtmlLog = stepIndex == 0 || isEndHtml;

            HtmlLogUniqueId = isInitHtmlLog ? Guid.NewGuid() : HtmlLogUniqueId;

            if (isInitHtmlLog) logger.LogHtmlInformation(Name, HtmlHeaderLevelEnum.Header1, HtmlLogUniqueId.LoggingHtml());
            logger.LogHtmlInformation(Steps[stepIndex], HtmlHeaderLevelEnum.Header2, HtmlLogUniqueId.LoggingHtml());

            var isSuccess = false;
            try
            {
                isSuccess = await func().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                isEndHtml = true;

                if (ex is OperationCanceledException)
                {
                    dialogWindowProvider.ShowDialog($"{Name}: Canceled", DialogButtonsEnum.OK, DialogIconEnum.Warning);
                    logger.LogHtmlWarning("Canceled", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                    return false;
                }

                dialogWindowProvider.ShowDialog($"""
                                                 {Name}: Failed
                                                 {ex.Message}
                                                 """, DialogButtonsEnum.OK, DialogIconEnum.Warning);
                logger.LogHtmlError(ex, Name, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
            }
            finally
            {
                if (isEndHtml)
                    logger.LogHtmlInformation(HtmlLogUniqueId.LoggedEndHtml($"{Name}_{(isSuccess ? "OK" : "Failed")}"));
            }

            if (isSuccess)
            {
                if (isEndHtml) dialogWindowProvider.ShowDialog($"{Name}:{Steps[stepIndex]} Success");
            }
            else
                dialogWindowProvider.ShowDialog($"{Name}: {Steps[stepIndex]} Error", DialogButtonsEnum.OK, DialogIconEnum.Warning);

            return isSuccess;
        }).ConfigureAwait(false);
    }

    // 按 Image 子目录和 CIB 通道匹配模拟图路径
    private static string[] GetSimulatorImageFilePaths(string folderName, IReadOnlyList<CIBInformation> cibInformations)
    {
        var directoryPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\CrossTalk\Image", folderName);

        return
        [
            .. cibInformations.Select(cibInformation =>
            {
                var searchPattern = $"*CH{cibInformation.ChannelId}_{cibInformation.PMTId}.raw*";
                var files = Directory.GetFiles(directoryPath, searchPattern);
                if (files.Length == 0) throw new FileNotFoundException(searchPattern);

                return files[0];
            })
        ];
    }
}