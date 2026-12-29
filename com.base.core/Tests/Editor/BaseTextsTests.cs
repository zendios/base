using System;
using System.Linq;
using System.Text.RegularExpressions;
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
#if UNITY_6000_7_OR_NEWER
        bool deviceFonts = TMP_Settings.useOSFontFallbacks;
        TMP_Settings.useOSFontFallbacks = false;
        BaseTextFont.Reset();
        try { ShowsEnglish(); }
        finally { TMP_Settings.useOSFontFallbacks = deviceFonts; BaseTextFont.Reset(); }
    }

    // This computer has the fonts, like a phone: Windows ships Korean, Hindi and Thai.
    [Test]
    public void DeviceFont_ShowsKorean_AndShapesHindiAndThai_ThenTheOwnFontIsBack()
    {
        var label = new GameObject("label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        var font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Packages/com.base.core/Runtime/Fonts/admobFont.ttf"));
        label.font = font;
        var material = label.fontSharedMaterial;
        try
        {
            BaseTexts.SetLanguage("ko");
            Assert.AreEqual(BaseTexts.BuiltIn(BaseText.Error, "ko"), BaseTexts.Get(BaseText.Error, font));
            foreach (string language in new[] { "hi", "th" })
            {
                BaseTexts.SetLanguage(language);
                string text = BaseTexts.Get(BaseText.Error, label.font);
                Assert.AreEqual(BaseTexts.BuiltIn(BaseText.Error, language), text);
                BaseTexts.SetText(label, text);
                Assert.IsTrue(label.enableAdvancedText, language);
                Assert.AreNotEqual(font, label.font, language);
            }
            BaseTexts.SetText(label, "OK");
            Assert.IsFalse(label.enableAdvancedText);
            Assert.AreEqual(font, label.font);
            Assert.AreEqual(material, label.fontSharedMaterial);
        }
        finally { UnityEngine.Object.DestroyImmediate(label.gameObject); }
    }

    private static void ShowsEnglish()
    {
#endif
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
    public void Toast_ShowsEverySentenceWhole_InsideTheScreen([Values("AdToast", "ADsManager_Portrait")] string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Packages/com.base.core/Runtime/Ads/Prefabs/{name}.prefab");
        var toast = new SerializedObject(prefab.GetComponentInChildren<Base.Ads.AdToast>(true));
        int max = toast.FindProperty("maxLenght").intValue;
        foreach (var row in BaseTextTable.Texts.Where(r => r.Key < BaseText.UpdateTitle))
            foreach (string text in row.Value)
                Assert.LessOrEqual(text.Length, max, text);
    }

    [Test]
    public void LongLine_IsDrawnSmaller_ShortOneIsNot()
    {
        var label = new GameObject("label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Packages/com.base.core/Runtime/Fonts/admobFont.ttf"));
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontSize = 36;
        label.rectTransform.sizeDelta = new Vector2(300, 40);
        label.text = "OK";
        BaseTexts.FitWidth(label);
        Assert.AreEqual(36, label.fontSize);
        label.text = "Something went wrong. Please try again in a few minutes.";
        BaseTexts.FitWidth(label);
        Assert.Less(label.fontSize, 36);
        Assert.LessOrEqual(label.preferredWidth, 303);
        UnityEngine.Object.DestroyImmediate(label.gameObject);
    }

    [Test]
    public void EverySentence_HasEveryLanguage_AndKeepsItsTagsAndValues()
    {
        foreach (var row in BaseTextTable.Texts)
        {
            Assert.AreEqual(BaseTextTable.Languages.Length, row.Value.Length, row.Key.ToString());
            string marks = Marks(row.Value[0]);
            for (int i = 0; i < row.Value.Length; i++)
            {
                Assert.IsNotEmpty(row.Value[i].Trim(), $"{row.Key} {BaseTextTable.Languages[i]}");
                Assert.AreEqual(marks, Marks(row.Value[i]), $"{row.Key} {BaseTextTable.Languages[i]}");
            }
        }
    }

    private static string Marks(string text) =>
        string.Join("", Regex.Matches(text, "<[^>]+>|\\{0\\}").Cast<Match>().Select(m => m.Value).OrderBy(m => m, StringComparer.Ordinal));

    [Test]
    public void Popup_EveryLabelIsTranslated_AndBack([Values("PopupInAppUpdate", "PopupInAppReview", "PopupPrivacyPolicy")] string name)
    {
        var popup = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Packages/com.base.core/Runtime/Ads/Prefabs/{name}.prefab"));
        try
        {
            // The code fills in the welcome title; \u200B is the empty input field.
            var labels = popup.GetComponentsInChildren<TMP_Text>(true).Where(l => l.text != "\u200B" && !l.text.Contains("[GAME NAME]")).ToArray();
            foreach (var l in labels)   // a throw-away font: the package's dynamic font asset must not change
                l.font = TMP_FontAsset.CreateFontAsset(l.font.sourceFontFile);
            var english = labels.Select(l => l.text).ToArray();
            var sizes = labels.Select(l => l.fontSize).ToArray();
            BaseTexts.SetLanguage("vi");
            BaseTexts.Translate(popup);
            for (int i = 0; i < labels.Length; i++)
                Assert.AreNotEqual(english[i], labels[i].text);
            BaseTexts.SetLanguage("en");
            BaseTexts.Translate(popup);
            CollectionAssert.AreEqual(english, labels.Select(l => l.text));
            CollectionAssert.AreEqual(sizes, labels.Select(l => l.fontSize));   // a longer language does not leave it small
        }
        finally { UnityEngine.Object.DestroyImmediate(popup); }
    }

    // A banner or slider label with one of Base's sentences needs a component that translates it at runtime.
    [Test]
    public void BannerLabels_AreTranslatedAtRuntime()
    {
        var english = BaseTextTable.Texts.Select(r => r.Value[0]).ToHashSet();
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Packages/com.base.core/Runtime" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            foreach (var label in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<TMP_Text>(true))
                if (english.Contains(label.text) && !path.Contains("Popup"))
                    Assert.IsTrue(label.GetComponentInParent<BaseTextLabels>(true) || label.GetComponentInParent<Base.Ads.RemoveAdsButton>(true) ||
                                  label.GetComponentInParent<Base.Ads.AdmobBanner>(true) ||
                                  label.GetComponentInParent<InAppUpdate>(true) || label.GetComponentInParent<InAppReview>(true) ||
                                  label.GetComponentInParent<Base.Ads.UMP>(true), $"{path}: {label.name} \"{label.text}\"");
        }
    }
}
