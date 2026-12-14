using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Base.Setup
{
    /// <summary>One purchase button of the game (an IAPButtonExtent in a prefab or a scene) and the rewards it holds itself.</summary>
    internal class IapButtonUse
    {
        public string path;
        public string objectName;
        public string productId;
        public List<Reward> rewards = new List<Reward>();

        /// <summary>The rewards as one comparable text ("" = none).</summary>
        public string RewardsKey => HubIap.RewardsKey(rewards);
    }

    /// <summary>
    /// Finds the game's purchase buttons, so that IAP Config can compare them with IAPSettings: the prefabs of Assets
    /// and the open scenes; ScanAll also opens the scenes of the Build Settings (additively, then closes them).
    /// </summary>
    internal static class IapButtonScan
    {
        private static List<IapButtonUse> cache;

        /// <summary>The last scan read the scenes of the Build Settings too.</summary>
        public static bool HasBuildScenes { get; private set; }

        /// <summary>Unity's own codeless IAP components found by the last scan: they read IAPProductCatalog.json.</summary>
        public static int CodelessCount { get; private set; }

        /// <summary>
        /// Buttons of the last scan that carry a Unity codeless IAP component next to IAPButtonExtent ("file: object"):
        /// one click starts two purchase flows.
        /// </summary>
        public static List<string> CodelessOnButtons { get; private set; } = new List<string>();

        /// <summary>
        /// Product ids of the last scan that sit on a component which is not an IAPButtonExtent (Unity's codeless button,
        /// an old game's own purchase button): any serialized text field named "productId".
        /// </summary>
        public static List<string> OtherProductIds { get; private set; } = new List<string>();

        static IapButtonScan()
        {
            EditorApplication.projectChanged += () => cache = null;
        }

        /// <summary>The buttons of the prefabs and the open scenes (cached until the project changes).</summary>
        public static List<IapButtonUse> Buttons => cache ?? (cache = Find(false));

        /// <summary>Scans again, with the scenes of the Build Settings.</summary>
        public static List<IapButtonUse> ScanAll() => cache = Find(true);

#if USE_IN_APP_PURCHASE
        // What one button was when it was read: a scene's objects are gone once the scene is closed again.
        private class Found
        {
            public IapButtonUse use;
            public Object self;     // the button when it lives in a prefab asset, null in a scene
            public Object source;   // the prefab button it is an instance of, or null
        }

        private static List<IapButtonUse> Find(bool withBuildScenes)
        {
            var found = new List<Found>();
            int codeless = 0;
            CodelessOnButtons = new List<string>();
            OtherProductIds = new List<string>();

            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Where(MentionsProduct))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                    Collect(new[] { prefab }, path, true, found, ref codeless);
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded)
                    Collect(scene.GetRootGameObjects(), scene.path, false, found, ref codeless);
            }

            bool openScenes = withBuildScenes && !EditorApplication.isPlayingOrWillChangePlaymode;
            if (openScenes)
                foreach (string path in EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).Where(File.Exists).Where(MentionsProduct))
                {
                    if (SceneManager.GetSceneByPath(path).isLoaded)
                        continue;
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    Collect(scene.GetRootGameObjects(), path, false, found, ref codeless);
                    EditorSceneManager.CloseScene(scene, true);
                }

            // A prefab that is placed somewhere is a template: its instances are the real buttons.
            var templates = new HashSet<Object>(found.Select(x => x.source).Where(x => x != null));
            HasBuildScenes = openScenes;
            CodelessCount = codeless;
            return found.Where(x => (x.self == null || !templates.Contains(x.self)) && x.use.productId.Length > 0).Select(x => x.use).ToList();
        }

        // Cheap filter before loading: a button (or an override of one) always writes "productId" in the file.
        private static bool MentionsProduct(string path) => File.ReadAllText(path).Contains("productId");

        private static void Collect(IEnumerable<GameObject> roots, string path, bool isAsset, List<Found> found, ref int codeless)
        {
            foreach (var root in roots)
            {
                foreach (var button in root.GetComponentsInChildren<IAPButtonExtent>(true))
                {
                    if (button.GetComponents<MonoBehaviour>().Any(x => x != null && IsCodeless(x)))
                        CodelessOnButtons.Add(path + ": " + button.name);
                    found.Add(new Found
                    {
                        self = isAsset ? button : null,
                        source = PrefabUtility.GetCorrespondingObjectFromSource(button),
                        use = new IapButtonUse
                        {
                            path = path,
                            objectName = button.name,
                            productId = (button.productId ?? "").Trim(),
                            rewards = (button.rewards ?? new List<IAPButtonExtent.IAPReward>()).Where(r => r != null)
                                .Select(r => new Reward { type = r.type, amount = r.value }).ToList(),
                        },
                    });
                }
                codeless += root.GetComponentsInChildren<MonoBehaviour>(true).Count(x => x != null && IsCodeless(x));
                foreach (var other in root.GetComponentsInChildren<MonoBehaviour>(true).Where(x => x != null && !(x is IAPButtonExtent)))
                {
                    var id = new SerializedObject(other).FindProperty("productId");
                    if (id != null && id.propertyType == SerializedPropertyType.String && !string.IsNullOrWhiteSpace(id.stringValue)
                        && !OtherProductIds.Contains(id.stringValue.Trim()))
                        OtherProductIds.Add(id.stringValue.Trim());
                }
            }
        }

        /// <summary>
        /// Writes the rewards of IAPSettings into the own list of every IAPButtonExtent with the same product id: the
        /// prefabs of Assets, the open scenes (left unsaved, with Undo) and the other scenes of the Build Settings
        /// (saved). Returns how many buttons changed.
        /// </summary>
        public static int SetButtons(IAPSettings settings)
        {
            settings.LinkSales();
            int changed = 0;
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Where(MentionsProduct))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                int inPrefab = prefab != null ? SetButtons(settings, new[] { prefab }) : 0;
                if (inPrefab > 0)
                    PrefabUtility.SavePrefabAsset(prefab);
                changed += inPrefab;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                int inScene = scene.isLoaded ? SetButtons(settings, scene.GetRootGameObjects()) : 0;
                if (inScene > 0)
                    EditorSceneManager.MarkSceneDirty(scene);
                changed += inScene;
            }

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                foreach (string path in EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).Where(File.Exists).Where(MentionsProduct))
                {
                    if (SceneManager.GetSceneByPath(path).isLoaded)
                        continue;
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    int inScene = SetButtons(settings, scene.GetRootGameObjects());
                    if (inScene > 0)
                        EditorSceneManager.SaveScene(scene);
                    EditorSceneManager.CloseScene(scene, true);
                    changed += inScene;
                }
            cache = null;
            return changed;
        }

        private static int SetButtons(IAPSettings settings, IEnumerable<GameObject> roots)
        {
            int changed = 0;
            foreach (var button in roots.SelectMany(x => x.GetComponentsInChildren<IAPButtonExtent>(true)))
            {
                var product = settings.FindProduct((button.productId ?? "").Trim());
                if (product == null)
                    continue;
                var rewards = product.Rewards.Where(x => x != null).ToList();
                var own = (button.rewards ?? new List<IAPButtonExtent.IAPReward>()).Where(x => x != null)
                    .Select(x => new Reward { type = x.type, amount = x.value }).ToList();
                if (HubIap.ButtonKey(own) == HubIap.ButtonKey(rewards) && own.Count == (button.rewards?.Count ?? 0))
                    continue;
                var so = new SerializedObject(button);
                var list = so.FindProperty("rewards");
                list.arraySize = rewards.Count;
                for (int i = 0; i < rewards.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).FindPropertyRelative("type").intValue = (int)rewards[i].type;
                    list.GetArrayElementAtIndex(i).FindPropertyRelative("value").intValue = rewards[i].amount;
                }
                so.ApplyModifiedProperties();
                changed++;
            }
            return changed;
        }

        private static bool IsCodeless(MonoBehaviour component) => component.GetType().FullName.StartsWith("UnityEngine.Purchasing.");
#else
        private static List<IapButtonUse> Find(bool withBuildScenes) => new List<IapButtonUse>();

        /// <summary>Without com.unity.purchasing there is no purchase button.</summary>
        public static int SetButtons(IAPSettings settings) => 0;
#endif
    }
}
