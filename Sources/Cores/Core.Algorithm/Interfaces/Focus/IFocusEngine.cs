using Core.Algorithm.Models.Focus;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;

namespace Core.Algorithm.Interfaces.Focus;

/// <summary>
/// 清晰度评价引擎
/// </summary>
public interface IFocusEngine
{
    /// <summary>
    /// 传入明场图获取清晰度得分
    /// <para>入参为显示域 BitmapImage（显微 BF jpg/相机图），对齐 ICalibrationAlgorithmService.GetQuality 旧链路。</para>
    /// </summary>
    /// <param name="image">明场图</param>
    /// <param name="param">参数</param>
    /// <param name="guid">日志Id</param>
    /// <returns>清晰度得分</returns>
    AlgorithmResultRet<double> Excute(BitmapImage image, FocusEngineParam param, Guid guid);
}