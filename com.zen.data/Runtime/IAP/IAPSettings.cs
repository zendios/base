using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Base
{
    /// <summary>
    /// One product the game sells (a row of IAPSettings.products): the store product and what it grants. The store
    /// product id is its key; an IAPButtonExtent with the same productId shows and grants it.
    /// </summary>
    [Serializable]
    public class IAPProduct
    {
        [Tooltip("Title shown on the button and sent to the store.")]
        public string name;
        [Tooltip("Product id in Google Play / App Store.")]
        public string productId;
        [Tooltip("Consumable: bought again and again (coins). NonConsumable: owned once (Remove Ads). Subscription: renews.")]
        public IAPProductType productType = IAPProductType.Consumable;
        [Tooltip("Price in USD: shown until the store answers with the local price, and written to the Google Play CSV.")]
        [Min(0)]
        public float priceUsd;
        [Tooltip("Granted by IAPManager.TryGrant: Soft / Hard (CurrencyManager), Booster / Item (Rewards.Grant), Ad (Remove Ads), VIP.")]
        public List<Reward> rewards = new List<Reward>();
        [Tooltip("Shown on the pack: \"BEST VALUE\", \"-50%\"... Empty = none.")]
        public string badge;
        public Sprite icon;
        [Tooltip("May be offered in a popup by the game; off = only sold in the shop.")]
        public bool isOffer;

        /// <summary>What the product grants as one line, from Rewards.Describe: "60 Token, 3,000 Cash, 2 x Nitro".</summary>
        public string Describe() => string.Join(", ", rewards.Select(Rewards.Describe));

        /// <summary>A pack of the old IAPPackDatas as a product (type and USD price were in the old catalog).</summary>
        public static IAPProduct From(IAPPackData pack)
        {
            return pack == null ? null : new IAPProduct
            {
                name = pack.name, productId = pack.productId, rewards = pack.rewards ?? new List<Reward>(),
                badge = pack.badge, icon = pack.icon, isOffer = pack.isOffer,
            };
        }
    }

    /// <summary>
    /// The game's store settings (Assets/Resources/IAPSettings.asset, edited in Base > Hub > IAP Config): every product
    /// the game sells (store id, type, price, name, rewards) and the Remove Ads product. IAPManager registers these
    /// products with the store; a game that has none here yet still runs on its old IAPProductCatalog.json.
    /// </summary>
    public class IAPSettings : ScriptableObject
    {
        public const string ResourcePath = "IAPSettings";

        /// <summary>Every Remove Ads product id ends with this.</summary>
        public const string RemoveAdsSuffix = "remove.ads";

        [Tooltip("Old games only (no product listed below): the product of the \"Remove ADs\" buttons. With products, " +
                 "the row whose Product ID ends with \"remove.ads\" is the Remove Ads product.")]
        [HideInInspector]
        public string removeAdsProductId = "";

        [Tooltip("Every product the game sells. IAPManager registers them with the store; an IAPButtonExtent with the " +
                 "same productId shows the name / price and grants the rewards.")]
        public List<IAPProduct> products = new List<IAPProduct>();

        /// <summary>
        /// The product the "Remove ADs" buttons sell: the row of products whose id ends with "remove.ads"; without one,
        /// removeAdsProductId (old games); without that, the package name + ".remove.ads".
        /// </summary>
        public string RemoveAdsProductId => GetRemoveAdsProductId(this);

        /// <summary>Same rule without an asset (no IAPSettings in the game): package name + ".remove.ads".</summary>
        public static string GetRemoveAdsProductId(IAPSettings settings)
        {
            var row = settings != null ? settings.RemoveAdsProduct : null;
            if (row != null)
                return row.productId.Trim();
            return settings != null && !string.IsNullOrWhiteSpace(settings.removeAdsProductId)
                ? settings.removeAdsProductId.Trim()
                : $"{Application.identifier}.{RemoveAdsSuffix}";
        }

        /// <summary>The first row of products whose Product ID ends with "remove.ads", or null.</summary>
        public IAPProduct RemoveAdsProduct =>
            products == null ? null : products.Find(x => x != null && x.productId != null && x.productId.Trim().EndsWith(RemoveAdsSuffix));

        /// <summary>The game lists its products here (else IAPManager reads the old IAPProductCatalog.json).</summary>
        public bool HasProducts => products != null && products.Count > 0;

        /// <summary>The product with this store id, or null.</summary>
        public IAPProduct FindProduct(string productId) =>
            string.IsNullOrEmpty(productId) || products == null ? null : products.Find(x => x != null && x.productId == productId);

        /// <summary>
        /// What IAPManager registers with the store: each product once (empty ids skipped), then the Remove Ads product
        /// as Non-Consumable when the list does not have it.
        /// </summary>
        internal List<(string id, IAPProductType type)> StoreProducts()
        {
            var result = new List<(string id, IAPProductType type)>();
            if (products != null)
                foreach (var product in products)
                {
                    string id = product?.productId?.Trim();
                    if (!string.IsNullOrEmpty(id) && !result.Exists(x => x.id == id))
                        result.Add((id, product.productType));
                }
            string removeAdsId = RemoveAdsProductId;
            if (!result.Exists(x => x.id == removeAdsId))
                result.Add((removeAdsId, IAPProductType.NonConsumable));
            return result;
        }

        private static IAPSettings instance;

        public static IAPSettings Instance
        {
            get
            {
                if (instance == null)
                    instance = Resources.Load<IAPSettings>(ResourcePath);
                return instance;
            }
        }
    }
}
