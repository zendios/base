using System.IO;
using System.Linq;
using System.Reflection;
using Base.Setup;
using NUnit.Framework;
using UnityEditor;

/// <summary>
/// Base > Setup picks the Splash template from the orientation the Player Settings allow. Before 1.9.2 a game on
/// Auto Rotation with only portrait allowed (V98, Z02, Z03) got the landscape Splash. A Splash whose ads prefab does
/// not match is now an error, and Replace puts the right template at Build Settings index 0 with the same build code.
/// </summary>
public class SplashOrientationTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const string TestFolder = "Assets/ZenSplashOrientationTest";

    private UIOrientation defaultOrientation;
    private bool portrait, portraitUpsideDown, landscapeLeft, landscapeRight;
    private EditorBuildSettingsScene[] scenes;

    [SetUp]
    public void SetUp()
    {
        defaultOrientation = PlayerSettings.defaultInterfaceOrientation;
        portrait = PlayerSettings.allowedAutorotateToPortrait;
        portraitUpsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
        landscapeLeft = PlayerSettings.allowedAutorotateToLandscapeLeft;
        landscapeRight = PlayerSettings.allowedAutorotateToLandscapeRight;
        scenes = EditorBuildSettings.scenes;
    }

    [TearDown]
    public void TearDown()
    {
        PlayerSettings.defaultInterfaceOrientation = defaultOrientation;
        PlayerSettings.allowedAutorotateToPortrait = portrait;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = portraitUpsideDown;
        PlayerSettings.allowedAutorotateToLandscapeLeft = landscapeLeft;
        PlayerSettings.allowedAutorotateToLandscapeRight = landscapeRight;
        EditorBuildSettings.scenes = scenes;
        if (AssetDatabase.IsValidFolder(TestFolder))
            AssetDatabase.DeleteAsset(TestFolder);
    }

    private static object Call(string method, params object[] args) =>
        typeof(SplashSetupModule).GetMethod(method, Any).Invoke(null, args);

    private static void Orientation(UIOrientation def, bool p, bool pud, bool ll, bool lr)
    {
        // Unity turns Portrait back on when every auto-rotation flag is off: switch the wanted ones on first.
        if (p) PlayerSettings.allowedAutorotateToPortrait = true;
        if (pud) PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
        if (ll) PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        if (lr) PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = p;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = pud;
        PlayerSettings.allowedAutorotateToLandscapeLeft = ll;
        PlayerSettings.allowedAutorotateToLandscapeRight = lr;
        PlayerSettings.defaultInterfaceOrientation = def;
    }

    private static string Template(bool isPortrait)
    {
        var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(SplashSetupModule).Assembly);
        return Path.Combine(info.resolvedPath, "Templates~", (string)Call("TemplateName", isPortrait));
    }

    [TestCase(UIOrientation.Portrait, false, false, true, true, true, TestName = "Portrait default")]
    [TestCase(UIOrientation.AutoRotation, true, false, false, false, true, TestName = "Auto, portrait only (V98)")]
    [TestCase(UIOrientation.AutoRotation, true, true, false, false, true, TestName = "Auto, portrait + upside down (Z02, Z03)")]
    [TestCase(UIOrientation.AutoRotation, false, false, true, true, false, TestName = "Auto, landscape only (V02, V03, V19)")]
    [TestCase(UIOrientation.AutoRotation, true, true, true, true, false, TestName = "Auto, every orientation")]
    [TestCase(UIOrientation.LandscapeLeft, true, false, false, false, false, TestName = "Landscape default")]
    public void IsPortraitGame(UIOrientation def, bool p, bool pud, bool ll, bool lr, bool expected)
    {
        Orientation(def, p, pud, ll, lr);
        Assert.AreEqual(expected, Call("IsPortraitGame"));
    }

    [Test]
    public void Templates_AreRecognised()
    {
        Assert.AreEqual(true, Call("SplashIsPortrait", Template(true)));
        Assert.AreEqual(false, Call("SplashIsPortrait", Template(false)));
    }

    [Test]
    public void LandscapeSplashInPortraitGame_IsAnError_ReplacePutsThePortraitTemplateFirst()
    {
        Orientation(UIOrientation.AutoRotation, true, false, false, false);
        Directory.CreateDirectory(TestFolder);
        string wrong = TestFolder + "/Splash_Landscape.unity";
        File.Copy(Template(false), wrong);
        AssetDatabase.ImportAsset(wrong);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(wrong, true) }
            .Concat(scenes.Where(s => s.path != wrong)).ToArray();

        var issue = new SplashSetupModule().Check().FirstOrDefault(i => i.fixLabel == "Replace");
        Assert.IsNotNull(issue, "a landscape Splash in a portrait game is reported");
        Assert.AreEqual(MessageType.Error, issue.type);

        issue.fix();

        string first = EditorBuildSettings.scenes[0].path;
        Assert.AreEqual("Assets/Scenes/" + Call("TemplateName", true), first);
        Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == wrong), "the old Splash leaves the Build Settings");
        Assert.IsTrue(File.Exists(wrong), "the old Splash is kept on disk");
        StringAssert.Contains("value: " + PlayerSettings.Android.bundleVersionCode, File.ReadAllText(first), "same build code");
        Assert.IsFalse(new SplashSetupModule().Check().Any(i => i.fixLabel == "Replace"), "nothing left to replace");
    }
}
