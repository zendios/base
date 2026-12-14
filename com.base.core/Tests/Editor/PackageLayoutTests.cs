using System.IO;
using System.Linq;
using Base.Bootstrap;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>
/// Base is one package, com.base.core (+ com.base.adzative), since 1.10.0. Up to 1.9.9 it was four packages named
/// com.zen.*: a path or an assembly name left from then loads nothing in a game.
/// </summary>
public class PackageLayoutTests
{
    private static readonly string[] OldNames =
    {
        "com.zen" + ".core", "com.zen" + ".data", "com.zen" + ".ads", "com.zen" + ".plugins", "zen" + "_", "Zendios",
        "Zen" + ".Core", "Zen" + ".Data", "Zen" + ".Ads", "Zen" + ".Bootstrap", "Zen" + ".Samples",
    };

    private static readonly string[] Extensions = { ".cs", ".asmdef", ".json", ".prefab", ".asset", ".unity", ".txt", ".xml", ".preset" };

    [Test]
    public void NoOldPackageFolder()
    {
        Assert.IsEmpty(Directory.GetDirectories("Packages", "com.zen.*"));
    }

    [Test]
    public void NoOldPackageOrAssemblyName()
    {
        var left = Directory.GetDirectories("Packages", "com.base.*")
            .SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            .Where(f => Extensions.Contains(Path.GetExtension(f)) && Path.GetFileName(f) != nameof(PackageLayoutTests) + ".cs")
            .Where(f => { string text = File.ReadAllText(f); return OldNames.Any(text.Contains); })
            .Select(f => f.Replace('\\', '/')).ToList();
        Assert.IsEmpty(left, "old package / assembly names in:\n" + string.Join("\n", left));
    }

    [Test]
    public void EveryPackagePathInCodeExists()
    {
        var path = new Regex("\"(Packages/com\\.base\\.[^\"{}$]*[^\"{}$.])\"");
        var missing = Directory.GetDirectories("Packages", "com.base.*").Append("Assets/Samples/Base")
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .SelectMany(f => path.Matches(File.ReadAllText(f)).Cast<Match>().Select(m => m.Groups[1].Value))
            .Distinct().Where(p => !File.Exists(p) && !Directory.Exists(p)).ToList();
        Assert.IsEmpty(missing, "paths in code that do not exist:\n" + string.Join("\n", missing));
    }

    [Test]
    public void OldPackagesLeaveTheManifest()
    {
        const string manifest = "{\n  \"dependencies\": {\n    \"com.base.core\": \"1.10.0\",\n    \"com.zen.core\": \"1.9.9\",\n" +
                                "    \"com.zen.data\": \"1.9.9\",\n    \"com.zen.ads\": \"file:x.tgz\",\n    \"com.zen.plugins.adzative\": \"1.9.9\"\n  }\n}";
        string cleaned = BaseBootstrap.WithoutOldPackages(manifest);
        StringAssert.DoesNotContain("com.zen.", cleaned);
        Assert.AreEqual("{\n  \"dependencies\": {\n    \"com.base.core\": \"1.10.0\"\n  }\n}", cleaned);
    }

    [Test]
    public void ManifestWithoutOldPackagesIsNotTouched()
    {
        const string manifest = "{ \"dependencies\": { \"com.base.core\": \"1.10.0\", \"com.zen.mygame\": \"1.0.0\" } }";
        Assert.AreSame(manifest, BaseBootstrap.WithoutOldPackages(manifest));
    }
}
