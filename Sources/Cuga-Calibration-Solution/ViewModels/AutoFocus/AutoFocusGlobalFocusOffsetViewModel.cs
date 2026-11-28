using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models.Enums.Stage;
using Core.Models.Models;
using Core.Models.Models.AutoFocus.GlobalFocusOffset;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Status;
using Core.Models.Models.Microscope.CalChip;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using System.Runtime.CompilerServices;
using System.Text;

namespace CugaCalibration.ViewModels.AutoFocus;

[IOCAppService(ServiceType = typeof(AutoFocusGlobalFocusOffsetViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class AutoFocusGlobalFocusOffsetViewModel : CalibrationViewModelBase<AutoFocusGlobalFocusOffsetCache>
{
    #region 属性

    public override string CalibrateDirectoryName => Cache.ProductivityInformation.ToString();

    public override string CalibrateFileName => Cache.ProductivityInformation.ToString();

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "Select Productivity" },
        new() { StepName = "Image Param" },
        new() { StepName = "Find RTFC Position" },
        new() { StepName = "GFO" }
    ];

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial AutoFocusGlobalFocusOffsetDTO CalibratingItem { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<ProductivityInformationStatus> CalibratingStatuses { get; set; } = [];

    #endregion Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<AutoFocusGlobalFocusOffsetDTO> Reviews { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<AutoFocusGlobalFocusOffsetDTO> SelectedReviewItems { get; set; } = [];

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial AutoFocusGlobalFocusOffsetCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial AutoFocusGlobalFocusOffsetDTO[] Calibrations { get; set; } = [];

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    #endregion 缓存

    #endregion 属性

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        MicroscopeCalChip = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);

        Cache = ApplicationCookieService.GetCache<AutoFocusGlobalFocusOffsetCache>(cancellationToken);
        Calibrations = ApplicationCookieService.GetCalibrations<AutoFocusGlobalFocusOffsetDTO>(cancellationToken);

        UpdateEntryStatus(Unsafe.As<CalibrationDTOBase[]>(Calibrations), cancellationToken);

        return true;
    }

    protected override async Task<bool> CalibratingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        return true;
    }

    protected override async Task<bool> ReviewingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        Reviews =
        [
            .. Calibrations
                .Select(t => t.Clone())
                .OrderBy(t => t.ProductivityInformation)
        ];

        return Reviews.Count > 0;
    }

    protected override async Task<bool> NextingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 0:
                Cache.OriginAFMotor = AfViewModel.GetDarkFieldAutoFocusMotorAbsoluteValue();
                Cache.OriginRelayMotor = OpticsViewModel.GetRelayMotorAbsoluteValue(Cache.ProductivityInformation.OpticsIlluminationModeEnum);
                return true;
            case 1:
                Cache.Item.RTFCBrightFieldMachinePosition = MicroscopeCalChip.DSWBrightFieldMachineAffinePosition;
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                //StageViewModel.SetAbsoluteStageTheta(MicroscopeCalChip.DSWAlignmentDegree);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(MicroscopeCalChip.DSWBrightFieldMachineAffinePosition), Cache.CalChipSiteModelEnum);

                return true;
            case 2:
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.RTFCBrightFieldMachinePosition), Cache.CalChipSiteModelEnum);

                return true;

            case 3:
                DialogWindowProvider.ShowDialog($"{Name} {CalibrateDirectoryName} Ok!");

                return true;

            default:
                return false;
        }
    }

    protected override async Task<bool> PreviousingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        switch (CalibrationStepIndex)
        {
            case 0:
                return true;

            case 1:
                return true;

            case 2:
                return true;

            case 3:
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.RTFCBrightFieldMachinePosition), Cache.CalChipSiteModelEnum);

                return true;

            default:
                return false;
        }
    }

    #endregion 控制校准业务

    #region 校准

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step0Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.ProductivityInformations.Contains(Cache.ProductivityInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step1Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous())
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.MicroscopeLensInformations.Contains(Cache.Item.MicroscopeLensInformation)
                   && ApplicationCookie.LaserLightInformations.Contains(Cache.Item.LaserLightInformation)
                   && ApplicationCookie.CIBInformations.Contains(Cache.Item.CIBInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step2Async(CancellationToken cancellationToken)
    {
        Cache.Item.RTFCBrightFieldMachinePosition = StageViewModel.GetMachineStagePosition();
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.Item.RTFCBrightFieldMachinePosition
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step3Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            Guard.IsEqualTo(Cache.Item.MicroscopeLensInformation, MicroscopeViewModel.GetCurrentMicroscopeLensInformation());

            var detectImageDirectory = ImageFileDirectory;

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.Item.MicroscopeLensInformation,
                Cache.ProductivityInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous()),
                Cache.CalChipSiteModelEnum,
                Position = Cache.Item.RTFCBrightFieldMachinePosition,
                detectImageDirectory
            }), HtmlLogUniqueId.LoggingHtml());

            try
            {
                CalibratingItem = new AutoFocusGlobalFocusOffsetDTO
                {
                    ProductivityInformation = Cache.ProductivityInformation,
                    CalChipSiteModelEnum = Cache.CalChipSiteModelEnum
                };

                var rtfcResultDTO = await CIBViewModel.RuntimeAFCalibrationAsync(
                    Cache.ProductivityInformation,
                    Cache.CalChipSiteModelEnum,
                    StageCoordinateSystemEnum.Machine,
                    StageViewModel.DarkFieldToMachinePosition(StageViewModel.MachineToBrightFieldPosition(Cache.Item.RTFCBrightFieldMachinePosition)),
                    800,
                    Cache.Item.CIBInformation,
                    Cache.Item.OpticsConfiguration,
                    Cache.Item.CIBConfiguration,
                    Cache.Item.LaserLightInformation,
                    detectImageDirectory,
                    HtmlLogUniqueId,
                    cancellationToken);

                CalibratingItem.RuntimeAfCalibrationResultDTO = rtfcResultDTO;
                CalibratingItem.IsCalibrated = true;
                Guard.IsTrue(Save([CalibratingItem], cancellationToken));
                return true;
            }
            finally
            {
                // OpticsViewModel.SetRelayMotorAbsoluteValue(Cache.ProductivityInformation.OpticsIlluminationModeEnum, Cache.OriginRelayMotor);
                AfViewModel.SetDarkFieldAutoFocusMotorAbsoluteValue(Cache.OriginAFMotor);
            }
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task VerifyAsync(CancellationToken cancellationToken)
    {
        var selectedReviewItems = SelectedReviewItems.ToList();

        if (selectedReviewItems.Count == 0)
        {
            DialogWindowProvider.ShowDialog("Please select a review item!", DialogButtonsEnum.OK, DialogIconEnum.Warning);
            return;
        }

        await InvokeVerifyAsync(async () =>
        {
            var errorMessageStringBuilder = new StringBuilder();
            try
            {
                foreach (var selectedReviewItem in selectedReviewItems.OrderBy(t => t.ProductivityInformation))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var title = selectedReviewItem.ProductivityInformation.ToString();

                    Cache.ProductivityInformation = selectedReviewItem.ProductivityInformation;

                    Logger.LogHtmlInformation(title, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                    Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
                    {
                        Cache.ProductivityInformation,
                        Cache.QualityThreshold,
                        Cache.Item.RTFCBrightFieldMachinePosition,
                        selectedReviewItem.CalChipSiteModelEnum,
                        CalibrationRTFCResult = new HtmlQuote(selectedReviewItem.RuntimeAfCalibrationResultDTO.ToHtmlAnonymous())
                    }), HtmlLogUniqueId.LoggingHtml());

                    await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                    //StageViewModel.SetAbsoluteStageTheta(MicroscopeCalChip.DSWAlignmentDegree);
                    StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.RTFCBrightFieldMachinePosition), Cache.CalChipSiteModelEnum);

                    selectedReviewItem.IsVerified = false;
                    var globalFocusOffsetDTO = selectedReviewItem.Clone();

                    if (globalFocusOffsetDTO.RuntimeAfCalibrationResultDTO.IsAFServo)
                        AfViewModel.SetDarkField(globalFocusOffsetDTO.CalChipSiteModelEnum, globalFocusOffsetDTO.RuntimeAfCalibrationResultDTO.ECSValue, globalFocusOffsetDTO.RuntimeAfCalibrationResultDTO.MotorValue);
                    else
                        ThrowHelper.ThrowNotSupportedException("Relay Servo is not supported.");
                    // OpticsViewModel.SetRelayMotorAbsoluteValue(Cache.ProductivityInformation.OpticsIlluminationModeEnum, globalFocusOffsetDTO.RuntimeAfCalibrationResultDTO.MotorValue);

                    using var darkFieldImageDto = await CIBViewModel.GetPMTImageAsync(
                        globalFocusOffsetDTO.ProductivityInformation,
                        StageCoordinateSystemEnum.Bright,
                        StageViewModel.MachineToBrightFieldPosition(Cache.Item.RTFCBrightFieldMachinePosition),
                        Cache.Item.ImageWidth,
                        Cache.Item.CIBInformation,
                        (true, null),
                        (false, Cache.Item.OpticsConfiguration),
                        (false, Cache.Item.CIBConfiguration),
                        (false, Cache.Item.LaserLightInformation),
                        false,
                        cancellationToken,
                        isCustomAFParam: true);

                    var darkFieldFilePath = $"{ImageFileDirectory}\\Verify_({globalFocusOffsetDTO.ProductivityInformation})_Guid({HtmlLogUniqueId}).jpg";
                    darkFieldImageDto.Image.SaveImage(darkFieldFilePath);

                    var verifyQuality = CalibrationAlgorithmService.GetDarkFieldQuality(darkFieldImageDto.Image, HtmlLogUniqueId);
                    selectedReviewItem.RuntimeAfCalibrationResultDTO.DarkFieldFilePath = darkFieldFilePath;

                    if (selectedReviewItem.IsCalibrated) selectedReviewItem.IsVerified = Math.Abs(verifyQuality - selectedReviewItem.RuntimeAfCalibrationResultDTO.DarkFieldQuality) < Cache.QualityThreshold;

                    var htmlBullet = new HtmlBullet(new
                    {
                        CalibrationQuality = selectedReviewItem.RuntimeAfCalibrationResultDTO.DarkFieldQuality,
                        VerifyQuality = verifyQuality,
                        HtmlTab = new HtmlTab(new
                        {
                            Image = new HtmlImage(darkFieldFilePath, htmlImageOverlays: [new HtmlImageCrossOverlay(true)])
                        })
                    });

                    if (selectedReviewItem.IsOk)
                        Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                    else
                    {
                        errorMessageStringBuilder.AppendLine($"{title}: Error");
                        Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                    }
                }

                Guard.IsTrue(Save(selectedReviewItems, cancellationToken));

                var result = selectedReviewItems.All(t => t.IsOk);

                DialogWindowProvider.ShowDialog($"""
                                                 Verify : {(result ? "OK" : "Failed")}
                                                 {errorMessageStringBuilder}
                                                 """,
                    DialogButtonsEnum.OK,
                    result ? DialogIconEnum.Information : DialogIconEnum.Warning);

                return result;
            }
            finally
            {
                // OpticsViewModel.SetRelayMotorAbsoluteValue(Cache.ProductivityInformation.OpticsIlluminationModeEnum, Cache.OriginRelayMotor);
                AfViewModel.SetDarkFieldAutoFocusMotorAbsoluteValue(Cache.OriginAFMotor);
            }
        }).ConfigureAwait(false);
    }

    private bool Save(IReadOnlyList<AutoFocusGlobalFocusOffsetDTO> dtos, CancellationToken cancellationToken) => InvokeSave(update =>
    {
        update(Cache);

        foreach (var dto in dtos)
        {
            update(dto);
            Calibrations =
            [
                dto.Clone(),
                .. Calibrations.Where(t => t.ProductivityInformation != dto.ProductivityInformation)
            ];
        }

        ApplicationCookieService.SetCalibrations(Calibrations, cancellationToken);
        ApplicationCookieService.SetCache(Cache, cancellationToken);
    });

    public override void UpdateEntryStatus(CalibrationDTOBase[] calibrations, CancellationToken cancellationToken)
    {
        var temp = Guard.IsAssignableToTypeAndReturn<AutoFocusGlobalFocusOffsetDTO[]>(calibrations);
        var status = Entry.Status;

        CalibratingStatuses =
        [
            .. ApplicationCookie.ProductivityInformations.Select(t => new ProductivityInformationStatus { SelectedItem = t, IsCalibrated = false })
        ];

        Calibrations =
        [
            .. temp
                .Where(t => ApplicationCookie.ProductivityInformations.Contains(t.ProductivityInformation))
                .DistinctBy(t => t.ProductivityInformation)
                .Select(t =>
                {
                    CalibratingStatuses.Single(tt => tt.SelectedItem == t.ProductivityInformation).IsCalibrated = t.IsCalibrated;

                    return t;
                })
        ];

        status.TotalCalibrationCount = ApplicationCookie.ProductivityInformations.Count;
        status.CalibratedCount = Calibrations.Count(t => t.IsCalibrated);
        status.VerifiedCount = Calibrations.Count(t => t.IsVerified);
        status.Details =
        [
            .. ApplicationCookie.ProductivityInformations.Select(productivityInformation =>
            {
                var item = Calibrations.SingleOrDefault(t => t.ProductivityInformation == productivityInformation);

                return new CalibrationViewModelStatus.Detail(
                    productivityInformation.ToString(),
                    item?.IsCalibrated,
                    item?.IsVerified);
            })
        ];
    }

    #endregion 校准
}