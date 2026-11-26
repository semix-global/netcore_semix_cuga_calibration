using Core.Models.Helper;
using Core.Services.Interfaces;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Graphics.Algorithms.Halcon;
using Net.Utilities.Graphics.Extensions;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;
using Net.Utilities.Models.Enums.Files;
using Net.Utilities.Models.Geometries;
using Semix.CoreLib;
using System.IO;

namespace Core.Services.Implements.Mock;

[IOCAppService(ServiceType = typeof(ICalibrationReviewService), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton, IOCEnvironmentEnum = IOCEnvironmentEnum.Development)]
public sealed class CalibrationReviewServiceMockImpl : ICalibrationReviewService
{
    private const int Width = 2448;
    private const int Height = 2048;
    private static readonly BitmapImage BitmapImage = BitmapImage.Empty;

    public string? SimulatorImageFilePath { get; set; }

    public SxExecuteRet<bool> Connect()
    {
        Thread.Sleep(100);

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<BitmapImage> GetBrightFieldImage()
    {
#pragma warning disable IDE0079
#pragma warning disable IDISP001

        var bitmapImage = CreateImage();

        return ReferenceEquals(bitmapImage, BitmapImage)
            ? SxExecuteRetHelper.CreateError("Simulator review image file not found.", BitmapImage)
            : SxExecuteRetHelper.CreateSuccess(bitmapImage);

#pragma warning restore IDISP001
#pragma warning restore IDE0079
    }

    public SxExecuteRet<byte[]> GetBrightFieldImageMemoryByteArray()
    {
        using var bitmapImage = CreateImage();
        using var memorySteam = new MemoryStream();

        bitmapImage.Save(memorySteam, ImageTypeEnum.Bmp);

        return ReferenceEquals(bitmapImage, BitmapImage)
            ? SxExecuteRetHelper.CreateError<byte[]>("Simulator review image file not found.", [])
            : SxExecuteRetHelper.CreateSuccess(memorySteam.ToArray());
    }

    public SxExecuteRet<Size> GetBrightFieldImagePixelSize()
    {
        var filePath = SimulatorImageFilePath ?? string.Empty;
        if (File.Exists(filePath) == false) return SxExecuteRetHelper.CreateSuccess(new Size(Width, Height));

        using var bitmapImage = BitmapHelper.OpenImage(filePath);

        return ReferenceEquals(bitmapImage, BitmapImage)
            ? SxExecuteRetHelper.CreateError("Simulator review image file not found.", Size.Empty)
            : SxExecuteRetHelper.CreateSuccess(new Size(bitmapImage.Width, bitmapImage.Height));
    }

    public SxExecuteRet<Size> GetDefaultPixelSize() => SxExecuteRetHelper.CreateSuccess(new Size(3.45, 3.45));

#pragma warning disable IDE0079
#pragma warning disable IDISP015

    private BitmapImage CreateImage()
    {
        if (SimulatorImageFilePath is not null)
        {
            return File.Exists(SimulatorImageFilePath)
                ? BitmapHelper.OpenImage(SimulatorImageFilePath)
                : BitmapImage;
        }

        return BitmapImage.Random(Width, Height, 10);
    }

#pragma warning restore IDISP015
#pragma warning restore IDE0079
}