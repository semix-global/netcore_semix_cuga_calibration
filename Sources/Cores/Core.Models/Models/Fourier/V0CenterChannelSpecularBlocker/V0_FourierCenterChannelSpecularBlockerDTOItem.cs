using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models.Fourier.V0CenterChannelFlexibleAperture;
using Net.Utilities.Graphics.Algorithms.Halcon;
using Net.Utilities.Graphics.Primitives.Enums.Editors;
using Net.Utilities.Mapper.Interfaces;
using Net.Utilities.Models.Geometries;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.OpticsFourierImageViewer.WPF;
using Net.Utilities.OpticsFourierImageViewer.WPF.Drawables;
using Net.Utilities.OpticsFourierImageViewer.WPF.Editors;
using Net.Utilities.OpticsFourierImageViewer.WPF.Extensions;
using Net.Utilities.OpticsFourierImageViewer.WPF.Primitives.Enums;
using System.IO;
using Point = Net.Utilities.Models.Geometries.Point;

namespace Core.Models.Models.Fourier.V0CenterChannelSpecularBlocker;

public sealed partial class V0FourierCenterChannelSpecularBlockerDTOItem : ObservableObject, ICloneable<V0FourierCenterChannelSpecularBlockerDTOItem>, IDisposable
{
    private const string StepsComment = "Step0: Move X rod, Y rod and X push home; Step1: move them to the calibrated positions. Grab Fourier images during calibration and CIB images during verification";

    private readonly BitmapImageDrawable _step0FourierBitmapImageDrawable = new();
    private readonly BitmapImageDrawable _step1FourierBitmapImageDrawable = new();
    private readonly BitmapImageROIDrawable _step1XRodBitmapImageROIDrawable;
    private readonly BitmapImageROIDrawable _step1YRodBitmapImageROIDrawable;
    private readonly BitmapImageROIDrawable _step1XPushBitmapImageROIDrawable;

    private readonly BitmapImageDrawable _step0CIBBitmapImageDrawable = new();
    private readonly BitmapImageDrawable _step1CIBBitmapImageDrawable = new();

    [ObservableProperty]
    public partial string Step0FourierImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Step1FourierImageFilePath { get; set; } = string.Empty;

    public V0FourierCenterChannelSpecularBlockerDTO.ROI XRodROI { get; }

    public V0FourierCenterChannelSpecularBlockerDTO.ROI YRodROI { get; }

    public V0FourierCenterChannelSpecularBlockerDTO.ROI XPushROI { get; }

    [ObservableProperty]
    public partial string RawStep0CIBImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RawStep1CIBImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Step0CIBImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Step1CIBImageFilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double Step0CIBImageAverageValue { get; set; }

    [ObservableProperty]
    public partial double Step1CIBImageAverageValue { get; set; }

    [ObservableProperty]
    public partial double ExtinctionRatio { get; set; }

    [Newtonsoft.Json.JsonIgnore]
    public OpticsFourierImageDocument Document { get; } = new();

    [Newtonsoft.Json.JsonIgnore]
    public OpticsFourierImageDocument CIBDocument { get; } = new();

    public V0FourierCenterChannelSpecularBlockerDTOItem()
    {
        XRodROI = new V0FourierCenterChannelSpecularBlockerDTO.ROI(_step0FourierBitmapImageDrawable)
        {
            BitmapImageROIDrawable = { ResizeJoystickStateEnum = BitmapImageROIResizeJoystickStateEnum.None }
        };
        YRodROI = new V0FourierCenterChannelSpecularBlockerDTO.ROI(_step0FourierBitmapImageDrawable)
        {
            BitmapImageROIDrawable = { ResizeJoystickStateEnum = BitmapImageROIResizeJoystickStateEnum.None }
        };
        XPushROI = new V0FourierCenterChannelSpecularBlockerDTO.ROI(_step0FourierBitmapImageDrawable)
        {
            BitmapImageROIDrawable = { ResizeJoystickStateEnum = BitmapImageROIResizeJoystickStateEnum.None }
        };
        _step1XRodBitmapImageROIDrawable = new BitmapImageROIDrawable(_step1FourierBitmapImageDrawable);
        _step1YRodBitmapImageROIDrawable = new BitmapImageROIDrawable(_step1FourierBitmapImageDrawable);
        _step1XPushBitmapImageROIDrawable = new BitmapImageROIDrawable(_step1FourierBitmapImageDrawable);

        Document.RunDesign(() =>
        {
            Document.ImageModel.AddRange([_step0FourierBitmapImageDrawable, _step1FourierBitmapImageDrawable]);
            Document.ROIModel.AddRange([XRodROI.BitmapImageROIDrawable, YRodROI.BitmapImageROIDrawable, XPushROI.BitmapImageROIDrawable, _step1XRodBitmapImageROIDrawable, _step1YRodBitmapImageROIDrawable, _step1XPushBitmapImageROIDrawable]);
        });

        CIBDocument.RunDesign(() => CIBDocument.ImageModel.AddRange([_step0CIBBitmapImageDrawable, _step1CIBBitmapImageDrawable]));

        Document.Reset();
        CIBDocument.Reset();
    }

