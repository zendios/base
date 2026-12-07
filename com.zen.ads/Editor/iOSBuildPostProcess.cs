#if UNITY_EDITOR && UNITY_IOS
using Base.Tools;
using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;
using UnityEngine;

/// <summary>
/// Optimus Pro: Ultimate Lean Architecture for Unity 6.4+
/// Resolves ITMS-90208, ITMS-90428, and missing dSYMs without over-engineering.
/// The shipped binary is stripped: the dSYM is made from the unstripped binary first, so crash symbolication still
/// works (measured on V98 CandyLine 2026-12-05: UnityFramework 138 MB unstripped, 73 MB stripped).
/// </summary>
public static class iOSBuildPostProcess
{
    // Idempotent signature to prevent redundant injections in 'Append' build mode.
    private const string OptimusHookMark = "# [OPTIMUS_PRO_HOOK]";

    // After EDM writes the Podfile (order 40) and before it runs 'pod install' (order 50).
    [PostProcessBuild(45)]
    public static void OnPostprocessPodfile(BuildTarget buildTarget, string pathToXcode)
    {
        if (buildTarget != BuildTarget.iOS) return;
        
        string targetOSVersion = PlayerSettings.iOS.targetOSVersionString;
        EnforcePodfile(pathToXcode, targetOSVersion);
    }

    // Executed at int.MaxValue to ensure this is the final modification in the build pipeline.
    [PostProcessBuild(int.MaxValue)]
    public static void OnPostprocessBuild(BuildTarget buildTarget, string pathToXcode)
    {
        if (buildTarget != BuildTarget.iOS) return;

        Debug.Log("[iOSBuildPostProcess] Starting ultimate lean architecture execution...");

        try
        {
            string targetOSVersion = PlayerSettings.iOS.targetOSVersionString;
            
            UpdateInfoPList(pathToXcode, targetOSVersion);
            UpdatePBXProject(pathToXcode, targetOSVersion);
            
            // Hard-sync all pre-compiled frameworks to pass Apple's strict validation
            SynchronizeFrameworksPLists(pathToXcode, targetOSVersion);
            
            Debug.Log("[iOSBuildPostProcess] Build configuration completed securely.");
        }
        catch (Exception e)
        {
            // Defensive programming: prevent silent failures in automated pipelines.
            Debug.LogError($"[iOSBuildPostProcess] CRITICAL FAILURE: {e.Message}\n{e.StackTrace}");
        }
    }

    private static void UpdateInfoPList(string buildPath, string targetOSVersion)
    {
        string plistPath = Path.Combine(buildPath, "Info.plist");
        if (!File.Exists(plistPath))
        {
            Debug.LogError("[iOSBuildPostProcess] Info.plist not found.");
            return;
        }

        PlistDocument plistObj = new PlistDocument();
        plistObj.ReadFromString(File.ReadAllText(plistPath));
        PlistElementDict plistRoot = plistObj.root;

        // 1. Force the MinimumOSVersion to match Unity Player Settings to hard-fix ITMS-90208 at the root.
        plistRoot.SetString("MinimumOSVersion", targetOSVersion);

        // 2. Apply necessary privacy descriptions and standard configurations.
        plistRoot.SetString("NSUserTrackingUsageDescription", "This game includes ads. To improve your experience and see ads that match your interests, allow tracking.");
        plistRoot.SetString("NSCalendarsUsageDescription", "$(PRODUCT_NAME) uses your calendar.");
        plistRoot.SetString("NSLocationAlwaysUsageDescription", "$(PRODUCT_NAME) uses your location.");
        plistRoot.SetString("NSLocationWhenInUseUsageDescription", "$(PRODUCT_NAME) uses your location.");
        plistRoot.SetBoolean("ITSAppUsesNonExemptEncryption", false);
        plistRoot.SetBoolean("AppsFlyerShouldSwizzle", true);
        plistRoot.SetString("NSAdvertisingAttributionReportEndpoint", "https://appsflyer-skadnetwork.com/");
        plistRoot.SetBoolean("FirebaseAutomaticScreenReportingEnabled", false);

        File.WriteAllText(plistPath, plistObj.WriteToString());
        Debug.Log($"[iOSBuildPostProcess] Info.plist updated: MinimumOSVersion synced to {targetOSVersion}.");
    }

