using System.IO;
using System.Linq;
using System.Reflection;
using Base;
using Base.Setup;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Base > Setup picks the Splash template from the orientation the Player Settings allow. Before 1.9.2 a game on
/// Auto Rotation with only portrait allowed (V98, Z02, Z03) got the landscape Splash. A Splash whose ads prefab does
/// not match is a warning, and Replace puts the right template at Build Settings index 0 with the DataManager settings of
/// the old Splash. The tests leave the project as they found it: Player Settings, Build Settings and the template copy
/// in Assets/Scenes (zen-unity has one) are put back.
/// </summary>
public class SplashOrientationTests
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const string TestFolder = "Assets/ZenSplashOrientationTest";

    private UIOrientation defaultOrientation;
    private bool portrait, portraitUpsideDown, landscapeLeft, landscapeRight;
    private EditorBuildSettingsScene[] scenes;
    private int androidBuild;
    private string iosBuild;
    private string target;
    private byte[] targetBytes;

    [SetUp]
    public void SetUp()
    {
        defaultOrientation = PlayerSettings.defaultInterfaceOrientation;
        portrait = PlayerSettings.allowedAutorotateToPortrait;
        portraitUpsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
        landscapeLeft = PlayerSettings.allowedAutorotateToLandscapeLeft;
        landscapeRight = PlayerSettings.allowedAutorotateToLandscapeRight;
        scenes = EditorBuildSettings.scenes;
        androidBuild = PlayerSettings.Android.bundleVersionCode;   // a Splash's DataManager writes its build code here
        iosBuild = PlayerSettings.iOS.buildNumber;
        target = "Assets/Scenes/" + Call("TemplateName", true);
        targetBytes = File.Exists(target) ? File.ReadAllBytes(target) : null;
    }

    [TearDown]
    public void TearDown()
    {
        Orientation(defaultOrientation, portrait, portraitUpsideDown, landscapeLeft, landscapeRight);
        PlayerSettings.Android.bundleVersionCode = androidBuild;
        PlayerSettings.iOS.buildNumber = iosBuild;
        EditorBuildSettings.scenes = scenes;
        var open = EditorSceneManager.GetSceneByPath(target);
        if (open.isLoaded)
            EditorSceneManager.CloseScene(open, true);
        if (targetBytes != null)
        {
            File.WriteAllBytes(target, targetBytes);
            AssetDatabase.ImportAsset(target);
        }
        else if (File.Exists(target))
        {
            AssetDatabase.DeleteAsset(target);
        }
        if (AssetDatabase.IsValidFolder(TestFolder))
            AssetDatabase.DeleteAsset(TestFolder);
        AssetDatabase.SaveAssets();   // writes the restored Player Settings back to ProjectSettings.asset
    }

    private static object Call(string method, params object[] args) =>
        typeof(SplashSetupModule).GetMethod(method, Any).Invoke(null, args);

    private static void Orientation(UIOrientation def, bool p, bool pud, bool ll, bool lr)
    {
        // Unity turns Portrait back on when every auto-rotation flag is off: switch the wanted ones on first. The flags
        // are set under Auto Rotation, then the default orientation.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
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
    public void LandscapeSplashInPortraitGame_IsAWarning_ReplaceKeepsTheDataManagerSettings()
    {
        Orientation(UIOrientation.AutoRotation, true, false, false, false);
        Directory.CreateDirectory(TestFolder);
        string wrong = TestFolder + "/Splash_Landscape.unity";
        File.Copy(Template(false), wrong);
        AssetDatabase.ImportAsset(wrong);
        var config = ScriptableObject.CreateInstance<GameDatasConfigBase>();
        AssetDatabase.CreateAsset(config, TestFolder + "/TestGameDatasConfig.asset");
        EditDataManager(wrong, so =>
        {
            so.FindProperty("gameDatasConfig").objectReferenceValue = config;
            so.FindProperty("bundleVersion").intValue = 123456;
        });
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(wrong, true) }
            .Concat(scenes.Where(s => s.path != wrong)).ToArray();

        var issues = new SplashSetupModule().Check().ToList();
        var issue = issues.FirstOrDefault(i => i.fixLabel == "Replace");
        Assert.IsNotNull(issue, "a landscape Splash in a portrait game is reported");
        Assert.AreEqual(MessageType.Warning, issue.type, "the game still runs: not an error");

        issue.fix();

        Assert.AreEqual(target, EditorBuildSettings.scenes[0].path);
        Assert.IsFalse(EditorBuildSettings.scenes.Any(s => s.path == wrong), "the old Splash leaves the Build Settings");
        Assert.IsTrue(File.Exists(wrong), "the old Splash is kept on disk");
        EditDataManager(target, so =>
        {
            Assert.AreEqual(config, so.FindProperty("gameDatasConfig").objectReferenceValue, "same GameDatasConfig");
            Assert.AreEqual(123456, so.FindProperty("bundleVersion").intValue, "same build code");
        });
        Assert.IsFalse(new SplashSetupModule().Check().Any(i => i.fixLabel == "Replace"), "nothing left to replace");
    }

    // Opens the scene, runs the edit on its DataManager, saves and closes it.
    private static void EditDataManager(string path, System.Action<SerializedObject> edit)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            var manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DataManager>(true)).First();
            var so = new SerializedObject(manager);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
