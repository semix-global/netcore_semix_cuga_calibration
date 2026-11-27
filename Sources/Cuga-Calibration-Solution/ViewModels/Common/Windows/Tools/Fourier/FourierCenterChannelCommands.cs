using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Microscope.CalChip;
using Core.Models.Models.Setting;
using Microsoft.Extensions.Logging;
using Net.Utilities.Attributes;
using Net.Utilities.Enums;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.WPF.MVVM.Providers;
using System.IO;
using CommunityToolkit.Diagnostics;
using Core.Models.Enums.Stage;
using Core.Models.Models.Fourier.CenterChannelFlexibleAperture;
using Core.Models.Models.Fourier.CenterChannelSpecularBlocker;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using CugaCalibration.ViewModels.Common.Windows.Tools.Alignment;
using Microsoft.Extensions.Hosting;
using Net.Utilities.Calibration;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Models.Geometries;
using Net.Utilities.WPF.Enums;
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
    private const int ChannelId = 3;

    public AlignmentUserControlViewModel AlignmentUserControlViewModel { get; } = alignmentUserControlViewModel;

    public bool IsDevelopment { get; } = hostEnvironment.IsDevelopment();

    [ObservableProperty]
    public partial ApplicationCookie.SimulatorDirectoryInformation SimulatorDirectoryInformation { get; set; } = new();

    public ILogger Logger { get; set; } = logger;

    public string ImageFileDirectory { get; set; } = string.Empty;

    [ObservableProperty]
    public partial FourierPupilCameraAlignmentDTO FourierPupilCameraAlignment { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial FourierCenterChannelSpecularBlockerCache Cache { get; set; } = new();

    public async Task AlignmentAsync(
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken)
    {
        await Task.Run(async () =>
        {
            Guard.IsTrue(MicroscopeCalChip.IsOk, "Microscope Cal Chip is Empty or not verify.");

            dialogWindowProvider.ShowDialog($"Current Productivity: {Cache.ProductivityInformation}, CalChip: {Cache.Item.CalChipSiteModelEnum}. Do you want to align?", DialogButtonsEnum.OK, DialogIconEnum.Question);

            AlignmentUserControlViewModel.CalChipSiteModelEnum = Cache.Item.CalChipSiteModelEnum;

            if (dialogWindowProvider.TryShowDialog("Yes: use dark field alignment? No: to use bright field alignment?",
                    out var dialogResult,
                    DialogButtonsEnum.YesNo,
                    DialogIconEnum.Question) == true && dialogResult == DialogResultEnum.Yes) AlignmentUserControlViewModel.IsDarkFieldAlignment = true;
            else AlignmentUserControlViewModel.IsDarkFieldAlignment = false;

            await AlignmentUserControlViewModel.AlignmentAsync(cancellationToken).ConfigureAwait(false);

            laserViewModel.ToggleOpticsMagType(Cache.ProductivityInformation);
            opticsViewModel.SetOpticsConfiguration(Cache.Item.OpticsConfiguration);
            await microscopeViewModel.SwitchMicroscopeLensInformationNotAutoFocusAsync(Cache.Item.MicroscopeLensInformation, isMoveToMicroscopeCenter: false, cancellationToken: cancellationToken);

            stageViewModel.SetAbsoluteStageTheta(0d);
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
        FourierCenterChannelFlexibleApertureDTOItem? xReflectionPushItem,
        FourierCenterChannelFlexibleApertureDTOItem? yRodItem,
        bool isHome,
        bool isBlocker,
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken)
    {
        Guard.IsTrue(isHome || isBlocker, $"At least one of {nameof(isHome)} or {nameof(isBlocker)} must be true.");
        if (isBlocker) Guard.IsTrue(xReflectionPushItem is not null || yRodItem is not null, "Select at least one X reflection push or Y rod.");

        var detectImageDirectory = ImageFileDirectory;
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
            YRodAngle = yRodItem?.AngleMotorAbsoluteValue,
            XReflectionPushKind = xReflectionPushItem?.CenterChannelMotionKindEnum,
            configuration.CenterReflectionPushMinMotorAbsoluteValue,
            configuration.CenterReflectionPushMaxMotorAbsoluteValue,
            configuration.CenterXMinMotorAbsoluteValue,
            configuration.CenterXMaxMotorAbsoluteValue,
            detectImageDirectory
        }), htmlLogUniqueId.LoggingHtml());

        Guard.IsNotNullOrWhiteSpace(fourierPupilCameraAlignmentItem.ROIFourierImageFilePath);
        Guard.IsTrue(fourierPupilCameraAlignmentItem.ROI.ImageROI is { Width: > 0d, Height: > 0d });

        var shinyBFPosition = stageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition);
        var startCurrentShinyBFPosition = cibViewModel.GetCIBInformationPosition(
            StageCoordinateSystemEnum.Dark,
            Cache.ProductivityInformation,
            calibrationSetting.SettingCommonParam.MainCIBInformation,
            shinyBFPosition,
            Cache.Item.MicroscopeLensInformation);

        stageViewModel.SetAbsoluteStageTheta(0d);
        stageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(startCurrentShinyBFPosition, Cache.Item.CalChipSiteModelEnum);
        afViewModel.ToggleDarkFieldEnable(true);

        try
        {
            var isSuccessHome = isHome == false;
            if (isHome)
            {
                try
                {
                    item.Reset();

                    fourierViewModel.Home(ChannelId);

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
                        xReflectionPushItem,
                        yRodItem,
                        (configuration.CenterReflectionPushMinMotorAbsoluteValue, configuration.CenterReflectionPushMaxMotorAbsoluteValue),
                        (configuration.CenterXMinMotorAbsoluteValue, configuration.CenterXMaxMotorAbsoluteValue),
                        cancellationToken);

                    Guard.IsEqualTo(item.XReflectionPushROI.IsSelected, xReflectionPushItem is not null);
                    Guard.IsEqualTo(item.YRodROI.IsSelected, yRodItem is not null);
                    MoveBlocker(item);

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
            stageViewModel.SetAbsoluteStageTheta(0d);
            stageViewModel.SetBrightFieldAbsoluteStageXy(startCurrentShinyBFPosition, Cache.Item.CalChipSiteModelEnum);
        }

        void Grab(int stepIndex)
        {
            if (IsDevelopment)
            {
                fourierViewModel.UseSimulatorImage(Path.Combine(GetSimulatorDirectoryPath(), $"Channel{ChannelId}_Step{stepIndex}.jpg"));
            }

            using var bitmapImage = fourierViewModel.GetImage(
                Cache.ProductivityInformation,
                shinyBFPosition,
                Cache.Item.ScanLength,
                ChannelId,
                (false, Cache.Item.LaserLightInformation),
                false);
            var imageFilePath = Path.Combine(detectImageDirectory, $"Channel{ChannelId}", $"Step{stepIndex}_Fourier_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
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
        FourierCenterChannelSpecularBlockerDTOItem item,
        bool isHome,
        bool isBlocker,
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken,
        bool isMoveRods = false)
    {
        Guard.IsTrue(isHome || isBlocker, $"At least one of {nameof(isHome)} or {nameof(isBlocker)} must be true.");
        if (isBlocker) Guard.IsTrue(item.YRodROI.IsSelected || item.XReflectionPushROI.IsSelected, "Select at least one X reflection push or Y rod.");

        var detectImageDirectory = ImageFileDirectory;
        var cibInformation = applicationCookie.CIBInformations.Single(t =>
            t.PMTId == Cache.VerifyCIBPMTId && t.ChannelId == ChannelId);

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
            CIBInformation = new HtmlQuote(cibInformation.ToHtmlAnonymous())
        }), htmlLogUniqueId.LoggingHtml());

        await microscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken);
        var shinyBFPosition = stageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition);
        var startCurrentShinyBFPosition = cibViewModel.GetCIBInformationPosition(
            StageCoordinateSystemEnum.Dark,
            Cache.ProductivityInformation,
            applicationCookie.CIBInformations.Single(t =>
                t.PMTId == Cache.VerifyCIBPMTId && t.ChannelId == calibrationSetting.SettingCommonParam.MainCIBInformation.ChannelId),
            shinyBFPosition,
            Cache.Item.MicroscopeLensInformation);

        stageViewModel.SetAbsoluteStageTheta(0d);
        stageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(startCurrentShinyBFPosition, Cache.Item.CalChipSiteModelEnum);
        afViewModel.ToggleDarkFieldEnable(true);

        Logger.LogHtmlInformation("Action", HtmlHeaderLevelEnum.Header4, htmlLogUniqueId.LoggingHtml());

        try
        {
            var isSuccessHome = isHome == false;
            if (isHome)
            {
                try
                {
                    item.ResetCIB();

                    if (isMoveRods == false) fourierViewModel.Home(ChannelId);

                    await GrabAsync(0);

                    isSuccessHome = true;
                }
                finally
                {
                    if (isSuccessHome) Logger.LogHtmlInformation($"Channel{ChannelId} Image", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                    else Logger.LogHtmlError($"Channel{ChannelId} Image", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                }
            }

            var isSuccessBlocker = isBlocker == false;
            if (isBlocker)
            {
                try
                {
                    if (isMoveRods == false) MoveBlocker(item);

                    await GrabAsync(1);

                    Guard.IsGreaterThan(item.Step0CIBImageAverageValue, 0d);

                    item.ExtinctionRatio = item.Step1CIBImageAverageValue / item.Step0CIBImageAverageValue;

                    isSuccessBlocker = true;
                }
                finally
                {
                    if (isSuccessBlocker) Logger.LogHtmlInformation($"Channel{ChannelId} Result", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                    else Logger.LogHtmlError($"Channel{ChannelId} Result", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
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
                        Path.Combine(GetSimulatorDirectoryPath(), $"Channel{ChannelId}_Verify_Step{stepIndex}_CIB.raw")
                    ]);
                }

                var darkFieldImages = await cibViewModel.GetPMTImagesAsync(
                    Cache.ProductivityInformation,
                    StageCoordinateSystemEnum.Dark,
                    shinyBFPosition,
                    Cache.VerifyImageWidth,
                    [cibInformation],
                    (false, Cache.Item.CalChipSiteModelEnum),
                    (false, Cache.Item.OpticsConfiguration),
                    (false, Cache.VerifyCIBConfiguration),
                    (false, Cache.VerifyLaserLightInformation),
                    false,
                    cancellationToken);

                try
                {
                    Guard.IsEqualTo(darkFieldImages.Count, 1);

                    cancellationToken.ThrowIfCancellationRequested();

                    using var darkFieldImage = darkFieldImages.Single(t => t.CIBInformation.ChannelId == ChannelId);

                    var cibImageFilePath = Path.Combine(detectImageDirectory, $"Channel{ChannelId}", $"Verify_Step{stepIndex}_CIB_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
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
            stageViewModel.SetAbsoluteStageTheta(0d);
            stageViewModel.SetBrightFieldAbsoluteStageXy(startCurrentShinyBFPosition, Cache.Item.CalChipSiteModelEnum);
        }
    }

    private void MoveBlocker(FourierCenterChannelSpecularBlockerDTOItem item)
    {
        if (item.XReflectionPushROI.IsSelected) fourierViewModel.SetChannel3XReflectionPush(item.XReflectionPushROI.MotorAbsoluteValue);
        if (item.YRodROI.IsSelected) fourierViewModel.SetChannel3XTurntable(item.YRodROI.AngleMotorAbsoluteValue, item.YRodROI.MotorAbsoluteValue);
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