    private static void UpdatePBXProject(string buildPath, string targetOSVersion)
    {
        string projectPath = PBXProject.GetPBXProjectPath(buildPath);
        if (!File.Exists(projectPath))
        {
            Debug.LogError("[iOSBuildPostProcess] PBXProject file not found.");
            return;
        }

        PBXProject pbxProject = new PBXProject();
        pbxProject.ReadFromString(RemoveOldStripLock(File.ReadAllText(projectPath)));

        // Unity 6.x specific architecture: Targeting all split assemblies.
        string mainTargetGuid = pbxProject.GetUnityMainTargetGuid();
        string frameworkTargetGuid = pbxProject.GetUnityFrameworkTargetGuid();
        string testTargetGuid = pbxProject.TargetGuidByName(PBXProject.GetUnityTestTargetName());
        string runtimeTargetGuid = pbxProject.TargetGuidByName("UnityRuntime");     // Crucial for Unity 6+
        string assemblyTargetGuid = pbxProject.TargetGuidByName("GameAssembly");   // Crucial for Unity 6+

        // Configuration for all existing targets to ensure absolute consistency.
        string[] allTargets = { mainTargetGuid, frameworkTargetGuid, testTargetGuid, runtimeTargetGuid, assemblyTargetGuid };

        foreach (string targetGuid in allTargets)
        {
            if (string.IsNullOrEmpty(targetGuid)) continue;

            // Fix ITMS-90428: Prevent unnecessary Swift library embedding. Native to OS since iOS 12.2.
            pbxProject.SetBuildProperty(targetGuid, "ALWAYS_EMBED_SWIFT_STANDARD_LIBRARIES", "NO");

            // Fix ITMS-90208: Enforce deployment target synchronization across all sub-targets.
            pbxProject.SetBuildProperty(targetGuid, "IPHONEOS_DEPLOYMENT_TARGET", targetOSVersion);

            // Symbol uploads: the dSYM is generated from the unstripped binary before stripping,
            // so crash symbolication keeps working while the shipped binary is stripped.
            pbxProject.SetBuildProperty(targetGuid, "DEBUG_INFORMATION_FORMAT", "dwarf-with-dsym");
            pbxProject.SetBuildProperty(targetGuid, "GCC_GENERATE_DEBUGGING_SYMBOLS", "YES");

            // Strip the shipped binary on archive (Xcode turns DEPLOYMENT_POSTPROCESSING on for 'archive').
            pbxProject.SetBuildProperty(targetGuid, "STRIP_INSTALLED_PRODUCT", "YES");
        }

        MoveResourceBundlesToMainTarget(pbxProject, buildPath, mainTargetGuid, frameworkTargetGuid);

        pbxProject.WriteToFile(projectPath);
        Debug.Log("[iOSBuildPostProcess] PBXProject updated: Synced UnityRuntime & GameAssembly, binary stripped on archive.");
    }

    /// <summary>
    /// Base 1.6.0 - 1.9.1 wrote DEPLOYMENT_POSTPROCESSING = NO into every target, which stops 'archive' from
    /// stripping (UnityFramework shipped at about twice its size). An 'Append' build keeps it, so it is taken out
    /// here, with any STRIP_INSTALLED_PRODUCT = NO; Unity's template sets neither (COPY_PHASE_STRIP is left as the template has it).
    /// </summary>
    internal static string RemoveOldStripLock(string pbxproj)
    {
        return Regex.Replace(pbxproj, @"^[ \t]*(DEPLOYMENT_POSTPROCESSING|STRIP_INSTALLED_PRODUCT) = NO;\r?\n", "", RegexOptions.Multiline);
    }

    // Unity adds plugin .bundle files to UnityFramework's Copy Bundle Resources, so they end up inside
    // UnityFramework.framework. Static SDKs (e.g. the old ZativeAd) look them up with [NSBundle mainBundle]
    // and fail at runtime ("Could not find '<name>.bundle'"). Moves every plugin bundle to the app target.
    private static void MoveResourceBundlesToMainTarget(PBXProject pbxProject, string buildPath, string mainTargetGuid, string frameworkTargetGuid)
    {
        string frameworksDir = Path.Combine(buildPath, "Frameworks");
        if (string.IsNullOrEmpty(mainTargetGuid) || !Directory.Exists(frameworksDir)) return;

        foreach (string bundleDir in Directory.GetDirectories(frameworksDir, "*.bundle", SearchOption.AllDirectories))
        {
            string projectRelPath = bundleDir.Substring(buildPath.TrimEnd('/').Length + 1).Replace('\\', '/');
            if (projectRelPath.Contains(".framework/") || projectRelPath.Contains(".bundle/")) continue; // nested, owned by its container

            string fileGuid = pbxProject.FindFileGuidByProjectPath(projectRelPath);
            if (string.IsNullOrEmpty(fileGuid)) continue; // not referenced by the Xcode project

            if (!string.IsNullOrEmpty(frameworkTargetGuid)) pbxProject.RemoveFileFromBuild(frameworkTargetGuid, fileGuid);
            pbxProject.RemoveFileFromBuild(mainTargetGuid, fileGuid); // idempotent for 'Append' builds
            pbxProject.AddFileToBuild(mainTargetGuid, fileGuid);
            Debug.Log($"[iOSBuildPostProcess] Resource bundle moved to app target: {projectRelPath}");
        }
    }

