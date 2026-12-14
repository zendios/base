using NUnit.Framework;

public class GarageShopTests
{
    private static SampleGarageItem Item(CurrencyType unlock, int unlockPrice, CurrencyType pay, int price) =>
        new SampleGarageItem { id = "item", unlock = unlock, unlockPrice = unlockPrice, currencyType = pay, price = price };

    [Test]
    public void OwnedItem_IsInUseOnlyWhenItIsTheCurrentOne()
    {
        var item = Item(CurrencyType.Level, 5, CurrencyType.Soft, 100);
        item.isOwner = true;

        Assert.AreEqual(GarageItemState.InUse, GarageShop.StateOf(item, true, 0));
        Assert.AreEqual(GarageItemState.Owned, GarageShop.StateOf(item, false, 0), "owned: the level lock no longer counts");
    }

    [TestCase(2, GarageItemState.Locked)]
    [TestCase(3, GarageItemState.BuySoft)]
    [TestCase(9, GarageItemState.BuySoft)]
    public void LevelLock_OpensAtTheWinsItAsksFor(int wins, GarageItemState expected)
    {
        Assert.AreEqual(expected, GarageShop.StateOf(Item(CurrencyType.Level, 3, CurrencyType.Soft, 100), false, wins));
    }

    [Test]
    public void ItemPaidWithAds_IsOwnedAfterTheLastAd_NotBefore()
    {
        var item = Item(CurrencyType.Level, 0, CurrencyType.Ad, 3);
        Assert.AreEqual(GarageItemState.WatchAds, GarageShop.StateOf(item, false, 0));

        Assert.IsFalse(GarageShop.AddAdWatched(item));
        Assert.IsFalse(GarageShop.AddAdWatched(item));
        Assert.IsFalse(item.isOwner);
        Assert.AreEqual(2, item.isOwnerPay);

        Assert.IsTrue(GarageShop.AddAdWatched(item));
        Assert.IsTrue(item.isOwner);
        Assert.AreEqual(CurrencyType.Ad, item.isOwnerBy);
        Assert.AreEqual(GarageItemState.Owned, GarageShop.StateOf(item, false, 0));
    }

    [Test]
    public void ItemBoughtWithCoins_IsOwnedAndSaved()
    {
        var item = Item(CurrencyType.Level, 0, CurrencyType.Soft, 100);
        GarageShop.OwnBySoft(item);

        Assert.IsTrue(item.isOwner);
        Assert.IsTrue(item.isUnlocked);
        Assert.AreEqual(CurrencyType.Soft, item.isOwnerBy);
    }
}
