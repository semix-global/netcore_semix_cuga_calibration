using Net.Utilities.Attributes;
using Net.Utilities.Enums;

namespace CugaCalibration.Views.Common.Windows.File.Setting;

[IOCAppService(ServiceType = typeof(SettingDisableCalibrationConfigWindow), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class SettingDisableCalibrationConfigWindow
{
    public SettingDisableCalibrationConfigWindow()
    {
        InitializeComponent();
    }
}