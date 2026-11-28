using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Core.Algorithm.Models.ROOS;
using Core.Models.Enums.HardwareType;
using Core.Models.Enums.Stage;
using Core.Models.Models;
using Core.Models.Models.CIB.YPixelSize;
using Core.Models.Models.Common.Cookies;
using Core.Models.Models.Common.Status;
using Core.Models.Models.Microscope.CalChip;
using Core.Models.Models.Optics.ROOS;
using MathNet.Numerics;
using MathNet.Numerics.LinearAlgebra;
using Microsoft.Extensions.Hosting;
using Net.Utilities.Algorithms.Modules.CurveFitting;
using Net.Utilities.Attributes;
using Net.Utilities.Calibration;
using Net.Utilities.Enums;
using Net.Utilities.Helpers.Helpers.Files;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.Nlog.Extensions;
using Net.Utilities.ScottPlot.Extensions;
using Net.Utilities.SourceGenerators.Calibration.Attributes;
using Net.Utilities.WPF.Enums;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Constants = Net.Utilities.Models.Constants;

namespace CugaCalibration.ViewModels.Optics;

[IOCAppService(ServiceType = typeof(OpticsROOSViewModel), IOCLifetimeEnum = IOCLifeTimeEnum.Singleton)]
public sealed partial class OpticsROOSViewModel : CalibrationViewModelBase<OpticsROOSCache>
{
    #region 属性

    public override string CalibrateDirectoryName => Cache.ProductivityInformation.ToString();

    public override string CalibrateFileName => Cache.ProductivityInformation.ToString();

    public override IReadOnlyList<CalibrationItemStep> CalibrationSteps { get; } =
    [
        new() { StepName = "Select Productivity" },
        new() { StepName = "Image Param" },
        new() { StepName = "Find Position" },
        new() { StepName = "ROOS" }
    ];

    #region 界面相关

    #region Calibrate

