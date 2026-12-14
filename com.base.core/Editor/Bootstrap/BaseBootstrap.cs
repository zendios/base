using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Networking;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Base.Core.Tests.Editor")]

namespace Base.Bootstrap
{
    /// <summary>
    /// Base needs DOTween. Base's assemblies (Base.Core, Base.Core.Editor, Base.dll, Base.Editor.dll) only compile when
    /// the DOTWEEN symbol is set, so a project without DOTween has no compile errors; this editor-only assembly has no
    /// dependency and always runs:
    ///  - DOTween (free or Pro) in the project but no DOTWEEN symbol (old project, or DOTween not set up yet): adds it;
    ///  - no DOTween: offers to download the latest free DOTween from its official site (dotween.demigiant.com) and
    ///    import it, then adds the symbol. DOTween Pro is imported by hand from the Asset Store instead.
    /// It also catches the one state Base cannot recover from on its own: the package next to the old Assets/Base copy
    /// (same GUIDs: Unity ignores the package's files, Base.Core and the Hub never compile). LegacyBase() says so and
    /// offers the way out (UpgradeOldGame.md, or Base out of manifest.json again).
    /// </summary>
    [InitializeOnLoad]
    internal static class BaseBootstrap
    {
        private const string Symbol = "DOTWEEN";
        private const string DownloadPage = "https://dotween.demigiant.com/download.php";
        private const string ProStoreUrl = "https://assetstore.unity.com/packages/tools/visual-scripting/dotween-pro-32416";
        private const string SkipKey = "Base.Bootstrap.SkipDotween";
        private const string ConfigureKey = "Base.Bootstrap.ConfigureDotween";
        private const string DotweenSettingsPath = "Assets/Resources/DOTweenSettings.asset";

        static BaseBootstrap()
        {
            EdmDefaults();   // now, before EDM4U (Android Resolver) loads and asks
            RemoveOldPackages();
            if (Application.isBatchMode)
                LegacyBase();   // the log line at least: delayCall may not run under -quit
            EditorApplication.delayCall += Check;
        }

        private const string LegacyKey = "Base.Bootstrap.LegacyAsked";
        private const string UpgradeDoc = "https://github.com/zendios/base/blob/main/com.base.core/Documentation~/UpgradeOldGame.md";

        /// <summary>
        /// The old Assets/Base (package.json "base" / "com.zen.base", or files sharing a GUID with this package) next to the
        /// package: Unity keeps the Assets owner of every shared GUID and ignores the package's copy, so Base does not
        /// compile and the Hub (with Setup > Old installs) is unreachable. True when found: logged every reload, the dialog
        /// once per session: open UpgradeOldGame.md, or take the two Base packages out of manifest.json (the project
        /// compiles as before the install).
        /// </summary>
        private static bool LegacyBase()
        {
            const string folder = "Assets/Base";
            if (!Directory.Exists(folder))
                return false;
            try
            {
                string json = Path.Combine(folder, "package.json");
                bool oldBase = File.Exists(json) && Regex.IsMatch(File.ReadAllText(json), "\"name\"\\s*:\\s*\"(base|com\\.zen\\.base)\"");
                int shared = SharedGuids(folder);
                if (!oldBase && shared == 0)
                    return false;   // a game folder that happens to be called Base
                string msg = $"The old Base copy is still in {folder}" + (shared > 0 ? $" ({shared} files share a GUID with the com.base.core package)" : "") +
                             ": Unity ignores the package's files with those GUIDs, so Base does not compile until Assets/Base is gone.\n\n" +
                             "Follow UpgradeOldGame.md: move the game's own files out of Assets/Base, delete the folder, then Base > Hub > Setup > Fix all. " +
                             "Or take Base out of manifest.json again (the project compiles as before the install).";
                Debug.LogError("[Base] " + msg.Replace("\n\n", " ") + " " + UpgradeDoc);
                if (Application.isBatchMode || SessionState.GetBool(LegacyKey, false))
                    return true;
                SessionState.SetBool(LegacyKey, true);
                int choice = EditorUtility.DisplayDialogComplex("Base does not compile next to Assets/Base", msg,
                    "Open UpgradeOldGame.md", "Later", "Remove Base from manifest.json");
                if (choice == 0)
                    Application.OpenURL(UpgradeDoc);
                else if (choice == 2)
                    RemoveFromManifest();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Base] Assets/Base check: " + ex.Message);
                return false;
            }
        }

