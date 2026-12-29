using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Base.Ads;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Base.Setup
{
    /// <summary>
    /// What would make a store build lose revenue or crash at start: an SDK that is off or not configured (AdMob, Firebase,
    /// AppsFlyer, IAP), test IDs left on, missing / malformed / foreign ad unit IDs. Base > Hub > Build Check shows it. Every
    /// Android / iOS build logs it at its end; a dialog lists it after a release build, and after any build with an SDK off.
    /// The build never stops.
    /// </summary>
    public class BuildCheck : IPostprocessBuildWithReport
    {
        public const string GoogleTestPublisher = "ca-app-pub-3940256099942544";
        private static readonly Regex UnitId = new Regex(@"^ca-app-pub-\d{16}/\d{10}$");

        private const int DialogLines = 20;

        public int callbackOrder => 100;

        // At the end of the build, where it is read: the build itself is never stopped.
        public void OnPostprocessBuild(BuildReport report)
        {
            BuildTarget target = report.summary.platform;
            if (target != BuildTarget.Android && target != BuildTarget.iOS)
                return;
            bool release = (report.summary.options & BuildOptions.Development) == 0;
            var sdks = CheckSdks(target, release);
            var issues = Run(release, target);
            // Warnings only: Unity fails the build on any error logged during it.
            foreach (var i in issues)
                Debug.LogWarning("[Base Build Check] " + i.message);
            var problems = (release ? issues : sdks).Where(i => i.type != MessageType.Info).OrderBy(i => i.type == MessageType.Error ? 0 : 1).ToList();
            if (problems.Count == 0)
                return;
            Debug.LogWarning($"Base Build Check: {problems.Count} problem(s) to fix before publishing (Base > Hub > Build Check).");
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Base Build Check", $"The build is done, with {problems.Count} problem(s) to fix " +
                    "before publishing:\n\n" + string.Join("\n", problems.Take(DialogLines).Select(i => "- " + i.message)) +
                    (problems.Count > DialogLines ? $"\n... and {problems.Count - DialogLines} more" : "") + "\n\nBase > Hub > Build Check", "OK");
        }

        /// <summary>All checks; release = the problems that must not reach the store are errors.</summary>
        public static List<SetupIssue> Run(bool release) => Run(release, EditorUserBuildSettings.activeBuildTarget);

        private static List<SetupIssue> Run(bool release, BuildTarget target)
        {
            var issues = CheckSdks(target, release);
            issues.AddRange(CoreSetupModule.OldAssetNames());
            MessageType severe = release ? MessageType.Error : MessageType.Warning;

            bool ios = target == BuildTarget.iOS;
            var config = Resources.Load<AdConfig>(AdConfig.ResourcePath);
            if (config != null && new SerializedObject(config).FindProperty("useIdTest").boolValue)
                issues.Add(new SetupIssue { type = severe, message = "AdConfig.useIdTest is ON: every placement loads Google test ads (no revenue).", fixLabel = "Turn off", fix = () => SetUseIdTest(config, false) });

            if (config != null && string.IsNullOrEmpty(new SerializedObject(config).FindProperty(ios ? "urlPrivacyPolicyIOS" : "urlPrivacyPolicyANDROID").stringValue))
                issues.Add(new SetupIssue { type = MessageType.Warning, message = $"AdConfig has no {(ios ? "iOS" : "Android")} privacy policy URL: the Privacy button opens nothing.", fixLabel = "Open", fix = () => Selection.activeObject = config });

            string appId = AdMobAppId(AppIdField(ios), out _);
            var ids = Resources.Load<AdIds>(AdIds.ResourcePath);
            if (ids == null)
                issues.Add(new SetupIssue { type = severe, message = "No AdIds in Resources: every placement loads Google test IDs." });
            else
                issues.AddRange(CheckIds(ids, appId, severe, ios ? "iOS" : "Android"));

            var iap = Resources.Load<IAPSettings>(IAPSettings.ResourcePath);
            if (iap != null && iap.HasProducts)
                issues.AddRange(HubIap.Check(iap).Where(i => i.type != MessageType.Info));
            return issues;
        }

        /// <summary>The SDKs that are off (not installed) or miss their configuration on this platform.</summary>
        public static List<SetupIssue> CheckSdks(BuildTarget target, bool release)
        {
            var symbols = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target)))
                .Split(';').Select(x => x.Trim()).ToHashSet();
            var profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null)
                symbols.UnionWith(profile.scriptingDefines);
            var assemblies = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetName().Name).ToHashSet();
            MessageType severe = release ? MessageType.Error : MessageType.Warning;
            bool ios = target == BuildTarget.iOS;
            var issues = CheckSymbols(symbols, assemblies, severe, ios);

            if (assemblies.Contains("GoogleMobileAds"))
            {
                string appId = AdMobAppId(AppIdField(ios), out var settings);
                if (string.IsNullOrEmpty(appId))
                    issues.Add(new SetupIssue { type = MessageType.Error, message = $"AdMob: no {(ios ? "iOS" : "Android")} App ID (Assets > Google Mobile Ads > Settings): the app crashes at start.", fixLabel = settings != null ? "Open" : null, fix = settings != null ? () => Selection.activeObject = settings : (Action)null });
                else if (appId.StartsWith(GoogleTestPublisher))
                    issues.Add(new SetupIssue { type = severe, message = $"AdMob: the App ID {appId} is Google's test app." });
                var standardSdk = ios ? null : AdsSetupModule.CheckGmaNextGen();
                if (standardSdk != null)
                    issues.Add(standardSdk);
            }

            string firebaseFile = ios ? "GoogleService-Info.plist" : "google-services.json";
            if (assemblies.Contains("Firebase.App") && !Directory.GetFiles("Assets", firebaseFile, SearchOption.AllDirectories).Any())
                issues.Add(new SetupIssue { type = MessageType.Error, message = $"Firebase is installed but there is no {firebaseFile} under Assets: Firebase does not start." });

            var config = Resources.Load<AdConfig>(AdConfig.ResourcePath);
            if (symbols.Contains("USE_APPSFLYER") && config != null)
            {
                if (string.IsNullOrWhiteSpace(config.devKey))
                    issues.Add(new SetupIssue { type = severe, message = "AppsFlyer is installed but AdConfig.devKey is empty: AppsFlyer does not start.", fixLabel = "Open", fix = () => Selection.activeObject = config });
                if (ios && string.IsNullOrWhiteSpace(config.appId))
                    issues.Add(new SetupIssue { type = severe, message = "AppsFlyer: AdConfig.appId (the App Store ID) is empty: no attribution on iOS.", fixLabel = "Open", fix = () => Selection.activeObject = config });
            }

            var iap = Resources.Load<IAPSettings>(IAPSettings.ResourcePath);
            if (symbols.Contains("USE_IN_APP_PURCHASE") && (iap == null || !iap.HasProducts) && HubIap.CatalogProducts().Count == 0)
                issues.Add(new SetupIssue { type = MessageType.Warning, message = "Unity IAP is installed but no product is set up (Base > Hub > IAP Config): the store gets only Remove Ads." });
            return issues;
        }

        // Symbol, the assembly that means "installed", what the game loses without it. Base's own assemblies follow the
        // package (versionDefines); the game's #if USE_... follows Player Settings, so both sides are compared.
        private static readonly (string symbol, string assembly, string name, string lost)[] Sdks =
        {
            ("USE_ADMOB", "GoogleMobileAds", "AdMob", "no ads, no ad revenue"),
            ("USE_ADZATIVE", "AdZative", "AdZative", "no native ads"),
            ("USE_FIREBASE", "Firebase.App", "Firebase", "no Analytics, Remote Config or Crashlytics"),
            ("USE_APPSFLYER", "AppsFlyer", "AppsFlyer", "no install attribution, no ad / IAP revenue in AppsFlyer"),
            ("USE_IN_APP_PURCHASE", "Unity.Purchasing", "Unity IAP", "no purchases, no Remove Ads"),
            ("USE_IN_APP_REVIEW", "Google.Play.Review", "In-App Review", "no Google Play review prompt"),
            ("USE_IN_APP_UPDATE", "Google.Play.AppUpdate", "In-App Update", "no Google Play update prompt"),
            ("USE_NOTIFICATIONS", "Unity.Notifications.Unified", "Notifications", "no local notifications"),
            ("USE_FIREBASE_MESSAGE", "Firebase.Messaging", "Firebase Messaging", "no push messages"),
        };

        // Google Play only: not reported in an iOS build.
        private static readonly string[] AndroidOnly = { "USE_IN_APP_REVIEW", "USE_IN_APP_UPDATE" };
        // Few games use them: reported only when the symbol and the SDK do not match.
        private static readonly string[] Extras = { "USE_NOTIFICATIONS", "USE_FIREBASE_MESSAGE" };

        private static readonly (string assembly, string name)[] FirebaseParts =
        {
            ("Firebase.Analytics", "Analytics"), ("Firebase.RemoteConfig", "Remote Config"), ("Firebase.Crashlytics", "Crashlytics"),
        };

        /// <summary>
        /// Each SDK against its USE_ symbol: off (neither), installed without its symbol, or a symbol without its SDK. Severe,
        /// but IAP off = a warning (a game may sell nothing) and review / update off = info.
        /// </summary>
        internal static List<SetupIssue> CheckSymbols(ICollection<string> symbols, ICollection<string> assemblies, MessageType severe, bool ios)
        {
            string platform = ios ? "iOS" : "Android";
            var issues = new List<SetupIssue>();
            foreach (var (symbol, assembly, name, lost) in Sdks.Where(s => !ios || !AndroidOnly.Contains(s.symbol)))
            {
                bool on = symbols.Contains(symbol);
                bool installed = assemblies.Contains(assembly);
                if (on && !installed)
                    issues.Add(new SetupIssue { type = severe, message = $"{symbol} is in the {platform} scripting symbols but {name} is not installed: {lost} (Base > Hub > Setup)." });
                else if (!on && installed)
                    issues.Add(new SetupIssue { type = severe, message = $"{name} is installed but {symbol} is missing from the {platform} scripting symbols: the game's #if {symbol} code is not in this build." +
                        (symbol == "USE_APPSFLYER" ? " Base needs AppsFlyer 7 or newer." : "") });
                else if (!on && !Extras.Contains(symbol))
                    issues.Add(new SetupIssue
                    {
                        type = AndroidOnly.Contains(symbol) ? MessageType.Info : symbol == "USE_IN_APP_PURCHASE" ? MessageType.Warning : severe,
                        message = $"{name} is OFF: {lost} (install it in Base > Hub > Setup).",
                    });
            }
            if (assemblies.Contains("Firebase.App"))
                foreach (var (assembly, name) in FirebaseParts.Where(p => !assemblies.Contains(p.assembly)))
                    issues.Add(new SetupIssue { type = severe, message = $"Firebase {name} is OFF: its package is not installed (Base > Hub > Setup)." });
            return issues;
        }

        /// <summary>Per-ID problems of AdIds; platform = "Android" or "iOS" only (appId is that platform's), null = both (Ad IDs tab, Android appId).</summary>
        public static List<SetupIssue> CheckIds(AdIds ids, string appId, MessageType severe, string platformOnly = null)
        {
            var issues = new List<SetupIssue>();
            string publisher = string.IsNullOrEmpty(appId) ? null : appId.Split('~')[0];
            var seen = new Dictionary<string, PlacementType>();
            foreach (var e in ids.entries)
            {
                foreach (var (list, platform) in new[] { (e.android, "Android"), (e.ios, "iOS") }.Where(x => platformOnly == null || x.Item2 == platformOnly))
                    foreach (var raw in list.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        string id = raw.Trim();
                        if (id.StartsWith(GoogleTestPublisher))
                            issues.Add(new SetupIssue { type = severe, message = $"{e.placement} ({platform}): {id} is a Google test ID." });
                        else if (!UnitId.IsMatch(id))
                            issues.Add(new SetupIssue { type = MessageType.Error, message = $"{e.placement} ({platform}): \"{id}\" is not an ad unit ID (ca-app-pub-XXXXXXXXXXXXXXXX/XXXXXXXXXX)." });
                        else if (platform == (platformOnly ?? "Android") && publisher != null && !publisher.StartsWith(GoogleTestPublisher) && !id.StartsWith(publisher + "/"))
                            issues.Add(new SetupIssue { type = severe, message = $"{e.placement}: {id} belongs to another AdMob account than the App ID {appId}." });
                        string key = platform + id;
                        if (seen.TryGetValue(key, out var other) && other != e.placement)
                            issues.Add(new SetupIssue { type = MessageType.Warning, message = $"{id} is used by {other} and {e.placement} ({platform}): their reports mix." });
                        seen[key] = e.placement;
                    }
            }
            var empty = ids.entries.Where(e => (platformOnly == "iOS" ? e.ios : e.android).All(string.IsNullOrWhiteSpace)).Select(e => e.placement.ToString()).ToList();
            // A release build shows no ad there (development builds use test IDs): worth a warning, not a stop.
            if (empty.Count > 0)
                issues.Add(new SetupIssue { type = severe == MessageType.Error ? MessageType.Warning : MessageType.Info,
                    message = $"No {platformOnly ?? "Android"} ID, so no ads in a release build (test ads in a development build): {string.Join(", ", empty)}." });
            return issues;
        }

        /// <summary>The AdMob Android App ID from the Google Mobile Ads settings asset.</summary>
        public static string AdMobAppId(out UnityEngine.Object settings) => AdMobAppId(AppIdField(false), out settings);

        private static string AppIdField(bool ios) => ios ? "adMobIOSAppId" : "adMobAndroidAppId";

        private static string AdMobAppId(string field, out UnityEngine.Object settings)
        {
            settings = AssetDatabase.FindAssets("GoogleMobileAdsSettings t:ScriptableObject").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ScriptableObject>).FirstOrDefault(s => s != null);
            if (settings == null)
                return null;
            return new SerializedObject(settings).FindProperty(field)?.stringValue?.Trim();
        }

        public static void SetUseIdTest(AdConfig config, bool on)
        {
            var so = new SerializedObject(config);
            so.FindProperty("useIdTest").boolValue = on;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }
}
