#if UNITY_IOS
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;

/// <summary>
/// The iOS post-process leaves the shipped binary stripped (Base 1.6.0 - 1.9.1 turned stripping off: UnityFramework
/// 138 MB instead of 73 MB on V98), still asks for a dSYM, and cleans the strip lock an 'Append' build kept.
/// Input: Unity's own Xcode template (Trampoline) with the lines the old Base wrote.
/// </summary>
public class iOSBuildPostProcessTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private string dir;

    [SetUp]
    public void SetUp()
    {
        dir = Path.Combine(Path.GetTempPath(), "base_iospp_test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(Path.Combine(dir, "Unity-iPhone.xcodeproj"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    private static string Template => File.ReadAllText(Path.Combine(
        BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.iOS, BuildOptions.None), "Trampoline", "Unity-iPhone.xcodeproj", "project.pbxproj"));

    private static object Call(string method, params object[] args) =>
        typeof(iOSBuildPostProcess).GetMethod(method, Any).Invoke(null, args);

    private static int Count(string text, string pattern) => Regex.Matches(text, pattern).Count;

    [Test]
    public void AppendBuildOfOldBase_StripLockRemoved_ReleaseStripped_DsymKept()
    {
        // What Base 1.9.1 left in an exported project: NO for the three strip settings in every configuration.
        string old = Regex.Replace(Template, @"(\n(\t+)buildSettings = \{\n)",
            "$1$2\tDEPLOYMENT_POSTPROCESSING = NO;\n$2\tSTRIP_INSTALLED_PRODUCT = NO;\n");
        Assume.That(Count(old, "DEPLOYMENT_POSTPROCESSING = NO;"), Is.GreaterThan(4));
        string path = Path.Combine(dir, "Unity-iPhone.xcodeproj", "project.pbxproj");
        File.WriteAllText(path, old);
        int copyPhaseBefore = Count(old, "COPY_PHASE_STRIP = ");

        Call("UpdatePBXProject", dir, "17.0");

        string after = File.ReadAllText(path);
        Assert.AreEqual(0, Count(after, "DEPLOYMENT_POSTPROCESSING = NO;"), "archive can strip again");
        Assert.AreEqual(0, Count(after, "STRIP_INSTALLED_PRODUCT = NO;"));
        Assert.Greater(Count(after, "STRIP_INSTALLED_PRODUCT = YES;"), 0);
        Assert.Greater(Count(after, "DEBUG_INFORMATION_FORMAT = \"dwarf-with-dsym\";"), 0, "dSYM still made");
        Assert.AreEqual(copyPhaseBefore, Count(after, "COPY_PHASE_STRIP = "), "the template's COPY_PHASE_STRIP left as is");
    }

    [Test]
    public void FreshExport_NoStripLockAdded()
    {
        string path = Path.Combine(dir, "Unity-iPhone.xcodeproj", "project.pbxproj");
        File.WriteAllText(path, Template);

        Call("UpdatePBXProject", dir, "17.0");

        string after = File.ReadAllText(path);
        Assert.AreEqual(0, Count(after, "DEPLOYMENT_POSTPROCESSING = NO;"));
        Assert.AreEqual(0, Count(after, "STRIP_INSTALLED_PRODUCT = NO;"));
    }

    [Test]
    public void Podfile_OldHookStripLinesRemoved_HookKept()
    {
        string podfile =
            "platform :ios, '17.0'\n" +
            "post_install do |installer|\n" +
            "  # [OPTIMUS_PRO_HOOK] Auto-enforced configurations for App Store compliance\n" +
            "  installer.pods_project.targets.each do |target|\n" +
            "    target.build_configurations.each do |config|\n" +
            "      config.build_settings['IPHONEOS_DEPLOYMENT_TARGET'] = '17.0'\n" +
            "      config.build_settings['DEBUG_INFORMATION_FORMAT'] = 'dwarf-with-dsym'\n" +
            "      config.build_settings['STRIP_INSTALLED_PRODUCT'] = 'NO'\n" +
            "      config.build_settings['STRIP_STYLE'] = 'debugging'\n" +
            "      config.build_settings['COPY_PHASE_STRIP'] = 'NO'\n" +
            "      config.build_settings['DEPLOYMENT_POSTPROCESSING'] = 'NO'\n" +
            "    end\n  end\nend\n";
        File.WriteAllText(Path.Combine(dir, "Podfile"), podfile);

        Call("EnforcePodfile", dir, "17.0");

        string after = File.ReadAllText(Path.Combine(dir, "Podfile"));
        StringAssert.DoesNotContain("STRIP", after);
        StringAssert.DoesNotContain("DEPLOYMENT_POSTPROCESSING", after);
        StringAssert.Contains("IPHONEOS_DEPLOYMENT_TARGET'] = '17.0'", after);
        StringAssert.Contains("dwarf-with-dsym", after);
        Assert.AreEqual(1, Count(after, Regex.Escape("[OPTIMUS_PRO_HOOK]")));
    }

    [Test]
    public void Podfile_NewHook_HasNoStripLock()
    {
        File.WriteAllText(Path.Combine(dir, "Podfile"), "platform :ios, '17.0'\ntarget 'UnityFramework' do\nend\n");

        Call("EnforcePodfile", dir, "17.0");

        string after = File.ReadAllText(Path.Combine(dir, "Podfile"));
        StringAssert.Contains("[OPTIMUS_PRO_HOOK]", after);
        StringAssert.DoesNotContain("STRIP", after);
        StringAssert.DoesNotContain("DEPLOYMENT_POSTPROCESSING", after);
    }
}
#endif
