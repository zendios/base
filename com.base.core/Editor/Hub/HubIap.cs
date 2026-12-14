using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
#if USE_IN_APP_PURCHASE
using UnityEngine.Purchasing;
#endif

namespace Base.Setup
{
    /// <summary>
    /// IAP Config: the game's IAPSettings in one place. Where the file is, one row per product (name, store id, type,
    /// USD price, rewards; a row opens to badge, icon, offer; the row whose id ends with "remove.ads" is the product
    /// of the Remove ADs buttons), Import (collects the products
    /// of an old IAPProductCatalog.json, the old IAPPackDatas and the purchase buttons), checks against the game's
    /// buttons with a fix each, and the Google Play CSV.
    /// </summary>
    internal class HubIap : IHubTab
    {
        public string Title => "IAP Config";

        private const string CsvPath = "Documents/Store/google_play_iap.csv";
        private const string OldCatalogResource = "IAPProductCatalog";

        // An open row shows the other fields of IAPProduct (a new field appears here without touching this tab), and the
        // exact USD price: the row's dropdown only has the store price points
        private static readonly string[] RowFields = { "name", "productId", "productType" };
        private static readonly List<string> DetailFields = typeof(IAPProduct).GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Select(f => f.Name).Where(n => !RowFields.Contains(n)).ToList();

        private IAPSettings settings;
        private SerializedObject so;
        private TextAsset oldCatalog;
        private List<IAPPackDatas> oldPacks = new List<IAPPackDatas>();
        private List<SetupIssue> issues = new List<SetupIssue>();
        private readonly HashSet<int> open = new HashSet<int>();
        private Vector2 scroll;

        public void OnEnable()
        {
            settings = Resources.Load<IAPSettings>(IAPSettings.ResourcePath);
            so = settings != null ? new SerializedObject(settings) : null;
            oldCatalog = Resources.Load<TextAsset>(OldCatalogResource);
            oldPacks = FindOldPacks();
            Recheck();
        }

        private static List<IAPPackDatas> FindOldPacks()
        {
            return AssetDatabase.FindAssets("t:IAPPackDatas").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.StartsWith("Assets/")).Select(AssetDatabase.LoadAssetAtPath<IAPPackDatas>).Where(x => x != null).ToList();
        }

        private void Recheck()
        {
            so?.Update();
            issues = settings != null ? Check(settings).ToList() : new List<SetupIssue>();
        }

