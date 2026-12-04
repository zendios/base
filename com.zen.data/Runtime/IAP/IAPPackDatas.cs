using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Base
{
    /// <summary>Store product type. The numbers are Unity IAP's ProductType and are saved in IAPSettings: never change them.</summary>
    public enum IAPProductType
    {
        Consumable = 0,
        NonConsumable = 1,
        Subscription = 2,
    }

    /// <summary>
    /// A pack of the old IAPPackDatas asset. New games list IAPProduct rows in IAPSettings.products instead
    /// (Base > Hub > IAP Config > Import copies the packs there).
    /// </summary>
    [Serializable]
    public class IAPPackData : ItemData
    {
        [Tooltip("Product id in Google Play / App Store.")]
        public string productId;
        [Tooltip("Granted by IAPManager.TryGrant: Soft / Hard (CurrencyManager), Booster / Item (Rewards.Grant), Ad (Remove Ads), VIP.")]
        public List<Reward> rewards = new List<Reward>();
        [Tooltip("Shown on the pack: \"BEST VALUE\", \"-50%\"... Empty = none.")]
        public string badge;
        public Sprite icon;
        [Tooltip("May be offered in a popup by the game; off = only sold in the shop.")]
        public bool isOffer;

        /// <summary>What the pack grants as one line, from Rewards.Describe: "60 Token, 3,000 Cash, 2 x Nitro".</summary>
        public string Describe()
        {
            return string.Join(", ", rewards.Select(Rewards.Describe));
        }
    }

    /// <summary>
    /// The old home of the IAP packs (an asset in DataManager.itemDatas). The products now live in IAPSettings.products
    /// (Base > Hub > IAP Config > Import copies them); this asset is only read while IAPSettings has no product.
    /// </summary>
    [CreateAssetMenu(fileName = "IAPPackDatas", menuName = "Base/IAP Pack Datas")]
    public class IAPPackDatas : ItemDatas<IAPPackData>
    {
    }
}
