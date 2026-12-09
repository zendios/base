using System;
using System.Collections.Generic;
using System.Globalization;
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
        [Tooltip("Granted by IAPManager.TryGrant: Soft / Hard (CurrencyManager), Booster / Item (Rewards.Grant), Ad (Remove Ads), VIP. " +
                 "Not used on a sale row: it grants the rewards of its full-price product.")]
        public List<Reward> rewards = new List<Reward>();
        [Tooltip("Sale rows only: the Product ID of the full-price product. The sale grants its rewards (one list to edit) " +
                 "and {sale} in the badge is the discount against its price. Empty = not a sale.")]
        public string saleOf;
        [Tooltip("Shown on the pack: \"BEST VALUE\"... {sale} = the discount (\"-{sale}%\" -> \"-50%\"), {value} = how much more " +
                 "it gives per dollar than the smallest pack of the same currency (\"+{value}%\" -> \"+99%\"). Empty = none.")]
        public string badge;
        public Sprite icon;
        [Tooltip("May be offered in a popup by the game; off = only sold in the shop.")]
        public bool isOffer;
        [Tooltip("Limited offer: first day it is sold (UTC, yyyy-MM-dd). Its buttons hide before. Empty = always.")]
        public string startDate;
        [Tooltip("Limited offer: last day it is sold (UTC, yyyy-MM-dd). Its buttons hide after. Empty = always.")]
        public string endDate;

        // the full-price product of a sale row: set by IAPSettings (Link), never saved
        [NonSerialized] internal IAPProduct fullPrice;

        /// <summary>What a purchase grants: the full-price product's rewards for a sale row, else its own.</summary>
        public List<Reward> Rewards => fullPrice != null ? fullPrice.rewards : rewards;

        /// <summary>What the product grants as one line, from Rewards.Describe: "60 Token, 3,000 Cash, 2 x Nitro".</summary>
        public string Describe() => string.Join(", ", Rewards.Select(global::Base.Rewards.Describe));

        /// <summary>The discount of a sale row against its full-price product, in percent (50 = half price); 0 = not a sale.</summary>
        public int SalePercent =>
            fullPrice != null && fullPrice.priceUsd > 0 && priceUsd < fullPrice.priceUsd
                ? Mathf.RoundToInt(100f * (1f - priceUsd / fullPrice.priceUsd))
                : 0;

        /// <summary>A Non-Consumable whose every reward the player already has (Remove Ads, VIP, owned items): nothing
        /// left to buy.</summary>
        public bool IsOwned =>
            productType == IAPProductType.NonConsumable && Rewards.Count > 0 && Rewards.All(global::Base.Rewards.IsOwned);

        /// <summary>Sold on this day (UTC): inside startDate..endDate, both included; an empty or unreadable date is no limit.</summary>
        public bool IsOnSale(DateTime utcNow) =>
            (!TryDate(startDate, out var start) || utcNow.Date >= start) && (!TryDate(endDate, out var end) || utcNow.Date <= end);

        internal static bool TryDate(string text, out DateTime date) =>
            DateTime.TryParseExact(text?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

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

        /// <summary>The product with this store id, or null (a sale row comes linked to its full-price product).</summary>
        public IAPProduct FindProduct(string productId)
        {
            var product = Find(productId);
            Link(product);
            return product;
        }

        // ids compare trimmed: a stray space in the table must not break a lookup or a sale link
        private IAPProduct Find(string productId)
        {
            string id = productId?.Trim();
            return string.IsNullOrEmpty(id) || products == null ? null : products.Find(x => x != null && x.productId?.Trim() == id);
        }

        // sale rows find their full-price product when the asset loads and after each edit, so code that walks
        // products (a game's shop list) gets the right Rewards too
        private void OnEnable() => LinkSales();
        private void OnValidate() => LinkSales();

        /// <summary>Links every sale row to its full-price product.</summary>
        internal void LinkSales()
        {
            if (products != null)
                foreach (var product in products)
                    Link(product);
        }

        /// <summary>Links a sale row to its full-price product (not to itself, not to another sale row).</summary>
        internal void Link(IAPProduct product)
        {
            if (product == null)
                return;
            var full = string.IsNullOrWhiteSpace(product.saleOf) ? null : Find(product.saleOf.Trim());
            product.fullPrice = full != null && full != product && string.IsNullOrWhiteSpace(full.saleOf) ? full : null;
        }

        /// <summary>
        /// How much more the product gives per USD than the worst-value full-price pack of the same currency, in percent
        /// (from its first Soft / Hard reward and the USD prices). Only packs that give that currency alone are compared: a
        /// bundle (Remove Ads + 50 gems) is not a gem price. 0 when it is the worst value or has no currency.
        /// </summary>
        public int ValuePercent(IAPProduct product)
        {
            var reward = product?.Rewards.FirstOrDefault(x => x != null && (x.type == CurrencyType.Soft || x.type == CurrencyType.Hard));
            if (reward == null || product.priceUsd <= 0 || products == null)
                return 0;
            float rate = reward.amount / product.priceUsd, lowest = rate;
            foreach (var other in products)
            {
                if (other == null || !string.IsNullOrWhiteSpace(other.saleOf) || other.priceUsd <= 0 || other.rewards == null)
                    continue;
                if (other.rewards.Count == 1 && other.rewards[0] != null && other.rewards[0].type == reward.type)
                    lowest = Mathf.Min(lowest, other.rewards[0].amount / other.priceUsd);
            }
            return lowest > 0 ? Mathf.RoundToInt(100f * (rate / lowest - 1f)) : 0;
        }

        /// <summary>The badge with {sale} and {value} filled in; empty when the badge is empty or a number it needs is 0.</summary>
        public string Badge(IAPProduct product)
        {
            string badge = product?.badge;
            if (string.IsNullOrEmpty(badge))
                return "";
            Link(product);
            foreach (var (token, value) in new[] { ("{sale}", product.SalePercent), ("{value}", badge.Contains("{value}") ? ValuePercent(product) : 0) })
                if (badge.Contains(token))
                {
                    if (value <= 0)
                        return "";
                    badge = badge.Replace(token, value.ToString(CultureInfo.InvariantCulture));
                }
            return badge;
        }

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
