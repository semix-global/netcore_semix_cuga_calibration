using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Optics;
using Net.Utilities.Algorithms.Modules;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Mapper.Interfaces;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using System.IO;
using System.Text;

namespace Core.Models.Models.Common.AODWaveform;

public abstract class AbstractAODWaveformProfile :
    ObservableObject,
    IAdaptIn<AbstractAODWaveformProfile, AbstractAODWaveformProfile>,
    IEquatable<AbstractAODWaveformProfile>
{
    public OpticsAODElectrodeEnum OpticsAODElectrodeEnum
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    public string FilePath
    {
        get;
        internal set
        {
            if (SetProperty(ref field, value)) OnFilePathChanged(value);
        }
    } = string.Empty;

    public int ZeroSampleCount
    {
        get;
        internal set
        {
            if (SetProperty(ref field, value)) OnPropertyChanged(nameof(TotalSampleCount));
        }
    }

    public double Delay
    {
        get;
        internal set => SetProperty(ref field, value);
    }

    public int TotalSampleCount => Shorts.Count + ZeroSampleCount;

    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<short> Shorts
    {
        get;
        private set
        {
            if (SetProperty(ref field, value)) OnPropertyChanged(nameof(TotalSampleCount));
        }
    } = [];

    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<byte> Bytes
    {
        get;
        private set
        {
            if (SetProperty(ref field, value)) OnPropertyChanged(nameof(TotalSampleCount));
        }
    } = [];

    #region 波形

    /// <inheritdoc cref="AODWaveformGenerator1.AODWaveformResultItem.Signals"/>
    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<Point> Signals { get; internal set; } = [];

    /// <inheritdoc cref="AODWaveformGenerator1.AODWaveformResultItem.FFTSignals"/>
    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<Point> FFTSignals { get; internal set; } = [];

    /// <inheritdoc cref="AODWaveformGenerator1.AODWaveformResultItem.FrequencyCoefficients"/>
    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<Point> FrequencyCoefficients { get; internal set; } = [];

    /// <inheritdoc cref="AODWaveformGenerator1.AODWaveformResultItem.FlatnessFrequencySignals"/>
    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<Point> FlatnessFrequencySignals { get; internal set; } = [];

    /// <inheritdoc cref="AODWaveformGenerator1.AODWaveformResultItem.FlatnessPhaseSignals"/>
    [Newtonsoft.Json.JsonIgnore]
    public IReadOnlyList<Point> FlatnessPhaseSignals { get; internal set; } = [];

    #endregion 波形

    private void OnFilePathChanged(string value)
    {
        if (File.Exists(value) == false) return;

        // $总byte长度$补零个数$包分割长度$下发寄存器号(02prescan, 03chirp)$延时(ns)$
        var strings = value.Split('$');
        Guard.IsGreaterThanOrEqualTo(strings.Length, 7, "filePath name error.");

        ZeroSampleCount = int.Parse(strings[2]);
        if (strings.Length >= 8)
        {
            var offsetFrequency = double.Parse(strings[5]);
            var offsetFrequencyPeriodCoefficient = double.Parse(strings[6]);
            Delay = offsetFrequency != 0d && offsetFrequencyPeriodCoefficient != 0d
                ? offsetFrequencyPeriodCoefficient / offsetFrequency * 1000d // 1 / MHz * 1000 = ns
                : 0d;
        }
        else Delay = double.Parse(strings[5]);

        var resultString = File.ReadAllLines(value)
            .Select(t => t.Trim())
            .Where(t => string.IsNullOrWhiteSpace(t) == false)
            .ToList();

        if (resultString.Count <= 0 && resultString.All(t => t.Length == 4) == false) ThrowHelper.ThrowNotSupportedException("filePath value error.");

        Shorts = [.. resultString.Select(str => Convert.ToInt16(str, 16))];

        SetByteList(1);
    }

    protected void SetByteList(double coefficient) => SetByteList([.. Enumerable.Repeat(coefficient, Shorts.Count)]);

    protected void SetByteList(IReadOnlyList<double> coefficientWindowList)
    {
        foreach (var coefficient in coefficientWindowList) Guard.IsTrue(coefficient >= 0, "coefficient is muse be >= 0.");
        Guard.IsTrue(Shorts.Count == coefficientWindowList.Count, "Count is not equal.");

        /*
         * double[-1,1]归一化数据需要转换为16-bit或32-bit整数格式进行传输[DSP、FPGA、DAC数模转换器硬件], 目前这个是16-bit PCM(脉冲编码调制)格式
         * 1. aodWaveSignal ∈ [-1, 1] 归一化
         * 2. 放大到 [-2^15, 2^15 - 1] 之间的16位整数(Int16的取值范围)
         *          # 防止溢出的四舍五入[-1，1] * 2^15 ∈ [-2^15, 2^15 - 1]
         *          1.0  :  +32767（避免溢出到 +32768，因为 Int16 最高是 32767）
         *          0.0  :  0
         *          -1.0 :  -32768
         * 3. Int16取值范围内, < 0: 负数在二进制补码表示下，等价于加 2^32
         *          # Int16的负数补码
         *          ((short)-900).ToString("X4")                        : FC7C
         *          ((long)-900).ToString("X4")                         : FFFFFC7C
         *          ((long)-900 + (long)Math.Pow(2, 32)).ToString("X4") : FFFFFC7C
         * 4. 获取Int16所有的补码, 只会有4位
         * 5. Excel拷贝txt显示曲线:
         *          一、公式: =(HEX2DEC(A1)-IF(HEX2DEC(A1)>=32768,65536,0))/POWER(2,16)
         *          二、不要[下拉填充点]直接推拽下拉太慢, 快速公式下拉填充: 直接双击[下拉填充点]一行直接生成
         */

        /*
         * 1. 将补码转换为 [-2^15, 2^15 - 1] Convert.ToInt16(str, 16)
         * 2. 将16位整数 * 增益Rate ∈ (0,1]
         * 3. 在转换为补码
         *          # BitConverter.GetBytes, 低位在前 高位在后, 按照内存顺序返回byte[], 但是转换为Hex字符串时, 高位在前 低位在后, 所以需要反向
         *          ((short)-900).ToString("X4")                              : FC7C
         *          BitConverter.ToString(BitConverter.GetBytes((short)-900)) : 7C-FC
         *          ((short)1).ToString("x4")                                 : 0001
         *          BitConverter.ToString(BitConverter.GetBytes((short)1))    : 01-00
         */

        var result = new List<byte>();
        var signals = new List<Point>();

        foreach (var (index, value) in Shorts
                     .Index()
                     .Select(t => (short)Math.Round(t.Item * coefficientWindowList[t.Index], MidpointRounding.AwayFromZero))
                     .Index())
        {
            signals.Add(new Point(index, value / Math.Pow(2d, 15d)));

            var bytes = BitConverter.GetBytes(value);

            result.Add(bytes[1]);
            result.Add(bytes[0]);
        }

        Signals = signals;
        Bytes = result;
    }

    protected string Save(string directoryPath)
    {
        // $总byte长度$补零个数$包分割长度$下发寄存器号(02prescan, 03chirp)$延时(ns)$
        var strings = FilePath.Split('$');
        Guard.IsGreaterThanOrEqualTo(strings.Length, 7, "filePath name error.");

        var registerId = strings[4];
        var filePath = Path.Combine(directoryPath, EnumHelper.ToDescriptionString(OpticsAODElectrodeEnum), $"{Guid.NewGuid():N}${TotalSampleCount}${ZeroSampleCount}$600${registerId}${Delay:0.###}$.txt");
        FileHelper.DeleteFileIfExists(filePath);
        DirectoryHelper.CreateFileDirectoryIfNotExists(filePath);

        Guard.IsTrue(Shorts.Count * 2 == Bytes.Count, "Count is not equal.");

        var stringBuilder = new StringBuilder();
        for (var i = 0; i < Bytes.Count; i += 2)
        {
            stringBuilder.AppendFormat("{0:X2}{1:X2}", Bytes[i], Bytes[i + 1]);
            stringBuilder.AppendLine();
        }

        File.WriteAllText(filePath, stringBuilder.ToString());

        return filePath;
    }

    public AbstractAODWaveformProfile AdaptIn(AbstractAODWaveformProfile obj)
    {
        OpticsAODElectrodeEnum = obj.OpticsAODElectrodeEnum;
        FilePath = obj.FilePath;
        ZeroSampleCount = obj.ZeroSampleCount;
        Delay = obj.Delay;
        Shorts = [.. obj.Shorts];
        Bytes = [.. obj.Bytes];

        Signals = [.. obj.Signals];
        FFTSignals = [.. obj.FFTSignals];
        FrequencyCoefficients = [.. obj.FrequencyCoefficients];
        FlatnessFrequencySignals = [.. obj.FlatnessFrequencySignals];
        FlatnessPhaseSignals = [.. obj.FlatnessPhaseSignals];

        return this;
    }

    #region IEquatable

    public bool Equals(AbstractAODWaveformProfile? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;

        return GetType() == other.GetType()
               && OpticsAODElectrodeEnum == other.OpticsAODElectrodeEnum
               && FilePath == other.FilePath;
    }

    public override bool Equals(object? obj) => obj is AbstractAODWaveformProfile other && Equals(other);

    // ReSharper disable NonReadonlyMemberInGetHashCode
    public override int GetHashCode() => HashCode.Combine(GetType(), OpticsAODElectrodeEnum, FilePath);
    // ReSharper restore NonReadonlyMemberInGetHashCode

    #endregion IEquatable

    public object ToFlatnessHtmlAnonymous() => new
    {
        OpticsAODElectrodeEnum,
        FilePath,
        ZeroSampleCount,
        Delay,
        Plot = new HtmlTab(new
        {
            TimeDomainSignal = new HtmlPlot2DLinesChart([(string.Empty, [.. Signals])], string.Empty),
            SpectrumFFTAnalysis = new HtmlPlot2DLinesChart([(string.Empty, [.. FFTSignals])], string.Empty)
        })
    };

    public object ToHtmlAnonymous() => new
    {
        OpticsAODElectrodeEnum,
        FilePath,
        ZeroSampleCount,
        Delay,
        Plot = new HtmlTab(new
        {
            TimeDomainSignal = new HtmlPlot2DLinesChart([(string.Empty, [.. Signals])], string.Empty),
            SpectrumFFTAnalysis = new HtmlPlot2DLinesChart([(string.Empty, [.. FFTSignals])], string.Empty),
            DynamicFrequencyCoefficient = new HtmlPlot2DLinesChart([(string.Empty, [.. FrequencyCoefficients])], string.Empty),
            FlatnessFrequency = new HtmlPlot2DLinesChart([(string.Empty, [.. FlatnessFrequencySignals])], string.Empty),
            FlatnessPhase = new HtmlPlot2DLinesChart([(string.Empty, [.. FlatnessPhaseSignals])], string.Empty)
        })
    };
}