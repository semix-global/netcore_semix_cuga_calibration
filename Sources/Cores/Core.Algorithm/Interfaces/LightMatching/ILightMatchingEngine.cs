using Core.Algorithm.Models.LightMatching;
using Core.Models.Models.Common.DarkField;

namespace Core.Algorithm.Interfaces.LightMatching;

/// <summary>
/// 亮点匹配（LightMatching）引擎
/// </summary>
public interface ILightMatchingEngine
{
    /// <summary>
    /// 传入暗场图 DTO 提取亮点并按 SampleSize 取样均值
    /// <para>单一入口对齐 IBestFocusEngine / IYPixelSizeEngine：引擎内部完成提取与取样，
    /// 消费方一次调用取全部；平滑寻峰由消费方按 Bandwidth 调用 Python 完成。</para>
    /// <para>DTO 双通道：AlgoCSharp 引擎内部经 RAWImageFactoryV3 直读 RawImageFilePath 产 algo Image
    /// （随 IsToLiner 决定线性化）；patch 取样使用 <see cref="DarkFieldImageDTO.Image"/> 显示图。</para>
    /// <para>底层 LightMatchEngine 单实例不可并发，本接口实现按调用创建实例，可安全作为单例服务使用。</para>
    /// </summary>
    /// <param name="darkFieldImage">暗场图 DTO（Image 显示图用于 patch 取样）</param>
    /// <param name="param">参数</param>
    /// <param name="guid">日志Id</param>
    /// <returns>亮点提取结果（含按 SampleSize 完成的 patch 取样样本）</returns>
    AlgorithmResultRet<LightMatchingResult> Excute(DarkFieldImageDTO darkFieldImage, LightMatchingEngineParam param, Guid guid);
}