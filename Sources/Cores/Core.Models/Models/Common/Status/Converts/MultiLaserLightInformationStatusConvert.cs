using CommunityToolkit.Diagnostics;
using Core.Models.Models.AOD.Uniformity;
using Core.Models.Models.Common.Pattern;
using Net.Utilities.WPF.Converters.MultiValue;
using System.Globalization;

namespace Core.Models.Models.Common.Status.Converts;

public sealed class MultiLaserLightInformationStatusConvert : AbstractSingletonMultiConverterBase<MultiLaserLightInformationStatusConvert>
{
    public override object Convert(object?[]? values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values is not [IReadOnlyList<LaserLightInformation> laserLightInformations, IReadOnlyList<AODUniformityDTO> calibrations, ProductivityInformation productivityInformation])
            return ThrowHelper.ThrowNotSupportedException<object>();

        IReadOnlyList<LaserLightInformationStatus> statuses =
        [
            .. laserLightInformations
                .Select(t => new LaserLightInformationStatus
                {
                    SelectedItem = t,
                    IsCalibrated = calibrations
                        .SingleOrDefault(tt => tt.ProductivityInformation == productivityInformation)
                        ?.Items
                        .Any(tt => tt.LaserLightInformation == t && tt.IsCoarseConverged) ?? false
                })
        ];

        return statuses;
    }

    public override object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) => ThrowHelper.ThrowNotSupportedException<object[]>(nameof(value));
}