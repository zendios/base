using System.Collections.Generic;
using System.Linq;
using Base.Setup;
using NUnit.Framework;

public class UnusedPackagesTests
{
    private static UnusedPackages.Row Row(string id, string usedBy = null) => new UnusedPackages.Row { id = id, usedBy = usedBy };

    [Test]
    public void Dependency_OfAPackageRemovedToo_IsUnused()
    {
        var rows = new List<UnusedPackages.Row> { Row("com.unity.formats.fbx"), Row("com.unity.timeline") };
        var deps = new Dictionary<string, string[]> { ["com.unity.formats.fbx"] = new[] { "com.unity.timeline" } };

        UnusedPackages.ResolveDependencies(rows, deps);

        Assert.IsNull(rows[1].usedBy);
        StringAssert.Contains("com.unity.formats.fbx", rows[1].note);
    }

    [Test]
    public void Dependency_OfAPackageThatStays_IsInUse_ThroughAChain()
    {
        var rows = new List<UnusedPackages.Row> { Row("com.unity.cinemachine", "used by game"), Row("com.unity.splines"), Row("com.unity.mathematics") };
        var deps = new Dictionary<string, string[]>
        {
            ["com.unity.cinemachine"] = new[] { "com.unity.splines" },
            ["com.unity.splines"] = new[] { "com.unity.mathematics" },
        };

        UnusedPackages.ResolveDependencies(rows, deps);

        Assert.AreEqual("needed by com.unity.cinemachine", rows[1].usedBy);
        Assert.AreEqual("needed by com.unity.splines", rows[2].usedBy);
    }

    [Test]
    public void Dependency_OfAnInstalledPackageNotListed_IsInUse()
    {
        var rows = new List<UnusedPackages.Row> { Row("com.unity.modules.physics") };
        var deps = new Dictionary<string, string[]> { ["com.unity.ugui"] = new[] { "com.unity.modules.physics" } };

        UnusedPackages.ResolveDependencies(rows, deps);

        Assert.AreEqual("needed by com.unity.ugui", rows[0].usedBy);
    }

    [Test]
    public void VersionDefine_IsAnOptionalReference()
    {
        const string asmdef = "{ \"name\": \"Unity.InputSystem\", \"references\": [], \"versionDefines\": [ { \"name\": \"com.unity.modules.xr\", " +
                              "\"expression\": \"1.0.0\", \"define\": \"UNITY_INPUT_SYSTEM_ENABLE_XR\" } ] }";

        Assert.IsTrue(UnusedPackages.OptionalIn(asmdef, "com.unity.modules.xr"));
        Assert.IsFalse(UnusedPackages.OptionalIn(asmdef, "com.unity.modules.physics"));
        Assert.IsFalse(UnusedPackages.OptionalIn("{ \"name\": \"com.unity.modules.xr\" }", "com.unity.modules.xr"));
    }

    [Test]
    public void AnalyticsOn_ReadsItsOwnSwitch()
    {
        const string on = "UnityConnectSettings:\n  m_Enabled: 0\n  UnityAnalyticsSettings:\n    m_Enabled: 1\n    m_TestMode: 0\n";
        const string off = "UnityConnectSettings:\n  m_Enabled: 1\n  UnityAnalyticsSettings:\n    m_Enabled: 0\n";

        Assert.IsTrue(UnusedPackages.AnalyticsOn(on));
        Assert.IsFalse(UnusedPackages.AnalyticsOn(off));
    }

    [Test]
    public void BakedOcclusion_IsANonNullReference()
    {
        Assert.IsTrue(UnusedPackages.HasBakedOcclusion("  m_OcclusionCullingData: {fileID: 11400000, guid: 0123456789abcdef0123456789abcdef, type: 2}"));
        Assert.IsFalse(UnusedPackages.HasBakedOcclusion("  m_OcclusionCullingData: {fileID: 0}"));
    }

    [Test]
    public void StringParts_FindAnAssemblyNamedForReflection()
    {
        const string source = "var t = Type.GetType(\"UnityEditor.Formats.Fbx.Exporter.ModelExporter, Unity.Formats.Fbx.Editor\");";

        CollectionAssert.Contains(UnusedPackages.StringParts(source).ToList(), "Unity.Formats.Fbx.Editor");
    }
}
