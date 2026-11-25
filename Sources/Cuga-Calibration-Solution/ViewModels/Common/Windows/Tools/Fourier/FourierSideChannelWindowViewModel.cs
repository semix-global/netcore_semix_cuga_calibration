using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Microscope.CalChip;
using Core.Models.Models.Setting;
using CugaCalibration.Core.Services.Interfaces;
using Local.SQL.Cache.Providers.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM.Providers;
using Net.Utilities.WPF.MVVM.ViewModels.Bases;
using System.Globalization;
using System.IO;
using CommunityToolkit.Diagnostics;
using Core.Models.Enums.Stage;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Core.Models.Models.Fourier.SideChannelFlexibleAperture;
using Core.Models.Models.Fourier.SideChannelSpecularBlocker;
using CugaCalibration.ViewModels.Common.Windows.Tools.Alignment;
using Microsoft.Extensions.Hosting;
using Net.Utilities.Calibration;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Helpers.Helpers.Structs;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

[IOCAppService(ServiceType = typeof(FourierSideChannelWindowViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class FourierSideChannelWindowViewModel(
    StageViewModel stageViewModel,
    AfViewModel afViewModel,
    CIBViewModel cibViewModel,
    FourierViewModel fourierViewModel,
    ICacheProvider cacheProvider,
    IApplicationCookieService applicationCookieCacheProvider,
    IDialogWindowProvider dialogWindowProvider,
    IOptions<ApplicationSetting> options,
    CalibrationSetting calibrationSetting,
    ApplicationCookie applicationCookie,
    AlignmentUserControlViewModel alignmentUserControlViewModel,
    ILogger<FourierSideChannelWindowViewModel> logger,
    IHostEnvironment hostEnvironment) : ViewModelBase
{
    public string Name { get; } = "StageMap";

    public CalibrationSetting CalibrationSetting { get; } = calibrationSetting;

    public ApplicationCookie ApplicationCookie { get; } = applicationCookie;

    public AlignmentUserControlViewModel AlignmentUserControlViewModel { get; } = alignmentUserControlViewModel;

    public bool IsDevelopment { get; } = hostEnvironment.IsDevelopment();

    [ObservableProperty]
    public partial ApplicationCookie.SimulatorDirectoryInformation SimulatorDirectoryInformation { get; set; } = new();

    public string ImageFileDirectory => Path.Combine(options.Value.AppHomeDirectory, "Images", nameof(FourierSideChannelWindowViewModel), DateTime.Now.ToString(Constants.ShortFileDateTimeFormat, CultureInfo.InvariantCulture));

    public string[] Steps { get; } =
    [
        "Step 1 Alignment",
        "Step 2 Get Origin Image",
        "Step 3 Get Blocker Image"
    ];

    public Guid HtmlLogUniqueId { get; private set; }

    [DefaultCache]
    [ObservableProperty]
    public partial FourierSideChannelCache Cache { get; set; } = new();

    [ObservableProperty]
    public partial FourierPupilCameraAlignmentDTO FourierPupilCameraAlignment { get; set; } = new();

    [ObservableProperty]
    public partial FourierSideChannelFlexibleApertureDTO FourierSideChannelFlexibleAperture { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [RelayCommand]
    private async Task LoadedAsync()
    {
        await Task.Run(() =>
        {
            Cache = cacheProvider.GetOrDefault<FourierSideChannelCache>();

            FourierPupilCameraAlignment = applicationCookieCacheProvider.GetCalibration<FourierPupilCameraAlignmentDTO>();
            FourierSideChannelFlexibleAperture = applicationCookieCacheProvider.GetCalibration<FourierSideChannelFlexibleApertureDTO>();
            MicroscopeCalChip = applicationCookieCacheProvider.GetCalibration<MicroscopeCalChipDTO>();

            if (Cache.FourierSideChannelSpecularBlocker.Channel1Item.Rods.Length != FourierSideChannelFlexibleAperture.Channel1Item.RodResults.Length
                || Cache.FourierSideChannelSpecularBlocker.Channel2Item.Rods.Length != FourierSideChannelFlexibleAperture.Channel2Item.RodResults.Length)
            {
                Cache.FourierSideChannelSpecularBlocker = new FourierSideChannelSpecularBlockerDTO(FourierSideChannelFlexibleAperture.Channel1Item.RodResults.Length);
            }
        }).ConfigureAwait(true);
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step0Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(0, async () =>
    {
        var detectImageDirectory = ImageFileDirectory;
        var fourierPupilCameraAlignmentItem = item.ChannelId switch
        {
            1 => FourierPupilCameraAlignment.Channel1Item,
            2 => FourierPupilCameraAlignment.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierPupilCameraAlignmentDTOItem>(nameof(item.ChannelId))
        };
        var flexibleApertureItem = item.ChannelId switch
        {
            1 => FourierSideChannelFlexibleAperture.Channel1Item,
            2 => FourierSideChannelFlexibleAperture.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierSideChannelFlexibleApertureDTOItem>(nameof(item.ChannelId))
        };

        logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            fourierPupilCameraAlignmentItem.ROI.ImageROI,
            flexibleApertureItem.MinMotorAbsoluteValue,
            flexibleApertureItem.MaxMotorAbsoluteValue,
            detectImageDirectory
        }), HtmlLogUniqueId.LoggingHtml());

        Guard.IsNotNullOrWhiteSpace(fourierPupilCameraAlignmentItem.ROIFourierImageFilePath);
        Guard.IsTrue(fourierPupilCameraAlignmentItem.ROI.ImageROI is { Width: > 0d, Height: > 0d });
        Guard.IsEqualTo(flexibleApertureItem.RodResults.Length, item.Rods.Length);

        item.Reset();

        var shinyBFPosition = stageViewModel.MachineToBrightFieldPosition(Cache.FourierSideChannelSpecularBlockerCache.Item.FindBFMachinePosition);
        var startCurrentShinyBFPosition = cibViewModel.GetCIBInformationPosition(
            StageCoordinateSystemEnum.Dark,
            Cache.FourierSideChannelSpecularBlockerCache.ProductivityInformation,
            CalibrationSetting.SettingCommonParam.MainCIBInformation,
            shinyBFPosition,
            Cache.FourierSideChannelSpecularBlockerCache.Item.MicroscopeLensInformation);

        stageViewModel.SetAbsoluteStageTheta(0d);
        stageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(startCurrentShinyBFPosition, Cache.FourierSideChannelSpecularBlockerCache.Item.CalChipSiteModelEnum);
        afViewModel.ToggleDarkFieldEnable(true);

        try
        {
            try
            {
                fourierViewModel.Home(item.ChannelId);

                Grab(0);
            }
            finally
            {
                logger.LogHtmlInformation("Image", HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToImageHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());
            }

            return true;
        }
        finally
        {
            stageViewModel.SetAbsoluteStageTheta(0d);
            stageViewModel.SetBrightFieldAbsoluteStageXy(startCurrentShinyBFPosition, Cache.FourierSideChannelSpecularBlockerCache.Item.CalChipSiteModelEnum);
        }

        void Grab(int stepIndex)
        {
            if (IsDevelopment)
            {
                fourierViewModel.UseSimulatorImage(Path.Combine(
                    ApplicationCookie.SimulatorDirectoryInformation.DirectoryPath,
                    nameof(Fourier),
                    nameof(FourierSideChannelSpecularBlockerViewModel),
                    $"Channel{item.ChannelId}_Step{stepIndex}.jpg"));
            }

            using var bitmapImage = fourierViewModel.GetImage(
                Cache.ProductivityInformation,
                shinyBFPosition,
                Cache.Item.ScanLength,
                item.ChannelId,
                (false, Cache.Item.LaserLightInformation),
                false);
            var imageFilePath = Path.Combine(detectImageDirectory, $"Channel{item.ChannelId}", $"Step{stepIndex}_Fourier_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
            DirectoryHelper.CreateFileDirectoryIfNotExists(imageFilePath);
            bitmapImage.SaveImage(imageFilePath);
            var roiFourierImageFilePath = Path.Combine(Path.GetDirectoryName(imageFilePath) ?? string.Empty, $"{Path.GetFileNameWithoutExtension(imageFilePath)}_ROI_{fourierPupilCameraAlignmentItem.ROI.ImageROI}{Path.GetExtension(imageFilePath)}");

            using var roiBitmapImageDrawable = bitmapImage.ToROI(fourierPupilCameraAlignmentItem.ROI.ImageROI);
            roiBitmapImageDrawable.SaveImage(roiFourierImageFilePath);

            switch (stepIndex)
            {
                case 0:
                    item.Step0FourierImageFilePath = roiFourierImageFilePath;

                    break;

                case 1:
                    item.Step1FourierImageFilePath = roiFourierImageFilePath;

                    break;

                default:
                    ThrowHelper.ThrowArgumentOutOfRangeException(nameof(stepIndex));

                    break;
            }
        }

        return true;
    }, isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step1Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(1, async () => { return true; }, isSilent, cancellationToken).ConfigureAwait(false);

    private async Task<bool> InvokeCalibrateAsync(bool isActionStep0, bool isActionStep1, CancellationToken cancellationToken)
    {
        var item = Cache.ChannelId switch
        {
            1 => Cache.FourierSideChannelSpecularBlocker.Channel1Item,
            2 => Cache.FourierSideChannelSpecularBlocker.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierSideChannelSpecularBlockerDTOItem>(nameof(Cache.ChannelId))
        };

        var cache = Cache.FourierSideChannelSpecularBlockerCache;

        var detectImageDirectory = ImageFileDirectory;
        var fourierPupilCameraAlignmentItem = item.ChannelId switch
        {
            1 => FourierPupilCameraAlignment.Channel1Item,
            2 => FourierPupilCameraAlignment.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierPupilCameraAlignmentDTOItem>(nameof(item.ChannelId))
        };
        var flexibleApertureItem = item.ChannelId switch
        {
            1 => FourierSideChannelFlexibleAperture.Channel1Item,
            2 => FourierSideChannelFlexibleAperture.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierSideChannelFlexibleApertureDTOItem>(nameof(item.ChannelId))
        };

        logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            Cache.ChannelId,
            cache.ProductivityInformation,
            cache.Item.MicroscopeLensInformation,
            cache.Item.LaserLightInformation,
            OpticsConfiguration = new HtmlQuote(cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
            cache.Item.ScanLength,
            cache.Item.CalChipSiteModelEnum,
            cache.Item.FindBFMachinePosition,
            fourierPupilCameraAlignmentItem.ROI.ImageROI,
            flexibleApertureItem.MinMotorAbsoluteValue,
            flexibleApertureItem.MaxMotorAbsoluteValue,
            detectImageDirectory
        }), HtmlLogUniqueId.LoggingHtml());

        Guard.IsNotNullOrWhiteSpace(fourierPupilCameraAlignmentItem.ROIFourierImageFilePath);
        Guard.IsTrue(fourierPupilCameraAlignmentItem.ROI.ImageROI is { Width: > 0d, Height: > 0d });
        Guard.IsEqualTo(flexibleApertureItem.RodResults.Length, item.Rods.Length);

        item.Reset();

        var shinyBFPosition = stageViewModel.MachineToBrightFieldPosition(cache.Item.FindBFMachinePosition);
        var startCurrentShinyBFPosition = cibViewModel.GetCIBInformationPosition(
            StageCoordinateSystemEnum.Dark,
            cache.ProductivityInformation,
            CalibrationSetting.SettingCommonParam.MainCIBInformation,
            shinyBFPosition,
            cache.Item.MicroscopeLensInformation);

        stageViewModel.SetAbsoluteStageTheta(0d);
        stageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(startCurrentShinyBFPosition, cache.Item.CalChipSiteModelEnum);
        afViewModel.ToggleDarkFieldEnable(true);

        try
        {
            if (isActionStep0)
            {
                var isSuccess = false;

                try
                {
                    fourierViewModel.Home(item.ChannelId);

                    Grab(0);

                    isSuccess = true;
                }
                finally
                {
                    if (isSuccess) logger.LogHtmlInformation("Image", HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToImageHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());
                    else logger.LogHtmlError("Image", HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToImageHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());
                }

                return isSuccess;
            }

            if (isActionStep1)
            {
                var isSuccess = false;
                try
                {
                    await item.CalibratingAsync(flexibleApertureItem, cancellationToken);

                    fourierViewModel.SetRods(
                        item.ChannelId,
                        [.. item.Rods.OrderBy(t => t.Index).Select(t => t.MotorAbsoluteValue)]);
                    Grab(1);

                    item.Review();

                    isSuccess = true;
                }
                finally
                {
                    if (isSuccess) logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());
                    else logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());
                }

                return isSuccess;
            }

            return ThrowHelper.ThrowArgumentOutOfRangeException<bool>("No action step selected");
        }
        finally
        {
            stageViewModel.SetAbsoluteStageTheta(0d);
            stageViewModel.SetBrightFieldAbsoluteStageXy(startCurrentShinyBFPosition, cache.Item.CalChipSiteModelEnum);
        }

        void Grab(int stepIndex)
        {
            if (IsDevelopment)
            {
                fourierViewModel.UseSimulatorImage(Path.Combine(
                    SimulatorDirectoryInformation.DirectoryPath,
                    nameof(Common),
                    nameof(Windows),
                    nameof(Tools),
                    nameof(Fourier),
                    nameof(FourierSideChannelWindowViewModel),
                    $"Channel{item.ChannelId}_Step{stepIndex}.jpg"));
            }

            using var bitmapImage = fourierViewModel.GetImage(
                cache.ProductivityInformation,
                shinyBFPosition,
                cache.Item.ScanLength,
                item.ChannelId,
                (false, cache.Item.LaserLightInformation),
                false);
            var imageFilePath = Path.Combine(detectImageDirectory, $"Channel{item.ChannelId}", $"Step{stepIndex}_Fourier_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
            DirectoryHelper.CreateFileDirectoryIfNotExists(imageFilePath);
            bitmapImage.SaveImage(imageFilePath);
            var roiFourierImageFilePath = Path.Combine(Path.GetDirectoryName(imageFilePath) ?? string.Empty, $"{Path.GetFileNameWithoutExtension(imageFilePath)}_ROI_{fourierPupilCameraAlignmentItem.ROI.ImageROI}{Path.GetExtension(imageFilePath)}");

            using var roiBitmapImageDrawable = bitmapImage.ToROI(fourierPupilCameraAlignmentItem.ROI.ImageROI);
            roiBitmapImageDrawable.SaveImage(roiFourierImageFilePath);

            switch (stepIndex)
            {
                case 0:
                    item.Step0FourierImageFilePath = roiFourierImageFilePath;

                    break;

                case 1:
                    item.Step1FourierImageFilePath = roiFourierImageFilePath;

                    break;

                default:
                    ThrowHelper.ThrowArgumentOutOfRangeException(nameof(stepIndex));

                    break;
            }
        }
    }

    [RelayCommand]
    private void Close()
    {
        try
        {
            Step1CancelCommand.Execute(null);
            Step0CancelCommand.Execute(null);

            using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            Cache.Id = 0;
            cacheProvider.Set(Cache, cancellationTokenSource.Token);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save cache");
        }

        CloseView(null);
    }

    private async Task<bool> InvokeAsync(
        int stepIndex,
        Func<Task<bool>> func,
        bool isSilent,
        CancellationToken cancellationToken)
    {
        return await Task.Run(async () =>
        {
            var isInitHtmlLog = isSilent == false || stepIndex == 0;
            var isEndHtml = isSilent == false || stepIndex == Steps.Length - 1;

            HtmlLogUniqueId = isInitHtmlLog ? Guid.NewGuid() : HtmlLogUniqueId;

            if (isInitHtmlLog) logger.LogHtmlInformation(Name, HtmlHeaderLevelEnum.Header1, HtmlLogUniqueId.LoggingHtml());
            logger.LogHtmlInformation(Steps[stepIndex], HtmlHeaderLevelEnum.Header2, HtmlLogUniqueId.LoggingHtml());
            logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(Cache.ToHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());

            var isSuccess = false;
            try
            {
                isSuccess = await func().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (ex is OperationCanceledException)
                {
                    if (isSilent) isEndHtml = true;

                    dialogWindowProvider.ShowDialog($"{Name}: {Steps[stepIndex]} Canceled", DialogButtonsEnum.OK, DialogIconEnum.Warning);
                    logger.LogHtmlWarning("Canceled", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                    return false;
                }

                dialogWindowProvider.ShowDialog($"""
                                                 {Name}: {Steps[stepIndex]} Failed
                                                 {ex.Message}
                                                 """, DialogButtonsEnum.OK, DialogIconEnum.Warning);
                logger.LogHtmlError(ex, Name, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
            }
            finally
            {
                if (isEndHtml || isSuccess == false)
                    logger.LogHtmlInformation(HtmlLogUniqueId.LoggedEndHtml($"{(isSilent ? "All" : Steps[stepIndex].Replace(" ", string.Empty))}_{(isSuccess ? "OK" : "Failed")}"));
            }

            if (isSuccess)
            {
                if (isEndHtml) dialogWindowProvider.ShowDialog($"{Name}: {(isSilent ? "All" : Steps[stepIndex])} Success");
            }
            else
                dialogWindowProvider.ShowDialog($"{Name}: {Steps[stepIndex]} Error", DialogButtonsEnum.OK, DialogIconEnum.Warning);

            return isSuccess;
        }, cancellationToken).ConfigureAwait(false);
    }
}