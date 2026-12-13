using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using Base.Ads;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Size of a native ad slot: the media keeps its aspect ratio in every fit mode, and the dp values of the MREC prefabs
/// are the ones of zen_mrec.xml in AdZative.aar (they were typed by hand: a layout change left the slot the old size).
/// </summary>
public class AdZativeSlotFitterTests
{
    private const float Aspect = 16f / 9f, ChromeDp = 102f, SideDp = 12f;
    private const string Aar = "Packages/com.zen.plugins.adzative/Plugins/Android/AdZative.aar";
    private const string Prefabs = "Packages/com.zen.ads/Runtime/Ads/Prefabs/";
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    // dpi 360 = Fold cover screen, 440 = Pixel 5; sizes in pixels
    [TestCase(AdZativeSlotFitter.FitMode.WidthControlsHeight, 360f, 900f, 720.6f)]
    [TestCase(AdZativeSlotFitter.FitMode.WidthControlsHeight, 440f, 900f, 768.2f)]
    [TestCase(AdZativeSlotFitter.FitMode.HeightControlsWidth, 360f, 863.4f, 700f)]
    [TestCase(AdZativeSlotFitter.FitMode.HeightControlsWidth, 440f, 778.8f, 700f)]
    [TestCase(AdZativeSlotFitter.FitMode.FitInParent, 360f, 863.4f, 700f)]
    [TestCase(AdZativeSlotFitter.FitMode.FitInParent, 440f, 778.8f, 700f)]
    [TestCase(AdZativeSlotFitter.FitMode.EnvelopeParent, 360f, 1000f, 776.8f)]
    [TestCase(AdZativeSlotFitter.FitMode.EnvelopeParent, 440f, 1000f, 824.4f)]
    public void Size_KeepsTheMediaAspect(AdZativeSlotFitter.FitMode mode, float dpi, float width, float height)
    {
        float chrome = ChromeDp * dpi / 160f, side = SideDp * dpi / 160f;
        Vector2 size = AdZativeSlotFitter.Size(mode, 900f, 700f, new Vector2(1000f, 700f), Aspect, chrome, side);
        Assert.AreEqual(width, size.x, 0.1f);
        Assert.AreEqual(height, size.y, 0.1f);
        Assert.AreEqual(Aspect, (size.x - side) / (size.y - chrome), 0.001f);
    }

    [Test]
    public void HeightControlsWidth_ShorterThanTheFixedRows_HasNoMedia()
    {
        Vector2 size = AdZativeSlotFitter.Size(AdZativeSlotFitter.FitMode.HeightControlsWidth, 0f, 50f, Vector2.zero, Aspect, 229.5f, 27f);
        Assert.AreEqual(27f, size.x, 0.01f);
    }

    [TestCase("AdZative_Mrec_Default")]
    [TestCase("AdZative_Mrec_IAP")]
    [TestCase("AdZative_Mrec_Open")]
    public void MrecPrefab_HasTheDpOfTheNativeLayout(string prefab)
    {
        XElement column = Layout("zen_mrec").Root.Elements().First();
        var rows = column.Elements().ToList();
        Assert.AreEqual(3, rows.Count, "zen_mrec.xml: header, media, CTA");
        float padding = Dp(column, "padding");
        Assert.AreEqual("0dp", (string)rows[1].Attribute(Android + "layout_height"), "the media takes the height left");
        float chrome = 2f * padding + Dp(rows[0], "layout_height") + Dp(rows[1], "layout_marginTop") + Dp(rows[2], "layout_marginTop") + Dp(rows[2], "layout_height");

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + prefab + ".prefab");
        Assert.IsNotNull(asset, prefab);
        var fitters = asset.GetComponentsInChildren<AdZativeSlotFitter>(true);
        Assert.IsNotEmpty(fitters, prefab);
        foreach (var fitter in fitters)
        {
            var serialized = new SerializedObject(fitter);
            Assert.AreEqual(chrome, serialized.FindProperty("chromeDp").floatValue, 0.01f, "chromeDp");
            Assert.AreEqual(2f * padding, serialized.FindProperty("sidePaddingDp").floatValue, 0.01f, "sidePaddingDp");
        }
    }

    private static XDocument Layout(string name)
    {
        using (ZipArchive aar = ZipFile.OpenRead(Path.GetFullPath(Aar)))
        using (Stream stream = aar.GetEntry($"res/layout/{name}.xml").Open())
            return XDocument.Load(stream);
    }

    private static float Dp(XElement view, string attribute)
    {
        string value = (string)view.Attribute(Android + attribute);
        Assert.IsTrue(value != null && value.EndsWith("dp"), $"{view.Name.LocalName} android:{attribute} = {value}");
        return float.Parse(value.Substring(0, value.Length - 2), System.Globalization.CultureInfo.InvariantCulture);
    }
}
