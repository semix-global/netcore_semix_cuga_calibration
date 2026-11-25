using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models;
using Core.Models.Models.Fourier.SideChannelSpecularBlocker;
using Net.Utilities.Nlog.Entities.HtmlElements;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

public sealed partial class FourierSideChannelCache : CalibrationCacheBase
{
    [ObservableProperty]
    public partial int ChannelId { get; set; }

    [ObservableProperty]
    public partial FourierSideChannelSpecularBlockerCache FourierSideChannelSpecularBlockerCache { get; set; } = new();

    [ObservableProperty]
    public partial FourierSideChannelSpecularBlockerDTO FourierSideChannelSpecularBlocker { get; set; } = new();

    public object ToHtmlAnonymous() => new
    {
        FourierSideChannelSpecularBlockerCache.ProductivityInformation,
        FourierSideChannelSpecularBlockerCache.Item.MicroscopeLensInformation,
        FourierSideChannelSpecularBlockerCache.Item.LaserLightInformation,
        OpticsConfiguration = new HtmlQuote(FourierSideChannelSpecularBlockerCache.Item.OpticsConfiguration.ToHtmlAnonymous()),
        FourierSideChannelSpecularBlockerCache.Item.ScanLength,
        FourierSideChannelSpecularBlockerCache.Item.CalChipSiteModelEnum,
        FourierSideChannelSpecularBlockerCache.Item.FindBFMachinePosition,
        FourierSideChannelSpecularBlockerCache.VerifyLaserLightInformation,
        VerifyCIBConfiguration = new HtmlQuote(FourierSideChannelSpecularBlockerCache.VerifyCIBConfiguration.ToHtmlAnonymous()),
        FourierSideChannelSpecularBlockerCache.VerifyCIBPMTId,
        FourierSideChannelSpecularBlockerCache.VerifyImageWidth,
        FourierSideChannelSpecularBlockerCache.ExtinctionRatioThreshold
    };
}