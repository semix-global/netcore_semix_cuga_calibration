using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Net.Utilities.WPF.MVVM;
using Net.Utilities.WPF.MVVM.Providers;

namespace Core.Models.Models.Setting;

/// <summary>
/// ROOS 亮条边缘定位设置聚合（仿 FocusSetting / PixelSizeSetting 范式）.
/// 算法库由流程 Cache（AlgorithmEngineTypeEnum）决定, 此处不冗余存储;
/// 各算法库专属参数下沉到各自子对象, 互不污染、便于扩展新库.
/// </summary>
public sealed partial class ROOSSetting : ObservableObject
{
    /// <summary>AlgoCSharp 算法库专属参数</summary>
    public AlgoCSharpROOSSetting AlgoCSharp { get; set; } = new();

    /// <summary>Halcon 算法库当前无可开放参数, 待后续引擎扩展时增设子对象</summary>

    public ROOSSetting() => Restore(true);

    /// <summary>按属性声明顺序写回默认值; isSilent 为 false 时弹 Restored Ok</summary>
    [RelayCommand]
    private void Restore(bool isSilent)
    {
        AlgoCSharp.Restore();

        if (isSilent) return;
        HostApplication.GetRequiredService<IDialogWindowProvider>().ShowDialog("Restored Ok!");
    }

    public ROOSSetting Clone() => new()
    {
        AlgoCSharp = AlgoCSharp.Clone()
    };
}

/// <summary>AlgoCSharp 算法库专属 ROOS 参数（字段与 AlgoCvROOSParams 一一对应, 默认值对齐 RossConfig; 底层命名有误, 实际为 ROOS）.</summary>
public sealed partial class AlgoCSharpROOSSetting : ObservableObject
{
    /// <summary>主定位与逐窗统计的窗高</summary>
    [ObservableProperty]
    public partial int RefWin { get; set; }

    /// <summary>中值窗宽, 正奇数; 1 表示不滤波</summary>
    [ObservableProperty]
    public partial int MedWin { get; set; }

    /// <summary>边缘距画幅首末列的最小列数</summary>
    [ObservableProperty]
    public partial int BorderPx { get; set; }

    /// <summary>逐窗搜索半宽</summary>
    [ObservableProperty]
    public partial int SearchRadiusPx { get; set; }

    /// <summary>主剖面两沿间距下限; 0 关闭</summary>
    [ObservableProperty]
    public partial double MinEdgeGapPx { get; set; }

    /// <summary>逐窗接受比例下限</summary>
    [ObservableProperty]
    public partial double MinAcceptRatio { get; set; }

    /// <summary>去趋势残差上限, 像素</summary>
    [ObservableProperty]
    public partial double MaxResidualPx { get; set; }

    public AlgoCSharpROOSSetting() => Restore();

    /// <summary>按属性声明顺序写回默认值</summary>
    public void Restore()
    {
        RefWin = 64;
        MedWin = 5;
        BorderPx = 1;
        SearchRadiusPx = 30;
        MinEdgeGapPx = 10d;
        MinAcceptRatio = 0.5;
        MaxResidualPx = 2d;
    }

    public AlgoCSharpROOSSetting Clone() => new()
    {
        RefWin = RefWin,
        MedWin = MedWin,
        BorderPx = BorderPx,
        SearchRadiusPx = SearchRadiusPx,
        MinEdgeGapPx = MinEdgeGapPx,
        MinAcceptRatio = MinAcceptRatio,
        MaxResidualPx = MaxResidualPx
    };
}