using System;
using Base.Ads;
using NUnit.Framework;

/// <summary>
/// AdZativeLayoutStyle is generated from the adz_*.xml layouts of AdZative.aar (zen-android generateUnityLayouts):
/// which layout file a slot shows, and which ones can show a video ad.
/// </summary>
public class AdZativeLayoutTests
{
    [TestCase(AdZativeFormat.BANNER, "adz_banner")]
    [TestCase(AdZativeFormat.MREC, "adz_mrec")]
    [TestCase(AdZativeFormat.APP_OPEN, "adz_appopen")]
    [TestCase(AdZativeFormat.INTERSTITIAL, "adz_inter_media_top")]
    [TestCase(AdZativeFormat.REWARDED, "adz_inter_media_top")]
    public void Default_IsTheLayoutOfTheFormat(AdZativeFormat format, string layout)
    {
        Assert.AreEqual(layout, AdZativeSlotConfig.Layout(format, AdZativeLayoutStyle.Default, ""));
    }

    [Test]
    public void OldNumbers_KeepTheirMeaning()
    {
        // Saved in prefabs, assets and Remote Config: 0 = Custom, 1 = Style1 (Default), 2 = Style2 (media center).
        Assert.AreEqual("adz_inter_media_top", AdZativeSlotConfig.Layout(AdZativeFormat.INTERSTITIAL, (AdZativeLayoutStyle)1, ""));
        Assert.AreEqual("adz_inter_media_center", AdZativeSlotConfig.Layout(AdZativeFormat.REWARDED, (AdZativeLayoutStyle)2, ""));
        Assert.AreEqual("adz_banner", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, (AdZativeLayoutStyle)2, ""),
            "Style2 on a banner always showed adz_banner");
        Assert.AreEqual("my_layout", AdZativeSlotConfig.Layout(AdZativeFormat.MREC, (AdZativeLayoutStyle)0, "my_layout"));
    }

    [Test]
    public void LayoutOfTheFormat_IsShownByItsName()
    {
        Assert.AreEqual("adz_banner_media", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, AdZativeLayoutStyle.AdzBannerMedia, ""));
        Assert.AreEqual("adz_mrec", AdZativeSlotConfig.Layout(AdZativeFormat.MREC, AdZativeLayoutStyle.AdzMrec, ""));
    }

    [Test]
    public void LayoutOfAnotherFormat_ShowsDefault()
    {
        Assert.AreEqual("adz_banner", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, AdZativeLayoutStyle.AdzInterMediaTop, ""));
        Assert.AreEqual("adz_appopen", AdZativeSlotConfig.Layout(AdZativeFormat.APP_OPEN, AdZativeLayoutStyle.AdzMrec, ""));
    }

    [Test]
    public void LayoutRemovedFromTheAar_ShowsDefault()
    {
        // A prefab keeps the number of a retired layout: no name in the enum any more.
        Assert.AreEqual("adz_mrec", AdZativeSlotConfig.Layout(AdZativeFormat.MREC, (AdZativeLayoutStyle)999, ""));
    }

    [Test]
    public void CustomWithoutAName_ShowsDefault()
    {
        Assert.AreEqual("adz_banner", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, AdZativeLayoutStyle.Custom, ""));
    }

    [Test]
    public void OnlyLayoutsWithAMediaView_CanShowVideo()
    {
        Assert.IsFalse(AdZativeSlotConfig.HasMedia(AdZativeFormat.BANNER, AdZativeLayoutStyle.Default, ""));
        Assert.IsTrue(AdZativeSlotConfig.HasMedia(AdZativeFormat.BANNER, AdZativeLayoutStyle.AdzBannerMedia, ""));
        Assert.IsTrue(AdZativeSlotConfig.HasMedia(AdZativeFormat.MREC, AdZativeLayoutStyle.Default, ""));
        Assert.IsTrue(AdZativeSlotConfig.HasMedia(AdZativeFormat.BANNER, AdZativeLayoutStyle.Custom, "my_banner"),
            "a custom layout follows Video Mode");
    }

    [Test]
    public void EveryLayoutOfTheEnum_HasItsFile()
    {
        foreach (AdZativeLayoutStyle style in Enum.GetValues(typeof(AdZativeLayoutStyle)))
        {
            if (style == AdZativeLayoutStyle.Custom || style == AdZativeLayoutStyle.Default)
                continue;
            foreach (AdZativeFormat format in Enum.GetValues(typeof(AdZativeFormat)))
            {
                string layout = AdZativeSlotConfig.Layout(format, style, "");
                StringAssert.StartsWith("adz_", layout, $"{style} on {format}");
            }
        }
    }
}
