using Base.Ads;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Ads recovery (com.base.core 1.5.1): network back / late SDK init, retry budget, which inline states may reload.
/// Device cases (offline start, Wi-Fi back from the quick settings, video ads dropped by the native banner) are in
/// Documentation~/Ads.md "Recovery".
/// </summary>
public class AdsRecoveryTests
{
    // ---------------------------------------------------------------- AdsNetworkWatch

    [Test]
    public void Online_SdkInitialized_NothingToDo()
    {
        var watch = new AdsNetworkWatch(online: true);
        for (int t = 1; t <= 120; t++)
            Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, t, needsInit: false));
    }

    [Test]
    public void OfflineToOnline_IsNetworkBack_Once()
    {
        var watch = new AdsNetworkWatch(online: false);
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(false, 1, needsInit: false));
        Assert.AreEqual(AdsNetworkWatch.Action.NetworkBack, watch.Tick(true, 2, needsInit: false));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 3, needsInit: false));
    }

    [Test]
    public void EveryReturnOfTheNetwork_IsNetworkBack()
    {
        var watch = new AdsNetworkWatch(online: true);
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(false, 1, false));
        Assert.AreEqual(AdsNetworkWatch.Action.NetworkBack, watch.Tick(true, 2, false));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(false, 20, false));
        Assert.AreEqual(AdsNetworkWatch.Action.NetworkBack, watch.Tick(true, 21, false));
    }

    [Test]
    public void FlappingNetwork_RecoversAtMostEvery10s()
    {
        // Each recovery gives every placement its retry budget back: a network back every 2 s made it endless.
        var watch = new AdsNetworkWatch(online: true);
        watch.Tick(false, 1, false);
        Assert.AreEqual(AdsNetworkWatch.Action.NetworkBack, watch.Tick(true, 2, false));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(false, 3, false));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 4, false), "back again 2 s later: waits");
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 11, false));
        Assert.AreEqual(AdsNetworkWatch.Action.NetworkBack, watch.Tick(true, 12, false), "the return is not lost");
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 13, false));
    }

    [Test]
    public void Online_SdkNotInitialized_RetriesInitEveryInterval()
    {
        var watch = new AdsNetworkWatch(online: true, initRetrySeconds: 20f);
        Assert.AreEqual(AdsNetworkWatch.Action.InitRetry, watch.Tick(true, 100, needsInit: true));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 110, needsInit: true));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 119.9f, needsInit: true));
        Assert.AreEqual(AdsNetworkWatch.Action.InitRetry, watch.Tick(true, 120, needsInit: true));
    }

    [Test]
    public void Offline_SdkNotInitialized_NeverRetries()
    {
        var watch = new AdsNetworkWatch(online: false);
        for (int t = 1; t <= 120; t++)
            Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(false, t, needsInit: true));
    }

    [Test]
    public void NetworkBack_StartsTheInitTimer_NoRetryRightBehindIt()
    {
        var watch = new AdsNetworkWatch(online: false, initRetrySeconds: 20f);
        Assert.AreEqual(AdsNetworkWatch.Action.NetworkBack, watch.Tick(true, 50, needsInit: true));
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 51, needsInit: true));
        Assert.AreEqual(AdsNetworkWatch.Action.InitRetry, watch.Tick(true, 70, needsInit: true));
    }

    [Test]
    public void NetworkBackDuringTheSplash_InitRetriesRightAfterIt()
    {
        // Offline start; the connection comes back while the splash still runs (AdsManager only observes then).
        var watch = new AdsNetworkWatch(online: false);
        watch.Observe(true);
        Assert.AreEqual(AdsNetworkWatch.Action.InitRetry, watch.Tick(true, 8, needsInit: true));
    }

    [Test]
    public void NetworkBackDuringTheSplash_SdkReady_NothingToDo()
    {
        var watch = new AdsNetworkWatch(online: false);
        watch.Observe(true);
        Assert.AreEqual(AdsNetworkWatch.Action.None, watch.Tick(true, 8, needsInit: false));
    }

    // ---------------------------------------------------------------- shared rules

    [TestCase(AdState.None, true)]
    [TestCase(AdState.LoadNotAvailable, true)]
    [TestCase(AdState.LoadTimeOut, true)]
    [TestCase(AdState.Exception, true)]
    [TestCase(AdState.ShowFailed, true)]
    [TestCase(AdState.ShowNotAvailable, true)]
    [TestCase(AdState.LoadRequest, false)]
    [TestCase(AdState.LoadAvailable, false)]
    [TestCase(AdState.ShowRequest, false)]
    [TestCase(AdState.Show, false)]
    [TestCase(AdState.ShowSuccess, false)]
    [TestCase(AdState.Click, false)]
    public void EmptyInlineStates(AdState state, bool empty)
    {
        Assert.AreEqual(empty, AdsRecovery.IsEmptyInlineState(state));
    }

    [TestCase("video_blocked", true)]
    [TestCase("video ad (VideoMode Block)", true)]
    [TestCase("No fill.", false)]
    [TestCase("No internet connection. Aborting load immediately to prevent deadlocks", false)]
    [TestCase("code 3", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void RetryNeutralErrors(string message, bool neutral)
    {
        Assert.AreEqual(neutral, AdsRecovery.IsRetryNeutralError(message));
    }

    // ---------------------------------------------------------------- AdBase retry budget and recovery

    private class FakeAd : AdBase
    {
        public int reloads;
        public float lastDelay;
        public override void ReloadAd(float delayTime = 0.25f) { reloads++; lastDelay = delayTime; }
        public void Set(AdState s) => _state = s;
        public void SetLoaded() => state = AdState.LoadAvailable;
        public void ChangeState(AdState s) => state = s;
        public void Closed(System.Action<AdType, AdState> callback) { result = callback; OnAdClose(); }
        public bool Retry() => ScheduleRetry();
        public bool NeutralRetry() => ScheduleNeutralRetry();
        public void Loading(double secondsAgo) { isStillLoading = true; lastTimeLoad = System.DateTime.Now.AddSeconds(-secondsAgo); }
    }

    /// <summary>Runs IEReloadAd up to its decision (past the delay and the splash wait).</summary>
    private static void RunReload(AdBase ad)
    {
        var routine = ad.IEReloadAd(0f);
        routine.MoveNext();   // WaitForSecondsRealtime
        routine.MoveNext();   // the check: yield break when a load is still in flight
    }

    [Test]
    public void Reload_WhileALoadIsInFlight_KeepsTheRequest()
    {
        // V02D, Pixel 5: a second reload 0.25 s after a request set None, the answer was ignored, the banner stuck.
        var ad = MakeAd(AdType.Banner, AdState.LoadRequest);
        ad.Loading(secondsAgo: 0.3);
        RunReload(ad);
        Assert.AreEqual(AdState.LoadRequest, ad.state);
        Assert.IsTrue(ad.isStillLoading);
    }

    [Test]
    public void StaleLoad_CountsAsNotLoading()
    {
        var ad = MakeAd(AdType.Banner, AdState.None);
        ad.Loading(secondsAgo: 61);
        Assert.IsTrue(ad.IsLoadStale);
        ad.OnAdsRecovered();
        Assert.IsFalse(ad.isStillLoading);
        Assert.AreEqual(1, ad.reloads, "a load that never answered no longer blocks the recovery");
    }

    [Test]
    public void DestroyedWhileLoading_LoadsAgainAfterwards()
    {
        // V02D, Pixel 5: the app open destroyed the banner while it loaded; the load stayed "in flight" and every reload
        // after the app open was skipped: the banner stayed empty until the app restarted.
        var ad = MakeAd(AdType.Banner, AdState.LoadRequest);
        ad.Loading(secondsAgo: 0.3);
        RunOnDispatcher(ad.DestroyAd);
        Assert.IsFalse(ad.isStillLoading, "the destroyed ad's load is over");
        Assert.AreEqual(AdState.None, ad.state);
    }

    [Test]
    public void AGameCallbackThatThrows_StillResumesTheGame()
    {
        // The callback runs before DestroyAd: its exception skipped it, and the game stayed at timeScale 0, muted.
        // Reward: the same path as Inter without the AdToast, which edit mode does not have.
        var ad = MakeAd(AdType.Reward, AdState.ShowSuccess);
        float timeScale = Time.timeScale;
        LogAssert.Expect(LogType.Exception, "InvalidOperationException: game bug");
        AdsManager.HandleAdPauseState(true);
        try
        {
            RunOnDispatcher(() => ad.Closed((type, state) => throw new System.InvalidOperationException("game bug")));

            Assert.IsFalse(AdsManager.IsFullscreenAdShowing);
            Assert.AreEqual(timeScale, Time.timeScale);
            Assert.AreEqual(AdState.None, ad.state, "the closed ad is destroyed");
        }
        finally
        {
            AdsManager.HandleAdPauseState(false);
        }
    }

    /// <summary>Runs code that queues its work on UnityMainThreadDispatcher (not alive in edit mode), then runs the queue.</summary>
    private static void RunOnDispatcher(System.Action action)
    {
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var type = typeof(UnityMainThreadDispatcher);
        var exists = type.GetField("_exists", flags);
        var mainThread = type.GetField("_mainThreadId", flags);
        var instance = type.GetField("instance", flags);
        var host = new GameObject(nameof(UnityMainThreadDispatcher));
        var dispatcher = host.AddComponent<UnityMainThreadDispatcher>();
        object oldExists = exists.GetValue(null), oldThread = mainThread.GetValue(null), oldInstance = instance.GetValue(null);
        try
        {
            exists.SetValue(null, true);
            mainThread.SetValue(null, System.Threading.Thread.CurrentThread.ManagedThreadId);
            instance.SetValue(null, dispatcher);
            action();
            for (int i = 0; i < 5; i++)   // queued work queues more (OnAdClose -> DestroyAd -> PauseApp)
                dispatcher.Update();
        }
        finally
        {
            exists.SetValue(null, oldExists);
            mainThread.SetValue(null, oldThread);
            instance.SetValue(null, oldInstance);
            Object.DestroyImmediate(host);
        }
    }

    [TestCase(AdState.LoadNotAvailable)]
    [TestCase(AdState.LoadTimeOut)]
    public void CheckAfterAFailedLoad_DoesNotStartAnother(AdState failure)
    {
        // v19: the lose screen checked again on every ad state change, so each failure started the next load.
        var ad = MakeAd(AdType.Reward, AdState.LoadRequest);
        WithConnection(true, () =>
        {
            Assert.IsTrue(ad.CanLoadOnCheck, "nothing failed yet");

            bool? allowedInsideTheEvent = null;
            System.Action<AdBase, AdState> screen = (a, s) => allowedInsideTheEvent = a.CanLoadOnCheck;
            if (failure == AdState.LoadNotAvailable)
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("LoadNotAvailable"));
            AdBase.OnAnyStateChanged += screen;
            try { ad.ChangeState(failure); }
            finally { AdBase.OnAnyStateChanged -= screen; }

            Assert.AreEqual(false, allowedInsideTheEvent, "a check from the failure event itself");
            ad.OnAdsRecovered();
            Assert.IsTrue(ad.CanLoadOnCheck, "the connection is back");
        });
    }

    [Test]
    public void CheckOffline_NeverStartsALoad()
    {
        var ad = MakeAd(AdType.Reward, AdState.None);
        WithConnection(false, () => Assert.IsFalse(ad.CanLoadOnCheck));
    }

    [TestCase(AdType.Reward, true)]
    [TestCase(AdType.RewardInter, true)]
    [TestCase(AdType.Inter, false)]
    public void SdkNotInitialized_OnlyRewardedSaysNoInternet(AdType type, bool expected)
    {
        bool initialized = ADMOB.IsInitialized;
        var oldToast = AdToast.instance;
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.base.core/Runtime/Ads/Prefabs/ADsManager.prefab");
        var toast = Object.Instantiate(prefab.GetComponentInChildren<AdToast>(true));
        try
        {
            ADMOB.IsInitialized = false;
            AdToast.instance = toast;
            var results = new System.Collections.Generic.List<AdState>();
            var ad = MakeAd(type, AdState.None);
            var routine = ad.IELoadShowAd((_, s) => results.Add(s), "test", 1f, ShowLoadingMode.Toast);
            while (routine.MoveNext()) { }

            CollectionAssert.AreEqual(new[] { AdState.ShowNotAvailable }, results);
            bool told = System.Array.Exists(toast.GetComponentsInChildren<TMPro.TextMeshProUGUI>(),
                t => t.text.StartsWith("No Internet connection", System.StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual(expected, told);
        }
        finally
        {
            DG.Tweening.DOTween.KillAll();
            ADMOB.IsInitialized = initialized;
            AdToast.instance = oldToast;
            Object.DestroyImmediate(toast.gameObject);
        }
    }

    private static void WithConnection(bool online, System.Action action)
    {
        var old = AdsManager.IsOnline;
        AdsManager.IsOnline = () => online;
        try { action(); }
        finally { AdsManager.IsOnline = old; }
    }

    [Test]
    public void FreshLoad_IsNotStale()
    {
        var ad = MakeAd(AdType.Banner, AdState.LoadRequest);
        ad.Loading(secondsAgo: 5);
        Assert.IsFalse(ad.IsLoadStale);
    }

    private GameObject go;

    [TearDown]
    public void TearDown()
    {
        if (go != null)
            Object.DestroyImmediate(go);
    }

    private FakeAd MakeAd(AdType type, AdState state, bool initialized = true)
    {
        go = new GameObject("FakeAd");
        var ad = go.AddComponent<FakeAd>();
        ad.type = type;
        ad.Set(state);
        ad.isInitialized = initialized;
        return ad;
    }

    [Test]
    public void ScheduleRetry_BacksOff3_6_9_ThenStops()
    {
        var ad = MakeAd(AdType.Banner, AdState.LoadNotAvailable);
        Assert.IsTrue(ad.Retry()); Assert.AreEqual(3f, ad.lastDelay);
        Assert.IsTrue(ad.Retry()); Assert.AreEqual(6f, ad.lastDelay);
        Assert.IsTrue(ad.Retry()); Assert.AreEqual(9f, ad.lastDelay);
        Assert.IsFalse(ad.Retry());
        Assert.AreEqual(3, ad.reloads);
    }

    [Test]
    public void NeutralRetry_AsksAgain3_6_9_WithoutSpendingTheFailureBudget()
    {
        // V02D, Pixel 5: a unit returned a video ad, the native banner dropped it and waited for an ad_ready that never
        // came. Each new request makes the plugin drop the cached video ads and load a new one.
        var ad = MakeAd(AdType.Banner, AdState.LoadNotAvailable);
        Assert.IsTrue(ad.NeutralRetry()); Assert.AreEqual(3f, ad.lastDelay);
        Assert.IsTrue(ad.NeutralRetry()); Assert.AreEqual(6f, ad.lastDelay);
        Assert.IsTrue(ad.NeutralRetry()); Assert.AreEqual(9f, ad.lastDelay);
        Assert.IsFalse(ad.NeutralRetry(), "spent: the answer counts as a failure");
        Assert.AreEqual(3, ad.reloads);
        Assert.AreEqual(0, ad.retryAttempt);
        Assert.IsTrue(ad.Retry(), "the failure budget is untouched");
    }

    [Test]
    public void LoadedAd_ResetsBothBudgets()
    {
        var ad = MakeAd(AdType.Banner, AdState.LoadRequest);
        ad.retryAttempt = AdBase.MAX_RETRY_ATTEMPTS;
        ad.neutralRetryAttempt = AdBase.MAX_NEUTRAL_RETRY_ATTEMPTS;
        ad.SetLoaded();
        Assert.AreEqual(0, ad.retryAttempt);
        Assert.AreEqual(0, ad.neutralRetryAttempt);
    }

    [Test]
    public void Recovered_ResetsTheNeutralBudgetToo()
    {
        var ad = MakeAd(AdType.Banner, AdState.LoadNotAvailable);
        ad.neutralRetryAttempt = AdBase.MAX_NEUTRAL_RETRY_ATTEMPTS;
        ad.OnAdsRecovered();
        Assert.IsTrue(ad.NeutralRetry());
    }

    [TestCase(AdState.LoadNotAvailable)]
    [TestCase(AdState.LoadTimeOut)]
    [TestCase(AdState.Exception)]
    [TestCase(AdState.None)]
    public void Recovered_EmptyBannerOnScreen_ReloadsWithANewBudget(AdState state)
    {
        var ad = MakeAd(AdType.Banner, state);
        ad.retryAttempt = AdBase.MAX_RETRY_ATTEMPTS;

        ad.OnAdsRecovered();

        Assert.AreEqual(1, ad.reloads);
        Assert.AreEqual(0, ad.retryAttempt);
        Assert.IsTrue(ad.Retry(), "the budget is back after a recovery");
    }

    [Test]
    public void Recovered_EmptyMrec_Reloads()
    {
        var ad = MakeAd(AdType.Mrec, AdState.Exception);
        ad.OnAdsRecovered();
        Assert.AreEqual(1, ad.reloads);
    }

    [TestCase(AdState.LoadAvailable)]
    [TestCase(AdState.LoadRequest)]
    [TestCase(AdState.Show)]
    public void Recovered_BannerWithAnAdOrARequest_IsLeftAlone(AdState state)
    {
        var ad = MakeAd(AdType.Banner, state);
        ad.OnAdsRecovered();
        Assert.AreEqual(0, ad.reloads);
    }

    [Test]
    public void Recovered_BannerStillLoading_IsLeftAlone()
    {
        var ad = MakeAd(AdType.Banner, AdState.LoadNotAvailable);
        ad.isStillLoading = true;
        ad.OnAdsRecovered();
        Assert.AreEqual(0, ad.reloads);
    }

    [Test]
    public void Recovered_BannerNotSetUpYet_IsLeftAlone()
    {
        // AdZative sets it up once the SDK is ready, and loads an empty slot then itself.
        var ad = MakeAd(AdType.Banner, AdState.Exception, initialized: false);
        ad.OnAdsRecovered();
        Assert.AreEqual(0, ad.reloads);
    }

    [TestCase(AdType.Inter)]
    [TestCase(AdType.Reward)]
    [TestCase(AdType.AppOpen)]
    public void Recovered_FullScreenAd_OnlyGetsItsBudgetBack(AdType type)
    {
        // Full-screen ads load on the next show (and AdsManager.LoadAds preloads interstitial / rewarded).
        var ad = MakeAd(type, AdState.LoadNotAvailable);
        ad.retryAttempt = AdBase.MAX_RETRY_ATTEMPTS;
        ad.OnAdsRecovered();
        Assert.AreEqual(0, ad.reloads);
        Assert.AreEqual(0, ad.retryAttempt);
    }
}
