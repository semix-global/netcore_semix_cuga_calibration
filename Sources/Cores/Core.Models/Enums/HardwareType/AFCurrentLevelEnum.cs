using System.ComponentModel;

namespace Core.Models.Enums.HardwareType;

/// <summary>
/// AF LED 电流档位, 对应 SxCollectImgParam.AfLedType 的 0/1/2
/// </summary>
public enum AFCurrentLevelEnum
{
    /// <summary>
    /// 高档位
    /// </summary>
    [Description("High")]
    High = 0,

    /// <summary>
    /// 中档位
    /// </summary>
    [Description("Mid")]
    Mid = 1,

    /// <summary>
    /// 低档位
    /// </summary>
    [Description("Low")]
    Low = 2
}