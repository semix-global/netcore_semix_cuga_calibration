using Semix.CoreLib;

namespace Core.Models.Helper;

/// <summary>
/// 控制器下发后回读校验辅助类, 供 Service 层内部复用
/// </summary>
public static class ReadBackValidationHelper
{
    /// <summary>
    /// 校验回读结果: 回读失败或回读值与下发值不一致时返回失败结果, 否则返回成功
    /// </summary>
    /// <typeparam name="T">参数值类型</typeparam>
    /// <param name="reReadRet">回读结果</param>
    /// <param name="applyValue">下发值</param>
    /// <param name="isMatch">回读值与下发值的一致性判断</param>
    /// <param name="valueName">参数名, 用于错误信息</param>
    /// <param name="formatValue">值的文本格式化, 默认调用 ToString</param>
    /// <returns>回读校验是否通过</returns>
    public static SxExecuteRet<bool> ValidateReadBack<T>(
        SxExecuteRet<T> reReadRet,
        T applyValue,
        Func<T, T, bool> isMatch,
        string valueName,
        Func<T, string> formatValue = null)
    {
        formatValue ??= value => value?.ToString() ?? string.Empty;

        if (reReadRet.IsSuccess == false)
            return SxExecuteRetHelper.CreateError(
                $"Failed to validate the read-back value.{reReadRet.ErrorMsg}. Apply{valueName}={formatValue(applyValue)}.", false);

        if (isMatch(applyValue, reReadRet.Anything) == false)
            return SxExecuteRetHelper.CreateError(
                $"Failed to validate the read-back value.Apply{valueName}={formatValue(applyValue)}, Read{valueName}={formatValue(reReadRet.Anything)}.", false);

        return SxExecuteRetHelper.CreateSuccess(true);
    }
}