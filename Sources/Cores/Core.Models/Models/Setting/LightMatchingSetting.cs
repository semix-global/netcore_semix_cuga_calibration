using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Net.Utilities.WPF.MVVM;
using Net.Utilities.WPF.MVVM.Providers;

namespace Core.Models.Models.Setting;

/// <summary>
/// 亮点匹配设置聚合（仿 YPixelSizeSetting 范式）。
/// 算法库由流程决定，此处不冗余存储；本次仅实现 AlgoCSharp，Halcon 专属参数子对象待实现时增设。
/// </summary>
public sealed partial class LightMatchingSetting : ObservableObject
{
    /// <summary>均值采样框边长, 必须为正奇数. 默认与 LightMatchingResult.DefaultSampleSize 一致</summary>
    [ObservableProperty]
    public partial int SampleSize { get; set; }

    /// <summary>平滑寻峰带宽, 单位为码</summary>
    [ObservableProperty]
    public partial double Bandwidth { get; set; }

    /// <summary>AlgoCSharp 算法库专属参数</summary>
    public AlgoCSharpLightMatchingSetting AlgoCSharp { get; set; } = new();

    /// <summary>Halcon 算法库本次不实现，暂不设子对象</summary>

    public LightMatchingSetting() => Restore(true);

    /// <summary>按属性声明顺序写回默认值；isSilent 为 false 时弹 Restored Ok</summary>
    [RelayCommand]
    private void Restore(bool isSilent)
    {
        SampleSize = 9;
        Bandwidth = 6d;
        AlgoCSharp.Restore();

        if (isSilent) return;
        HostApplication.GetRequiredService<IDialogWindowProvider>().ShowDialog("Restored Ok!");
    }

    public LightMatchingSetting Clone() => new()
    {
        SampleSize = SampleSize,
        Bandwidth = Bandwidth,
        AlgoCSharp = AlgoCSharp.Clone()
    };
}

/// <summary>AlgoCSharp 算法库专属亮点匹配参数（字段与 AlgoCvLightMatchingParams 一一对应，默认值同步 algocv_sharp.LightMatchConfig）。</summary>
public sealed partial class AlgoCSharpLightMatchingSetting : ObservableObject
{
    /// <summary>列背景的抽样行数</summary>
    [ObservableProperty]
    public partial int BgSampleRows { get; set; }

    /// <summary>块内离散度估计：0=std，1=1.4826·MAD</summary>
    [ObservableProperty]
    public partial int SigmaMethod { get; set; }

    /// <summary>前景核心块边长</summary>
    [ObservableProperty]
    public partial int TileSize { get; set; }

    /// <summary>背景相减后的中值核边长，只允许 0/3/5</summary>
    [ObservableProperty]
    public partial int MedianKSize { get; set; }

    /// <summary>全图 NMS 后要求的最小全过阈方块边长，1 关闭</summary>
    [ObservableProperty]
    public partial int SupportSize { get; set; }

    /// <summary>高斯标准差，0 关闭；核半径 = ceil(3σ)</summary>
    [ObservableProperty]
    public partial double GaussSigma { get; set; }

    /// <summary>门限倍数：块内 mean + std_ratio * sigma</summary>
    [ObservableProperty]
    public partial double StdRatio { get; set; }

    /// <summary>稀疏 NMS 半径</summary>
    [ObservableProperty]
    public partial int NmsRadius { get; set; }

    /// <summary>patch 半径，边长 2r+1</summary>
    [ObservableProperty]
    public partial int PatchRadius { get; set; }

    /// <summary>原图精定位搜索半径</summary>
    [ObservableProperty]
    public partial int RefineRadius { get; set; }

    /// <summary>列块/前景块并行线程数，0 自动，1 串行</summary>
    [ObservableProperty]
    public partial int Workers { get; set; }

    public AlgoCSharpLightMatchingSetting() => Restore();

    /// <summary>按属性声明顺序写回默认值</summary>
    public void Restore()
    {
        BgSampleRows = 4096;
        SigmaMethod = 1;
        TileSize = 512;
        MedianKSize = 0;
        SupportSize = 2;
        GaussSigma = 1d;
        StdRatio = 6d;
        NmsRadius = 20;
        PatchRadius = 5;
        RefineRadius = 5;
        Workers = 0;
    }

    public AlgoCSharpLightMatchingSetting Clone() => new()
    {
        BgSampleRows = BgSampleRows,
        SigmaMethod = SigmaMethod,
        TileSize = TileSize,
        MedianKSize = MedianKSize,
        SupportSize = SupportSize,
        GaussSigma = GaussSigma,
        StdRatio = StdRatio,
        NmsRadius = NmsRadius,
        PatchRadius = PatchRadius,
        RefineRadius = RefineRadius,
        Workers = Workers
    };
}