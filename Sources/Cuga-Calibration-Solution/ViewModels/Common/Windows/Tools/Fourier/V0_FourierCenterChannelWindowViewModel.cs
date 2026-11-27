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
using Core.Models.Models.Fourier.V0CenterChannelFlexibleAperture;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

[IOCAppService(ServiceType = typeof(V0FourierCenterChannelWindowViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class V0FourierCenterChannelWindowViewModel(
    StageViewModel stageViewModel,
    MicroscopeViewModel microscopeViewModel,
    FourierViewModel fourierViewModel,
    CIBViewModel cibViewModel,
    ICacheProvider cacheProvider,
    IApplicationCookieService applicationCookieCacheProvider,
    IDialogWindowProvider dialogWindowProvider,
    IOptions<ApplicationSetting> options,
    ApplicationCookie applicationCookie,
    ILogger<V0FourierCenterChannelWindowViewModel> logger,
    V0FourierCenterChannelCommands fourierCenterChannelCommands) : ViewModelBase
{
    public string Name { get; } = "V0 Fourier Center Channel";

    public ApplicationCookie ApplicationCookie { get; } = applicationCookie;

    public V0FourierCenterChannelCommands V0FourierCenterChannelCommands { get; } = fourierCenterChannelCommands;

    public string ImageFileDirectory => Path.Combine(options.Value.AppHomeDirectory, "Images", nameof(V0FourierCenterChannelWindowViewModel), DateTime.Now.ToString(Constants.ShortFileDateTimeFormat, CultureInfo.InvariantCulture));

    public string[] Steps { get; } =
    [
        "Step 1 Alignment",
        "Step 2 Get Home Image",
        "Step 3 Get Blocker Image"
    ];

    public Guid HtmlLogUniqueId { get; private set; }

    [DefaultCache]
    [ObservableProperty]
    public partial V0FourierCenterChannelCache Cache { get; set; } = new();

    [ObservableProperty]
    public partial FourierPupilCameraAlignmentDTO FourierPupilCameraAlignment { get; set; } = new();

    [ObservableProperty]
    public partial V0FourierCenterChannelFlexibleApertureDTO V0FourierCenterChannelFlexibleAperture { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial KeyValuePair<string, V0FourierCenterChannelFlexibleApertureDTOItem?>[] YRodItems { get; set; } = [];

    [ObservableProperty]
    public partial V0FourierCenterChannelFlexibleApertureDTOItem? SelectedYRodItem { get; set; } = null;

    [ObservableProperty]
    public partial KeyValuePair<string, V0FourierCenterChannelFlexibleApertureDTOItem?>[] XPushItems { get; set; } = [];

    [ObservableProperty]
    public partial V0FourierCenterChannelFlexibleApertureDTOItem? SelectedXPushItem { get; set; } = null;

    [RelayCommand]
    private async Task LoadedAsync()
    {
        await Task.Run(() =>
        {
            Cache = cacheProvider.GetOrDefault<V0FourierCenterChannelCache>();

            FourierPupilCameraAlignment = applicationCookieCacheProvider.GetCalibration<FourierPupilCameraAlignmentDTO>();
            V0FourierCenterChannelFlexibleAperture = applicationCookieCacheProvider.GetCalibration<V0FourierCenterChannelFlexibleApertureDTO>();
            MicroscopeCalChip = applicationCookieCacheProvider.GetCalibration<MicroscopeCalChipDTO>();

            if (V0FourierCenterChannelCommands.IsDevelopment && ApplicationCookie.SimulatorDirectoryInformations.Length > 0) V0FourierCenterChannelCommands.SimulatorDirectoryInformation = ApplicationCookie.SimulatorDirectoryInformations[0];

            V0FourierCenterChannelCommands.Logger = logger;
            V0FourierCenterChannelCommands.ImageFileDirectory = ImageFileDirectory;
            V0FourierCenterChannelCommands.FourierPupilCameraAlignment = FourierPupilCameraAlignment;
            V0FourierCenterChannelCommands.MicroscopeCalChip = MicroscopeCalChip;
            V0FourierCenterChannelCommands.Cache = Cache.V0FourierCenterChannelSpecularBlockerCache;

            YRodItems =
            [
                new KeyValuePair<string, V0FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
                .. V0FourierCenterChannelFlexibleAperture.YRodItems.Select(t => new KeyValuePair<string, V0FourierCenterChannelFlexibleApertureDTOItem?>(
                    $"{t.AngleMotorAbsoluteValue:0.###}° {t.Step0ROI.ImageROI.Height:0.###}px", t))
            ];
            SelectedYRodItem = null;
            XPushItems =
            [
                new KeyValuePair<string, V0FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
                new KeyValuePair<string, V0FourierCenterChannelFlexibleApertureDTOItem?>($"{V0FourierCenterChannelFlexibleAperture.XPushItem.Step0ROI.ImageROI.Width:0.###}px", V0FourierCenterChannelFlexibleAperture.XPushItem)
            ];
            SelectedXPushItem = null;

            Cache.Item.Review();
            Cache.Item.ReviewCIB();
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private void GetFindBFMachinePosition()
    {
        try
        {
            Guard.IsEqualTo(Cache.V0FourierCenterChannelSpecularBlockerCache.Item.MicroscopeLensInformation, microscopeViewModel.GetCurrentMicroscopeLensInformation());

            stageViewModel.SetAbsoluteStageTheta(0d);
            Cache.V0FourierCenterChannelSpecularBlockerCache.Item.FindBFMachinePosition = stageViewModel.GetMachineStagePosition();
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
        await V0FourierCenterChannelCommands.AlignmentAsync(HtmlLogUniqueId, cancellationToken).ConfigureAwait(false);

        Cache.V0FourierCenterChannelSpecularBlocker.ProductivityInformation = Cache.V0FourierCenterChannelSpecularBlockerCache.ProductivityInformation;

        return true;
    }, isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step1Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(1, async () =>
    {
        logger.LogHtmlInformation("Get Home Fourier Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

        var isSuccessCalibrate = await V0FourierCenterChannelCommands.InvokeCalibrateAsync(
            Cache.Item,
            SelectedXPushItem,
            SelectedYRodItem,
            true,
            false,
            HtmlLogUniqueId,
            cancellationToken).ConfigureAwait(false);

        logger.LogHtmlInformation("Get Home CIB Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
        var isSuccessVerify = await V0FourierCenterChannelCommands.InvokeVerifyAsync(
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

        var isSuccessCalibrate = await V0FourierCenterChannelCommands.InvokeCalibrateAsync(
            Cache.Item,
            SelectedXPushItem,
            SelectedYRodItem,
            false,
            true,
            HtmlLogUniqueId,
            cancellationToken).ConfigureAwait(false);

        logger.LogHtmlInformation("Get Blocker CIB Image", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
        var isSuccessVerify = await V0FourierCenterChannelCommands.InvokeVerifyAsync(
            Cache.Item,
            false,
            true,
            HtmlLogUniqueId,
            cancellationToken,
            isMoveRods: true).ConfigureAwait(false);

        var isOk = Math.Abs(Cache.Item.ExtinctionRatio) <= Cache.V0FourierCenterChannelSpecularBlockerCache.ExtinctionRatioThreshold;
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
        V0FourierCenterChannelFlexibleAperture.Dispose();

        Cache.V0FourierCenterChannelSpecularBlocker.Dispose();
        if (V0FourierCenterChannelCommands.IsDevelopment)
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