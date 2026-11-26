using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models.Models.Setting;
using CugaCalibration.Core.Services.Interfaces;
using Local.SQL.Cache.Providers.Services.Interfaces;
using Microsoft.Extensions.Logging;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.WPF.MVVM;
using Net.Utilities.WPF.MVVM.Providers;
using Net.Utilities.WPF.MVVM.Services;

namespace CugaCalibration.ViewModels.Common.Windows.File.Setting;

[IOCAppService(ServiceType = typeof(SettingDisableCalibrationConfigViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class SettingDisableCalibrationConfigViewModel(
    ICacheProvider cacheProvider,
    ICalibrationCacheProvider calibrationCacheProvider,
    IWindowManagerService windowManagerService,
    ILogger<SettingDisableCalibrationConfigViewModel> logger,
    IDialogWindowProvider dialogWindowProvider)
    : SettingViewModelBase(dialogWindowProvider, logger)
{
    /// <summary>
    /// 控制配置编辑区的启用状态，授权通过后为 true
    /// </summary>
    [ObservableProperty]
    private bool _isDisableConfigEnabled;

    [ObservableProperty]
    private SettingDisableCalibrationConfig? _configItem;

    private SettingDisableCalibrationConfig? _originalSnapshot;

    partial void OnConfigItemChanged(SettingDisableCalibrationConfig? value)
    {
        _originalSnapshot = value?.Clone();
    }

    /// <summary>
    /// 页面加载时弹出配置管理窗口（Transient 生命周期，每次都是新实例），授权通过后才允许编辑
    /// </summary>
    [RelayCommand]
    private async Task LoadedAsync()
    {
        // 每次打开页面先清空残留状态，保证管理窗口弹出时背景树是空白的
        ConfigItem = null;
        IsDisableConfigEnabled = false;

        // 每次打开页面都弹出配置管理窗口
        var manageDisableCalibrationWindowViewModel = HostApplication.GetRequiredService<ManageDisableCalibrationWindowViewModel>();

        // 等待加载数据完成后再显示对话框，避免竞态条件
        await manageDisableCalibrationWindowViewModel.LoadedCommand.ExecuteAsync(null);

        // 显示对话框
        var dialogResult = windowManagerService.ShowDialog(manageDisableCalibrationWindowViewModel);

        // true = 用户点击了 Edit 按钮，允许编辑
        // false/null = 用户取消或关闭窗口，直接退出本页
        IsDisableConfigEnabled = dialogResult == true;
        if (dialogResult != true) CloseView(true);
    }

    /// <summary>
    /// 保存配置到缓存
    /// </summary>
    protected override async Task<bool> SaveCoreAsync()
    {
        try
        {
            if (ConfigItem is null) return true;

            if (IsUnchanged()) return true;

            await Task.Run(() => { Save(ConfigItem, CancellationToken.None); });

            _originalSnapshot = ConfigItem.Clone();

            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Saving ConfigItem Failed!");
            dialogWindowProvider.ShowDialog("Saving ConfigItem Failed!");
            return false;
        }
    }

    /// <summary>
    /// Restore: 恢复到加载或上次保存时的配置快照
    /// </summary>
    protected override void RestoreCore()
    {
        if (_originalSnapshot is null) return;

        ConfigItem = _originalSnapshot.Clone();
    }

    private bool IsUnchanged() => _originalSnapshot?.Equals(ConfigItem) ?? false;

    private void Save(SettingDisableCalibrationConfig cache, CancellationToken cancellationToken) => calibrationCacheProvider.InvokeSave(update =>
    {
        var caches = cacheProvider.GetOrDefaultArray<SettingDisableCalibrationConfig>();

        update(cache);

        caches = [cache, .. caches.Where(t => t.ConfigDescription != cache.ConfigDescription)];

        cacheProvider.SetArray(caches, cancellationToken);

        return true;
    }, nameof(SettingDisableCalibrationConfig), cancellationToken);
}