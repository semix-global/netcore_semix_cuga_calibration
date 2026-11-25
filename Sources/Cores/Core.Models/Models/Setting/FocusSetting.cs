using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models.Enums.Algorithm;
using Net.Utilities.WPF.MVVM;
using Net.Utilities.WPF.MVVM.Providers;

namespace Core.Models.Models.Setting;

/// <summary>
/// 清晰度评价设置聚合（仿 TemplateMatchSetting / PixelSizeSetting 范式）。
/// 算法库由流程 Cache（AlgorithmEngineTypeEnum）决定，此处不冗余存储；
/// 各算法库专属参数下沉到各自子对象，互不污染、便于扩展新库。
/// </summary>
public sealed partial class FocusSetting : ObservableObject
{
    /// <summary>AlgoCSharp 算法库专属参数</summary>
    public AlgoCSharpFocusSetting AlgoCSharp { get; set; } = new();

    /// <summary>Halcon 算法库当前无可开放参数，待后续引擎扩展时增设子对象</summary>

    public FocusSetting() => Restore(true);

    /// <summary>按属性声明顺序写回默认值；isSilent 为 false 时弹 Restored Ok</summary>
    [RelayCommand]
    private void Restore(bool isSilent)
    {
        AlgoCSharp.Restore();

        if (isSilent) return;
        HostApplication.GetRequiredService<IDialogWindowProvider>().ShowDialog("Restored Ok!");
    }

    public FocusSetting Clone() => new()
    {
        AlgoCSharp = AlgoCSharp.Clone()
    };
}

/// <summary>AlgoCSharp 算法库专属清晰度评价参数（字段与 AlgoCvFocusParams 一一对应，默认值对齐现网 tenengrad）。</summary>
public sealed partial class AlgoCSharpFocusSetting : ObservableObject
{
    /// <summary>清晰度评价模式</summary>
    [ObservableProperty]
    public partial AlgorithmFocusModeEnum Mode { get; set; }

    public AlgoCSharpFocusSetting() => Restore();

    /// <summary>按属性声明顺序写回默认值</summary>
    public void Restore()
    {
        Mode = AlgorithmFocusModeEnum.Tenengrad;
    }

    public AlgoCSharpFocusSetting Clone() => new()
    {
        Mode = Mode
    };
}