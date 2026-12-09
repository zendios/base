#if USE_IN_APP_PURCHASE
using Base.Ads;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;

namespace Base
{
    /// <summary>
    /// A purchase button: shows its product (name, price, rewards) and asks IAPManager to buy it. IAPManager owns the
    /// order: it grants, saves and confirms, also when this button is gone by then.
    /// </summary>
    public class IAPButtonExtent : MonoBehaviour
    {
        /// <summary>A purchase button was pressed (the ads hold interstitials for a while).</summary>
        public static event System.Action OnPurchaseStarted;

        internal static void RaisePurchaseStarted() => OnPurchaseStarted?.Invoke();

        private StoreController storeController => IAPManager.Instance?.store;

        [Tooltip("Product id of IAPSettings.products (Base > Hub > IAP Config): that product gives the name, price and rewards.")]
        public string productId;
        private string localizedPrice;
        private string isoCurrencyCode;

        public Button button = null;
        public TextMeshProUGUI titleText = null;
        public TextMeshProUGUI priceText = null;
        [Tooltip("Optional: what the product grants (from its rewards), else the store's description.")]
        public TextMeshProUGUI descriptionText = null;
        [Tooltip("Optional: the product's icon (IAPSettings).")]
        public Image iconImage = null;
        [Tooltip("Optional: the pack's badge (\"BEST VALUE\"...); its object is hidden when the pack has none.")]
        public TextMeshProUGUI badgeText = null;
        [Tooltip("Optional: the whole badge (the ribbon with its text), shown only when the pack has a badge. Empty = the badge text.")]
        public GameObject badgeRoot = null;

        public Transform startParticlePosition;
        [Tooltip("Only used while the product has no rewards in IAPSettings (Base > Hub > IAP Config): what the purchase grants.")]
        public List<IAPReward> rewards = new List<IAPReward>();

        private Product product;
        private bool hiddenByBase;          // RefreshForSale hid it: shown again when the product is sold again
        private ProductCatalog catalog;
        private bool isCatalogLoaded;

        private void OnValidate()
        {
            if (button == null)
                TryGetComponent(out button);

#if UNITY_EDITOR
            // Show the pack in the prefab: icon, badge, name, price and description, so the layout can be judged.
            var editorPack = FindPackInEditor();
            if (editorPack != null)
            {
                UnityEditor.EditorApplication.delayCall += () => PreviewInEditor(editorPack);
                return;
            }
#endif
            if (titleText && rewards != null && rewards.Count > 0)
            {
                var softReward = rewards.FirstOrDefault(x => x.type == CurrencyType.Soft);
                if (softReward != null)
                    titleText.text = softReward.value.ToString();
            }
        }

#if UNITY_EDITOR
        private IAPProduct FindPackInEditor()
        {
            var settings = IAPSettings.Instance;
            if (settings != null && settings.HasProducts)
                return settings.FindProduct(productId);
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:IAPPackDatas"))
            {
                var pack = FindPack(UnityEditor.AssetDatabase.LoadAssetAtPath<IAPPackDatas>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)));
                if (pack != null)
                    return pack;
            }
            return null;
        }

        private void PreviewInEditor(IAPProduct pack)
        {
            // Play and a build show the pack through Start: the preview is for editing only.
            if (this == null || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.BuildPipeline.isBuildingPlayer)
                return;
            var graphics = GetComponentsInChildren<Graphic>(true);
            var before = new string[graphics.Length];
            for (int i = 0; i < graphics.Length; i++)
                before[i] = UnityEditor.EditorJsonUtility.ToJson(graphics[i]);

            ApplyPack(pack);
            ApplyCatalog();
            WarnIfDescriptionDiffers(pack);
            NameAfterPack(pack);

            // Dirty only what the preview changed. OnValidate runs on every load and domain reload: marking every
            // Graphic made each scene and prefab with a button "modified" again and again, with nothing to save.
            for (int i = 0; i < graphics.Length; i++)
                if (graphics[i] != null && UnityEditor.EditorJsonUtility.ToJson(graphics[i]) != before[i])
                    UnityEditor.EditorUtility.SetDirty(graphics[i]);
        }

        // The slot (the outermost prefab instance of this button) is named after its pack, to find it in the Hierarchy.
        // Only a slot that holds this one button: never a popup that holds many.
        private void NameAfterPack(IAPProduct pack)
        {
            if (Application.isPlaying || string.IsNullOrEmpty(pack.name))
                return;
            var slot = UnityEditor.PrefabUtility.GetOutermostPrefabInstanceRoot(gameObject);
            var target = slot != null ? slot : gameObject;
            if (target.name == pack.name || target.GetComponentsInChildren<IAPButtonExtent>(true).Length != 1)
                return;
            target.name = pack.name;
            UnityEditor.EditorUtility.SetDirty(target);
            if (slot != null)
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }

        // Old games (IAPProductCatalog.json + IAPPackDatas): the catalog description is a copy of the pack's and goes
        // stale. With the products in IAPSettings there is no copy.
        private void WarnIfDescriptionDiffers(IAPProduct pack)
        {
            var settings = IAPSettings.Instance;
            if (settings != null && settings.HasProducts)
                return;
            var description = CatalogItem?.defaultDescription.Description;
            string expected = pack.Describe();
            if (!string.IsNullOrEmpty(description) && description != expected)
                Debug.LogWarning($"[IAP] {name}: the catalog description of {productId} (\"{description}\") is not the pack's " +
                                 $"(\"{expected}\"): Base > Hub > IAP Config > Import moves the products into IAPSettings.", this);
        }
