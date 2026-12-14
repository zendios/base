using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Root RectTransform of the ad prefabs a game drops into its own canvas. Their root is a Canvas, and Unity saves the
/// RectTransform of a root Canvas as zeros when the prefab is saved in Prefab Mode: in 1.6.0 that shipped a banner
/// 0 wide and an MREC anchored to the bottom-left corner. These values are the ones a game gets with no override.
/// </summary>
public class AdPrefabLayoutTests
{
    private const string Folder = "Packages/com.base.core/Runtime/Ads/Prefabs/";

    [TestCase("AdZative_Banner")]
    [TestCase("AdZative_Banner_Portrait")]
    public void Banner_StretchesAlongTheBottomEdge(string prefab)
    {
        RectTransform root = Root(prefab);
        Assert.AreEqual(Vector2.zero, root.anchorMin);
        Assert.AreEqual(new Vector2(1, 0), root.anchorMax);
        Assert.AreEqual(new Vector2(0.5f, 0), root.pivot);
        Assert.AreEqual(Vector3.one, root.localScale);
    }

    [TestCase("AdZative_Mrec_Default", 960f)]
    [TestCase("AdZative_Mrec_IAP", 848f)]
    [TestCase("AdZative_Mrec_Open", 848f)]
    public void Mrec_IsCenteredWithItsDesignWidth(string prefab, float width)
    {
        RectTransform root = Root(prefab);
        Vector2 center = new Vector2(0.5f, 0.5f);
        Assert.AreEqual(center, root.anchorMin);
        Assert.AreEqual(center, root.anchorMax);
        Assert.AreEqual(center, root.pivot);
        Assert.AreEqual(width, root.sizeDelta.x, 0.01f);
        Assert.AreEqual(Vector3.one, root.localScale);
    }

    private static RectTransform Root(string prefab)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + prefab + ".prefab");
        Assert.IsNotNull(asset, prefab);
        return (RectTransform)asset.transform;
    }
}