    private static void EnforcePodfile(string buildPath, string targetOSVersion)
    {
        string podfilePath = Path.Combine(buildPath, "Podfile");
        if (!File.Exists(podfilePath))
        {
            Debug.Log("[iOSBuildPostProcess] No Podfile detected. Skipping CocoaPods configuration.");
            return;
        }

        string podfileContent = RemoveOldPodStripLock(File.ReadAllText(podfilePath));

        // Idempotency check: bypass if the hook is already present to protect 'Append Build' integrity.
        if (podfileContent.Contains(OptimusHookMark))
        {
            File.WriteAllText(podfilePath, podfileContent);
            Debug.Log("[iOSBuildPostProcess] Optimus hook already exists in Podfile. Skipping injection.");
            return;
        }

        // Ruby payload: Enforce OS Version and generate dSYM. Stripping is left to Xcode's defaults.
        string hookPayload = $@"
  {OptimusHookMark} Auto-enforced configurations for App Store compliance
  installer.pods_project.targets.each do |target|
    target.build_configurations.each do |config|
      config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '{targetOSVersion}'
      config.build_settings['DEBUG_INFORMATION_FORMAT'] = 'dwarf-with-dsym'
    end
  end
";

        // Regex to find active 'post_install' blocks, safely avoiding commented lines.
        string postInstallRegex = @"^(?!\s*#)\s*post_install\s+do\s+\|installer\|";
        
        if (Regex.IsMatch(podfileContent, postInstallRegex, RegexOptions.Multiline))
        {
            string replacement = $"post_install do |installer|\n{hookPayload}";
            podfileContent = Regex.Replace(podfileContent, postInstallRegex, replacement, RegexOptions.Multiline);
            Debug.Log("[iOSBuildPostProcess] Injected anti-stripping and dSYM configurations into existing Podfile hook.");
        }
        else
        {
            string fullHook = $"\npost_install do |installer|\n{hookPayload}end\n";
            podfileContent += fullHook;
            Debug.Log("[iOSBuildPostProcess] Appended new post_install hook to Podfile.");
        }

        File.WriteAllText(podfilePath, podfileContent);
    }

    /// <summary>The strip lock lines Base 1.6.0 - 1.9.1 put in the Podfile hook (kept by 'Append' builds).</summary>
    internal static string RemoveOldPodStripLock(string podfile)
    {
        return Regex.Replace(podfile,
            @"^[ \t]*config\.build_settings\['(STRIP_INSTALLED_PRODUCT|STRIP_STYLE|COPY_PHASE_STRIP|DEPLOYMENT_POSTPROCESSING)'\] = '[a-z A-Z]*'\r?\n",
            "", RegexOptions.Multiline);
    }

    // Lowers the MinimumOSVersion of embedded frameworks that ask for more than the app (ITMS-90208)
    private static void SynchronizeFrameworksPLists(string buildPath, string targetOSVersion)
    {
        // Recursively locate all Info.plist files inside the Xcode project
        string[] plistFiles = Directory.GetFiles(buildPath, "Info.plist", SearchOption.AllDirectories);

        foreach (string plistPath in plistFiles)
        {
            // We only care about Info.plist files residing within a .framework bundle
            if (!plistPath.Contains(".framework"))
                continue;

            // One unreadable plist must not stop the others.
            try
            {
                // PlistDocument reads XML only; vendor frameworks often ship binary plists.
                string xml;
                if (IsBinaryPlist(plistPath))
                {
                    string error = BinaryPlistToXml(plistPath, out xml);
                    if (error != null)
                    {
                        Debug.LogWarning($"[iOSBuildPostProcess] Binary plist left as is ({error}): {plistPath}");
                        continue;
                    }
                }
                else
                {
                    xml = File.ReadAllText(plistPath);
                }

                PlistDocument plist = new PlistDocument();
                plist.ReadFromString(xml);

                // If the framework specifies a MinimumOSVersion, enforce our target OS version
                if (plist.root.values.ContainsKey("MinimumOSVersion"))
                {
                    // Only a framework asking for a newer iOS than the app fails validation (ITMS-90208); a lower or
                    // unreadable one stays untouched (signed vendor bundles, some not even writable from Unity).
                    string currentVersion = plist.root.values["MinimumOSVersion"].AsString();
                    bool newer = IosVersion.TryParse(currentVersion, out var current)
                        && IosVersion.TryParse(targetOSVersion, out var target) && current > target;
                    if (newer)
                    {
                        plist.root.SetString("MinimumOSVersion", targetOSVersion);
                        plist.WriteToFile(plistPath);
                        Debug.Log($"[OptimusPro] Hard-synced MinimumOSVersion ({currentVersion} -> {targetOSVersion}) for framework: {plistPath}");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[iOSBuildPostProcess] Error synchronizing {plistPath}: {e.Message}");
            }
        }
    }

    private static bool IsBinaryPlist(string path)
    {
        var header = new byte[6];
        using (var stream = File.OpenRead(path))
            return stream.Read(header, 0, header.Length) == header.Length && System.Text.Encoding.ASCII.GetString(header) == "bplist";
    }

    /// <summary>
    /// A binary plist as XML text, read through plutil's stdout: plutil cannot save inside a .framework folder when
    /// Unity starts it (macOS refuses), while overwriting the file afterwards works. Null when done, else why not.
    /// </summary>
    private static string BinaryPlistToXml(string path, out string xml)
    {
        xml = null;
        if (Application.platform != RuntimePlatform.OSXEditor)
            return "plutil needs macOS";
        string error = EditorProcess.Run("/usr/bin/plutil", $"-convert xml1 -o - \"{path}\"", out string output);
        if (error == null)
            xml = output;
        return error;
    }
}
#endif