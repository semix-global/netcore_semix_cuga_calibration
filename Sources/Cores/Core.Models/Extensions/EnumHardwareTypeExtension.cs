using CommunityToolkit.Diagnostics;
using Core.Models.Enums.HardwareType;

namespace Core.Models.Extensions;

public static class EnumHardwareTypeExtension
{
    #region AFCurrentLevel

    /// <summary>
    /// SxCollectImgParam.AfLedType: 0.High 1.Mid 2.Low
    /// </summary>
    public static int ToAFLedType(this AFCurrentLevelEnum @this) => @this switch
    {
        AFCurrentLevelEnum.High => 0,
        AFCurrentLevelEnum.Mid => 1,
        AFCurrentLevelEnum.Low => 2,
        _ => ThrowHelper.ThrowArgumentOutOfRangeException<int>(nameof(@this))
    };

    /// <summary>
    /// SxCollectImgParam.AfLedType: 0.High 1.Mid 2.Low
    /// </summary>
    public static AFCurrentLevelEnum ToAFCurrentLevelEnum(this int @this) => @this switch
    {
        0 => AFCurrentLevelEnum.High,
        1 => AFCurrentLevelEnum.Mid,
        2 => AFCurrentLevelEnum.Low,
        _ => ThrowHelper.ThrowArgumentOutOfRangeException<AFCurrentLevelEnum>(nameof(@this))
    };

    #endregion AFCurrentLevel
}