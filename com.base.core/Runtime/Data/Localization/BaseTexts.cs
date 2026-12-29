using System;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using TMPro;
using UnityEngine;
#if USE_UNITY_LOCALIZATION
using UnityEngine.Localization.Settings;
#endif

namespace Base
{
    /// <summary>
    /// Base's own sentences (ad notices, purchases, the update popup) in the language of the game. The language is, in this
    /// order: SetLanguage by the game; the selected locale of Unity Localization when the game has that package; the
    /// device's language when BaseTextSettings lists it; English.
    /// </summary>
    public static class BaseTexts
    {
        public const string English = "en";

        private static string chosen;
        private static BaseTextSettings settings;
        private static bool settingsLoaded;   // most games have no settings: look for them once

        /// <summary>Replaced by the tests: the device's language.</summary>
        internal static Func<SystemLanguage> DeviceLanguage = () => Application.systemLanguage;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            chosen = null;
            settings = null;
            settingsLoaded = false;
            OnLanguageChanged = null;
            BaseTextFont.Reset();
        }

        internal static BaseTextSettings Settings
        {
            get
            {
                if (settings == null && !settingsLoaded)
                {
                    settings = Resources.Load<BaseTextSettings>(BaseTextSettings.ResourcePath);
                    settingsLoaded = true;
                }
                return settings;
            }
            set
            {
                settings = value;
                settingsLoaded = value != null;
            }
        }

        /// <summary>
        /// The language the player picked in the game: "vi", "pt-BR", "zh-Hant"... Call it at start and at every change
        /// (Base does not save it). Null = automatic again.
        /// </summary>
        public static void SetLanguage(string code)
        {
            chosen = string.IsNullOrWhiteSpace(code) ? null : Normalize(code);
            OnLanguageChanged?.Invoke();
        }

        /// <summary>The game called SetLanguage: Base's labels on screen follow.</summary>
        public static event Action OnLanguageChanged;

        /// <summary>Same with Unity's enum.</summary>
        public static void SetLanguage(SystemLanguage language) => SetLanguage(CodeOf(language));

        /// <summary>Code of the language in use ("en", "vi", "zh-Hant"...).</summary>
        public static string Language
        {
            get
            {
                if (chosen != null)
                    return chosen;
#if USE_UNITY_LOCALIZATION
                if (LocalizationSettings.HasSettings)
                {
                    // Not SelectedLocale: it blocks the first frames until Localization is loaded.
                    var locale = LocalizationSettings.SelectedLocaleAsync;
                    if (locale.IsDone && locale.Result != null)
                        return Normalize(locale.Result.Identifier.Code);
                }
#endif
                string device = Normalize(CodeOf(DeviceLanguage()));
                return Settings != null && Settings.languages.Any(x => Normalize(x) == device) ? device : English;
            }
        }

        /// <summary>
        /// The sentence in the current language. Font = the label's font: a language that neither it nor the device can draw
        /// gives the English sentence instead of empty boxes. Show Hindi and Thai with SetText, which also joins the letters.
        /// </summary>
        public static string Get(BaseText id, TMP_FontAsset font = null)
        {
            string text = Find(id, Language);
            return font == null || BaseTextFont.CanDraw(font, text) ? text : Find(id, English);
        }

        /// <summary>Same with a value in place of {0} (the percentage of UpdateDownloading).</summary>
        public static string Get(BaseText id, TMP_FontAsset font, object value) => Get(id, font).Replace("{0}", value.ToString());

        /// <summary>Shows a text in a label with the fonts of the device when the label's font lacks it, Hindi and Thai included.</summary>
        public static void SetText(TMP_Text label, string text) => BaseTextFont.SetText(label, text);

        /// <summary>
        /// Translates the labels under a Base popup that still show one of Base's sentences; a label the game reworded in its
        /// prefab stays. A one-line translation wider than its box is drawn smaller.
        /// </summary>
        public static void Translate(GameObject root)
        {
            foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
            {
                BaseText id = IdOf(label.text);
                if (id == BaseText.None)
                    continue;
                Fits.GetValue(label, l => new Fit { size = l.fontSize, width = l.preferredWidth });
                SetText(label, Get(id, label.font));
                FitWidth(label);
            }
        }

