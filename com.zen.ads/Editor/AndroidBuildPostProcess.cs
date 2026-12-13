#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

/// <summary>
/// Fixes the manifest Unity generates (unityLibrary), after Unity wrote it:
///  - configuration changes Unity's own list misses: Unity replaces android:configChanges of its activity (the value in
///    Assets/Plugins/Android/AndroidManifest.xml is dropped). For those changes Android recreates the activity, and a
///    Unity 6 player cannot be created twice in one process (UnityFoldingFeaturesWrapper is static): the game closes,
///    e.g. when the player turns on bold font.
///  - the screen orientation feature: Google Play takes an activity locked to portrait (or landscape) as a required
///    android.hardware.screen.portrait (.landscape) and hides the game from devices without it (Play Console:
///    "Required hardware feature declarations are restricting your app's availability"). The feature of the activity's
///    own orientation is declared optional; an activity that rotates freely needs none.
/// </summary>
public class AndroidBuildPostProcess : IPostGenerateGradleAndroidProject
{
    private const string AndroidNamespace = "http://schemas.android.com/apk/res/android";

    /// <summary>Configuration change and the API level that defines it (the build needs compileSdk at least that).</summary>
    private static readonly (string name, int api)[] MissingConfigChanges =
    {
        ("colorMode", 26), ("fontWeightAdjustment", 31), ("grammaticalGender", 34), ("assetsPaths", 35),
        ("resourcesUnused", 36),
    };

    private static readonly string[] PortraitOrientations = { "portrait", "reversePortrait", "sensorPortrait", "userPortrait" };
    private static readonly string[] LandscapeOrientations =
        { "landscape", "reverseLandscape", "sensorLandscape", "userLandscape" };

    public int callbackOrder => 9;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
        var document = new XmlDocument { PreserveWhitespace = true };
        document.Load(manifestPath);
        var names = new XmlNamespaceManager(document.NameTable);
        names.AddNamespace("android", AndroidNamespace);

        int compileSdk = CompileSdk(Path.Combine(path, "build.gradle"));
        bool isChanged = false;
        var activities = document.SelectNodes(
            "/manifest/application/activity[meta-data/@android:name='unityplayer.UnityActivity']", names);
        foreach (XmlElement activity in activities)
        {
            isChanged |= AddConfigChanges(activity, compileSdk);
            isChanged |= MakeOrientationOptional(document, names, activity);
        }
        if (isChanged)
            document.Save(manifestPath);
    }

    private static bool AddConfigChanges(XmlElement activity, int compileSdk)
    {
        var changes = activity.GetAttribute("configChanges", AndroidNamespace).Split('|')
            .Where(c => c.Length > 0).ToList();
        var added = MissingConfigChanges.Where(c => c.api <= compileSdk && !changes.Contains(c.name))
            .Select(c => c.name).ToList();
        if (added.Count == 0)
            return false;
        activity.SetAttribute("configChanges", AndroidNamespace, string.Join("|", changes.Concat(added)));
        Debug.Log($"[Base Android] {activity.GetAttribute("name", AndroidNamespace)} handles {string.Join(", ", added)} " +
                  "itself: Android no longer recreates it (Unity 6 closes the game then)");
        return true;
    }

    /// <summary>Declares the screen feature of the activity's locked orientation with android:required="false".</summary>
    private static bool MakeOrientationOptional(XmlDocument document, XmlNamespaceManager names, XmlElement activity)
    {
        string orientation = activity.GetAttribute("screenOrientation", AndroidNamespace);
        string feature = PortraitOrientations.Contains(orientation) ? "android.hardware.screen.portrait"
            : LandscapeOrientations.Contains(orientation) ? "android.hardware.screen.landscape"
            : null;
        if (feature == null)
            return false;

        var manifest = document.DocumentElement;
        var element = (XmlElement)manifest.SelectSingleNode($"uses-feature[@android:name='{feature}']", names);
        if (element == null)
        {
            element = document.CreateElement("uses-feature");
            element.SetAttributeNode(AndroidAttribute(document, "name")).Value = feature;
            manifest.InsertBefore(element, manifest.SelectSingleNode("application"));
        }
        if (element.GetAttribute("required", AndroidNamespace) == "false")
            return false;
        if (!element.HasAttribute("required", AndroidNamespace))
            element.SetAttributeNode(AndroidAttribute(document, "required"));
        element.SetAttribute("required", AndroidNamespace, "false");
        Debug.Log($"[Base Android] screenOrientation {orientation}: {feature} is optional, Google Play no longer hides " +
                  "the game from devices without it");
        return true;
    }

    /// <summary>An android: attribute written with the manifest's own prefix.</summary>
    private static XmlAttribute AndroidAttribute(XmlDocument document, string name) =>
        document.CreateAttribute("android", name, AndroidNamespace);

    /// <summary>compileSdk of the generated unityLibrary; 0 when not found (then nothing is added).</summary>
    private static int CompileSdk(string gradlePath)
    {
        var match = Regex.Match(File.ReadAllText(gradlePath), @"compileSdk(?:Version)?\s*(?:=\s*)?(\d+)");
        return match.Success ? int.Parse(match.Groups[1].Value) : 0;
    }
}
#endif
