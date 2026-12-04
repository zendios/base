using System;
using System.Collections.Generic;

namespace Base
{
    /// <summary>What IAPManager does with a paid order the store hands over.</summary>
    internal enum IapOrderAction
    {
        /// <summary>Grant the rewards, remember the transaction, save, confirm.</summary>
        Grant,
        /// <summary>Granted before (the app died before the confirm): confirm only.</summary>
        ConfirmOnly,
        /// <summary>Nobody knows the rewards yet (they are on a button that is not loaded): keep the order, do not confirm.</summary>
        Wait,
        /// <summary>A reward cannot be granted (item id in no ItemDatas): grant nothing, do not confirm.</summary>
        Reject,
    }

    /// <summary>
    /// The decisions about a paid order, without the store: IAPManager asks, then acts. Kept apart so that every case
    /// (paid twice, app killed mid-purchase, rewards on a button) has an edit mode test.
    /// </summary>
    internal static class IapOrders
    {
        /// <summary>Transactions remembered in the save: enough for the orders a store can deliver again.</summary>
        public const int MaxRemembered = 30;

        public static IapOrderAction Decide(string transactionId, List<string> granted, List<Reward> rewards, Func<Reward, bool> canGrant)
        {
            if (!string.IsNullOrEmpty(transactionId) && granted != null && granted.Contains(transactionId))
                return IapOrderAction.ConfirmOnly;
            if (rewards == null || rewards.Count == 0)
                return IapOrderAction.Wait;
            foreach (var reward in rewards)
                if (reward == null || !canGrant(reward))
                    return IapOrderAction.Reject;
            return IapOrderAction.Grant;
        }

        /// <summary>Writes the transaction into the list of the save (the newest MaxRemembered are kept).</summary>
        public static void Remember(List<string> granted, string transactionId)
        {
            if (string.IsNullOrEmpty(transactionId) || granted.Contains(transactionId))
                return;
            granted.Add(transactionId);
            if (granted.Count > MaxRemembered)
                granted.RemoveRange(0, granted.Count - MaxRemembered);
        }

        /// <summary>
        /// What a purchase the store still holds gives back after a reinstall: Remove Ads and VIP of a Non-Consumable
        /// product, never currency or items. The Remove Ads product gives Remove Ads even when the game lists no row for it.
        /// </summary>
        public static List<CurrencyType> Entitlements(IAPProduct product, bool isRemoveAdsProduct)
        {
            var result = new List<CurrencyType>();
            if (isRemoveAdsProduct)
                result.Add(CurrencyType.Ad);
            if (product == null || product.productType != IAPProductType.NonConsumable || product.rewards == null)
                return result;
            foreach (var reward in product.rewards)
                if (reward != null && (reward.type == CurrencyType.Ad || reward.type == CurrencyType.VIP) && !result.Contains(reward.type))
                    result.Add(reward.type);
            return result;
        }
    }
}
