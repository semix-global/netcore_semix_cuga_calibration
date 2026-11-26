using Net.Utilities.Attributes;
using Net.Utilities.Enums;

namespace CugaCalibration.Views.Common.Windows.File.Setting;

[IOCAppService(ServiceType = typeof(SettingCommonWindow), IOCLifetimeEnum = IOCLifeTimeEnum.Transient)]
public sealed partial class SettingCommonWindow
{
    public SettingCommonWindow()
    {
        InitializeComponent();
    }
}