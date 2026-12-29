using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// UIManager's screen history, popup stack and back key, with views that only record Open / Close (no animation: the
/// UIAnim status is set by hand). Edit mode runs no Awake / OnEnable, so the views are registered by the tests.
/// </summary>
public class UIManagerTests
{
    private class FakeScreen : UIScreen
    {
        public int opened, closed;
        public bool handlesBack;

        public void Init() => anim = GetComponent<UIAnim>();   // UIView requires one: it is added with the view

        public override void Open(Action onShown = null)
        {
            opened++;
            anim.status = UIAnimStatus.IsShow;
        }

        public override void Close(Action onHidden = null)
        {
            closed++;
            anim.status = UIAnimStatus.IsHide;
        }

        public override bool OnBack() => handlesBack;
    }

    private class ScreenA : FakeScreen { }
    private class ScreenB : FakeScreen { }
    private class ScreenC : FakeScreen { }

    private class FakePopup : UIPopup
    {
        public int closed;

        public void Init(UIAnimStatus status)
        {
            anim = GetComponent<UIAnim>();
            anim.status = status;
        }

        public override void Close(Action onHidden = null)
        {
            closed++;
            anim.status = UIAnimStatus.IsHide;
        }
    }

    // A manager whose screens come "from Resources": LoadScreen hands out the screen made by the test.
    private class LoadingManager : UIManager
    {
        public UIScreen toLoad;

        protected override T LoadScreen<T>()
        {
            RegisterScreen(toLoad);
            return toLoad as T;
        }
    }

    private readonly List<GameObject> objects = new List<GameObject>();
    private UIManager manager;
    private int backAtRoot;

    [SetUp]
    public void SetUp()
    {
        manager = Make<UIManager>();
        backAtRoot = 0;
        UIManager.OnBackAtRoot += CountBackAtRoot;
    }

    [TearDown]
    public void TearDown()
    {
        UIManager.OnBackAtRoot -= CountBackAtRoot;
        foreach (var o in objects)
            UnityEngine.Object.DestroyImmediate(o);
        objects.Clear();
    }

    private void CountBackAtRoot() => backAtRoot++;

    private T Make<T>() where T : Component
    {
        var go = new GameObject(typeof(T).Name);
        objects.Add(go);
        return go.AddComponent<T>();
    }

    private T Screen<T>() where T : FakeScreen
    {
        var screen = Make<T>();
        screen.Init();
        manager.RegisterScreen(screen);
        return screen;
    }

    private FakePopup Popup(UIAnimStatus status = UIAnimStatus.IsShow)
    {
        var popup = Make<FakePopup>();
        popup.Init(status);
        manager.RegisterPopup(popup);
        return popup;
    }

    [Test]
    public void ShowScreen_ClosesTheCurrentOne_AndBackReturnsToIt()
    {
        var a = Screen<ScreenA>();
        var b = Screen<ScreenB>();

        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();

        Assert.AreSame(b, manager.CurrentScreen);
        Assert.AreEqual(1, a.closed);

        Assert.IsTrue(manager.HandleBack());

        Assert.AreSame(a, manager.CurrentScreen);
        Assert.AreEqual(1, b.closed);
        Assert.AreEqual(2, a.opened);
    }

    [Test]
    public void ShowScreen_Again_MovesItToTheEndOfTheHistory()
    {
        var a = Screen<ScreenA>();
        Screen<ScreenB>();
        var c = Screen<ScreenC>();

        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();
        manager.OpenScreen<ScreenC>();
        manager.OpenScreen<ScreenA>();

        Assert.IsTrue(manager.HandleBack());   // B, C, A -> back to C, not to A's old place
        Assert.AreSame(c, manager.CurrentScreen);
        Assert.AreEqual(2, a.closed);
    }

    [Test]
    public void ALoadedStartScreen_OpensAgainAfterAnotherScreen()
    {
        var loading = Make<LoadingManager>();
        var a = Make<ScreenA>();
        a.Init();
        a.GetComponent<UIAnim>().playAnimAtStart = true;   // shown by its UIAnim: current as soon as it is registered
        loading.toLoad = a;
        var b = Make<ScreenB>();
        b.Init();
        loading.RegisterScreen(b);

        loading.OpenScreen<ScreenA>();   // loaded, already current
        loading.OpenScreen<ScreenB>();
        loading.OpenScreen<ScreenA>();

        Assert.AreSame(a, loading.CurrentScreen);
        Assert.AreEqual(1, a.opened, "the second time it opens like any hidden screen, not as a screen just loaded");
    }

