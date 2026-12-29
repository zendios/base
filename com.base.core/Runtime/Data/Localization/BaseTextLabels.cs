using UnityEngine;
#if USE_UNITY_LOCALIZATION
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
#endif

namespace Base
{
    /// <summary>Keeps the labels under this object that show one of Base's sentences in the game's language.</summary>
    public class BaseTextLabels : MonoBehaviour
    {
        /// <summary>Adds the component to a Base popup or banner (once).</summary>
        public static void AddTo(GameObject root)
        {
            if (root != null && root.GetComponent<BaseTextLabels>() == null)
                root.AddComponent<BaseTextLabels>();
        }

        private void OnEnable()
        {
            BaseTexts.OnLanguageChanged += Translate;
#if USE_UNITY_LOCALIZATION
            if (LocalizationSettings.HasSettings)
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
#endif
            Translate();
        }

        private void OnDisable()
        {
            BaseTexts.OnLanguageChanged -= Translate;
#if USE_UNITY_LOCALIZATION
            if (LocalizationSettings.HasSettings)
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
#endif
        }

#if USE_UNITY_LOCALIZATION
        private void OnLocaleChanged(Locale locale) => Translate();
#endif

        private void Translate() => BaseTexts.Translate(gameObject);
    }
}
