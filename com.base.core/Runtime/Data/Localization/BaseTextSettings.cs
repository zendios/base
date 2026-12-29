using System;
using System.Collections.Generic;
using UnityEngine;

namespace Base
{
    /// <summary>
    /// The game's languages and its own wording of Base's sentences (Assets/Resources/BaseTextSettings.asset, edited in
    /// Base > Hub > Texts). Without it the game is English only and shows Base's texts.
    /// </summary>
    public class BaseTextSettings : ScriptableObject
    {
        public const string ResourcePath = "BaseTextSettings";

        /// <summary>One sentence the game words differently, in one language.</summary>
        [Serializable]
        public class Entry
        {
            public BaseText id;
            public string language;
            public string text;
        }

        [Tooltip("Languages the game itself is translated to (codes: en, vi, pt...). The device's language is used only when it is here.")]
        public List<string> languages = new List<string> { BaseTexts.English };
        [Tooltip("Texts that replace Base's.")]
        public List<Entry> texts = new List<Entry>();

        /// <summary>The game's own text, or null = Base's.</summary>
        public string Find(BaseText id, string language)
        {
            var entry = texts.Find(e => e.id == id && e.language == language);
            return string.IsNullOrWhiteSpace(entry?.text) ? null : entry.text;
        }
    }
}
