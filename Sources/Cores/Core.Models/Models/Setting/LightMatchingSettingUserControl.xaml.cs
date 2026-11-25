using Net.Utilities.Calibration;
using System.Windows;
using System.Windows.Controls;

namespace Core.Models.Models.Setting;

/// <summary>
/// 亮点匹配设置控件（仿 YPixelSizeSettingUserControl 范式）。
/// 由外部绑定设置对象（DataContext = LightMatchingSetting）与流程引擎枚举（Engine），
/// 控件内部按算法库决定显示各库专属参数；本次仅实现 AlgoCSharp。
/// </summary>
public partial class LightMatchingSettingUserControl : UserControl
{
    public static readonly DependencyProperty EngineProperty = DependencyProperty.Register(
        nameof(Engine),
        typeof(AlgorithmEngineTypeEnum),
        typeof(LightMatchingSettingUserControl),
        new PropertyMetadata(AlgorithmEngineTypeEnum.HAlgorithm));

    public LightMatchingSettingUserControl()
    {
        InitializeComponent();
    }

    /// <summary>流程算法库，决定显示哪些参数。</summary>
    public AlgorithmEngineTypeEnum Engine
    {
        get => (AlgorithmEngineTypeEnum)GetValue(EngineProperty);
        set => SetValue(EngineProperty, value);
    }
}