#endif

        /// <summary>The product of IAPSettings whose productId this button has (else the pack of the old IAPPackDatas), or null.</summary>
        internal IAPProduct Declared
        {
            get
            {
                var settings = IAPSettings.Instance;
                return settings != null && settings.HasProducts ? settings.FindProduct(productId) : FindPack(DataManager.Get<IAPPackDatas>());
            }
        }

        private IAPProduct FindPack(IAPPackDatas packs)
        {
            return packs == null || string.IsNullOrEmpty(productId) ? null : IAPProduct.From(packs.list.FirstOrDefault(x => x.productId == productId));
        }

        // Unity's codeless IAP button on the same object buys and confirms on its own: one click became two
        // transactions, and a Cancel on one store sheet still granted the other. Disabled before its Start adds the click.
        private void Awake()
        {
            foreach (var component in GetComponents<MonoBehaviour>())
            {
                if (component == null || component == this || !component.enabled)
                    continue;
                if (component.GetType().Namespace != "UnityEngine.Purchasing")
                    continue;
                component.enabled = false;
                Debug.LogError($"[IAP] {name}: {component.GetType().Name} next to IAPButtonExtent was disabled (two purchases " +
                               "per click). Remove it from the prefab (Base > Hub > IAP Config lists them).", this);
            }
        }

        private void Start()
        {
            var pack = Declared;

            // No product: not a purchase button (e.g. the free-reward slot of the shop).
            if (string.IsNullOrEmpty(productId))
                return;

            RefreshForSale();

            // Name, price and description of the catalog show even before the store answers (or without a store).
            ApplyPack(pack);
            ApplyCatalog();

            // The click works whatever the store's state is: IAPManager tells the player when the product is not there.
            if (button != null)
            {
                button.onClick.RemoveListener(OnClick);
                button.onClick.AddListener(OnClick);
            }

            IAPManager.Register(this);   // the store's price comes through UpdateUI when the products are fetched
            UpdateUI();
        }

        private void OnEnable()
        {
            IAPManager.RefreshButtonsSoon();   // a shop opens: its other buttons (some hidden) check their product again
            if (product != null)
                AnalyticsManager.LogIAP(name, productId, IAPStatus.Show, localizedPrice, isoCurrencyCode);
        }

        private void OnDestroy() => IAPManager.Unregister(this);

        /// <summary>
        /// Hides the button while its product is not sold (outside startDate..endDate, or a Non-Consumable the player
        /// owns) and shows it again when it is: only a button Base hid, never one the game hid.
        /// </summary>
        internal void RefreshForSale()
        {
            var pack = Declared;
            bool sold = pack == null || (pack.IsOnSale(DateTime.UtcNow) && !pack.IsOwned);
            if (!sold && gameObject.activeSelf)
            {
                hiddenByBase = true;
                gameObject.SetActive(false);
            }
            else if (sold && hiddenByBase)
            {
                hiddenByBase = false;
                gameObject.SetActive(true);
            }
        }

        private void OnClick() => IAPManager.Purchase(productId, this);

        /// <summary>The product of this button in the old IAPProductCatalog.json (Resources); null when none declares it.</summary>
        private ProductCatalogItem CatalogItem
        {
            get
            {
                if (!isCatalogLoaded)
                {
                    isCatalogLoaded = true;
                    catalog = ProductCatalog.LoadDefaultCatalog();
                }
                return string.IsNullOrEmpty(productId) ? null : catalog?.allValidProducts.FirstOrDefault(x => x.id == productId);
            }
        }

        /// <summary>
        /// Title, description and USD price the game itself declares for this product: its row of IAPSettings.products
        /// (the description is what the rewards grant), else the old IAPProductCatalog.json. Empty / 0 = not declared.
        /// </summary>
        private void GetListing(out string title, out string description, out decimal price)
        {
            title = description = null;
            price = 0;
            var settings = IAPSettings.Instance;
            if (settings != null && settings.HasProducts)
            {
                var declared = settings.FindProduct(productId);
                if (declared == null)
                    return;
                title = declared.name;
                description = declared.Describe();
                price = (decimal)declared.priceUsd;
                return;
            }
            var item = CatalogItem;
            if (item == null)
                return;
            title = item.defaultDescription.Title;
            description = item.defaultDescription.Description;
            price = item.googlePrice.value;
        }

        // The declared price is a USD fallback; the store's localized price replaces it in UpdateUI.
        private void ApplyCatalog()
        {
            GetListing(out string title, out string description, out decimal price);
            if (titleText != null && !string.IsNullOrEmpty(title))
                titleText.text = title;
            if (descriptionText != null && !string.IsNullOrEmpty(description))
                descriptionText.text = description;
            if (priceText != null && localizedPrice == null && price > 0)
                priceText.text = "$" + price.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void ApplyPack(IAPProduct pack)
        {
            if (pack == null)
                return;
            if (iconImage != null && pack.icon != null)
                iconImage.sprite = pack.icon;
            var settings = IAPSettings.Instance;
            string text = settings != null ? settings.Badge(pack) : pack.badge;
            if (badgeText != null)
                badgeText.text = text;
            var badge = badgeRoot != null ? badgeRoot : badgeText != null ? badgeText.gameObject : null;
            if (badge != null)
                badge.SetActive(!string.IsNullOrEmpty(text));
            ApplyRewards(pack);
        }

        // The reward cells of the slot (IAPRewardItem): the rows take the Soft / Hard / Remove Ads / VIP rewards, the grid
        // cells the boosters and items, each in order.
        private void ApplyRewards(IAPProduct pack)
        {
            var cells = GetComponentsInChildren<IAPRewardItem>(true);
            if (cells.Length == 0)
                return;
            var items = pack.Rewards.Where(x => x.type == CurrencyType.Booster || x.type == CurrencyType.Item).ToList();
            var lines = pack.Rewards.Except(items).ToList();
            Fill(cells.Where(x => x.IsRow).ToList(), lines, pack, "rows");
            Fill(cells.Where(x => !x.IsRow).ToList(), items, pack, "grid cells");
        }

        private void Fill(List<IAPRewardItem> cells, List<Reward> rewards, IAPProduct pack, string kind)
        {
            for (int i = 0; i < cells.Count; i++)
                cells[i].Show(i < rewards.Count ? rewards[i] : null);
            if (rewards.Count > cells.Count)
                Debug.LogWarning($"[IAP] {name}: product {pack.productId} has {rewards.Count} rewards for {cells.Count} {kind}: add cells.", this);
        }

        public void UpdateUI()
        {
            if (storeController == null) return;

            if (product == null && !string.IsNullOrEmpty(productId))
                product = storeController.GetProductById(productId);

            if (product == null)
                return;

            if (product.metadata != null)
            {
                localizedPrice = product.metadata.localizedPriceString;
                isoCurrencyCode = product.metadata.isoCurrencyCode;
            }

            GetListing(out string declaredTitle, out string declaredDescription, out _);
            bool hasCatalogTitle = !string.IsNullOrEmpty(declaredTitle);
            if (titleText != null && product.metadata != null && !hasCatalogTitle)
            {
                string title = product.metadata.localizedTitle;
                try
                {
                    if (!string.IsNullOrEmpty(title) && title.Contains("("))
                        title = title.Split('(')?.FirstOrDefault()?.Trim();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                }
                finally
                {
                    if (titleText != null && !string.IsNullOrEmpty(title))
                        titleText.text = title.ToUpper();
                }
            }

            if (priceText != null && product.metadata != null)
            {
                priceText.text = product.metadata.localizedPriceString;
            }

            bool hasCatalogDescription = !string.IsNullOrEmpty(declaredDescription);
            if (descriptionText != null && !hasCatalogDescription && product.metadata != null)
                descriptionText.text = product.metadata.localizedDescription;
        }


        public void Restore() => IAPManager.RestorePurchases();

        [Serializable]
        public class IAPReward
        {
            public CurrencyType type = CurrencyType.Soft;
            public int value = 10000;
        }
    }
}
#else
using UnityEngine;
namespace Base
{
    /// <summary>Without com.unity.purchasing: keeps the fields game code sets, so it compiles either way.</summary>
    public class IAPButtonExtent : MonoBehaviour
    {
        /// <summary>A purchase button was pressed (the ads hold interstitials for a while).</summary>
        public static event System.Action OnPurchaseStarted;

        public string productId;
    }
}
#endif