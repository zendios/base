#if USE_IN_APP_PURCHASE
using Base.Ads;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Base
{
    /// <summary>
    /// Owns the store and every order: connects, fetches the products and the purchases the store still holds, grants a
    /// paid order exactly once (IapOrders decides), confirms it, gives Remove Ads / VIP back after a reinstall. A button
    /// (IAPButtonExtent) only shows its product and asks to buy.
    /// </summary>
    public class IAPManager : MonoBehaviour
    {
        public StoreController store { get; private set; }
        public static IAPManager Instance { get; private set; }

        /// <summary>A paid order was granted and confirmed (the product id): close the offer, refresh the shop.</summary>
        public static event Action<string> OnOrderGranted;

        /// <summary>
        /// Rewards Base does not grant itself (Skin, Level, Other..., or a Booster / Item without an id), by product id: the
        /// game grants them here. Raised for every paid order, also one delivered again at launch when no button exists.
        /// </summary>
        public static event Action<string, Reward> OnGrantProductReward;

        /// <summary>
        /// The same rewards for a handler that needs the button: only raised when a button of the product is loaded. New
        /// code: OnGrantProductReward. Soft / Hard / Ad (remove ads) / VIP and Booster / Item with an id are granted by Base.
        /// </summary>
        public static event Action<IAPButtonExtent, IAPButtonExtent.IAPReward> OnGrantReward;

        private static readonly List<IAPButtonExtent> buttons = new List<IAPButtonExtent>();

        private readonly List<PendingOrder> waiting = new List<PendingOrder>();   // paid, not granted yet (see Handle)
        private IAPButtonExtent source;     // the button of the last purchase: where the reward FX starts
        private Orders fetched;             // the purchases the store holds, until the save is loaded
        private Coroutine dataWait;
        private bool isConnecting;
        private bool isRestoring;
        private bool refreshButtons;        // RefreshButtonsSoon was asked: done in LateUpdate, outside any OnEnable

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            buttons.Clear();
            OnOrderGranted = null;
            OnGrantProductReward = null;
            OnGrantReward = null;
        }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            DontDestroyOnLoad(Instance);
            DataManager.OnLoaded -= RefreshButtonsSoon;
            DataManager.OnLoaded += RefreshButtonsSoon;   // owned products are known once the save is loaded

            store = UnityIAPServices.StoreController();
            store.OnStoreConnected += OnStoreConnected;
            store.OnStoreDisconnected += OnStoreDisconnected;
            store.OnProductsFetchFailed += OnProductsFetchedFailed;
            store.OnProductsFetched += OnProductsFetched;
            store.OnPurchasePending += Handle;
            store.OnPurchaseConfirmed += OnPurchaseConfirmed;
            store.OnPurchaseFailed += OnPurchaseFailed;
            store.OnPurchasesFetched += OnPurchasesFetched;
            store.OnPurchasesFetchFailed += OnPurchasesFetchFailed;
            Connect();
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;
            DataManager.OnLoaded -= RefreshButtonsSoon;
            if (store == null)
                return;
            store.OnStoreConnected -= OnStoreConnected;
            store.OnStoreDisconnected -= OnStoreDisconnected;
            store.OnProductsFetchFailed -= OnProductsFetchedFailed;
            store.OnProductsFetched -= OnProductsFetched;
            store.OnPurchasePending -= Handle;
            store.OnPurchaseConfirmed -= OnPurchaseConfirmed;
            store.OnPurchaseFailed -= OnPurchaseFailed;
            store.OnPurchasesFetched -= OnPurchasesFetched;
            store.OnPurchasesFetchFailed -= OnPurchasesFetchFailed;
        }

        private void LateUpdate()
        {
            if (!refreshButtons)
                return;
            refreshButtons = false;
            foreach (var button in buttons.ToArray())
                if (button != null)
                    button.RefreshForSale();
        }

        /// <summary>
        /// Every purchase button checks again (next LateUpdate) whether its product is sold now: dates, a Non-Consumable
        /// the player owns. Base calls it after a grant, a restore, the save load, and when a button shows. A game calls it
        /// when it opens a popup whose only purchase button may be hidden (a limited offer that starts today).
        /// </summary>
        public static void RefreshButtonsSoon()
        {
            if (Instance != null)
                Instance.refreshButtons = true;
        }

        // The store was not reachable at launch (offline): try again when the player comes back to the game.
        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && store != null)
                Recover();
        }

        private async void Connect()
        {
            if (isConnecting)
                return;
            isConnecting = true;
            try
            {
                await store.Connect();
                store.FetchProducts(StoreProducts());
            }
            catch (Exception e)
            {
                Debug.LogError("[IAP] The store did not connect (tried again when the game is back in front or a product is bought): " + e.Message);
            }
            finally
            {
                isConnecting = false;
            }
        }

        private void Recover()
        {
            var state = store.GetConnectionState();
            if (state == ConnectionState.Disconnected || state == ConnectionState.Unavailable)
                Connect();
            else if (state == ConnectionState.Connected && store.GetProducts().Count == 0)
                store.FetchProducts(StoreProducts());
        }

        /// <summary>
        /// The products of IAPSettings (Base > Hub > IAP Config). A game that lists none there yet keeps its old
        /// IAPProductCatalog.json, and its Remove Ads product (IAPSettings) is added when the catalog lacks it.
        /// </summary>
        private static List<ProductDefinition> StoreProducts()
        {
            var products = new List<ProductDefinition>();
            var settings = IAPSettings.Instance;
            if (settings != null && settings.HasProducts)
            {
                foreach (var (id, type) in settings.StoreProducts())
                    products.Add(new ProductDefinition(id, (ProductType)(int)type));
                return products;
            }

            var catalog = ProductCatalog.LoadDefaultCatalog();
            if (catalog != null)
            {
                var catalogProvider = CodelessCatalogProvider.PopulateCatalogProvider(catalog);
                if (catalogProvider != null)
                    products.AddRange(catalogProvider.GetProducts());
            }
            string removeAdsId = IAPSettings.GetRemoveAdsProductId(settings);
            if (!products.Exists(x => x.id == removeAdsId))
                products.Add(new ProductDefinition(removeAdsId, ProductType.NonConsumable));
            return products;
        }

        void OnStoreConnected()
        {
            Debug.Log($"OnStoreConnected.");
        }

        void OnStoreDisconnected(StoreConnectionFailureDescription description)
        {
            Debug.Log($"OnStoreDisconnected: {description.message}");
        }

        // The products are known: ask for the purchases the store still holds (an order paid while the app was killed
        // comes back through Handle, an owned Remove Ads through OnPurchasesFetched), and show the store's prices.
        void OnProductsFetched(List<Product> products)
        {
            Debug.Log($"OnProductsFetched: {products.Count} products.");
            store.FetchPurchases();
            foreach (var button in buttons.ToArray())
                if (button != null)
                    button.UpdateUI();
        }

        void OnProductsFetchedFailed(ProductFetchFailed failure)
        {
            Debug.LogError($"OnProductsFetchedFailed: {failure.FailedFetchProducts?.Count ?? 0} products: {failure.FailureReason}");
        }

        /// <summary>
        /// Buys the product (source: the button that asks, where the reward FX starts). False = the store does not have it
        /// (missing in IAPSettings or the store console, or not fetched yet: offline); the player is told.
        /// </summary>
        public static bool Purchase(string productId, IAPButtonExtent source = null)
        {
            // a button can still be on screen past the offer's last day, or after the product was bought elsewhere
            var declared = GetProduct(productId);
            if (declared != null && (!declared.IsOnSale(DateTime.UtcNow) || declared.IsOwned))
            {
                AdToast.ShowNotice(declared.IsOwned ? BaseText.AlreadyOwned : BaseText.OfferEnded);
                RefreshButtonsSoon();
                return false;
            }

            var manager = Instance;
            var product = manager != null && !string.IsNullOrEmpty(productId) ? manager.store.GetProductById(productId) : null;
            if (product == null)
            {
                Debug.LogError($"[IAP] product '{productId}' is not in the store. Add it in Base > Hub > IAP Config and in the " +
                               "store console; on a device also check the connection.", source);
                AdToast.ShowNotice(BaseText.ItemNotAvailable);
                if (manager != null)
                    manager.Recover();
                return false;
            }

            manager.source = source;
            IAPButtonExtent.RaisePurchaseStarted();
            AnalyticsManager.LogIAP(NameOf(source, productId), productId, IAPStatus.Click, product.metadata?.localizedPriceString, product.metadata?.isoCurrencyCode);
            manager.store.PurchaseProduct(product);
            return true;
        }

        /// <summary>A button of a product is loaded: an order that waited for its rewards is granted now.</summary>
        internal static void Register(IAPButtonExtent button)
        {
            if (!buttons.Contains(button))
                buttons.Add(button);
            if (Instance != null)
                Instance.RetryWaiting();
        }

        internal static void Unregister(IAPButtonExtent button) => buttons.Remove(button);

        // A paid order: granted once, then confirmed. Not confirmed = the store delivers it again on the next launch.
        private void Handle(PendingOrder order)
        {
            var product = ProductOf(order);
            if (product == null)
            {
                Debug.LogError("[IAP] A paid order without a product: left to the store.");
                return;
            }
            string productId = product.definition.id;

            if (!DataManager.IsLoaded || DataManager.UserData == null)
            {
                Wait(order);
                return;
            }

            var user = DataManager.UserData;
            if (user.grantedOrders == null)
                user.grantedOrders = new List<string>();
            var button = ButtonOf(productId);
            var rewards = RewardsOf(productId, button);
            string transactionId = order.Info.TransactionID;

            switch (IapOrders.Decide(transactionId, user.grantedOrders, rewards, Rewards.CanGrant))
            {
                case IapOrderAction.ConfirmOnly:
                    waiting.Remove(order);
                    Debug.Log($"[IAP] {productId}: transaction {transactionId} was granted before --> confirmed only");
                    store.ConfirmPurchase(order);
                    break;
                case IapOrderAction.Wait:
                    Wait(order);
                    Debug.LogWarning($"[IAP] {productId} is paid but has no rewards in IAPSettings (Base > Hub > IAP Config) and no " +
                                     "button of it is loaded --> granted when its button shows");
                    break;
                case IapOrderAction.Reject:
                    waiting.Remove(order);
                    Debug.LogError($"[IAP] {productId}: a reward cannot be granted (item id in no ItemDatas) --> NOT granted, NOT " +
                                   "confirmed; fix the product in Base > Hub > IAP Config, the store delivers the order again");
                    AdToast.ShowNotice(BaseText.PurchaseNotDelivered);
                    break;
                default:
                    waiting.Remove(order);
                    GrantRewards(productId, rewards, button, EndOf(button));
                    // Persist BEFORE confirming: a crash / kill after the confirm would otherwise lose a paid purchase
                    // (the game only saves on pause); the remembered transaction stops a second grant when it is the
                    // confirm that got lost.
                    IapOrders.Remember(user.grantedOrders, transactionId);
                    DataManager.Save(false);
                    store.ConfirmPurchase(order);

                    AdToast.ShowNotice(BaseText.PurchaseThanks);
                    AnalyticsManager.LogIAP(NameOf(button, productId), productId, IAPStatus.Success,
                        product.metadata?.localizedPriceString, product.metadata?.isoCurrencyCode);
                    if (product.metadata != null)
                        AnalyticsManager.LogPurchase(productId, product.metadata.localizedPrice, product.metadata.isoCurrencyCode, transactionId);
                    RaiseSafely(() => OnOrderGranted?.Invoke(productId), productId);
                    break;
            }
        }

        private void Wait(PendingOrder order)
        {
            if (!waiting.Contains(order))
                waiting.Add(order);
            WaitForData();
        }

        private void RetryWaiting()
        {
            foreach (var order in waiting.ToArray())
                Handle(order);
        }

        private void WaitForData()
        {
            if (dataWait == null && !DataManager.IsLoaded)
                dataWait = StartCoroutine(IEWaitForData());
        }

        private IEnumerator IEWaitForData()
        {
            yield return new WaitUntil(() => DataManager.IsLoaded && DataManager.UserData != null);
            dataWait = null;
            RetryWaiting();
            ApplyEntitlements();
        }

        void OnPurchaseConfirmed(Order order)
        {
            string productId = ProductOf(order)?.definition.id;
            if (order is FailedOrder failed)
                Debug.LogError($"[IAP] {productId}: the confirmation failed ({failed.FailureReason}: {failed.Details}); the store delivers the order again");
            else
                Debug.Log($"OnPurchaseConfirmed: {productId}");
        }

        void OnPurchaseFailed(FailedOrder order)
        {
            var product = ProductOf(order);
            string productId = product?.definition.id;
            Debug.Log($"Purchase failed - Product: '{productId}', PurchaseFailureReason: {order.FailureReason}, Failure Details: {order.Details}");
            var status = order.FailureReason == PurchaseFailureReason.UserCancelled ? IAPStatus.Cancelled : IAPStatus.Failed;
            AnalyticsManager.LogIAP(NameOf(ButtonOf(productId), productId), productId, status,
                product?.metadata?.localizedPriceString, product?.metadata?.isoCurrencyCode, order.FailureReason.ToString());
            AdToast.ShowNotice(DebugMode.IsOn ? $"Purchase FAILED: {order.Details}" : AdToast.Text(BaseText.PurchaseFailed));
        }

        void OnPurchasesFetched(Orders orders)
        {
            fetched = orders;
            ApplyEntitlements();
        }

        void OnPurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            Debug.LogError($"OnPurchasesFetchFailed: {failure.Message}");
            EndRestore(BaseText.RestoreFailed);
        }

        // What the store says the player owns: Remove Ads / VIP are switched on again (a reinstall, a new device).
        private void ApplyEntitlements()
        {
            if (fetched == null)
                return;
            if (!DataManager.IsLoaded || DataManager.UserData == null)
            {
                WaitForData();
                return;
            }

            var user = DataManager.UserData;
            string removeAdsId = IAPSettings.GetRemoveAdsProductId(IAPSettings.Instance);
            int owned = 0;
            bool changed = false;
            foreach (var order in fetched.ConfirmedOrders)
            {
                string productId = ProductOf(order)?.definition.id;
                if (string.IsNullOrEmpty(productId))
                    continue;
                foreach (var type in IapOrders.Entitlements(GetProduct(productId), productId == removeAdsId))
                {
                    owned++;
                    if (type == CurrencyType.Ad && !user.isRemovedAds)
                    {
                        user.isRemovedAds = true;
                        changed = true;
                    }
                    else if (type == CurrencyType.VIP && !user.isVIP)
                    {
                        user.isVIP = true;
                        changed = true;
                    }
                }
            }
            fetched = null;
            RefreshButtonsSoon();   // Remove Ads / VIP back: their shop buttons hide

            if (changed)
            {
                Debug.Log("[IAP] Remove Ads / VIP restored from the store's purchases.");
                DataManager.Save(false);
            }
            EndRestore(owned > 0 ? BaseText.PurchasesRestored : BaseText.NothingToRestore);
        }

        private void EndRestore(BaseText notice)
        {
            if (!isRestoring)
                return;
            isRestoring = false;
            AdToast.ShowNotice(notice);
        }

        /// <summary>
        /// "Restore purchases" (App Store rule): asks the store for the player's purchases again and switches Remove Ads /
        /// VIP of the Non-Consumable products back on. Currency and items are not granted again.
        /// </summary>
        public static void RestorePurchases()
        {
            var manager = Instance;
            if (manager == null || manager.store == null)
                return;
            manager.isRestoring = true;
            if (Application.platform != RuntimePlatform.IPhonePlayer)
            {
                manager.store.FetchPurchases();
                return;
            }
            manager.store.RestoreTransactions((success, error) => UnityMainThreadDispatcher.Enqueue(() =>
            {
                if (success)
                {
                    manager.store.FetchPurchases();
                    return;
                }
                Debug.LogError("[IAP] RestoreTransactions failed: " + error);
                manager.EndRestore(BaseText.RestoreFailed);
            }));
        }

        /// <summary>The product with this store id: its row of IAPSettings.products, else the pack of the old IAPPackDatas. Null = none.</summary>
        public static IAPProduct GetProduct(string productId)
        {
            if (string.IsNullOrEmpty(productId))
                return null;
            var settings = IAPSettings.Instance;
            if (settings != null && settings.HasProducts)
                return settings.FindProduct(productId);
            var packs = DataManager.Get<IAPPackDatas>();
            return packs == null ? null : IAPProduct.From(packs.list.Find(x => x != null && x.productId == productId));
        }

        /// <summary>The pack with this pack id in the old IAPPackDatas, or null. New code: GetProduct(productId).</summary>
        public static IAPPackData GetPack(string packId)
        {
            var packs = DataManager.Get<IAPPackDatas>();
            return packs != null && !string.IsNullOrEmpty(packId) ? packs.Find(packId) : null;
        }

        public static void OnPurchaseSuccess(IAPButtonExtent product, Transform startParticlePosition = null)
        {
            TryGrant(product, startParticlePosition);
        }

        /// <summary>
        /// Grants every reward of the product (its rewards in IAPSettings, else the button's own list) into UserData,
        /// outside a store order (a test button, a gift). False = nothing could be granted (no product, data not loaded).
        /// </summary>
        public static bool TryGrant(IAPButtonExtent product, Transform startParticlePosition = null)
        {
            if (product == null || !DataManager.IsLoaded || DataManager.UserData == null)
            {
                Debug.LogError($"[IAP] TryGrant {(product != null ? product.productId : "null")}: data not ready --> NOT granted");
                return false;
            }
            var rewards = RewardsOf(product);
            if (rewards.Count == 0)
            {
                Debug.LogError($"[IAP] TryGrant {product.productId}: no rewards (Base > Hub > IAP Config: give this product rewards) --> NOT granted");
                return false;
            }

            GrantRewards(product.productId, rewards, product, startParticlePosition ? startParticlePosition : product.transform);
            return true;
        }

        // button: the loaded button of the product, or null (an order delivered again at launch): no fly FX then.
        private static void GrantRewards(string productId, List<Reward> rewards, IAPButtonExtent button, Transform end)
        {
            Transform from = button != null ? button.transform : null;
            foreach (var reward in rewards)
            {
                switch (reward.type)
                {
                    case CurrencyType.Ad:
                        DataManager.UserData.isRemovedAds = true;
                        break;
                    case CurrencyType.VIP:
                        DataManager.UserData.isVIP = true;
                        break;
                    case CurrencyType.Soft:
                    case CurrencyType.Hard:
                        if (!CurrencyManager.GrantFromPurchase(reward.amount, reward.type, productId, from, end))
                            Debug.LogError($"[IAP] {productId}: {reward.type} {reward.amount} NOT granted");
                        break;
                    case CurrencyType.Booster:
                    case CurrencyType.Item:
                        if (string.IsNullOrEmpty(reward.id))
                            RaiseGrantReward(productId, button, reward);   // a button's own list has no ids: the game knows
                        else
                            Rewards.Grant(reward, productId, end);
                        break;
                    default:
                        RaiseGrantReward(productId, button, reward);
                        break;
                }
            }
            RefreshButtonsSoon();   // a Non-Consumable just bought hides its buttons, and those of its sale / full-price row
        }

        /// <summary>The product's rewards (IAPSettings), else the button's own list (ids empty; empty by default: nothing is granted).</summary>
        internal static List<Reward> RewardsOf(IAPButtonExtent product) => RewardsOf(product.productId, product);

        // Without a row and without a button the Remove Ads product still removes the ads.
        private static List<Reward> RewardsOf(string productId, IAPButtonExtent button)
        {
            var pack = GetProduct(productId);
            if (pack != null && pack.Rewards != null && pack.Rewards.Count > 0)
                return pack.Rewards;
            var rewards = new List<Reward>();
            if (button != null && button.rewards != null)
                foreach (var i in button.rewards)
                    if (i != null)
                        rewards.Add(new Reward { type = i.type, amount = i.value });
            if (rewards.Count == 0 && productId == IAPSettings.GetRemoveAdsProductId(IAPSettings.Instance))
                rewards.Add(new Reward { type = CurrencyType.Ad, amount = 1 });
            return rewards;
        }

        private static void RaiseGrantReward(string productId, IAPButtonExtent button, Reward reward)
        {
            if (OnGrantProductReward == null && (OnGrantReward == null || button == null))
            {
                Debug.LogWarning($"[IAP] {productId}: reward {reward.type} {reward.id} {reward.amount} has no handler (IAPManager.OnGrantProductReward)");
                return;
            }
            RaiseSafely(() =>
            {
                OnGrantProductReward?.Invoke(productId, reward);
                if (button != null)
                    OnGrantReward?.Invoke(button, new IAPButtonExtent.IAPReward { type = reward.type, value = reward.amount });
            }, productId);
        }

        // A handler of the game that throws must not stop the grant, the save and the confirm of a paid order.
        private static void RaiseSafely(Action raise, string productId)
        {
            try
            {
                raise();
            }
            catch (Exception e)
            {
                Debug.LogError($"[IAP] {productId}: a handler of the game threw (the order goes on)");
                Debug.LogException(e);
            }
        }

        // The button the player pressed, else any loaded button of the product, else null.
        private IAPButtonExtent ButtonOf(string productId)
        {
            if (source != null && source.productId == productId)
                return source;
            return buttons.FirstOrDefault(x => x != null && x.productId == productId);
        }

        private static Transform EndOf(IAPButtonExtent button)
        {
            if (button == null)
                return null;
            return button.startParticlePosition ? button.startParticlePosition : button.transform;
        }

        private static string NameOf(IAPButtonExtent button, string productId) => button != null ? button.name : productId;

        private static Product ProductOf(Order order) => order?.CartOrdered?.Items()?.FirstOrDefault()?.Product;
    }
}
#endif
