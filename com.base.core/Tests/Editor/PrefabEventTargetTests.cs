using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

/// <summary>
/// A UnityEvent call saved in a Base prefab with no target does nothing at run time, silently: in 1.9.7
/// DebugMode.prefab never hid the ads debug buttons, so every player saw them.
/// </summary>
public class PrefabEventTargetTests
{
    private static readonly Regex EmptyCall =
        new Regex(@"- m_Target: \{fileID: 0\}\s+m_TargetAssemblyTypeName: [^\n]*\s+m_MethodName: (\S+)");

    [Test]
    public void EveryUnityEventCallInBasePrefabsHasATarget()
    {
        var broken = Directory.GetDirectories("Packages", "com.base.*")
            .SelectMany(p => Directory.GetFiles(p, "*.prefab", SearchOption.AllDirectories))
            .SelectMany(f => EmptyCall.Matches(File.ReadAllText(f)).Cast<Match>()
                .Select(m => $"{f}: {m.Groups[1].Value}"))
            .ToList();
        Assert.IsEmpty(broken, "UnityEvent calls with no target:\n" + string.Join("\n", broken));
    }
}
