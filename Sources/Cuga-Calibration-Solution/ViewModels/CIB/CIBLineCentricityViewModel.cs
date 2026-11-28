using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Algorithm.Helper;
using Core.Algorithm.Models.TemplateMatch;
using Core.Models.Enums.Stage;
using Core.Models.Helper;
using Core.Models.Models;
using Core.Models.Models.Chuck.CenterAndTheta;
using Core.Models.Models.CIB.LineCentricity;
using Core.Models.Models.CIB.XPixelSize;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Pattern;
using Core.Models.Models.Common.Status;
using Core.Models.Models.Microscope.CalChip;
using Core.Models.Models.Microscope.PixelSize;
using CugaCalibration.Core.Services.Interfaces;
using CugaCalibration.ViewModels.Common.Windows.Tools;
using CugaCalibration.ViewModels.Common.Windows.Tools.Alignment;
using MathNet.Numerics.LinearAlgebra;
using Net.Utilities.Algorithms.Modules.CurveFitting;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Models.Extensions;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using Net.Utilities.WPF.MVVM;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace CugaCalibration.ViewModels.CIB;

[IOCAppService(ServiceType = typeof(CIBLineCentricityViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class CIBLineCentricityViewModel(IApplicationCookieService applicationCookieService) : CalibrationViewModelBase<CIBLineCentricityCache>
{
    #region 属性

    public override string CalibrateDirectoryName => $"{Cache.ProductivityInformation.ToString()}";

    public override string CalibrateFileName => $"{Cache.ProductivityInformation.ToString()}";

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "Select Productivity Information" },
        new() { StepName = "Image Param" },
        new() { StepName = "Alignment" },
        new() { StepName = "Find Position" },
        new() { StepName = "Line Centricity" }
    ];

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<CIBLineCentricityDTO> CalibratingItems { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ProductivityInformationStatus> CalibratingStatuses { get; set; } = [];

    #endregion Calibrate

    #region Review

    [ObservableProperty]
    public partial IReadOnlyList<CIBLineCentricityDTO> Reviews { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CIBLineCentricityDTO> SelectedReviewItems { get; set; } = [];

    #endregion Review

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial CIBLineCentricityCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial CIBLineCentricityDTO[] Calibrations { get; set; } = [];

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopeCalChipCache MicroscopeCalChipCache { get; set; } = new();

    [ObservableProperty]
    public partial ChuckCenterAndThetaItemDto ChuckCenter { get; set; } = new();

    [ObservableProperty]
    public partial MicroscopePixelSizeDTO[] MicroscopePixelSizeItems { get; set; } = [];

    [ObservableProperty]
    public partial CIBXPixelSizeDTO[] CIBXPixelSizes { get; set; } = [];

    [ObservableProperty]
    public partial CreateDarkImageTemplateWindowViewModel CreateDarkImageTemplateWindowViewModel { get; set; } = HostApplication.GetRequiredService<CreateDarkImageTemplateWindowViewModel>();

    [ObservableProperty]
    public partial AlignmentUserControlViewModel AlignmentUserControlViewModel { get; set; } = HostApplication.GetRequiredService<AlignmentUserControlViewModel>();

    #endregion 缓存

    #endregion 属性

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        MicroscopeCalChip = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);
        CIBXPixelSizes = ApplicationCookieService.GetCalibrations<CIBXPixelSizeDTO>(cancellationToken);
        MicroscopeCalChipCache = ApplicationCookieService.GetCache<MicroscopeCalChipCache>(cancellationToken);
        ChuckCenter = ApplicationCookieService.GetCalibration<ChuckCenterAndThetaItemDto>(cancellationToken);
        MicroscopePixelSizeItems = ApplicationCookieService.GetCalibrations<MicroscopePixelSizeDTO>(cancellationToken);

        Cache = ApplicationCookieService.GetCache<CIBLineCentricityCache>(cancellationToken);
        Calibrations = ApplicationCookieService.GetCalibrations<CIBLineCentricityDTO>(cancellationToken);

        UpdateEntryStatus(Unsafe.As<CalibrationDTOBase[]>(Calibrations), cancellationToken);

        Cache.PmtInterval = ApplicationCookie.PMTInterval;

        return true;
    }

    protected override async Task<bool> CancelingAsync()
    {
        await Task.CompletedTask.ConfigureAwait(false);

        StageViewModel.SetBrightFieldAbsoluteStageXy(Point.Origin, CalChipSiteModelEnum.ChuckModel);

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
                .ThenBy(t => t.PmtId)
        ];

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
                return true;

            case 4:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.FindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(Cache.CalChipSiteModelEnum)
                        : Cache.Item.FindBFMachinePosition), Cache.CalChipSiteModelEnum);

                return true;

            default:
                return false;
        }
    }

    protected override async Task<bool> NextingAsync(CancellationToken cancellationToken)
    {
        switch (CalibrationStepIndex)
        {
            case 1:
                return true;

            case 2:
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.FindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(Cache.CalChipSiteModelEnum)
                        : Cache.Item.FindBFMachinePosition), Cache.CalChipSiteModelEnum);

                return true;

            case 3:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.FindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(Cache.CalChipSiteModelEnum)
                        : Cache.Item.FindBFMachinePosition), Cache.CalChipSiteModelEnum);

                return true;

            case 4:
                DialogWindowProvider.ShowDialog($"{Name} {CalibrateDirectoryName} Ok!");

                return true;

            default:
                return true;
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
                Cache.ProductivityInformation,
                Cache.CalChipSiteModelEnum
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
                Cache.ProductivityInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous())
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.LaserLightInformations.Contains(Cache.Item.LaserLightInformation)
                   && ApplicationCookie.CIBInformations.Contains(Cache.Item.CIBInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task<bool> Step2Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            AlignmentUserControlViewModel.CalChipSiteModelEnum = Cache.CalChipSiteModelEnum;
            AlignmentUserControlViewModel.ProductivityInformation = Cache.ProductivityInformation;

            DialogWindowProvider.TryShowDialog("Yes: use dark field alignment? No: to use bright field alignment ?",
                out var dialogResult,
                DialogButtonsEnum.YesNo,
                DialogIconEnum.Question);

            AlignmentUserControlViewModel.IsDarkFieldAlignment = Cache.Item.IsDarkFieldAlignment = dialogResult == DialogResultEnum.Yes;

            await AlignmentUserControlViewModel.AlignmentAsync(cancellationToken).ConfigureAwait(false);

            var alignmentResult = AlignmentUserControlViewModel.AlignmentResult;

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
            {
                Cache.CalChipSiteModelEnum,
                AlignmentUserControlViewModel.IsDarkFieldAlignment,
                AlignmentResult = new HtmlQuote(alignmentResult.ToHtmlAnonymous())
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step3Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            Guard.IsTrue(ApplicationCookie.MicroscopeLensInformations.Contains(Cache.Item.MicroscopeLensInformation));
            Guard.IsEqualTo(Cache.Item.MicroscopeLensInformation, MicroscopeViewModel.GetCurrentMicroscopeLensInformation());

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous()),
                Cache.Item.ImageWidth
            }), HtmlLogUniqueId.LoggingHtml());

            Cache.Item.FindBFMachinePosition = StageViewModel.GetMachineStagePosition();

            Cache.Item.BrightTemplateFilePath = Path.Combine(TemplateFileDirectory, Cache.Item.MicroscopeLensInformation.LensName, Guid.NewGuid().ToString());
            var brightImageSize = ReviewViewModel.GetBrightFieldImagePixelSize();
            var generateTemplateHigh = ReviewViewModel.TryGenerateTemplate(
                Cache.TemplateMatchSetting.ToGenerateParam(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum, brightImageSize, Cache.Item.BrightTemplateFilePath),
                HtmlLogUniqueId);
            if (generateTemplateHigh)
                Cache.Item.BrightTemplateImageFilePath = CalibrationConstantsHelper.TemplatePathToTemplateImagePath(Cache.Item.BrightTemplateFilePath);
            if (generateTemplateHigh == false)
            {
                DialogWindowProvider.ShowDialog("Generate Template Failed", DialogButtonsEnum.OK, DialogIconEnum.Warning);
                return false;
            }

            var darkFieldImageDto = await CIBViewModel.GetPMTImageAsync(
                Cache.ProductivityInformation,
                StageCoordinateSystemEnum.Bright,
                StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition),
                Cache.Item.ImageWidth,
                Cache.Item.CIBInformation,
                (false, Cache.CalChipSiteModelEnum),
                (false, Cache.Item.OpticsConfiguration),
                (false, Cache.Item.CIBConfiguration),
                (false, Cache.Item.LaserLightInformation),
                false,
                cancellationToken);

            using var _ = darkFieldImageDto;

            var originImageFilePath = Path.Combine(TemplateFileDirectory, Cache.Item.MicroscopeLensInformation.ToString(), $"{Guid.NewGuid():N}.jpg");
            Cache.Item.TemplateFilePath = $"{originImageFilePath}_Template";
            darkFieldImageDto.Image.SaveImage(originImageFilePath);

            CreateDarkImageTemplateWindowViewModel.ImageFilePath = originImageFilePath;
            CreateDarkImageTemplateWindowViewModel.TemplateFilePath = Cache.Item.TemplateFilePath;
            CreateDarkImageTemplateWindowViewModel.TemplateMatchSetting = Cache.DarkTemplateMatchSetting.Clone();

            Guard.IsTrue(WindowManagerService.ShowDialog(CreateDarkImageTemplateWindowViewModel) == true, nameof(CreateDarkImageTemplateWindowViewModel));

            Cache.DarkTemplateMatchSetting = CreateDarkImageTemplateWindowViewModel.TemplateMatchSetting.Clone();
            Cache.Item.TemplateImageFilePath = CalibrationConstantsHelper.TemplatePathToTemplateImagePath(Cache.Item.TemplateFilePath);

            Logger.LogHtmlInformation("TemplateImage", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
            {
                BrightTemplateMatchSetting = Cache.TemplateMatchSetting.ToHtmlAnonymous(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum),
                DarkTemplateMatchSetting = Cache.DarkTemplateMatchSetting.ToHtmlAnonymous(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum),
                Cache.Item.FindBFMachinePosition,
                BFTemplateFilePath = Cache.Item.BrightTemplateFilePath,
                DFTemplateFilePath = Cache.Item.TemplateFilePath,
                BFHtmlTab = new HtmlTab(new
                {
                    TemplateImage = new HtmlImage(Cache.Item.BrightTemplateImageFilePath, htmlImageOverlays: [new HtmlImageCrossOverlay(true)])
                }),
                DFHtmlTab = new HtmlTab(new
                {
                    TemplateImage = new HtmlImage(Cache.Item.TemplateImageFilePath, htmlImageOverlays: [TemplateMatchHtmlOverlay.CreateTemplateCenterCross(Cache.Item.TemplateFilePath)]),
                    OriginImage = new HtmlImage(originImageFilePath, htmlImageOverlays: [new HtmlImageCrossOverlay(true)])
                })
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task<bool> Step4Async(CancellationToken cancellationToken)
    {
        return await InvokeCalibrateAsync(async () =>
        {
            var detectImageDirectory = ImageFileDirectory;

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.CIBInformation,
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous()),
                Cache.Item.ImageWidth,
                Cache.PmtInterval,
                BrightTemplateMatchSetting = Cache.TemplateMatchSetting.ToHtmlAnonymous(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum),
                DarkTemplateMatchSetting = Cache.DarkTemplateMatchSetting.ToHtmlAnonymous(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum),
                Cache.Item.FindBFMachinePosition,
                detectImageDirectory
            }), HtmlLogUniqueId.LoggingHtml());

            Guard.IsNotEqualTo(ChuckCenter.NewBFCenterStagePosition, Point.Origin);
            Guard.IsEqualTo(ChuckCenter.IsOk, true);
            StageViewModel.SetBrightFieldCenterMachinePositionValue(ChuckCenter.NewBFCenterStagePosition);

            var xPixelSize = CIBXPixelSizes.Single(t => t.ProductivityInformation == Cache.ProductivityInformation);
            Guard.IsGreaterThan(xPixelSize.XPixelSize, 0);
            Guard.IsEqualTo(xPixelSize.IsOk, true);
            CIBViewModel.SetXPixelSize(Cache.ProductivityInformation, xPixelSize.XPixelSize);

            var (_, yDirection) = StageViewModel.GetMachineDirection();
            CalibratingItems = ApplicationCookie.CIBInformationPMTIds
                .OrderBy(t => t)
                .Select(t =>
                    new CIBLineCentricityDTO
                    {
                        MicroscopeLensInformation = Cache.Item.MicroscopeLensInformation,
                        ProductivityInformation = Cache.ProductivityInformation,
                        PmtId = t,
                        FindDFMachinePosition = StageViewModel.DarkFieldToMachinePosition(StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition)) + (Vector)new Point(0, yDirection * (t - CalibrationConstantsHelper.MainPmtId) * Cache.PmtInterval),
                        FilePath = detectImageDirectory,
                        RawFilePath = detectImageDirectory
                    }).ToList();

            Guard.IsNotEmpty(CalibratingItems);

            Logger.LogHtmlInformation("Get Line Centricity", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());

            foreach (var item in CalibratingItems)
            {
                cancellationToken.ThrowIfCancellationRequested();
                item.IsCalibrated = await GetLineCentricityAsync(item, cancellationToken);
            }

            Guard.IsTrue(Save(CalibratingItems, cancellationToken));

            if (CalibratingItems.Count > 3)
            {
                var calibrationOffsets = applicationCookieService.GetLineCentricityMachineOffsetList([.. CalibratingItems], Cache.ProductivityInformation);
                LineCentricityOffsetsFit(calibrationOffsets);
            }

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task VerifyAsync(CancellationToken cancellationToken)
    {
        await InvokeVerifyAsync(async () =>
        {
            // 快照开始时的选择, 避免 verify 过程中界面选择改变影响后续遍历, 保存和结果判断
            var selectedReviewItems = SelectedReviewItems.ToList();

            if (selectedReviewItems.Count == 0)
            {
                DialogWindowProvider.ShowDialog("Please select a review item!", DialogButtonsEnum.OK, DialogIconEnum.Warning);
                return false;
            }

            var productiveGroups = selectedReviewItems.GroupBy(t => t.ProductivityInformation).ToList();
            if (productiveGroups.Count > 1)
            {
                DialogWindowProvider.ShowDialog("Please select same optics mag items!", DialogButtonsEnum.OK, DialogIconEnum.Warning);
                return false;
            }

            Cache.ProductivityInformation = productiveGroups.First().Key;

            Guard.IsNotEqualTo(ChuckCenter.NewBFCenterStagePosition, Point.Origin);
            Guard.IsEqualTo(ChuckCenter.IsOk, true);
            StageViewModel.SetBrightFieldCenterMachinePositionValue(ChuckCenter.NewBFCenterStagePosition);

            var xPixelSize = CIBXPixelSizes.Single(t => t.ProductivityInformation == Cache.ProductivityInformation);
            Guard.IsGreaterThan(xPixelSize.XPixelSize, 0);
            Guard.IsEqualTo(xPixelSize.IsOk, true);
            CIBViewModel.SetXPixelSize(Cache.ProductivityInformation, xPixelSize.XPixelSize);

            var centerLineCentricityDTO = Reviews.SingleOrDefault(t => t.ProductivityInformation == Cache.ProductivityInformation
                                                                       && t.PmtId == CalibrationConstantsHelper.MainPmtId);
            Guard.IsNotNull(centerLineCentricityDTO);

            AlignmentUserControlViewModel.IsDarkFieldAlignment = Cache.Item.IsDarkFieldAlignment;
            AlignmentUserControlViewModel.CalChipSiteModelEnum = Cache.CalChipSiteModelEnum;
            AlignmentUserControlViewModel.ProductivityInformation = Cache.ProductivityInformation;
            await AlignmentUserControlViewModel.AlignmentAsync(cancellationToken).ConfigureAwait(false);

            var detectImageDirectory = ImageFileDirectory;

            var (xDirection, yDirection) = StageViewModel.GetMachineDirection();

            if (ReviewViewModel.TryGetMatchPosition(
                    Cache.TemplateMatchSetting.ToReadParam(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum, Cache.Item.BrightTemplateFilePath),
                    MicroscopePixelSizeItems,
                    StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition),
                    Cache.Item.MicroscopeLensInformation,
                    detectImageDirectory,
                    HtmlLogUniqueId,
                    Name,
                    string.Empty,
                    out _,
                    out _,
                    out _,
                    Cache.CalChipSiteModelEnum) == false) return false;

            var bfToDfMachinePositionOffset = centerLineCentricityDTO.FindDFMachinePosition - Cache.Item.FindBFMachinePosition;
            var bfMatchResultMachinePosition = StageViewModel.GetMachineStagePosition();
            var ideaCenterDFMachinePosition = bfMatchResultMachinePosition + bfToDfMachinePositionOffset;

            var calibrationOffsets = applicationCookieService.GetLineCentricityMachineOffsetList(Calibrations, Cache.ProductivityInformation);

            var errorMessageStringBuilder = new StringBuilder();

            foreach (var selectedReviewItem in selectedReviewItems.OrderBy(t => t.PmtId))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var title = selectedReviewItem.ProductivityInformation.ToString();

                if (selectedReviewItem.IsCalibrated == false)
                {
                    errorMessageStringBuilder.AppendLine($"{title}: Error");
                    continue;
                }

                Logger.LogHtmlInformation(title, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
                {
                    Cache.ProductivityInformation,
                    Cache.Item.MicroscopeLensInformation,
                    Cache.Item.LaserLightInformation,
                    OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                    CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous()),
                    Cache.Item.CIBInformation,
                    Cache.Item.ImageWidth,
                    BrightTemplateMatchSetting = Cache.TemplateMatchSetting.ToHtmlAnonymous(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum),
                    DarkTemplateMatchSetting = Cache.DarkTemplateMatchSetting.ToHtmlAnonymous(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum),
                    Cache.Item.FindBFMachinePosition,
                    detectImageDirectory,
                    Cache.Threshold
                }), HtmlLogUniqueId.LoggingHtml());

                Logger.LogHtmlInformation("Verify", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
                {
                    selectedReviewItem.DFMachineCenterPosition
                }), HtmlLogUniqueId.LoggingHtml());

                selectedReviewItem.IsVerified = false;

                var verifyItem = selectedReviewItem.Clone();
                verifyItem.RawFilePath = detectImageDirectory;
                verifyItem.FilePath = detectImageDirectory;

                var calibrationOffset = calibrationOffsets.Single(t => t.Pmt == verifyItem.PmtId).Offset;

                var ideaDFMachinePosition = new Point(ideaCenterDFMachinePosition.X, ideaCenterDFMachinePosition.Y + yDirection * Cache.PmtInterval * (verifyItem.PmtId - CalibrationConstantsHelper.MainPmtId))
                                            + (Vector)new Point(xDirection * calibrationOffset.X, yDirection * calibrationOffset.Y);

                verifyItem.FindDFMachinePosition = ideaDFMachinePosition;

                if (await GetLineCentricityAsync(verifyItem, cancellationToken) == false)
                {
                    selectedReviewItem.IsVerified = false;
                    continue;
                }

                selectedReviewItem.FilePath = verifyItem.FilePath;
                selectedReviewItem.DFMatchPositionOffset = verifyItem.DFMatchPositionOffset;

                var error = verifyItem.DFMatchPositionOffset;
                var isOk = Math.Abs(error.X) < Cache.Threshold.X
                           && Math.Abs(error.Y) < Cache.Threshold.Y;

                var htmlQuote = new HtmlQuote(new
                {
                    CalibrationBFMachinePosition = Cache.Item.FindBFMachinePosition,
                    VerifyBFMachinePosition = bfMatchResultMachinePosition,
                    CalibrationLineCentricity = selectedReviewItem.DFMachineCenterPosition,
                    VerifyLineCentricity = verifyItem.DFMachineCenterPosition,
                    calibrationOffset,
                    ideaDFMachinePosition,
                    VerifyOffset = error
                });

                if (isOk)
                {
                    if (selectedReviewItem.PmtId == CalibrationSetting.SettingCommonParam.MainCIBInformation.PMTId) StageViewModel.SetDarkFieldCenterMachinePositionValue(selectedReviewItem.DFMachineCenterPosition);

                    Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, htmlQuote, HtmlLogUniqueId.LoggingHtml());
                }
                else
                {
                    errorMessageStringBuilder.AppendLine($"{title}: Error");
                    Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header3, htmlQuote, HtmlLogUniqueId.LoggingHtml());
                }

                selectedReviewItem.IsVerified = isOk;
            }

            Guard.IsTrue(Save(selectedReviewItems, cancellationToken));

            var result = selectedReviewItems.All(t => t.IsOk);

            DialogWindowProvider.ShowDialog($"""
                                             Verify : {(result ? "OK" : "Failed")}
                                             {errorMessageStringBuilder}
                                             """,
                DialogButtonsEnum.OK,
                result ? DialogIconEnum.Information : DialogIconEnum.Warning);

            var verifyItems = Calibrations.Where(t => t.ProductivityInformation == Cache.ProductivityInformation && t.IsOk).ToList();
            if (verifyItems.Count > 3)
            {
                var verifyOffsets = applicationCookieService.GetLineCentricityMachineOffsetList([.. verifyItems], Cache.ProductivityInformation);
                LineCentricityOffsetsFit(verifyOffsets);
            }

            return result;
        }).ConfigureAwait(false);
    }

    private async Task<bool> GetLineCentricityAsync(CIBLineCentricityDTO cibLineCentricityDTO, CancellationToken cancellationToken)
    {
        Logger.LogHtmlInformation($"PMT ID :{cibLineCentricityDTO.PmtId}", HtmlHeaderLevelEnum.Header5, HtmlLogUniqueId.LoggingHtml());

        using var darkFieldImage = await CIBViewModel.GetPMTImageAsync(
            Cache.ProductivityInformation,
            StageCoordinateSystemEnum.Dark,
            StageViewModel.MachineToDarkFieldPosition(cibLineCentricityDTO.FindDFMachinePosition),
            Cache.Item.ImageWidth,
            ApplicationCookie.CIBInformations.Single(t => t.PMTId == cibLineCentricityDTO.PmtId && t.ChannelId == Cache.Item.CIBInformation.ChannelId),
            (false, Cache.CalChipSiteModelEnum),
            (false, Cache.Item.OpticsConfiguration),
            (false, Cache.Item.CIBConfiguration),
            (false, Cache.Item.LaserLightInformation),
            false,
            cancellationToken);

        if (CIBViewModel.TryGetMatchPosition(
                Cache.DarkTemplateMatchSetting.ToReadParam(CalibrationSetting.SettingTemplateMatchParam.AlgorithmEngineTypeEnum, Cache.Item.TemplateFilePath),
                Cache.ProductivityInformation,
                StageCoordinateSystemEnum.Machine,
                cibLineCentricityDTO.FindDFMachinePosition,
                ApplicationCookie.CIBInformations.Single(t => t.PMTId == cibLineCentricityDTO.PmtId && t.ChannelId == Cache.Item.CIBInformation.ChannelId),
                darkFieldImage,
                FileHelper.GetFileFullName(Cache.Item.TemplateFilePath),
                HtmlLogUniqueId,
                out var matchSnapshot,
                out var position) == false)
        {
            Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header6, new HtmlComment("Error: Get Match Position Failed!"), HtmlLogUniqueId.LoggingHtml());
            return false;
        }

        cibLineCentricityDTO.RawFilePath = darkFieldImage.RawImageFilePath;
        cibLineCentricityDTO.FilePath = matchSnapshot.ResultImageFilePath;
        cibLineCentricityDTO.DFMatchPositionOffset = position - (Vector)cibLineCentricityDTO.FindDFMachinePosition;
        cibLineCentricityDTO.FindDFMachinePosition = position;
        var machineOffset = cibLineCentricityDTO.FindDFMachinePosition - Cache.Item.FindBFMachinePosition; // 明暗场offset(暗-明)
        cibLineCentricityDTO.DFMachineCenterPosition = ChuckCenter.NewBFCenterStagePosition + machineOffset;

        Logger.LogHtmlInformation($"Success: {cibLineCentricityDTO.PmtId}", HtmlHeaderLevelEnum.Header6, new HtmlBullet(new
        {
            cibLineCentricityDTO.PmtId,
            cibLineCentricityDTO.FindDFMachinePosition,
            cibLineCentricityDTO.DFMatchPositionOffset,
            ForwardFindDFMachinePosition = cibLineCentricityDTO.FindDFMachinePosition,
            ForwardDFMachineCenterPosition = cibLineCentricityDTO.DFMachineCenterPosition
        }), HtmlLogUniqueId.LoggingHtml());

        return true;
    }

    private bool Save(IReadOnlyList<CIBLineCentricityDTO> dtos, CancellationToken cancellationToken) => InvokeSave(update =>
    {
        update(Cache);

        foreach (var dto in dtos)
        {
            update(dto);
            Calibrations =
            [
                dto.Clone(),
                .. Calibrations
                    .Where(t => (t.ProductivityInformation == dto.ProductivityInformation && t.PmtId == dto.PmtId) == false)
            ];
        }

        ApplicationCookieService.SetCalibrations(Calibrations, cancellationToken);
        ApplicationCookieService.SetCache(Cache, cancellationToken);
    });

    public override void UpdateEntryStatus(CalibrationDTOBase[] calibrations, CancellationToken cancellationToken)
    {
        var temps = Guard.IsAssignableToTypeAndReturn<CIBLineCentricityDTO[]>(calibrations);
        var status = Entry.Status;

        CalibratingStatuses =
        [
            .. ApplicationCookie.ProductivityInformations.Select(t => new ProductivityInformationStatus { SelectedItem = t, IsCalibrated = false })
        ];

        Calibrations =
        [
            .. temps
                .Where(t => ApplicationCookie.ProductivityInformations.Contains(t.ProductivityInformation)
                            && ApplicationCookie.CIBInformationPMTIds.Contains(t.PmtId))
                .DistinctBy(t => (t.ProductivityInformation, t.PmtId))
        ];

        foreach (var calibratingStatus in CalibratingStatuses) calibratingStatus.IsCalibrated = Calibrations.Count(t => t.ProductivityInformation == calibratingStatus.SelectedItem && t.IsCalibrated) == ApplicationCookie.CIBInformationPMTIds.Count;

        status.TotalCalibrationCount = ApplicationCookie.ProductivityInformations.Count * ApplicationCookie.CIBInformationPMTIds.Count;
        status.CalibratedCount = Calibrations.Count(t => t.IsCalibrated);
        status.VerifiedCount = Calibrations.Count(t => t.IsVerified);
        status.Details =
        [
            .. ApplicationCookie.ProductivityInformations.SelectMany(productivityInformation =>
                ApplicationCookie.CIBInformationPMTIds.Select(pmtId =>
                {
                    var item = Calibrations.SingleOrDefault(t => t.ProductivityInformation == productivityInformation && t.PmtId == pmtId);

                    return new CalibrationViewModelStatus.Detail(
                        $"{productivityInformation}/{nameof(CIBInformation.PMTId)}({pmtId})",
                        item?.IsCalibrated,
                        item?.IsVerified);
                }))
        ];
    }

    private void LineCentricityOffsetsFit(IReadOnlyCollection<(int Pmt, Point offsets)> results)
    {
        var pmtXErrorCoordinates = results.OrderBy(t => t.Pmt)
            .Select(t => new Point((t.Pmt - CalibrationConstantsHelper.MainPmtId) * ApplicationCookie.PMTInterval, t.offsets.X)).ToArray();

        var (slopeXError, interceptXError, rSquaredXError, _) = PolynomialCurve.Fit1(
            Vector<double>.Build.DenseOfEnumerable(pmtXErrorCoordinates.Select(t => t.X)),
            Vector<double>.Build.DenseOfEnumerable(pmtXErrorCoordinates.Select(t => t.Y)));

        var pmtXErrorTitle = $"y ={slopeXError:0.######}x + {interceptXError:0.######} r^2 = {rSquaredXError:0.######} angle = {Math.RadianAngleToDegreeAngle(Math.Atan(slopeXError))}";

        var pmtYErrorCoordinates = results.OrderBy(t => t.Pmt)
            .Select(t => new Point((t.Pmt - CalibrationConstantsHelper.MainPmtId) * ApplicationCookie.PMTInterval, t.offsets.Y)).ToArray();

        var (slopeYError, interceptYError, rSquaredYError, _) = PolynomialCurve.Fit1(
            Vector<double>.Build.DenseOfEnumerable(pmtYErrorCoordinates.Select(t => t.X)),
            Vector<double>.Build.DenseOfEnumerable(pmtYErrorCoordinates.Select(t => t.Y)));

        var pmtYErrorTitle = $"y ={slopeYError:0.######}x + {interceptYError:0.######} r^2 = {rSquaredYError:0.######} angle = {Math.RadianAngleToDegreeAngle(Math.Atan(slopeYError))}";

        Logger.LogHtmlInformation("Details", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
        {
            PmtXErrors = new HtmlPlot2DLinesChart(
                [
                    ("PMT X Errors(Y:um,X:PMT ID(um))", pmtXErrorCoordinates),
                    (pmtXErrorTitle, pmtXErrorCoordinates.Select(t => new Point(t.X, slopeXError * t.X + interceptXError)).ToArray())
                ],
                "PMT X Errors"),
            PmtYErrors = new HtmlPlot2DLinesChart(
                [
                    ("PMT Y Errors(Y:um,X:PMT ID(um))", pmtYErrorCoordinates),
                    (pmtYErrorTitle, pmtYErrorCoordinates.Select(t => new Point(t.X, slopeYError * t.X + interceptYError)).ToArray())
                ],
                "PMT Y Errors")
        }), HtmlLogUniqueId.LoggingHtml());
    }

    #endregion 校准
}