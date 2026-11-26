using Core.Algorithm.Interfaces.BestFocus;
using Core.Algorithm.Interfaces.Focus;
using Core.Algorithm.Interfaces.LightMatching;
using Core.Algorithm.Interfaces.PixelSize;
using Core.Algorithm.Interfaces.ROOS;
using Core.Algorithm.Interfaces.TemplateMatch;
using Core.Algorithm.Interfaces.YPixelSize;
using Net.Utilities.Calibration;
using Net.Utilities.Models.Enums.Loggings;

namespace Core.Algorithm.Interfaces;

public interface IAlgorithmEngines
{
    /// <summary>
    /// 初始化 AlgoCv 算法引擎
    /// </summary>
    /// <param name="algorithmLogDirectory">算法日志目录</param>
    /// <param name="logLevel">算法日志等级</param>
    void InitialAlgorithmEngine(string algorithmLogDirectory, LogLevelEnum logLevel);

    /// <summary>
    /// 切换算法库
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    ITemplateMatchEngine TemplateMatch(AlgorithmEngineTypeEnum engine);

    /// <summary>
    /// 切换 Best Focus 算法库
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    IBestFocusEngine BestFocus(AlgorithmEngineTypeEnum engine);

    /// <summary>
    /// 切换 Y 像素尺寸算法库
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    IYPixelSizeEngine YPixelSize(AlgorithmEngineTypeEnum engine);

    /// <summary>
    /// 切换 BF 像素尺寸算法库
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    IPixelSizeEngine PixelSize(AlgorithmEngineTypeEnum engine);

    /// <summary>
    /// 切换清晰度算法库
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    IFocusEngine Focus(AlgorithmEngineTypeEnum engine);

    /// <summary>
    /// 切换 ROOS 亮条边缘定位算法库
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    IROOSEngine ROOS(AlgorithmEngineTypeEnum engine);

    /// <summary>
    /// 切换亮点匹配算法库
    /// <para>当前仅实现 AlgoCSharp（HAlgorithm 未注册，传入会由 GetRequiredKeyedService 抛未注册异常）。</para>
    /// </summary>
    /// <param name="engine"></param>
    /// <returns></returns>
    ILightMatchingEngine LightMatching(AlgorithmEngineTypeEnum engine);
}