using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models;
using Core.Models.Models.Common.Config;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Pattern;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Models.Geometries;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM.Providers;
using Net.Utilities.WPF.MVVM.ViewModels.Bases;
using Newtonsoft.Json;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace CugaCalibration.ViewModels.Common;

[IOCAppService(ServiceType = typeof(StatusViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class StatusViewModel(
    ConfigViewModel configViewModel,
    LaserViewModel laserViewModel,
    OpticsViewModel opticsViewModel,
    StageViewModel stageViewModel,
    MicroscopeViewModel microscopeViewModel,
    ReviewViewModel reviewViewModel,
    CIBViewModel cibViewModel,
    ApplicationCookie applicationCookie,
    IDialogWindowProvider dialogWindowProvider,
    IHostEnvironment hostEnvironment,
    IOptions<ApplicationSetting> options,
    ILogger<StatusViewModel> logger) : ViewModelBase, IDisposable
{
    public const int MonitorMilliseconds = 500;

    private readonly ManualResetEventSlim _manualResetEvent = new(false);

    private CancellationTokenSource? _cancellationTokenSource;
    private Task? _disposable;

    // cookie 属性监控项: cookie 当前值与上位机最新值不一致时, 提示用户刷新 cookie
    private readonly (string Name, Func<object?> CookieValue, Func<object?> LatestValue)[] _cookieMonitors =
    [
        (nameof(ApplicationCookie.MicroscopeLensInformations), () => applicationCookie.MicroscopeLensInformations, () => microscopeViewModel.GetMicroscopeLensInformations()),
        (nameof(ApplicationCookie.BFCenterMachinePosition), () => applicationCookie.BFCenterMachinePosition, () => stageViewModel.BrightFieldToMachinePosition(Point.Origin)),
        (nameof(ApplicationCookie.DFCenterMachinePosition), () => applicationCookie.DFCenterMachinePosition, () => stageViewModel.DarkFieldToMachinePosition(Point.Origin)),
        (nameof(ApplicationCookie.LaserLightInformations), () => applicationCookie.LaserLightInformations, () => laserViewModel.GetLaserLightInformations()),
        (nameof(ApplicationCookie.ProductivityInformations), () => applicationCookie.ProductivityInformations, () => opticsViewModel.GetProductivityInformations()),
        (nameof(ApplicationCookie.CIBInformations), () => applicationCookie.CIBInformations, () => cibViewModel.GetCIBInformations()),
        (nameof(ApplicationCookie.HardwareStateConfig), () => applicationCookie.HardwareStateConfig, () => configViewModel.GetHardwareConfigs()),
        (nameof(ApplicationCookie.PMTInterval), () => applicationCookie.PMTInterval, () => opticsViewModel.GetPMTInterval()),
        (nameof(ApplicationCookie.AlgorithmWaferType), () => applicationCookie.AlgorithmWaferType, () => stageViewModel.GetAlgorithmWaferType()),
        (nameof(ApplicationCookie.AppliedCalibrateResultFilePath), () => applicationCookie.AppliedCalibrateResultFilePath, () => configViewModel.GetAppliedCalibrateResultFilePath())
    ];

    public int IsSwitchMicroscopeLensInformationRunning;

    [ObservableProperty]
    public partial Point BrightFieldPosition { get; set; }

    [ObservableProperty]
    public partial Point DarkFieldPosition { get; set; }

    [ObservableProperty]
    public partial Point MachinePosition { get; set; }

    [ObservableProperty]
    public partial double MachineTheta { get; set; }

    [ObservableProperty]
    public partial MicroscopeLensInformation MicroscopeLensInformation { get; set; } = MicroscopeLensInformation.Default;

    [ObservableProperty]
    public partial byte[] BitmapMemoryByteArray { get; set; } = [];

    [ObservableProperty]
    public partial double Fps { get; set; }

    [ObservableProperty]
    public partial bool IsEnable { get; private set; }

    private void CancelToken()
    {
        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _cancellationTokenSource = null;

        if (_disposable?.Wait(1000) == true) _disposable?.Dispose();
        _disposable = null;
    }

    [MemberNotNull(nameof(_cancellationTokenSource))]
    private void RefreshToken()
    {
        CancelToken();

#pragma warning disable IDE0079
#pragma warning disable IDISP003

        _cancellationTokenSource = new CancellationTokenSource();

#pragma warning restore IDISP003
#pragma warning restore IDE0079
    }

    // cookie 中保存的是克隆对象, 与接口返回的实例不同. MicroscopeLens / Productivity / HardwareStateConfig 按内存全属性比较, 其余仍按序列化结果比较
    private static bool IsCookieValueEqual(object? cookieValue, object? latestValue)
    {
        return (cookieValue, latestValue) switch
        {
            (IReadOnlyList<MicroscopeLensInformation> cookie, IReadOnlyList<MicroscopeLensInformation> latest) => cookie.Count == latest.Count && cookie.Index().All(t => t.Item.IsStrictlyEqual(latest[t.Index])),
            (IReadOnlyList<ProductivityInformation> cookie, IReadOnlyList<ProductivityInformation> latest) => cookie.Count == latest.Count && cookie.Index().All(t => t.Item.IsStrictlyEqual(latest[t.Index])),
            (HardwareStateConfig cookie, HardwareStateConfig latest) => cookie.IsStrictlyEqual(latest),
            _ => JsonConvert.SerializeObject(cookieValue, Formatting.Indented) == JsonConvert.SerializeObject(latestValue, Formatting.Indented)
        };
    }

    private bool IsCookieExpired()
    {
        // 默认波形改变时, 使当前缓存失效, 提示用户刷新 cookie
        foreach (var productivityInformation in applicationCookie.ProductivityInformations)
        {
            if (applicationCookie.PrescanAODWaveProfiles.TryGetValue(productivityInformation, out var cookiePrescan) == false
                || cookiePrescan.SequenceEqual(configViewModel.GetPrescanAODWaveProfiles(productivityInformation)) == false)
            {
                logger.LogWarning("The current cache of cuga has expired: {Name}", nameof(ApplicationCookie.PrescanAODWaveProfiles));

                return true;
            }

            if (applicationCookie.ChirpAODWaveProfiles.TryGetValue(productivityInformation, out var cookieChirp) == false
                || cookieChirp.SequenceEqual(configViewModel.GetChirpAODWaveProfiles(productivityInformation)) == false)
            {
                logger.LogWarning("The current cache of cuga has expired: {Name}", nameof(ApplicationCookie.ChirpAODWaveProfiles));

                return true;
            }
        }

        foreach (var (name, cookieValue, latestValue) in _cookieMonitors)
        {
            if (IsCookieValueEqual(cookieValue(), latestValue())) continue;

            // 上位机修改 cookie 对应的配置时, 使当前缓存失效, 提示用户刷新 cookie
            logger.LogWarning("The current cache of cuga has expired: {Name}", name);

            return true;
        }

        return false;
    }

    public void Monitor(bool isEnable)
    {
        RefreshToken();

        if (isEnable == false) return;

        IsEnable = true;

        var token = _cancellationTokenSource.Token;

        _disposable = Task.Factory.StartNew(() =>
        {
            while (true)
            {
                try
                {
                    token.ThrowIfCancellationRequested();

                    Thread.Sleep(MonitorMilliseconds);

                    if (IsEnable == false && _manualResetEvent.IsSet == false)
                    {
                        dialogWindowProvider.ShowDialog("The current cache of cuga has expired. Please refresh the cookie and restart the current calibration item!", DialogButtonsEnum.OK, DialogIconEnum.Error);

                        _manualResetEvent.Wait(token);
                    }

                    BrightFieldPosition = stageViewModel.GetBrightFieldStagePosition();
                    DarkFieldPosition = stageViewModel.GetDarkFieldStagePosition();
                    MachinePosition = stageViewModel.GetMachineStagePosition();
                    MachineTheta = stageViewModel.GetMachineStageTheta();
                    if (IsSwitchMicroscopeLensInformationRunning == 0) MicroscopeLensInformation = microscopeViewModel.GetCurrentMicroscopeLensInformation();

                    try
                    {
                        BitmapMemoryByteArray = reviewViewModel.GetBrightFieldImageMemoryByteArray();

                        Fps = 1d / (MonitorMilliseconds / 1000d);
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Get Status Failed");
                    }

                    if (IsCookieExpired())
                    {
                        IsEnable = false;
                        _manualResetEvent.Reset();
                    }
                    else
                    {
                        IsEnable = true;
                    }
                }
                catch (Exception ex)
                {
                    Fps = 0d;

                    if (ex is OperationCanceledException) return;

                    logger.LogWarning(ex, "Get Status Failed");
                }
            }
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    [RelayCommand]
    public Task<bool> RefreshCookieAsync(bool isSilent) => Task.Run(() =>
    {
        try
        {
            var deviceCode = configViewModel.GetDeviceCode();
            var deviceCUGAVersion = configViewModel.GetDeviceCUGAVersion();
            var microscopeLensInformations = microscopeViewModel.GetMicroscopeLensInformations();
            var laserLightInformations = laserViewModel.GetLaserLightInformations();
            var productivityInformations = opticsViewModel.GetProductivityInformations();

            var cibInformations = cibViewModel.GetCIBInformations();
            var pmtInterval = opticsViewModel.GetPMTInterval();

            var algorithmWaferType = stageViewModel.GetAlgorithmWaferType();
            var appliedCalibrateResultFilePath = configViewModel.GetAppliedCalibrateResultFilePath();

            var clonedProductivityInformations = productivityInformations.Select(t => t.Clone()).ToArray();
            var prescanAODWaveProfiles = clonedProductivityInformations.ToDictionary(t => t, configViewModel.GetPrescanAODWaveProfiles);
            var chirpAODWaveProfiles = clonedProductivityInformations.ToDictionary(t => t, configViewModel.GetChirpAODWaveProfiles);

            applicationCookie.DeviceCode = deviceCode;
            applicationCookie.DeviceCUGAVersion = deviceCUGAVersion;
            applicationCookie.MicroscopeLensInformations = [.. microscopeLensInformations.Select(t => t.Clone())];
            applicationCookie.BFCenterMachinePosition = stageViewModel.BrightFieldToMachinePosition(Point.Origin);
            applicationCookie.DFCenterMachinePosition = stageViewModel.DarkFieldToMachinePosition(Point.Origin);
            applicationCookie.LaserLightInformations = [.. laserLightInformations.Select(t => t.Clone())];
            applicationCookie.ProductivityInformations = clonedProductivityInformations;
            applicationCookie.CIBInformations = [.. cibInformations.Select(t => t.Clone())];
            applicationCookie.HardwareStateConfig = configViewModel.GetHardwareConfigs();
            applicationCookie.PMTInterval = pmtInterval;
            applicationCookie.AlgorithmWaferType = algorithmWaferType;
            applicationCookie.PrescanAODWaveProfiles = prescanAODWaveProfiles;
            applicationCookie.ChirpAODWaveProfiles = chirpAODWaveProfiles;
            applicationCookie.AppliedCalibrateResultFilePath = appliedCalibrateResultFilePath;

            if (hostEnvironment.IsDevelopment())
            {
                applicationCookie.SimulatorDirectoryInformations =
                [
                    .. Directory.EnumerateDirectories(options.Value.SimulatorDirectory, "*", SearchOption.TopDirectoryOnly)
                        .Select(t => new DirectoryInfo(t))
                        .Select(t => new ApplicationCookie.SimulatorDirectoryInformation(t.Name, t.FullName))
                ];
            }

            if (new Version(applicationCookie.DeviceCUGAVersion) < new Version(ApplicationCookie.ApplicationCUGAVersion))
            {
                dialogWindowProvider.ShowDialog($"Refresh Cookie Failed: The current CUGA version: {applicationCookie.DeviceCUGAVersion} < The CUGA version of the application: {ApplicationCookie.ApplicationCUGAVersion}. Please update the device CUGA version!", DialogButtonsEnum.OK, DialogIconEnum.Warning);

                return false;
            }

            Guard.IsNotNullOrWhiteSpace(applicationCookie.DeviceCode);
            Guard.IsNotEmpty(applicationCookie.MicroscopeLensInformations);
            Guard.IsNotEmpty(applicationCookie.LaserLightInformations);
            Guard.IsNotEmpty(applicationCookie.ProductivityInformations);
            Guard.IsNotEmpty(applicationCookie.CIBInformations);

            _manualResetEvent.Set();

            if (isSilent == false) dialogWindowProvider.ShowDialog("Refresh Cookie Ok!");

            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Refresh Cookie Failed");
            dialogWindowProvider.ShowDialog($"Refresh Cookie Failed: {ex}", DialogButtonsEnum.OK, DialogIconEnum.Warning);
        }

        return false;
    });

    public void Dispose()
    {
        CancelToken();

        _manualResetEvent.Dispose();
    }
}