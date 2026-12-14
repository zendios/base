#if UNITY_EDITOR && USE_IN_APP_PURCHASE
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Base
{
    [CustomEditor(typeof(IAPButtonExtent))]
    public class IAPButtonExtentEditor : Editor
    {
        private const string kNoProduct = "<None>";
        private readonly List<string> m_ValidIDs = new List<string>();
        private SerializedProperty m_ProductIDProperty;

        public void OnEnable()
        {
            OnEnableInternal();
        }

        public override void OnInspectorGUI()
        {
            OnInspectorGuiInternal();
        }

        protected void OnEnableInternal()
        {
            m_ProductIDProperty = serializedObject.FindProperty("productId");
        }

        protected void OnInspectorGuiInternal()
        {
            var iapButton = (IAPButtonExtent)target;
            DrawProductIdDropDown(iapButton, iapButton.productId);

            base.OnInspectorGUI();
        }

        void DrawProductIdDropDown(IAPButtonExtent iapButton, string productId)
        {
            serializedObject.Update();

            if (iapButton != null)
            {
                EditorGUILayout.LabelField(new GUIContent("Product ID:", "Select a product of IAPSettings (Base > Hub > IAP Config)."));
                LoadProductIdsFromCodelessCatalog();
                m_ProductIDProperty.stringValue = GetCurrentlySelectedProduct(productId);

                if (GUILayout.Button("IAP Config..."))
                {
                    Setup.BaseHub.Open("IAP Config");
                }

                var settings = IAPSettings.Instance;
                var declared = settings != null ? settings.FindProduct(productId) : null;
                if (declared != null && declared.Rewards.Count > 0)
                    EditorGUILayout.HelpBox($"Grants (IAPSettings): {declared.Describe()}. The Rewards list below is not used (IAP Config > Set Data To Buttons makes it show the same).", MessageType.Info);
                else if (settings != null && settings.HasProducts && !string.IsNullOrEmpty(productId))
                    EditorGUILayout.HelpBox(declared == null
                        ? "This product is not in IAPSettings: the store does not get it (IAP Config > Add)."
                        : "The product has no rewards in IAPSettings: the Rewards list below is granted (IAP Config > Get Data From Buttons).", MessageType.Warning);
            }

            serializedObject.ApplyModifiedProperties();
        }

        void LoadProductIdsFromCodelessCatalog()
        {
            m_ValidIDs.Clear();
            m_ValidIDs.Add(kNoProduct);

            // The products of IAPSettings; a game that has none there yet still lists its old catalog.
            var settings = IAPSettings.Instance;
            if (settings != null && settings.HasProducts)
            {
                foreach (var (id, _) in settings.StoreProducts())
                    m_ValidIDs.Add(id);
                return;
            }

            var catalog = ProductCatalog.LoadDefaultCatalog();
            if (catalog != null && catalog.allProducts != null)
            {
                foreach (var product in catalog.allProducts)
                {
                    m_ValidIDs.Add(product.id);
                }
            }
        }

        string GetCurrentlySelectedProduct(string productId)
        {
            var currentIndex = string.IsNullOrEmpty(productId) ? 0 : m_ValidIDs.IndexOf(productId);
            if (currentIndex < 0)
            {
                // Preserve current productId string if not yet found in valid IDs list
                return productId;
            }

            var newIndex = EditorGUILayout.Popup(currentIndex, m_ValidIDs.ToArray());
            return newIndex > 0 && newIndex < m_ValidIDs.Count ? m_ValidIDs[newIndex] : string.Empty;
        }
    }
}
#endif