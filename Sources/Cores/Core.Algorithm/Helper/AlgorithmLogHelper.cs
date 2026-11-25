using Microsoft.Extensions.Logging;
using Net.Utilities.Calibration;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using System.IO;

namespace Core.Algorithm.Helper;

/// <summary>
/// 算法错误日志辅助类：统一提供错误图片保存与错误日志记录
/// </summary>
public static class AlgorithmLogHelper
{
    /// <summary>
    /// 错误图片目录
    /// </summary>
    public static readonly string ErrorImageDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ErrorImages");

    /// <summary>
    /// 保存错误图片到错误图片目录
    /// </summary>
    /// <param name="image">错误图片</param>
    /// <param name="guid">校准流程 Guid</param>
    /// <param name="methodName">算法方法名</param>
    /// <returns>错误图片完整路径</returns>
    public static string SaveErrorImage(BitmapImage image, Guid guid, string methodName)
    {
        var errorImagePath = Path.Combine(ErrorImageDirectory, $"{methodName}_{guid}.jpg");
        DirectoryHelper.CreateFileDirectoryIfNotExists(errorImagePath);
        image.SaveImage(errorImagePath);
        return errorImagePath;
    }

    /// <summary>
    /// 保存错误图片: 图片生成或保存失败时返回 null, 不抛出异常, 避免catch内方法抛二次异常掩盖原始异常.
    /// </summary>
    /// <param name="imageFactory">错误图片工厂 (含生成过程, 允许抛异常)</param>
    /// <param name="guid">校准流程 Guid</param>
    /// <param name="methodName">算法方法名</param>
    /// <returns>错误图片完整路径; 生成或保存失败时为 null</returns>
    public static string? TrySaveErrorImage(Func<BitmapImage> imageFactory, Guid guid, string methodName)
    {
        try
        {
            using var image = imageFactory();
            return SaveErrorImage(image, guid, methodName);
        }
        catch
        {
            // 诊断流程失败时静默降级: 交由 LogAlgorithmError 的可空 errorImagePath 走纯文本日志
            return null;
        }
    }

    /// <summary>
    /// 记录算法错误日志（可附带原图路径与错误图片）
    /// </summary>
    /// <param name="logger">日志记录器</param>
    /// <param name="ex">异常</param>
    /// <param name="methodName">算法方法名</param>
    /// <param name="guid">校准流程 Guid</param>
    /// <param name="errorImagePath">错误图片路径（为空时不贴图）</param>
    /// <param name="originFilePath">原图路径（raw, 为空时不记录）</param>
    public static void LogAlgorithmError(ILogger logger, Exception ex, string methodName, Guid guid, string? errorImagePath = null, string? originFilePath = null)
    {
        var isErrorImage = string.IsNullOrEmpty(errorImagePath) == false;
        var isOriginFilePath = string.IsNullOrEmpty(originFilePath) == false;
        var htmlBullet = (isErrorImage, isOriginFilePath) switch
        {
            (false, false) => new HtmlBullet(new
            {
                ErrorMessage = ex.Message
            }),
            (false, true) => new HtmlBullet(new
            {
                OriginFilePath = originFilePath,
                ErrorMessage = ex.Message
            }),
            (true, false) => new HtmlBullet(new
            {
                ErrorImage = new HtmlImage(errorImagePath),
                ErrorMessage = ex.Message
            }),
            (true, true) => new HtmlBullet(new
            {
                OriginFilePath = originFilePath,
                ErrorImage = new HtmlImage(errorImagePath),
                ErrorMessage = ex.Message
            })
        };

        logger.LogHtmlError(ex, $"{methodName} Error", HtmlHeaderLevelEnum.Header6, htmlBullet, guid.LoggingHtml());
    }
}