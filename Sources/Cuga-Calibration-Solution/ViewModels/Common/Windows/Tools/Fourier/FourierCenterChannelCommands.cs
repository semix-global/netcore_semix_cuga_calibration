using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Stage;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Pattern;
using Core.Models.Models.Fourier.CenterChannelFlexibleAperture;
using Core.Models.Models.Fourier.CenterChannelSpecularBlocker;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Core.Models.Models.Microscope.CalChip;
using Core.Models.Models.Setting;
using CugaCalibration.ViewModels.Common.Windows.Tools.Alignment;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM.Providers;
using System.IO;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

[IOCAppService(ServiceType = typeof(FourierCenterChannelCommands), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class FourierCenterChannelCommands(
    StageViewModel stageViewModel,
    AfViewModel afViewModel,
    MicroscopeViewModel microscopeViewModel,
    CIBViewModel cibViewModel,
    OpticsViewModel opticsViewModel,
    LaserViewModel laserViewModel,
    FourierViewModel fourierViewModel,
    IDialogWindowProvider dialogWindowProvider,
    CalibrationSetting calibrationSetting,
    ApplicationCookie applicationCookie,
    AlignmentUserControlViewModel alignmentUserControlViewModel,
    ILogger<FourierCenterChannelCommands> logger,
    IHostEnvironment hostEnvironment) : ObservableObject
{
    public AlignmentUserControlViewModel AlignmentUserControlViewModel { get; } = alignmentUserControlViewModel;

    public bool IsDevelopment { get; } = hostEnvironment.IsDevelopment();

    [ObservableProperty]
    public partial ApplicationCookie.SimulatorDirectoryInformation SimulatorDirectoryInformation { get; set; } = new();

    public ILogger Logger { get; set; } = logger;

    public Func<string> ImageFileDirectoryFunc { get; set; } = () => string.Empty;

    [ObservableProperty]
    public partial FourierPupilCameraAlignmentDTO FourierPupilCameraAlignment { get; set; } = new();

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTO FourierCenterChannelFlexibleAperture { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial FourierCenterChannelSpecularBlockerCache Cache { get; set; } = new();

    #region 界面选择挡杆

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] YRodItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedYRodItem { get; set; } = null;

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] XReflectionPushItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedXReflectionPushItem { get; set; } = null;

    [ObservableProperty]
    public partial KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>[] XDiffractionPushItems { get; set; } = [];

    [ObservableProperty]
    public partial FourierCenterChannelFlexibleApertureDTOItem? SelectedXDiffractionPushItem { get; set; } = null;

    #endregion

    private void GuardCalibrationIsOk()
    {
        Guard.IsTrue(FourierPupilCameraAlignment.IsOk, $"{nameof(FourierPupilCameraAlignment)} is Empty or not verify.");
        Guard.IsTrue(FourierCenterChannelFlexibleAperture.IsOk, $"{nameof(FourierCenterChannelFlexibleAperture)} is Empty or not verify.");
        Guard.IsTrue(MicroscopeCalChip.IsOk, $"{nameof(MicroscopeCalChip)} is Empty or not verify.");
    }

    public void Initialize()
    {
        GuardCalibrationIsOk();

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
        XDiffractionPushItems =
        [
            new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>("None", null),
            new KeyValuePair<string, FourierCenterChannelFlexibleApertureDTOItem?>($"Diffraction {FourierCenterChannelFlexibleAperture.XDiffractionPushItem.Step0ROI.ImageROI.Width:0.###}px", FourierCenterChannelFlexibleAperture.XDiffractionPushItem)
        ];
    }

    public async Task InitializeOpticsAsync(CancellationToken cancellationToken)
    {
        GuardCalibrationIsOk();
        
        laserViewModel.ToggleOpticsMagType(Cache.ProductivityInformation);
        opticsViewModel.SetOpticsConfiguration(Cache.Item.OpticsConfiguration);
        await microscopeViewModel.SwitchMicroscopeLensInformationNotAutoFocusAsync(Cache.Item.MicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public async Task AlignmentAsync(
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken)
    {
        await Task.Run(async () =>
        {
            GuardCalibrationIsOk();

            dialogWindowProvider.ShowDialog($"Current Productivity: {Cache.ProductivityInformation}, CalChip: {Cache.Item.CalChipSiteModelEnum}. Do you want to align?", DialogButtonsEnum.OK, DialogIconEnum.Question);

            AlignmentUserControlViewModel.CalChipSiteModelEnum = Cache.Item.CalChipSiteModelEnum;
            AlignmentUserControlViewModel.ProductivityInformation = Cache.ProductivityInformation;

            if (dialogWindowProvider.TryShowDialog("Yes: use dark field alignment? No: to use bright field alignment?",
                    out var dialogResult,
                    DialogButtonsEnum.YesNo,
                    DialogIconEnum.Question) == true && dialogResult == DialogResultEnum.Yes) AlignmentUserControlViewModel.IsDarkFieldAlignment = true;
            else AlignmentUserControlViewModel.IsDarkFieldAlignment = false;

            await AlignmentUserControlViewModel.AlignmentAsync(cancellationToken).ConfigureAwait(false);

            await InitializeOpticsAsync(cancellationToken).ConfigureAwait(false);

            stageViewModel.SetBrightFieldAbsoluteStageXy(stageViewModel.MachineToBrightFieldPosition(
                Cache.Item.FindBFMachinePosition != Point.Origin
                    ? Cache.Item.FindBFMachinePosition
                    : MicroscopeCalChip.GetBFMachinePosition(Cache.Item.CalChipSiteModelEnum)), Cache.Item.CalChipSiteModelEnum);

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
            {
                AlignmentUserControlViewModel.CalChipSiteModelEnum,
                AlignmentUserControlViewModel.IsDarkFieldAlignment,
                AlignmentResult = new HtmlQuote(AlignmentUserControlViewModel.AlignmentResult)
            }), htmlLogUniqueId.LoggingHtml());
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> InvokeCalibrateAsync(
        FourierCenterChannelSpecularBlockerDTOItem item,
        bool isHome,
        bool isBlocker,
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken,
        bool isDiagnosis = false)
    {
        GuardCalibrationIsOk();

        Guard.IsTrue(isHome || isBlocker, $"At least one of {nameof(isHome)} or {nameof(isBlocker)} must be true.");

        if (isBlocker)
        {
            if (isDiagnosis)
            {
                Guard.IsTrue(SelectedXReflectionPushItem is not null || SelectedXDiffractionPushItem is not null || SelectedYRodItem is not null, "Select at least one X reflection push, X diffraction push or Y rod.");
            }
            else
            {
                Guard.IsTrue(SelectedXReflectionPushItem is not null || SelectedYRodItem is not null, "Select at least one X reflection push or Y rod.");
            }
        }

        if (isDiagnosis == false) Guard.IsNull(SelectedXDiffractionPushItem);

        var detectImageDirectory = ImageFileDirectoryFunc.Invoke();

        var fourierPupilCameraAlignmentItem = FourierPupilCameraAlignment.Channel3Item;
        var configuration = fourierViewModel.GetMotorConfiguration();

        Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            Cache.ProductivityInformation,
            Cache.Item.MicroscopeLensInformation,
            Cache.Item.LaserLightInformation,
            OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
            Cache.Item.ScanLength,
            Cache.Item.CalChipSiteModelEnum,
            Cache.Item.FindBFMachinePosition,
            fourierPupilCameraAlignmentItem.ROI.ImageROI,
            YRodAngle = SelectedYRodItem?.AngleMotorAbsoluteValue,
            XReflectionPushKind = SelectedXReflectionPushItem?.CenterChannelMotionKindEnum,
            XDiffractionPushKind = SelectedXDiffractionPushItem?.CenterChannelMotionKindEnum,
            configuration.CenterReflectionPushMinMotorAbsoluteValue,
            configuration.CenterReflectionPushMaxMotorAbsoluteValue,
            configuration.CenterDiffractionPushMinMotorAbsoluteValue,
            configuration.CenterDiffractionPushMaxMotorAbsoluteValue,
            configuration.CenterXMinMotorAbsoluteValue,
            configuration.CenterXMaxMotorAbsoluteValue,
            detectImageDirectory
        }), htmlLogUniqueId.LoggingHtml());

        Guard.IsNotNullOrWhiteSpace(fourierPupilCameraAlignmentItem.ROIFourierImageFilePath);
        Guard.IsTrue(fourierPupilCameraAlignmentItem.ROI.ImageROI is { Width: > 0d, Height: > 0d });

        await microscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
        var bfPosition = stageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition);
        var startCurrentBFPosition = cibViewModel.GetCIBInformationPosition(
            StageCoordinateSystemEnum.Dark,
            Cache.ProductivityInformation,
            calibrationSetting.SettingCommonParam.MainCIBInformation,
            bfPosition,
            Cache.Item.MicroscopeLensInformation);

        stageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(startCurrentBFPosition, Cache.Item.CalChipSiteModelEnum);
        afViewModel.ToggleDarkFieldEnable(true);

        try
        {
            var isSuccessHome = isHome == false;
            if (isHome)
            {
                try
                {
                    item.Reset();

                    fourierViewModel.Home(3);

                    Grab(0);

                    if (isBlocker == false) item.Review();

                    isSuccessHome = true;
                }
                finally
                {
                    if (isSuccessHome) Logger.LogHtmlInformation("Image", HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                    else Logger.LogHtmlError("Image", HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                }
            }

            var isSuccessBlocker = isBlocker == false;
            if (isBlocker)
            {
                try
                {
                    await item.CalibratingAsync(
                        SelectedXReflectionPushItem,
                        SelectedXDiffractionPushItem,
                        SelectedYRodItem,
                        (configuration.CenterReflectionPushMinMotorAbsoluteValue, configuration.CenterReflectionPushMaxMotorAbsoluteValue),
                        (configuration.CenterDiffractionPushMinMotorAbsoluteValue, configuration.CenterDiffractionPushMaxMotorAbsoluteValue),
                        (configuration.CenterXMinMotorAbsoluteValue, configuration.CenterXMaxMotorAbsoluteValue),
                        cancellationToken).ConfigureAwait(false);

                    Guard.IsEqualTo(item.XReflectionPushROI.IsSelected, SelectedXReflectionPushItem is not null);
                    fourierViewModel.SetChannel3XReflectionPush(item.XReflectionPushROI.IsSelected
                        ? item.XReflectionPushROI.MotorAbsoluteValue
                        : 0d);

                    if (isDiagnosis == false)
                    {
                        Guard.IsFalse(item.XDiffractionPushROI.IsSelected);
                        Guard.IsEqualTo(item.XDiffractionPushROI.MotorAbsoluteValue, 0d);
                    }

                    Guard.IsEqualTo(item.XDiffractionPushROI.IsSelected, SelectedXDiffractionPushItem is not null);
                    fourierViewModel.SetChannel3XDiffractionPush(item.XDiffractionPushROI.IsSelected
                        ? item.XDiffractionPushROI.MotorAbsoluteValue
                        : 0d);

                    Guard.IsEqualTo(item.YRodROI.IsSelected, SelectedYRodItem is not null);
                    fourierViewModel.SetChannel3XTurntable(
                        item.YRodROI.IsSelected ? item.YRodROI.AngleMotorAbsoluteValue : 0d,
                        item.YRodROI.IsSelected ? item.YRodROI.MotorAbsoluteValue : 0d);

                    Grab(1);

                    item.Review();

                    isSuccessBlocker = true;
                }
                finally
                {
                    if (isSuccessBlocker) Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                    else Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, new HtmlQuote(item.ToHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                }
            }

            return isSuccessHome && isSuccessBlocker;
        }
        finally
        {
            stageViewModel.SetBrightFieldAbsoluteStageXy(bfPosition, Cache.Item.CalChipSiteModelEnum);
        }

        void Grab(int stepIndex)
        {
            if (IsDevelopment) fourierViewModel.UseSimulatorImage(Path.Combine(GetSimulatorDirectoryPath(), $"Channel3_Step{stepIndex}.jpg"));

            using var bitmapImage = fourierViewModel.GetImage(
                Cache.ProductivityInformation,
                startCurrentBFPosition,
                Cache.Item.ScanLength,
                3,
                (false, Cache.Item.LaserLightInformation),
                false);
            var imageFilePath = Path.Combine(detectImageDirectory, "Channel3", $"Step{stepIndex}_Fourier_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
            DirectoryHelper.CreateFileDirectoryIfNotExists(imageFilePath);
            bitmapImage.SaveImage(imageFilePath);
            var roiFourierImageFilePath = Path.Combine(Path.GetDirectoryName(imageFilePath) ?? string.Empty, $"{Path.GetFileNameWithoutExtension(imageFilePath)}_ROI_{fourierPupilCameraAlignmentItem.ROI.ImageROI}{Path.GetExtension(imageFilePath)}");

            using var roiBitmapImageDrawable = bitmapImage.ToROI(fourierPupilCameraAlignmentItem.ROI.ImageROI);
            roiBitmapImageDrawable.SaveImage(roiFourierImageFilePath);

            switch (stepIndex)
            {
                case 0:
                    item.Step0FourierImageFilePath = roiFourierImageFilePath;

                    break;

                case 1:
                    item.Step1FourierImageFilePath = roiFourierImageFilePath;

                    break;

                default:
                    ThrowHelper.ThrowArgumentOutOfRangeException(nameof(stepIndex));

                    break;
            }
        }
    }

    public async Task<bool> InvokeVerifyAsync(
        FourierCenterChannelSpecularBlockerDTOItem[] items,
        bool isHome,
        bool isBlocker,
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken,
        bool isMoveRods = false,
        bool isDiagnosis = false)
    {
        GuardCalibrationIsOk();

        Guard.IsTrue(isHome || isBlocker, $"At least one of {nameof(isHome)} or {nameof(isBlocker)} must be true.");

        if (isBlocker)
        {
            foreach (var item in items)
            {
                if (isDiagnosis)
                {
                    Guard.IsTrue(item.YRodROI.IsSelected || item.XReflectionPushROI.IsSelected || item.XDiffractionPushROI.IsSelected, "Select at least one X reflection push, X diffraction push or Y rod.");
                }
                else
                {
                    Guard.IsTrue(item.YRodROI.IsSelected || item.XReflectionPushROI.IsSelected, "Select at least one X reflection push or Y rod.");
                }
            }
        }

        var detectImageDirectory = ImageFileDirectoryFunc.Invoke();
        CIBInformation[] cibInformations =
        [
            applicationCookie.CIBInformations.Single(t => t.PMTId == Cache.VerifyCIBPMTId && t.ChannelId == 3)
        ];

        Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
        {
            Cache.ProductivityInformation,
            Cache.VerifyLaserLightInformation,
            VerifyCIBConfiguration = new HtmlQuote(Cache.VerifyCIBConfiguration.ToHtmlAnonymous()),
            Cache.VerifyCIBPMTId,
            Cache.VerifyImageWidth,
            Cache.ExtinctionRatioThreshold,
            Cache.Item.MicroscopeLensInformation,
            Cache.Item.LaserLightInformation,
            OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
            Cache.Item.ScanLength,
            Cache.Item.CalChipSiteModelEnum,
            Cache.Item.FindBFMachinePosition,
            CIBInformations = new HtmlTable([.. cibInformations.Select(t => t.ToHtmlAnonymous())])
        }), htmlLogUniqueId.LoggingHtml());

        await microscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
        var bfPosition = stageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition);
        var startCurrentBFPosition = cibViewModel.GetCIBInformationPosition(
            StageCoordinateSystemEnum.Dark,
            Cache.ProductivityInformation,
            cibInformations.First(),
            bfPosition,
            Cache.Item.MicroscopeLensInformation);

        stageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(startCurrentBFPosition, Cache.Item.CalChipSiteModelEnum);
        afViewModel.ToggleDarkFieldEnable(true);

        Logger.LogHtmlInformation("Action", HtmlHeaderLevelEnum.Header4, htmlLogUniqueId.LoggingHtml());

        try
        {
            var isSuccessHome = isHome == false;
            if (isHome)
            {
                try
                {
                    foreach (var item in items) item.ResetCIB();

                    if (isMoveRods == false) fourierViewModel.Home(3);

                    await GrabAsync(0).ConfigureAwait(false);

                    isSuccessHome = true;
                }
                finally
                {
                    foreach (var item in items)
                    {
                        if (isSuccessHome) Logger.LogHtmlInformation("Channel3 Image", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                        else Logger.LogHtmlError("Channel3 Image", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                    }
                }
            }

            var isSuccessBlocker = isBlocker == false;
            if (isBlocker)
            {
                try
                {
                    if (isMoveRods == false)
                    {
                        foreach (var item in items)
                        {
                            fourierViewModel.SetChannel3XReflectionPush(item.XReflectionPushROI.IsSelected
                                ? item.XReflectionPushROI.MotorAbsoluteValue
                                : 0d);

                            if (isDiagnosis == false)
                            {
                                Guard.IsFalse(item.XDiffractionPushROI.IsSelected);
                                Guard.IsEqualTo(item.XDiffractionPushROI.MotorAbsoluteValue, 0d);
                            }

                            fourierViewModel.SetChannel3XDiffractionPush(item.XDiffractionPushROI.IsSelected
                                ? item.XDiffractionPushROI.MotorAbsoluteValue
                                : 0d);

                            fourierViewModel.SetChannel3XTurntable(
                                item.YRodROI.IsSelected ? item.YRodROI.AngleMotorAbsoluteValue : 0d,
                                item.YRodROI.IsSelected ? item.YRodROI.MotorAbsoluteValue : 0d);
                        }
                    }

                    await GrabAsync(1).ConfigureAwait(false);

                    foreach (var item in items)
                    {
                        Guard.IsGreaterThan(item.Step0CIBImageAverageValue, 0d);

                        item.ExtinctionRatio = item.Step1CIBImageAverageValue / item.Step0CIBImageAverageValue;
                    }

                    isSuccessBlocker = true;
                }
                finally
                {
                    foreach (var item in items)
                    {
                        if (isSuccessBlocker) Logger.LogHtmlInformation("Channel3 Result", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                        else Logger.LogHtmlError("Channel3 Result", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                    }
                }
            }

            return isSuccessHome && isSuccessBlocker;

            async Task GrabAsync(int stepIndex)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (IsDevelopment)
                {
                    cibViewModel.UseSimulatorImages(
                    [
                        Path.Combine(GetSimulatorDirectoryPath(), $"Channel3_Verify_Step{stepIndex}_CIB.raw")
                    ]);
                }

                var darkFieldImages = await cibViewModel.GetPMTImagesAsync(
                    Cache.ProductivityInformation,
                    StageCoordinateSystemEnum.Dark,
                    startCurrentBFPosition,
                    Cache.VerifyImageWidth,
                    cibInformations,
                    (false, Cache.Item.CalChipSiteModelEnum),
                    (false, Cache.Item.OpticsConfiguration),
                    (false, Cache.VerifyCIBConfiguration),
                    (false, Cache.VerifyLaserLightInformation),
                    false,
                    cancellationToken).ConfigureAwait(false);

                try
                {
                    Guard.IsEqualTo(darkFieldImages.Count, items.Length);

                    foreach (var item in items)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        using var darkFieldImage = darkFieldImages.Single(t => t.CIBInformation.ChannelId == 3);

                        var cibImageFilePath = Path.Combine(detectImageDirectory, "Channel3", $"Verify_Step{stepIndex}_CIB_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
                        DirectoryHelper.CreateFileDirectoryIfNotExists(cibImageFilePath);
                        darkFieldImage.Image.SaveImage(cibImageFilePath);

                        switch (stepIndex)
                        {
                            case 0:
                                item.RawStep0CIBImageFilePath = darkFieldImage.RawImageFilePath;
                                item.Step0CIBImageFilePath = cibImageFilePath;
                                item.Step0CIBImageAverageValue = darkFieldImage.Image.GetIntensity().Average;

                                break;

                            case 1:
                                item.RawStep1CIBImageFilePath = darkFieldImage.RawImageFilePath;
                                item.Step1CIBImageFilePath = cibImageFilePath;
                                item.Step1CIBImageAverageValue = darkFieldImage.Image.GetIntensity().Average;

                                break;

                            default:
                                ThrowHelper.ThrowArgumentOutOfRangeException(nameof(stepIndex));

                                break;
                        }

                        item.ReviewCIB();
                    }
                }
                finally
                {
                    foreach (var darkFieldImage in darkFieldImages)
                    {
                        using var _ = darkFieldImage;
                    }
                }
            }
        }
        finally
        {
            stageViewModel.SetBrightFieldAbsoluteStageXy(bfPosition, Cache.Item.CalChipSiteModelEnum);
        }
    }

    private string GetSimulatorDirectoryPath()
    {
        var loggerType = Logger.GetType();
        Guard.IsTrue(loggerType.IsGenericType, "Simulator logger must be ILogger<T>.");

        var ownerType = loggerType.GetGenericArguments()[0];
        var fullName = ownerType.FullName ?? ownerType.Name;

        const string viewModelsMarker = $".{nameof(ViewModels)}.";
        var markerIndex = fullName.IndexOf(viewModelsMarker, StringComparison.Ordinal);
        var relativeName = markerIndex >= 0 ? fullName[(markerIndex + viewModelsMarker.Length)..] : ownerType.Name;

        return Path.Combine(relativeName.Split('.').Aggregate(SimulatorDirectoryInformation.DirectoryPath, Path.Combine));
    }
}