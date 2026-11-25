using CommunityToolkit.Diagnostics;
using Core.Algorithm.Models.PeakFind;
using Net.Utilities.Calibration;
using Python.Runtime;

namespace Core.Algorithm.Extensions;

/// <summary>
/// 直方图平滑寻峰. 对一组标量响应调用嵌入的 Python KDE.
/// 宿主须先 <see cref="PythonHelper.Initialize"/>, 与 StageMap/AOD 同一运行期前提.
/// </summary>
public static class HistogramPeakFindExtensions
{
    /// <summary>
    /// 默认带宽, 单位语义由调用方解释.
    /// </summary>
    public const double DefaultBandwidth = 6d;

    private static readonly string HistogramPeakPythonScript = AssemblyHelper.GetEmbeddedResource("Assets.Python.histogram_peak.py");

    /// <summary>
    /// 估计平滑峰位. <paramref name="responses"/> 保留小数, 每个样本计一次.
    /// 输入为空或最高峰并列时 <see cref="PeakFindResult.PeakResponse"/> 为 null.
    /// </summary>
    /// <param name="responses">标量响应集合</param>
    /// <param name="bandwidth">带宽, 单位语义由调用方解释</param>
    public static PeakFindResult FindHistogramPeaks(this IReadOnlyList<double> responses, double bandwidth = DefaultBandwidth)
    {
        using var _ = Py.GIL();
        using var module = PyModule.FromString("histogram_peak", HistogramPeakPythonScript);
        using var findPeaks = module.GetAttr("find_peaks");
        using var pyResponses = ToPyList(responses);
        using var pyBandwidth = bandwidth.ToPython();
        using var result = findPeaks.Invoke(pyResponses, pyBandwidth);
        using var pySampleCount = Guard.IsNotNullAndReturn(result["sample_count"]);
        using var pyResultBandwidth = Guard.IsNotNullAndReturn(result["bandwidth"]);
        using var pyPeakResponse = Guard.IsNotNullAndReturn(result["peak_response"]);
        using var pyPeaks = Guard.IsNotNullAndReturn(result["peaks"]);
        using var pyTopPeaks = Guard.IsNotNullAndReturn(result["top_peaks"]);
        using var pySecondToFirstRatio = Guard.IsNotNullAndReturn(result["second_to_first_ratio"]);
        using var pyPeakSeparation = Guard.IsNotNullAndReturn(result["peak_separation"]);

        return new PeakFindResult
        {
            SampleCount = pySampleCount.As<int>(),
            Bandwidth = pyResultBandwidth.As<double>(),
            PeakResponse = pyPeakResponse.IsNone() ? null : pyPeakResponse.As<double>(),
            Peaks = ReadPeaks(pyPeaks),
            TopPeaks = ReadPeaks(pyTopPeaks),
            SecondToFirstRatio = pySecondToFirstRatio.IsNone() ? null : pySecondToFirstRatio.As<double>(),
            PeakSeparation = pyPeakSeparation.IsNone() ? null : pyPeakSeparation.As<double>()
        };
    }

    private static PyList ToPyList(IReadOnlyList<double> responses)
    {
        var result = new PyList();

        foreach (var response in responses)
        {
            using var pyResponse = response.ToPython();
            result.Append(pyResponse);
        }

        return result;
    }

    private static PeakItem[] ReadPeaks(PyObject pyPeaks)
    {
        using var peaks = new PyList(pyPeaks);
        var result = new PeakItem[(int)peaks.Length()];

        for (var index = 0; index < result.Length; index++)
        {
            using var pyPeak = Guard.IsNotNullAndReturn(peaks[index]);
            using var pyPosition = Guard.IsNotNullAndReturn(pyPeak["position"]);
            using var pyDensity = Guard.IsNotNullAndReturn(pyPeak["density"]);

            result[index] = new PeakItem
            {
                Position = pyPosition.As<double>(),
                Density = pyDensity.As<double>()
            };
        }

        return result;
    }
}