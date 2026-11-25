using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Algorithm.Models.Focus;
using Core.Models.Enums.Stage;
using Core.Models.Exceptions;
using Core.Models.Models;
using Core.Models.Models.Common.Alignment;
using Core.Models.Models.Microscope.CalChip;
using Core.Models.Models.Microscope.PixelSize;
using CugaCalibration.ViewModels.Common.Windows.Tools.Alignment;
using MathNet.Numerics.LinearAlgebra;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Net.Utilities.Algorithms.Extensions;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Extensions;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM;

namespace CugaCalibration.ViewModels.Microscope;

[IOCAppService(ServiceType = typeof(MicroscopeCalChipViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class MicroscopeCalChipViewModel : CalibrationViewModelBase<MicroscopeCalChipCache>
{
    #region 属性

    public override string CalibrateDirectoryName => EnumHelper.ToDescriptionString(Cache.LowMicroscopeLensInformation.LensName);

    public override string CalibrateFileName => EnumHelper.ToDescriptionString(Cache.LowMicroscopeLensInformation.LensName);

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "DSW Left Top Position" },
        new() { StepName = "DSW Right Bottom Position" },
        new() { StepName = "DSW" },
        new() { StepName = "DSW Alignment" },
        new() { StepName = "Undefined Left Top Position" },
        new() { StepName = "Undefined Right Bottom Position" },
        new() { StepName = "Undefined" },
        new() { StepName = "Haze Left Top Position" },
        new() { StepName = "Haze Right Bottom Position" },
        new() { StepName = "Haze" },
        new() { StepName = "Shiny Wafer Left Top Position" },
        new() { StepName = "Shiny Wafer Right Bottom Position" },
        new() { StepName = "Shiny Wafer" }
    ];

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial MicroscopeCalChipDTO CalibratingItem { get; set; } = new();

    #endregion Calibrate

    #region Review

    [ObservableProperty]
    public partial MicroscopeCalChipDTO Review { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO? SelectReviewItem { get; set; }

    #endregion Review

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial MicroscopeCalChipCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial MicroscopeCalChipDTO Calibration { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopePixelSizeDTO[] MicroscopePixelSizes { get; set; } = [];

    [ObservableProperty]
    public partial AlignmentUserControlViewModel AlignmentUserControlViewModel { get; set; } = HostApplication.GetRequiredService<AlignmentUserControlViewModel>();

    #endregion 缓存

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GotoBrightFieldPositionCommand))]
    public partial bool IsWindowEnable { get; set; } = true;

    #endregion 属性

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        MicroscopePixelSizes = ApplicationCookieService.GetCalibrations<MicroscopePixelSizeDTO>(cancellationToken);

        Cache = ApplicationCookieService.GetCache<MicroscopeCalChipCache>(cancellationToken);
        Calibration = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);

        UpdateEntryStatus(Calibration, cancellationToken);

        return true;
    }

    protected override async Task<bool> CalibratingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        Cache.CalChipSiteModelEnum = CalChipSiteModelEnum.DswModel;

        AfViewModel.ToggleBrightFieldEnable(false);

        AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

        StageViewModel.SetAbsoluteStageTheta(0d);
        StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
        AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

        return true;
    }

    protected override async Task<bool> ReviewingAsync(CancellationToken cancellationToken)
    {
        Review = Calibration.Clone();

        SelectReviewItem = Review.Clone();

        if (Review.IsCalibrated == false) return false;

        AfViewModel.ToggleBrightFieldEnable(false);
        await MicroscopeViewModel.SwitchMicroscopeLensInformationNotAutoFocusAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Review.DswItem.BrightFieldMachinePosition);
        AfViewModel.ToggleCalChipSiteModelEnum(CalChipSiteModelEnum.DswModel);

        return true;
    }

    protected override async Task<bool> CancelingAsync()
    {
        await Task.CompletedTask.ConfigureAwait(false);

        await MicroscopeViewModel.SwitchMicroscopeLensInformationNotAutoFocusAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false).ConfigureAwait(false);

        StageViewModel.SetAbsoluteStageTheta(0d);

        return true;
    }

    protected override async Task<bool> PreviousingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 1:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 2:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 3:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 4:
                Cache.CalChipSiteModelEnum = CalibratingItem.CalChipSiteModelEnum = CalChipSiteModelEnum.DswModel;

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 5:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 6:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 7:
                Cache.CalChipSiteModelEnum = CalibratingItem.CalChipSiteModelEnum = CalChipSiteModelEnum.UndefinedModel;

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 8:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 9:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 10:
                Cache.CalChipSiteModelEnum = CalibratingItem.CalChipSiteModelEnum = CalChipSiteModelEnum.HazeModel;

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 11:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 12:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            default:
                return false;
        }
    }

    protected override async Task<bool> NextingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 0:
                CalibratingItem = new MicroscopeCalChipDTO
                {
                    CalChipSiteModelEnum = CalChipSiteModelEnum.DswModel
                };
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 1:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 2:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetBrightFieldAbsoluteStageXy(Cache.Item.CenterMachinePosition, Cache.CalChipSiteModelEnum);

                return true;

            case 3:
                Cache.CalChipSiteModelEnum = CalibratingItem.CalChipSiteModelEnum = CalChipSiteModelEnum.UndefinedModel;

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 4:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 5:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 6:
                Cache.CalChipSiteModelEnum = CalibratingItem.CalChipSiteModelEnum = CalChipSiteModelEnum.HazeModel;

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 7:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 8:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 9:
                Cache.CalChipSiteModelEnum = CalibratingItem.CalChipSiteModelEnum = CalChipSiteModelEnum.ShinyWaferModel;

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.LeftTopMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 10:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.RightBottomMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 11:
                StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

                return true;

            case 12:
                return true;

            default:
                return false;
        }
    }

    #endregion 控制校准业务

    #region 校准

    [RelayCommand(CanExecute = nameof(IsWindowEnable))]
    private async Task GotoBrightFieldPositionAsync(CalChipSiteModelEnum? calChipSiteModelEnum)
    {
        try
        {
            if (calChipSiteModelEnum is null) return;

            await Task.Run(() =>
            {
                Review.CalChipSiteModelEnum = calChipSiteModelEnum.Value;
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Review.CurrentItem.BrightFieldMachinePosition), calChipSiteModelEnum.Value);
            }).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "{@Name}: Move Point Failed", Name);
        }
    }

    #region Common

    private void Step0Common(StageDirectionTypeEnum name)
    {
        var resultMachine = StageViewModel.GetMachineStagePosition();
        switch (name)
        {
            case StageDirectionTypeEnum.UpLeft:
                Cache.Item.LeftTopMachinePosition = resultMachine;
                break;

            case StageDirectionTypeEnum.DownRight:
                Cache.Item.RightBottomMachinePosition = resultMachine;
                break;

            default:
                ThrowHelper.ThrowNotSupportedException(nameof(name));
                break;
        }

        Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            Direction = name,
            Cache.CalChipSiteModelEnum,
            MachinePosition = resultMachine
        }), HtmlLogUniqueId.LoggingHtml());
    }

    private async Task Step1CommonAsync(CancellationToken cancellationToken)
    {
        var detectImageDirectory = ImageFileDirectory;
        Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            Cache.CalChipSiteModelEnum,
            Cache.LowMicroscopeLensInformation,
            Cache.HighMicroscopeLensInformation,
            FindPosition = StageViewModel.GetMachineStagePosition(),
            Cache.SpeedEcsPerSecond,
            Cache.HalfEcsLength,
            ImageFileDirectory = detectImageDirectory
        }), HtmlLogUniqueId.LoggingHtml());

        StageViewModel.SetAbsoluteStageTheta(0d);
        StageViewModel.SetBrightFieldAbsoluteStageXyByNotAutoFocus(Point.Origin, CalChipSiteModelEnum.ChuckModel);
        await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);

        var averageEcs = HostEnvironment.IsDevelopment() == false
            ? AfViewModel.GetSensorAverageEcsValue()
            : 5600;

        #region S曲线

        StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
        AfViewModel.ToggleCalChipSiteModelEnum(Cache.CalChipSiteModelEnum);

        var startEcs = averageEcs - Cache.HalfEcsLength;
        var endEcs = averageEcs + Cache.HalfEcsLength;

        AfViewModel.SetSensorEcsValue(startEcs);
        await Task.Delay(100, cancellationToken);

        using var cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var task = AfViewModel.GetSensorNscTraceBufferListAsync(startEcs, endEcs, Cache.SpeedEcsPerSecond, cancellationTokenSource.Token);
        cancellationTokenSource.CancelAfter(TimeSpan.FromSeconds(Math.Abs(endEcs - startEcs) / Cache.SpeedEcsPerSecond + 2));
        cancellationToken.ThrowIfCancellationRequested();
        var traceBufferList = await task.ConfigureAwait(false);

        var ecs = traceBufferList.Select(t => t.Ecs).ToArray();
        var afError = traceBufferList.Select(t => t.AFError).ToArray();

        CalibratingItem.CurrentItem.Ecs = ecs;
        CalibratingItem.CurrentItem.AFError = afError;

        #endregion

        #region 找零点区间

        var ecsVector = Vector<double>.Build.DenseOfEnumerable(ecs);
        var afErrorVector = Vector<double>.Build.DenseOfEnumerable(afError);

        var afErrorMinIndex = afErrorVector.MinimumIndex();
        var afErrorMaxIndex = afErrorVector.MaximumIndex();

        var leftEndPointIndex = afErrorMinIndex < afErrorMaxIndex ? afErrorMinIndex : afErrorMaxIndex;
        var rightEndPointIndex = afErrorMinIndex < afErrorMaxIndex ? afErrorMaxIndex : afErrorMinIndex;
        var afErrorIntervalVector = afErrorVector.SubVectorRange(leftEndPointIndex, rightEndPointIndex);
        var ecsIntervalVector = ecsVector.SubVectorRange(leftEndPointIndex, rightEndPointIndex);

        #endregion

        #region 找AF焦点

        CalibratingItem.CurrentItem.EcsAFErrorPoints =
            [.. CalibratingItem.CurrentItem.Ecs.Select((t, i) => new Point(t, CalibratingItem.CurrentItem.AFError[i]))];

        CalibratingItem.CurrentItem.EcsAFErrorMaxMins =
        [
            new Point(ecsIntervalVector[0], afErrorIntervalVector[0]),
            new Point(ecsIntervalVector[^1], afErrorIntervalVector[^1])
        ];

        var originEndPointIndex1 = ecsIntervalVector[afErrorIntervalVector.Index().Where(t => t.Item >= 0).Minima(t => t.Item).First().Index];
        var originEndPointIndex2 = ecsIntervalVector[afErrorIntervalVector.Index().Where(t => t.Item < 0).Maxima(t => t.Item).First().Index];
        var ecsValue = (originEndPointIndex1 + originEndPointIndex2) / 2;
        CalibratingItem.CurrentItem.FilePath = detectImageDirectory;

        #endregion

        CalibratingItem.CurrentItem.BrightFieldMachinePosition = Cache.Item.CenterMachinePosition;

        AfViewModel.SetSensorBrightFieldCalChipStandardEcsValue(Cache.CalChipSiteModelEnum, ecsValue);
        AfViewModel.SetSensorBrightFieldCalChipCenterMachinePositionValue(Cache.CalChipSiteModelEnum, CalibratingItem.CurrentItem.BrightFieldMachinePosition);

        await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.LowMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);

        CalibratingItem.CurrentItem.EcsValue = AfViewModel.GetSensorAverageEcsValue();

        GetQuality(CalibratingItem.CurrentItem);

        Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
        {
            averageEcs,
            startEcs,
            endEcs,
            Result = new HtmlQuote(CalibratingItem.CurrentItem.ToFlatnessHtmlAnonymous())
        }), HtmlLogUniqueId.LoggingHtml());

        CalibratingItem.IsCalibrated = Cache.CalChipSiteModelEnum is CalChipSiteModelEnum.ShinyWaferModel;

        if (CalibratingItem.IsCalibrated)
            Guard.IsTrue(Save(CalibratingItem, cancellationToken));
    }

    #endregion

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step0Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.UpLeft);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step1Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.DownRight);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step2Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var (isSuccess, errorMessage) = Cache.Verify();
            if (isSuccess == false)
            {
                LogFailure($"Validate Failed: {errorMessage}", HtmlHeaderLevelEnum.Header3, "Cache.Verify");

                return false;
            }

            await Step1CommonAsync(cancellationToken).ConfigureAwait(false);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step3Async(CancellationToken cancellationToken)
    {
        return await InvokeCalibrateAsync(async () =>
        {
            var result = false;
            try
            {
                AlignmentUserControlViewModel.IsDarkFieldAlignment = false;
                AlignmentUserControlViewModel.CalChipSiteModelEnum = CalChipSiteModelEnum.DswModel;
                await AlignmentUserControlViewModel.AlignmentAsync(cancellationToken).ConfigureAwait(false);

                var degree = StageViewModel.GetMachineStageTheta();

                var originBrightFieldPosition = StageViewModel.MachineToBrightFieldPosition(CalibratingItem.DswItem.BrightFieldMachinePosition);
                CalibratingItem.DSWBrightFieldMachineAffinePosition = StageViewModel.BrightFieldToMachinePosition(originBrightFieldPosition.DegreeAngleByXy(degree));
                CalibratingItem.DSWAlignmentDegree = degree;

                AfViewModel.SetSensorBrightFieldCalChipCenterMachinePositionValue(Cache.CalChipSiteModelEnum, CalibratingItem.DSWBrightFieldMachineAffinePosition);
                result = true;
            }
            finally
            {
                Logger.LogHtmlInformation(result ? "Alignment OK" : "Alignment Failed", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    CalibratingItem.DSWAlignmentDegree,
                    CalibratingItem.DswItem.BrightFieldMachinePosition,
                    CalibratingItem.DSWBrightFieldMachineAffinePosition
                }), HtmlLogUniqueId.LoggingHtml());
            }

            return result;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step4Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.UpLeft);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step5Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.DownRight);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step6Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var (isSuccess, errorMessage) = Cache.Verify();
            if (isSuccess == false)
            {
                LogFailure($"Validate Failed: {errorMessage}", HtmlHeaderLevelEnum.Header3, "Cache.Verify");

                return false;
            }

            await Step1CommonAsync(cancellationToken).ConfigureAwait(false);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step7Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.UpLeft);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step8Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.DownRight);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step9Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var (isSuccess, errorMessage) = Cache.Verify();
            if (isSuccess == false)
            {
                LogFailure($"Validate Failed: {errorMessage}", HtmlHeaderLevelEnum.Header3, "Cache.Verify");

                return false;
            }

            await Step1CommonAsync(cancellationToken).ConfigureAwait(false);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step10Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.UpLeft);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step11Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Step0Common(StageDirectionTypeEnum.DownRight);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step12Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var (isSuccess, errorMessage) = Cache.Verify();
            if (isSuccess == false)
            {
                LogFailure($"Validate Failed: {errorMessage}", HtmlHeaderLevelEnum.Header3, "Cache.Verify");

                return false;
            }

            await Step1CommonAsync(cancellationToken).ConfigureAwait(false);

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task VerifyAsync(CancellationToken cancellationToken)
    {
        SynchronizationContextProvider.Send(() => { IsWindowEnable = false; });
        try
        {
            await InvokeVerifyAsync(async () =>
            {
                var result = false;
                try
                {
                    var detectImageDirectory = ImageFileDirectory;
                    SelectReviewItem = Review.Clone();

                    Cache.VerifyQualityError = string.Empty;
                    VerifyFileName = EnumHelper.ToDescriptionString(Cache.LowMicroscopeLensInformation.LensName);

                    var dswAlignmentDegree = SelectReviewItem.DSWAlignmentDegree;
                    StageViewModel.SetAbsoluteStageTheta(dswAlignmentDegree);

                    var alignmentCache = ApplicationCookieService
                        .GetArrayOrDefault<AlignmentCacheBrightField>(false, cancellationToken)
                        .Single(t => t.CalChipSiteModelEnum == CalChipSiteModelEnum.DswModel);

                    var alignmentResultDto = StageViewModel.AlignmentVerify(
                        alignmentCache.LowSite1.DegreeAngleByXy(dswAlignmentDegree),
                        alignmentCache.LowSite2.DegreeAngleByXy(dswAlignmentDegree),
                        alignmentCache.HighSite1.DegreeAngleByXy(dswAlignmentDegree),
                        alignmentCache.HighSite2.DegreeAngleByXy(dswAlignmentDegree),
                        alignmentCache.LowMag,
                        alignmentCache.HighMag,
                        CalChipSiteModelEnum.DswModel);

                    SelectReviewItem.DSWAlignmentDegree = alignmentResultDto.Degrees;

                    StageViewModel.SetAbsoluteStageTheta(0d);
                    foreach (var calChipSiteModelEnum in EnumHelper.Enums<CalChipSiteModelEnum>().Where(t => t != CalChipSiteModelEnum.ChuckModel))
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        SelectReviewItem.CalChipSiteModelEnum = Cache.CalChipSiteModelEnum = calChipSiteModelEnum;
                        SelectReviewItem.CurrentItem.FilePath = detectImageDirectory;

                        Logger.LogHtmlInformation($"{Cache.CalChipSiteModelEnum}", HtmlHeaderLevelEnum.Header2, HtmlLogUniqueId.LoggingHtml());
                        Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
                        {
                            Cache.CalChipSiteModelEnum,
                            Cache.HighMicroscopeLensInformation,
                            FindFocusPosition = Cache.Item.CenterMachinePosition,
                            ImageFileDirectory = detectImageDirectory
                        }), HtmlLogUniqueId.LoggingHtml());

                        StageViewModel.SetMachineAbsoluteStageXyByNotAutoFocus(Cache.Item.CenterMachinePosition);
                        await MicroscopeViewModel.SwitchMicroscopeLensInformationNotAutoFocusAsync(Cache.HighMicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);

                        AfViewModel.SetSensorBrightFieldCalChipStandardEcsValue(Cache.CalChipSiteModelEnum, SelectReviewItem.CurrentItem.EcsValue);
                        AfViewModel.ToggleBrightFieldEnable(true);

                        GetQuality(SelectReviewItem.CurrentItem);

                        AfViewModel.ToggleBrightFieldEnable(false);

                        Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                        {
                            Result = new HtmlQuote(SelectReviewItem.CurrentItem.ToFlatnessHtmlAnonymous())
                        }), HtmlLogUniqueId.LoggingHtml());
                    }

                    var calibrationQualitys = Review.Results.OrderBy(t => t.Key)
                        .Select(t => (t.Key, BrightFieldQuality: t.Value.Quality))
                        .ToArray();
                    var qualitys = SelectReviewItem.Results.OrderBy(t => t.Key)
                        .Select(t => (t.Key, BrightFieldQuality: t.Value.Quality))
                        .ToArray();

                    var brightFieldQualityErrors = qualitys
                        .Select((t, i) => (t.Key, Value: t.BrightFieldQuality - calibrationQualitys[i].BrightFieldQuality))
                        .ToArray();

                    Cache.VerifyQualityError = string.Join("; ", brightFieldQualityErrors.Select(t => $"{t.Key.ToDescriptionOrString()}: {t.Value}"));

                    result = brightFieldQualityErrors.All(t => Math.Abs(t.Value) < Cache.QualityThreshold);

                    if (result == false) LogFailure($"Verify Failed: Quality Error ({Cache.VerifyQualityError}) exceeds QualityThreshold ({Cache.QualityThreshold})", HtmlHeaderLevelEnum.Header2, "Verify");

                    DialogWindowProvider.ShowDialog($"Verify {(result ? "OK" : "Failed")}{Environment.NewLine}" +
                                                    $"Quality Error: ({Cache.VerifyQualityError}){Environment.NewLine}", dialogButtonsEnum: DialogButtonsEnum.OK, dialogIconEnum: result ? DialogIconEnum.Information : DialogIconEnum.Warning);

                    Review.IsVerified = result;
                    Guard.IsTrue(Save(Review, cancellationToken));

                    return result;
                }
                finally
                {
                    LogResult(result);
                }
            }).ConfigureAwait(false);
        }
        finally
        {
            SynchronizationContextProvider.Send(() => { IsWindowEnable = true; });
        }

        void LogResult(bool isSuccess)
        {
            Logger.LogHtmlInformation(isSuccess ? "OK" : "Failed", HtmlHeaderLevelEnum.Header2, new HtmlBullet(new
            {
                Cache.QualityThreshold,
                CalibrationMicroscopeLens = Cache.LowMicroscopeLensInformation,
                VerifyMicroscopeLens = Cache.HighMicroscopeLensInformation,
                VerifyDSWAlignmentDegree = SelectReviewItem?.DSWAlignmentDegree,
                VerifyBrightFieldResultError = Cache.VerifyQualityError,
                CalibrationResult = new HtmlTable([
                    .. Review.Results.OrderBy(t => t.Key)
                        .Select(t => new { t.Key, t.Value.BrightFieldMachinePosition, t.Value.EcsValue, BrightFieldQuality = t.Value.Quality })
                ]),
                VerifyResult = SelectReviewItem is null
                    ? null
                    : new HtmlTable([
                        .. SelectReviewItem.Results.OrderBy(t => t.Key)
                            .Select(t => new { t.Key, t.Value.BrightFieldMachinePosition, t.Value.EcsValue, BrightFieldQuality = t.Value.Quality })
                    ])
            }), HtmlLogUniqueId.LoggingHtml());
        }
    }

    private void GetQuality(MicroscopeCalChipDTOItem microscopeCalChipDTOItem)
    {
        Thread.Sleep(3000);

        using var image = ReviewViewModel.GetBrightFieldImage();

        var ret = AlgorithmEngines.Focus(Cache.AlgorithmEngineTypeEnum)
            .Excute(image, Cache.FocusSetting.ToFocusEngineParam(Cache.AlgorithmEngineTypeEnum), HtmlLogUniqueId);
        if (ret.Success == false) throw new AlgorithmException(ret.ErrorMsg);

        microscopeCalChipDTOItem.Quality = ret.Data;
        var filePath = $"{microscopeCalChipDTOItem.FilePath}\\Ecs({microscopeCalChipDTOItem.EcsValue:F3})_Quality({microscopeCalChipDTOItem.Quality:F3})_Guid({HtmlLogUniqueId}).png";

        image.SaveImage(filePath);
        microscopeCalChipDTOItem.FilePath = filePath;
    }

    private bool Save(MicroscopeCalChipDTO dto, CancellationToken cancellationToken) => InvokeSave(update =>
    {
        update(dto);
        update(Cache);

        dto.MicroscopeLensInformation = Cache.LowMicroscopeLensInformation;
        Calibration = dto.Clone();

        ApplicationCookieService.SetCalibration(dto, cancellationToken);
        ApplicationCookieService.SetCache(Cache, cancellationToken);
    });

    public override void UpdateEntryStatus(CalibrationDTOBase calibration, CancellationToken cancellationToken)
    {
        var temp = Guard.IsAssignableToTypeAndReturn<MicroscopeCalChipDTO>(calibration);
        var status = Entry.Status;

        Calibration = temp;

        status.TotalCalibrationCount = 1;
        status.CalibratedCount = Calibration.IsCalibrated ? 1 : 0;
        status.VerifiedCount = Calibration.IsVerified ? 1 : 0;
        status.Details = [];
    }

    #endregion 校准
}