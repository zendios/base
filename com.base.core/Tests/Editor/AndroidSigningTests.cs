using System.Diagnostics;
using System.IO;
using Base.Setup;
using NUnit.Framework;

/// <summary>The keystore passwords of Base > Hub > Android Signing, with a throwaway keystore and made-up passwords.</summary>
public class AndroidSigningTests
{
    private string folder;

    [SetUp]
    public void SetUp()
    {
        if (!AndroidSigning.Supported)
            Assert.Ignore("Windows only");
        folder = Path.Combine(Path.GetTempPath(), "base-signing-" + Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (folder != null && Directory.Exists(folder))
            Directory.Delete(folder, true);
    }

    [Test]
    public void SavedPasswords_ComeBack_AndAreNotReadableInTheFile()
    {
        string file = Path.Combine(folder, "sub", "game.txt");
        AndroidSigning.Write(file, "store é 1\"&", "key2");

        Assert.IsTrue(AndroidSigning.Read(file, out string store, out string key));
        Assert.AreEqual("store é 1\"&", store);
        Assert.AreEqual("key2", key);
        StringAssert.DoesNotContain("key2", File.ReadAllText(file));
    }

    [Test]
    public void IncompleteFile_IsRefused()
    {
        string file = Path.Combine(folder, "game.txt");
        File.WriteAllText(file, "one line");
        Assert.IsFalse(AndroidSigning.Read(file, out _, out _));
    }

    [Test]
    public void Check_AcceptsTheRightPasswords_AndRefusesWrongOnes()
    {
        if (!File.Exists(AndroidSigning.Keytool))
            Assert.Ignore("No Android Build Support");
        string keystore = Path.Combine(folder, "my game@1.keystore");
        // JKS: the only type where the alias has its own password
        using (var p = Process.Start(new ProcessStartInfo(AndroidSigning.Keytool, $"-genkeypair -storetype JKS -keystore \"{keystore}\" -alias game " +
            "-storepass storePass1 -keypass keyPass1 -keyalg RSA -dname CN=test") { UseShellExecute = false, CreateNoWindow = true }))
            p.WaitForExit();

        Assert.IsNull(AndroidSigning.Check(keystore, "game", "storePass1", "keyPass1"));
        Assert.IsNotNull(AndroidSigning.Check(keystore, "game", "wrongPass", "keyPass1"));
        Assert.IsNotNull(AndroidSigning.Check(keystore, "game", "storePass1", "wrongPass"));
        Assert.IsNotNull(AndroidSigning.Check(keystore, "other", "storePass1", "keyPass1"));
        Assert.IsNotNull(AndroidSigning.Check(keystore + "x", "game", "storePass1", "keyPass1"));
    }

    [Test]
    public void Check_Pkcs12_RefusesAnotherAliasPassword()
    {
        if (!File.Exists(AndroidSigning.Keytool))
            Assert.Ignore("No Android Build Support");
        string keystore = Path.Combine(folder, "pkcs12.keystore");
        using (var p = Process.Start(new ProcessStartInfo(AndroidSigning.Keytool, $"-genkeypair -storetype PKCS12 -keystore \"{keystore}\" -alias game " +
            "-storepass storePass1 -keyalg RSA -dname CN=test") { UseShellExecute = false, CreateNoWindow = true }))
            p.WaitForExit();

        Assert.IsNull(AndroidSigning.Check(keystore, "game", "storePass1", "storePass1"));
        Assert.IsNotNull(AndroidSigning.Check(keystore, "game", "storePass1", "otherPass1"));
    }
}
