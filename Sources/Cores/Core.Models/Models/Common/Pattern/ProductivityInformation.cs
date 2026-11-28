using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Enums.Optics;
using Core.Models.Extensions;
using Core.Models.Models.Common.Cookies;
using Net.Utilities.Mapper.Interfaces;
using Net.Utilities.Models;
using Net.Utilities.WPF.MVVM;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Semix.WcfTransfer.DTO;
using System.Globalization;

namespace Core.Models.Models.Common.Pattern;

[JsonConverter(typeof(ProductivityInformationConverter))]
public sealed partial class ProductivityInformation :
    ObservableObject,
    IComparable,
    IComparable<ProductivityInformation>,
    IEquatable<ProductivityInformation>,
    IFormattable,
    IAdaptTo<C2MProductivityInfo>,
    ICloneable<ProductivityInformation>
{
    public static readonly ProductivityInformation Default = new();

    [ObservableProperty]
    public partial string Name { get; private set; } = "N/A";

    [ObservableProperty]
    public partial OpticsIlluminationModeEnum OpticsIlluminationModeEnum { get; private set; } = OpticsIlluminationModeEnum.OI;

    [ObservableProperty]
    public partial int OpticsMagType { get; private set; } = -1;

    [ObservableProperty]
    public partial int StageSpeedType { get; private set; } = -1;

    [ObservableProperty]
    public partial double OriginXPixelSize { get; set; } = -1;

    [ObservableProperty]
    public partial double OriginYPixelSize { get; private set; } = -1;

    [ObservableProperty]
    public partial int YPixels { get; private set; } = -1;

    [ObservableProperty]
    public partial int OriginYPixels { get; private set; } = -1;

    [ObservableProperty]
    public partial int OriginYPixelsStartIndex { get; private set; } = -1;

    [ObservableProperty]
    public partial int OriginYPixelsEndIndex { get; private set; } = -1;

    /// <summary>
    /// KHz
    /// </summary>
    [ObservableProperty]
    public partial double SampleRate { get; private set; } = -1;

    /// <summary>
    /// um/s
    /// </summary>
    [ObservableProperty]
    public partial double XSpeedValue { get; set; } = -1;

    private ProductivityInformation()
    {
    }

    #region IEquatable、IComparable、IFormattable

    public int CompareTo(ProductivityInformation? other)
    {
        if (ReferenceEquals(this, other)) return 0;
        if (other is null) return 1;

        var opticsIlluminationModeEnumComparison = OpticsIlluminationModeEnum.CompareTo(other.OpticsIlluminationModeEnum);
        if (opticsIlluminationModeEnumComparison != 0) return opticsIlluminationModeEnumComparison;

        var opticsMagTypeComparison = OpticsMagType.CompareTo(other.OpticsMagType);
        if (opticsMagTypeComparison != 0) return -opticsMagTypeComparison;

        return StageSpeedType.CompareTo(other.StageSpeedType);
    }

    public int CompareTo(object? obj)
    {
        if (obj is null) return 1;

        return obj is ProductivityInformation other ? CompareTo(other) : ThrowHelper.ThrowArgumentException<int>($"Object must be of type {nameof(ProductivityInformation)}. ");
    }

    public bool Equals(ProductivityInformation? other) => this == other;

    public override bool Equals(object? obj) => obj is ProductivityInformation other && Equals(other);

    /// <summary>
    /// 用于监控属性是否有变更
    /// </summary>
    public bool IsStrictlyEqual(ProductivityInformation? other)
    {
        if (other is null) return false;

        return Name == other.Name
               && OpticsIlluminationModeEnum == other.OpticsIlluminationModeEnum
               && OpticsMagType == other.OpticsMagType
               && StageSpeedType == other.StageSpeedType
               && Math.Abs(OriginXPixelSize - other.OriginXPixelSize) < Constants.Tolerance
               && Math.Abs(OriginYPixelSize - other.OriginYPixelSize) < Constants.Tolerance
               && YPixels == other.YPixels
               && OriginYPixels == other.OriginYPixels
               && OriginYPixelsStartIndex == other.OriginYPixelsStartIndex
               && OriginYPixelsEndIndex == other.OriginYPixelsEndIndex
               && Math.Abs(SampleRate - other.SampleRate) < Constants.Tolerance
               && Math.Abs(XSpeedValue - other.XSpeedValue) < Constants.Tolerance;
    }

    // ReSharper disable NonReadonlyMemberInGetHashCode
    public override int GetHashCode() => HashCode.Combine(OpticsIlluminationModeEnum, OpticsMagType, StageSpeedType);
    // ReSharper restore NonReadonlyMemberInGetHashCode

    public override string ToString() => ToString(null, CultureInfo.InvariantCulture);

    public string ToString(string? format, IFormatProvider? formatProvider = null) => $"{OpticsIlluminationModeEnum.ToString()}_{Name}({((SxMAGEnum)OpticsMagType).ToString()[0]}-{((SxSpeedEnum)StageSpeedType).ToString()[0]})";

    #endregion IEquatable、IFormattable

    #region Operator

    public static bool operator ==(ProductivityInformation? left, ProductivityInformation? right) => (left, right) switch
    {
        (null, null) => true,
        (null, _) => false,
        (_, null) => false,
        (_, _) => ReferenceEquals(left, right) || (Equals(left.OpticsIlluminationModeEnum, right.OpticsIlluminationModeEnum) &&
                                                   Equals(left.OpticsMagType, right.OpticsMagType) &&
                                                   Equals(left.StageSpeedType, right.StageSpeedType))
    };

    public static bool operator !=(ProductivityInformation? left, ProductivityInformation? right) => !(left == right);

    #endregion Operator

    #region Deconstruct

    public void Deconstruct(
        out string name,
        out OpticsIlluminationModeEnum opticsIlluminationModeEnum,
        out int opticsMagType,
        out int stageSpeedType,
        out double originXPixelSize,
        out double originYPixelSize,
        out int yPixels,
        out double originYPixels,
        out double originYPixelsStartIndex,
        out double originYPixelsEndIndex,
        out double sampleRate,
        out double xSpeedValue)
        => (
                name,
                opticsIlluminationModeEnum,
                opticsMagType,
                stageSpeedType,
                originXPixelSize,
                originYPixelSize,
                yPixels,
                originYPixels,
                originYPixelsStartIndex,
                originYPixelsEndIndex,
                sampleRate,
                xSpeedValue) =
            (
                Name,
                OpticsIlluminationModeEnum,
                OpticsMagType,
                StageSpeedType,
                OriginXPixelSize,
                OriginYPixelSize,
                YPixels,
                OriginYPixels,
                OriginYPixelsStartIndex,
                OriginYPixelsEndIndex,
                SampleRate,
                XSpeedValue);

    #endregion Deconstruct

    #region Mapper

    public C2MProductivityInfo AdaptTo() => new()
    {
        Name = Name,
        NIOI = OpticsIlluminationModeEnum.ToSxNIOIEnum(),
        Mag = Enum.IsDefined(typeof(SxMAGEnum), OpticsMagType)
            ? (SxMAGEnum)OpticsMagType
            : ThrowHelper.ThrowArgumentOutOfRangeException<SxMAGEnum>(nameof(OpticsMagType)),
        Speed = Enum.IsDefined(typeof(SxSpeedEnum), StageSpeedType)
            ? (SxSpeedEnum)StageSpeedType
            : ThrowHelper.ThrowArgumentOutOfRangeException<SxSpeedEnum>(nameof(StageSpeedType))
    };

    internal ProductivityInformation AdaptIn(
        C2MProductivityInfo obj,
        double originYPixelSize,
        double originYPixels,
        int pxStartPoint,
        int pxEndPoint,
        double sampleRate,
        double xSpeedValue)
    {
        /*
         * YPixel : 表示PMT原始长度(原始配置，就是用来匹配CIB的波形数据长度的, 非截取)
         * PxStartPoint - 0 : 表示前面少几个点
         * YPixel - PxEndPoint : 表示后面少几个点
         * PxEndPoint - PxStartPoint : 表示实际图片总长度【YPixel - (PxStartPoint - 0) - (YPixel - PxEndPoint) = PxEndPoint - PxStartPoint】
         * 举例子：
         * YPixel: 1700 就表示PMT的数据有 1700 长度
         * PxStartPoint: 30 就是表示 30 - 0, 表示前面少30个点
         * PxEndPoint: 1600 就是表示 1700 - 1600 = 100, 表示后面少100个点
         * 所以实际图片总长度 1600 - 30 =1570 长度
         */

        Name = obj.Name;
        OpticsIlluminationModeEnum = obj.NIOI.ToOpticsIlluminationModeEnum();
        OpticsMagType = (int)obj.Mag;
        StageSpeedType = (int)obj.Speed;
        OriginYPixelSize = originYPixelSize;

        OriginYPixels = Convert.ToInt32(originYPixels);

        Guard.IsGreaterThanOrEqualTo(pxStartPoint, 0, $"{OpticsIlluminationModeEnum}, {Name}");
        Guard.IsGreaterThan(pxEndPoint, pxStartPoint, $"{OpticsIlluminationModeEnum}, {Name}");
        Guard.IsGreaterThanOrEqualTo(OriginYPixels, pxEndPoint, $"{OpticsIlluminationModeEnum}, {Name}");

        OriginYPixelsStartIndex = pxStartPoint;
        OriginYPixelsEndIndex = OriginYPixels - 1 - (OriginYPixels - pxEndPoint);
        YPixels = pxEndPoint - pxStartPoint;

        Guard.IsEqualTo(OriginYPixelsEndIndex - OriginYPixelsStartIndex + 1, YPixels, $"{OpticsIlluminationModeEnum}, {Name}");
        Guard.IsGreaterThanOrEqualTo(OriginYPixels, YPixels, $"{OpticsIlluminationModeEnum}, {Name}");

        SampleRate = sampleRate;
        XSpeedValue = xSpeedValue;
        OriginXPixelSize /*um/px*/ = XSpeedValue /* um/s */ / 1_000d / SampleRate /* KHz */;

        return this;
    }

    public ProductivityInformation Clone() => new()
    {
        Name = Name,
        OpticsIlluminationModeEnum = OpticsIlluminationModeEnum,
        OpticsMagType = OpticsMagType,
        StageSpeedType = StageSpeedType,
        OriginXPixelSize = OriginXPixelSize,
        OriginYPixelSize = OriginYPixelSize,
        YPixels = YPixels,
        OriginYPixels = OriginYPixels,
        OriginYPixelsStartIndex = OriginYPixelsStartIndex,
        OriginYPixelsEndIndex = OriginYPixelsEndIndex,
        SampleRate = SampleRate,
        XSpeedValue = XSpeedValue
    };

    #endregion Mapper

    public object ToHtmlAnonymous() => new
    {
        Name,
        OpticsIlluminationModeEnum = OpticsIlluminationModeEnum.ToSxNIOIEnum().ToString(),
        OpticsMagType = ((SxMAGEnum)OpticsMagType).ToString(),
        StageSpeedType = ((SxSpeedEnum)StageSpeedType).ToString(),
        OriginXPixelSize,
        OriginYPixelSize,
        YPixels,
        OriginYPixels,
        OriginYPixelsStartIndex,
        OriginYPixelsEndIndex,
        SampleRate,
        XSpeedValue
    };

    private sealed class ProductivityInformationConverter : JsonConverter<ProductivityInformation?>
    {
        private static readonly Lazy<ApplicationCookie> ApplicationCookie = new(HostApplication.GetRequiredService<ApplicationCookie>);

        public override void WriteJson(JsonWriter writer, ProductivityInformation? value, JsonSerializer serializer)
        {
            value ??= Default;

            writer.WriteStartObject();
            writer.WritePropertyName(nameof(OpticsIlluminationModeEnum));
            writer.WriteValue((int)value.OpticsIlluminationModeEnum);
            writer.WritePropertyName(nameof(OpticsMagType));
            writer.WriteValue(value.OpticsMagType);
            writer.WritePropertyName(nameof(StageSpeedType));
            writer.WriteValue(value.StageSpeedType);
            writer.WriteEndObject();
        }

        public override ProductivityInformation ReadJson(JsonReader reader, Type objectType, ProductivityInformation? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return Default;

            var jsonObject = JObject.Load(reader);

            var opticsIlluminationModeEnum = (OpticsIlluminationModeEnum)(jsonObject[nameof(OpticsIlluminationModeEnum)]?.Value<int>() ?? (int)OpticsIlluminationModeEnum.OI);
            var opticsMagType = jsonObject[nameof(OpticsMagType)]?.Value<int>() ?? Default.OpticsMagType;
            var stageSpeedType = jsonObject[nameof(StageSpeedType)]?.Value<int>() ?? Default.StageSpeedType;

            var temp = new ProductivityInformation
            {
                OpticsIlluminationModeEnum = opticsIlluminationModeEnum,
                OpticsMagType = opticsMagType,
                StageSpeedType = stageSpeedType
            };

            return ApplicationCookie.Value.ProductivityInformations.SingleOrDefault(t => t == temp, Default);
        }
    }
}