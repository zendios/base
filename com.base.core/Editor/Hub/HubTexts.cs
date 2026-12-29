using System;
using System.Collections.Generic;
using System.Linq;
using Base.Ads;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Base.Setup
{
    /// <summary>
    /// Texts: Base's sentences as a table, one row per sentence and one column per language of the game (like the string
    /// tables of Unity Localization). A changed cell is saved in the game's BaseTextSettings; the others follow Base.
    /// </summary>
    internal class HubTexts : IHubTab
    {
        public string Title => "Texts";

        private const float RowHeight = 22, NameWidth = 150, CellWidth = 270, HeaderHeight = 20;

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            ["en"] = "English", ["vi"] = "Vietnamese", ["es"] = "Spanish", ["pt"] = "Portuguese", ["fr"] = "French", ["de"] = "German",
            ["it"] = "Italian", ["ru"] = "Russian", ["tr"] = "Turkish", ["id"] = "Indonesian", ["ja"] = "Japanese", ["ko"] = "Korean",
            ["zh"] = "Chinese (S)", ["zh-Hant"] = "Chinese (T)", ["th"] = "Thai", ["pl"] = "Polish", ["ms"] = "Malay", ["hi"] = "Hindi",
        };

        private static readonly BaseText[] Rows = BaseTextTable.Texts.Keys.ToArray();

        private BaseTextSettings settings;
        private List<SetupIssue> issues = new List<SetupIssue>();
        private Vector2 scroll;

        public void OnEnable()
        {
            settings = Resources.Load<BaseTextSettings>(BaseTextSettings.ResourcePath);
            CheckFont();
        }

        public void OnGUI()
        {
            EditorGUILayout.LabelField("What Base tells the player: ads, purchases, the update popup. Tick the languages the game is translated to; yellow = the game's own " +
                "wording. The language comes from BaseTexts.SetLanguage, else Unity Localization, else the device (ticked languages only), else English.", BaseHub.NoteWrapped);
            if (settings != null)
                BaseHub.FileRow("Settings", settings);
            DrawLanguages();
            DrawTable(Columns());
            BaseHub.Issues(issues);
        }

        internal static string NameOf(string code) => Names.TryGetValue(code, out var name) ? name : code;

        private List<string> Columns()
        {
            var ticked = settings != null ? settings.languages : new List<string>();
            return BaseTextTable.Languages.Where(x => x == BaseTexts.English || ticked.Contains(x))
                .Concat(ticked.Where(x => !string.IsNullOrWhiteSpace(x) && !BaseTextTable.Languages.Contains(x))).ToList();
        }

        private void DrawLanguages()
        {
            const int perRow = 6;
            for (int i = 0; i < BaseTextTable.Languages.Length; i += perRow)
            {
                EditorGUILayout.BeginHorizontal();
                foreach (string code in BaseTextTable.Languages.Skip(i).Take(perRow))
                {
                    bool on = code == BaseTexts.English || (settings != null && settings.languages.Contains(code));
                    using (new EditorGUI.DisabledScope(code == BaseTexts.English))
                        if (GUILayout.Toggle(on, new GUIContent(NameOf(code), code), GUILayout.Width(112)) != on)
                            Change(() =>
                            {
                                if (on) settings.languages.Remove(code);
                                else settings.languages.Add(code);
                            });
                }
                EditorGUILayout.EndHorizontal();
            }
            GUILayout.Space(4);
        }

        // The names on the left and the header stay in place while the cells scroll.
        private void DrawTable(List<string> columns)
        {
            Rect all = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float cell = Mathf.Max(CellWidth, (all.width - NameWidth - 16) / columns.Count);
            var cells = new Rect(all.x + NameWidth, all.y + HeaderHeight, all.width - NameWidth, all.height - HeaderHeight);

            GUI.Box(new Rect(all.x, all.y, all.width, HeaderHeight), GUIContent.none, EditorStyles.toolbar);
            GUI.Label(new Rect(all.x + 2, all.y, NameWidth, HeaderHeight), "Sentence", BaseHub.Note);
            GUI.BeginClip(new Rect(cells.x, all.y, cells.width, HeaderHeight), new Vector2(-scroll.x, 0), Vector2.zero, false);
            for (int c = 0; c < columns.Count; c++)
                GUI.Label(new Rect(c * cell + 2, 0, cell, HeaderHeight), $"{NameOf(columns[c])} ({columns[c]})", BaseHub.Note);
            GUI.EndClip();

            GUI.BeginClip(new Rect(all.x, cells.y, NameWidth, cells.height), new Vector2(0, -scroll.y), Vector2.zero, false);
            for (int r = 0; r < Rows.Length; r++)
                GUI.Label(new Rect(2, r * RowHeight, NameWidth - 4, RowHeight), new GUIContent(ObjectNames.NicifyVariableName(Rows[r].ToString()), "BaseText." + Rows[r]), BaseHub.Body);
            GUI.EndClip();

            scroll = GUI.BeginScrollView(cells, scroll, new Rect(0, 0, cell * columns.Count, RowHeight * Rows.Length));
            for (int r = 0; r < Rows.Length; r++)
                for (int c = 0; c < columns.Count; c++)
                    DrawCell(new Rect(c * cell, r * RowHeight + 1, cell - 4, RowHeight - 3), Rows[r], columns[c]);
            GUI.EndScrollView();
        }

        private void DrawCell(Rect rect, BaseText id, string language)
        {
            string own = settings != null ? settings.Find(id, language) : null;
            string shown = own ?? BaseTexts.BuiltIn(id, language) ?? "";
            var old = GUI.backgroundColor;
            if (own != null)
            {
                GUI.backgroundColor = BaseHub.Changed;
                rect.width -= 22;
                if (GUI.Button(new Rect(rect.xMax + 2, rect.y, 20, rect.height), new GUIContent("↺", "Back to Base's text"), EditorStyles.miniButton))
                {
                    GUI.FocusControl(null);
                    Change(() => SetText(settings, id, language, null));
                }
            }
            EditorGUI.BeginChangeCheck();
            string next = EditorGUI.DelayedTextField(rect, shown);
            if (EditorGUI.EndChangeCheck())
                Change(() => SetText(settings, id, language, next));
            GUI.backgroundColor = old;
        }

        /// <summary>Keeps the text only when it differs from Base's (null or empty = Base's again).</summary>
        internal static void SetText(BaseTextSettings settings, BaseText id, string language, string text)
        {
            settings.texts.RemoveAll(e => e.id == id && e.language == language);
            if (!string.IsNullOrWhiteSpace(text) && text != BaseTexts.BuiltIn(id, language))
                settings.texts.Add(new BaseTextSettings.Entry { id = id, language = language, text = text });
        }

        /// <summary>Applies an edit; the first one creates the game's BaseTextSettings.</summary>
        private void Change(Action edit)
        {
            if (settings == null)
            {
                var selected = Selection.activeObject;
                settings = SetupUtil.CreateResource<BaseTextSettings>(BaseTextSettings.ResourcePath);
                Selection.activeObject = selected;
            }
            Undo.RecordObject(settings, "Base texts");
            edit();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            CheckFont();
        }

        // ---- fonts ----

        private void CheckFont()
        {
            issues = new List<SetupIssue>();
#if UNITY_6000_7_OR_NEWER
            if (TMP_Settings.useOSFontFallbacks)   // the device's fonts draw what the game's font lacks
                return;
#endif
            var toast = AssetDatabase.LoadAssetAtPath<AdToast>("Packages/com.base.core/Runtime/Ads/Prefabs/AdToast.prefab");
            var label = toast != null ? new SerializedObject(toast).FindProperty("message").objectReferenceValue as TMP_Text : null;
            if (label == null || label.font == null)
                return;
            var missing = Columns().Where(l => !CanDraw(label.font, string.Concat(Rows.Select(id => settings?.Find(id, l) ?? BaseTexts.BuiltIn(id, l) ?? "")))).ToList();
            if (missing.Count > 0)
                issues.Add(new SetupIssue
                {
                    type = MessageType.Warning,
                    title = $"The font of Base's notices cannot draw {string.Join(", ", missing.Select(NameOf))}: players read English",
                    message = $"{label.font.name} has no glyphs for these languages, so the notices stay in English. Add the game's font for them to TMP Settings > Fallback Font Assets.",
                    fixLabel = "Open",
                    fix = () => SettingsService.OpenProjectSettings("Project/TextMesh Pro/Settings"),
                });
        }

        /// <summary>The font, or one of its fallbacks, has every character. Asks throw-away copies: a dynamic font asset would save the added glyphs.</summary>
        internal static bool CanDraw(TMP_FontAsset font, string text)
        {
            var left = text.Where(c => !char.IsWhiteSpace(c)).ToHashSet();
            var fonts = new[] { font }.Concat(font.fallbackFontAssetTable ?? new List<TMP_FontAsset>()).Concat(TMP_Settings.fallbackFontAssets ?? new List<TMP_FontAsset>());
            foreach (var f in fonts.Where(x => x != null).Distinct())
            {
                if (left.Count == 0)
                    break;
                left.RemoveWhere(c => f.characterLookupTable.ContainsKey(c));
                if (left.Count == 0 || f.atlasPopulationMode == AtlasPopulationMode.Static || f.sourceFontFile == null)
                    continue;
                var copy = TMP_FontAsset.CreateFontAsset(f.sourceFontFile);
                left.RemoveWhere(c => copy.HasCharacter(c, false, true));
                foreach (var texture in copy.atlasTextures)
                    UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(copy.material);
                UnityEngine.Object.DestroyImmediate(copy);
            }
            return left.Count == 0;
        }
    }
}
