using System;
using Base.Ads;
using NUnit.Framework;

/// <summary>
/// AdZativeLayoutStyle is generated from the zen_*.xml layouts of AdZative.aar (zen-android generateUnityLayouts):
/// which layout file a slot shows, and which ones can show a video ad.
/// </summary>
public class AdZativeLayoutTests
{
    [TestCase(AdZativeFormat.BANNER, "zen_banner")]
    [TestCase(AdZativeFormat.MREC, "zen_mrec")]
    [TestCase(AdZativeFormat.APP_OPEN, "zen_appopen")]
    [TestCase(AdZativeFormat.INTERSTITIAL, "zen_inter_media_top")]
    [TestCase(AdZativeFormat.REWARDED, "zen_inter_media_top")]
    public void Default_IsTheLayoutOfTheFormat(AdZativeFormat format, string layout)
    {
        Assert.AreEqual(layout, AdZativeSlotConfig.Layout(format, AdZativeLayoutStyle.Default, ""));
    }

    [Test]
    public void OldNumbers_KeepTheirMeaning()
    {
        // Saved in prefabs, assets and Remote Config: 0 = Custom, 1 = Style1 (Default), 2 = Style2 (media center).
        Assert.AreEqual("zen_inter_media_top", AdZativeSlotConfig.Layout(AdZativeFormat.INTERSTITIAL, (AdZativeLayoutStyle)1, ""));
        Assert.AreEqual("zen_inter_media_center", AdZativeSlotConfig.Layout(AdZativeFormat.REWARDED, (AdZativeLayoutStyle)2, ""));
        Assert.AreEqual("zen_banner", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, (AdZativeLayoutStyle)2, ""),
            "Style2 on a banner always showed zen_banner");
        Assert.AreEqual("my_layout", AdZativeSlotConfig.Layout(AdZativeFormat.MREC, (AdZativeLayoutStyle)0, "my_layout"));
    }

    [Test]
    public void LayoutOfTheFormat_IsShownByItsName()
    {
        Assert.AreEqual("zen_banner_media", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, AdZativeLayoutStyle.ZenBannerMedia, ""));
        Assert.AreEqual("zen_mrec", AdZativeSlotConfig.Layout(AdZativeFormat.MREC, AdZativeLayoutStyle.ZenMrec, ""));
    }

    [Test]
    public void LayoutOfAnotherFormat_ShowsDefault()
    {
        Assert.AreEqual("zen_banner", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, AdZativeLayoutStyle.ZenInterMediaTop, ""));
        Assert.AreEqual("zen_appopen", AdZativeSlotConfig.Layout(AdZativeFormat.APP_OPEN, AdZativeLayoutStyle.ZenMrec, ""));
    }

    [Test]
    public void LayoutRemovedFromTheAar_ShowsDefault()
    {
        // A prefab keeps the number of a retired layout: no name in the enum any more.
        Assert.AreEqual("zen_mrec", AdZativeSlotConfig.Layout(AdZativeFormat.MREC, (AdZativeLayoutStyle)999, ""));
    }

    [Test]
    public void CustomWithoutAName_ShowsDefault()
    {
        Assert.AreEqual("zen_banner", AdZativeSlotConfig.Layout(AdZativeFormat.BANNER, AdZativeLayoutStyle.Custom, ""));
    }

    [Test]
    public void OnlyLayoutsWithAMediaView_CanShowVideo()
    {
        Assert.IsFalse(AdZativeSlotConfig.HasMedia(AdZativeFormat.BANNER, AdZativeLayoutStyle.Default, ""));
        Assert.IsTrue(AdZativeSlotConfig.HasMedia(AdZativeFormat.BANNER, AdZativeLayoutStyle.ZenBannerMedia, ""));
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
                StringAssert.StartsWith("zen_", layout, $"{style} on {format}");
            }
        }
    }
}
