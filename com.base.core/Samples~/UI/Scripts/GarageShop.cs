using Base;

/// <summary>What the garage shows for an item, and the one thing its button does.</summary>
public enum GarageItemState
{
    InUse = 0,
    Owned = 1,
    BuySoft = 2,
    WatchAds = 3,
    Locked = 4,
}

/// <summary>
/// The rules of the sample garage, from the ItemData fields: an owned item can be used; unlock = Level keeps an item
/// locked until the player has won unlockPrice games; then currencyType says how to get it: Soft = price coins,
/// Ad = price rewarded ads (isOwnerPay counts the ones watched).
/// </summary>
public static class GarageShop
{
    /// <summary>Games won so far (GameCounters), 0 before the save is loaded.</summary>
    public static int Wins => DataManager.IsLoaded && DataManager.UserData != null ? DataManager.UserData.totalWin : 0;

    public static GarageItemState StateOf(ItemData item, bool isCurrent, int wins)
    {
        if (item.isOwner)
            return isCurrent ? GarageItemState.InUse : GarageItemState.Owned;
        if (item.unlock == CurrencyType.Level && wins < item.unlockPrice)
            return GarageItemState.Locked;
        return item.currencyType == CurrencyType.Ad ? GarageItemState.WatchAds : GarageItemState.BuySoft;
    }

    /// <summary>The player paid the price in coins: the item is theirs.</summary>
    public static void OwnBySoft(ItemData item) => Own(item, CurrencyType.Soft);

    /// <summary>One more rewarded ad watched for this item. True when that was the last one: the item is theirs.</summary>
    public static bool AddAdWatched(ItemData item)
    {
        item.isOwnerPay++;
        if (item.isOwnerPay < item.price)
            return false;
        Own(item, CurrencyType.Ad);
        return true;
    }

    private static void Own(ItemData item, CurrencyType by)
    {
        item.isUnlocked = true;
        item.isOwner = true;
        item.isOwnerBy = by;
    }
}
