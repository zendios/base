using System;
using System.Linq;
using Base;
using Base.Setup;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>Base's sentences: which language is used, the game's own wording, fonts without the glyphs, the popup labels.</summary>
public class BaseTextsTests
{
    private BaseTextSettings settings;
    private Func<SystemLanguage> device;

    [SetUp]
    public void SetUp()
    {
        device = BaseTexts.DeviceLanguage;
        settings = ScriptableObject.CreateInstance<BaseTextSettings>();
        BaseTexts.Settings = settings;
        BaseTexts.SetLanguage(null);
    }

    [TearDown]
    public void TearDown()
    {
        BaseTexts.DeviceLanguage = device;
        BaseTexts.SetLanguage(null);
        BaseTexts.Settings = null;
        UnityEngine.Object.DestroyImmediate(settings);
    }

    [Test]
    public void EveryText_HasEveryLanguage()
    {
        foreach (BaseText id in Enum.GetValues(typeof(BaseText)))
        {
            if (id == BaseText.None)
                continue;
            Assert.AreEqual(BaseTextTable.Languages.Length, BaseTextTable.Texts[id].Length, id.ToString());
            Assert.IsFalse(BaseTextTable.Texts[id].Any(string.IsNullOrWhiteSpace), id.ToString());
            bool value = BaseTextTable.Texts[id][0].Contains("{0}");
            Assert.IsTrue(BaseTextTable.Texts[id].All(t => t.Contains("{0}") == value), id + " {0}");
        }
    }

#if !USE_UNITY_LOCALIZATION
    [Test]
    public void DeviceLanguage_OnlyWhenTheGameHasIt()
    {
        BaseTexts.DeviceLanguage = () => SystemLanguage.Vietnamese;
        Assert.AreEqual("en", BaseTexts.Language, "an English game stays English on a Vietnamese phone");
        settings.languages.Add("vi");
        Assert.AreEqual("vi", BaseTexts.Language);
        BaseTexts.SetLanguage("fr-CA");
        Assert.AreEqual("fr", BaseTexts.Language, "the game's choice wins");
    }
#endif

    [TestCase("pt-BR", "pt")]
    [TestCase("zh-CN", "zh")]
    [TestCase("zh_TW", "zh-Hant")]
    [TestCase("zh-Hant-HK", "zh-Hant")]
    [TestCase("in", "id")]
    [TestCase("EN-us", "en")]
    public void Codes(string code, string expected)
    {
        BaseTexts.SetLanguage(code);
        Assert.AreEqual(expected, BaseTexts.Language);
    }

    [Test]
    public void UnknownLanguage_IsEnglish()
    {
        BaseTexts.SetLanguage("nl");
        StringAssert.StartsWith("No Internet connection", BaseTexts.Get(BaseText.NoInternet));
    }

    [Test]
    public void GameText_ReplacesBase_AndIsDroppedWhenEqual()
    {
        BaseTexts.SetLanguage("vi");
        HubTexts.SetText(settings, BaseText.NoAd, "vi", "Hết quảng cáo rồi!");
        Assert.AreEqual("Hết quảng cáo rồi!", BaseTexts.Get(BaseText.NoAd));
        HubTexts.SetText(settings, BaseText.NoAd, "vi", BaseTexts.BuiltIn(BaseText.NoAd, "vi"));
        Assert.IsEmpty(settings.texts);
    }

    [Test]
    public void FontWithoutTheGlyphs_ShowsEnglish()
    {
        var source = AssetDatabase.LoadAssetAtPath<Font>("Packages/com.base.core/Runtime/Fonts/admobFont.ttf");
        var font = TMP_FontAsset.CreateFontAsset(source);
        BaseTexts.SetLanguage("vi");
        Assert.AreEqual(BaseTexts.BuiltIn(BaseText.NoInternet, "vi"), BaseTexts.Get(BaseText.NoInternet, font));
        BaseTexts.SetLanguage("ko");
        Assert.AreEqual(BaseTexts.BuiltIn(BaseText.NoInternet, "en"), BaseTexts.Get(BaseText.NoInternet, font));
        Assert.IsFalse(HubTexts.CanDraw(font, "한국"));
        UnityEngine.Object.DestroyImmediate(font);
    }

    [Test]
    public void UpdatePopup_EveryStaticLabelIsTranslated_AndBack()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.base.core/Runtime/Ads/Prefabs/PopupInAppUpdate.prefab");
        var popup = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var labels = popup.GetComponentsInChildren<TMP_Text>(true);
            foreach (var l in labels)   // a throw-away font: the package's dynamic font asset must not change
                l.font = TMP_FontAsset.CreateFontAsset(l.font.sourceFontFile);
            var english = labels.Select(l => l.text).ToArray();
            BaseTexts.SetLanguage("vi");
            BaseTexts.Translate(popup);
            for (int i = 0; i < labels.Length; i++)
                Assert.AreNotEqual(english[i], labels[i].text);
            BaseTexts.SetLanguage("en");
            BaseTexts.Translate(popup);
            CollectionAssert.AreEqual(english, labels.Select(l => l.text));
        }
        finally { UnityEngine.Object.DestroyImmediate(popup); }
    }
}
