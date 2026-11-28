using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models;
using Core.Models.Models.Fourier.V0CenterChannelSpecularBlocker;
using Net.Utilities.Nlog.Entities.HtmlElements;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

public sealed partial class V0FourierCenterChannelCache : CalibrationCacheBase
{
    [ObservableProperty]
    public partial V0FourierCenterChannelSpecularBlockerCache V0FourierCenterChannelSpecularBlockerCache { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item))]
    public partial V0FourierCenterChannelSpecularBlockerDTO V0FourierCenterChannelSpecularBlocker { get; set; } = new();

    [Newtonsoft.Json.JsonIgnore]
    public V0FourierCenterChannelSpecularBlockerDTOItem Item => V0FourierCenterChannelSpecularBlocker.Channel3Item;

    public object ToHtmlAnonymous() => new
    {
        V0FourierCenterChannelSpecularBlockerCache.ProductivityInformation,
        V0FourierCenterChannelSpecularBlockerCache.Item.MicroscopeLensInformation,
        V0FourierCenterChannelSpecularBlockerCache.Item.LaserLightInformation,
        OpticsConfiguration = new HtmlQuote(V0FourierCenterChannelSpecularBlockerCache.Item.OpticsConfiguration.ToHtmlAnonymous()),
        V0FourierCenterChannelSpecularBlockerCache.Item.ScanLength,
        V0FourierCenterChannelSpecularBlockerCache.Item.CalChipSiteModelEnum,
        V0FourierCenterChannelSpecularBlockerCache.Item.FindBFMachinePosition,
        V0FourierCenterChannelSpecularBlockerCache.VerifyLaserLightInformation,
        VerifyCIBConfiguration = new HtmlQuote(V0FourierCenterChannelSpecularBlockerCache.VerifyCIBConfiguration.ToHtmlAnonymous()),
        V0FourierCenterChannelSpecularBlockerCache.VerifyCIBPMTId,
        V0FourierCenterChannelSpecularBlockerCache.VerifyImageWidth,
        V0FourierCenterChannelSpecularBlockerCache.ExtinctionRatioThreshold
    };
}