        /// <summary>How many .meta files under <paramref name="folder"/> carry a GUID this package also has.</summary>
        private static int SharedGuids(string folder)
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(BaseBootstrap).Assembly);
            if (info == null || string.IsNullOrEmpty(info.resolvedPath) || !Directory.Exists(info.resolvedPath))
                return 0;
            var guidLine = new Regex(@"^guid:\s*([0-9a-fA-F]{32})");
            string Guid(string meta)
            {
                using (var r = new StreamReader(meta))
                    for (int i = 0; i < 4; i++)
                    {
                        var m = guidLine.Match(r.ReadLine() ?? "");
                        if (m.Success) return m.Groups[1].Value.ToLowerInvariant();
                    }
                return null;
            }
            var mine = new System.Collections.Generic.HashSet<string>(
                Directory.EnumerateFiles(info.resolvedPath, "*.meta", SearchOption.AllDirectories)
                    .Where(p => !p.Replace('\\', '/').Contains("~/")).Select(Guid).Where(g => g != null));
            return Directory.EnumerateFiles(folder, "*.meta", SearchOption.AllDirectories).Select(Guid).Count(g => g != null && mine.Contains(g));
        }

        /// <summary>
        /// Base was four packages named com.zen.* up to 1.9.9. Left in manifest.json next to com.base.core they bring every
        /// GUID and every class twice, so their lines are taken out (the game keeps one line, com.base.core).
        /// </summary>
        private static void RemoveOldPackages()
        {
            const string path = "Packages/manifest.json";
            string json = File.ReadAllText(path);
            string cleaned = WithoutOldPackages(json);
            if (cleaned == json)
                return;
            File.WriteAllText(path, cleaned);
            Debug.LogWarning("[Base] the old com.zen.* packages were removed from Packages/manifest.json: Base is com.base.core now (it brings com.base.adzative).");
            UnityEditor.PackageManager.Client.Resolve();
        }

        internal static string WithoutOldPackages(string manifest)
        {
            string json = Regex.Replace(manifest, "\\s*\"com\\.zen\\.(core|data|ads|plugins\\.adzative)\"\\s*:\\s*\"[^\"]*\",?", "");
            return json == manifest ? manifest : Regex.Replace(json, ",(\\s*)\\}", "$1}");
        }

        /// <summary>The two Base entries out of Packages/manifest.json (the registry stays), then a resolve: the install undone.</summary>
        private static void RemoveFromManifest()
        {
            const string path = "Packages/manifest.json";
            string json = File.ReadAllText(path);
            foreach (var name in new[] { "com.base.core", "com.base.adzative" })
                json = Regex.Replace(json, "\\s*\"" + Regex.Escape(name) + "\"\\s*:\\s*\"[^\"]*\"\\s*,?", "", RegexOptions.Multiline);
            json = Regex.Replace(json, ",(\\s*)\\}", "$1}");   // a dangling comma when the entry was the last one
            File.WriteAllText(path, json);
            Debug.Log("[Base] com.base.core and com.base.adzative removed from manifest.json (Base > Hub is gone until the next install).");
            UnityEditor.PackageManager.Client.Resolve();
        }

        /// <summary>EDM4U (Android Resolver): auto-resolution off, no "Enable Android Auto-resolution?" prompt
        /// (resolve with Assets > External Dependency Manager > Android Resolver > Resolve; Base > Hub > Setup does it).
        /// Only keys the project has not set yet: a choice made in the Android Resolver settings stays.</summary>
        private static void EdmDefaults()
        {
            try
            {
                const string path = "ProjectSettings/GvhProjectSettings.xml";
                string xml = File.Exists(path) ? File.ReadAllText(path)
                    : "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<projectSettings>\n</projectSettings>";
                bool changed = false;
                foreach (var key in new[] { "GooglePlayServices.AutoResolverEnabled", "GooglePlayServices.PromptBeforeAutoResolution" })
                {
                    if (xml.Contains($"name=\"{key}\"") || !xml.Contains("</projectSettings>")) continue;
                    xml = xml.Replace("</projectSettings>", $"  <projectSetting name=\"{key}\" value=\"False\" />\n</projectSettings>");
                    changed = true;
                }
                if (changed) File.WriteAllText(path, xml);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Base] Android Resolver settings: " + ex.Message);
            }
        }

        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string TmpImportKey = "Base.Bootstrap.TmpEssentials";

        /// <summary>
        /// TMP Essential Resources (TMP Settings, default font, shaders), imported silently when the project has none,
        /// so the "TMP Importer" window never asks. The same call as its "Import TMP Essentials" button; through
        /// reflection because this assembly has no dependency (TMP 3.x and the ugui 2.0 of Unity 6 both have it).
        /// </summary>
        private static void ImportTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath) || AssetDatabase.FindAssets("\"TMP Settings\"").Length > 0)
                return;
            if (SessionState.GetBool(TmpImportKey, false))
                return;   // imported this session: the package import is still running
            var importer = Type.GetType("TMPro.TMP_PackageResourceImporter, Unity.TextMeshPro");
            var import = importer?.GetMethod("ImportResources", BindingFlags.Public | BindingFlags.Static);
            if (import == null)
                return;   // no TextMeshPro in the project yet
            SessionState.SetBool(TmpImportKey, true);
            try
            {
                import.Invoke(null, new object[] { true, false, false });   // essentials, no examples, not interactive
                Debug.Log("[Base] TMP Essential Resources imported (TextMesh Pro settings, default font and shaders).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Base] TMP Essential Resources not imported (Window > TextMeshPro > Import TMP Essential Resources): "
                                 + (ex.InnerException ?? ex).Message);
            }
        }

        private static bool HasDotween =>
            AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "DOTween")
            || AssetDatabase.FindAssets("DOTween t:DefaultAsset").Select(AssetDatabase.GUIDToAssetPath).Any(p => p.EndsWith("/DOTween.dll"));

        private static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
                return;
            if (LegacyBase())
                return;   // nothing else to set up until the old Assets/Base is gone
            ImportTmpEssentials();
            CheckAdmob();
            CheckSdkSymbols();
            if (HasDotween)
            {
                AddSymbol();
                // DOTween just imported (by Base, or by hand: no DOTweenSettings yet): Base's module defaults
                if (SessionState.GetBool(ConfigureKey, false) || AssetDatabase.FindAssets("DOTweenSettings").Length == 0)
                    ConfigureDotween();
                return;
            }
            if (SessionState.GetBool(SkipKey, false))
                return;
            SessionState.SetBool(SkipKey, true);   // ask once per editor session
            int choice = EditorUtility.DisplayDialogComplex("Base needs DOTween",
                "Base uses DOTween and stays off until the project has it.\n\n" +
                "Install downloads the latest free DOTween from its official site (dotween.demigiant.com) and imports it into Assets/Plugins/Demigiant.\n\n" +
                "Using DOTween Pro? Import it from the Asset Store instead (Package Manager > My Assets).",
                "Install DOTween", "Later", "I use DOTween Pro");
            if (choice == 0)
                InstallDotween();
            else if (choice == 2)
                Application.OpenURL(ProStoreUrl);
        }

        /// <summary>Downloads the newest DOTween_x_y_zzz.zip listed on the official download page and imports its .unitypackage.</summary>
        private static void InstallDotween()
        {
            try
            {
                string page = Get(DownloadPage, "Reading the DOTween download page");
                var m = Regex.Match(page ?? "", @"downloads/(DOTween_[0-9_]+\.zip)");
                if (!m.Success)
                    throw new Exception("no DOTween download link on " + DownloadPage);
                string url = "https://dotween.demigiant.com/" + m.Value;
                string temp = Path.Combine(Path.GetTempPath(), "base-dotween-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                string zip = Path.Combine(temp, m.Groups[1].Value);
                Download(url, zip);
                ZipFile.ExtractToDirectory(zip, temp);
                string package = Directory.GetFiles(temp, "*.unitypackage", SearchOption.AllDirectories).FirstOrDefault()
                                 ?? throw new Exception("no .unitypackage in " + m.Groups[1].Value);
                Debug.Log($"[Base] importing {Path.GetFileName(package)} from {url}");
                AssetDatabase.importPackageCompleted -= OnImported;
                AssetDatabase.importPackageCompleted += OnImported;
                UnityEditor.AssetPackage.Package.Import(package, false);
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Base", "DOTween could not be installed: " + ex.Message +
                                                    "\n\nImport DOTween from the Asset Store (Package Manager > My Assets) instead.", "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static void OnImported(string name)
        {
            if (!name.StartsWith("DOTween")) return;
            AssetDatabase.importPackageCompleted -= OnImported;
            AddSymbol();
            SessionState.SetBool(ConfigureKey, true);   // DOTween's editor dll loads after the next reload: Check() then
            Debug.Log("[Base] DOTween installed; Base compiles now (DOTWEEN symbol set).");
        }

        /// <summary>DOTween modules as Base uses them: Audio, Sprites, UI on; Physics, Physics2D, UI Toolkit, TextMesh Pro
        /// and the other external modules off. The same as ticking them in the DOTween Utility Panel and pressing Apply.
        /// Waits (next reload) until DOTween's editor dll is loaded.</summary>
        private static void ConfigureDotween()
        {
            var settingsType = Type.GetType("DG.Tweening.Core.DOTweenSettings, DOTween");
            var modulesType = Type.GetType("DG.DOTweenEditor.UI.DOTweenUtilityWindowModules, DOTweenEditor");
            if (settingsType == null || modulesType == null)
            {
                SessionState.SetBool(ConfigureKey, true);
                return;
            }
            SessionState.EraseBool(ConfigureKey);
            try
            {
                string path = AssetDatabase.FindAssets("DOTweenSettings").Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => p.EndsWith(".asset"));
                var settings = path != null ? AssetDatabase.LoadAssetAtPath(path, settingsType) : null;
                if (settings == null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(DotweenSettingsPath));
                    settings = ScriptableObject.CreateInstance(settingsType);
                    AssetDatabase.CreateAsset(settings, DotweenSettingsPath);
                }
                var so = new SerializedObject(settings);
                foreach (var (module, on) in new[]
                         {
                             ("audioEnabled", true), ("physicsEnabled", false), ("physics2DEnabled", false), ("spriteEnabled", true),
                             ("uiEnabled", true), ("uiToolkitEnabled", false), ("textMeshProEnabled", false), ("tk2DEnabled", false),
                             ("deAudioEnabled", false), ("deUnityExtendedEnabled", false), ("epoOutlineEnabled", false),
                         })
                {
                    var p = so.FindProperty("modules." + module);
                    if (p != null) p.boolValue = on;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();

                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var refresh = modulesType.GetMethod("RefreshDOTweenSettings", flags);
                if (refresh != null && refresh.GetParameters().Length == 1)
                    refresh.Invoke(null, new object[] { settings });
                modulesType.GetMethod("ApplyModulesSettings", flags)?.Invoke(null, null);
                Debug.Log("[Base] DOTween modules set: Audio, Sprites, UI on; Physics, Physics2D, UI Toolkit off (Tools > Demigiant > DOTween Utility Panel to change).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Base] DOTween modules not set (open Tools > Demigiant > DOTween Utility Panel): " + ex.Message);
            }
        }

        /// <summary>DOTWEEN for the active platform and the usual mobile / desktop ones.</summary>
        private static void AddSymbol() => SetSymbol(Symbol, true, "Base turns on with DOTween");

        private const string AdmobSymbol = "USE_ADMOB";
        private const string AdmobPackage = "com.google.ads.mobile";
        private const string AdmobTested = "11.7.0";   // the version in Base > Hub > Setup > SDKs and in both package.json
        private const string AdmobAskKey = "Base.Bootstrap.AskAdmob";

        /// <summary>
        /// AdMob is required: Base's ads and its native ads (AdZative, USE_ADZATIVE) are built on the Google Mobile Ads SDK.
        /// USE_ADMOB is kept in the scripting symbols while the SDK (GoogleMobileAds.dll) is in the project, from the package
        /// or the old Assets/GoogleMobileAds import, so every assembly sees it (Base.Core, AdZative, the game). Without the
        /// SDK the symbol is removed and Base offers to install the tested version, once per editor session.
        /// </summary>
        private static void CheckAdmob()
        {
            var admobDlls = AssetDatabase.FindAssets("GoogleMobileAds t:DefaultAsset").Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("/GoogleMobileAds.dll")).ToList();
            bool hasAdmob = admobDlls.Count > 0
                            || AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "GoogleMobileAds");
            SetSymbol(AdmobSymbol, hasAdmob, hasAdmob ? "AdMob SDK found" : "no AdMob SDK in the project");

            // the old .unitypackage import next to the package: two GoogleMobileAds.dll, the project does not compile
            if (admobDlls.Any(p => p.StartsWith("Assets/")) && admobDlls.Any(p => p.StartsWith("Packages/")))
                Debug.LogError("[Base] AdMob is in the project twice: the package and the old Assets/GoogleMobileAds import. " +
                               "Remove the old one in Base > Hub > Setup > Old installs.");
            if (hasAdmob || SessionState.GetBool(AdmobAskKey, false))
                return;
            SessionState.SetBool(AdmobAskKey, true);
            Debug.LogError($"[Base] The AdMob SDK ({AdmobPackage}) is missing: Base and its native ads (AdZative) need it.");
            if (EditorUtility.DisplayDialog("Base needs AdMob",
                    "Base's ads and native ads (AdZative) run on the Google Mobile Ads SDK, and this project has none.\n\n" +
                    $"Install adds Google Mobile Ads {AdmobTested} (the version Base is tested with) from OpenUPM.",
                    "Install AdMob", "Later"))
                UnityEditor.PackageManager.Client.Add($"{AdmobPackage}@{AdmobTested}");
        }

        // Optional SDK -> its symbol, the assemblies that mean "installed". Base's own assemblies get these symbols from
        // their versionDefines; the game's code (Assembly-CSharp) only sees what is in Player Settings, so Base keeps them
        // there too: a game's #if USE_FIREBASE must not be compiled out on one platform while the SDK is installed.
        private static readonly (string symbol, string[] assemblies)[] SdkSymbols =
        {
            ("USE_FIREBASE", new[] { "Firebase.App" }),
            ("USE_IN_APP_PURCHASE", new[] { "Unity.Purchasing", "UnityEngine.Purchasing" }),
            ("USE_IN_APP_REVIEW", new[] { "Google.Play.Review" }),
            ("USE_IN_APP_UPDATE", new[] { "Google.Play.AppUpdate" }),
            ("USE_NOTIFICATIONS", new[] { "Unity.Notifications.Unified", "Unity.Notifications.Android", "Unity.Notifications.iOS" }),
        };

        /// <summary>
        /// The optional SDK symbols in Player Settings (Android / iOS / Standalone), the same way as USE_ADMOB: added while
        /// the SDK is in the project, removed when it is gone. USE_APPSFLYER only for AppsFlyer 7+ (the API Base uses);
        /// an older AppsFlyer leaves the symbol as the game set it.
        /// </summary>
        private static void CheckSdkSymbols()
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToHashSet();
            foreach (var (symbol, assemblies) in SdkSymbols)
            {
                bool has = assemblies.Any(loaded.Contains);
                SetSymbol(symbol, has, has ? "SDK found" : "SDK not in the project");
            }

            var appsFlyer = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
                .FirstOrDefault(p => p.name == "appsflyer-unity-plugin");
            bool appsFlyer7 = appsFlyer != null && Version.TryParse(appsFlyer.version.Split('-')[0], out var version) && version.Major >= 7;
            if (appsFlyer7)
                SetSymbol("USE_APPSFLYER", true, "AppsFlyer 7+ found");
            else if (!loaded.Contains("AppsFlyer"))
                SetSymbol("USE_APPSFLYER", false, "AppsFlyer not in the project");
        }

        /// <summary>Adds (on) or removes (off) a scripting symbol for the active platform and Android / iOS / Standalone.</summary>
        private static void SetSymbol(string symbol, bool on, string reason)
        {
            var groups = new[] { EditorUserBuildSettings.selectedBuildTargetGroup, BuildTargetGroup.Android, BuildTargetGroup.iOS, BuildTargetGroup.Standalone }.Distinct();
            foreach (var group in groups)
            {
                if (group == BuildTargetGroup.Unknown) continue;
                var target = NamedBuildTarget.FromBuildTargetGroup(group);
                string defines = PlayerSettings.GetScriptingDefineSymbols(target);
                var list = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList();
                if (list.Contains(symbol) == on) continue;
                if (on) list.Add(symbol);
                else list.Remove(symbol);
                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
                Debug.Log($"[Base] {symbol} {(on ? "added to" : "removed from")} the {group} scripting symbols ({reason}).");
            }
        }

        private static string Get(string url, string what)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                Send(req, what);
                return req.downloadHandler.text;
            }
        }

        private static void Download(string url, string file)
        {
            using (var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerFile(file), null))
                Send(req, "Downloading " + Path.GetFileName(file));
        }

        private static void Send(UnityWebRequest req, string what)
        {
            req.timeout = 60;
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                if (EditorUtility.DisplayCancelableProgressBar("Base", what, req.downloadProgress))
                {
                    req.Abort();
                    throw new Exception("cancelled");
                }
                System.Threading.Thread.Sleep(30);
            }
            if (req.result != UnityWebRequest.Result.Success)
                throw new Exception($"{req.url}: {req.error}");
        }
    }
}
