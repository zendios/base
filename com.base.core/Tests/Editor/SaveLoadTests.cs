using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Text;
using Base;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// How DataManager loads each kind of save file a player can have when a game moves to this Base:
/// none, this Base's JSON (with "sections"), an older Base's readable JSON (no "sections": game fields at the top
/// level), an older Base's BinaryFormatter file, and a damaged file. The game's own data of an old save must reach
/// the game through OnLegacySaveLoaded, the original file must be kept, and the next load must not convert again.
/// Runs on a save file of its own (SAVEFILE set to a test name); the game's real save is not touched.
/// </summary>
public class SaveLoadTests
{
    private const string TestFile = "base_save_load_test";
    private const int BuildCode = 900000001;
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    // A save written by the old Assets/Base copy of a game: userData next to the game's own fields, no "sections".
    // boardData holds the text "sections" (inside a string and as a nested key) to show only a top-level key counts.
    private const string OldJsonSave =
        "{\"version\":\"1.0\",\"timestamp\":1764900000," +
        "\"userData\":{\"_isNew\":false,\"_isVip\":true,\"_totalSoftCurrency\":1234,\"_versionCurrent\":260502100}," +
        "\"itemDatas\":[]," +
        "\"playerProfile\":{\"currentLevel\":30,\"note\":\"\\\"sections\\\":[] in a string\"}," +
        "\"boardData\":{\"score\":35,\"sections\":[{\"key\":\"x\",\"json\":\"{}\"}]}}";

    private string savePath;
    private GameObject go;
    private object oldSaveFile;
    private readonly List<string> legacyJson = new List<string>();

    [SetUp]
    public void SetUp()
    {
        legacyJson.Clear();   // NUnit keeps one instance of the class for all its tests
        typeof(FileData).GetMethod("Init", Any)?.Invoke(null, null);
        var field = typeof(DataManager).BaseType.GetField("SAVEFILE", Any);
        oldSaveFile = field.GetValue(null);
        field.SetValue(null, TestFile);
        savePath = Path.Combine(Application.persistentDataPath, TestFile + ".gd");
        DeleteTestFiles();
        go = new GameObject("SaveLoadTests DataManager") { hideFlags = HideFlags.HideAndDontSave };
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(go);
        ResetStatics();
        typeof(DataManager).BaseType.GetField("SAVEFILE", Any).SetValue(null, oldSaveFile);
        DeleteTestFiles();
    }

    [Test]
    public void NoSave_NewPlayer_NoLegacyEvent()
    {
        Load();

        Assert.IsTrue(DataManager.UserData.isNew);
        Assert.IsEmpty(legacyJson);
        Assert.IsFalse(DataManager.IsLegacySaveMigrated);
        Assert.IsEmpty(VersionBackups(), "a new player has nothing to back up");
    }

    [Test]
    public void NewBuild_BacksUpThePreviousBuildsSave_BeforeSaving()
    {
        Load(100);
        DataManager.UserData.totalSoftCurrency = 10;
        DataManager.Save(false);
        var written = File.ReadAllBytes(savePath);

        Load(100);
        Assert.IsEmpty(VersionBackups(), "same build: no backup");

        Load(200);
        CollectionAssert.AreEqual(new[] { "v100" }, VersionBackups());
        CollectionAssert.AreEqual(written, File.ReadAllBytes(savePath + ".v100"), "the bytes build 100 wrote");
        Assert.AreEqual(10, DataManager.UserData.totalSoftCurrency);
        Assert.AreEqual(200, DataManager.UserData.versionCurrent);
    }

    [Test]
    public void NewBuild_KeepsTheTwoNewestBackups()
    {
        Load(100);
        DataManager.Save(false);
        foreach (var build in new[] { 200, 300, 400 })
        {
            Load(build);
            DataManager.Save(false);
        }

        CollectionAssert.AreEquivalent(new[] { "v200", "v300" }, VersionBackups());
    }

    [Test]
    public void OldJsonSave_AlsoBackedUpByVersion()
    {
        WriteSave(OldJsonSave);

        Load();

        CollectionAssert.AreEqual(new[] { "v260502100" }, VersionBackups());
        Assert.AreEqual(OldJsonSave, Decrypt(File.ReadAllBytes(savePath + ".v260502100")));
    }

    [Test]
    public void SaveOfThisBase_HasSectionsKey_LoadsWithoutLegacyEvent()
    {
        Load();
        DataManager.UserData.totalSoftCurrency = 77;
        DataManager.Save(false);
        StringAssert.Contains("\"sections\":", ReadSave(), "Base 1.5+ always writes the sections key: it marks the format");

        Load();

        Assert.AreEqual(77, DataManager.UserData.totalSoftCurrency);
        Assert.IsEmpty(legacyJson);
        Assert.IsFalse(DataManager.IsLegacySaveMigrated);
        Assert.IsFalse(File.Exists(savePath + ".legacy"));
    }

