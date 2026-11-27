using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models;
using Core.Models.Models.Fourier.CenterChannelSpecularBlocker;
using Net.Utilities.Nlog.Entities.HtmlElements;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

public sealed partial class FourierCenterChannelCache : CalibrationCacheBase
{
    [ObservableProperty]
    public partial FourierCenterChannelSpecularBlockerCache FourierCenterChannelSpecularBlockerCache { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item))]
    public partial FourierCenterChannelSpecularBlockerDTO FourierCenterChannelSpecularBlocker { get; set; } = new();

    [Newtonsoft.Json.JsonIgnore]
    public FourierCenterChannelSpecularBlockerDTOItem Item => FourierCenterChannelSpecularBlocker.Channel3Item;

    public object ToHtmlAnonymous() => new
    {
        FourierCenterChannelSpecularBlockerCache.ProductivityInformation,
        FourierCenterChannelSpecularBlockerCache.Item.MicroscopeLensInformation,
        FourierCenterChannelSpecularBlockerCache.Item.LaserLightInformation,
        OpticsConfiguration = new HtmlQuote(FourierCenterChannelSpecularBlockerCache.Item.OpticsConfiguration.ToHtmlAnonymous()),
        FourierCenterChannelSpecularBlockerCache.Item.ScanLength,
        FourierCenterChannelSpecularBlockerCache.Item.CalChipSiteModelEnum,
        FourierCenterChannelSpecularBlockerCache.Item.FindBFMachinePosition,
        FourierCenterChannelSpecularBlockerCache.VerifyLaserLightInformation,
        VerifyCIBConfiguration = new HtmlQuote(FourierCenterChannelSpecularBlockerCache.VerifyCIBConfiguration.ToHtmlAnonymous()),
        FourierCenterChannelSpecularBlockerCache.VerifyCIBPMTId,
        FourierCenterChannelSpecularBlockerCache.VerifyImageWidth,
        FourierCenterChannelSpecularBlockerCache.ExtinctionRatioThreshold
    };
}