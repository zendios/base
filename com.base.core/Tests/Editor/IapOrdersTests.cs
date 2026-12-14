using System.Collections.Generic;
using Base;
using NUnit.Framework;

/// <summary>What IAPManager does with a paid order: granted once, confirmed only when it was granted before, kept
/// while nobody knows its rewards, refused when a reward cannot be given.</summary>
public class IapOrdersTests
{
    private static readonly List<Reward> Coins = new List<Reward> { new Reward { type = CurrencyType.Soft, amount = 1000 } };

    private static bool Always(Reward reward) => true;

    [Test]
    public void APaidOrderWithRewards_IsGranted()
    {
        Assert.AreEqual(IapOrderAction.Grant, IapOrders.Decide("tx1", new List<string>(), Coins, Always));
    }

    [Test]
    public void TheSameTransactionAgain_IsOnlyConfirmed()
    {
        var granted = new List<string>();
        IapOrders.Remember(granted, "tx1");   // granted and saved, the app died before the confirm

        Assert.AreEqual(IapOrderAction.ConfirmOnly, IapOrders.Decide("tx1", granted, Coins, Always));
        Assert.AreEqual(IapOrderAction.Grant, IapOrders.Decide("tx2", granted, Coins, Always));
    }

    [Test]
    public void ConfirmOnly_ComesBeforeEveryOtherCheck()
    {
        var granted = new List<string> { "tx1" };

        Assert.AreEqual(IapOrderAction.ConfirmOnly, IapOrders.Decide("tx1", granted, new List<Reward>(), reward => false));
    }

    [Test]
    public void NoRewardsKnownYet_TheOrderWaits()
    {
        // an old game keeps the rewards on the button, and no button of the product is loaded at launch
        Assert.AreEqual(IapOrderAction.Wait, IapOrders.Decide("tx1", new List<string>(), new List<Reward>(), Always));
        Assert.AreEqual(IapOrderAction.Wait, IapOrders.Decide("tx1", new List<string>(), null, Always));
    }

    [Test]
    public void ARewardThatCannotBeGranted_RefusesTheWholeOrder()
    {
        var rewards = new List<Reward>
        {
            new Reward { type = CurrencyType.Soft, amount = 1000 },
            new Reward { type = CurrencyType.Booster, id = "booster_typo", amount = 3 },
        };

        Assert.AreEqual(IapOrderAction.Reject, IapOrders.Decide("tx1", new List<string>(), rewards, reward => reward.type != CurrencyType.Booster));
    }

    [Test]
    public void AnOrderWithoutTransactionId_IsStillGranted()
    {
        var granted = new List<string>();
        IapOrders.Remember(granted, "");

        Assert.AreEqual(0, granted.Count);
        Assert.AreEqual(IapOrderAction.Grant, IapOrders.Decide("", granted, Coins, Always));
    }

    [Test]
    public void Remember_KeepsTheNewestTransactions_Once()
    {
        var granted = new List<string>();
        for (int i = 0; i < IapOrders.MaxRemembered + 5; i++)
            IapOrders.Remember(granted, "tx" + i);
        IapOrders.Remember(granted, "tx" + (IapOrders.MaxRemembered + 4));

        Assert.AreEqual(IapOrders.MaxRemembered, granted.Count);
        Assert.IsFalse(granted.Contains("tx4"));
        Assert.IsTrue(granted.Contains("tx5"));
        Assert.AreEqual("tx" + (IapOrders.MaxRemembered + 4), granted[granted.Count - 1]);
    }

    [Test]
    public void Entitlements_AreRemoveAdsAndVipOfANonConsumable_NeverCurrency()
    {
        var bundle = new IAPProduct
        {
            productId = "com.game.starter",
            productType = IAPProductType.NonConsumable,
            rewards = new List<Reward>
            {
                new Reward { type = CurrencyType.Ad, amount = 1 },
                new Reward { type = CurrencyType.Soft, amount = 5000 },
                new Reward { type = CurrencyType.VIP, amount = 1 },
            },
        };

        Assert.AreEqual(new[] { CurrencyType.Ad, CurrencyType.VIP }, IapOrders.Entitlements(bundle, false).ToArray());
    }

    [Test]
    public void Entitlements_AConsumableGivesNothingBack()
    {
        var coins = new IAPProduct
        {
            productId = "com.game.coins",
            productType = IAPProductType.Consumable,
            rewards = new List<Reward> { new Reward { type = CurrencyType.Ad, amount = 1 }, new Reward { type = CurrencyType.Soft, amount = 5000 } },
        };

        Assert.AreEqual(0, IapOrders.Entitlements(coins, false).Count);
    }

    [Test]
    public void Entitlements_TheRemoveAdsProduct_WithoutARow_StillRemovesTheAds()
    {
        Assert.AreEqual(new[] { CurrencyType.Ad }, IapOrders.Entitlements(null, true).ToArray());

        var row = new IAPProduct
        {
            productType = IAPProductType.NonConsumable,
            rewards = new List<Reward> { new Reward { type = CurrencyType.Ad, amount = 1 } },
        };
        Assert.AreEqual(new[] { CurrencyType.Ad }, IapOrders.Entitlements(row, true).ToArray());   // not twice
    }
}