    [Test]
    public void OldJsonSave_GameFieldsReachOnLegacySaveLoaded_Once()
    {
        WriteSave(OldJsonSave);

        Load();

        Assert.AreEqual(1, legacyJson.Count, "OnLegacySaveLoaded raised once with the old JSON");
        StringAssert.Contains("\"playerProfile\":{\"currentLevel\":30", legacyJson[0]);
        StringAssert.Contains("\"boardData\":{\"score\":35", legacyJson[0]);
        Assert.IsTrue(DataManager.IsLegacySaveMigrated);
        Assert.AreEqual(1234, DataManager.UserData.totalSoftCurrency, "userData kept");
        Assert.IsTrue(DataManager.UserData.isVIP, "VIP kept");
        Assert.IsFalse(DataManager.UserData.isNew, "an existing player");
        Assert.AreEqual(OldJsonSave, Decrypt(File.ReadAllBytes(savePath + ".legacy")), "original kept as .gd.legacy");
        StringAssert.Contains("\"sections\":", ReadSave(), "rewritten in this Base's format at once");

        Load();

        Assert.AreEqual(1, legacyJson.Count, "the second load is this Base's format: no second conversion");
        Assert.AreEqual(1234, DataManager.UserData.totalSoftCurrency);
    }

    [Test]
    public void OldBinarySave_StillConverted()
    {
        WriteBinarySave();
        // Base.dll's LoadJson logs an error before DataManager reads the file as BinaryFormatter: expected here.
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

        Load();

        Assert.AreEqual(1, legacyJson.Count);
        StringAssert.Contains("\"stageReached\":12", legacyJson[0]);
        Assert.AreEqual(555, DataManager.UserData.totalSoftCurrency);
        Assert.IsTrue(File.Exists(savePath + ".legacy"));

        Load();

        Assert.AreEqual(1, legacyJson.Count, "no second conversion");
    }

    [Test]
    public void DamagedSave_KeptAside_NoLegacyEvent()
    {
        File.WriteAllBytes(savePath, Encoding.UTF8.GetBytes("not a save"));
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

        Load();

        Assert.IsEmpty(legacyJson);
        Assert.IsTrue(File.Exists(savePath + ".unreadable"));
    }

    [TestCase("{\"a\":1,\"sections\":[]}", true)]
    [TestCase("{ \"sections\" : [] }", true)]
    [TestCase("{\"userData\":{},\"x\":\"q\\\"\",\"sections\":[{\"key\":\"k\",\"json\":\"{\\\"sections\\\":1}\"}]}", true)]
    [TestCase(OldJsonSave, false)]
    [TestCase("{\"a\":{\"sections\":[]}}", false)]
    [TestCase("{\"a\":[{\"sections\":[]}]}", false)]
    [TestCase("{\"a\":\"\\\"sections\\\":[]\"}", false)]
    [TestCase("{\"sectionsOld\":[],\"mysections\":[]}", false)]
    [TestCase("{\"a\":\"sections\"}", false)]
    [TestCase("", false)]
    public void HasTopLevelKey_OnlyTheFirstLevelCounts(string json, bool expected)
    {
        var method = typeof(DataManager).GetMethod("HasTopLevelKey", Any);
        Assert.AreEqual(expected, method.Invoke(null, new object[] { json, "sections" }));
    }

    // --- helpers ---

    // DataManager outside Play Mode: what Awake + Start do, without DontDestroyOnLoad.
    private void Load(int buildCode = BuildCode)
    {
        ResetStatics();
        DataManager.OnLegacySaveLoaded += legacyJson.Add;
        var dm = go.GetComponent<DataManager>() ?? go.AddComponent<DataManager>();
        typeof(DataManager).GetProperty("instance", Any).SetValue(null, dm);
        typeof(DataManager).GetField("bundleVersion", Any).SetValue(dm, buildCode);
        Drain((IEnumerator)typeof(DataManager).GetMethod("Load", Any).Invoke(dm, null));
    }

    private static void ResetStatics() => typeof(DataManager).GetMethod("ResetStatics", Any).Invoke(null, null);

    private static void Drain(IEnumerator routine)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            if (top.Current is IEnumerator nested) stack.Push(nested);
        }
    }

    private void DeleteTestFiles()
    {
        var dir = Application.persistentDataPath;
        if (!Directory.Exists(dir))
            return;
        foreach (var f in Directory.GetFiles(dir, TestFile + ".gd*"))
            File.Delete(f);
    }

    private string[] VersionBackups() => Directory.GetFiles(Path.GetDirectoryName(savePath), TestFile + ".gd.v*")
        .Select(f => Path.GetFileName(f).Substring((TestFile + ".gd.").Length)).OrderBy(x => x).ToArray();

    private string ReadSave() => Decrypt(File.ReadAllBytes(savePath));

    private void WriteSave(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(savePath));
        using (var aes = Aes.Create())
        using (var enc = aes.CreateEncryptor(FileData.GetKey(), FileData.GetIV()))
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            File.WriteAllBytes(savePath, enc.TransformFinalBlock(bytes, 0, bytes.Length));
        }
    }

    private static string Decrypt(byte[] bytes)
    {
        using (var aes = Aes.Create())
        using (var dec = aes.CreateDecryptor(FileData.GetKey(), FileData.GetIV()))
            return Encoding.UTF8.GetString(dec.TransformFinalBlock(bytes, 0, bytes.Length));
    }

    [Serializable] private class OldUser { public int _totalSoftCurrency; public int _versionCurrent; }
    [Serializable] private class OldGameData { public OldUser userData; public int stageReached; }

    private void WriteBinarySave()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(savePath));
        using (var fs = File.Create(savePath))
        {
#pragma warning disable SYSLIB0011, CS0618
            new BinaryFormatter().Serialize(fs, new OldGameData
            {
                userData = new OldUser { _totalSoftCurrency = 555, _versionCurrent = 260502100 },
                stageReached = 12
            });
#pragma warning restore SYSLIB0011, CS0618
        }
    }
}
