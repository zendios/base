using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Base.Setup
{
    /// <summary>
    /// Base > Hub > Setup: the Splash every game needs at Build Settings index 0 (ATT, data, UMP, Firebase, ads, then the
    /// game's scene), and the game's static data in one asset, Resources/GameDatasConfig, that its DataManager points to
    /// (the data loads there, before any other scene). Games set up before 1.9.0 listed their ItemDatas on the
    /// DataManager: the fix moves them into the GameDatasConfig (saves are by asset name, they keep their values). A game
    /// with its own Resources/GameDatasConfig keeps it; Base's config then goes to Assets/Settings. Create copies Core's
    /// template (Templates~, portrait or landscape from the Player Settings) to Assets/Scenes; from then on the scene is
    /// the game's. A Splash whose ads prefab does not match the orientation is a warning; Replace swaps the template in.
    /// </summary>
    internal class SplashSetupModule : ISetupModule
    {
        public string Name => "Splash";
        public int Order => 1;

        private const string ScenesFolder = "Assets/Scenes";

        private static string TemplatesFolder
        {
            get
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SplashSetupModule).Assembly);
                return Path.Combine(info != null ? info.resolvedPath : "Packages/com.base.core", "Templates~");
            }
        }

        public IEnumerable<SetupIssue> Check()
        {
            string splash = SplashPath();
            if (splash == null)
            {
                yield return new SetupIssue
                {
                    title = "No Splash scene at Build Settings index 0",
                    message = "The Splash (ADsManager, DataManager, GameStateManager, IAPManager, Firebase, AudioManager) starts every game: " +
                              "ATT, data, UMP, Firebase and ads, then it loads build index 1. Create copies Base's template to " +
                              ScenesFolder + " and puts it first in the Build Settings.",
                    type = MessageType.Error,
                    fixLabel = "Create",
                    fix = CreateSplash,
                };
                yield break;
            }

            bool portrait = IsPortraitGame();
            bool? splashPortrait = SplashIsPortrait(splash);
            if (splashPortrait.HasValue && splashPortrait.Value != portrait)
            {
                string want = portrait ? "portrait" : "landscape";
                yield return new SetupIssue
                {
                    title = $"The Splash is {(splashPortrait.Value ? "portrait" : "landscape")}, the game is {want}",
                    message = $"{Path.GetFileName(splash)} holds the {(splashPortrait.Value ? "ADsManager_Portrait" : "ADsManager")} prefab; " +
                              $"the Player Settings allow only {want} orientations. Replace puts Base's {want} template " +
                              $"({TemplateName(portrait)}) at Build Settings index 0 and carries over the DataManager's " +
                              "GameDatasConfig, ItemDatas and build code. Other changes made on the old Splash are not " +
                              "copied: the old scene stays on disk, out of the Build Settings, to compare.",
                    type = MessageType.Warning,
                    fixLabel = "Replace",
                    fix = () => ReplaceSplash(splash),
                };
            }

            string foreign = ForeignConfigPath();
            if (foreign != null)
                yield return new SetupIssue
                {
                    title = "The game has its own GameDatasConfig",
                    message = $"{foreign} is the game's own class, left as it is. Base keeps its ItemDatas list in " +
                              $"{OwnConfigPath}. Optional: derive the game's class from Base.GameDatasConfigBase to have one asset.",
                    type = MessageType.Info,
                };

            string config = ConfigPath();
            var splashDeps = AssetDatabase.GetDependencies(splash, true);
            var inConfig = config != null ? new HashSet<string>(AssetDatabase.GetDependencies(config, true)) : new HashSet<string>();
            var listedOnManager = splashDeps.Where(IsItemDatas).Where(path => !inConfig.Contains(path)).ToList();
            bool pointed = config != null && splashDeps.Contains(config);
            if (config == null || listedOnManager.Count > 0 || !pointed)
            {
                string moved = listedOnManager.Count > 0
                    ? $" Moves {string.Join(", ", listedOnManager.Select(Path.GetFileNameWithoutExtension))} from the DataManager into it (saved values kept)."
                    : "";
                yield return new SetupIssue
                {
                    title = config == null ? "No GameDatasConfig" : "DataManager not on the GameDatasConfig",
                    message = $"The ItemDatas Base saves live in one asset, {NewConfigPath()}, that the DataManager of " +
                              $"{Path.GetFileName(splash)} points to.{moved}",
                    fixLabel = "Set up",
                    fix = () => SetUpConfig(splash),
                };
            }

            var missing = MissingItemDatas(splash);
            if (missing.Count > 0)
                yield return new SetupIssue
                {
                    title = "ItemDatas no asset uses",
                    message = $"{string.Join(", ", missing.Select(Path.GetFileNameWithoutExtension))}: not in the GameDatasConfig, " +
                              "so Base does not load or save them. Register one only if the game reads it (DataManager.Get<T>()); " +
                              "values saved before under the same asset name come back.",
                    type = MessageType.Info,
                    fixLabel = "Register",
                    fix = () => AddToConfig(missing),
                };
        }

        private const string DefaultConfigPath = "Assets/Resources/" + GameDatasConfigBase.ResourcePath + ".asset";

        // Where Base creates its config when the game already has its own Resources/GameDatasConfig: outside Resources,
        // the DataManager points to it.
        private const string OwnConfigPath = "Assets/Settings/Base" + GameDatasConfigBase.ResourcePath + ".asset";

        private static string NewConfigPath() => ConfigPath() ?? (ForeignConfigPath() != null ? OwnConfigPath : DefaultConfigPath);

        private static bool IsItemDatas(string path) => AssetDatabase.LoadMainAssetAtPath(path) is IItemDatas;

        // The game's GameDatasConfig under Assets: the one Resources.Load finds first, else any.
        private static string ConfigPath()
        {
            var paths = AssetDatabase.FindAssets("t:" + nameof(GameDatasConfigBase), new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToList();
            return paths.FirstOrDefault(IsAtResourcePath) ?? paths.FirstOrDefault();
        }

        // Resources/GameDatasConfig of another type (a game's own config not derived from Base's): Resources.Load would
        // not find it as a GameDatasConfigBase, and a second asset at the same path would be ambiguous.
        private static string ForeignConfigPath() =>
            AssetDatabase.FindAssets(GameDatasConfigBase.ResourcePath + " t:ScriptableObject", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(path => IsAtResourcePath(path) && !(AssetDatabase.LoadMainAssetAtPath(path) is GameDatasConfigBase));

        private static bool IsAtResourcePath(string path) =>
            path.Replace('\\', '/').Contains("/Resources/")
            && Path.GetFileNameWithoutExtension(path) == GameDatasConfigBase.ResourcePath;

        private static GameDatasConfigBase LoadOrCreateConfig()
        {
            string path = ConfigPath();
            if (path != null)
                return AssetDatabase.LoadAssetAtPath<GameDatasConfigBase>(path);

            path = NewConfigPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var config = ScriptableObject.CreateInstance<GameDatasConfigBase>();
            AssetDatabase.CreateAsset(config, path);
            Debug.Log($"[Base Setup] {path} created: the ItemDatas Base saves.");
            return config;
        }

        // Adds the assets to the config's itemDatas list (each once).
        private static void AddToConfig(GameDatasConfigBase config, IEnumerable<Object> assets)
        {
            var so = new SerializedObject(config);
            var list = so.FindProperty("itemDatas");
            var present = new HashSet<Object>(Enumerable.Range(0, list.arraySize)
                .Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue));
            foreach (var asset in assets.Where(a => a != null && present.Add(a)))
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = asset;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
        }

        private static void AddToConfig(List<string> paths)
        {
            AddToConfig(LoadOrCreateConfig(), paths.Select(AssetDatabase.LoadMainAssetAtPath));
            Debug.Log($"[Base Setup] {paths.Count} ItemDatas added to the GameDatasConfig.");
        }

        // Creates the config if needed, moves the DataManager's old itemDatas list into it and points the DataManager to it.
        private static void SetUpConfig(string splash)
        {
            if (HasUnsavedChanges(splash))
                return;

            var config = LoadOrCreateConfig();
            bool wasOpen = EditorSceneManager.GetSceneByPath(splash).isLoaded;
            var scene = EditorSceneManager.OpenScene(splash, OpenSceneMode.Additive);
            var manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DataManager>(true)).FirstOrDefault();
            if (manager != null)
            {
                var so = new SerializedObject(manager);
                var legacy = so.FindProperty("itemDatas");
                var moved = Enumerable.Range(0, legacy.arraySize)
                    .Select(i => legacy.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Where(a => a != null)
                    .ToList();
                AddToConfig(config, moved);
                legacy.ClearArray();
                so.FindProperty("gameDatasConfig").objectReferenceValue = config;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[Base Setup] The DataManager of {splash} points to {AssetDatabase.GetAssetPath(config)}; " +
                          $"{moved.Count} ItemDatas moved there.");
            }
            else
            {
                Debug.LogError($"[Base Setup] No DataManager in {splash}.");
            }
            if (!wasOpen)
                EditorSceneManager.CloseScene(scene, true);
        }

        // Build index 0 when it holds an ADsManager (AdSplash), else null.
        private static string SplashPath()
        {
            var scenes = EditorBuildSettings.scenes;
            if (scenes.Length == 0 || !File.Exists(scenes[0].path))
                return null;
            string text = File.ReadAllText(scenes[0].path);
            bool hasAds = new[] { "ADsManager", "ADsManager_Portrait" }
                .Select(n => AssetDatabase.AssetPathToGUID($"Packages/com.base.core/Runtime/Ads/Prefabs/{n}.prefab"))
                .Any(guid => !string.IsNullOrEmpty(guid) && text.Contains(guid));
            return hasAds ? scenes[0].path : null;
        }

        /// <summary>
        /// Portrait when the default orientation is portrait, or when it is Auto Rotation with only portrait
        /// orientations allowed (V98, Z02, Z03: AutoRotation + Portrait only were read as landscape before 1.9.2).
        /// </summary>
        internal static bool IsPortraitGame()
        {
            switch (PlayerSettings.defaultInterfaceOrientation)
            {
                case UIOrientation.Portrait:
                case UIOrientation.PortraitUpsideDown:
                    return true;
                case UIOrientation.AutoRotation:
                    bool anyPortrait = PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown;
                    bool anyLandscape = PlayerSettings.allowedAutorotateToLandscapeLeft || PlayerSettings.allowedAutorotateToLandscapeRight;
                    return anyPortrait && !anyLandscape;
                default:
                    return false;
            }
        }

        internal static string TemplateName(bool portrait) => portrait ? "00_SplashScreen_Portrait.unity" : "00_SplashScreen.unity";

        /// <summary>True / false from the ads prefab the Splash holds (ADsManager_Portrait / ADsManager); null if neither.</summary>
        internal static bool? SplashIsPortrait(string scenePath)
        {
            string text = File.ReadAllText(scenePath);
            bool Has(string prefab)
            {
                string guid = AssetDatabase.AssetPathToGUID($"Packages/com.base.core/Runtime/Ads/Prefabs/{prefab}.prefab");
                return !string.IsNullOrEmpty(guid) && text.Contains(guid);
            }
            if (Has("ADsManager_Portrait")) return true;
            if (Has("ADsManager")) return false;
            return null;
        }

        // The DataManager fields a game sets on its Splash: Replace carries them to the new template.
        private static readonly string[] DataManagerFields = { "gameDatasConfig", "itemDatas", "bundleVersion" };

        // Swaps a Splash of the wrong orientation for Base's template. The DataManager keeps the game's GameDatasConfig,
        // old ItemDatas list and build code; the old scene stays on disk, out of the Build Settings.
        internal static void ReplaceSplash(string oldSplash)
        {
            string target = $"{ScenesFolder}/{TemplateName(IsPortraitGame())}";
            if (HasUnsavedChanges(oldSplash) || HasUnsavedChanges(target))
                return;

            var old = OpenForEdit(oldSplash, out bool oldWasOpen);
            var from = DataManagerIn(old);
            var source = from != null ? new SerializedObject(from) : null;

            CopyTemplate(IsPortraitGame());
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != target && s.path != oldSplash).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(target, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            var scene = OpenForEdit(target, out bool targetWasOpen);
            try
            {
                var to = DataManagerIn(scene);
                if (to != null)
                {
                    var so = new SerializedObject(to);
                    if (source != null)
                        foreach (var field in DataManagerFields)
                            so.CopyFromSerializedProperty(source.FindProperty(field));
                    if (so.FindProperty("bundleVersion").intValue <= 0)
                        so.FindProperty("bundleVersion").intValue = PlayerSettings.Android.bundleVersionCode;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (!targetWasOpen)
                    EditorSceneManager.CloseScene(scene, true);
                if (!oldWasOpen)
                    EditorSceneManager.CloseScene(old, true);
            }
            Debug.Log($"[Base Setup] Splash replaced: {target} at Build Settings index 0, with the DataManager settings of " +
                      $"{oldSplash}. The old scene is kept, out of the Build Settings: compare, then delete it.");
        }

        private static UnityEngine.SceneManagement.Scene OpenForEdit(string path, out bool wasOpen)
        {
            var scene = EditorSceneManager.GetSceneByPath(path);
            wasOpen = scene.isLoaded;
            return wasOpen ? scene : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static DataManager DataManagerIn(UnityEngine.SceneManagement.Scene scene) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DataManager>(true)).FirstOrDefault();

        // A Setup fix saves the scene it changes: it does not run on a scene with unsaved changes of the user's.
        private static bool HasUnsavedChanges(string scenePath)
        {
            var scene = EditorSceneManager.GetSceneByPath(scenePath);
            if (!scene.isLoaded || !scene.isDirty)
                return false;
            EditorUtility.DisplayDialog("Base Setup",
                $"{Path.GetFileName(scenePath)} has unsaved changes. Save or discard them, then run the fix again.", "OK");
            return true;
        }

        private static string CopyTemplate(bool portrait)
        {
            string target = $"{ScenesFolder}/{TemplateName(portrait)}";
            if (!File.Exists(target))
            {
                Directory.CreateDirectory(ScenesFolder);
                File.Copy(Path.Combine(TemplatesFolder, TemplateName(portrait)), target);   // no .meta: the scene gets the game's own GUID
                AssetDatabase.ImportAsset(target);
            }
            return target;
        }

        private static void CreateSplash()
        {
            string target = CopyTemplate(IsPortraitGame());
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != target).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(target, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log($"[Base Setup] {target} is the Splash (Build Settings index 0); the game's scene goes at index 1.");
        }

        // ItemDatas assets under Assets that no other asset holds: not in the GameDatasConfig list, not in a field of the
        // game's own data (a catalogue the game loads and saves itself would be saved twice), not on the Splash's
        // DataManager (the old list, moved by Set up).
        private static List<string> MissingItemDatas(string splash)
        {
            var assets = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToList();
            var itemDatas = assets.Where(IsItemDatas).ToList();
            var held = new HashSet<string>(AssetDatabase.GetDependencies(assets.Except(itemDatas).ToArray(), false));
            held.UnionWith(AssetDatabase.GetDependencies(splash, true));
            return itemDatas.Where(path => !held.Contains(path)).ToList();
        }
    }
}
