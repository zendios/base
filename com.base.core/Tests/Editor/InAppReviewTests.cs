using Base.Ads;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// The review request after a win: at 3 wins, at 6, then never again. Before, the "no more" value (-1) was compared as a
/// win count, so a request that failed twice (no Play Store, offline) was repeated after every win and held every
/// interstitial back (AdsManager.IsTimeToShowAds).
/// </summary>
public class InAppReviewTests
{
    [Test]
    public void AskedAtThreeWins_ThenAtSix_ThenNeverAgain()
    {
        Assert.IsFalse(InAppReview.IsTimeToShow(false, 2, 3));
        Assert.IsTrue(InAppReview.IsTimeToShow(false, 3, 3));

        int second = InAppReview.NextWinToShow(3);
        Assert.AreEqual(6, second);
        Assert.IsFalse(InAppReview.IsTimeToShow(false, 5, second));
        Assert.IsTrue(InAppReview.IsTimeToShow(false, 6, second));

        int third = InAppReview.NextWinToShow(second);
        Assert.AreEqual(InAppReview.NoMoreRequests, third);
        Assert.IsFalse(InAppReview.IsTimeToShow(false, 7, third));
        Assert.IsFalse(InAppReview.IsTimeToShow(false, 1000, third));
    }

    [Test]
    public void RatedPlayer_IsNotAsked()
    {
        Assert.IsFalse(InAppReview.IsTimeToShow(true, 10, 3));
    }

    [Test]
    public void StorePage_PerPlatform()
    {
        Assert.AreEqual("https://play.google.com/store/apps/details?id=com.game.id",
            AdsManager.StoreUrl(RuntimePlatform.Android, "com.game.id", null));
        Assert.AreEqual("https://apps.apple.com/app/id123456789",
            AdsManager.StoreUrl(RuntimePlatform.IPhonePlayer, "com.game.id", "123456789"));
        Assert.IsNull(AdsManager.StoreUrl(RuntimePlatform.IPhonePlayer, "com.game.id", ""));
        Assert.IsNull(AdsManager.StoreUrl(RuntimePlatform.OSXEditor, "com.game.id", "123456789"));
    }
}
