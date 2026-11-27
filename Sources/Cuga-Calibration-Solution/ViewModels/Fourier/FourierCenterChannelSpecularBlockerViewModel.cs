using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Models.Enums.Stage;
using Core.Models.Models;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Status;
using Core.Models.Models.Fourier.CenterChannelFlexibleAperture;
using Core.Models.Models.Fourier.CenterChannelSpecularBlocker;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Core.Models.Models.Microscope.CalChip;
using CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using System.Runtime.CompilerServices;
using System.Text;

namespace CugaCalibration.ViewModels.Fourier;

[IOCAppService(ServiceType = typeof(FourierCenterChannelSpecularBlockerViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class FourierCenterChannelSpecularBlockerViewModel(FourierCenterChannelCommands fourierCenterChannelCommands) : CalibrationViewModelBase<FourierCenterChannelSpecularBlockerCache>
{
    #region 属性

    public override string CalibrateDirectoryName => Cache.ProductivityInformation.ToString();

    public override string CalibrateFileName => Cache.ProductivityInformation.ToString();

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "Select Productivity Information" },
        new() { StepName = "Param" },
        new() { StepName = "Find Shiny Wafer Position" },
        new() { StepName = "Channel 3" }
    ];

    public FourierCenterChannelCommands FourierCenterChannelCommands { get; } = fourierCenterChannelCommands;

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial FourierCenterChannelSpecularBlockerDTO CalibratingItem { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<ProductivityInformationStatus> CalibratingStatuses { get; set; } = [];

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] YRodItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedYRodItem { get; set; } = null;

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] XReflectionPushItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedXReflectionPushItem { get; set; } = null;

    #endregion Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<FourierCenterChannelSpecularBlockerDTO> Reviews { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FourierCenterChannelSpecularBlockerDTO> SelectedReviewItems { get; set; } = [];

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial FourierCenterChannelSpecularBlockerCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial FourierCenterChannelSpecularBlockerDTO[] Calibrations { get; set; } = [];

    [ObservableProperty]
    public partial FourierPupilCameraAlignmentDTO FourierPupilCameraAlignment { get; set; } = new();

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTO FourierCenterChannelFlexibleAperture { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    #endregion 缓存

    #endregion 属性

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        FourierPupilCameraAlignment = ApplicationCookieService.GetCalibration<FourierPupilCameraAlignmentDTO>(cancellationToken);
        FourierCenterChannelFlexibleAperture = ApplicationCookieService.GetCalibration<FourierCenterChannelFlexibleApertureDTO>(cancellationToken);
        MicroscopeCalChip = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);
        YRodItems =
        [
            new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
            .. FourierCenterChannelFlexibleAperture.YRodItems.Select(t => new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>(
                $"{t.AngleMotorAbsoluteValue:0.###}° {t.Step0ROI.ImageROI.Height:0.###}px", t))
        ];
        XReflectionPushItems =
        [
            new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
            new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>($"Coarse {FourierCenterChannelFlexibleAperture.XReflectionCoarsePushItem.Step0ROI.ImageROI.Width:0.###}px", FourierCenterChannelFlexibleAperture.XReflectionCoarsePushItem),
            new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>($"Fine {FourierCenterChannelFlexibleAperture.XReflectionFinePushItem.Step0ROI.ImageROI.Width:0.###}px", FourierCenterChannelFlexibleAperture.XReflectionFinePushItem)
        ];

        Cache = ApplicationCookieService.GetCache<FourierCenterChannelSpecularBlockerCache>(cancellationToken);
        Calibrations = ApplicationCookieService.GetCalibrations<FourierCenterChannelSpecularBlockerDTO>(cancellationToken);

        FourierCenterChannelCommands.Logger = Logger;
        FourierCenterChannelCommands.ImageFileDirectory = ImageFileDirectory;
        FourierCenterChannelCommands.FourierPupilCameraAlignment = FourierPupilCameraAlignment;
        FourierCenterChannelCommands.MicroscopeCalChip = MicroscopeCalChip;
        FourierCenterChannelCommands.Cache = Cache;

        UpdateEntryStatus(Unsafe.As<CalibrationDTOBase[]>(Calibrations), cancellationToken);

        return true;
    }

    protected override async Task<bool> CalibratingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        if (IsDevelopment) FourierCenterChannelCommands.SimulatorDirectoryInformation = SimulatorDirectoryInformation;

        return true;
    }

    protected override async Task<bool> ReviewingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        Reviews =
        [
            .. Calibrations.OrderBy(t => t.ProductivityInformation)
        ];

        foreach (var review in Reviews)
        {
            review.Channel3Item.Review();
            review.Channel3Item.ReviewCIB();
        }

        if (IsDevelopment) FourierCenterChannelCommands.SimulatorDirectoryInformation = SimulatorDirectoryInformation;

        return Reviews.Count > 0;
    }

    protected override async Task<bool> PreviousingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 0:
                return true;

            case 1:
                return true;

            case 2:
                return true;

            case 3:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition), Cache.Item.CalChipSiteModelEnum);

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
                CalibratingItem.Dispose();
                CalibratingItem = new FourierCenterChannelSpecularBlockerDTO
                {
                    ProductivityInformation = Cache.ProductivityInformation
                };

                Cache.Item.CalChipSiteModelEnum = CalChipSiteModelEnum.ShinyWaferModel;

                return true;

            case 1:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.FindBFMachinePosition != Point.Origin
                        ? Cache.Item.FindBFMachinePosition
                        : MicroscopeCalChip.GetBFMachinePosition(Cache.Item.CalChipSiteModelEnum)), Cache.Item.CalChipSiteModelEnum);

                return true;

            case 2:
                return true;

            case 3:
                DialogWindowProvider.ShowDialog($"{Name} {CalibrateDirectoryName} Ok!");

                return true;

            default:
                return false;
        }
    }

    protected override async Task<bool> CancelingAsync()
    {
        await base.CancelingAsync().ConfigureAwait(false);

        FourierPupilCameraAlignment.Dispose();
        FourierCenterChannelFlexibleAperture.Dispose();
        
        CalibratingItem.Dispose();
        foreach (var review in Reviews) review.Dispose();
        foreach (var calibration in Calibrations) calibration.Dispose();

        if (IsDevelopment)
        {
            FourierViewModel.UseSimulatorImage(null);
            CIBViewModel.UseSimulatorImages(null);
        }

        return true;
    }

    #endregion 控制校准业务

    #region 校准

    [RelayCommand(IncludeCancelCommand = true)]
    private Task<bool> Step0Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            if (FourierPupilCameraAlignment.IsOk == false)
            {
                const string comment = "Fourier Pupil Camera Alignment is not calibrated!";
                Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, new HtmlComment(comment), HtmlLogUniqueId.LoggingHtml());
                DialogWindowProvider.ShowDialog(comment, DialogButtonsEnum.OK, DialogIconEnum.Error);

                return false;
            }

            if (FourierCenterChannelFlexibleAperture.IsOk == false)
            {
                const string comment = "Fourier Center Channel Flexible Aperture is not calibrated!";
                Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, new HtmlComment(comment), HtmlLogUniqueId.LoggingHtml());
                DialogWindowProvider.ShowDialog(comment, DialogButtonsEnum.OK, DialogIconEnum.Error);

                return false;
            }

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.OpticsMagTypeProductivityInformations.Contains(Cache.ProductivityInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task<bool> Step1Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                Cache.Item.ScanLength
            }), HtmlLogUniqueId.LoggingHtml());

            LaserViewModel.ToggleOpticsMagType(Cache.ProductivityInformation);
            OpticsViewModel.SetOpticsConfiguration(Cache.Item.OpticsConfiguration);

            return ApplicationCookie.MicroscopeLensInformations.Contains(Cache.Item.MicroscopeLensInformation)
                   && ApplicationCookie.LaserLightInformations.Contains(Cache.Item.LaserLightInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task<bool> Step2Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Guard.IsEqualTo(Cache.Item.MicroscopeLensInformation, MicroscopeViewModel.GetCurrentMicroscopeLensInformation());

            StageViewModel.SetAbsoluteStageTheta(0d);
            Cache.Item.FindBFMachinePosition = StageViewModel.GetMachineStagePosition();

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                Cache.Item.ScanLength,
                Cache.Item.CalChipSiteModelEnum,
                Cache.Item.FindBFMachinePosition
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task<bool> Step3Async(CancellationToken cancellationToken) => InvokeCalibrateAsync(async () =>
    {
        if (IsDevelopment) FourierCenterChannelCommands.SimulatorDirectoryInformation = SimulatorDirectoryInformation;
        FourierCenterChannelCommands.ImageFileDirectory = ImageFileDirectory;

        var isSuccess = await FourierCenterChannelCommands.InvokeCalibrateAsync(
            CalibratingItem.Channel3Item,
            SelectedXReflectionPushItem,
            SelectedYRodItem,
            true,
            true,
            HtmlLogUniqueId,
            cancellationToken).ConfigureAwait(false);

        CalibratingItem.IsCalibrated = isSuccess;
        Guard.IsTrue(Save([CalibratingItem], cancellationToken));

        return isSuccess;
    });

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
            Guard.IsTrue(ApplicationCookie.LaserLightInformations.Contains(Cache.VerifyLaserLightInformation));

            var errorMessageStringBuilder = new StringBuilder();
            foreach (var selectedReviewItem in selectedReviewItems.OrderBy(t => t.ProductivityInformation))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var title = selectedReviewItem.ProductivityInformation.ToString();

                Cache.ProductivityInformation = selectedReviewItem.ProductivityInformation;

                Logger.LogHtmlInformation(title, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                selectedReviewItem.IsVerified = false;
                if (selectedReviewItem.IsCalibrated)
                {
                    if (IsDevelopment) FourierCenterChannelCommands.SimulatorDirectoryInformation = SimulatorDirectoryInformation;
                    FourierCenterChannelCommands.ImageFileDirectory = ImageFileDirectory;

                    var isSuccess = await FourierCenterChannelCommands.InvokeVerifyAsync(
                        selectedReviewItem.Channel3Item,
                        true,
                        true,
                        HtmlLogUniqueId,
                        cancellationToken).ConfigureAwait(false);

                    selectedReviewItem.IsVerified = isSuccess && Math.Abs(selectedReviewItem.Channel3Item.ExtinctionRatio) <= Cache.ExtinctionRatioThreshold;
                }

                var item = selectedReviewItem.Channel3Item;
                Logger.LogHtmlInformation("Channel3 ROI", HtmlHeaderLevelEnum.Header4, new HtmlQuote(item.ToHtmlAnonymous()), HtmlLogUniqueId.LoggingHtml());

                var htmlQuote = new HtmlQuote(new
                {
                    item.Step0CIBImageAverageValue,
                    item.Step1CIBImageAverageValue,
                    item.ExtinctionRatio
                });

                if (selectedReviewItem.IsVerified)
                    Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header4, htmlQuote, HtmlLogUniqueId.LoggingHtml());
                else
                    Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header4, htmlQuote, HtmlLogUniqueId.LoggingHtml());

                if (selectedReviewItem.IsOk == false) errorMessageStringBuilder.AppendLine($"{title}: Error");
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
        }).ConfigureAwait(false);
    }

    private bool Save(IReadOnlyList<FourierCenterChannelSpecularBlockerDTO> dtos, CancellationToken cancellationToken) => InvokeSave(update =>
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
        var temps = Guard.IsAssignableToTypeAndReturn<FourierCenterChannelSpecularBlockerDTO[]>(calibrations);
        var status = Entry.Status;

        CalibratingStatuses =
        [
            .. ApplicationCookie.OpticsMagTypeProductivityInformations.Select(t => new ProductivityInformationStatus { SelectedItem = t, IsCalibrated = false })
        ];

        Calibrations =
        [
            .. temps
                .Where(t => ApplicationCookie.OpticsMagTypeProductivityInformations.Contains(t.ProductivityInformation))
                .DistinctBy(t => t.ProductivityInformation)
                .Select(t =>
                {
                    CalibratingStatuses.Single(tt => tt.SelectedItem == t.ProductivityInformation).IsCalibrated = t.IsCalibrated;

                    return t;
                })
        ];

        status.TotalCalibrationCount = ApplicationCookie.OpticsMagTypeProductivityInformations.Count;
        status.CalibratedCount = Calibrations.Count(t => t.IsCalibrated);
        status.VerifiedCount = Calibrations.Count(t => t.IsVerified);
        status.Details =
        [
            .. ApplicationCookie.OpticsMagTypeProductivityInformations.Select(productivityInformation =>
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