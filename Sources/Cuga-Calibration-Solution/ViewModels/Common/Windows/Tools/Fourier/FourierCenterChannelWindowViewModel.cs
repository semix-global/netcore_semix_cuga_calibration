using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Microscope.CalChip;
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
using Core.Models.Models.Fourier.CenterChannelFlexibleAperture;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

[IOCAppService(ServiceType = typeof(FourierCenterChannelWindowViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class FourierCenterChannelWindowViewModel(
    StageViewModel stageViewModel,
    MicroscopeViewModel microscopeViewModel,
    FourierViewModel fourierViewModel,
    CIBViewModel cibViewModel,
    ICacheProvider cacheProvider,
    IApplicationCookieService applicationCookieCacheProvider,
    IDialogWindowProvider dialogWindowProvider,
    IOptions<ApplicationSetting> options,
    ApplicationCookie applicationCookie,
    ILogger<FourierCenterChannelWindowViewModel> logger,
    FourierCenterChannelCommands fourierCenterChannelCommands) : ViewModelBase
{
    public string Name { get; } = "Fourier Center Channel";

    public ApplicationCookie ApplicationCookie { get; } = applicationCookie;

    public FourierCenterChannelCommands FourierCenterChannelCommands { get; } = fourierCenterChannelCommands;

    public string ImageFileDirectory => Path.Combine(options.Value.AppHomeDirectory, "Images", nameof(FourierCenterChannelWindowViewModel), DateTime.Now.ToString(Constants.ShortFileDateTimeFormat, CultureInfo.InvariantCulture));

    public string[] Steps { get; } =
    [
        "Step 1 Alignment",
        "Step 2 Get Home Image",
        "Step 3 Get Blocker Image"
    ];

    public Guid HtmlLogUniqueId { get; private set; }

    [DefaultCache]
    [ObservableProperty]
    public partial FourierCenterChannelCache Cache { get; set; } = new();

    [ObservableProperty]
    public partial FourierPupilCameraAlignmentDTO FourierPupilCameraAlignment { get; set; } = new();

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTO FourierCenterChannelFlexibleAperture { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] YRodItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedYRodItem { get; set; } = null;

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] XReflectionPushItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedXReflectionPushItem { get; set; } = null;

    [RelayCommand]
    private async Task LoadedAsync()
    {
        await Task.Run(() =>
        {
            Cache = cacheProvider.GetOrDefault<FourierCenterChannelCache>();

            FourierPupilCameraAlignment = applicationCookieCacheProvider.GetCalibration<FourierPupilCameraAlignmentDTO>();
            FourierCenterChannelFlexibleAperture = applicationCookieCacheProvider.GetCalibration<FourierCenterChannelFlexibleApertureDTO>();
            MicroscopeCalChip = applicationCookieCacheProvider.GetCalibration<MicroscopeCalChipDTO>();

            if (FourierCenterChannelCommands.IsDevelopment && ApplicationCookie.SimulatorDirectoryInformations.Length > 0) FourierCenterChannelCommands.SimulatorDirectoryInformation = ApplicationCookie.SimulatorDirectoryInformations[0];

            FourierCenterChannelCommands.Logger = logger;
            FourierCenterChannelCommands.ImageFileDirectory = ImageFileDirectory;
            FourierCenterChannelCommands.FourierPupilCameraAlignment = FourierPupilCameraAlignment;
            FourierCenterChannelCommands.MicroscopeCalChip = MicroscopeCalChip;
            FourierCenterChannelCommands.Cache = Cache.FourierCenterChannelSpecularBlockerCache;

            YRodItems =
            [
                new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
                .. FourierCenterChannelFlexibleAperture.YRodItems.Select(t => new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>(
                    $"{t.AngleMotorAbsoluteValue:0.###}° {t.Step0ROI.ImageROI.Height:0.###}px", t))
            ];
            SelectedYRodItem = null;
            XReflectionPushItems =
            [
                new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
                new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>($"Coarse {FourierCenterChannelFlexibleAperture.XReflectionCoarsePushItem.Step0ROI.ImageROI.Width:0.###}px", FourierCenterChannelFlexibleAperture.XReflectionCoarsePushItem),
                new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>($"Fine {FourierCenterChannelFlexibleAperture.XReflectionFinePushItem.Step0ROI.ImageROI.Width:0.###}px", FourierCenterChannelFlexibleAperture.XReflectionFinePushItem)
            ];
            SelectedXReflectionPushItem = null;

            Cache.Item.Review();
            Cache.Item.ReviewCIB();
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private void GetFindBFMachinePosition()
    {
        try
        {
            Guard.IsEqualTo(Cache.FourierCenterChannelSpecularBlockerCache.Item.MicroscopeLensInformation, microscopeViewModel.GetCurrentMicroscopeLensInformation());

            stageViewModel.SetAbsoluteStageTheta(0d);
            Cache.FourierCenterChannelSpecularBlockerCache.Item.FindBFMachinePosition = stageViewModel.GetMachineStagePosition();
        }
        catch (Exception ex)
        {
            dialogWindowProvider.ShowDialog($"""
                                             {Name}: Record FindBFMachinePosition Failed
                                             {ex.Message}
                                             """, DialogButtonsEnum.OK, DialogIconEnum.Warning);
            logger.LogWarning(ex, "{Name}: Record FindBFMachinePosition Failed", Name);
        }
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step0Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(0, async () =>
    {
        await FourierCenterChannelCommands.AlignmentAsync(HtmlLogUniqueId, cancellationToken).ConfigureAwait(false);

        Cache.FourierCenterChannelSpecularBlocker.ProductivityInformation = Cache.FourierCenterChannelSpecularBlockerCache.ProductivityInformation;

        return true;
    }, isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step1Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(1, async () =>
    {
        logger.LogHtmlInformation("Get Home Fourier Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

        var isSuccessCalibrate = await FourierCenterChannelCommands.InvokeCalibrateAsync(
            Cache.Item,
            SelectedXReflectionPushItem,
            SelectedYRodItem,
            true,
            false,
            HtmlLogUniqueId,
            cancellationToken).ConfigureAwait(false);

        logger.LogHtmlInformation("Get Home CIB Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
        var isSuccessVerify = await FourierCenterChannelCommands.InvokeVerifyAsync(
            Cache.Item,
            true,
            false,
            HtmlLogUniqueId,
            cancellationToken,
            isMoveRods: true).ConfigureAwait(false);

        return isSuccessCalibrate && isSuccessVerify;
    }, isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step2Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(2, async () =>
    {
        logger.LogHtmlInformation("Get Blocker Fourier Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

        var isSuccessCalibrate = await FourierCenterChannelCommands.InvokeCalibrateAsync(
            Cache.Item,
            SelectedXReflectionPushItem,
            SelectedYRodItem,
            false,
            true,
            HtmlLogUniqueId,
            cancellationToken).ConfigureAwait(false);

        logger.LogHtmlInformation("Get Blocker CIB Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
        var isSuccessVerify = await FourierCenterChannelCommands.InvokeVerifyAsync(
            Cache.Item,
            false,
            true,
            HtmlLogUniqueId,
            cancellationToken,
            isMoveRods: true).ConfigureAwait(false);

        var isOk = Math.Abs(Cache.Item.ExtinctionRatio) <= Cache.FourierCenterChannelSpecularBlockerCache.ExtinctionRatioThreshold;
        var htmlQuote = new HtmlQuote(new
        {
            Cache.Item.Step0CIBImageAverageValue,
            Cache.Item.Step1CIBImageAverageValue,
            Cache.Item.ExtinctionRatio
        });

        if (isSuccessCalibrate && isSuccessVerify && isOk)
            logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, htmlQuote, HtmlLogUniqueId.LoggingHtml());
        else
            logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, htmlQuote, HtmlLogUniqueId.LoggingHtml());

        return isSuccessCalibrate && isSuccessVerify && isOk;
    }, isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand]
    private void Close()
    {
        try
        {
            Step2CancelCommand.Execute(null);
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

        FourierPupilCameraAlignment.Dispose();
        FourierCenterChannelFlexibleAperture.Dispose();

        Cache.FourierCenterChannelSpecularBlocker.Dispose();
        if (FourierCenterChannelCommands.IsDevelopment)
        {
            fourierViewModel.UseSimulatorImage(null);
            cibViewModel.UseSimulatorImages(null);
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