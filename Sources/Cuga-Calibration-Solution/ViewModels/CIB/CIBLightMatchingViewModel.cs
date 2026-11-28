using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Algorithm.Extensions;
using Core.Algorithm.Models.LightMatching;
using Core.Algorithm.Models.PeakFind;
using Core.Models.Enums.CIB;
using Core.Models.Enums.Stage;
using Core.Models.Models;
using Core.Models.Models.CIB.LightMatching;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Status;
using Core.Models.Models.Microscope.CalChip;
using Humanizer;
using Microsoft.Extensions.Hosting;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Extensions;
using Net.Utilities.Helpers.Helpers.Structs;
using Net.Utilities.Models;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.ScottPlot.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace CugaCalibration.ViewModels.CIB;

[IOCAppService(ServiceType = typeof(CIBLightMatchingViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class CIBLightMatchingViewModel : CalibrationViewModelBase<CIBLightMatchingCache>
{
    #region 属性

    public override string CalibrateDirectoryName => Cache.ProductivityInformation.ToString();

    public override string CalibrateFileName => Cache.ProductivityInformation.ToString();

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "Select Productivity Information" },
        new() { StepName = "Image Param" },
        new() { StepName = "Find Haze Position" },
        new() { StepName = "Find Silica Spheres Position" },
        new() { StepName = "Light Matching" }
    ];

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<CIBLightMatchingDTO> Calibratings { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CIBLightMatchingDTO> SelectedCalibratingItems { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ProductivityInformationStatus> CalibratingStatuses { get; set; } = [];

    #endregion Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<CIBLightMatchingDTO> Reviews { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CIBLightMatchingDTO> SelectedReviewItems { get; set; } = [];

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial CIBLightMatchingCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial CIBLightMatchingDTO[] Calibrations { get; set; } = [];

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    #endregion 缓存

    #endregion 属性

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        MicroscopeCalChip = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);

        Cache = ApplicationCookieService.GetCache<CIBLightMatchingCache>(cancellationToken);
        Calibrations = ApplicationCookieService.GetCalibrations<CIBLightMatchingDTO>(cancellationToken);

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
                .ThenBy(t => t.OpticsApodizationModeEnum)
                .ThenBy(t => t.OpticsPolarizationModeEnum)
                .ThenBy(t => t.OpticsCollectorPolarizationModeEnum)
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
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.HazeFindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.HazeModel)
                        : Cache.Item.HazeFindBFMachinePosition), CalChipSiteModelEnum.HazeModel);

                return true;

            case 4:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.SilicaSphereFindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.ChuckModel)
                        : Cache.Item.SilicaSphereFindBFMachinePosition), CalChipSiteModelEnum.ChuckModel);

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
                Calibratings = [];

                return true;

            case 1:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.HazeFindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.HazeModel)
                        : Cache.Item.HazeFindBFMachinePosition), CalChipSiteModelEnum.HazeModel);

                return true;

            case 2:
                StageViewModel.AlignmentBlankWafer();
                Cache.Item.SilicaWaferDegree = StageViewModel.GetMachineStageTheta();

                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.Item.MicroscopeLensInformation, cancellationToken: cancellationToken).ConfigureAwait(false);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.SilicaSphereFindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(CalChipSiteModelEnum.ChuckModel)
                        : Cache.Item.SilicaSphereFindBFMachinePosition), CalChipSiteModelEnum.ChuckModel);

                return true;

            case 3:
                return true;

            case 4:
                DialogWindowProvider.ShowDialog($"{Name} {CalibrateDirectoryName} Ok!");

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
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.MicroscopeLensInformations.Contains(Cache.Item.MicroscopeLensInformation)
                   && ApplicationCookie.LaserLightInformations.Contains(Cache.Item.LaserLightInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step2Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Guard.IsEqualTo(Cache.Item.MicroscopeLensInformation, MicroscopeViewModel.GetCurrentMicroscopeLensInformation());

            StageViewModel.SetAbsoluteStageTheta(0d);
            Cache.Item.HazeFindBFMachinePosition = StageViewModel.GetMachineStagePosition();

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.HazeFindBFMachinePosition
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step3Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Guard.IsEqualTo(Cache.Item.MicroscopeLensInformation, MicroscopeViewModel.GetCurrentMicroscopeLensInformation());

            Cache.Item.SilicaSphereFindBFMachinePosition = StageViewModel.GetMachineStagePosition();

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.HazeFindBFMachinePosition,
                Cache.Item.SilicaSphereFindBFMachinePosition
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step4Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            // todo:节省时间调试暂时只用一种组合，后续需要恢复
            Calibratings = [];
            foreach (var opticsApodizationModeEnum in ApplicationCookie.OpticsApodizationModeEnums)
            {
                foreach (var opticsPolarizationModeEnum in ApplicationCookie.OpticsPolarizationModeEnums)
                {
                    foreach (var opticsCollectorPolarizationModeEnum in ApplicationCookie.OpticsCollectorPolarizationModeEnums)
                    {
                        var item = new CIBLightMatchingDTO(ApplicationCookie.CIBInformationChannelIds)
                        {
                            ProductivityInformation = Cache.ProductivityInformation,
                            OpticsApodizationModeEnum = opticsApodizationModeEnum,
                            OpticsPolarizationModeEnum = opticsPolarizationModeEnum,
                            OpticsCollectorPolarizationModeEnum = opticsCollectorPolarizationModeEnum,
                            Items = [.. ApplicationCookie.CIBInformations.Select(t => new CIBLightMatchingDTOItem { CIBInformation = t })]
                        };
                        Calibratings = [.. Calibratings, item];
                        break;
                    }

                    break;
                }

                break;
            }

            return await GetResultAsync([.. Calibratings], false, cancellationToken);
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

            foreach (var selectedReviewItem in selectedReviewItems
                         .OrderBy(t => t.ProductivityInformation)
                         .ThenBy(t => t.OpticsApodizationModeEnum)
                         .ThenBy(t => t.OpticsPolarizationModeEnum)
                         .ThenBy(t => t.OpticsCollectorPolarizationModeEnum))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var title = $"{selectedReviewItem.ProductivityInformation}, {selectedReviewItem.OpticsApodizationModeEnum.Humanize()}, {selectedReviewItem.OpticsPolarizationModeEnum.Humanize()}, {selectedReviewItem.OpticsCollectorPolarizationModeEnum.Humanize()}";

                if (selectedReviewItem.IsCalibrated == false)
                {
                    errorMessageStringBuilder.AppendLine($"{title}: Error");
                    continue;
                }

                Cache.ProductivityInformation = selectedReviewItem.ProductivityInformation;

                Logger.LogHtmlInformation(title, HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header4, new HtmlQuote(new
                {
                    Cache.ProductivityInformation
                }), HtmlLogUniqueId.LoggingHtml());

                foreach (var item in selectedReviewItem.Items)
                {
                    item.HazeItems = [];
                    item.SilicaSphereItems = [];
                }

                await GetResultAsync([selectedReviewItem], true, cancellationToken);

                var htmlBullet = new HtmlBullet(new
                {
                    selectedReviewItem.ProductivityInformation,
                    selectedReviewItem.OpticsApodizationModeEnum,
                    selectedReviewItem.OpticsPolarizationModeEnum,
                    selectedReviewItem.OpticsCollectorPolarizationModeEnum,
                    Plot = new HtmlContainer([.. selectedReviewItem.PlotDataSources.Select(t => new HtmlExpand(t.Key.ToString(), new HtmlContainer(t.Value.GetAllHtmlPlot2DLinesCharts())))])
                });

                if (selectedReviewItem.IsVerified)
                    Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                else
                {
                    errorMessageStringBuilder.AppendLine($"{title}: Error");
                    Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                }
            }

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

    private async Task<bool> GetResultAsync(CIBLightMatchingDTO[] cibLightMatchingDTOs, bool isVerify, CancellationToken cancellationToken)
    {
        var detectImageDirectory = ImageFileDirectory;
        var engineParam = Cache.LightMatchingSetting.ToLightMatchingEngineParam(AlgorithmEngineTypeEnum.AlgoCSharp);

        var currentOpticsApodizationModeEnum = OpticsViewModel.GetApodizationMode();
        var currentOpticsPolarizationModeEnum = OpticsViewModel.GetPolarizationMode();
        var currentCollectorPolarizationModeEnum = OpticsViewModel.GetCollectorPolarizationMode();
        var cibInformations = ApplicationCookie.CIBInformations;

        try
        {
            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.ProductivityInformation,
                Cache.Item.MicroscopeLensInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.SilicaLaserLightInformation,
                Cache.Item.SilicaWaferDegree,
                Cache.Item.HazeFindBFMachinePosition,
                Cache.Item.SilicaSphereFindBFMachinePosition,
                Cache.Item.ImageWidth,
                Cache.Item.SilicaImageWidth,
                Cache.HazeCalibratingRetryTimes,
                Cache.SilicaSphereCalibratingRetryTimes,
                Cache.HazeThreshold,
                Cache.SilicaSphereThreshold,
                Cache.CalibratingHazeThreshold,
                Cache.CalibratingSilicaSphereThreshold,
                currentOpticsApodizationModeEnum,
                currentOpticsPolarizationModeEnum,
                currentCollectorPolarizationModeEnum,
                CIBInformations = new HtmlExpand(string.Empty, new HtmlTable([.. cibInformations.Select(t => t.ToHtmlAnonymous())])),
                detectImageDirectory,
                LightMatchingEngineParam = engineParam.ToHtmlAnonymous()
            }), HtmlLogUniqueId.LoggingHtml());

            CIBViewModel.SetL0K(cibInformations, false);
            CIBViewModel.SetAGC(cibInformations, true);
            CIBViewModel.SetCIBProfileModeEnum(cibInformations, CIBProfileModeEnum.PMTLog);

            await HazeAsync();

            await SilicaSphereAsync();

            Guard.IsTrue(Save(cibLightMatchingDTOs, cancellationToken));

            return isVerify == false
                ? cibLightMatchingDTOs.All(t => t.IsCalibrated)
                : cibLightMatchingDTOs.All(t => t.IsVerified);

            async Task HazeAsync()
            {
                var hazeBFPosition = StageViewModel.MachineToBrightFieldPosition(Cache.Item.HazeFindBFMachinePosition);
                StageViewModel.SetAbsoluteStageTheta(0d);
                StageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(hazeBFPosition, CalChipSiteModelEnum.HazeModel);

                Logger.LogHtmlInformation("Haze", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                foreach (var item in cibLightMatchingDTOs)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    OpticsViewModel.SetApodizationMode(item.OpticsApodizationModeEnum);
                    OpticsViewModel.SetPolarizationMode(item.OpticsPolarizationModeEnum);
                    OpticsViewModel.SetCollectorPolarizationMode(item.OpticsCollectorPolarizationModeEnum);

                    SelectedCalibratingItems = [item];

                    if (isVerify == false)
                        CIBViewModel.SetLightMatching(cibInformations, 0);
                    else
                        CIBViewModel.SetLightMatchings([.. item.Items.Select(tt => (tt.CIBInformation, tt.DigitalGain))]);

                    Logger.LogHtmlInformation($"{item.OpticsApodizationModeEnum.Humanize()}, {item.OpticsPolarizationModeEnum.Humanize()}, {item.OpticsCollectorPolarizationModeEnum.Humanize()}", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                    var times = 0;
                    do
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        Logger.LogHtmlInformation($"{times + 1}", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());

                        var cibPMTImages = await CIBViewModel.GetPMTImagesAsync(
                            Cache.ProductivityInformation,
                            StageCoordinateSystemEnum.Dark,
                            hazeBFPosition,
                            Cache.Item.ImageWidth,
                            cibInformations,
                            (true, null),
                            (true, null),
                            (true, null),
                            (false, Cache.Item.LaserLightInformation),
                            false,
                            cancellationToken,
                            isKeepRawImageCIBProfileModeEnum: true);

                        Logger.LogHtmlInformation("Images", HtmlHeaderLevelEnum.Header5, HtmlLogUniqueId.LoggingHtml());

                        foreach (var (index, darkFieldImage) in cibPMTImages.Index())
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            using var _ = darkFieldImage;
                            var itemItem = item.Items[index];

                            var imageFilePath = Path.Combine(detectImageDirectory, itemItem.CIBInformation.ToString(), $"{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.jpg");
                            darkFieldImage.Image.SaveImage(imageFilePath);

                            var itemItemData = new CIBLightMatchingDTOItem.Item
                            {
                                PMTValue = HostEnvironment.IsProduction() ? darkFieldImage.Image.GetIntensity().Average : Random.Shared.RandomDouble(1000, 2000),
                                RawImageFilePath = darkFieldImage.RawImageFilePath,
                                ImageFilePath = imageFilePath
                            };
                            itemItem.HazeItems = [.. itemItem.HazeItems, itemItemData];

                            Logger.LogHtmlInformation(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header6, new HtmlBullet(new
                            {
                                itemItemData.PMTValue,
                                itemItemData.ImageFilePath,
                                itemItemData.RawImageFilePath
                            }), HtmlLogUniqueId.LoggingHtml());
                        }

                        var results = (
                            from itemItem in item.Items
                            group itemItem by itemItem.CIBInformation.ChannelId
                            into g
                            orderby g.Key
                            select (
                                ChannelId: g.Key,
                                ItemItems: g.OrderBy(t => t.CIBInformation.PMTId).ToArray()
                            )).ToArray();

                        var resultList = new List<bool>();
                        foreach (var (channelId, itemItems) in results)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            var pmtValue = itemItems.Average(t => t.HazeItems[times].PMTValue);
                            var channelIdTargetPMTValue = item.HazeTargetPMTValues.GetOrAdd(channelId, _ => pmtValue);

                            foreach (var itemItem in itemItems)
                            {
                                cancellationToken.ThrowIfCancellationRequested();

                                itemItem.HazeItems[times].Error = itemItem.HazeItems[times].PMTValue - channelIdTargetPMTValue;
                                itemItem.HazeItems[times].IsOk = Math.Abs(itemItem.HazeItems[times].Error) <= (isVerify == false ? Cache.CalibratingHazeThreshold : Cache.ReviewHazeThreshold);
                                resultList.Add(itemItem.HazeItems[times].IsOk);

                                if (itemItem.HazeItems[times].IsOk || isVerify) continue;

                                itemItem.HazeItems[times].Result = -itemItem.HazeItems[times].Error;
                                itemItem.DigitalGain += itemItem.HazeItems[times].Result;

                                CIBViewModel.SetLightMatching([itemItem.CIBInformation], itemItem.DigitalGain);
                            }
                        }

                        var htmlBullet = new HtmlBullet(new
                        {
                            times,
                            item.ProductivityInformation,
                            item.OpticsApodizationModeEnum,
                            item.OpticsPolarizationModeEnum,
                            item.OpticsCollectorPolarizationModeEnum,
                            Plot = new HtmlContainer([.. item.PlotDataSources.Select(t => new HtmlExpand(t.Key.ToString(), new HtmlContainer(t.Value.GetAllHtmlPlot2DLinesCharts())))])
                        });

                        var result = resultList.All(t => t);
                        if (isVerify == false)
                            item.IsCalibrated = result;
                        else
                            item.IsVerified = result;

                        if (result)
                        {
                            LogDetails(true);
                            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());

                            break;
                        }

                        if (++times > Cache.HazeCalibratingRetryTimes - 1 || (isVerify && result == false))
                        {
                            LogDetails(false);
                            Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());

                            break;
                        }

                        Logger.LogHtmlInformation("Plots", HtmlHeaderLevelEnum.Header5, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                    } while (isVerify == false);

                    continue;

                    void LogDetails(bool isSuccess)
                    {
                        Logger.LogHtmlInformation("Details", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());
                        foreach (var itemItem in item.Items)
                        {
                            var itemItemData = itemItem.HazeItems[^1];
                            var htmlBullet = new HtmlBullet(new
                            {
                                itemItemData.PMTValue,
                                itemItemData.RawImageFilePath,
                                Image = new HtmlImage(itemItemData.ImageFilePath)
                            });

                            if (isSuccess) Logger.LogHtmlInformation(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header5, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                            else Logger.LogHtmlError(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header5, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                        }
                    }
                }
            }

            async Task SilicaSphereAsync()
            {
                StageViewModel.SetAbsoluteStageTheta(Cache.Item.SilicaWaferDegree);
                var silicaSphereBFPosition = StageViewModel.MachineToBrightFieldPosition(Cache.Item.SilicaSphereFindBFMachinePosition);
                StageViewModel.SetDarkFieldAbsoluteStageXyByNotAutoFocus(silicaSphereBFPosition, CalChipSiteModelEnum.ChuckModel);

                Logger.LogHtmlInformation("Silica Sphere", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                foreach (var item in cibLightMatchingDTOs)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    OpticsViewModel.SetApodizationMode(item.OpticsApodizationModeEnum);
                    OpticsViewModel.SetPolarizationMode(item.OpticsPolarizationModeEnum);
                    OpticsViewModel.SetCollectorPolarizationMode(item.OpticsCollectorPolarizationModeEnum);

                    if ((isVerify == false && item.IsCalibrated == false) || (isVerify && item.IsVerified == false)) break;
                    if (isVerify == false)
                        item.IsCalibrated = false;
                    else
                        item.IsVerified = false;

                    SelectedCalibratingItems = [item];

                    if (isVerify == false)
                        CIBViewModel.SetLightMatching(cibInformations, 0);
                    else
                        CIBViewModel.SetLightMatchings([.. item.Items.Select(tt => (tt.CIBInformation, tt.DigitalGainPlusMultiplicativeFactors))]);

                    Logger.LogHtmlInformation($"{item.OpticsApodizationModeEnum.Humanize()}, {item.OpticsPolarizationModeEnum.Humanize()}, {item.OpticsCollectorPolarizationModeEnum.Humanize()}", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                    // n*n 取样与寻峰结果局部承载: DTO 不再保存; 键为 itemItem, 每轮整体覆盖, per-item 日志读当轮值, LogDetails 读最后一轮值
                    var roundPeakResults = new Dictionary<CIBLightMatchingDTOItem, (LightMatchingResult Result, PeakFindResult PeakFind)>();

                    var times = 0;
                    do
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        Logger.LogHtmlInformation($"{times + 1}", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());

                        var cibPMTImages = await CIBViewModel.GetPMTImagesAsync(
                            Cache.ProductivityInformation,
                            StageCoordinateSystemEnum.Dark,
                            silicaSphereBFPosition,
                            Cache.Item.SilicaImageWidth,
                            cibInformations,
                            (true, null),
                            (true, null),
                            (true, null),
                            (false, Cache.Item.SilicaLaserLightInformation),
                            false,
                            cancellationToken,
                            isKeepRawImageCIBProfileModeEnum: true);

                        // 本轮逐路失败信息收集: 失败的只打印失败信息与图片, 本轮全部打印完后再统一抛出中断
                        var failureMessages = new List<string>();

                        foreach (var (index, darkFieldImage) in cibPMTImages.Index())
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            using var _ = darkFieldImage;
                            var itemItem = item.Items[index];

                            var imageFilePath = Path.Combine(detectImageDirectory, itemItem.CIBInformation.ToString(), $"{DateTimeHelper.DateTime2String(DateTime.Now, Constants.LongFileDateTimeFormat)}.png");
                            darkFieldImage.Image.SaveImage(imageFilePath); // 长图存jpg会报错

                            // 失败不立即中断: 先记录原因, 本轮全部打印完毕后统一抛出
                            string? failureMessage = null;

                            try
                            {
                                var lightMatchingRet = AlgorithmEngines.LightMatching(AlgorithmEngineTypeEnum.AlgoCSharp).Excute(
                                    darkFieldImage,
                                    engineParam,
                                    HtmlLogUniqueId);

                                if (lightMatchingRet.Data is null)
                                {
                                    failureMessage = lightMatchingRet.ErrorMsg;
                                }
                                else
                                {
                                    var lightMatchingResult = lightMatchingRet.Data;

                                    if (lightMatchingResult.PatchSamples.Any(t => t.IsSampled) == false)
                                    {
                                        var reason = lightMatchingResult.Corners.Length == 0 ? "CornersEmpty" : "AllSampleRectOutOfImage";
                                        failureMessage = $"Silica Sphere patch sampling failed. Reason={reason}, Image={darkFieldImage.RawImageFilePath}, PatchCount={lightMatchingResult.PatchSamples.Count}, OutOfImageCount={lightMatchingResult.PatchSamples.Count(t => t.IsSampled == false)}";
                                    }
                                    else
                                    {
                                        var responses = lightMatchingResult.PatchSamples.Where(t => t.IsSampled).Select(t => t.Mean).ToArray();
                                        var peak = responses.FindHistogramPeaks(engineParam.Bandwidth);

                                        if (peak.PeakResponse is not double peakResponse)
                                        {
                                            var topPeakPositions = string.Join(", ", peak.TopPeaks.Select(t => t.Position));
                                            failureMessage = $"Silica Sphere peak finding failed. Reason=TiedTopPeaks, Image={darkFieldImage.RawImageFilePath}, SampleCount={peak.SampleCount}, TopPeaks={topPeakPositions}";
                                        }
                                        else
                                        {
                                            var itemItemData = new CIBLightMatchingDTOItem.Item
                                            {
                                                PMTValue = HostEnvironment.IsProduction() ? peakResponse : Random.Shared.RandomDouble(1000, 2000),
                                                RawImageFilePath = darkFieldImage.RawImageFilePath,
                                                ImageFilePath = imageFilePath
                                            };

                                            roundPeakResults[itemItem] = (lightMatchingResult, peak);
                                            itemItem.SilicaSphereItems = [.. itemItem.SilicaSphereItems, itemItemData];
                                        }
                                    }
                                }
                            }
                            catch (Exception ex) when (ex is not OperationCanceledException)
                            {
                                failureMessage = $"Silica Sphere light matching failed. Reason=Exception, Image={darkFieldImage.RawImageFilePath}, Exception={ex.Message}";
                            }

                            if (failureMessage == null) continue;

                            failureMessages.Add($"{itemItem.CIBInformation}: {failureMessage}");
                            Logger.LogHtmlError(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header6, new HtmlBullet(new
                            {
                                Error = failureMessage,
                                darkFieldImage.RawImageFilePath,
                                Image = new HtmlImage(imageFilePath)
                            }), HtmlLogUniqueId.LoggingHtml());
                        }

                        // 本轮存在失败: 全部打印完毕后统一返回失败中断, 不再进入均值判定与 Details 汇总
                        if (failureMessages.Count > 0) ThrowHelper.ThrowArgumentException(string.Join("; ", failureMessages));

                        var results = (
                            from itemItem in item.Items
                            group itemItem by itemItem.CIBInformation.ChannelId
                            into g
                            orderby g.Key
                            select (
                                ChannelId: g.Key,
                                ItemItems: g.OrderBy(t => t.CIBInformation.PMTId).ToArray()
                            )).ToArray();

                        var resultList = new List<bool>();

                        item.SilicaSphereTargetPMTValue ??= results
                            .SelectMany(t => t.ItemItems)
                            .Select(t => t.SilicaSphereItems[times].PMTValue)
                            .Average();

                        item.SilicaSphereAveragePMTValues = [];

                        foreach (var (channelId, itemItems) in results)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            var channelIdAveragePMTValue = itemItems.Average(t => t.SilicaSphereItems[times].PMTValue);
                            item.SilicaSphereAveragePMTValues = new ConcurrentDictionary<int, double>(item.SilicaSphereAveragePMTValues) { [channelId] = channelIdAveragePMTValue };

                            var error = channelIdAveragePMTValue - item.SilicaSphereTargetPMTValue.Value;

                            foreach (var itemItem in itemItems)
                            {
                                cancellationToken.ThrowIfCancellationRequested();

                                itemItem.SilicaSphereItems[times].Error = error;
                                itemItem.SilicaSphereItems[times].IsOk = Math.Abs(itemItem.SilicaSphereItems[times].Error) <= (isVerify == false ? Cache.CalibratingSilicaSphereThreshold : Cache.ReviewSilicaSphereThreshold);
                                resultList.Add(itemItem.SilicaSphereItems[times].IsOk);

                                if (itemItem.SilicaSphereItems[times].IsOk || isVerify) continue;

                                itemItem.SilicaSphereItems[times].Result = -itemItem.SilicaSphereItems[times].Error;
                                itemItem.MultiplicativeFactors += itemItem.SilicaSphereItems[times].Result;

                                CIBViewModel.SetLightMatching([itemItem.CIBInformation], itemItem.DigitalGainPlusMultiplicativeFactors);
                            }
                        }

                        foreach (var itemItem in item.Items)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            var itemItemData = itemItem.SilicaSphereItems[times];
                            Logger.LogHtmlInformation(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header6, new HtmlBullet(new
                            {
                                itemItemData.PMTValue,
                                itemItemData.Error,
                                itemItemData.RawImageFilePath,
                                PeakFind = roundPeakResults[itemItem].PeakFind.ToHtmlAnonymous()
                            }), HtmlLogUniqueId.LoggingHtml());
                        }

                        var htmlBullet = new HtmlBullet(new
                        {
                            times,
                            item.ProductivityInformation,
                            item.OpticsApodizationModeEnum,
                            item.OpticsPolarizationModeEnum,
                            item.OpticsCollectorPolarizationModeEnum,
                            Error = CreateSilicaIterationError(),
                            RawImageFilePaths = CreateSilicaRawImage(),
                            SilicaResultPlot = CreateSilicaResultPlot(),
                            Plot = new HtmlContainer([.. item.PlotDataSources.Select(t => new HtmlExpand(t.Key.ToString(), new HtmlContainer(t.Value.GetAllHtmlPlot2DLinesCharts())))])
                        });

                        var result = resultList.All(t => t);
                        if (isVerify == false)
                            item.IsCalibrated = result;
                        else
                            item.IsVerified = result;

                        if (result)
                        {
                            LogDetails(true);
                            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());

                            break;
                        }

                        if (++times > Cache.SilicaSphereCalibratingRetryTimes - 1 || (isVerify && result == false))
                        {
                            LogDetails(false);
                            Logger.LogHtmlHeaderIsError(HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());

                            break;
                        }

                        Logger.LogHtmlInformation("Plots", HtmlHeaderLevelEnum.Header5, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                    } while (isVerify == false);

                    continue;

                    void LogDetails(bool isSuccess)
                    {
                        if (isSuccess) Logger.LogHtmlInformation("Details", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());
                        else Logger.LogHtmlError("Details", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());
                        foreach (var itemItem in item.Items)
                        {
                            var itemItemData = itemItem.SilicaSphereItems[^1];
                            var roundResult = roundPeakResults[itemItem];
                            var htmlBullet = new HtmlBullet(new
                            {
                                itemItemData.PMTValue,
                                PatchCount = roundResult.Result.PatchSamples.Count,
                                itemItemData.RawImageFilePath,
                                PeakFind = roundResult.PeakFind.ToHtmlAnonymous(),
                                Image = new HtmlImage(itemItemData.ImageFilePath)
                            });

                            if (isSuccess) Logger.LogHtmlInformation(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header5, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                            else Logger.LogHtmlError(itemItem.CIBInformation.ToString(), HtmlHeaderLevelEnum.Header5, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                        }
                    }

                    ((int ChannelId, CIBLightMatchingDTOItem[] ItemItems)[] grouped, int iterationCount) GetSilicaIterationContext()
                    {
                        var grouped = (
                            from itemItem in item.Items
                            group itemItem by itemItem.CIBInformation.ChannelId
                            into g
                            orderby g.Key
                            select (
                                ChannelId: g.Key,
                                ItemItems: g.OrderBy(t => t.CIBInformation.PMTId).ToArray()
                            )).ToArray();
                        var iterationCount = item.Items.Count == 0 ? 0 : item.Items.Min(t => t.SilicaSphereItems.Count);

                        return (grouped, iterationCount);
                    }

                    HtmlContainer CreateSilicaIterationError()
                    {
                        var (grouped, iterationCount) = GetSilicaIterationContext();

                        return new HtmlContainer(
                        [
                            .. grouped.Select(t => new HtmlExpand(
                                t.ChannelId.ToString(),
                                new HtmlTable(
                                [
                                    .. Enumerable.Range(0, iterationCount).Select(i => new
                                    {
                                        Times = i + 1,
                                        Target = item.SilicaSphereTargetPMTValue,
                                        Average = t.ItemItems.Average(x => x.SilicaSphereItems[i].PMTValue),
                                        t.ItemItems[0].SilicaSphereItems[i].Error
                                    })
                                ])))
                        ]);
                    }

                    HtmlContainer CreateSilicaRawImage()
                    {
                        var (grouped, iterationCount) = GetSilicaIterationContext();

                        return new HtmlContainer(
                        [
                            .. Enumerable.Range(0, iterationCount).Select(i => new HtmlExpand(
                                (i + 1).ToString(),
                                new HtmlTable(
                                [
                                    .. grouped.SelectMany(t => t.ItemItems.Select(itemItem => new
                                    {
                                        itemItem.CIBInformation,
                                        itemItem.SilicaSphereItems[i].RawImageFilePath
                                    }))
                                ])))
                        ]);
                    }

                    HtmlPlot2DLinesChart CreateSilicaResultPlot()
                    {
                        var (grouped, iterationCount) = GetSilicaIterationContext();

                        return new HtmlPlot2DLinesChart(
                        [
                            .. grouped.Select(t => (
                                t.ChannelId.ToString(),
                                Enumerable.Range(0, iterationCount).Select(i => new Point(i + 1, t.ItemItems[0].SilicaSphereItems[i].Error)).ToArray()))
                        ], "Times - Error");
                    }
                }
            }
        }
        finally
        {
            OpticsViewModel.SetApodizationMode(currentOpticsApodizationModeEnum);
            OpticsViewModel.SetPolarizationMode(currentOpticsPolarizationModeEnum);
            OpticsViewModel.SetCollectorPolarizationMode(currentCollectorPolarizationModeEnum);
            CIBViewModel.SetAGC(cibInformations, true);
            CIBViewModel.SetCIBProfileModeEnum(cibInformations, CIBProfileModeEnum.PMTLog);
            CIBViewModel.SetLightMatching(cibInformations, 0);
            StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.SilicaSphereFindBFMachinePosition), CalChipSiteModelEnum.ChuckModel);
        }
    }

    private bool Save(IReadOnlyList<CIBLightMatchingDTO> dtos, CancellationToken cancellationToken) => InvokeSave(update =>
    {
        update(Cache);

        foreach (var dto in dtos)
        {
            update(dto);
            Calibrations =
            [
                dto.Clone(),
                .. Calibrations.Where(t => (t.ProductivityInformation == dto.ProductivityInformation
                                            && t.OpticsApodizationModeEnum == dto.OpticsApodizationModeEnum
                                            && t.OpticsPolarizationModeEnum == dto.OpticsPolarizationModeEnum
                                            && t.OpticsCollectorPolarizationModeEnum == dto.OpticsCollectorPolarizationModeEnum) == false)
            ];
        }

        ApplicationCookieService.SetCalibrations(Calibrations, cancellationToken);
        ApplicationCookieService.SetCache(Cache, cancellationToken);
    });

    public override void UpdateEntryStatus(CalibrationDTOBase[] calibrations, CancellationToken cancellationToken)
    {
        var temps = Guard.IsAssignableToTypeAndReturn<CIBLightMatchingDTO[]>(calibrations);
        var status = Entry.Status;

        CalibratingStatuses =
        [
            .. ApplicationCookie.ProductivityInformations.Select(t => new ProductivityInformationStatus { SelectedItem = t, IsCalibrated = false })
        ];

        Calibrations =
        [
            .. temps
                .Where(t => ApplicationCookie.ProductivityInformations.Contains(t.ProductivityInformation)
                            && ApplicationCookie.OpticsApodizationModeEnums.Contains(t.OpticsApodizationModeEnum)
                            && ApplicationCookie.OpticsPolarizationModeEnums.Contains(t.OpticsPolarizationModeEnum)
                            && ApplicationCookie.OpticsCollectorPolarizationModeEnums.Contains(t.OpticsCollectorPolarizationModeEnum))
                .DistinctBy(t => (t.ProductivityInformation, t.OpticsApodizationModeEnum, t.OpticsPolarizationModeEnum, t.OpticsCollectorPolarizationModeEnum))
                .Select(t =>
                {
                    t.Items = [.. t.Items.Where(i => ApplicationCookie.CIBInformations.Contains(i.CIBInformation))];
                    if (t.IsCalibrated) t.IsCalibrated = t.Items.Count == ApplicationCookie.CIBInformations.Count;

                    return t;
                })
        ];

        foreach (var calibratingStatus in CalibratingStatuses)
        {
            calibratingStatus.IsCalibrated = Calibrations.Where(t => t.ProductivityInformation == calibratingStatus.SelectedItem && t.IsCalibrated)
                    .SelectMany(t => t.Items)
                    .Count() == ApplicationCookie.OpticsApodizationModeEnums.Count * ApplicationCookie.OpticsPolarizationModeEnums.Count * ApplicationCookie.OpticsCollectorPolarizationModeEnums.Count
                * ApplicationCookie.CIBInformations.Count;
        }

        status.TotalCalibrationCount = ApplicationCookie.ProductivityInformations.Count
                                       * ApplicationCookie.OpticsApodizationModeEnums.Count * ApplicationCookie.OpticsPolarizationModeEnums.Count * ApplicationCookie.OpticsCollectorPolarizationModeEnums.Count
                                       * ApplicationCookie.CIBInformations.Count;
        status.CalibratedCount = Calibrations.Where(t => t.IsCalibrated)
            .SelectMany(t => t.Items)
            .Count();
        status.VerifiedCount = Calibrations.Where(t => t.IsVerified)
            .SelectMany(t => t.Items)
            .Count();

        var detailList = new List<CalibrationViewModelStatus.Detail>(status.TotalCalibrationCount);
        foreach (var productivityInformation in ApplicationCookie.ProductivityInformations)
        {
            foreach (var opticsApodizationModeEnum in ApplicationCookie.OpticsApodizationModeEnums)
            {
                foreach (var opticsPolarizationModeEnum in ApplicationCookie.OpticsPolarizationModeEnums)
                {
                    foreach (var opticsCollectorPolarizationModeEnum in ApplicationCookie.OpticsCollectorPolarizationModeEnums)
                    {
                        var item = Calibrations.SingleOrDefault(t => t.ProductivityInformation == productivityInformation
                                                                     && t.OpticsApodizationModeEnum == opticsApodizationModeEnum
                                                                     && t.OpticsPolarizationModeEnum == opticsPolarizationModeEnum
                                                                     && t.OpticsCollectorPolarizationModeEnum == opticsCollectorPolarizationModeEnum);

                        foreach (var cibInformation in ApplicationCookie.CIBInformations)
                        {
                            var itemData = item?.Items?.SingleOrDefault(i => i.CIBInformation == cibInformation);

                            detailList.Add(new CalibrationViewModelStatus.Detail(
                                $"{productivityInformation}/{opticsApodizationModeEnum}/{opticsPolarizationModeEnum}/{opticsCollectorPolarizationModeEnum}/{cibInformation}",
                                item is not null
                                    ? item.IsCalibrated ? itemData is not null : null
                                    : null,
                                item is not null
                                    ? item.IsVerified ? itemData is not null : null
                                    : null));
                        }
                    }
                }
            }
        }

        status.Details = detailList;
    }

    #endregion 校准
}