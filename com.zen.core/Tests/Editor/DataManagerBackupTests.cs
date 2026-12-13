using System.IO;
using System.Reflection;
using NUnit.Framework;

/// <summary>
/// The old save is backed up before Base converts it. In 1.9.7 a failed copy still returned the backup path, and the
/// only copy of the save was overwritten.
/// </summary>
public class DataManagerBackupTests
{
    private static string Backup(string path, string suffix) =>
        (string)typeof(DataManager).GetMethod("BackupSaveFile", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new object[] { path, suffix });

    [Test]
    public void FailedCopy_ReturnsNull()
    {
        UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
        Assert.IsNull(Backup(Path.Combine(Path.GetTempPath(), "BaseNoSuchSave.gd"), ".legacy"));
    }

    [Test]
    public void Copy_ReturnsTheBackupWithTheSameBytes()
    {
        string save = Path.Combine(Path.GetTempPath(), "BaseBackupTest.gd");
        File.WriteAllBytes(save, new byte[] { 1, 2, 3 });
        string backup = Backup(save, ".legacy");
        try
        {
            CollectionAssert.AreEqual(File.ReadAllBytes(save), File.ReadAllBytes(backup));
        }
        finally
        {
            File.Delete(save);
            if (backup != null)
                File.Delete(backup);
        }
    }
}
