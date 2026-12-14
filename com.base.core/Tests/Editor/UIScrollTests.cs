using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UIScrollEdgeEffect, UIScrollToElement and UIItemListView (Base.dll, Extend/Transform): the same list set up
/// horizontally and vertically. Viewport 400 x 400, ten 100 x 100 items in a row / a column, no layout group.
/// </summary>
public class UIScrollTests
{
    private class TestList : UIItemListView<RectTransform, string>
    {
        public readonly List<string> log = new List<string>();

        public void Init(RectTransform prefab, RectTransform parent)
        {
            itemPrefab = prefab;
            content = parent;
        }

        protected override void Bind(RectTransform view, string data, int index) => view.name = data;

        protected override void OnSelectionChanged(RectTransform view, string data, bool isSelected) =>
            log.Add((isSelected ? "+" : "-") + data);
    }

    private const int ItemCount = 10;
    private const float ItemSize = 100f;
    private const float ViewSize = 400f;

    private GameObject canvasObject;
    private ScrollRect scroll;
    private RectTransform viewport;
    private RectTransform content;
    private readonly List<RectTransform> items = new List<RectTransform>();

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(canvasObject);
        items.Clear();
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 pivot)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = pivot;
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    // horizontal: items run left to right from the viewport's left edge; vertical: top to bottom from its top edge
    private void Build(bool horizontal)
    {
        canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        var middle = new Vector2(0.5f, 0.5f);
        var scrollTransform = Rect("Scroll", canvasObject.transform, new Vector2(ViewSize, ViewSize), middle);
        scroll = scrollTransform.gameObject.AddComponent<ScrollRect>();
        viewport = Rect("Viewport", scrollTransform, new Vector2(ViewSize, ViewSize), middle);

        var corner = horizontal ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
        float length = ItemCount * ItemSize;
        content = Rect("Content", viewport, horizontal ? new Vector2(length, ItemSize) : new Vector2(ItemSize, length), corner);

        for (int i = 0; i < ItemCount; i++)
        {
            var item = Rect("Item" + i, content, new Vector2(ItemSize, ItemSize), middle);
            item.anchorMin = item.anchorMax = corner;
            float along = ItemSize * (i + 0.5f);
            item.anchoredPosition = horizontal ? new Vector2(along, 0f) : new Vector2(0f, -along);
            item.gameObject.AddComponent<CanvasGroup>();
            Rect("Face", item, new Vector2(ItemSize, ItemSize), middle);
            items.Add(item);
        }

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = horizontal;
        scroll.vertical = !horizontal;
    }

    private RectTransform Marker(string name, Vector2 position)
    {
        var marker = Rect(name, viewport, Vector2.zero, new Vector2(0.5f, 0.5f));
        marker.anchoredPosition = position;
        return marker;
    }

    // position along the scroll axis, growing in the direction the items are laid out
    private static float Along(Vector2 v, bool horizontal) => horizontal ? v.x : -v.y;

    [Test]
    public void FadeAt_IsTheSameOnAnyAxisAndDirection()
    {
        var start = new Vector2(-100, 0);
        var end = new Vector2(100, 0);
        Assert.AreEqual(0f, UIScrollEdgeEffect.FadeAt(new Vector2(0, 0), start, end, 50, out float side));
        Assert.AreEqual(0f, side);
        Assert.AreEqual(0.5f, UIScrollEdgeEffect.FadeAt(new Vector2(-125, 30), start, end, 50, out side), 1e-4f);
        Assert.AreEqual(-1f, side);
        Assert.AreEqual(1f, UIScrollEdgeEffect.FadeAt(new Vector2(300, 0), start, end, 50, out side));
        Assert.AreEqual(1f, side);

        // vertical, top to bottom
        start = new Vector2(0, 100);
        end = new Vector2(0, -100);
        Assert.AreEqual(0.5f, UIScrollEdgeEffect.FadeAt(new Vector2(7, 125), start, end, 50, out side), 1e-4f);
        Assert.AreEqual(-1f, side);
        Assert.AreEqual(0.2f, UIScrollEdgeEffect.FadeAt(new Vector2(0, -110), start, end, 50, out side), 1e-4f);
        Assert.AreEqual(1f, side);

        // reversed markers: the far end of the list is now "before start"
        Assert.AreEqual(-1f, Mathf.Sign(SideOf(new Vector2(0, -150), end, start)));
    }

    private static float SideOf(Vector2 position, Vector2 start, Vector2 end)
    {
        UIScrollEdgeEffect.FadeAt(position, start, end, 50, out float side);
        return side;
    }

    [TestCase(true)]
    [TestCase(false)]
    public void EdgeEffect_ShrinksFadesAndPushesItemsPastTheEndMarker(bool horizontal)
    {
        Build(horizontal);
        // markers 50 in from the two ends of the viewport, on the scroll axis
        Vector2 startAt = horizontal ? new Vector2(-150, 0) : new Vector2(0, 150);
        var effect = scroll.gameObject.AddComponent<UIScrollEdgeEffect>();
        effect.SetMarkers(Marker("Start", startAt), Marker("End", -startAt));
        effect.Apply();

        // items 0..3 are in the viewport (centres at -150, -50, 50, 150): untouched
        for (int i = 0; i < 4; i++)
        {
            Assert.AreEqual(1f, items[i].localScale.x, 1e-4f, "item " + i);
            Assert.AreEqual(1f, items[i].GetComponent<CanvasGroup>().alpha, 1e-4f, "item " + i);
        }

        // item 4: centre 100 past the end marker = its own size: fully faded, scale at the minimum, face pushed out
        Assert.AreEqual(0.8f, items[4].localScale.x, 1e-4f);
        Assert.AreEqual(0f, items[4].GetComponent<CanvasGroup>().alpha, 1e-4f);
        Vector2 face = items[4].GetChild(0).localPosition;
        Assert.AreEqual(100f, Along(face, horizontal), 1e-2f, "pushed outwards on the scroll axis");
        Assert.AreEqual(0f, horizontal ? face.y : face.x, 1e-2f, "not across it");

        // scrolled half an item further: item 4 is half way in, item 0 half way out at the start
        content.anchoredPosition += horizontal ? new Vector2(-50, 0) : new Vector2(0, 50);
        effect.Apply();
        Assert.AreEqual(0.5f, items[4].GetComponent<CanvasGroup>().alpha, 1e-3f);
        Assert.AreEqual(50f, Along(items[4].GetChild(0).localPosition, horizontal), 1e-2f);
        Assert.AreEqual(0.5f, items[0].GetComponent<CanvasGroup>().alpha, 1e-3f);
        Assert.AreEqual(-50f, Along(items[0].GetChild(0).localPosition, horizontal), 1e-2f, "start side: pushed the other way");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ScrollTo_PutsTheItemOnTheViewportCentre_AsFarAsTheListScrolls(bool horizontal)
    {
        Build(horizontal);
        var scroller = scroll.gameObject.AddComponent<UIScrollToElement>();
        RectTransform reached = null;
        scroller.OnScrolled += item => reached = item;

        scroller.ScrollTo(items[5], true);
        Assert.AreSame(items[5], reached);
        Vector2 centre = viewport.InverseTransformPoint(items[5].position);
        Assert.AreEqual(0f, centre.x, 1e-2f);
        Assert.AreEqual(0f, centre.y, 1e-2f);

        // the first item cannot reach the centre: the list stops at its start
        scroller.ScrollTo(items[0], true);
        Assert.AreEqual(0f, Along(content.anchoredPosition, horizontal), 1e-2f);

        // nor the last: the list stops at its end (content 1000 - viewport 400)
        scroller.ScrollTo(items[9], true);
        Assert.AreEqual(-600f, Along(content.anchoredPosition, horizontal), 1e-2f);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ScrollTo_WithAnAnchor_LinesTheItemUpWithIt(bool horizontal)
    {
        Build(horizontal);
        var scroller = scroll.gameObject.AddComponent<UIScrollToElement>();
        Vector2 startAt = horizontal ? new Vector2(-150, 0) : new Vector2(0, 150);
        scroller.Anchor = Marker("Start", startAt);

        scroller.ScrollTo(items[3], true);
        Vector2 centre = viewport.InverseTransformPoint(items[3].position);
        Assert.AreEqual(startAt.x, centre.x, 1e-2f);
        Assert.AreEqual(startAt.y, centre.y, 1e-2f);

        int done = 0;
        Assert.IsTrue(scroller.ScrollToIndex(6, true, () => done++));
        Assert.AreEqual(1, done);
        scroller.ScrollTo(items[2], true);
        Assert.AreEqual(1, done, "onDone belongs to its own ScrollTo only");
        scroller.ScrollToIndex(6, true);
        Assert.AreSame(items[6], scroller.Nearest());
        Assert.IsFalse(scroller.ScrollToIndex(ItemCount, true));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void IsInFullView_OnTheScrollAxis(bool horizontal)
    {
        Build(horizontal);
        var scroller = scroll.gameObject.AddComponent<UIScrollToElement>();
        Assert.IsTrue(scroller.IsInFullView(items[3]));
        Assert.IsFalse(scroller.IsInFullView(items[4]));

        content.anchoredPosition += horizontal ? new Vector2(-50, 0) : new Vector2(0, 50);
        Assert.IsFalse(scroller.IsInFullView(items[0]), "half out at the start");
    }

    [Test]
    public void ItemListView_ReusesViews_AndTracksTheSelection()
    {
        Build(true);
        foreach (var item in items)
            Object.DestroyImmediate(item.gameObject);
        var prefab = Rect("Prefab", canvasObject.transform, new Vector2(ItemSize, ItemSize), new Vector2(0.5f, 0.5f));
        var list = scroll.gameObject.AddComponent<TestList>();
        list.Init(prefab, content);
        string current = null;
        list.OnCurrentChanged += data => current = data;

        list.SetItems(new[] { "a", "b", "c" });
        Assert.AreEqual(3, content.childCount);
        Assert.AreEqual("b", list.Views[1].name);
        RectTransform first = list.Views[0];

        list.Select(1);
        list.Select(list.Views[2]);
        Assert.AreEqual("c", current);
        Assert.AreEqual(2, list.CurrentIndex);
        CollectionAssert.AreEqual(new[] { "+b", "-b", "+c" }, list.log);

        list.SetItems(new[] { "x", "y", "z", "w" });
        Assert.AreSame(first, list.Views[0], "views are reused");
        Assert.AreEqual("x", first.name);
        Assert.AreEqual(4, list.Views.Count);
        Assert.AreEqual(-1, list.CurrentIndex);
    }
}
