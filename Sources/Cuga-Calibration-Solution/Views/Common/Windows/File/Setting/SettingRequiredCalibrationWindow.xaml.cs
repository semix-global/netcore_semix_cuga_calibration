using Net.Utilities.Attributes;
using Net.Utilities.Enums;

namespace CugaCalibration.Views.Common.Windows.File.Setting;

[IOCAppService(ServiceType = typeof(SettingRequiredCalibrationWindow), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class SettingRequiredCalibrationWindow
{
    public SettingRequiredCalibrationWindow()
    {
        InitializeComponent();
    }
}