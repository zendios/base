using System.Collections.Generic;
using System.Linq;
using Base;
using Base.Setup;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class IAPSettingsTests
{
    private IAPSettings settings;

    [SetUp]
    public void SetUp()
    {
        settings = ScriptableObject.CreateInstance<IAPSettings>();
        settings.removeAdsProductId = "com.game.remove.ads";
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(settings);

    private static IAPProduct Product(string productId, IAPProductType type = IAPProductType.Consumable)
    {
        return new IAPProduct { name = productId, productId = productId, productType = type, priceUsd = 0.99f };
    }

    private static Reward Soft(int amount) => new Reward { type = CurrencyType.Soft, amount = amount };

    private static IapButtonUse Button(string productId, params Reward[] rewards)
    {
        return new IapButtonUse { path = "Assets/Shop.prefab", objectName = "Button", productId = productId, rewards = rewards.ToList() };
    }

    private static readonly List<IAPProduct> NoCatalog = new List<IAPProduct>();
    private static readonly List<IAPPackDatas> NoPacks = new List<IAPPackDatas>();
    private static readonly List<IapButtonUse> NoButtons = new List<IapButtonUse>();

    [Test]
    public void NoProducts_TheGameStillRunsOnItsOldCatalog()
    {
        Assert.IsFalse(settings.HasProducts);
    }

    [Test]
    public void StoreProducts_AddRemoveAds_WhenTheListDoesNotHaveIt()
    {
        settings.products.Add(Product("com.game.coins"));

        var store = settings.StoreProducts();

        Assert.AreEqual(new[] { "com.game.coins", "com.game.remove.ads" }, store.Select(x => x.id).ToArray());
        Assert.AreEqual(IAPProductType.NonConsumable, store[1].type);
    }

    [Test]
    public void StoreProducts_KeepTheListedRemoveAds_Once()
    {
        settings.products.Add(Product("com.game.remove.ads", IAPProductType.NonConsumable));
        settings.products.Add(Product("com.game.coins"));

        Assert.AreEqual(2, settings.StoreProducts().Count);
    }

    [Test]
    public void StoreProducts_SkipEmptyAndRepeatedIds()
    {
        settings.products.Add(Product(" com.game.coins "));
        settings.products.Add(Product("com.game.coins", IAPProductType.NonConsumable));
        settings.products.Add(Product(""));

        var store = settings.StoreProducts();

        Assert.AreEqual(2, store.Count);
        Assert.AreEqual(IAPProductType.Consumable, store[0].type);   // the first row counts
    }

    [Test]
    public void FindProduct_ByStoreId()
    {
        var coins = Product("com.game.coins");
        settings.products.Add(coins);

        Assert.AreSame(coins, settings.FindProduct("com.game.coins"));
        Assert.IsNull(settings.FindProduct("com.game.gems"));
        Assert.IsNull(settings.FindProduct(""));
    }

    [Test]
    public void ProductType_HasUnityIapNumbers()
    {
        Assert.AreEqual(0, (int)IAPProductType.Consumable);
        Assert.AreEqual(1, (int)IAPProductType.NonConsumable);
        Assert.AreEqual(2, (int)IAPProductType.Subscription);
    }

    [Test]
    public void Import_TakesIdAndPriceFromTheCatalog_AndRewardsFromTheButton()
    {
        var catalog = new List<IAPProduct> { new IAPProduct { name = "10000", productId = "com.game.pack.001", priceUsd = 0.99f } };
        var buttons = new List<IapButtonUse> { Button("com.game.pack.001", Soft(10000)) };

        int added = HubIap.Import(settings, catalog, NoPacks, buttons);

        Assert.AreEqual(1, added);
        var product = settings.FindProduct("com.game.pack.001");
        Assert.AreEqual("10000", product.name);
        Assert.AreEqual(0.99f, product.priceUsd);
        Assert.AreEqual(10000, product.rewards.Single().amount);
    }

    [Test]
    public void Import_AddsAProductOnlyAButtonSells()
    {
        HubIap.Import(settings, NoCatalog, NoPacks, new List<IapButtonUse> { Button("com.game.gems", Soft(50)) });

        Assert.AreEqual(50, settings.FindProduct("com.game.gems").rewards.Single().amount);
    }

    [Test]
    public void Import_NeverChangesWhatIsAlreadySet()
    {
        var coins = Product("com.game.coins");
        coins.name = "Coins";
        coins.priceUsd = 4.99f;
        coins.rewards.Add(Soft(500));
        settings.products.Add(coins);
        var catalog = new List<IAPProduct> { new IAPProduct { name = "Old title", productId = "com.game.coins", priceUsd = 0.99f } };

        int added = HubIap.Import(settings, catalog, NoPacks, new List<IapButtonUse> { Button("com.game.coins", Soft(9)) });

        Assert.AreEqual(0, added);
        Assert.AreEqual("Coins", coins.name);
        Assert.AreEqual(4.99f, coins.priceUsd);
        Assert.AreEqual(500, coins.rewards.Single().amount);
    }

    [Test]
    public void Import_LeavesTheRewardsEmpty_WhenButtonsDisagree()
    {
        var buttons = new List<IapButtonUse> { Button("com.game.coins", Soft(5000)), Button("com.game.coins", Soft(24000)) };

        HubIap.Import(settings, NoCatalog, NoPacks, buttons);

        Assert.AreEqual(0, settings.FindProduct("com.game.coins").rewards.Count);
        var takes = HubIap.Check(settings, buttons, NoCatalog).Where(x => x.fixLabel == "Get").ToList();
        Assert.AreEqual(2, takes.Count);   // one choice per button
        takes[1].fix();
        Assert.AreEqual(24000, settings.FindProduct("com.game.coins").rewards.Single().amount);
    }

    [Test]
    public void Check_WarnsAboutAButtonThatShowsOtherRewards_AndNeverOffersToOverwriteIAPSettings()
    {
        var coins = Product("com.game.coins");
        coins.rewards.Add(Soft(24000));
        settings.products.Add(coins);
        var buttons = new List<IapButtonUse> { Button("com.game.coins", Soft(5000), new Reward { type = CurrencyType.Ad, amount = 1 }) };

        var issue = HubIap.Check(settings, buttons, NoCatalog).Single(x => x.fixLabel == "Set");

        Assert.AreEqual(UnityEditor.MessageType.Warning, issue.type);
        Assert.AreEqual(24000, coins.rewards.Single().amount);
    }

    [Test]
    public void Check_AButtonWithTheSameTypeAndAmount_IsInSync_EvenWhenTheRewardHasAnItemId()
    {
        var pack = Product("com.game.pack");
        pack.rewards.Add(new Reward { type = CurrencyType.Booster, id = "nitro", amount = 2 });
        settings.products.Add(pack);
        var buttons = new List<IapButtonUse> { Button("com.game.pack", new Reward { type = CurrencyType.Booster, amount = 2 }) };

        Assert.IsFalse(HubIap.Check(settings, buttons, NoCatalog).Any(x => x.fixLabel == "Set" || x.fixLabel == "Get"));
    }

    [Test]
    public void GetFromButtons_AddsProducts_FillsEmptyRewards_KeepsTheRestUnlessReplace()
    {
        var coins = Product("com.game.coins");
        coins.rewards.Add(Soft(24000));
        settings.products.Add(coins);
        var buttons = new List<IapButtonUse> { Button("com.game.coins", Soft(5000)), Button("com.game.gems", Soft(70)) };
        var otherIds = new List<string> { "com.game.old_pack", "com.game.coins" };

        Assert.AreEqual(1, HubIap.Differing(settings, buttons).Count);
        int added = HubIap.GetFromButtons(settings, buttons, otherIds, false);

        Assert.AreEqual(2, added);
        Assert.AreEqual(24000, coins.rewards.Single().amount);
        Assert.AreEqual(70, settings.FindProduct("com.game.gems").rewards.Single().amount);
        Assert.AreEqual(0, settings.FindProduct("com.game.old_pack").rewards.Count);

        HubIap.GetFromButtons(settings, buttons, otherIds, true);

        Assert.AreEqual(5000, coins.rewards.Single().amount);
        Assert.AreEqual(3, settings.products.Count);
    }

    [Test]
    public void GetFromButtons_Replace_KeepsTheItemIdAButtonCannotHold()
    {
        var pack = Product("com.game.pack");
        pack.rewards.Add(new Reward { type = CurrencyType.Booster, id = "nitro", amount = 2 });
        settings.products.Add(pack);
        var buttons = new List<IapButtonUse> { Button("com.game.pack", new Reward { type = CurrencyType.Booster, amount = 5 }) };

        HubIap.GetFromButtons(settings, buttons, new List<string>(), true);

        Assert.AreEqual(5, pack.rewards.Single().amount);
        Assert.AreEqual("nitro", pack.rewards.Single().id);
    }

    [Test]
    public void Setup_ShowsIapAsOneRow_ThatFixAllDoesNotRun()
    {
        var coins = Product("com.game.coins");
        coins.rewards.Add(Soft(24000));
        settings.products.Add(coins);
        var gems = Product("com.game.gems");
        gems.rewards.Add(Hard(50));
        settings.products.Add(gems);
        var buttons = new List<IapButtonUse> { Button("com.game.coins", Soft(5000)), Button("com.game.gems", Hard(9)) };

        var row = IapSetupModule.Summary(HubIap.Check(settings, buttons, NoCatalog).ToList());

        Assert.AreEqual("1 thing to check in IAP Config", row.title);   // both buttons are one row with one Set button
        Assert.IsFalse(HubSetup.IsFix(row));
        Assert.IsNull(IapSetupModule.Summary(HubIap.Check(settings, NoButtons, NoCatalog).ToList()));
    }

    [Test]
    public void Import_MakesRemoveAdsNonConsumable_WithItsReward()
    {
        HubIap.Import(settings, new List<IAPProduct> { Product("com.game.remove.ads") }, NoPacks, NoButtons);

        var removeAds = settings.FindProduct("com.game.remove.ads");
        Assert.AreEqual(IAPProductType.NonConsumable, removeAds.productType);
        Assert.AreEqual(CurrencyType.Ad, removeAds.rewards.Single().type);
    }

    [Test]
    public void Check_AButtonWithAProductIAPSettingsLacks_IsAnError_AndAddFixesIt()
    {
        settings.products.Add(Product("com.game.coins"));
        settings.products[0].rewards.Add(Soft(100));
        var buttons = new List<IapButtonUse> { Button("com.game.coins"), Button("com.game.gems", Soft(50)) };

        var issue = HubIap.Check(settings, buttons, NoCatalog).Single(x => x.fixLabel == "Add");

        Assert.AreEqual(MessageType.Error, issue.type);
        issue.fix();
        Assert.AreEqual(50, settings.FindProduct("com.game.gems").rewards.Single().amount);
        Assert.IsFalse(HubIap.Check(settings, buttons, NoCatalog).Any(x => x.type == MessageType.Error));
    }

    [Test]
    public void Check_AProductThatGrantsNothing_IsAnError()
    {
        settings.products.Add(Product("com.game.coins"));

        var errors = HubIap.Check(settings, new List<IapButtonUse> { Button("com.game.coins") }, NoCatalog)
            .Where(x => x.type == MessageType.Error).ToList();

        Assert.AreEqual(1, errors.Count);
        StringAssert.Contains("grants nothing", errors[0].message);
    }

    [Test]
    public void RemoveAds_IsTheRowWhoseIdEndsWithRemoveAds()
    {
        settings.removeAdsProductId = "";
        settings.products.Add(Product("com.game.coins"));
        Assert.AreEqual(Application.identifier + ".remove.ads", settings.RemoveAdsProductId);   // no row: the package default

        settings.products.Add(Product("com.v02.remove.ads", IAPProductType.NonConsumable));

        Assert.AreEqual("com.v02.remove.ads", settings.RemoveAdsProductId);
        Assert.AreEqual(new[] { "com.game.coins", "com.v02.remove.ads" }, settings.StoreProducts().Select(x => x.id).ToArray());
    }

    [Test]
    public void RemoveAds_TheRowWinsOverTheOldField_TheOldFieldOverTheDefault()
    {
        Assert.AreEqual("com.game.remove.ads", settings.RemoveAdsProductId);   // old field, no row

        settings.products.Add(Product("com.v02.remove.ads", IAPProductType.NonConsumable));

        Assert.AreEqual("com.v02.remove.ads", settings.RemoveAdsProductId);
    }

    [Test]
    public void Check_RemoveAdsRow_WrongTypeOrNoRemoveAdsReward_AreErrorsWithAFix()
    {
        var removeAds = Product("com.game.remove.ads");
        removeAds.rewards.Add(Soft(100));
        settings.products.Add(removeAds);

        var fixes = HubIap.Check(settings, NoButtons, NoCatalog).Where(x => x.fixLabel == "Fix").ToList();
        Assert.AreEqual(2, fixes.Count);
        foreach (var issue in fixes)
            issue.fix();

        Assert.AreEqual(IAPProductType.NonConsumable, removeAds.productType);
        Assert.AreEqual(CurrencyType.Ad, removeAds.rewards[0].type);
        Assert.IsFalse(HubIap.Check(settings, NoButtons, NoCatalog).Any(x => x.type == MessageType.Error));
    }

    [Test]
    public void Check_TwoRemoveAdsRows_IsAnError()
    {
        settings.products.Add(Product("com.game.remove.ads", IAPProductType.NonConsumable));
        settings.products.Add(Product("com.game.vip.remove.ads", IAPProductType.NonConsumable));

        Assert.IsTrue(HubIap.Check(settings, NoButtons, NoCatalog).Any(x => x.type == MessageType.Error && x.message.Contains("2 rows")));
    }

    [Test]
    public void Check_AnOldCatalogWithOtherIds_IsNotAnIssue()
    {
        settings.products.Add(Product("com.game.coins"));
        settings.products[0].rewards.Add(Soft(100));
        var catalog = new List<IAPProduct> { new IAPProduct { name = "Gems", productId = "com.game.gems", priceUsd = 1.99f } };

        Assert.IsFalse(HubIap.Check(settings, new List<IapButtonUse> { Button("com.game.coins") }, catalog)
            .Any(x => x.type == MessageType.Warning || x.type == MessageType.Error));
    }

    // ---- sale rows, offer dates, badge numbers ----

    private IAPProduct Priced(string productId, float usd, params Reward[] rewards)
    {
        var product = Product(productId);
        product.priceUsd = usd;
        product.rewards = rewards.ToList();
        settings.products.Add(product);
        return product;
    }

    private static Reward Hard(int amount) => new Reward { type = CurrencyType.Hard, amount = amount };

    [Test]
    public void SaleRow_GrantsTheRewardsOfItsFullPriceProduct()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        var sale = Priced("com.game.gems_2_50", 0.99f);
        sale.saleOf = "com.game.gems_2";

        var found = settings.FindProduct("com.game.gems_2_50");

        Assert.AreEqual(50, found.Rewards.Single().amount);
        Assert.AreEqual(50, found.SalePercent);
    }

    [Test]
    public void SaleRow_OfAMissingOrSaleProduct_KeepsItsOwnRewards()
    {
        var a = Priced("com.game.a", 0.99f, Hard(10));
        a.saleOf = "com.game.missing";
        var b = Priced("com.game.b", 0.49f, Hard(5));
        b.saleOf = "com.game.a";   // a is a sale row itself: no chains

        Assert.AreEqual(10, settings.FindProduct("com.game.a").Rewards.Single().amount);
        Assert.AreEqual(5, settings.FindProduct("com.game.b").Rewards.Single().amount);
        Assert.AreEqual(0, settings.FindProduct("com.game.b").SalePercent);
    }

    [Test]
    public void ValuePercent_ComparesWithTheSmallestPackOfTheSameCurrency()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        var big = Priced("com.game.gems_100", 99.99f, Hard(5000));

        Assert.AreEqual(99, settings.ValuePercent(big));
        Assert.AreEqual(0, settings.ValuePercent(settings.products[0]));
    }

    [Test]
    public void Badge_FillsItsNumbers_AndHidesWhenOneIsZero()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        var big = Priced("com.game.gems_100", 99.99f, Hard(5000));
        var sale = Priced("com.game.gems_2_50", 0.99f);
        sale.saleOf = "com.game.gems_2";
        big.badge = "+{value}%";
        sale.badge = "-{sale}%";
        settings.products[0].badge = "+{value}%";

        Assert.AreEqual("+99%", settings.Badge(big));
        Assert.AreEqual("-50%", settings.Badge(sale));
        Assert.AreEqual("", settings.Badge(settings.products[0]));
    }

    [Test]
    public void IsOnSale_BetweenItsDates_BothDaysIncluded()
    {
        var offer = Product("com.game.xmas");
        offer.startDate = "2026-12-20";
        offer.endDate = "2026-12-26";

        Assert.IsFalse(offer.IsOnSale(new System.DateTime(2026, 12, 19, 23, 0, 0)));
        Assert.IsTrue(offer.IsOnSale(new System.DateTime(2026, 12, 20)));
        Assert.IsTrue(offer.IsOnSale(new System.DateTime(2026, 12, 26, 23, 59, 0)));
        Assert.IsFalse(offer.IsOnSale(new System.DateTime(2026, 12, 27)));
        Assert.IsTrue(Product("com.game.coins").IsOnSale(System.DateTime.UtcNow));
    }

    [Test]
    public void Check_OffersToLink_SaleRowsThatCopyTheirRewards()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        Priced("com.game.gems_2_50", 0.99f, Hard(50));

        var issue = HubIap.Check(settings, NoButtons, NoCatalog).Single(x => x.fixLabel == "Link");

        Assert.That(issue.title, Does.Contain("1 sale row"));
    }

    [Test]
    public void Link_ThreeRowsWithTheSameRewards_BothSalesGoToTheFullPrice()
    {
        Priced("com.game.gems_mid", 1.99f, Hard(50));   // listed before the full price on purpose
        Priced("com.game.gems", 2.99f, Hard(50));
        Priced("com.game.gems_low", 0.99f, Hard(50));

        HubIap.Check(settings, NoButtons, NoCatalog).Single(x => x.fixLabel == "Link").fix();

        Assert.AreEqual("com.game.gems", settings.FindProduct("com.game.gems_mid").saleOf);
        Assert.AreEqual("com.game.gems", settings.FindProduct("com.game.gems_low").saleOf);
        Assert.AreEqual(50, settings.FindProduct("com.game.gems_low").Rewards.Single().amount);
        Assert.AreEqual(50, settings.FindProduct("com.game.gems_mid").Rewards.Single().amount);
    }

    [Test]
    public void ValuePercent_IgnoresBundles()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        Priced("com.game.bundle", 4.99f, new Reward { type = CurrencyType.Ad, amount = 1 }, Hard(50));   // 10 gems / USD
        var big = Priced("com.game.gems_100", 99.99f, Hard(5000));

        Assert.AreEqual(99, settings.ValuePercent(big));
    }

    [Test]
    public void FindProduct_AndSaleOf_IgnoreStraySpaces()
    {
        Priced(" com.game.gems_2 ", 1.99f, Hard(50));
        var sale = Priced("com.game.gems_2_50", 0.99f);
        sale.saleOf = "com.game.gems_2";

        Assert.IsNotNull(settings.FindProduct("com.game.gems_2"));
        Assert.AreEqual(50, settings.FindProduct("com.game.gems_2_50").Rewards.Single().amount);
    }

    [Test]
    public void Check_SaleOfAnotherType_IsAnError_WithAFix()
    {
        var full = Priced("com.game.vip", 9.99f, new Reward { type = CurrencyType.VIP, amount = 1 });
        full.productType = IAPProductType.NonConsumable;
        var sale = Priced("com.game.vip_50", 4.99f);
        sale.saleOf = "com.game.vip";

        var issue = HubIap.Check(settings, NoButtons, NoCatalog).Single(x => x.fixLabel == "Make NonConsumable");
        Assert.AreEqual(MessageType.Error, issue.type);

        issue.fix();
        Assert.AreEqual(IAPProductType.NonConsumable, sale.productType);
    }

    [Test]
    public void Import_NeverFillsTheOwnListOfASaleRow()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        var sale = Priced("com.game.gems_2_50", 0.99f);
        sale.saleOf = "com.game.gems_2";

        HubIap.Import(settings, NoCatalog, NoPacks, new List<IapButtonUse> { Button("com.game.gems_2_50", Hard(50)) });

        Assert.AreEqual(0, sale.rewards.Count);
        Assert.AreEqual(50, settings.FindProduct("com.game.gems_2_50").Rewards.Single().amount);
    }

    [Test]
    public void Check_SaleRow_NoButtonRewardsFix()
    {
        Priced("com.game.gems_2", 1.99f, Hard(50));
        var sale = Priced("com.game.gems_2_50", 0.99f);
        sale.saleOf = "com.game.gems_2";

        var issues = HubIap.Check(settings, new List<IapButtonUse> { Button("com.game.gems_2_50", Hard(70)) }, NoCatalog).ToList();

        Assert.IsFalse(issues.Any(x => x.fixLabel == "Set" || x.fixLabel == "Get"));
    }

