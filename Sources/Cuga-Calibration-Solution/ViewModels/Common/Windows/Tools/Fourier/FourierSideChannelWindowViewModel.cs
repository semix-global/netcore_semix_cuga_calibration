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
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Core.Models.Models.Fourier.SideChannelFlexibleAperture;
using Core.Models.Models.Fourier.SideChannelSpecularBlocker;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

[IOCAppService(ServiceType = typeof(FourierSideChannelWindowViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class FourierSideChannelWindowViewModel(
    StageViewModel stageViewModel,
    MicroscopeViewModel microscopeViewModel,
    FourierViewModel fourierViewModel,
    CIBViewModel cibViewModel,
    ICacheProvider cacheProvider,
    IApplicationCookieService applicationCookieCacheProvider,
    IDialogWindowProvider dialogWindowProvider,
    IOptions<ApplicationSetting> options,
    ApplicationCookie applicationCookie,
    ILogger<FourierSideChannelWindowViewModel> logger,
    FourierSideChannelCommands fourierSideChannelCommands) : ViewModelBase
{
    public string Name { get; } = "Fourier Side Channel";

    public ApplicationCookie ApplicationCookie { get; } = applicationCookie;

    public FourierSideChannelCommands FourierSideChannelCommands { get; } = fourierSideChannelCommands;

    public string ImageFileDirectory => Path.Combine(options.Value.AppHomeDirectory, "Images", nameof(FourierSideChannelWindowViewModel), DateTime.Now.ToString(Constants.ShortFileDateTimeFormat, CultureInfo.InvariantCulture));

    public string[] Steps { get; } =
    [
        "Step 1 Alignment",
        "Step 2 Get Home Image",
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

            if (FourierSideChannelCommands.IsDevelopment && ApplicationCookie.SimulatorDirectoryInformations.Length > 0) FourierSideChannelCommands.SimulatorDirectoryInformation = ApplicationCookie.SimulatorDirectoryInformations[0];

            FourierSideChannelCommands.Logger = logger;
            FourierSideChannelCommands.ImageFileDirectory = ImageFileDirectory;
            FourierSideChannelCommands.FourierPupilCameraAlignment = FourierPupilCameraAlignment;
            FourierSideChannelCommands.FourierSideChannelFlexibleAperture = FourierSideChannelFlexibleAperture;
            FourierSideChannelCommands.MicroscopeCalChip = MicroscopeCalChip;
            FourierSideChannelCommands.Cache = Cache.FourierSideChannelSpecularBlockerCache;

            if (Cache.FourierSideChannelSpecularBlocker.Channel1Item.Rods.Length != FourierSideChannelFlexibleAperture.Channel1Item.RodResults.Length
                || Cache.FourierSideChannelSpecularBlocker.Channel2Item.Rods.Length != FourierSideChannelFlexibleAperture.Channel2Item.RodResults.Length)
            {
                Cache.FourierSideChannelSpecularBlocker.Dispose();
                Cache.FourierSideChannelSpecularBlocker = new FourierSideChannelSpecularBlockerDTO(FourierSideChannelFlexibleAperture.Channel1Item.RodResults.Length);
            }

            Cache.FourierSideChannelSpecularBlocker.Channel1Item.Review();
            Cache.FourierSideChannelSpecularBlocker.Channel2Item.Review();
            Cache.FourierSideChannelSpecularBlocker.Channel1Item.ReviewCIB();
            Cache.FourierSideChannelSpecularBlocker.Channel2Item.ReviewCIB();
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private void GetFindBFMachinePosition()
    {
        try
        {
            Guard.IsEqualTo(Cache.FourierSideChannelSpecularBlockerCache.Item.MicroscopeLensInformation, microscopeViewModel.GetCurrentMicroscopeLensInformation());

            Cache.FourierSideChannelSpecularBlockerCache.Item.FindBFMachinePosition = stageViewModel.GetMachineStagePosition();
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
        await FourierSideChannelCommands.AlignmentAsync(HtmlLogUniqueId, cancellationToken).ConfigureAwait(false);

        Cache.FourierSideChannelSpecularBlocker.ProductivityInformation = Cache.FourierSideChannelSpecularBlockerCache.ProductivityInformation;

        return true;
    }, isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step1Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(1, async () => await FourierSideChannelCommands.InvokeCalibrateAsync(
                                                                                                                                    Cache.Item,
                                                                                                                                    true,
                                                                                                                                    false,
                                                                                                                                    HtmlLogUniqueId,
                                                                                                                                    cancellationToken).ConfigureAwait(false)
                                                                                                                                && await FourierSideChannelCommands.InvokeVerifyAsync(
                                                                                                                                    [Cache.Item],
                                                                                                                                    true,
                                                                                                                                    false,
                                                                                                                                    HtmlLogUniqueId,
                                                                                                                                    cancellationToken).ConfigureAwait(false), isSilent, cancellationToken).ConfigureAwait(false);

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step2Async(bool isSilent, CancellationToken cancellationToken) => await InvokeAsync(2, async () => await FourierSideChannelCommands.InvokeCalibrateAsync(
                                                                                                                                    Cache.Item,
                                                                                                                                    false,
                                                                                                                                    true,
                                                                                                                                    HtmlLogUniqueId,
                                                                                                                                    cancellationToken).ConfigureAwait(false)
                                                                                                                                && await FourierSideChannelCommands.InvokeVerifyAsync(
                                                                                                                                    [Cache.Item],
                                                                                                                                    false,
                                                                                                                                    true,
                                                                                                                                    HtmlLogUniqueId,
                                                                                                                                    cancellationToken).ConfigureAwait(false), isSilent, cancellationToken).ConfigureAwait(false);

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
        FourierSideChannelFlexibleAperture.Dispose();

        Cache.FourierSideChannelSpecularBlocker.Dispose();
        if (FourierSideChannelCommands.IsDevelopment)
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