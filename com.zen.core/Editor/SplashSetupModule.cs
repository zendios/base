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
    /// DataManager: the fix moves them into the GameDatasConfig (saves are by asset name, they keep their values). Create copies Core's template (Templates~, portrait or landscape from the Player Settings) to
    /// Assets/Scenes; from then on the scene is the game's.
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
                return Path.Combine(info != null ? info.resolvedPath : "Packages/com.zen.core", "Templates~");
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

            string foreign = ForeignConfigPath();
            if (foreign != null)
            {
                yield return new SetupIssue
                {
                    title = "GameDatasConfig is not a Base GameDatasConfigBase",
                    message = $"{foreign} is the game's own class: derive it from Base.GameDatasConfigBase (its fields stay, " +
                              "the ItemDatas list comes with the base class), then run Setup again.",
                    type = MessageType.Error,
                };
                yield break;
            }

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
                    message = $"The game's static data live in one asset, {DefaultConfigPath}, that the DataManager of " +
                              $"{Path.GetFileName(splash)} points to.{moved}",
                    fixLabel = "Set up",
                    fix = () => SetUpConfig(splash),
                };
            }

            var missing = MissingItemDatas(splash);
            if (missing.Count > 0)
                yield return new SetupIssue
                {
                    message = $"ItemDatas not in the GameDatasConfig: {string.Join(", ", missing.Select(Path.GetFileNameWithoutExtension))}. " +
                              "The DataManager loads the save in the Splash, so their saved values (owned, counts) would be lost.",
                    fixLabel = "Register",
                    fix = () => AddToConfig(missing),
                };
        }

        private const string DefaultConfigPath = "Assets/Resources/" + GameDatasConfigBase.ResourcePath + ".asset";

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

            Directory.CreateDirectory(Path.GetDirectoryName(DefaultConfigPath));
            var config = ScriptableObject.CreateInstance<GameDatasConfigBase>();
            AssetDatabase.CreateAsset(config, DefaultConfigPath);
            Debug.Log($"[Base Setup] {DefaultConfigPath} created: the game's static data.");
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
                .Select(n => AssetDatabase.AssetPathToGUID($"Packages/com.zen.ads/Runtime/Ads/Prefabs/{n}.prefab"))
                .Any(guid => !string.IsNullOrEmpty(guid) && text.Contains(guid));
            return hasAds ? scenes[0].path : null;
        }

        private static void CreateSplash()
        {
            var orientation = PlayerSettings.defaultInterfaceOrientation;
            bool portrait = orientation == UIOrientation.Portrait || orientation == UIOrientation.PortraitUpsideDown;
            string name = portrait ? "00_SplashScreen_Portrait.unity" : "00_SplashScreen.unity";
            string target = $"{ScenesFolder}/{name}";
            if (!File.Exists(target))
            {
                Directory.CreateDirectory(ScenesFolder);
                File.Copy(Path.Combine(TemplatesFolder, name), target);   // no .meta: the scene gets the game's own GUID
                AssetDatabase.ImportAsset(target);
            }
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
