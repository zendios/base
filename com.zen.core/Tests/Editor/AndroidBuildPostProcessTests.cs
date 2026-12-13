#if UNITY_ANDROID
using System.IO;
using NUnit.Framework;

public class AndroidBuildPostProcessTests
{
    private string project;

    [SetUp]
    public void SetUp()
    {
        project = Path.Combine(Path.GetTempPath(), "BaseGradleTest");
        Directory.CreateDirectory(Path.Combine(project, "src", "main"));
        File.WriteAllText(Path.Combine(project, "build.gradle"), "android {\n    compileSdk 36\n}\n");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(project, true);

    [TestCase("portrait", "android.hardware.screen.portrait")]
    [TestCase("userPortrait", "android.hardware.screen.portrait")]
    [TestCase("sensorLandscape", "android.hardware.screen.landscape")]
    [TestCase("userLandscape", "android.hardware.screen.landscape")]
    public void LockedOrientation_FeatureIsOptional(string orientation, string feature)
    {
        string manifest = Run(orientation, "");
        StringAssert.Contains($"<uses-feature android:name=\"{feature}\" android:required=\"false\"", manifest);
        string other = feature.EndsWith("portrait") ? "screen.landscape" : "screen.portrait";
        StringAssert.DoesNotContain(other, manifest);
    }

    [TestCase("fullSensor")]
    [TestCase("fullUser")]
    public void FreeRotation_NoFeature(string orientation)
    {
        StringAssert.DoesNotContain("uses-feature", Run(orientation, ""));
    }

    [Test]
    public void RequiredFeature_BecomesOptional()
    {
        string manifest = Run("portrait",
            "  <uses-feature android:name=\"android.hardware.screen.portrait\" android:required=\"true\" />\n");
        StringAssert.Contains("android:name=\"android.hardware.screen.portrait\" android:required=\"false\"", manifest);
    }

    [Test]
    public void ConfigChanges_MissingOnesAdded()
    {
        string manifest = Run("portrait", "");
        StringAssert.Contains("android:configChanges=\"orientation|screenSize|colorMode|fontWeightAdjustment|" +
                              "grammaticalGender|assetsPaths|resourcesUnused\"", manifest);
    }

    private string Run(string orientation, string features)
    {
        string path = Path.Combine(project, "src", "main", "AndroidManifest.xml");
        File.WriteAllText(path,
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<manifest xmlns:android=\"http://schemas.android.com/apk/res/android\">\n" + features +
            "  <application>\n" +
            $"    <activity android:name=\"com.unity3d.player.UnityPlayerActivity\" android:screenOrientation=\"{orientation}\" " +
            "android:configChanges=\"orientation|screenSize\">\n" +
            "      <meta-data android:name=\"unityplayer.UnityActivity\" android:value=\"true\" />\n" +
            "    </activity>\n" +
            "  </application>\n" +
            "</manifest>\n");
        new AndroidBuildPostProcess().OnPostGenerateGradleAndroidProject(project);
        return File.ReadAllText(path);
    }
}
#endif