    [Test]
    public void ShowScreen_WithoutHistory_BackIsAtRoot()
    {
        Screen<ScreenA>();
        var b = Screen<ScreenB>();

        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>(addToHistory: false);

        Assert.IsFalse(manager.HandleBack());
        Assert.AreEqual(1, backAtRoot);
        Assert.AreSame(b, manager.CurrentScreen);
        Assert.AreEqual(0, b.closed);
    }

    [Test]
    public void Back_AsksTheCurrentScreenFirst()
    {
        Screen<ScreenA>();
        var b = Screen<ScreenB>();
        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();
        b.handlesBack = true;

        Assert.IsTrue(manager.HandleBack());

        Assert.AreSame(b, manager.CurrentScreen);
        Assert.AreEqual(0, b.closed);
    }

    [Test]
    public void Back_DoesNothing_WhileAPopupIsOpen()
    {
        Screen<ScreenA>();
        var b = Screen<ScreenB>();
        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();
        var under = Popup();
        var top = Popup();

        Assert.IsTrue(manager.HandleBack());

        Assert.AreEqual(0, top.closed);
        Assert.AreEqual(0, under.closed);
        Assert.AreSame(b, manager.CurrentScreen);
    }

    [Test]
    public void Back_DoesNothing_UnderAFullscreenAd()
    {
        Screen<ScreenA>();
        var b = Screen<ScreenB>();
        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();

        Base.Ads.AdsManager.HandleAdPauseState(true);
        try
        {
            Assert.IsTrue(manager.HandleBack());
        }
        finally
        {
            Base.Ads.AdsManager.HandleAdPauseState(false);
        }

        Assert.AreSame(b, manager.CurrentScreen);
        Assert.AreEqual(0, b.closed);
        Assert.AreEqual(0, backAtRoot);
    }

    [Test]
    public void Back_PassesAPopupThatIsNotVisible()
    {
        Screen<ScreenA>();
        Screen<ScreenB>();
        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();
        var hiding = Popup(UIAnimStatus.IsHiding);

        Assert.IsTrue(manager.HandleBack());

        Assert.AreEqual(0, hiding.closed);
        Assert.IsInstanceOf<ScreenA>(manager.CurrentScreen);
    }

    [Test]
    public void APopupThatOpensAgain_GoesToTheTopOfTheStack()
    {
        var shop = Popup();
        var revive = Popup();
        Assert.AreSame(revive, manager.TopPopup);

        manager.RegisterPopup(shop);   // what UIPopup.OnEnable does when the kept popup shows again

        Assert.AreSame(shop, manager.TopPopup);
        Assert.AreEqual(2, manager.Popups.Count);
    }

    [Test]
    public void PopupEvents_SayOpenedAndClosed()
    {
        var log = new List<string>();
        Action<UIPopup, bool> onChanged = (popup, opened) => log.Add(popup.name + (opened ? "+" : "-"));
        UIManager.OnPopupChanged += onChanged;
        try
        {
            var popup = Popup();
            manager.UnregisterPopup(popup);
            manager.UnregisterPopup(popup);   // not on the stack any more: no second event
        }
        finally
        {
            UIManager.OnPopupChanged -= onChanged;
        }

        Assert.AreEqual(new[] { "FakePopup+", "FakePopup-" }, log.ToArray());
        Assert.IsFalse(manager.HasPopup);
    }

    [Test]
    public void CloseAllPopups_ClosesEachOne()
    {
        var first = Popup();
        var second = Popup();

        manager.CloseEveryPopup();

        Assert.AreEqual(1, first.closed);
        Assert.AreEqual(1, second.closed);
    }

    [Test]
    public void WaitHidden_EndsAtOnce_ForAViewThatIsNotOpen()
    {
        var popup = Popup(UIAnimStatus.IsHide);

        Assert.IsFalse(popup.WaitHidden().MoveNext());
    }

    [Test]
    public void UnregisteringTheCurrentScreen_MakesThePreviousOneCurrent()
    {
        var a = Screen<ScreenA>();
        var b = Screen<ScreenB>();
        manager.OpenScreen<ScreenA>();
        manager.OpenScreen<ScreenB>();
        UIScreen reported = null;
        Action<UIScreen> onChanged = screen => reported = screen;
        UIManager.OnScreenChanged += onChanged;
        try
        {
            manager.UnregisterScreen(b);
        }
        finally
        {
            UIManager.OnScreenChanged -= onChanged;
        }

        Assert.AreSame(a, manager.CurrentScreen);
        Assert.AreSame(a, reported);
    }
}
