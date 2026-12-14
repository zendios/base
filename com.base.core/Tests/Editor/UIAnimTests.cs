using DG.Tweening;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// UIAnim (Base.dll), the show / hide animation of every screen and popup. Found on Unity 6000.7 (UI sample, 2026-12-14):
/// a popup shown while another one was still showing stayed on screen with status IsHide and could not be closed; a
/// popup shown again while it was hiding was deactivated (and destroyed) by the hide it interrupted; a scene without a
/// UIAnimManager logged a caught NullReferenceException for every slide.
/// </summary>
public class UIAnimTests
{
    private class TestAnim : UIAnim
    {
        public void Init(NavigationType type)
        {
            navigation = type;
            Awake();
        }

        public void Wake() => Awake();
    }

    private GameObject canvasObject;
    private RectTransform savedRoot;

    [SetUp]
    public void SetUp()
    {
        savedRoot = UIAnimManager.RootRectTransform;
        UIAnimManager.RootRectTransform = null;
        canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(1000, 2000);
    }

    [TearDown]
    public void TearDown()
    {
        DOTween.KillAll();
        Object.DestroyImmediate(canvasObject);
        UIAnimManager.RootRectTransform = savedRoot;
    }

    private TestAnim Popup(string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(canvasObject.transform, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(200, 100);
        var anim = go.AddComponent<TestAnim>();
        anim.Init(NavigationType.Popup);
        return anim;
    }

    private static void FinishAnimations() => DOTween.CompleteAll(true);

    [Test]
    public void TwoPopupsShownInOneFrame_BothShow()
    {
        var first = Popup("First");
        var second = Popup("Second");

        first.Show();
        second.Show();
        Assert.AreEqual(UIAnimStatus.IsShowing, second.status);

        FinishAnimations();
        Assert.AreEqual(UIAnimStatus.IsShow, first.status);
        Assert.AreEqual(UIAnimStatus.IsShow, second.status);
    }

    [Test]
    public void ShownAgainWhileHiding_StaysOnScreen()
    {
        var popup = Popup("Popup");
        popup.Show();
        FinishAnimations();

        bool hidden = false;
        popup.Hide(() => hidden = true);
        popup.Show();
        FinishAnimations();

        Assert.IsFalse(hidden, "the hide was cancelled: its callback does not run");
        Assert.IsTrue(popup.gameObject.activeSelf);
        Assert.AreEqual(UIAnimStatus.IsShow, popup.status);
    }

    [Test]
    public void ShownAgainFromItsHideCallback_StaysOnScreen()
    {
        var popup = Popup("Popup");
        popup.Show();
        FinishAnimations();

        popup.Hide(() => popup.Show());
        FinishAnimations();   // the hide, whose callback shows again
        FinishAnimations();   // that show

        Assert.IsTrue(popup.gameObject.activeSelf);
        Assert.AreEqual(UIAnimStatus.IsShow, popup.status);
    }

    [Test]
    public void SlidePosition_WithoutUIAnimManager_UsesTheRootCanvas()
    {
        var popup = Popup("Popup");
        var rect = (RectTransform)popup.transform;

        Assert.AreEqual(new Vector2(0, -1050), UIAnimManager.GetPosBy(rect, MovePosition.BottomScreenEdge));
        Assert.AreEqual(new Vector2(600, 0), UIAnimManager.GetPosBy(rect, MovePosition.RightScreenEdge));
    }

    // slide from the bottom edge + fade + scale, all in one animation
    private TestAnim Combined()
    {
        var go = new GameObject("Combined", typeof(RectTransform));
        go.transform.SetParent(canvasObject.transform, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(200, 100);
        var anim = go.AddComponent<TestAnim>();
        anim.animationIn = AnimType.SlideIn;
        anim.positionStart = MovePosition.BottomScreenEdge;
        anim.animationOut = AnimType.SlideOut;
        anim.positionOut = MovePosition.TopScreenEdge;
        anim.fadeWithSlide = true;
        anim.scaleIn = 0.5f;
        anim.scaleOut = 0.8f;
        anim.Wake();
        return anim;
    }

    [Test]
    public void Evaluate_Show_SlidesFadesAndScalesTogether()
    {
        var anim = Combined();
        var rect = (RectTransform)anim.transform;
        var group = anim.GetComponent<CanvasGroup>();
        Assert.IsNotNull(group, "fadeWithSlide adds the CanvasGroup");

        anim.PrepareShow();
        Assert.AreEqual(new Vector2(0, -1050), rect.anchoredPosition);   // canvas 2000 high, view 100 high
        Assert.AreEqual(0f, group.alpha);
        Assert.AreEqual(0.5f, rect.localScale.x, 1e-4f);

        anim.Evaluate(true, 0.5f);
        Assert.AreEqual(-525f, rect.anchoredPosition.y, 1e-2f);
        Assert.AreEqual(0.5f, group.alpha, 1e-4f);
        Assert.AreEqual(0.75f, rect.localScale.x, 1e-4f);

        anim.Evaluate(true, 1.1f);   // an ease that overshoots: position and scale go past, alpha does not
        Assert.AreEqual(105f, rect.anchoredPosition.y, 1e-2f);
        Assert.AreEqual(1f, group.alpha);
        Assert.AreEqual(1.05f, rect.localScale.x, 1e-4f);

        anim.Evaluate(true, 1f);
        Assert.AreEqual(Vector2.zero, rect.anchoredPosition);
        Assert.AreEqual(Vector3.one, rect.localScale);
    }

    [Test]
    public void Evaluate_Hide_StartsFromWhereTheViewIs_AndShowBringsItBack()
    {
        var anim = Combined();
        var rect = (RectTransform)anim.transform;
        var group = anim.GetComponent<CanvasGroup>();
        anim.PrepareShow();
        anim.Evaluate(true, 1f);

        anim.PrepareHide();
        anim.Evaluate(false, 0.5f);
        Assert.AreEqual(525f, rect.anchoredPosition.y, 1e-2f);
        Assert.AreEqual(0.5f, group.alpha, 1e-4f);
        Assert.AreEqual(0.9f, rect.localScale.x, 1e-4f);

        anim.Evaluate(false, 1f);
        Assert.AreEqual(0f, group.alpha);
        Assert.AreEqual(0.8f, rect.localScale.x, 1e-4f);

        anim.PrepareShow();
        anim.Evaluate(true, 1f);
        Assert.AreEqual(Vector3.one, rect.localScale, "the scale a hide left is undone");
        Assert.AreEqual(1f, group.alpha);
    }

    [Test]
    public void FadeIn_StillFadesBothWaysWithoutMoving_AndPlainSlideHasNoCanvasGroup()
    {
        var slide = Popup("Slide");
        Assert.IsNull(slide.GetComponent<CanvasGroup>());

        var go = new GameObject("Fade", typeof(RectTransform));
        go.transform.SetParent(canvasObject.transform, false);
        var fade = go.AddComponent<TestAnim>();
        fade.animationIn = AnimType.FadeIn;
        fade.Wake();
        var rect = (RectTransform)fade.transform;
        var group = fade.GetComponent<CanvasGroup>();

        fade.PrepareShow();
        fade.Evaluate(true, 0.25f);
        Assert.AreEqual(Vector2.zero, rect.anchoredPosition);
        Assert.AreEqual(0.25f, group.alpha, 1e-4f);
        fade.Evaluate(true, 1f);
        fade.PrepareHide();
        fade.Evaluate(false, 1f);
        Assert.AreEqual(Vector2.zero, rect.anchoredPosition, "the default Slide Out does not move a fading view");
        Assert.AreEqual(0f, group.alpha);
    }
}
