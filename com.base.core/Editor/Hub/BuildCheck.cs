using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Base.Ads;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Base.Setup
{
    /// <summary>
    /// What would make a store build lose revenue or crash at start: test IDs left on, missing / malformed / foreign ad
    /// unit IDs, no AdMob App ID, Firebase without google-services.json. Base > Hub > Build Check shows it; a release
    /// (non-development) build warns at its end (log, and a dialog in the Editor), never stops.
    /// </summary>
    public class BuildCheck : IPostprocessBuildWithReport
    {
        public const string GoogleTestPublisher = "ca-app-pub-3940256099942544";
        private static readonly Regex UnitId = new Regex(@"^ca-app-pub-\d{16}/\d{10}$");

        public int callbackOrder => 100;

        // At the end of the build, where it is read: the build itself is never stopped.
        public void OnPostprocessBuild(BuildReport report)
        {
            bool release = (report.summary.options & BuildOptions.Development) == 0;
            var issues = Run(release);
            // Warnings only: Unity fails the build on any error logged during it.
            foreach (var i in issues)
                Debug.LogWarning("[Base Build Check] " + i.message);
            var problems = issues.Where(i => i.type != MessageType.Info).ToList();
            if (!release || problems.Count == 0)
                return;
            Debug.LogWarning($"Base Build Check: {problems.Count} problem(s) to fix before publishing (Base > Hub > Build Check).");
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("Base Build Check", $"The build is done, with {problems.Count} problem(s) to fix " +
                    "before publishing:\n\n" + string.Join("\n", problems.Take(8).Select(i => "- " + i.message)) +
                    (problems.Count > 8 ? "\n..." : "") + "\n\nBase > Hub > Build Check", "OK");
        }

        /// <summary>All checks; release = the problems that must not reach the store are errors.</summary>
        public static List<SetupIssue> Run(bool release)
        {
            var issues = new List<SetupIssue>(CoreSetupModule.OldAssetNames());
            MessageType severe = release ? MessageType.Error : MessageType.Warning;

            var config = Resources.Load<AdConfig>(AdConfig.ResourcePath);
            if (config != null && new SerializedObject(config).FindProperty("useIdTest").boolValue)
                issues.Add(new SetupIssue { type = severe, message = "AdConfig.useIdTest is ON: every placement loads Google test ads (no revenue).", fixLabel = "Turn off", fix = () => SetUseIdTest(config, false) });

            if (config != null && new[] { "urlPrivacyPolicyANDROID", "urlPrivacyPolicyIOS" }.Any(f => string.IsNullOrEmpty(new SerializedObject(config).FindProperty(f).stringValue)))
                issues.Add(new SetupIssue { type = MessageType.Warning, message = "AdConfig has no privacy policy URL: the Privacy button opens nothing.", fixLabel = "Open", fix = () => Selection.activeObject = config });

            string appId = AdMobAppId(out var gmaSettings);
            if (string.IsNullOrEmpty(appId))
                issues.Add(new SetupIssue { type = MessageType.Error, message = "No AdMob Android App ID (Assets > Google Mobile Ads > Settings): the app crashes at start.", fixLabel = gmaSettings != null ? "Open" : null, fix = gmaSettings != null ? () => Selection.activeObject = gmaSettings : (Action)null });
            else if (appId.StartsWith(GoogleTestPublisher))
                issues.Add(new SetupIssue { type = severe, message = $"The AdMob App ID {appId} is Google's test app." });

            var ids = Resources.Load<AdIds>(AdIds.ResourcePath);
            if (ids == null)
                issues.Add(new SetupIssue { type = severe, message = "No AdIds in Resources: every placement loads Google test IDs." });
            else
                issues.AddRange(CheckIds(ids, appId, severe));

            bool firebase = AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "Firebase.App");
            if (firebase && !Directory.GetFiles("Assets", "google-services.json", SearchOption.AllDirectories).Any())
                issues.Add(new SetupIssue { type = MessageType.Error, message = "Firebase is installed but there is no google-services.json under Assets." });
            return issues;
        }

        /// <summary>Per-ID problems of AdIds (also drawn in the Ad IDs tab).</summary>
        public static List<SetupIssue> CheckIds(AdIds ids, string appId, MessageType severe)
        {
            var issues = new List<SetupIssue>();
            string publisher = string.IsNullOrEmpty(appId) ? null : appId.Split('~')[0];
            var seen = new Dictionary<string, PlacementType>();
            foreach (var e in ids.entries)
            {
                foreach (var (list, platform) in new[] { (e.android, "Android"), (e.ios, "iOS") })
                    foreach (var raw in list.Where(x => !string.IsNullOrWhiteSpace(x)))
                    {
                        string id = raw.Trim();
                        if (id.StartsWith(GoogleTestPublisher))
                            issues.Add(new SetupIssue { type = severe, message = $"{e.placement} ({platform}): {id} is a Google test ID." });
                        else if (!UnitId.IsMatch(id))
                            issues.Add(new SetupIssue { type = MessageType.Error, message = $"{e.placement} ({platform}): \"{id}\" is not an ad unit ID (ca-app-pub-XXXXXXXXXXXXXXXX/XXXXXXXXXX)." });
                        else if (platform == "Android" && publisher != null && !publisher.StartsWith(GoogleTestPublisher) && !id.StartsWith(publisher + "/"))
                            issues.Add(new SetupIssue { type = severe, message = $"{e.placement}: {id} belongs to another AdMob account than the App ID {appId}." });
                        string key = platform + id;
                        if (seen.TryGetValue(key, out var other) && other != e.placement)
                            issues.Add(new SetupIssue { type = MessageType.Warning, message = $"{id} is used by {other} and {e.placement} ({platform}): their reports mix." });
                        seen[key] = e.placement;
                    }
            }
            var empty = ids.entries.Where(e => e.android.All(string.IsNullOrWhiteSpace)).Select(e => e.placement.ToString()).ToList();
            // A release build shows no ad there (development builds use test IDs): worth a warning, not a stop.
            if (empty.Count > 0)
                issues.Add(new SetupIssue { type = severe == MessageType.Error ? MessageType.Warning : MessageType.Info,
                    message = $"No Android ID, so no ads in a release build (test ads in a development build): {string.Join(", ", empty)}." });
            return issues;
        }

        /// <summary>The AdMob Android App ID from the Google Mobile Ads settings asset.</summary>
        public static string AdMobAppId(out UnityEngine.Object settings)
        {
            settings = AssetDatabase.FindAssets("GoogleMobileAdsSettings t:ScriptableObject").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ScriptableObject>).FirstOrDefault(s => s != null);
            if (settings == null)
                return null;
            return new SerializedObject(settings).FindProperty("adMobAndroidAppId")?.stringValue?.Trim();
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