    [Newtonsoft.Json.JsonConstructor]
    private V0FourierCenterChannelSpecularBlockerDTOItem(
        V0FourierCenterChannelSpecularBlockerDTO.ROI? xRodROI,
        V0FourierCenterChannelSpecularBlockerDTO.ROI yRodROI,
        V0FourierCenterChannelSpecularBlockerDTO.ROI xPushROI)
        : this()
    {
        if (xRodROI is not null) XRodROI.AdaptIn(xRodROI);
        YRodROI.AdaptIn(yRodROI);
        XPushROI.AdaptIn(xPushROI);
    }

    #region Mapper

#pragma warning disable IDISP003

    public V0FourierCenterChannelSpecularBlockerDTOItem Clone()
    {
        var item = new V0FourierCenterChannelSpecularBlockerDTOItem
        {
            Step0FourierImageFilePath = Step0FourierImageFilePath,
            Step1FourierImageFilePath = Step1FourierImageFilePath,
            RawStep0CIBImageFilePath = RawStep0CIBImageFilePath,
            RawStep1CIBImageFilePath = RawStep1CIBImageFilePath,
            Step0CIBImageFilePath = Step0CIBImageFilePath,
            Step1CIBImageFilePath = Step1CIBImageFilePath,
            Step0CIBImageAverageValue = Step0CIBImageAverageValue,
            Step1CIBImageAverageValue = Step1CIBImageAverageValue,
            ExtinctionRatio = ExtinctionRatio
        };

        item.XRodROI.AdaptIn(XRodROI);
        item.YRodROI.AdaptIn(YRodROI);
        item.XPushROI.AdaptIn(XPushROI);

        return item;
    }

#pragma warning restore IDISP003

    #endregion Mapper

    #region 校准

    public void Reset()
    {
        Step0FourierImageFilePath = string.Empty;
        Step1FourierImageFilePath = string.Empty;

        XRodROI.Reset();
        YRodROI.Reset();
        XPushROI.Reset();

        Document.Reset();

        ResetCIB();
    }

    public void ResetCIB()
    {
        RawStep0CIBImageFilePath = string.Empty;
        RawStep1CIBImageFilePath = string.Empty;
        Step0CIBImageFilePath = string.Empty;
        Step1CIBImageFilePath = string.Empty;
        Step0CIBImageAverageValue = double.NaN;
        Step1CIBImageAverageValue = double.NaN;
        ExtinctionRatio = double.NaN;

        CIBDocument.Reset();
    }

