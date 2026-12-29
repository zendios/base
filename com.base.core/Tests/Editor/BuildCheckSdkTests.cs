using System.Collections.Generic;
using System.Linq;
using Base.Ads;
using Base.Setup;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Build Check: SDKs that are off, USE_ symbols that do not match them, and only the platform being built.</summary>
public class BuildCheckSdkTests
{
    private static readonly string[] Symbols = { "USE_ADMOB", "USE_ADZATIVE", "USE_FIREBASE", "USE_APPSFLYER", "USE_IN_APP_PURCHASE", "USE_IN_APP_REVIEW", "USE_IN_APP_UPDATE" };
    private static readonly string[] Assemblies =
    {
        "GoogleMobileAds", "AdZative", "Firebase.App", "Firebase.Analytics", "Firebase.RemoteConfig", "Firebase.Crashlytics",
        "AppsFlyer", "Unity.Purchasing", "Google.Play.Review", "Google.Play.AppUpdate",
    };

    private static List<SetupIssue> Check(IEnumerable<string> symbols, IEnumerable<string> assemblies, bool ios = false) =>
        BuildCheck.CheckSymbols(symbols.ToArray(), assemblies.ToArray(), MessageType.Error, ios);

    [Test]
    public void EverySdkOn_ReportsNothing() => Assert.IsEmpty(Check(Symbols, Assemblies));

    [TestCase("USE_ADMOB", "GoogleMobileAds", "AdMob is OFF", MessageType.Error)]
    [TestCase("USE_FIREBASE", "Firebase.App", "Firebase is OFF", MessageType.Error)]
    [TestCase("USE_APPSFLYER", "AppsFlyer", "AppsFlyer is OFF", MessageType.Error)]
    [TestCase("USE_IN_APP_PURCHASE", "Unity.Purchasing", "Unity IAP is OFF", MessageType.Warning)]
    [TestCase("USE_IN_APP_REVIEW", "Google.Play.Review", "In-App Review is OFF", MessageType.Info)]
    public void SdkOff_IsReportedOnce(string symbol, string assembly, string message, MessageType type)
    {
        var issue = Check(Symbols.Where(s => s != symbol), Assemblies.Where(a => a != assembly)).Single();
        StringAssert.StartsWith(message, issue.message);
        Assert.AreEqual(type, issue.type);
    }

    [Test]
    public void EverySymbol_MustMatchItsSdk()
    {
        foreach (string symbol in Symbols)
            StringAssert.Contains(symbol + " is missing from the Android", Check(Symbols.Where(s => s != symbol), Assemblies).Single().message);
        Assert.AreEqual(Symbols.Length, Check(Symbols, new string[0]).Count(i => i.type == MessageType.Error && i.message.Contains("is not installed")));
    }

    [Test]
    public void Extras_AreReportedOnlyWhenTheyDoNotMatch()
    {
        StringAssert.Contains("USE_FIREBASE_MESSAGE is missing", Check(Symbols, Assemblies.Append("Firebase.Messaging")).Single().message);
        StringAssert.Contains("Notifications is not installed", Check(Symbols.Append("USE_NOTIFICATIONS"), Assemblies).Single().message);
    }

    [Test]
    public void Ios_SkipsGooglePlay() =>
        Assert.IsEmpty(Check(Symbols.Where(s => !s.StartsWith("USE_IN_APP_REVIEW") && s != "USE_IN_APP_UPDATE"), Assemblies, true));

    [Test]
    public void FirebasePartMissing_IsReported() =>
        StringAssert.StartsWith("Firebase Remote Config is OFF", Check(Symbols, Assemblies.Where(a => a != "Firebase.RemoteConfig")).Single().message);

    [TestCase("Android", "bad-android")]
    [TestCase("iOS", "bad-ios")]
    public void AdIds_OnlyThePlatformBuilt(string platform, string expected)
    {
        var ids = ScriptableObject.CreateInstance<AdIds>();
        ids.AddMissingPlacements();
        var entry = ids.entries.First(e => e.placement != PlacementType.None);
        entry.android.Clear();
        entry.ios.Clear();
        entry.android.Add("bad-android");
        entry.ios.Add("bad-ios");
        var errors = BuildCheck.CheckIds(ids, null, MessageType.Error, platform).Where(i => i.type == MessageType.Error).ToList();
        Object.DestroyImmediate(ids);
        StringAssert.Contains(expected, errors.Single().message);
    }
}
