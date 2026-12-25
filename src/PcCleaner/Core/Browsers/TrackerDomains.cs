namespace PcCleaner.Core.Browsers;

/// <summary>
/// Kända annons- och spårningsföretag. Listan innehåller bara domäner som används för annonser och
/// mätning, aldrig sådana där man loggar in (t.ex. inte google.com, facebook.com eller linkedin.com),
/// så att man förblir inloggad på sina vanliga sidor.
/// </summary>
public static class TrackerDomains
{
    private static readonly HashSet<string> Domains = new(StringComparer.OrdinalIgnoreCase)
    {
        // Google och Microsoft: bara annonsdomänerna
        "doubleclick.net", "googleadservices.com", "googlesyndication.com", "googletagservices.com",
        "google-analytics.com", "2mdn.net", "clarity.ms", "adnxs.com",

        // Annonsnätverk och annonsbörser
        "2o7.net", "33across.com", "360yield.com", "3lift.com", "a-mo.net", "acuityplatform.com",
        "ad-delivery.net", "adfarm1.adition.com", "adform.net", "adgrx.com", "adhese.com", "adition.com",
        "adkernel.com", "admanmedia.com", "adnuntius.com", "adroll.com", "ads-twitter.com",
        "ads.linkedin.com", "adsafeprotected.com", "adsrvr.org", "adswizz.com", "adsymptotic.com",
        "adtelligent.com", "adtdp.com", "advertising.com", "amazon-adsystem.com", "analytics.yahoo.com",
        "aniview.com", "aralego.com", "atdmt.com", "betweendigital.com", "bidr.io", "bidswitch.net",
        "bluekai.com", "bttrack.com", "casalemedia.com", "chartbeat.net", "connectad.io", "connatix.com",
        "contextweb.com", "cpx.to", "creativecdn.com", "criteo.com", "criteo.net", "crwdcntrl.net",
        "delta-projects.com", "de17a.com", "deepintent.com", "demdex.net", "dotomi.com", "dpm.demdex.net",
        "emxdgt.com", "everesttech.net", "exelator.com", "exponential.com", "eyeota.net", "fwmrm.net",
        "gemius.pl", "gumgum.com", "id5-sync.com", "imrworldwide.com", "indexww.com", "inmobi.com",
        "innovid.com", "intentiq.com", "ipredictive.com", "kargo.com", "krxd.net", "lijit.com",
        "liadm.com", "loopme.me", "mathtag.com", "media.net", "media6degrees.com", "mediawallahscript.com",
        "mgid.com", "ml314.com", "mookie1.com", "moatads.com", "nexx360.io", "omnitagjs.com",
        "omtrdc.net", "onaudience.com", "openx.net", "opera-ads.com", "outbrain.com", "owneriq.net",
        "permutive.com", "pippio.com", "postrelease.com", "prebid.org", "pubmatic.com", "pubmnet.com",
        "quantserve.com", "quantcount.com", "rfihub.com", "richaudience.com", "rlcdn.com",
        "rubiconproject.com", "scorecardresearch.com", "seedtag.com", "semasio.net", "serving-sys.com",
        "sharethis.com", "sharethrough.com", "simpli.fi", "sitescout.com", "smaato.net", "smartadserver.com",
        "smartclip.net", "sonobi.com", "spotxchange.com", "springserve.com", "stackadapt.com",
        "stickyadstv.com", "taboola.com", "tapad.com", "teads.tv", "technoratimedia.com", "themediagrid.com",
        "tidaltv.com", "tremorhub.com", "tribalfusion.com", "triplelift.com", "truoptik.com", "tns-cs.net",
        "undertone.com", "unrulymedia.com", "videoamp.com", "vidoomy.com", "w55c.net", "weborama.fr",
        "yieldlab.net", "yieldmo.com", "yieldoptimizer.com", "zemanta.com", "zeotap.com",
    };

    /// <summary>
    /// Hör en kakas domän (t.ex. ".doubleclick.net" eller "cm.g.doubleclick.net") till en känd spårare?
    /// Bara hela domännamn jämförs, så "minadnxs.com" räknas inte som "adnxs.com".
    /// </summary>
    public static bool IsTracker(string host)
    {
        string name = host.Trim().Trim('.');
        while (name.Length > 0)
        {
            if (Domains.Contains(name))
            {
                return true;
            }

            int dot = name.IndexOf('.');
            if (dot < 0)
            {
                return false;
            }

            name = name[(dot + 1)..];
        }

        return false;
    }
}