    public async Task CalibratingAsync(
        V0FourierCenterChannelFlexibleApertureDTOItem? xPushItem,
        V0FourierCenterChannelFlexibleApertureDTOItem? xRodItem,
        V0FourierCenterChannelFlexibleApertureDTOItem? yRodItem,
        (double Min, double Max) xPushMotorRange,
        (double Min, double Max) xMotorRange,
        (double Min, double Max) yMotorRange,
        CancellationToken cancellationToken)
    {
        Guard.IsTrue(xPushItem is not null || xRodItem is not null || yRodItem is not null, "Select at least one X rod, X push or Y rod.");

        try
        {
            Document.Reset();

            Guard.IsNotNullOrWhiteSpace(Step0FourierImageFilePath);

            _step0FourierBitmapImageDrawable.BitmapImage = BitmapHelper.OpenImage(Step0FourierImageFilePath);
            Document.View.ZoomToFit();

            if (xPushItem is not null)
            {
                Guard.IsTrue(xPushItem.CenterChannelMotionKindEnum == CenterChannelMotionKindEnum.XPush);
                Guard.IsTrue(double.IsFinite(xPushItem.PixelSize) && xPushItem.PixelSize != 0d);

                XPushROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(xPushItem.Step0ROI.ImageROI);

                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var outputResult = await ModifyBitmapImageROIDrawableGetterEditor.RunAsync<ModifyBitmapImageROIDrawableGetterEditor>(Document.Edit, new ModifyBitmapImageROIDrawableInputOptions(_step0FourierBitmapImageDrawable)
                    {
                        Title = "Adjust x-push on the Channel3 Fourier image.",
                        BitmapImageROIDragMoveTypeEnum = BitmapImageROIDragMoveTypeEnum.X,
                        IsOutsideImageAllowed = true,
                        IsDeleteEnabled = false,
                        CancellationToken = cancellationToken
                    });

                    switch (outputResult)
                    {
                        case { OutputResultModeEnum: OutputResultModeEnum.Ok }:
                            goto OuterLoop0;

                        case { OutputResultModeEnum: OutputResultModeEnum.Cancel, CancelReason: CancelReasonEnum.Escape }:

                            continue;

                        case { OutputResultModeEnum: OutputResultModeEnum.Cancel, CancelReason: CancelReasonEnum.OperationCanceledException }:
                            ThrowHelper.ThrowOperationCanceledException(cancellationToken);

                            break;

                        default:
                            ThrowHelper.ThrowInvalidOperationException($"{nameof(outputResult.CancelReason)}: {outputResult.CancelReason}, {nameof(outputResult.ErrorMessage)}: {outputResult.ErrorMessage}");

                            break;
                    }
                }

            OuterLoop0:

                XPushROI.BitmapImageROIDrawable.IsFixed = true;
                XPushROI.ImageROI = _step0FourierBitmapImageDrawable.CartesianCoordinateToImageCoordinate(XPushROI.BitmapImageROIDrawable.Rect);
                XPushROI.AngleMotorAbsoluteValue = xPushItem.AngleMotorAbsoluteValue;
                XPushROI.MotorAbsoluteValue = Math.Clamp(
                    xPushItem.Step0MotorAbsoluteValue + (XPushROI.ImageROI.Center - xPushItem.Step0ROI.ImageROI.Center).X * xPushItem.PixelSize,
                    xPushMotorRange.Min,
                    xPushMotorRange.Max);

                // 根据限位后的电机位置反算图像中心, 保持 ROI 尺寸并同步显示.
                var xPushCenterX = xPushItem.Step0ROI.ImageROI.Center.X + (XPushROI.MotorAbsoluteValue - xPushItem.Step0MotorAbsoluteValue) / xPushItem.PixelSize;
                XPushROI.ImageROI = (XPushROI.ImageROI + new Vector(xPushCenterX - XPushROI.ImageROI.Center.X, 0d)).ImageCoordinateRound();
                XPushROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(XPushROI.ImageROI);
                XPushROI.IsSelected = true;
            }
            else
            {
                XPushROI.BitmapImageROIDrawable.IsVisible = false;
                XPushROI.ImageROI = Rect.Empty;
                XPushROI.AngleMotorAbsoluteValue = 0d;
                XPushROI.MotorAbsoluteValue = 0d;
                XPushROI.IsSelected = false;
            }

            if (xRodItem is not null)
            {
                Guard.IsTrue(xRodItem.CenterChannelMotionKindEnum == CenterChannelMotionKindEnum.XRod);
                Guard.IsTrue(double.IsFinite(xRodItem.PixelSize) && xRodItem.PixelSize != 0d);

                XRodROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(xRodItem.Step0ROI.ImageROI);

                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var outputResult = await ModifyBitmapImageROIDrawableGetterEditor.RunAsync<ModifyBitmapImageROIDrawableGetterEditor>(Document.Edit, new ModifyBitmapImageROIDrawableInputOptions(_step0FourierBitmapImageDrawable)
                    {
                        Title = "Adjust x-rod on the Channel3 Fourier image.",
                        BitmapImageROIDragMoveTypeEnum = BitmapImageROIDragMoveTypeEnum.X,
                        IsOutsideImageAllowed = true,
                        IsDeleteEnabled = false,
                        CancellationToken = cancellationToken
                    });

                    switch (outputResult)
                    {
                        case { OutputResultModeEnum: OutputResultModeEnum.Ok }:
                            goto OuterLoop1;

                        case { OutputResultModeEnum: OutputResultModeEnum.Cancel, CancelReason: CancelReasonEnum.Escape }:

                            continue;

                        case { OutputResultModeEnum: OutputResultModeEnum.Cancel, CancelReason: CancelReasonEnum.OperationCanceledException }:
                            ThrowHelper.ThrowOperationCanceledException(cancellationToken);

                            break;

                        default:
                            ThrowHelper.ThrowInvalidOperationException($"{nameof(outputResult.CancelReason)}: {outputResult.CancelReason}, {nameof(outputResult.ErrorMessage)}: {outputResult.ErrorMessage}");

                            break;
                    }
                }

            OuterLoop1:

                XRodROI.BitmapImageROIDrawable.IsFixed = true;
                XRodROI.ImageROI = _step0FourierBitmapImageDrawable.CartesianCoordinateToImageCoordinate(XRodROI.BitmapImageROIDrawable.Rect);
                XRodROI.AngleMotorAbsoluteValue = xRodItem.AngleMotorAbsoluteValue;
                XRodROI.MotorAbsoluteValue = Math.Clamp(
                    xRodItem.Step0MotorAbsoluteValue + (XRodROI.ImageROI.Center - xRodItem.Step0ROI.ImageROI.Center).X * xRodItem.PixelSize,
                    xMotorRange.Min,
                    xMotorRange.Max);

                // 根据限位后的电机位置反算图像中心, 保持 ROI 尺寸并同步显示.
                var xRodCenterX = xRodItem.Step0ROI.ImageROI.Center.X + (XRodROI.MotorAbsoluteValue - xRodItem.Step0MotorAbsoluteValue) / xRodItem.PixelSize;
                XRodROI.ImageROI = (XRodROI.ImageROI + new Vector(xRodCenterX - XRodROI.ImageROI.Center.X, 0d)).ImageCoordinateRound();
                XRodROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(XRodROI.ImageROI);
                XRodROI.IsSelected = true;
            }
            else
            {
                XRodROI.BitmapImageROIDrawable.IsVisible = false;
                XRodROI.ImageROI = Rect.Empty;
                XRodROI.AngleMotorAbsoluteValue = 0d;
                XRodROI.MotorAbsoluteValue = 0d;
                XRodROI.IsSelected = false;
            }

