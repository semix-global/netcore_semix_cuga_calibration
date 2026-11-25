using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models;
using Core.Models.Models.Fourier.SideChannelSpecularBlocker;
using Net.Utilities.Nlog.Entities.HtmlElements;

namespace CugaCalibration.ViewModels.Common.Windows.Tools.Fourier;

public sealed partial class FourierSideChannelCache : CalibrationCacheBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item))]
    public partial int ChannelId { get; set; } = 1;

    [ObservableProperty]
    public partial FourierSideChannelSpecularBlockerCache FourierSideChannelSpecularBlockerCache { get; set; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Item))]
    public partial FourierSideChannelSpecularBlockerDTO FourierSideChannelSpecularBlocker { get; set; } = new();

    [Newtonsoft.Json.JsonIgnore]
    public FourierSideChannelSpecularBlockerDTOItem Item => ChannelId switch
    {
        1 => FourierSideChannelSpecularBlocker.Channel1Item,
        2 => FourierSideChannelSpecularBlocker.Channel2Item,
        _ => ThrowHelper.ThrowArgumentOutOfRangeException<FourierSideChannelSpecularBlockerDTOItem>(nameof(ChannelId))
    };

    public object ToHtmlAnonymous() => new
    {
        ChannelId,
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