    [ObservableProperty]
    public partial OpticsROOSDTO CalibratingItem { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<ProductivityInformationStatus> CalibratingStatuses { get; set; } = [];

    #endregion Calibrate

    [ObservableProperty]
    public partial IReadOnlyList<OpticsROOSDTO> Reviews { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<OpticsROOSDTO> SelectedReviews { get; set; } = [];

    #endregion 界面相关

    #region 缓存

    [RecipeCache]
    [ObservableProperty]
    public override partial OpticsROOSCache Cache { get; set; } = new();

    [DefaultCache]
    [ObservableProperty]
    public partial OpticsROOSDTO[] Calibrations { get; set; } = [];

    [ObservableProperty]
    public partial MicroscopeCalChipDTO MicroscopeCalChip { get; set; } = new();

    [ObservableProperty]
    public partial CIBYPixelSizeDTO[] CIBYPixelSizes { get; set; } = [];

    #endregion 缓存

    #endregion 属性

    /// <summary>
    /// 拟合缓冲像素: 排除边缘擦图像上下边界的临界点, 其边缘检测不可靠
    /// </summary>
    private const double FitEdgeMarginPixel = 5d;

    #region 控制校准业务

    protected override async Task<bool> LoadedingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        if (ApplicationCookie.HardwareStateConfig.MotorHardwares[HardwareMotorTypeEnum.ROOS].Enabled == false)
        {
            DialogWindowProvider.ShowDialog("Please enable the ROOS motor!", DialogButtonsEnum.OK, DialogIconEnum.Warning);
            return false;
        }

        MicroscopeCalChip = ApplicationCookieService.GetCalibration<MicroscopeCalChipDTO>(cancellationToken);
        CIBYPixelSizes = ApplicationCookieService.GetCalibrations<CIBYPixelSizeDTO>(cancellationToken);

        Cache = ApplicationCookieService.GetCache<OpticsROOSCache>(cancellationToken);
        Calibrations = ApplicationCookieService.GetCalibrations<OpticsROOSDTO>(cancellationToken);

        UpdateEntryStatus(Unsafe.As<CalibrationDTOBase[]>(Calibrations), cancellationToken);

        return true;
    }

    protected override async Task<bool> ReviewingAsync(CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        Reviews =
        [
            .. Calibrations
                .OrderBy(t => t.ProductivityInformation)
        ];

        return Reviews.Count > 0;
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
        await Task.CompletedTask.ConfigureAwait(false);

        switch (CalibrationStepIndex)
        {
            case 0:

                return true;

            case 1:
                await MicroscopeViewModel.SwitchMicroscopeLensInformationAsync(Cache.MicroscopeLensInformation, cancellationToken: cancellationToken);

                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(
                    Cache.Item.FindBFMachinePosition == Point.Origin
                        ? MicroscopeCalChip.GetBFMachinePosition(Cache.CalChipSiteModelEnum)
                        : Cache.Item.FindBFMachinePosition), Cache.CalChipSiteModelEnum);

                return true;

            case 2:

            case 3:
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
            Cache.Item.OriginImageYPixelHeight = Cache.ProductivityInformation.OriginYPixels;

            Cache.Item.CurrentConfigROOSPos = OpticsViewModel.GetROOSMotorAbsoluteValue();
            (Cache.Item.StartROOSPos, Cache.Item.StopROOSPos, Cache.Item.StepROOSPos) = OpticsViewModel.GetROOSMotorRouteRange();
            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.MicroscopeLensInformation,
                Cache.ProductivityInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.CIBInformation,
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous()),
                OpticsConfiguration = new HtmlQuote(Cache.Item.OpticsConfiguration.ToHtmlAnonymous()),
                Cache.Item.CurrentConfigROOSPos,
                Cache.Item.OriginImageYPixelHeight,
                ROOSLimitMinPos = Cache.Item.StartROOSPos,
                ROOSLimitMaxPos = Cache.Item.StopROOSPos,
                ROOSMotorAccuracy = Cache.Item.StepROOSPos
            }), HtmlLogUniqueId.LoggingHtml());

            return ApplicationCookie.MicroscopeLensInformations.Contains(Cache.MicroscopeLensInformation)
                   && ApplicationCookie.ProductivityInformations.Contains(Cache.ProductivityInformation)
                   && ApplicationCookie.LaserLightInformations.Contains(Cache.Item.LaserLightInformation)
                   && ApplicationCookie.CIBInformations.Contains(Cache.Item.CIBInformation);
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step2Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(() =>
        {
            Cache.Item.FindBFMachinePosition = StageViewModel.GetMachineStagePosition();

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.Item.FindBFMachinePosition
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private Task Step3Async(CancellationToken cancellationToken)
    {
        return InvokeCalibrateAsync(async () =>
        {
            var detectImageDirectory = ImageFileDirectory;

            var (limitMinPos, limitMaxPos, motorAccuracy) = OpticsViewModel.GetROOSMotorRouteRange();
            Guard.IsInRange(Cache.Item.StartROOSPos, limitMinPos, limitMaxPos);
            Guard.IsInRange(Cache.Item.StopROOSPos, limitMinPos, limitMaxPos);
            Guard.IsGreaterThanOrEqualTo(Cache.Item.StepROOSPos, motorAccuracy);
            Guard.IsLessThan(Cache.Item.StartROOSPos, Cache.Item.StopROOSPos);

            var yPixelSize = GuardExtensions.IsNotNullAndReturn(
                CIBYPixelSizes.SingleOrDefault(t => t.ProductivityInformation == Cache.ProductivityInformation && t.PmtId == Cache.Item.CIBInformation.PMTId)?.YPixelSize,
                $"CIB {Cache.Item.CIBInformation} y pixel size calibration result is empty!");

            Cache.Item.IdealImageYPixelHeight = Cache.Item.IdealImageYUmHeight / yPixelSize;
            var delays = CIBViewModel.GetDelays(Cache.ProductivityInformation, [Cache.Item.CIBInformation]);

            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                Cache.MicroscopeLensInformation,
                Cache.ProductivityInformation,
                Cache.Item.LaserLightInformation,
                Cache.Item.CIBInformation,
                Cache.Item.FindBFMachinePosition,
                Cache.Item.ROOSAlignOffsetThreshold,
                Cache.FitRSquaredThreshold,
                Cache.FitResidualThreshold,
                detectImageDirectory,
                CIBConfiguration = new HtmlQuote(Cache.Item.CIBConfiguration.ToHtmlAnonymous()),
                ImageConfig = new HtmlQuote(new
                {
                    Cache.Item.CIBInformation,
                    Cache.Item.ImageWidth,
                    yPixelSize,
                    Cache.Item.IdealImageYUmHeight,
                    Cache.Item.IdealImageYPixelHeight,
                    Cache.Item.OriginImageYPixelHeight,
                }),
                ROOSMotorParam = new HtmlQuote(new
                {
                    Cache.Item.CurrentConfigROOSPos,
                    Cache.Item.StartROOSPos,
                    Cache.Item.StopROOSPos,
                    Cache.Item.StepROOSPos
                }),
                Delays = new HtmlTable(delays)
            }), HtmlLogUniqueId.LoggingHtml());

            CalibratingItem = new OpticsROOSDTO
            {
                ProductivityInformation = Cache.ProductivityInformation
            };

            try
            {
                #region 硬件安装对中验证

                var initialOpticsROOSDTOItem = new OpticsROOSDTOItem { ROOSPos = (Cache.Item.StartROOSPos + Cache.Item.StopROOSPos) / 2d };

                if (await GetImageCropYPixelPositionByCurrentROOSAsync(initialOpticsROOSDTOItem, false, cancellationToken) == false)
                {
                    Logger.LogHtmlError("Align Verify Failed: ROOS engine failed!", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                    return false;
                }

                var roosCenterYPixelPos = (initialOpticsROOSDTOItem.EndImageYPixel + initialOpticsROOSDTOItem.StartImageYPixel) / 2d;
                var alignOffsetPix = roosCenterYPixelPos - Cache.Item.OriginImageYPixelHeight / 2d;
                var alignOffsetUm = alignOffsetPix * yPixelSize;

                Logger.LogHtmlInformation("Align Verify", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
                {
                    roosCenterYPixelPos,
                    alignOffsetPix,
                    alignOffsetUm
                }), HtmlLogUniqueId.LoggingHtml());

                if (Math.Abs(alignOffsetUm) > Cache.Item.ROOSAlignOffsetThreshold && HostEnvironment.IsDevelopment() == false)
                {
                    Logger.LogHtmlError("ROOS center offset is out of threshold!", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
                    return false;
                }

                #endregion

                Logger.LogHtmlInformation("Calibration", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());

                var roosMotorAbsoluteValues = Generate.LinearRange(Cache.Item.StartROOSPos, Cache.Item.StepROOSPos, Cache.Item.StopROOSPos);
                foreach (var roosMotorAbsoluteValue in roosMotorAbsoluteValues)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var opticsROOSDTOItem = new OpticsROOSDTOItem { ROOSPos = roosMotorAbsoluteValue };

                    await GetImageCropYPixelPositionByCurrentROOSAsync(opticsROOSDTOItem, false, cancellationToken);

                    CalibratingItem.Items = [.. CalibratingItem.Items, opticsROOSDTOItem];
                }

                // 非法点: 任一边被图像上下边界裁剪, 两侧均按容差对称判定
                var illegalPoints = CalibratingItem.Items.Where(t => t.StartImageYPixel < Constants.Tolerance || t.EndImageYPixel > Cache.Item.OriginImageYPixelHeight - Constants.Tolerance).ToList();
                CalibratingItem.IllegalPoints = [.. illegalPoints.Select(t => new Point(t.ROOSPos, t.CropImageYPixelHeight))];

                // 拟合点: 双边全可见段（两条边均为真实边缘且随电机变化, 斜率最高段）, 加缓冲带排除擦边界的临界点
                Point[] fitPoints =
                [
                    .. CalibratingItem.Items
                        .Where(t => t.StartImageYPixel > FitEdgeMarginPixel && t.EndImageYPixel < Cache.Item.OriginImageYPixelHeight - FitEdgeMarginPixel && t.CropImageYPixelHeight >= 1)
                        .Select(tt => new Point(tt.ROOSPos, tt.CropImageYPixelHeight))
                ];

                if (fitPoints.Length < 2)
                {
                    Logger.LogHtmlError("Calibration Failed: Fit points is not enough!", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                    {
                        ScatterPlotControl = new HtmlContainer([.. CalibratingItem.PlotDataSource.GetAllHtmlPlot2DLinesCharts()])
                    }), HtmlLogUniqueId.LoggingHtml());

                    return false;
                }

                var (slope, intercept, rSquared, yPredicted) = PolynomialCurve.Fit1(
                    Vector<double>.Build.DenseOfEnumerable(fitPoints.Select(t => t.X)),
                    Vector<double>.Build.DenseOfEnumerable(fitPoints.Select(t => t.Y)));

                // 拟合残差剔除: 过边界过滤但仍大幅偏离初拟合直线的点视为误识别, 剔除后重拟合
                Point[] residualOutlierPoints = [];
                if (Cache.FitResidualThreshold > 0 && fitPoints.Length >= 3)
                {
                    residualOutlierPoints =
                    [
                        .. fitPoints.Index()
                            .Where(t => Math.Abs(t.Item.Y - yPredicted[t.Index]) > Cache.FitResidualThreshold)
                            .Select(t => t.Item)
                    ];

                    if (residualOutlierPoints.Length > 0)
                    {
                        fitPoints =
                        [
                            .. fitPoints.Index()
                                .Where(t => Math.Abs(t.Item.Y - yPredicted[t.Index]) <= Cache.FitResidualThreshold)
                                .Select(t => t.Item)
                        ];

                        if (fitPoints.Length < 2)
                        {
                            CalibratingItem.ResidualOutlierPoints = residualOutlierPoints;
                            Logger.LogHtmlError("Calibration Failed: Fit points is not enough after residual filter!", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                            {
                                Cache.FitResidualThreshold,
                                ResidualOutlierPoints = residualOutlierPoints,
                                ScatterPlotControl = new HtmlContainer([.. CalibratingItem.PlotDataSource.GetAllHtmlPlot2DLinesCharts()])
                            }), HtmlLogUniqueId.LoggingHtml());

                            return false;
                        }

                        (slope, intercept, rSquared, yPredicted) = PolynomialCurve.Fit1(
                            Vector<double>.Build.DenseOfEnumerable(fitPoints.Select(t => t.X)),
                            Vector<double>.Build.DenseOfEnumerable(fitPoints.Select(t => t.Y)));
                    }
                }

                CalibratingItem.Slope = slope;
                CalibratingItem.Intercept = intercept;
                CalibratingItem.RSquared = rSquared;
                CalibratingItem.FitPoints = [.. fitPoints.Index().Select(t => new Point(t.Item.X, yPredicted[t.Index]))];
                CalibratingItem.ResidualOutlierPoints = residualOutlierPoints;

                if (rSquared < Cache.FitRSquaredThreshold)
                {
                    // r² 是多段函数混段的直接指标: 双边全可见段被裁剪段或临界点污染时斜率被稀释, 解出的 ROOSPos 不可信
                    Logger.LogHtmlError($"Calibration Failed: R squared {rSquared} < {Cache.FitRSquaredThreshold}", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                    {
                        CalibratingItem.Slope,
                        CalibratingItem.Intercept,
                        CalibratingItem.RSquared,
                        Cache.FitResidualThreshold,
                        CalibratingItem.ResidualOutlierPoints,
                        ScatterPlotControl = new HtmlContainer([.. CalibratingItem.PlotDataSource.GetAllHtmlPlot2DLinesCharts()])
                    }), HtmlLogUniqueId.LoggingHtml());

                    return false;
                }

                var resultOpticsROOSDTOItem = new OpticsROOSDTOItem
                {
                    ROOSPos = (Cache.Item.IdealImageYPixelHeight - intercept) / slope
                };

                var isResultImageOk = await GetImageCropYPixelPositionByCurrentROOSAsync(resultOpticsROOSDTOItem, false, cancellationToken);
                CalibratingItem.ResultDTOItem = resultOpticsROOSDTOItem.Clone();
                if (isResultImageOk) CalibratingItem.ResultDTOItem.ConvertYPixelToNearestEvenPrecise(); // 取偶数
                var result = isResultImageOk && (HostEnvironment.IsDevelopment() || resultOpticsROOSDTOItem.ROOSPos >= Cache.Item.StartROOSPos && resultOpticsROOSDTOItem.ROOSPos <= Cache.Item.StopROOSPos);
                CalibratingItem.IsCalibrated = result;

                Guard.IsTrue(Save([CalibratingItem], cancellationToken));

                Logger.LogHtmlInformation($"Calibration {(result ? "OK" : "Failed")}", HtmlHeaderLevelEnum.Header3, new HtmlBullet(new
                {
                    CalibratingItem.Slope,
                    CalibratingItem.Intercept,
                    CalibratingItem.RSquared,
                    Cache.FitResidualThreshold,
                    CalibratingItem.ResidualOutlierPoints,
                    alignOffsetPix,
                    CalibratingItem.ResultDTOItem.ROOSPos,
                    CalibratingItem.ResultDTOItem.StartImageYPixel,
                    CalibratingItem.ResultDTOItem.EndImageYPixel,
                    CalibratingItem.ResultDTOItem.CropImageYPixelHeight,
                    isResultImageOk,
                    CornerPoints = CalibratingItem.IllegalPoints,
                    ScatterPlotControl = new HtmlContainer([.. CalibratingItem.PlotDataSource.GetAllHtmlPlot2DLinesCharts()])
                }), HtmlLogUniqueId.LoggingHtml());

                return result;
            }
            finally
            {
                OpticsViewModel.SetROOSMotorAbsoluteValue(Cache.Item.CurrentConfigROOSPos);
                StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition), Cache.CalChipSiteModelEnum);
            }
        });
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task VerifyActionAsync(CancellationToken cancellationToken)
    {
        var selectedReviews = SelectedReviews.ToList();

        if (selectedReviews.Count == 0)
        {
            DialogWindowProvider.ShowDialog("Please select a review item!", DialogButtonsEnum.OK, DialogIconEnum.Warning);
            return;
        }

        await InvokeVerifyAsync(async () =>
        {
            Logger.LogHtmlInformation("Param", HtmlHeaderLevelEnum.Header3, new HtmlQuote(new
            {
                CropYPixelExtendCoefficient = Cache.ExtendCoefficient,
                Cache.ROOSExtendPixel,
                Cache.VerifyThreshold
            }), HtmlLogUniqueId.LoggingHtml());

            Logger.LogHtmlInformation("Details", HtmlHeaderLevelEnum.Header3, HtmlLogUniqueId.LoggingHtml());
            var errorMessageStringBuilder = new StringBuilder();

            foreach (var selectedReviewItem in selectedReviews)
            {
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    Cache.ProductivityInformation = selectedReviewItem.ProductivityInformation;

                    var opticsROOSDTOItem = selectedReviewItem.ResultDTOItem.Clone();

                    var roosExtendPos = (Cache.ROOSExtendPixel * 2 - selectedReviewItem.Intercept) / selectedReviewItem.Slope;
                    opticsROOSDTOItem.ROOSPos = opticsROOSDTOItem.ROOSPos * Cache.ExtendCoefficient + roosExtendPos;

                    var extendIdeaImageYPixelHeight = Cache.Item.IdealImageYPixelHeight * Cache.ExtendCoefficient;
                    var extendPix = (extendIdeaImageYPixelHeight - Cache.Item.IdealImageYPixelHeight) / 2d;
                    opticsROOSDTOItem.StartImageYPixel -= extendPix;
                    opticsROOSDTOItem.EndImageYPixel += extendPix;
                    opticsROOSDTOItem.ConvertYPixelToNearestEvenPrecise();

                    if (await GetImageCropYPixelPositionByCurrentROOSAsync(opticsROOSDTOItem, true, cancellationToken) == false)
                    {
                        selectedReviewItem.IsVerified = false;
                        selectedReviewItem.ResultDTOItem.FilePath = opticsROOSDTOItem.FilePath;
                        selectedReviewItem.ResultDTOItem.DrawFilePath = opticsROOSDTOItem.DrawFilePath;
                        errorMessageStringBuilder.AppendLine($"{selectedReviewItem.ProductivityInformation}: {selectedReviewItem.IsOk}");
                        Logger.LogHtmlError($"Error: {selectedReviewItem.ProductivityInformation}, ROOS engine failed", HtmlHeaderLevelEnum.Header4, HtmlLogUniqueId.LoggingHtml());

                        continue;
                    }

                    var imageCropYPixelOffset = extendIdeaImageYPixelHeight - opticsROOSDTOItem.CropImageYPixelHeight;

                    var verifyResult = Math.Abs(imageCropYPixelOffset) <= Cache.VerifyThreshold;

                    selectedReviewItem.IsVerified = HostEnvironment.IsDevelopment() || verifyResult;
                    selectedReviewItem.ResultDTOItem.FilePath = opticsROOSDTOItem.FilePath;
                    selectedReviewItem.ResultDTOItem.DrawFilePath = opticsROOSDTOItem.DrawFilePath;

                    var htmlBullet = new HtmlBullet(new
                    {
                        Cache.Item.IdealImageYPixelHeight,
                        extendIdeaImageYPixelHeight,
                        calibrationDetails = new HtmlQuote(new
                        {
                            selectedReviewItem.ResultDTOItem.ROOSPos,
                            selectedReviewItem.ResultDTOItem.StartImageYPixel,
                            selectedReviewItem.ResultDTOItem.EndImageYPixel,
                            selectedReviewItem.ResultDTOItem.CropImageYPixelHeight
                        }),
                        VerifyResult = new HtmlQuote(new
                        {
                            roosExtendPos,
                            opticsROOSDTOItem.ROOSPos,
                            opticsROOSDTOItem.StartImageYPixel,
                            opticsROOSDTOItem.EndImageYPixel,
                            opticsROOSDTOItem.CropImageYPixelHeight
                        })
                    });

                    if (selectedReviewItem.IsOk)
                        Logger.LogHtmlInformation($"OK: {selectedReviewItem.ProductivityInformation}", HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                    else
                    {
                        errorMessageStringBuilder.AppendLine($"{selectedReviewItem.ProductivityInformation}: {selectedReviewItem.IsOk}");
                        Logger.LogHtmlError($"Error: {selectedReviewItem.ProductivityInformation},ImageCropYPixelOffset: {imageCropYPixelOffset}", HtmlHeaderLevelEnum.Header4, htmlBullet, HtmlLogUniqueId.LoggingHtml());
                    }

                    Logger.LogHtmlInformation("Applied Result:", HtmlHeaderLevelEnum.Header4, new HtmlBullet(new
                    {
                        opticsROOSDTOItem.ROOSPos,
                        opticsROOSDTOItem.StartImageYPixel,
                        opticsROOSDTOItem.EndImageYPixel,
                        opticsROOSDTOItem.CropImageYPixelHeight
                    }), HtmlLogUniqueId.LoggingHtml());
                }
                finally
                {
                    OpticsViewModel.SetROOSMotorAbsoluteValue(Cache.Item.CurrentConfigROOSPos);
                }
            }

            Guard.IsTrue(Save(selectedReviews, cancellationToken));

            var result = selectedReviews.All(t => t.IsOk);

            DialogWindowProvider.ShowDialog($"""
                                             Verify : {(result ? "OK" : "Failed")}
                                             {errorMessageStringBuilder}
                                             """,
                DialogButtonsEnum.OK,
                result ? DialogIconEnum.Information : DialogIconEnum.Warning);

            StageViewModel.SetBrightFieldAbsoluteStageXy(StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition), Cache.CalChipSiteModelEnum);

            return result;
        }).ConfigureAwait(false);
    }

    private bool Save(IReadOnlyList<OpticsROOSDTO> dtos, CancellationToken cancellationToken) => InvokeSave(update =>
    {
        update(Cache);

        foreach (var dto in dtos)
        {
            update(dto);
            Calibrations =
            [
                .. Calibrations.Where(t => t.ProductivityInformation != dto.ProductivityInformation),
                dto.Clone()
            ];
        }

        CacheProvider.SetArray(Calibrations, cancellationToken);
        RecipeCacheProvider.Set(Cache, cancellationToken);
    });

    public override void UpdateEntryStatus(CalibrationDTOBase[] calibrations, CancellationToken cancellationToken)
    {
        var temps = Guard.IsAssignableToTypeAndReturn<OpticsROOSDTO[]>(calibrations);
        var status = Entry.Status;

        CalibratingStatuses =
        [
            .. ApplicationCookie.ProductivityInformations.Select(t => new ProductivityInformationStatus { SelectedItem = t, IsCalibrated = false })
        ];

        Calibrations =
        [
            .. temps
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

    #region 算法

    private async Task<bool> GetImageCropYPixelPositionByCurrentROOSAsync(OpticsROOSDTOItem opticsROOSDTOItem, bool isReview, CancellationToken cancellationToken)
    {
        OpticsViewModel.SetROOSMotorAbsoluteValue(opticsROOSDTOItem.ROOSPos);

        var darkFieldImageDto = await CIBViewModel.GetPMTImageAsync(
            Cache.ProductivityInformation,
            StageCoordinateSystemEnum.Dark,
            StageViewModel.MachineToBrightFieldPosition(Cache.Item.FindBFMachinePosition),
            Cache.Item.ImageWidth,
            Cache.Item.CIBInformation,
            (false, Cache.CalChipSiteModelEnum),
            (false, Cache.Item.OpticsConfiguration),
            (false, Cache.Item.CIBConfiguration),
            (false, Cache.Item.LaserLightInformation),
            false,
            cancellationToken,
            customImageHeight: isReview ? (opticsROOSDTOItem.StartImageYPixel, opticsROOSDTOItem.EndImageYPixel) : (0, Cache.Item.OriginImageYPixelHeight));

        using var _ = darkFieldImageDto;

        var imageFileDirectory = Path.Combine(ImageFileDirectory, Cache.ProductivityInformation.ToString());
        var fileName = $"ROOS_POS_({opticsROOSDTOItem.ROOSPos:f3})_Guid({HtmlLogUniqueId}).jpg";

        opticsROOSDTOItem.FilePath = Path.Combine(imageFileDirectory, fileName);
        opticsROOSDTOItem.OriginFilePath = darkFieldImageDto.RawImageFilePath;
        darkFieldImageDto.Image.SaveImage(opticsROOSDTOItem.FilePath);

        try
        {
            Logger.LogHtmlInformation($"ROOS Pos: {opticsROOSDTOItem.ROOSPos:0.###} mm", HtmlHeaderLevelEnum.Header5, HtmlLogUniqueId.LoggingHtml());

            var ret = AlgorithmEngines.ROOS(Cache.AlgorithmEngineTypeEnum)
                .Excute(darkFieldImageDto, Cache.ROOSSetting.ToROOSEngineParam(Cache.AlgorithmEngineTypeEnum), HtmlLogUniqueId);
            var data = ret.Data;
            if (ret.Success == false || data is null)
            {
                opticsROOSDTOItem.DrawFilePath = opticsROOSDTOItem.FilePath;
                return false;
            }

            opticsROOSDTOItem.StartImageYPixel = data.StartImageYPixel;
            opticsROOSDTOItem.EndImageYPixel = data.EndImageYPixel;

            opticsROOSDTOItem.DrawFilePath = Path.Combine(imageFileDirectory, "Draw", fileName);
            DirectoryHelper.CreateFileDirectoryIfNotExists(opticsROOSDTOItem.DrawFilePath);
            using var drawingImage = data.DrawingImage;
            drawingImage.SaveImage(opticsROOSDTOItem.DrawFilePath);

            Logger.LogHtmlHeaderIsOk(HtmlHeaderLevelEnum.Header6, new HtmlBullet(new
            {
                darkFieldImageDto.CIBInformation,
                darkFieldImageDto.Size,
                opticsROOSDTOItem.OriginFilePath,
                opticsROOSDTOItem.ROOSPos,
                opticsROOSDTOItem.StartImageYPixel,
                opticsROOSDTOItem.EndImageYPixel,
                opticsROOSDTOItem.CropImageYPixelHeight,
                HtmlTab = new HtmlTab(new
                {
                    DrawImage = new HtmlImage(opticsROOSDTOItem.DrawFilePath, htmlImageOverlays: [new HtmlImageCrossOverlay(true)]),
                    OriginImage = new HtmlImage(opticsROOSDTOItem.FilePath, htmlImageOverlays: [new HtmlImageCrossOverlay(true)])
                })
            }), HtmlLogUniqueId.LoggingHtml());

            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            opticsROOSDTOItem.DrawFilePath = opticsROOSDTOItem.FilePath;
            Logger.LogHtmlError(ex, "Error", HtmlHeaderLevelEnum.Header6, new HtmlBullet(new
            {
                darkFieldImageDto.CIBInformation,
                darkFieldImageDto.Size,
                opticsROOSDTOItem.OriginFilePath,
                opticsROOSDTOItem.ROOSPos,
                Exception = ex
            }), HtmlLogUniqueId.LoggingHtml());

            return false;
        }
    }

    #endregion
}