            if (yRodItem is not null)
            {
                Guard.IsTrue(yRodItem.CenterChannelMotionKindEnum == CenterChannelMotionKindEnum.YRod);
                Guard.IsTrue(double.IsFinite(yRodItem.PixelSize) && yRodItem.PixelSize != 0d);

                YRodROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(yRodItem.Step0ROI.ImageROI);

                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var outputResult = await ModifyBitmapImageROIDrawableGetterEditor.RunAsync<ModifyBitmapImageROIDrawableGetterEditor>(Document.Edit, new ModifyBitmapImageROIDrawableInputOptions(_step0FourierBitmapImageDrawable)
                    {
                        Title = "Adjust y-rod on the Channel3 Fourier image.",
                        BitmapImageROIDragMoveTypeEnum = BitmapImageROIDragMoveTypeEnum.Y,
                        IsOutsideImageAllowed = true,
                        IsDeleteEnabled = false,
                        CancellationToken = cancellationToken
                    });

                    switch (outputResult)
                    {
                        case { OutputResultModeEnum: OutputResultModeEnum.Ok }:
                            goto OuterLoop2;

                        case { OutputResultModeEnum: OutputResultModeEnum.Cancel, CancelReason: CancelReasonEnum.Escape }:

                            continue;

                        case { OutputResultModeEnum: OutputResultModeEnum.Cancel, CancelReason: CancelReasonEnum.OperationCanceledException }:
                            ThrowHelper.ThrowOperationCanceledException(cancellationToken);

                            break;

                        default:
                            ThrowHelper.ThrowInvalidOperationException($"{nameof(outputResult.CancelReason)}: {outputResult.CancelReason}, {nameof(outputResult.ErrorMessage)}: {outputResult.ErrorMessage}");

                            break;
                    }
                }

