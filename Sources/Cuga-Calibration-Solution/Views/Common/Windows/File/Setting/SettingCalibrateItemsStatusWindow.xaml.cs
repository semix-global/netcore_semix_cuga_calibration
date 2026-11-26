using Net.Utilities.Attributes;
using Net.Utilities.Enums;

namespace CugaCalibration.Views.Common.Windows.File.Setting;

[IOCAppService(ServiceType = typeof(SettingCalibrateItemsStatusWindow), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class SettingCalibrateItemsStatusWindow
{
    public SettingCalibrateItemsStatusWindow()
    {
        InitializeComponent();
    }
}