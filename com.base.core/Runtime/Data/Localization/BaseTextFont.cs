using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace Base
{
    /// <summary>
    /// Draws a sentence with the fonts of the device when the label's font has no glyphs for it: nothing is bundled or
    /// downloaded. From Unity 6.7 TextMeshPro finds the device's font by itself (TMP Settings: Use OS Font Fallbacks).
    /// Hindi and Thai also need their letters joined, reordered and stacked: TextMeshPro's Advanced Text Generator (6.7,
    /// experimental) does it, but draws the fonts it finds on the device in magenta, so the label gets that font directly.
    /// </summary>
    internal static class BaseTextFont
    {
        private class Own
        {
            public TMP_FontAsset font;
            public Material material;
            public VerticalAlignmentOptions alignment;
        }

        private static readonly Dictionary<(EntityId, string), bool> drawable = new Dictionary<(EntityId, string), bool>();
        private static readonly ConditionalWeakTable<TMP_Text, Own> ownFonts = new ConditionalWeakTable<TMP_Text, Own>();
        // The font that draws the script: Hindi, Thai.
        private static readonly Dictionary<char, TMP_FontAsset> scriptFonts = new Dictionary<char, TMP_FontAsset>();
        private static bool lineBreakingChecked;

        // Characters that may not end a line, and those that may not start one (Japanese, Chinese, Korean).
        private const string NotAtLineEnd = "([{£¥‘“〈《「『【〔〖（［｛￡￥";
        private const string NotAtLineStart = ")]}!%,.:;?¢°’”†‡℃、。々〉》」』】〕〗〜・ー！％），．：；？］｝～ぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮヵヶ";

        internal static void Reset()
        {
            drawable.Clear();
            scriptFonts.Clear();
            lineBreakingChecked = false;
        }

        // TextMeshPro throws on the first wrapped Japanese, Chinese or Korean text when TMP Settings has no line breaking files.
        private static void CheckLineBreaking()
        {
            if (lineBreakingChecked)
                return;
            lineBreakingChecked = true;
            if (TMP_Settings.instance == null || (TMP_Settings.leadingCharacters != null && TMP_Settings.followingCharacters != null))
                return;
            TMP_Settings.LineBreakingTable rules;
            try { rules = TMP_Settings.linebreakingRules; }
            catch (System.NullReferenceException) { rules = TMP_Settings.linebreakingRules; }   // made, but left empty
            catch (UnassignedReferenceException) { rules = TMP_Settings.linebreakingRules; }
            rules.leadingCharacters ??= NotAtLineEnd.Select(c => (uint)c).ToHashSet();
            rules.followingCharacters ??= NotAtLineStart.Select(c => (uint)c).ToHashSet();
        }

        /// <summary>The first letter of the script that needs shaping (Devanagari, Thai), or 0.</summary>
        private static char ScriptOf(string text)
        {
            foreach (char c in text ?? "")
            {
                if (c >= '\u0900' && c <= '\u097F')
                    return '\u0900';
                if (c >= '\u0E00' && c <= '\u0E7F')
                    return '\u0E00';
            }
            return '\0';
        }

        /// <summary>Hindi or Thai: letters that must be joined, reordered or stacked.</summary>
        internal static bool NeedsShaping(string text) => ScriptOf(text) != 0;

        /// <summary>The font, its fallbacks or the device's fonts have every character of the text.</summary>
        internal static bool CanDraw(TMP_FontAsset font, string text)
        {
#if !UNITY_6000_7_OR_NEWER
            return !NeedsShaping(text) && font.HasCharacters(text, out uint[] _, true, true);
#else
            if (!NeedsShaping(text) && font.HasCharacters(text, out uint[] _, true, true))
                return true;
            var key = (font.GetEntityId(), text);
            if (!drawable.TryGetValue(key, out bool can))
                drawable[key] = can = Probe(font, text);
            return can;
#endif
        }

        /// <summary>Sets the text of a label, with the font of its script when it needs shaping and its own font again when not.</summary>
        internal static void SetText(TMP_Text label, string text)
        {
            CheckLineBreaking();
#if UNITY_6000_7_OR_NEWER
            if (NeedsShaping(text) && CanDraw(label.font, text) && scriptFonts.TryGetValue(ScriptOf(text), out var scriptFont) && scriptFont != null)
            {
                if (!ownFonts.TryGetValue(label, out _))
                    ownFonts.Add(label, new Own { font = label.font, material = label.fontSharedMaterial, alignment = label.verticalAlignment });
                // A device font has no Latin letters (the game's name): they come from the label's own font. The first one
                // counts, Unity reads the list once.
                if (scriptFont.atlasPopulationMode == AtlasPopulationMode.DynamicOS && label.font != scriptFont
                    && (scriptFont.fallbackFontAssetTable == null || scriptFont.fallbackFontAssetTable.Count == 0))
                    scriptFont.fallbackFontAssetTable = new List<TMP_FontAsset> { label.font };
                label.font = scriptFont;
                // Aligned to capital letters, which these scripts do not have, the text sits too high.
                if (label.verticalAlignment == VerticalAlignmentOptions.Capline)
                    label.verticalAlignment = VerticalAlignmentOptions.Middle;
                label.enableAdvancedText = true;
            }
            else if (ownFonts.TryGetValue(label, out var own))
            {
                label.enableAdvancedText = false;
                label.font = own.font;
                label.fontSharedMaterial = own.material;
                label.verticalAlignment = own.alignment;
                ownFonts.Remove(label);
            }
#endif
            label.text = text;
        }

#if UNITY_6000_7_OR_NEWER
        // TextMeshPro has no public "can the device draw this": lay the text out once in a hidden label and look at it.
        private static bool Probe(TMP_FontAsset font, string text)
        {
            var probe = new GameObject("BaseTextProbe") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var label = probe.AddComponent<TextMeshPro>();
                label.font = font;
                label.richText = false;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                string plain = Regex.Replace(text, "<[^>]*>", "").Replace("\n", " ");
                label.text = plain;
                label.ForceMeshUpdate(true, true);
                var shown = label.textInfo.characterInfo.Take(label.textInfo.characterCount).ToArray();
                // A character no font has is replaced by a box.
                var characters = shown.Select(c => c.character).ToHashSet();
                if (plain.Any(c => !char.IsWhiteSpace(c) && !characters.Contains(c)))
                    return false;
                char script = ScriptOf(plain);
                if (script != 0)
                    scriptFonts[script] = shown.First(c => ScriptOf(c.character.ToString()) == script).fontAsset;
                return true;
            }
            finally
            {
                if (Application.isPlaying)
                    Object.Destroy(probe);
                else
                    Object.DestroyImmediate(probe);
            }
        }
#endif
    }
}
