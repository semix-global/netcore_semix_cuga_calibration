using Core.Algorithm.Models.ROOS;
using Core.Models.Models.Common.DarkField;

namespace Core.Algorithm.Interfaces.ROOS;

/// <summary>
/// ROOS 亮条边缘定位引擎（底库 Ross 命名有误, 实际对应 ROOS）
/// </summary>
public interface IROOSEngine
{
    /// <summary>
    /// 传入暗场图 DTO 获取两端明暗分界线中心 Y 像素坐标
    /// <para>Halcon 走显示域 Image.ToHImage + FindLineYPosition; AlgoCSharp 走 V3 协议竖图 + RossEngine（底层命名有误, 实际为 ROOS）.</para>
    /// </summary>
    /// <param name="darkFieldImage">暗场图 DTO</param>
    /// <param name="param">参数</param>
    /// <param name="guid">日志Id</param>
    /// <returns>起点 / 终点 Y 与结果绘图</returns>
    AlgorithmResultRet<ROOSResult> Excute(DarkFieldImageDTO darkFieldImage, ROOSEngineParam param, Guid guid);
}