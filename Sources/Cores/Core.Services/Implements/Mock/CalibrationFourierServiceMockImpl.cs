using Core.Models.Helper;
using Core.Models.Models.Common.Pattern;
using Core.Services.Interfaces;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Graphics.Algorithms.Halcon;
using Net.Utilities.Graphics.Extensions;
using Net.Utilities.Graphics.Primitives.Medias.Imaging;
using Net.Utilities.Models.Geometries;
using Semix.CoreLib;
using System.IO;

namespace Core.Services.Implements.Mock;

[IOCAppService(ServiceType = typeof(ICalibrationFourierService), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton, IOCEnvironmentEnum = IOCEnvironmentEnum.Development)]
public sealed class CalibrationFourierServiceMockImpl : ICalibrationFourierService
{
    private const int Width = 2856;
    private const int Height = 2848;
    private static readonly BitmapImage BitmapImage = BitmapImage.Empty;

    public string? SimulatorImageFilePath { get; set; }

    public SxExecuteRet<bool> Connect() => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> Home(int channelId, bool isGoToZero) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetRods(int channelId, double[] rodPositions) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<BitmapImage> GetImage(
        ProductivityInformation productivityInformation,
        Point dfPosition,
        double scanLength,
        int channelId)
    {
        if (SimulatorImageFilePath is not null)
        {
            return File.Exists(SimulatorImageFilePath)
                ? SxExecuteRetHelper.CreateSuccess(BitmapHelper.OpenImage(SimulatorImageFilePath))
                : SxExecuteRetHelper.CreateError("Simulator fourier image file not found.", BitmapImage);
        }

#pragma warning disable IDE0079
#pragma warning disable IDISP004

        return SxExecuteRetHelper.CreateSuccess(BitmapImage.Random(Width, Height, 10));

#pragma warning restore IDISP004
#pragma warning restore IDE0079
    }

    public SxExecuteRet<ICalibrationFourierService.FourierMotorConfiguration> GetMotorConfiguration() => SxExecuteRetHelper.CreateSuccess(new ICalibrationFourierService.FourierMotorConfiguration(
        SideRodTotalCount: 46,
        SideMinMotorAbsoluteValue: 0d,
        SideMaxMotorAbsoluteValue: 54d,
        CenterXMinMotorAbsoluteValue: -21d,
        CenterXMaxMotorAbsoluteValue: 21d,
        CenterPushMinMotorAbsoluteValue: 0d,
        CenterPushMaxMotorAbsoluteValue: 60d,
        CenterYMinMotorAbsoluteValue: -21d,
        CenterYMaxMotorAbsoluteValue: 21d,
        CenterReflectionPushMinMotorAbsoluteValue: -24d,
        CenterReflectionPushMaxMotorAbsoluteValue: 24d,
        CenterDiffractionPushMinMotorAbsoluteValue: 0d,
        CenterDiffractionPushMaxMotorAbsoluteValue: 50d));

    public SxExecuteRet<bool> SetChannel3XTurntable(double angleMotorAbsoluteValue, double motorAbsoluteValue) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetChannel3XPush(double motorAbsoluteValue) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetChannel3XReflectionPush(double motorAbsoluteValue) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetChannel3XDiffractionPush(double motorAbsoluteValue) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetChannel3YTurntable(double angleMotorAbsoluteValue, double motorAbsoluteValue) => SxExecuteRetHelper.CreateSuccess(true);
}