        public void OnGUI()
        {
            if (settings == null)
            {
                EditorGUILayout.HelpBox("No IAPSettings in Assets/Resources: the game sells only the products of its old IAPProductCatalog.json " +
                                        $"and Remove Ads as {IAPSettings.GetRemoveAdsProductId(null)}.", MessageType.Warning);
                if (GUILayout.Button("Create Assets/Resources/IAPSettings", GUILayout.Width(260)))
                {
                    SetupUtil.CreateResource<IAPSettings>(IAPSettings.ResourcePath);
                    OnEnable();
                }
                return;
            }

            BaseHub.FileRow("IAPSettings", settings);
            DrawSources();

            so.Update();
            scroll = EditorGUILayout.BeginScrollView(scroll);

            var products = so.FindProperty("products");
            BaseHub.Header($"Products ({products.arraySize})");
            DrawProducts(products);

            if (so.ApplyModifiedProperties())
                Recheck();

            GUILayout.Space(4);
            BaseHub.Issues(issues, Recheck);
            EditorGUILayout.EndScrollView();

            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(!settings.HasProducts))
                if (GUILayout.Button(new GUIContent("Export Google Play CSV", $"Writes {CsvPath} (Play Console > Products > Import)"), GUILayout.Width(200)))
                    ExportCsv();
            EditorGUILayout.EndHorizontal();
        }

        // ---- where products can come from: the old files and the game's purchase buttons ----

        private void DrawSources()
        {
            if (oldCatalog != null)
                BaseHub.FileRow("Old catalog", oldCatalog);
            foreach (var packs in oldPacks)
                BaseHub.FileRow("Old packs", packs);

            var buttons = IapButtonScan.Buttons;
            EditorGUILayout.BeginHorizontal(BaseHub.ActionRow);
            if (GUILayout.Button(new GUIContent("Get Data From Buttons", "Buttons -> IAPSettings. Adds the product of every purchase button (IAPButtonExtent, Unity's " +
                                                                         "codeless button, any component with a productId) and takes the rewards an IAPButtonExtent holds. " +
                                                                         "Asks before it replaces rewards that are already here."), BaseHub.ActionButton))
            {
                GetFromButtons();
                Recheck();
                GUIUtility.ExitGUI();
            }
            using (new EditorGUI.DisabledScope(!settings.HasProducts))
                if (GUILayout.Button(new GUIContent("Set Data To Buttons", "IAPSettings -> buttons. Writes each product's rewards into the own list of every " +
                                                                           "IAPButtonExtent with the same Product ID (prefabs, open scenes, Build Settings scenes)."), BaseHub.ActionButton))
                {
                    int changed = IapButtonScan.SetButtons(settings);
                    IapButtonScan.ScanAll();
                    Recheck();
                    Debug.Log($"[Base Hub] IAP Config: Set Data To Buttons changed {changed} purchase button(s).");
                    EditorUtility.DisplayDialog("Base Hub", $"{changed} purchase button(s) now hold the rewards of IAPSettings.", "OK");
                    GUIUtility.ExitGUI();
                }
            if ((oldCatalog != null || oldPacks.Count > 0) && GUILayout.Button(new GUIContent("Import into IAPSettings", "Collects the products of the old catalog, the old packs and the purchase buttons " +
                                                                           "(prefabs and Build Settings scenes). Only fills what is missing; never changes a prefab or a scene."), BaseHub.ActionButton))
            {
                Import(settings, CatalogProducts(), oldPacks, IapButtonScan.ScanAll());
                Recheck();
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(new GUIContent("Scan buttons", "Reads the purchase buttons again, with the scenes of the Build Settings"), BaseHub.ActionButton))
            {
                IapButtonScan.ScanAll();
                Recheck();
                GUIUtility.ExitGUI();
            }
            if (oldCatalog != null && settings.HasProducts && GUILayout.Button(new GUIContent("Delete old catalog", "The products are in IAPSettings: Base no longer reads IAPProductCatalog.json"), BaseHub.ActionButton))
            {
                DeleteOldCatalog();
                GUIUtility.ExitGUI();
            }
            GUILayout.Label($"{buttons.Count} purchase button(s) in prefabs and {(IapButtonScan.HasBuildScenes ? "Build Settings" : "open")} scenes. " +
                            (settings.HasProducts ? "The old files are no longer read." : "No product yet: the game runs on the old files."), BaseHub.Note);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        private void GetFromButtons()
        {
            var buttons = IapButtonScan.ScanAll();
            var differing = Differing(settings, buttons);
            bool replace = differing.Count > 0 && EditorUtility.DisplayDialog("Base Hub",
                $"{differing.Count} product(s) already have rewards here that differ from their button's:\n\n{string.Join("\n", differing)}\n\n" +
                "Replace them with the button's rewards?", "Replace", "Keep IAPSettings");
            int added = GetFromButtons(settings, buttons, IapButtonScan.OtherProductIds, replace);
            EditorUtility.DisplayDialog("Base Hub", $"{added} product(s) added from {buttons.Count} purchase button(s) and " +
                                                    $"{IapButtonScan.OtherProductIds.Count} other product id(s)." +
                                                    (replace ? $" Rewards of {differing.Count} product(s) replaced." : ""), "OK");
        }

        /// <summary>"name: here X, button Y" for each product whose rewards differ from the one list its buttons hold.</summary>
        internal static List<string> Differing(IAPSettings settings, List<IapButtonUse> buttons)
        {
            settings.LinkSales();
            var result = new List<string>();
            foreach (var group in buttons.GroupBy(x => x.productId))
            {
                var product = settings.FindProduct(group.Key);
                var variants = Variants(group);
                if (product != null && product.fullPrice == null && product.rewards.Count > 0 && variants.Count == 1
                    && ButtonKey(variants[0].rewards) != ButtonKey(product.rewards))
                    result.Add($"{product.name}: here {product.Describe()}, button {Describe(variants[0].rewards)}");
            }
            return result;
        }

        /// <summary>
        /// Buttons -> IAPSettings: adds a product for every product id of a button (otherIds: components that are not an
        /// IAPButtonExtent, which only give the id), fills empty rewards from the button and, with replace, also the
        /// rewards that differ. Sale rows and products whose buttons disagree are left alone. Returns the products added.
        /// </summary>
        internal static int GetFromButtons(IAPSettings settings, List<IapButtonUse> buttons, List<string> otherIds, bool replace)
        {
            Undo.RecordObject(settings, "Get IAP data from buttons");
            settings.LinkSales();
            int added = 0;
            foreach (string id in otherIds.Where(x => !string.IsNullOrWhiteSpace(x)))
                FindOrAdd(settings, id.Trim(), ref added, out _);
            foreach (var group in buttons.GroupBy(x => x.productId))
            {
                var product = FindOrAdd(settings, group.Key, ref added, out _);
                var variants = Variants(group);
                if (variants.Count != 1 || !string.IsNullOrWhiteSpace(product.saleOf))
                    continue;
                if (product.rewards.Count == 0 || (replace && ButtonKey(variants[0].rewards) != ButtonKey(product.rewards)))
                {
                    // a button's list has no item id and no icon: a reward that keeps its place and type keeps them
                    var old = product.rewards;
                    product.rewards = Copy(variants[0].rewards);
                    for (int i = 0; i < product.rewards.Count && i < old.Count; i++)
                        if (old[i] != null && old[i].type == product.rewards[i].type)
                        {
                            product.rewards[i].id = old[i].id;
                            product.rewards[i].icon = old[i].icon;
                        }
                }
            }
            settings.LinkSales();
            Save(settings);
            return added;
        }

        private void DeleteOldCatalog()
        {
            string path = AssetDatabase.GetAssetPath(oldCatalog);
            string codeless = IapButtonScan.CodelessCount > 0
                ? $"\n\n{IapButtonScan.CodelessCount} Unity codeless IAP component(s) in the game still read this file: remove them first if they are in use."
                : "";
            if (!EditorUtility.DisplayDialog("Base Hub", $"Delete {path}? The products are in IAPSettings and Base no longer reads this file.{codeless}", "Delete", "Cancel"))
                return;
            AssetDatabase.DeleteAsset(path);
            oldCatalog = null;
            Recheck();
        }

        /// <summary>The products of the old IAPProductCatalog.json (store id, type, USD price, title); none without one.</summary>
        internal static List<IAPProduct> CatalogProducts()
        {
            var result = new List<IAPProduct>();
#if USE_IN_APP_PURCHASE
            var catalog = ProductCatalog.LoadDefaultCatalog();
            if (catalog?.allProducts != null)
                foreach (var item in catalog.allProducts.Where(x => x != null && !string.IsNullOrEmpty(x.id)))
                    result.Add(new IAPProduct
                    {
                        name = item.defaultDescription.Title, productId = item.id,
                        productType = (IAPProductType)(int)item.type, priceUsd = (float)item.googlePrice.value,
                    });
#endif
            return result;
        }

        /// <summary>
        /// Collects the game's products into IAPSettings.products from the old catalog (id, type, price, title), the old
        /// packs (rewards, badge, icon) and the purchase buttons (id, their own rewards). Adds what is missing and fills
        /// what is empty; nothing that is already set changes. Buttons that disagree on the rewards of a product are left
        /// to the checks. Returns how many products were added.
        /// </summary>
        internal static int Import(IAPSettings settings, List<IAPProduct> catalog, List<IAPPackDatas> oldPacks, List<IapButtonUse> buttons)
        {
            Undo.RecordObject(settings, "Import IAP products");
            int added = 0;

            foreach (var item in catalog)
            {
                var product = FindOrAdd(settings, item.productId, ref added, out bool isNew);
                if (isNew)
                    product.productType = item.productType;
                if (string.IsNullOrEmpty(product.name) || isNew)
                    product.name = item.name;
                if (product.priceUsd <= 0)
                    product.priceUsd = item.priceUsd;
            }

            foreach (var pack in oldPacks.Where(x => x != null && x.list != null).SelectMany(x => x.list).Where(x => x != null && !string.IsNullOrEmpty(x.productId)))
            {
                var product = FindOrAdd(settings, pack.productId, ref added, out bool isNew);
                if (isNew)
                    product.isOffer = pack.isOffer;
                if (!string.IsNullOrEmpty(pack.name) && (isNew || string.IsNullOrEmpty(product.name)))
                    product.name = pack.name;
                if (string.IsNullOrEmpty(product.badge))
                    product.badge = pack.badge;
                if (product.icon == null)
                    product.icon = pack.icon;
                if (product.rewards.Count == 0 && string.IsNullOrWhiteSpace(product.saleOf) && pack.rewards != null)
                    product.rewards = Copy(pack.rewards);
            }

            foreach (var group in buttons.GroupBy(x => x.productId))
            {
                var product = FindOrAdd(settings, group.Key, ref added, out _);
                var variants = Variants(group);
                if (product.rewards.Count == 0 && string.IsNullOrWhiteSpace(product.saleOf) && variants.Count == 1)
                    product.rewards = Copy(variants[0].rewards);
            }

            string removeAdsId = IAPSettings.GetRemoveAdsProductId(settings);
            foreach (var product in settings.products.Where(x => x.productId == removeAdsId))
            {
                product.productType = IAPProductType.NonConsumable;
                if (product.rewards.Count == 0)
                    product.rewards.Add(new Reward { type = CurrencyType.Ad, amount = 1 });
            }

            Save(settings);
            Debug.Log($"[Base Hub] IAP Config: {added} product(s) added, {settings.products.Count} in {AssetDatabase.GetAssetPath(settings)} " +
                      $"(old catalog {catalog.Count}, purchase buttons {buttons.Count}).");
            return added;
        }

        private static IAPProduct FindOrAdd(IAPSettings settings, string productId, ref int added, out bool isNew)
        {
            var product = settings.FindProduct(productId);
            isNew = product == null;
            if (!isNew)
                return product;
            product = new IAPProduct { name = productId.Substring(productId.LastIndexOf('.') + 1), productId = productId };
            settings.products.Add(product);
            added++;
            return product;
        }

        /// <summary>The different reward lists the buttons of one product hold themselves (buttons without rewards left out).</summary>
        private static List<IapButtonUse> Variants(IEnumerable<IapButtonUse> buttons)
        {
            return buttons.Where(x => x.rewards.Count > 0).GroupBy(x => x.RewardsKey).Select(g => g.First()).ToList();
        }

        internal static string RewardsKey(List<Reward> rewards)
        {
            return rewards == null ? "" : string.Join("|", rewards.Where(x => x != null).Select(x => $"{(int)x.type}:{x.id}:{x.amount}"));
        }

        /// <summary>What a button can hold of the rewards: type and amount (its list has no item id).</summary>
        internal static string ButtonKey(List<Reward> rewards)
        {
            return rewards == null ? "" : string.Join("|", rewards.Where(x => x != null).Select(x => $"{(int)x.type}:{x.amount}"));
        }

        private static List<Reward> Copy(List<Reward> rewards)
        {
            return rewards.Where(x => x != null).Select(x => new Reward { type = x.type, id = x.id, amount = x.amount, icon = x.icon }).ToList();
        }

        private static string Describe(List<Reward> rewards) => string.Join(", ", rewards.Select(Rewards.Describe));

        private static void Save(IAPSettings settings)
        {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);   // only this file: SaveAssets would also write other dirty assets
        }

        // ---- products ----

        private void DrawProducts(SerializedProperty products)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Space(18);
            GUILayout.Label("Name", BaseHub.Note, GUILayout.Width(150));
            GUILayout.Label(new GUIContent("Product ID", $"The id in Google Play / App Store. The row whose id ends with \"{IAPSettings.RemoveAdsSuffix}\" is the " +
                                                         $"Remove Ads product: the Remove ADs buttons on banners / MRECs sell it. No such row = they sell {Application.identifier}.{IAPSettings.RemoveAdsSuffix}."),
                BaseHub.Note, GUILayout.MinWidth(160));
            GUILayout.Label("Type", BaseHub.Note, GUILayout.Width(118));
            GUILayout.Label(new GUIContent("USD", "The base price tier: the stores set the local prices from it"), BaseHub.Note, GUILayout.Width(64));
            GUILayout.Label("Rewards", BaseHub.Note, GUILayout.Width(190));
            GUILayout.Space(26);
            EditorGUILayout.EndHorizontal();

            settings.LinkSales();
            int remove = -1;
            for (int i = 0; i < products.arraySize; i++)
            {
                var e = products.GetArrayElementAtIndex(i);
                var product = i < settings.products.Count ? settings.products[i] : null;
                string id = e.FindPropertyRelative("productId").stringValue;
                bool bad = string.IsNullOrWhiteSpace(id) || settings.products.Count(x => x != null && x.productId?.Trim() == id.Trim()) > 1;
                string rewards = product == null || product.Rewards.Count == 0 ? ""
                    : product.fullPrice != null ? $"Sale of {product.fullPrice.name} (-{product.SalePercent}%): {product.Describe()}" : product.Describe();

                EditorGUILayout.BeginHorizontal();
                bool isOpen = GUILayout.Toggle(open.Contains(i), GUIContent.none, EditorStyles.foldout, GUILayout.Width(14));
                if (isOpen) open.Add(i); else open.Remove(i);
                EditorGUILayout.PropertyField(e.FindPropertyRelative("name"), GUIContent.none, GUILayout.Width(150));
                var old = GUI.backgroundColor;
                if (bad) GUI.backgroundColor = BaseHub.Bad;
                EditorGUILayout.PropertyField(e.FindPropertyRelative("productId"), GUIContent.none, GUILayout.MinWidth(160));
                GUI.backgroundColor = old;
                EditorGUILayout.PropertyField(e.FindPropertyRelative("productType"), GUIContent.none, GUILayout.Width(118));
                var price = e.FindPropertyRelative("priceUsd");
                float picked = PricePopup(price.floatValue);
                if (picked != price.floatValue)   // only a choice writes: opening the tab never rounds a price
                    price.floatValue = picked;
                GUILayout.Label(new GUIContent(rewards.Length > 0 ? rewards : "none", rewards.Length > 0 ? rewards : "No rewards here: see the checks below"),
                    rewards.Length > 0 ? BaseHub.Body : BaseHub.Muted, GUILayout.Width(190));
                if (GUILayout.Button(new GUIContent("x", "Remove this product"), EditorStyles.miniButton, GUILayout.Width(22)))
                    remove = i;
                EditorGUILayout.EndHorizontal();

                if (!isOpen)
                    continue;
                EditorGUI.indentLevel += 2;
                foreach (string field in DetailFields)
                {
                    var p = e.FindPropertyRelative(field);
                    if (p != null)
                        EditorGUILayout.PropertyField(p, true);
                }
                EditorGUI.indentLevel -= 2;
                GUILayout.Space(4);
            }

            if (remove >= 0)
            {
                products.DeleteArrayElementAtIndex(remove);
                open.Clear();
            }

            EditorGUILayout.BeginHorizontal(BaseHub.ActionRow);
            if (GUILayout.Button(new GUIContent("Add product", "A new row: fill the name, the store product id, the type, the USD price and the rewards"), BaseHub.ActionButton))
            {
                int i = products.arraySize;
                products.arraySize = i + 1;
                var e = products.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("name").stringValue = "New product";
                e.FindPropertyRelative("productId").stringValue = $"{Application.identifier}.product_{i + 1}";
                e.FindPropertyRelative("productType").intValue = (int)IAPProductType.Consumable;
                e.FindPropertyRelative("priceUsd").floatValue = 0.99f;
                e.FindPropertyRelative("rewards").arraySize = 0;
                e.FindPropertyRelative("badge").stringValue = "";
                e.FindPropertyRelative("icon").objectReferenceValue = null;
                e.FindPropertyRelative("isOffer").boolValue = false;
                // the new element is a copy of the last row: a sale or a limited offer would be copied too
                e.FindPropertyRelative("saleOf").stringValue = "";
                e.FindPropertyRelative("startDate").stringValue = "";
                e.FindPropertyRelative("endDate").stringValue = "";
                open.Add(i);
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        // The App Store / Google Play price points a casual game uses (x.99, and the x.49 of half-price sales).
        // Another price: the exact field of the open row (Price Usd).
        private static readonly float[] PriceTiers =
        {
            0.49f, 0.99f, 1.49f, 1.99f, 2.49f, 2.99f, 3.49f, 3.99f, 4.49f, 4.99f, 5.99f, 6.99f, 7.49f, 7.99f, 8.99f, 9.99f,
            12.99f, 14.99f, 19.99f, 24.99f, 29.99f, 39.99f, 49.99f, 59.99f, 79.99f, 99.99f, 149.99f, 199.99f,
        };
        private static readonly string[] PriceLabels = PriceTiers.Select(Price).ToArray();

        private static string Price(float usd) => usd.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>The USD price as a dropdown of the store price points; a price that is not one of them stays, listed first.</summary>
        private static float PricePopup(float usd)
        {
            int index = System.Array.FindIndex(PriceTiers, t => Mathf.Abs(t - usd) < 0.005f);
            if (index >= 0)
            {
                int next = EditorGUILayout.Popup(index, PriceLabels, GUILayout.Width(64));
                return next == index ? usd : PriceTiers[next];
            }
            var labels = new[] { usd > 0 ? Price(usd) : "-" }.Concat(PriceLabels).ToArray();
            int picked = EditorGUILayout.Popup(0, labels, GUILayout.Width(64));
            return picked == 0 ? usd : PriceTiers[picked - 1];
        }

        // ---- checks ----

        /// <summary>What is wrong or missing in the game's IAP settings, against its purchase buttons and old catalog (also shown by Base > Hub > Setup).</summary>
        internal static IEnumerable<SetupIssue> Check(IAPSettings settings)
        {
            var buttons = IapButtonScan.Buttons;
            foreach (string where in IapButtonScan.CodelessOnButtons.Distinct())
                yield return new SetupIssue
                {
                    type = MessageType.Error,
                    title = "Two purchase components on one button",
                    message = $"{where} has Unity's codeless IAP button next to IAPButtonExtent: one click starts two purchase " +
                              "flows. Remove the Unity component from the button (Base does not change the game's prefabs).",
                };
            foreach (var issue in Check(settings, buttons, CatalogProducts()))
                yield return issue;
        }

        /// <summary>Same with the buttons and the old catalog given. A fix changes IAPSettings only, never a prefab or a scene.</summary>
        internal static IEnumerable<SetupIssue> Check(IAPSettings settings, List<IapButtonUse> buttons, List<IAPProduct> catalog)
        {
#if !USE_IN_APP_PURCHASE
            yield return new SetupIssue { type = MessageType.Info, message = "Unity IAP is not installed: purchase buttons do nothing and the Remove ADs buttons hide themselves (Base > Hub > Setup installs it)." };
#endif
            string removeAdsId = IAPSettings.GetRemoveAdsProductId(settings);
            if (!removeAdsId.EndsWith(IAPSettings.RemoveAdsSuffix))
                yield return new SetupIssue { type = MessageType.Error, message = $"Remove Ads product id \"{removeAdsId}\" (IAPSettings.removeAdsProductId, old games) must end with \"{IAPSettings.RemoveAdsSuffix}\": list the product in the table instead." };
            if (!settings.HasProducts)
            {
                yield return new SetupIssue { type = MessageType.Info, message = $"No product here: the store gets the old IAPProductCatalog.json (if any) and {removeAdsId}. Add products, or press Import " +
                                                                                 $"({catalog.Count} product(s) in the old catalog, {buttons.Count} purchase button(s))." };
                yield break;
            }

            settings.LinkSales();
            var products = settings.products.Where(x => x != null).ToList();
            foreach (var issue in CheckSales(settings, products))
                yield return issue;
            int empty = products.Count(x => string.IsNullOrWhiteSpace(x.productId));
            if (empty > 0)
                yield return new SetupIssue { type = MessageType.Error, message = $"{empty} product(s) without a Product ID: the store never gets them." };
            foreach (var g in products.Where(x => !string.IsNullOrWhiteSpace(x.productId)).GroupBy(x => x.productId.Trim()).Where(g => g.Count() > 1))
                yield return new SetupIssue { type = MessageType.Error, message = $"Product ID {g.Key} is used by {g.Count()} rows: only the first one counts." };
            var free = products.Where(x => x.priceUsd <= 0).Select(x => x.name).ToList();
            if (free.Count > 0)
                yield return new SetupIssue { type = MessageType.Warning, message = $"No USD price: {string.Join(", ", free)}. The button shows no price until the store answers, and the CSV gets 0." };
            var removeAdsRows = products.Where(x => x.productId != null && x.productId.Trim().EndsWith(IAPSettings.RemoveAdsSuffix)).ToList();
            if (removeAdsRows.Count > 1)
                yield return new SetupIssue { type = MessageType.Error, message = $"{removeAdsRows.Count} rows end with \"{IAPSettings.RemoveAdsSuffix}\" ({string.Join(", ", removeAdsRows.Select(x => x.productId))}): " +
                                                                                 $"the Remove ADs buttons sell the first one, {removeAdsId}." };
            var removeAds = removeAdsRows.FirstOrDefault();
            if (removeAds != null && removeAds.productType != IAPProductType.NonConsumable)
                yield return new SetupIssue
                {
                    type = MessageType.Error, message = $"{removeAdsId} (Remove Ads) must be Non-Consumable: it is bought once and restored.",
                    fixLabel = "Fix", fix = () => Change(settings, () => removeAds.productType = IAPProductType.NonConsumable),
                };
            if (removeAds != null && removeAds.rewards.Count > 0 && removeAds.rewards.All(x => x.type != CurrencyType.Ad))
                yield return new SetupIssue
                {
                    type = MessageType.Error, message = $"{removeAdsId} (Remove Ads) grants {removeAds.Describe()} but not Remove Ads: a purchase leaves the ads on.",
                    fixLabel = "Fix", fix = () => Change(settings, () => removeAds.rewards.Insert(0, new Reward { type = CurrencyType.Ad, amount = 1 })),
                };

            // IAPSettings against the purchase buttons: a product's rewards live here, the buttons only name the product.
            var unsold = new List<IAPProduct>();
            var stale = new List<string>();   // buttons whose own list shows other rewards than the product grants
            foreach (var product in products.Where(x => !string.IsNullOrWhiteSpace(x.productId)).GroupBy(x => x.productId).Select(g => g.First()))
            {
                var uses = buttons.Where(x => x.productId == product.productId).ToList();
                bool isRemoveAds = product.productId == removeAdsId;
                string key = ButtonKey(product.Rewards);
                foreach (var variant in Variants(uses).Where(x => ButtonKey(x.rewards) != key && product.fullPrice == null))
                {
                    var from = variant;
                    if (product.Rewards.Count > 0)
                    {
                        stale.Add($"{product.name}: grants {product.Describe()}, button {from.objectName} ({from.path}) shows {Describe(from.rewards)}");
                        continue;
                    }
                    yield return new SetupIssue
                    {
                        type = MessageType.Warning,
                        title = $"{product.name} has no rewards here; button {from.objectName} holds {Describe(from.rewards)}",
                        message = $"{product.name}: no rewards in IAPSettings, so a purchase grants what button {from.objectName} ({from.path}) holds: " +
                                  $"{Describe(from.rewards)}. Get copies them here, so IAPSettings is the one place to edit.",
                        fixLabel = "Get",
                        fix = () => SetRewards(settings, product, from.rewards),
                    };
                }
                if (product.Rewards.Count == 0 && Variants(uses).Count == 0 && !isRemoveAds)
                    yield return new SetupIssue { type = MessageType.Error, message = $"{product.name}: no rewards here or on a button: a purchase of {product.productId} grants nothing and is never confirmed." };
                if (uses.Count == 0 && !isRemoveAds)
                    unsold.Add(product);
            }
            if (stale.Count > 0)
                yield return new SetupIssue
                {
                    type = MessageType.Warning,
                    title = $"{stale.Count} button list(s) show other rewards than IAPSettings grants",
                    message = "A purchase grants what IAPSettings says; these buttons still hold an older list in their Inspector:\n" +
                              $"{string.Join("\n", stale)}\nSet Data To Buttons writes the rewards of IAPSettings into them.",
                    fixLabel = "Set",
                    fix = () => IapButtonScan.SetButtons(settings),
                };
            // one row for all of them: a game that sells from code (a shop list) has no button for any product
            if (unsold.Count > 0)
                yield return new SetupIssue
                {
                    type = MessageType.Info,
                    title = $"{unsold.Count} product(s) have no purchase button",
                    message = $"No purchase button sells: {string.Join(", ", unsold.Select(x => x.name))}. Fine when the game sells them from code; " +
                              (IapButtonScan.HasBuildScenes ? "otherwise add an IAPButtonExtent." : "otherwise press Scan buttons (reads the Build Settings scenes too)."),
                };

            foreach (var group in buttons.Where(x => x.productId != removeAdsId && settings.FindProduct(x.productId) == null).GroupBy(x => x.productId))
            {
                var uses = group.ToList();
                yield return new SetupIssue
                {
                    type = MessageType.Error,
                    message = $"{uses[0].objectName} ({uses[0].path}) sells {group.Key}, which is not in IAPSettings: the store does not get it and the button does nothing.",
                    fixLabel = "Add",
                    fix = () => Import(settings, new List<IAPProduct>(), new List<IAPPackDatas>(), uses),
                };
            }

            yield return new SetupIssue { type = MessageType.Info, title = $"{settings.StoreProducts().Count} product(s) go to the store",
                message = $"The store gets: {string.Join(", ", settings.StoreProducts().Select(x => x.id))}. Each must exist in Google Play / App Store with the same id and type." };
        }

        /// <summary>Sale rows (saleOf), limited-offer dates, and the rows that still copy the rewards of a pricier row.</summary>
        private static IEnumerable<SetupIssue> CheckSales(IAPSettings settings, List<IAPProduct> products)
        {
            foreach (var product in products.Where(x => !string.IsNullOrWhiteSpace(x.saleOf)))
            {
                if (product.fullPrice == null)
                    yield return new SetupIssue { type = MessageType.Error, message = $"{product.name}: Sale Of \"{product.saleOf}\" is not a full-price product here " +
                                                                                     "(no row with that id, the row itself, or another sale): it grants its own rewards." };
                else if (product.productType != product.fullPrice.productType)
                    yield return new SetupIssue
                    {
                        type = MessageType.Error,
                        message = $"{product.name} is {product.productType}, its full price {product.fullPrice.name} is " +
                                  $"{product.fullPrice.productType}: a sale must be the same type, or its purchase is not " +
                                  "restored / hidden like the full-price one.",
                        fixLabel = $"Make {product.fullPrice.productType}",
                        fix = () => Change(settings, () => product.productType = product.fullPrice.productType),
                    };
                else if (product.priceUsd >= product.fullPrice.priceUsd)
                    yield return new SetupIssue { type = MessageType.Warning, message = $"{product.name}: the sale costs {product.priceUsd:0.00} USD, not less than {product.fullPrice.name} ({product.fullPrice.priceUsd:0.00})." };
            }
            foreach (var product in products)
            {
                bool badStart = !string.IsNullOrWhiteSpace(product.startDate) && !IAPProduct.TryDate(product.startDate, out _);
                bool badEnd = !string.IsNullOrWhiteSpace(product.endDate) && !IAPProduct.TryDate(product.endDate, out _);
                if (badStart || badEnd)
                    yield return new SetupIssue { type = MessageType.Error, message = $"{product.name}: {(badStart ? "Start" : "End")} Date is not yyyy-MM-dd: it is ignored and the product is always sold." };
                else if (IAPProduct.TryDate(product.startDate, out var start) && IAPProduct.TryDate(product.endDate, out var end) && end < start)
                    yield return new SetupIssue { type = MessageType.Error, message = $"{product.name}: End Date {product.endDate} is before Start Date {product.startDate}: it is never sold." };
            }

            // learned from the shop discounts of restored games: a sale names its full-price product instead of copying its rewards.
            // The full price is the most expensive row with the same rewards: with 2.99, 1.99 and 0.99 rows both cheaper ones
            // link to 2.99 (a sale of a sale is not linked and would grant nothing)
            var copies = products.Where(x => string.IsNullOrWhiteSpace(x.saleOf) && x.rewards.Count > 0)
                .Select(x => (sale: x, full: products.Where(f => f != x && string.IsNullOrWhiteSpace(f.saleOf) && f.priceUsd > x.priceUsd
                                                                  && !string.IsNullOrWhiteSpace(f.productId) && RewardsKey(f.rewards) == RewardsKey(x.rewards))
                                                     .OrderByDescending(f => f.priceUsd).FirstOrDefault()))
                .Where(x => x.full != null).ToList();
            if (copies.Count > 0)
                yield return new SetupIssue
                {
                    type = MessageType.Warning,
                    title = $"{copies.Count} sale row(s) copy the rewards of a full-price row",
                    message = $"{string.Join(", ", copies.Select(x => $"{x.sale.name} = {x.full.name}"))}. Link sets their Sale Of and empties their own " +
                              "list, so the rewards are edited in one place (what a purchase grants stays the same).",
                    fixLabel = "Link",
                    fix = () => Change(settings, () =>
                    {
                        foreach (var (sale, full) in copies)
                        {
                            sale.saleOf = full.productId.Trim();
                            sale.rewards = new List<Reward>();
                        }
                        settings.LinkSales();
                    }),
                };
        }

        private static void SetRewards(IAPSettings settings, IAPProduct product, List<Reward> rewards)
        {
            Change(settings, () => product.rewards = Copy(rewards));
        }

        private static void Change(IAPSettings settings, System.Action change)
        {
            Undo.RecordObject(settings, "IAP product");
            change();
            Save(settings);
        }

        // ---- Google Play CSV ----

        private void ExportCsv()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CsvPath));
            File.WriteAllText(CsvPath, Csv(settings));
            Debug.Log($"[Base Hub] IAP Config: {settings.products.Count} product(s) written to {CsvPath} (Play Console > Products > Import).");
            EditorUtility.RevealInFinder(CsvPath);
        }

        /// <summary>The Play Console import file: one managed product per row, title = name, description = what the rewards grant.</summary>
        internal static string Csv(IAPSettings settings)
        {
            var csv = new StringBuilder();
            csv.AppendLine("Product ID,Published State,Purchase Type,Auto Translate,Locale; Title; Description,Auto Fill Prices,Price");
            settings.LinkSales();
            foreach (var product in settings.products.Where(x => x != null && !string.IsNullOrWhiteSpace(x.productId) && x.productType != IAPProductType.Subscription))
            {
                long micros = (long)System.Math.Round((decimal)product.priceUsd * 1000000m);
                csv.AppendLine($"{product.productId.Trim()},published,managed_by_android,false,\"en-US; {product.name}; {product.Describe()}\",true,{micros.ToString(CultureInfo.InvariantCulture)}");
            }
            return csv.ToString();
        }
    }
}