#if USE_IN_APP_PURCHASE
    // ---- purchase buttons: hidden while their product is not sold, shown again when it is ----

    private static readonly System.Reflection.FieldInfo SettingsInstance =
        typeof(IAPSettings).GetField("instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

    private IAPButtonExtent BuyButton(string productId)
    {
        SettingsInstance.SetValue(null, settings);   // IAPSettings.Instance = this test's settings
        var go = new GameObject("Buy " + productId);
        var button = go.AddComponent<IAPButtonExtent>();
        button.productId = productId;
        return button;
    }

    [TearDown]
    public void ForgetTestSettings() => SettingsInstance.SetValue(null, null);

    [Test]
    public void Button_HidesOutsideItsDates_AndComesBack()
    {
        var offer = Priced("com.game.offer", 1.99f, Hard(50));
        offer.endDate = System.DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        var button = BuyButton("com.game.offer");
        try
        {
            button.RefreshForSale();
            Assert.IsFalse(button.gameObject.activeSelf, "hidden after its last day");

            offer.endDate = System.DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd");
            button.RefreshForSale();
            Assert.IsTrue(button.gameObject.activeSelf, "shown again while sold");
        }
        finally
        {
            Object.DestroyImmediate(button.gameObject);
        }
    }

    [Test]
    public void Button_TheGameHid_StaysHidden()
    {
        Priced("com.game.coins", 1.99f, Soft(500));
        var button = BuyButton("com.game.coins");
        try
        {
            button.gameObject.SetActive(false);   // the game's own choice
            button.RefreshForSale();
            Assert.IsFalse(button.gameObject.activeSelf);
        }
        finally
        {
            Object.DestroyImmediate(button.gameObject);
        }
    }

    [Test]
    public void Purchase_OfAnEndedOffer_IsRefused()
    {
        var offer = Priced("com.game.offer", 1.99f, Hard(50));
        offer.endDate = "2020-01-01";
        SettingsInstance.SetValue(null, settings);

        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;   // the toast may log without a canvas in edit mode
        Assert.IsFalse(IAPManager.Purchase("com.game.offer"));
    }
#endif
}
