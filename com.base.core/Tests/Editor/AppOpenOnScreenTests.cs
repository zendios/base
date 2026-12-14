using System.Collections.Generic;
using Base.Ads;
using NUnit.Framework;

/// <summary>
/// Banners and MRECs hide only while an app open is on screen (com.base.core 1.8.2). Before, they followed the load
/// cycle of every app open placement: hidden on each background load, and shown again over an AdZative app open on
/// screen when the AdMob one answered no fill (V02D, Pixel 5, Base 1.8.0).
/// </summary>
public class AppOpenOnScreenTests
{
    private readonly List<bool> changes = new List<bool>();
    private readonly object admob = new object();
    private readonly object zative = new object();

    [SetUp]
    public void SetUp()
    {
        AppOpenOnScreen.Reset();
        changes.Clear();
        AppOpenOnScreen.OnChanged += changes.Add;
    }

    [TearDown]
    public void TearDown() => AppOpenOnScreen.Reset();

    [Test]
    public void ShowThenClose_HidesThenShows()
    {
        AppOpenOnScreen.Begin(admob);
        Assert.IsTrue(AppOpenOnScreen.IsShowing);
        AppOpenOnScreen.End(admob);
        Assert.IsFalse(AppOpenOnScreen.IsShowing);
        CollectionAssert.AreEqual(new[] { true, false }, changes);
    }

    [Test]
    public void EndOfAnAdNeverShown_ChangesNothing()
    {
        // A background load that fails or times out (no Show before it): the banner never blinks.
        AppOpenOnScreen.End(admob);
        Assert.IsFalse(AppOpenOnScreen.IsShowing);
        CollectionAssert.IsEmpty(changes);
    }

    [Test]
    public void NoFillOfOnePlacement_WhileAnotherIsOnScreen_KeepsTheBannerHidden()
    {
        AppOpenOnScreen.Begin(zative);
        AppOpenOnScreen.End(admob);   // AdMob app open: no fill / show failed, it was never on screen
        Assert.IsTrue(AppOpenOnScreen.IsShowing);
        CollectionAssert.AreEqual(new[] { true }, changes);
    }

    [Test]
    public void TwoAppOpensOverlapping_ShowAgainOnlyWhenTheLastLeaves()
    {
        AppOpenOnScreen.Begin(admob);
        AppOpenOnScreen.Begin(zative);
        AppOpenOnScreen.End(admob);
        Assert.IsTrue(AppOpenOnScreen.IsShowing);
        AppOpenOnScreen.End(zative);
        Assert.IsFalse(AppOpenOnScreen.IsShowing);
        CollectionAssert.AreEqual(new[] { true, false }, changes);
    }

    [Test]
    public void SameAdShownTwice_IsOneAppOpen()
    {
        AppOpenOnScreen.Begin(admob);
        AppOpenOnScreen.Begin(admob);
        AppOpenOnScreen.End(admob);
        Assert.IsFalse(AppOpenOnScreen.IsShowing);
        CollectionAssert.AreEqual(new[] { true, false }, changes);
    }
}
