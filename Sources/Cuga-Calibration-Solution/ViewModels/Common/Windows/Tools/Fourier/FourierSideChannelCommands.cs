using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Stage;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Pattern;
using Core.Models.Models.Fourier.PupilCameraAlignment;
using Core.Models.Models.Fourier.SideChannelFlexibleAperture;
using Core.Models.Models.Fourier.SideChannelSpecularBlocker;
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

[IOCAppService(ServiceType = typeof(FourierSideChannelCommands), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class FourierSideChannelCommands(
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
    ILogger<FourierSideChannelCommands> logger,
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
    public partial FourierSideChannelFlexibleApertureDTO FourierSideChannelFlexibleAperture { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial FourierSideChannelSpecularBlockerCache Cache { get; set; } = new();

    private void GuardCalibrationIsOk()
    {
        Guard.IsTrue(FourierPupilCameraAlignment.IsOk, $"{nameof(FourierPupilCameraAlignment)} is Empty or not verify.");
        Guard.IsTrue(FourierPupilCameraAlignment.IsOk, $"{nameof(FourierPupilCameraAlignment)} is Empty or not verify.");
        Guard.IsTrue(FourierSideChannelFlexibleAperture.IsOk, $"{nameof(FourierSideChannelFlexibleAperture)} is Empty or not verify.");
    }

    public void Initialize() => GuardCalibrationIsOk();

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
        FourierSideChannelSpecularBlockerDTOItem item,
        bool isHome,
        bool isBlocker,
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken)
    {
        GuardCalibrationIsOk();

        Guard.IsTrue(isHome || isBlocker, $"At least one of {nameof(isHome)} or {nameof(isBlocker)} must be true.");

        var detectImageDirectory = ImageFileDirectoryFunc.Invoke();
        var fourierPupilCameraAlignmentItem = item.ChannelId switch
        {
            1 => FourierPupilCameraAlignment.Channel1Item,
            2 => FourierPupilCameraAlignment.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierPupilCameraAlignmentDTOItem>(nameof(item.ChannelId))
        };
        var flexibleApertureItem = item.ChannelId switch
        {
            1 => FourierSideChannelFlexibleAperture.Channel1Item,
            2 => FourierSideChannelFlexibleAperture.Channel2Item,
            _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierSideChannelFlexibleApertureDTOItem>(nameof(item.ChannelId))
        };

        Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            item.ChannelId,
            Cache.ProductivityInformation,
            Cache.Item.MicroscopeLensInformation,
            Cache.Item.LaserLightInformation,
            OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
            Cache.Item.ScanLength,
            Cache.Item.CalChipSiteModelEnum,
            Cache.Item.FindBFMachinePosition,
            fourierPupilCameraAlignmentItem.ROI.ImageROI,
            flexibleApertureItem.MinMotorAbsoluteValue,
            flexibleApertureItem.MaxMotorAbsoluteValue,
            detectImageDirectory
        }), htmlLogUniqueId.LoggingHtml());

        Guard.IsNotNullOrWhiteSpace(fourierPupilCameraAlignmentItem.ROIFourierImageFilePath);
        Guard.IsTrue(fourierPupilCameraAlignmentItem.ROI.ImageROI is { Width: > 0d, Height: > 0d });
        Guard.IsEqualTo(flexibleApertureItem.RodResults.Length, item.Rods.Length);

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

                    fourierViewModel.Home(item.ChannelId);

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
                    await item.CalibratingAsync(flexibleApertureItem, cancellationToken).ConfigureAwait(false);

                    fourierViewModel.SetRods(
                        item.ChannelId,
                        [.. item.Rods.OrderBy(t => t.Index).Select(t => t.MotorAbsoluteValue)]);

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
            if (IsDevelopment) fourierViewModel.UseSimulatorImage(Path.Combine(GetSimulatorDirectoryPath(), $"Channel{item.ChannelId}_Step{stepIndex}.jpg"));

            using var bitmapImage = fourierViewModel.GetImage(
                Cache.ProductivityInformation,
                startCurrentBFPosition,
                Cache.Item.ScanLength,
                item.ChannelId,
                (false, Cache.Item.LaserLightInformation),
                false);
            var imageFilePath = Path.Combine(detectImageDirectory, $"Channel{item.ChannelId}", $"Step{stepIndex}_Fourier_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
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
        FourierSideChannelSpecularBlockerDTOItem[] items,
        bool isHome,
        bool isBlocker,
        Guid htmlLogUniqueId,
        CancellationToken cancellationToken,
        bool isMoveRods = false)
    {
        GuardCalibrationIsOk();

        Guard.IsTrue(isHome || isBlocker, $"At least one of {nameof(isHome)} or {nameof(isBlocker)} must be true.");

        var detectImageDirectory = ImageFileDirectoryFunc.Invoke();
        CIBInformation[] cibInformations =
        [
            .. items.Select(item => applicationCookie.CIBInformations.Single(t => t.PMTId == Cache.VerifyCIBPMTId && t.ChannelId == item.ChannelId))
        ];

        Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
        {
            ChannelId = new HtmlTable([.. items.Select(t => t.ChannelId)]),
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

                    if (isMoveRods == false)
                    {
                        foreach (var item in items)
                        {
                            fourierViewModel.Home(item.ChannelId);
                        }
                    }

                    await GrabAsync(0).ConfigureAwait(false);

                    isSuccessHome = true;
                }
                finally
                {
                    foreach (var item in items)
                    {
                        if (isSuccessHome) Logger.LogHtmlInformation($"Channel{item.ChannelId} Image", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                        else Logger.LogHtmlError($"Channel{item.ChannelId} Image", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBImageHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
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
                            fourierViewModel.SetRods(
                                item.ChannelId,
                                [.. item.Rods.OrderBy(t => t.Index).Select(t => t.MotorAbsoluteValue)]);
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
                        if (isSuccessBlocker) Logger.LogHtmlInformation($"Channel{item.ChannelId} Result", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
                        else Logger.LogHtmlError($"Channel{item.ChannelId} Result", HtmlHeaderLevelEnum.Header5, new HtmlQuote(item.ToCIBHtmlAnonymous()), htmlLogUniqueId.LoggingHtml());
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
                        .. items.Select(item => Path.Combine(GetSimulatorDirectoryPath(), $"Channel{item.ChannelId}_Verify_Step{stepIndex}_CIB.raw"))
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

                        using var darkFieldImage = darkFieldImages.Single(t => t.CIBInformation.ChannelId == item.ChannelId);

                        var cibImageFilePath = Path.Combine(detectImageDirectory, $"Channel{item.ChannelId}", $"Verify_Step{stepIndex}_CIB_{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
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