            OuterLoop2:

                YRodROI.BitmapImageROIDrawable.IsFixed = true;
                YRodROI.ImageROI = _step0FourierBitmapImageDrawable.CartesianCoordinateToImageCoordinate(YRodROI.BitmapImageROIDrawable.Rect);
                YRodROI.AngleMotorAbsoluteValue = yRodItem.AngleMotorAbsoluteValue;
                YRodROI.MotorAbsoluteValue = Math.Clamp(
                    yRodItem.Step0MotorAbsoluteValue + (YRodROI.ImageROI.Center - yRodItem.Step0ROI.ImageROI.Center).Y * yRodItem.PixelSize,
                    yMotorRange.Min,
                    yMotorRange.Max);

                // Y 方向同样使用带符号的像素尺寸反算, 避免显示位置超出电机限位.
                var yRodCenterY = yRodItem.Step0ROI.ImageROI.Center.Y + (YRodROI.MotorAbsoluteValue - yRodItem.Step0MotorAbsoluteValue) / yRodItem.PixelSize;
                YRodROI.ImageROI = (YRodROI.ImageROI + new Vector(0d, yRodCenterY - YRodROI.ImageROI.Center.Y)).ImageCoordinateRound();
                YRodROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(YRodROI.ImageROI);
                YRodROI.IsSelected = true;
            }
            else
            {
                YRodROI.BitmapImageROIDrawable.IsVisible = false;
                YRodROI.ImageROI = Rect.Empty;
                YRodROI.AngleMotorAbsoluteValue = 0d;
                YRodROI.MotorAbsoluteValue = 0d;
                YRodROI.IsSelected = false;
            }
        }
        finally
        {
            Document.View.ZoomToFit();
        }
    }

    public void Review()
    {
        try
        {
            Document.Reset();

            if (string.IsNullOrWhiteSpace(Step0FourierImageFilePath)) return;

            _step0FourierBitmapImageDrawable.BitmapImage = BitmapHelper.OpenImage(Step0FourierImageFilePath);

            if (string.IsNullOrWhiteSpace(Step1FourierImageFilePath)) return;

            _step1FourierBitmapImageDrawable.BitmapImage = BitmapHelper.OpenImage(Step1FourierImageFilePath);
            _step1FourierBitmapImageDrawable.Point = _step0FourierBitmapImageDrawable.Point - new Vector(0d, _step0FourierBitmapImageDrawable.BitmapImage.Height + 10d);

            XRodROI.BitmapImageROIDrawable.IsFixed = _step1XRodBitmapImageROIDrawable.IsFixed = true;
            XRodROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(XRodROI.ImageROI);
            _step1XRodBitmapImageROIDrawable.Rect = _step1FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(XRodROI.ImageROI);
            XRodROI.BitmapImageROIDrawable.IsVisible = _step1XRodBitmapImageROIDrawable.IsVisible = XRodROI.IsSelected;

            YRodROI.BitmapImageROIDrawable.IsFixed = _step1YRodBitmapImageROIDrawable.IsFixed = true;
            YRodROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(YRodROI.ImageROI);
            _step1YRodBitmapImageROIDrawable.Rect = _step1FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(YRodROI.ImageROI);
            YRodROI.BitmapImageROIDrawable.IsVisible = _step1YRodBitmapImageROIDrawable.IsVisible = YRodROI.IsSelected;

            XPushROI.BitmapImageROIDrawable.IsFixed = _step1XPushBitmapImageROIDrawable.IsFixed = true;
            XPushROI.BitmapImageROIDrawable.Rect = _step0FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(XPushROI.ImageROI);
            _step1XPushBitmapImageROIDrawable.Rect = _step1FourierBitmapImageDrawable.ImageCoordinateToCartesianCoordinate(XPushROI.ImageROI);
            XPushROI.BitmapImageROIDrawable.IsVisible = _step1XPushBitmapImageROIDrawable.IsVisible = XPushROI.IsSelected;
        }
        finally
        {
            Document.View.ZoomToFit();
        }
    }

    public void ReviewCIB()
    {
        try
        {
            CIBDocument.Reset();

            if (string.IsNullOrWhiteSpace(Step0CIBImageFilePath)) return;

            _step0CIBBitmapImageDrawable.Point = Point.Origin;
            _step0CIBBitmapImageDrawable.BitmapImage = BitmapHelper.OpenImage(File.Exists(RawStep0CIBImageFilePath) ? RawStep0CIBImageFilePath : Step0CIBImageFilePath);

            if (string.IsNullOrWhiteSpace(Step1CIBImageFilePath)) return;

            _step1CIBBitmapImageDrawable.BitmapImage = BitmapHelper.OpenImage(File.Exists(RawStep1CIBImageFilePath) ? RawStep1CIBImageFilePath : Step1CIBImageFilePath);
            _step1CIBBitmapImageDrawable.Point = _step0CIBBitmapImageDrawable.Point - new Vector(0d, _step0CIBBitmapImageDrawable.BitmapImage.Height + 10d);
        }
        finally
        {
            CIBDocument.View.ZoomToFit();
        }
    }

    #endregion 校准

    public object ToImageHtmlAnonymous() => new
    {
        Comment = new HtmlComment(StepsComment),
        Step0FourierImageFilePath,
        Step0FourierImage = new HtmlImage(Step0FourierImageFilePath)
    };

    public object ToHtmlAnonymous() => new
    {
        Comment = new HtmlComment(StepsComment),
        Step0FourierImageFilePath,
        Step1FourierImageFilePath,
        XRod = new HtmlQuote(new
        {
            XRodROI.ImageROI,
            XRodROI.AngleMotorAbsoluteValue,
            XRodROI.MotorAbsoluteValue,
            XRodROI.IsSelected
        }),
        YRod = new HtmlQuote(new
        {
            YRodROI.ImageROI,
            YRodROI.AngleMotorAbsoluteValue,
            YRodROI.MotorAbsoluteValue,
            YRodROI.IsSelected
        }),
        XPush = new HtmlQuote(new
        {
            XPushROI.ImageROI,
            XPushROI.MotorAbsoluteValue,
            XPushROI.IsSelected
        }),
        Step0FourierImage = new HtmlImage(Step0FourierImageFilePath, htmlImageOverlays:
        [
            new HtmlImageRectangleOverlay(XRodROI.ImageROI),
            new HtmlImageRectangleOverlay(YRodROI.ImageROI),
            new HtmlImageRectangleOverlay(XPushROI.ImageROI)
        ]),
        Step1FourierImage = new HtmlImage(Step1FourierImageFilePath, htmlImageOverlays:
        [
            new HtmlImageRectangleOverlay(XRodROI.ImageROI),
            new HtmlImageRectangleOverlay(YRodROI.ImageROI),
            new HtmlImageRectangleOverlay(XPushROI.ImageROI)
        ])
    };

    public object ToCIBImageHtmlAnonymous() => new
    {
        Comment = new HtmlComment(StepsComment),
        RawStep0CIBImageFilePath,
        Step0CIBImageFilePath,
        Step0CIBImageAverageValue,
        Step0CIBImage = new HtmlImage(Step0CIBImageFilePath)
    };

    public object ToCIBHtmlAnonymous() => new
    {
        Comment = new HtmlComment(StepsComment),
        RawStep0CIBImageFilePath,
        RawStep1CIBImageFilePath,
        Step0CIBImageFilePath,
        Step1CIBImageFilePath,
        Step0CIBImageAverageValue,
        Step1CIBImageAverageValue,
        ExtinctionRatio,
        Step0CIBImage = new HtmlImage(Step0CIBImageFilePath),
        Step1CIBImage = new HtmlImage(Step1CIBImageFilePath)
    };

    public void Dispose()
    {
        _step0FourierBitmapImageDrawable.Dispose();
        _step1FourierBitmapImageDrawable.Dispose();
        _step0CIBBitmapImageDrawable.Dispose();
        _step1CIBBitmapImageDrawable.Dispose();
    }
}