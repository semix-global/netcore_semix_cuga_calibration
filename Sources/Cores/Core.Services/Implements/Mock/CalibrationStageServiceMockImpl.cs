using CommunityToolkit.Diagnostics;
using Core.Models.Enums.Algorithm;
using Core.Models.Enums.Stage;
using Core.Models.Helper;
using Core.Models.Models.Common.Alignment;
using Core.Models.Models.Common.Pattern;
using Core.Services.Interfaces;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Models.Geometries;
using Semix.CoreLib;
using System.IO;

namespace Core.Services.Implements.Mock;

[IOCAppService(ServiceType = typeof(ICalibrationStageService), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton, IOCEnvironmentEnum = IOCEnvironmentEnum.Development)]
public sealed partial class CalibrationStageServiceMockImpl : ICalibrationStageService
{
    private static readonly (double XDirection, double YDirection) XYDirection = (-1, 1);
    private static readonly Point DefaultBFMachinePosition = new(88661.791, -1263.795);
    private static readonly Point DefaultDFMachinePosition = new(-80971.341, -21275.932);

    private Point _currentMachinePosition = DefaultBFMachinePosition;
    private double _currentThetaDegrees;

    private (double X, double Y) _axisXYScale = (1d, 1d);
    private double _axisTScale = 1d;
    private double _gantryOffset;
    private Point _brightFieldCenter = new(89500, -20300);

    public Point? SimulatorBFMachinePosition
    {
        get => field ?? DefaultBFMachinePosition;
        set;
    }

    public Point? SimulatorDFMachinePosition
    {
        get => field ?? DefaultDFMachinePosition;
        set;
    }

    public SxExecuteRet<bool> Connect() => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> ToggleEnableJoystick(bool enable) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetXSpeedValue(double speedValue) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetYSpeedValue(double speedValue) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<double> GetMachineStageTheta() => SxExecuteRetHelper.CreateSuccess(_currentThetaDegrees);

