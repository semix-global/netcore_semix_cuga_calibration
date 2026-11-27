using CommunityToolkit.Diagnostics;
using Core.Models.Models.AOD.Uniformity;
using Net.Utilities.WPF.Converters.MultiValue;
using System.Globalization;

namespace Core.Models.Models.Common.Status.Converts;

public sealed class MultiLaserLightInformationStatusIsEnableConvert : AbstractSingletonMultiConverterBase<MultiLaserLightInformationStatusIsEnableConvert>
{
    public override object Convert(object?[]? values, Type targetType, object? parameter, CultureInfo culture)
        => values switch
        {
            [LaserLightInformationStatus status, IReadOnlyList<AODUniformityLevelItem> levels] => levels.Any(t => t.Level.Equals(status.SelectedItem.Level)),
            _ => ThrowHelper.ThrowNotSupportedException<object>()
        };

    public override object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) => ThrowHelper.ThrowNotSupportedException<object[]>(nameof(value));
}