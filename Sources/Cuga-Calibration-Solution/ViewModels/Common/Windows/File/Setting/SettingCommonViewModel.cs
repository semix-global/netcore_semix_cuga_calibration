using CommunityToolkit.Mvvm.ComponentModel;
using Core.Algorithm.Interfaces;
using Core.Models;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Setting;
using Local.SQL.Cache.Providers.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.MVVM.Providers;

namespace CugaCalibration.ViewModels.Common.Windows.File.Setting;

[IOCAppService(ServiceType = typeof(SettingCommonViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class SettingCommonViewModel(
    CalibrationSetting calibrationSetting,
    ApplicationCookie applicationCookie,
    ICacheProvider cacheProvider,
    IAlgorithmEngines algorithmEngines,
    IOptions<ApplicationSetting> options,
    IDialogWindowProvider dialogWindowProvider,
    ILogger<SettingCommonViewModel> logger) : SettingViewModelBase(dialogWindowProvider, logger)
{
    [DefaultCache]
    [ObservableProperty]
    public partial CalibrationSetting CalibrationSetting { get; set; } = calibrationSetting;

    [ObservableProperty]
    public partial ApplicationCookie ApplicationCookie { get; set; } = applicationCookie;

    protected override async Task<bool> SaveCoreAsync()
    {
        await Task.CompletedTask.ConfigureAwait(false);

        using var cancellationTokenSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // 以缓存快照为底, 仅覆盖本页管理的参数段, 避免其他设置页未保存的修改被连带持久化
        var cachedSetting = new CalibrationSetting();
        cachedSetting.AdaptIn(cacheProvider.GetOrDefault<CalibrationSetting>() ?? new CalibrationSetting());
        cachedSetting.SettingCommonParam.AdaptIn(CalibrationSetting.SettingCommonParam);
        cachedSetting.SettingTemplateMatchParam.AdaptIn(CalibrationSetting.SettingTemplateMatchParam);

        cacheProvider.Set(cachedSetting, cancellationTokenSource.Token);
        algorithmEngines.InitialAlgorithmEngine(options.Value.AlgorithmLogDirectory, CalibrationSetting.SettingCommonParam.AlgorithmLogLevelEnum);

        return true;
    }

    protected override void RestoreCore()
    {
        var cachedSetting = cacheProvider.GetOrDefault<CalibrationSetting>() ?? new CalibrationSetting();

        CalibrationSetting.SettingCommonParam.AdaptIn(cachedSetting.SettingCommonParam);
        CalibrationSetting.SettingTemplateMatchParam.AdaptIn(cachedSetting.SettingTemplateMatchParam);
    }

    /// <summary>
    /// 关闭时回滚未保存修改, 避免单例里残留界面脏值
    /// </summary>
    protected override void ClosingCore() => RestoreCore();
}