    public SxExecuteRet<bool> MoveRelativeStageTheta(double degrees)
    {
        _currentThetaDegrees += degrees;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<bool> SetAbsoluteStageTheta(double degrees)
    {
        _currentThetaDegrees = degrees;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<bool> MoveRelativeStageXy(StageDirectionTypeEnum dir, double step)
    {
        switch (dir)
        {
            case StageDirectionTypeEnum.UpLeft:
                _currentMachinePosition += new Vector(XYDirection.XDirection * -step, XYDirection.YDirection * step);
                break;

            case StageDirectionTypeEnum.Up:
                _currentMachinePosition += new Vector(XYDirection.XDirection * 0, XYDirection.YDirection * step);
                break;

            case StageDirectionTypeEnum.UpRight:
                _currentMachinePosition += new Vector(XYDirection.XDirection * step, XYDirection.YDirection * step);
                break;

            case StageDirectionTypeEnum.Left:
                _currentMachinePosition += new Vector(XYDirection.XDirection * -step, XYDirection.YDirection * 0);
                break;

            case StageDirectionTypeEnum.Right:
                _currentMachinePosition += new Vector(XYDirection.XDirection * step, XYDirection.YDirection * 0);
                break;

            case StageDirectionTypeEnum.DownLeft:
                _currentMachinePosition += new Vector(XYDirection.XDirection * -step, XYDirection.YDirection * -step);
                break;

            case StageDirectionTypeEnum.Down:
                _currentMachinePosition += new Vector(XYDirection.XDirection * 0, XYDirection.YDirection * -step);
                break;

            case StageDirectionTypeEnum.DownRight:
                _currentMachinePosition += new Vector(XYDirection.XDirection * step, XYDirection.YDirection * -step);
                break;
        }

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<Point> GetBrightFieldStagePosition() => MachineToBrightFieldPosition(_currentMachinePosition);

    public SxExecuteRet<bool> SetBrightFieldAbsoluteStageXy(Point point)
    {
        _currentMachinePosition = BrightFieldToMachinePosition(point).Anything;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<Point> GetDarkFieldStagePosition() => MachineToDarkFieldPosition(_currentMachinePosition);

    public SxExecuteRet<bool> SetDarkFieldAbsoluteStageXy(Point point)
    {
        _currentMachinePosition = DarkFieldToMachinePosition(point).Anything;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<Point> GetMachineStagePosition() => SxExecuteRetHelper.CreateSuccess(_currentMachinePosition);

    public SxExecuteRet<bool> SetMachineAbsoluteStageXy(Point point)
    {
        _currentMachinePosition = point;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<bool> SetMachineAbsoluteStageXyByFixedSpeed(Point point)
    {
        _currentMachinePosition = point;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<(double XDirection, double YDirection)> GetMachineDirection() => SxExecuteRetHelper.CreateSuccess(XYDirection);

    public SxExecuteRet<AlgorithmWaferTypeEnum> GetAlgorithmWaferType() => SxExecuteRetHelper.CreateSuccess(AlgorithmWaferTypeEnum.D300);

    public SxExecuteRet<bool> InitYAxis() => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<(double BeforeOffset, double AfterOffset)> OriginYOffsetCalibration() => SxExecuteRetHelper.CreateSuccess<(double BeforeOffet, double AfterOffset)>((0, 1));

    public SxExecuteRet<Point> BrightFieldToMachinePosition(Point point)
    {
        var temp = new Point(XYDirection.XDirection * point.X, XYDirection.YDirection * point.Y);

        return SxExecuteRetHelper.CreateSuccess(temp + (Vector)Guard.IsNotNullAndReturn(SimulatorBFMachinePosition));
    }

    public SxExecuteRet<Point> DarkFieldToMachinePosition(Point point)
    {
        var temp = new Point(XYDirection.XDirection * point.X, XYDirection.YDirection * point.Y);

        return SxExecuteRetHelper.CreateSuccess(temp + (Vector)Guard.IsNotNullAndReturn(SimulatorDFMachinePosition));
    }

    public SxExecuteRet<Point> MachineToBrightFieldPosition(Point point)
    {
        var temp = point - (Vector)Guard.IsNotNullAndReturn(SimulatorBFMachinePosition);

        return SxExecuteRetHelper.CreateSuccess(new Point(XYDirection.XDirection * temp.X, XYDirection.YDirection * temp.Y));
    }

    public SxExecuteRet<Point> MachineToDarkFieldPosition(Point point)
    {
        var temp = point - (Vector)Guard.IsNotNullAndReturn(SimulatorDFMachinePosition);

        return SxExecuteRetHelper.CreateSuccess(new Point(XYDirection.XDirection * temp.X, XYDirection.YDirection * temp.Y));
    }

    public SxExecuteRet<Point> FindWaferCenterByAutomatic(int offsetThreshold = 100)
    {
        _currentMachinePosition = new Point(Random.Shared.Next(1, 100), Random.Shared.Next(1, 100));

        return SxExecuteRetHelper.CreateSuccess(_currentMachinePosition);
    }

    public SxExecuteRet<Point> FindWaferCenterByManually(out List<byte[]> bitmapMemoryBytes, Point offset, List<Point>? waferEdgeOffsets = null)
    {
        _currentMachinePosition = new Point(Random.Shared.Next(1, 100), Random.Shared.Next(1, 100));
        var tempBitmap = Convert.FromBase64String(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\test.txt")));
        bitmapMemoryBytes = [tempBitmap, tempBitmap, tempBitmap, tempBitmap, tempBitmap, tempBitmap, tempBitmap, tempBitmap];

        return SxExecuteRetHelper.CreateSuccess(_currentMachinePosition);
    }

    public SxExecuteRet<AlignmentSiteDto> MarkAlignSite1(
        AlgorithmTemplateSizeEnum algorithmTemplateSizeEnum
    )
    {
        _currentMachinePosition = new Point(Random.Shared.Next(1, 100), Random.Shared.Next(1, 100));

        return SxExecuteRetHelper.CreateSuccess(
            new AlignmentSiteDto
            {
                Location = _currentMachinePosition,
                Template = new AlignmentTemplateDto
                {
                    Name = "Test",
                    Size = new Size(Convert.ToInt32(algorithmTemplateSizeEnum), Convert.ToInt32(algorithmTemplateSizeEnum)),
                    Thumb = Convert.FromBase64String(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\test.txt")))
                }
            }
        );
    }

    public SxExecuteRet<AlignmentSiteDto> MarkAlignSite2(AlignmentSiteDto site)
    {
        _currentMachinePosition = new Point(Random.Shared.Next(1, 100), Random.Shared.Next(1, 100));

        return SxExecuteRetHelper.CreateSuccess(
            new AlignmentSiteDto
            {
                Location = _currentMachinePosition,
                Template = new AlignmentTemplateDto
                {
                    Name = "Test",
                    Size = site.Template?.Size ?? Size.Empty,
                    Thumb = Convert.FromBase64String(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\test.txt")))
                }
            }
        );
    }

    public SxExecuteRet<AlignmentResultDto> Alignment(
        AlignmentSiteDto lowSite1,
        AlignmentSiteDto lowSite2,
        AlignmentSiteDto highSite1,
        AlignmentSiteDto highSite2,
        MicroscopeLensInformation lowMicroscopeLensInformation,
        MicroscopeLensInformation highMicroscopeLensInformation,
        bool isP2
    )
    {
        var offsetAngle = 0.01 + Random.Shared.NextDouble() * (0.1 - 0.05);

        return SxExecuteRetHelper.CreateSuccess(new AlignmentResultDto { Degrees = offsetAngle });
    }

    public SxExecuteRet<AlignmentResultDto> AlignmentVerify(
        AlignmentSiteDto lowSite1,
        AlignmentSiteDto lowSite2,
        AlignmentSiteDto highSite1,
        AlignmentSiteDto highSite2,
        MicroscopeLensInformation lowMicroscopeLensInformation,
        MicroscopeLensInformation highMicroscopeLensInformation,
        bool isP2)
    {
        var offsetAngle = 0.01 + Random.Shared.NextDouble() * (0.1 - 0.05);

        return SxExecuteRetHelper.CreateSuccess(new AlignmentResultDto { Degrees = offsetAngle });
    }

    public SxExecuteRet<AlignmentSiteDto> MarkAlignSite1DarkField(
        ProductivityInformation productivityInformation,
        AlgorithmTemplateSizeEnum algorithmTemplateSizeEnum,
        LaserLightInformation laserLightInformation)
    {
        _currentMachinePosition = new Point(Random.Shared.Next(1, 100), Random.Shared.Next(1, 100));

        return SxExecuteRetHelper.CreateSuccess(
            new AlignmentSiteDto
            {
                Location = _currentMachinePosition,
                Template = new AlignmentTemplateDto
                {
                    Name = "Test1",
                    Size = new Size(Convert.ToInt32(algorithmTemplateSizeEnum), Convert.ToInt32(algorithmTemplateSizeEnum)),
                    Thumb = Convert.FromBase64String(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\test1.txt")))
                }
            }
        );
    }

    public SxExecuteRet<AlignmentSiteDto> MarkAlignSite2DarkField(
        ProductivityInformation productivityInformation,
        AlignmentSiteDto site)
    {
        _currentMachinePosition = new Point(Random.Shared.Next(1, 100), Random.Shared.Next(1, 100));

        return SxExecuteRetHelper.CreateSuccess(
            new AlignmentSiteDto
            {
                Location = _currentMachinePosition,
                Template = new AlignmentTemplateDto
                {
                    Name = "Test1",
                    Size = site.Template?.Size ?? Size.Empty,
                    Thumb = Convert.FromBase64String(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"Assets\Data\test1.txt")))
                }
            }
        );
    }

    public SxExecuteRet<AlignmentResultDto> AlignmentDarkField(
        AlignmentSiteDto brightFieldLowSite1,
        AlignmentSiteDto brightFieldLowSite2,
        AlignmentSiteDto darkFieldHighSite1,
        AlignmentSiteDto darkFieldHighSite2,
        ProductivityInformation productivityInformation,
        MicroscopeLensInformation lowMicroscopeLensInformation,
        LaserLightInformation laserLightInformation)
    {
        var offsetAngle = 0.01 + Random.Shared.NextDouble() * (0.1 - 0.05);

        return SxExecuteRetHelper.CreateSuccess(new AlignmentResultDto { Degrees = offsetAngle });
    }

    public SxExecuteRet<bool> AlignmentBlankWafer() => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<bool> SetGantryOffset(double gantryOffset)
    {
        _gantryOffset = gantryOffset;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<double> GetGantryOffset() => SxExecuteRetHelper.CreateSuccess(_gantryOffset);

    public SxExecuteRet<bool> SetBrightFieldCenterMachinePositionValue(Point position)
    {
        _brightFieldCenter = position;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<bool> SetDarkFieldCenterMachinePositionValue(Point position) => SxExecuteRetHelper.CreateSuccess(true);

    public SxExecuteRet<Point> GetBrightFieldCenterMachinePositionValue() => SxExecuteRetHelper.CreateSuccess(_brightFieldCenter);

    public SxExecuteRet<bool> SetXYGlobalScale(double xScale, double yScale)
    {
        _axisXYScale = (xScale, yScale);

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<(double X, double Y)> GetXYGlobalScale() => SxExecuteRetHelper.CreateSuccess(_axisXYScale);

    public SxExecuteRet<bool> SetTScale(double tScale)
    {
        _axisTScale = tScale;

        return SxExecuteRetHelper.CreateSuccess(true);
    }

    public SxExecuteRet<double> GetTScale() => SxExecuteRetHelper.CreateSuccess(_axisTScale);

    public SxExecuteRet<Point> GetEfemLoadWaferMachineStagePosition() => SxExecuteRetHelper.CreateSuccess(new Point(250000, 270000));

    public SxExecuteRet<double> GetEfemLoadWaferMachineStageTheta() => SxExecuteRetHelper.CreateSuccess(0.0);
}