        // The label as its prefab has it: the size, and the width of its text when that is allowed to stick out of the box.
        private class Fit { public float size; public float width; }

        private static readonly ConditionalWeakTable<TMP_Text, Fit> Fits = new ConditionalWeakTable<TMP_Text, Fit>();

        /// <summary>A one-line text wider than its label (or than the text the prefab shows in it) is drawn smaller.</summary>
        internal static void FitWidth(TMP_Text label)
        {
            if (label.textWrappingMode != TextWrappingModes.NoWrap || label.enableAutoSizing)
                return;
            var fit = Fits.GetValue(label, l => new Fit { size = l.fontSize });
            label.fontSize = fit.size;
            if (label.rectTransform.rect.width <= 0)
                Canvas.ForceUpdateCanvases();   // just activated in a layout group
            float width = Mathf.Max(label.rectTransform.rect.width - label.margin.x - label.margin.z, fit.width);
            if (width > 0 && label.preferredWidth > width)
                label.fontSize *= width / label.preferredWidth;
        }

        /// <summary>The game's text, else Base's; a language Base does not have gives English.</summary>
        internal static string Find(BaseText id, string language)
        {
            string text = Lookup(id, language);
            if (text == null && language.Contains("-"))
                text = Lookup(id, language.Split('-')[0]);
            return text ?? Lookup(id, English) ?? "";
        }

        private static string Lookup(BaseText id, string language) => Settings?.Find(id, language) ?? BuiltIn(id, language);

        /// <summary>Base's own text, or null when Base is not translated to this language.</summary>
        internal static string BuiltIn(BaseText id, string language)
        {
            int i = Array.IndexOf(BaseTextTable.Languages, language);
            return i >= 0 && BaseTextTable.Texts.TryGetValue(id, out var texts) ? texts[i] : null;
        }

        private static BaseText IdOf(string text)
        {
            foreach (var row in BaseTextTable.Texts)
            {
                if (row.Value.Contains(text) || (Settings != null && Settings.texts.Any(e => e.id == row.Key && e.text == text)))
                    return row.Key;
            }
            return BaseText.None;
        }

        /// <summary>"pt-BR" and "pt" are one language here, "zh-TW" is "zh-Hant", "zh-CN" is "zh".</summary>
        internal static string Normalize(string code)
        {
            string[] parts = code.Trim().Replace('_', '-').Split('-');
            string language = parts[0].ToLowerInvariant();
            if (language != "zh")
                return language == "in" ? "id" : language;   // Android's old code of Indonesian
            bool traditional = parts.Skip(1).Any(p => new[] { "hant", "tw", "hk", "mo" }.Contains(p.ToLowerInvariant()));
            return traditional ? "zh-Hant" : "zh";
        }

        internal static string CodeOf(SystemLanguage language)
        {
            switch (language)
            {
                case SystemLanguage.Vietnamese: return "vi";
                case SystemLanguage.Spanish: return "es";
                case SystemLanguage.Portuguese: return "pt";
                case SystemLanguage.French: return "fr";
                case SystemLanguage.German: return "de";
                case SystemLanguage.Italian: return "it";
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Turkish: return "tr";
                case SystemLanguage.Indonesian: return "id";
                case SystemLanguage.Japanese: return "ja";
                case SystemLanguage.Korean: return "ko";
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified: return "zh";
                case SystemLanguage.ChineseTraditional: return "zh-Hant";
                case SystemLanguage.Thai: return "th";
                case SystemLanguage.Polish: return "pl";
                case SystemLanguage.Hindi: return "hi";
                case SystemLanguage.English: return English;
                default:
                    // Malay and others that SystemLanguage does not name
                    string culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                    return string.IsNullOrEmpty(culture) || culture == "iv" ? English : culture;
            }
        }
    }
}
