using CommunityToolkit.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Core.Models.Models;
using Core.Models.Models.Fourier.SideChannelSpecularBlocker;
using Microsoft.Extensions.Logging;
using Net.Utilities.Nlog.Entities.HtmlElements;
using Net.Utilities.WPF.MVVM;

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

    partial void OnChannelIdChanged(int value)
    {
        try
        {
            switch (value)
            {
                case 1:
                    FourierSideChannelSpecularBlocker.Channel1Item.Review();
                    FourierSideChannelSpecularBlocker.Channel1Item.ReviewCIB();
                    break;

                case 2:
                    FourierSideChannelSpecularBlocker.Channel2Item.Review();
                    FourierSideChannelSpecularBlocker.Channel2Item.ReviewCIB();
                    break;

                default:
                    ThrowHelper.ThrowArgumentOutOfRangeException(nameof(value));
                    break;
            }
        }
        catch (Exception ex)
        {
            var logger = HostApplication.GetRequiredService<ILogger<FourierSideChannelCache>>();

            logger.LogError(ex, "{Name}: Switch Channel Id: {ChannelId}, Review Failed", nameof(FourierSideChannelCache), value);
        }
    }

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