using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM.Providers;
using Net.Utilities.WPF.MVVM.ViewModels.Bases;

namespace CugaCalibration.ViewModels.Common.Windows.File.Setting;

/// <summary>
/// 设置页 ViewModel 基类，统一 Save/Restore/Close 命令模板
/// </summary>
public abstract partial class SettingViewModelBase(
    IDialogWindowProvider dialogWindowProvider,
    ILogger logger) : ViewModelBase
{
    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            if (await SaveCoreAsync().ConfigureAwait(false))
            {
                ClosingCore();
                CloseView(true);
            }
        }
        catch (Exception ex)
        {
            dialogWindowProvider.ShowDialog($"""
                                             Save Failed
                                             {ex.Message}
                                             """, DialogButtonsEnum.OK, DialogIconEnum.Warning);
            logger.LogError(ex, "Save Setting");
        }
    }

    [RelayCommand]
    private void Restore()
    {
        try
        {
            RestoreCore();
        }
        catch (Exception ex)
        {
            dialogWindowProvider.ShowDialog($"""
                                             Restore Failed
                                             {ex.Message}
                                             """, DialogButtonsEnum.OK, DialogIconEnum.Warning);
            logger.LogError(ex, "Restore Setting");
        }
    }

    [RelayCommand]
    private void Close()
    {
        ClosingCore();
        CloseView(true);
    }

    /// <summary>
    /// 保存业务，返回是否保存成功，失败提示由各页自行处理
    /// </summary>
    protected abstract Task<bool> SaveCoreAsync();

    /// <summary>
    /// 恢复业务
    /// </summary>
    protected abstract void RestoreCore();

    /// <summary>
    /// 关闭前清理
    /// </summary>
    protected virtual void ClosingCore()
    {
    }
}