#if USE_APPSFLYER
using AppsFlyerSDK;
#endif
#if USE_ADMOB
using GoogleMobileAds.Api;
#endif
#if USE_ADMOB
using GoogleMobileAds.Common;
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Base.Ads
{
    public abstract class AdBase : MonoBehaviour
    {
        protected AdPlatform platform = AdPlatform.ADMOB;
        public AdType type = AdType.Inter;
        public PlacementType placement = PlacementType.None;
        [SerializeField] protected string placementName = "default";
        protected string item = "default";
        protected string TAG = "ADMOB -> "; [Tooltip("A unique name for this ad placement. This MUST be unique for each ad placement in the scene.")]

        internal string internet;
        internal bool hasInternet
        {
            get
            {
                switch (Application.internetReachability)
                {
                    case NetworkReachability.ReachableViaCarrierDataNetwork: internet = "Carrier"; return true;
                    case NetworkReachability.ReachableViaLocalAreaNetwork: internet = "Wifi"; return true;
                    default: internet = "None"; return false;
                }
            }
        }

        internal string sourceId = "";
        internal string sourceName = "";
        internal string error = "";
        internal string id = "";
        internal List<string> idList = new List<string>();

        public const string errorUnknown = "Unknown Error";
        public const string errorNull = "Error Null";

        protected WaitForSeconds waitForSeconds;
        protected Action<AdType, AdState> result;
        protected DateTime loadTimeStart;
        protected double loadTime;
        protected DateTime durationTimeStart;
        protected double durationTime;

        #region RELOAD
        internal int retryAttempt = 0;
        internal const int MAX_RETRY_ATTEMPTS = 3;
        internal const int MAX_RETRY_DELAY_SECONDS = 30;
        internal Coroutine reloadCoroutine;

        /// <summary>The next load error is not a failure of the network or of the fill (e.g. a native video ad the placement
        /// cannot show): it ends the waterfall step without spending a retry.</summary>
        protected bool retryNeutralError;

        internal int neutralRetryAttempt = 0;
        internal const int MAX_NEUTRAL_RETRY_ATTEMPTS = 3;

        /// <summary>Banner / MREC: drawn inline, kept loaded while on screen.</summary>
        internal bool IsInlineType => type == AdType.Banner || type == AdType.Mrec;

        /// <summary>
        /// Called by AdsManager when the connection came back or the SDK finished a late initialization: a new retry
        /// budget, and an empty inline ad on screen loads now.
        /// </summary>
        /// <summary>A load started more than 60 s ago never answered (as isCanLoad already treats it).</summary>
        internal bool IsLoadStale => isStillLoading && (DateTime.Now - lastTimeLoad).TotalSeconds > 60;

        internal virtual void OnAdsRecovered()
        {
            ResetRetryBudget();
            if (IsLoadStale)
                isStillLoading = false;
            if (IsInlineType && isInitialized && isActiveAndEnabled && !isStillLoading && AdsRecovery.IsEmptyInlineState(state))
            {
                Log($"Recovered --> reload ({state})");
                ReloadAd();
            }
        }

        /// <summary>Next load retry with backoff (3, 6, 9 s); false when this session's budget is spent.</summary>
        protected bool ScheduleRetry()
        {
            if (retryAttempt >= MAX_RETRY_ATTEMPTS)
                return false;
            retryAttempt++;
            int clampedDelay = Mathf.Min(retryAttempt * 3, MAX_RETRY_DELAY_SECONDS);
            Log($"Reload {retryAttempt}/{MAX_RETRY_ATTEMPTS} in {clampedDelay} seconds");
            ReloadAd(clampedDelay);
            return true;
        }

        /// <summary>
        /// A neutral answer at the end of the waterfall (the unit returned a video ad a native banner cannot show): ask
        /// again (3, 6, 9 s). The plugin drops the cached video ads on that request and loads a new ad. Waiting for its
        /// ad_ready left the banner empty: the video ad still filled the pool, so the pool never refilled (V02D, Pixel 5).
        /// False when spent: the answer then counts as a failure (ScheduleRetry).
        /// </summary>
        protected bool ScheduleNeutralRetry()
        {
            if (neutralRetryAttempt >= MAX_NEUTRAL_RETRY_ATTEMPTS)
                return false;
            neutralRetryAttempt++;
            int delay = neutralRetryAttempt * 3;
            Log($"Load answer not counted as a failure: new request {neutralRetryAttempt}/{MAX_NEUTRAL_RETRY_ATTEMPTS} in {delay} seconds");
            ReloadAd(delay);
            return true;
        }

        /// <summary>A new screen, a recovery or an ad loaded: the retries spent before do not count.</summary>
        internal void ResetRetryBudget()
        {
            retryAttempt = 0;
            neutralRetryAttempt = 0;
            lastLoadFailed = float.NegativeInfinity;
        }

        /// <summary>Seconds after a failed load before an availability check may start another one.</summary>
        internal const float CheckLoadCooldownSeconds = 10f;
        private float lastLoadFailed = float.NegativeInfinity;

        /// <summary>
        /// An availability check (<see cref="AdsManager.CheckAvailable"/>) may start a load. Not offline and not right after
        /// a failure: a screen that checks again on every ad state change made each failure start the next load, thousands
        /// of times per player without a connection. The retries and the network recovery load on their own.
        /// </summary>
        internal bool CanLoadOnCheck =>
            AdsManager.IsOnline() && Time.realtimeSinceStartup - lastLoadFailed >= CheckLoadCooldownSeconds;
        #endregion

        protected UserData userData => DataManager.UserData;
        protected AdConfig config => AdConfig.Instance;

        [SerializeField]
        protected AdState _state = AdState.None;
        public AdState state
        {
            get => _state;
            protected set
            {
                if (_state != value)
                {
                    Log($"{_state} -> {value} item: {item}");
                    _state = value;

                    // CTR per ad unit ID (AdCtr), counted before the state is logged with ad_ctr.
                    if (_state == AdState.Show)
                        AdCtr.RecordShow(id);
                    else if (_state == AdState.Click)
                        AdCtr.RecordClick(id);

                    if (_state == AdState.LoadAvailable || _state == AdState.LoadTimeOut || _state == AdState.LoadNotAvailable
                        || _state == AdState.ShowSuccess || _state == AdState.ShowFailed || _state == AdState.ShowNotAvailable
                        || _state == AdState.Close || _state == AdState.NotTime)
                    {
                        RaiseResult(_state);

                        if (_state == AdState.ShowSuccess)
                        {
                            if (type == AdType.Inter || type == AdType.AppOpen)
                            {
                                userData.adInterstitial++;
                            }
                            else if (type == AdType.Reward || type == AdType.RewardInter)
                            {
                                userData.adRewarded++;
                            }
                            else if (type == AdType.Banner || type == AdType.Mrec)
                            {
                                userData.adBanner++;
                            }
                        }
                    }

                    if (_state == AdState.LoadNotAvailable || _state == AdState.LoadTimeOut)
                        lastLoadFailed = Time.realtimeSinceStartup;

                    if (_state == AdState.LoadRequest)
                    {
                        ResetLogLoad();

                        if (type == AdType.AppOpen)
                            OnAppOpenStateChanged?.Invoke(_state);
                    }
                    else if (_state == AdState.LoadAvailable)
                    {
                        isCanShow = true;
                        ResetRetryBudget();
                        loadTime = 0;
                        isStillLoading = false;
                        loadTime = (DateTime.Now - loadTimeStart).TotalSeconds; Log(_state.ToString() + " " + id + " : " + loadTime.ToString("#0.0") + "s");
                    }
                    else if (_state == AdState.LoadNotAvailable)
                    {
                        isStillLoading = false;
                        loadTime = (DateTime.Now - loadTimeStart).TotalSeconds; LogError(_state.ToString() + " " + id + " : " + loadTime.ToString("#0.0") + "s" + " with ERROR: " + error);

                        if (type == AdType.AppOpen)
                            OnAppOpenStateChanged?.Invoke(_state);
                    }
                    else if (_state == AdState.LoadTimeOut || _state == AdState.ShowNotAvailable)
                    {
                        // App open that will not show: banners hidden/destroyed on its LoadRequest must come back.
                        if (type == AdType.AppOpen)
                            OnAppOpenStateChanged?.Invoke(_state);
                    }
                    else if (_state == AdState.Show)
                    {
                        ResetLogShow();

                        if (type == AdType.AppOpen)
                            OnAppOpenStateChanged?.Invoke(_state);
                    }
                    else if (_state == AdState.ShowFailed)
                    {
                        LogError(_state.ToString() + " " + id + " : " + " with ERROR: " + error);

                        if (type == AdType.AppOpen)
                            OnAppOpenStateChanged?.Invoke(_state);
                    }
                    else if (_state == AdState.Close)
                    {
                        durationTime = (DateTime.Now - durationTimeStart).TotalSeconds; Log(_state.ToString() + " " + id + " : " + durationTime.ToString("#0.0") + "s");

                        if (type == AdType.AppOpen)
                            OnAppOpenStateChanged?.Invoke(_state);
                    }

                    if (_state != AdState.None && _state != AdState.Show && _state != AdState.Close && _state != AdState.NotTime)
                        LogState();

                    if (_state == AdState.ShowSuccess)
                    {
                        LogMilestone();
                        LogAppsFlyerAdCount();
                    }

                    if (type == AdType.AppOpen)
                    {
                        // On screen from Show until Close / ShowFailed / destroyed (None): banners follow this, not loads.
                        if (_state == AdState.Show)
                            AppOpenOnScreen.Begin(this);
                        else if (_state == AdState.Close || _state == AdState.ShowFailed || _state == AdState.None)
                            AppOpenOnScreen.End(this);
                    }

                    AdsManager.lastStage = _state;
                    OnAnyStateChanged?.Invoke(this, _state);
                    if (_state == AdState.ShowSuccess && (type == AdType.Reward || type == AdType.RewardInter))
                        Missions.ReportAdWatched();
                }
            }
        }

        // A callback of the game that throws must not stop the ad flow: on Close it skipped DestroyAd, which resumes the
        // game (timeScale, audio).
        private void RaiseResult(AdState value)
        {
            try
            {
                result?.Invoke(type, value);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        public delegate void StateChanged(AdState state);
        public static StateChanged OnAppOpenStateChanged;

        /// <summary>Ad source of the last load / show (e.g. "AdMob Network"), and the last error message.</summary>
        /// <summary>Every state change of every placement (Test All Ads panel log).</summary>
        public static event Action<AdBase, AdState> OnAnyStateChanged;

        public string SourceName => sourceName;
        public string LastError => error;

        public virtual bool isCanShow { get { return false; } set { } }

        internal bool isInitialized = false;

        internal bool isStillLoading = false;

        internal ShowLoadingMode showLoadingMode;

        public bool isCanLoad
        {
            get
            {
                if (!ADMOB.IsInitialized)
                {
                    state = AdState.Exception;
                    LogWarning($"MobileAds.initialize must be called before using the Google Mobile Ads SDK --> RETURN");
                    return false;
                }

                if (idList.Count == 0)
                    return false;   // no ad unit ID (release build): logged once in AdmobBase.Awake

                if (type != AdType.Reward && type != AdType.RewardInter && AdsManager.IsRemovedAds)
                {
                    LogWarning($"Not allowed for removed ads users --> RETURN");
                    return false;
                }

                if (isStillLoading)
                {
                    if (isStillLoading && (DateTime.Now - lastTimeLoad).TotalSeconds > 60)
                    {
                        isStillLoading = false;
                        state = AdState.LoadTimeOut;
                        LogWarning($"Wait load ad too long --> RESET state");
                        return true;
                    }
                    LogWarning("Ad is still loading --> RETURN");
                    return false;
                }

                if (state == AdState.LoadRequest || state == AdState.ShowRequest || state == AdState.Show)
                {
                    LogWarning("State: " + state.ToString() + " --> RETURN");
                    return false;
                }
                return true;
            }
        }

        public virtual void OnValidate()
        {
            if (type.ToString().Contains(placement.ToString()))
            {
                Debug.LogError($"AdType {type} should NOT contain PlacementType {placement}! Please ensure that the AdType and PlacementType are distinct.");
            }

            TAG = "[" + placementName.ToString().ToUpper() + "] -> ";
        }

        /// <summary>
        /// Ad unit IDs of this placement, in waterfall order: the game's AdIds row of this PlacementType. Empty when the
        /// game has none (AdmobBase then uses a test ID).
        /// </summary>
        protected List<string> ResolveIds()
        {
            var ids = AdIds.Instance;
            return ids != null ? ids.Get(placement) : new List<string>();
        }

        protected virtual void Awake()
        {
            state = AdState.None;
            idList = ResolveIds();
            waitForSeconds = new WaitForSeconds(0.125f);
            TAG = "[" + placementName.ToString().ToUpper() + "] -> ";
        }

        protected virtual void Start()
        {
            if (AdsManager.List != null && !AdsManager.List.Contains(this))
                AdsManager.List.Add(this);
        }

        public string noticeOnAdBrake => AdToast.Text(BaseText.AdBreak);
        public string noticeOnAdClose => AdToast.Text(BaseText.AdThanks);
        /// <summary>The "ADs break" toast of the current show is still up (it has no auto-hide).</summary>
        protected bool adBreakNoticeShown;

        protected DateTime lastTimeLoad = DateTime.Now;
        /// <summary>The last <see cref="LoadAd"/> started a request: an override sends it only then.</summary>
        protected bool LoadStarted { get; private set; }

        /// <summary>Starts one load; an override calls it first and sends its request only when <see cref="LoadStarted"/>.</summary>
        protected virtual void LoadAd()
        {
            LoadStarted = false;
            if (isStillLoading)
            {
                Log($"Ad {type} is still loading...");
                return;
            }

            state = AdState.LoadRequest;
            lastTimeLoad = DateTime.Now;
            isStillLoading = true;

            if (!hasInternet)
            {
                error = "No internet connection. Aborting load immediately to prevent deadlocks";
                OnAdLoadError(error, null);
                return;
            }
            LoadStarted = true;
        }

        public virtual IEnumerator IELoadShowAd(Action<AdType, AdState> result, string item, float timeOut = 6.8f, ShowLoadingMode showLoadingMode = ShowLoadingMode.None)
        {
            if (!string.IsNullOrEmpty(item))
                this.item = item;
            else
                this.item = GameStateManager.CurrentState.ToString();

            // The caller (e.g. a reward button) must ALWAYS get a terminal state: loads can end silently
            // (isCanLoad false, Exception, still loading) and the state setter does not forward Exception.
            AdState lastDelivered = AdState.None;
            Action<AdType, AdState> tracked = (t, s) =>
            {
                if (IsTerminalState(s)) lastDelivered = s;
                result?.Invoke(t, s);
            };
            this.result = tracked;
            this.showLoadingMode = showLoadingMode;

            if (isCanLoad)
                yield return IELoadAd(tracked, item, timeOut, showLoadingMode);

            if (isCanShow)
                yield return IEShowAd(tracked, item);

            bool finished = lastDelivered != AdState.None && lastDelivered != AdState.LoadAvailable;
            bool onScreen = state == AdState.ShowRequest || state == AdState.Show || state == AdState.ShowSuccess || state == AdState.Click;
            if (!finished && !onScreen)
            {
                Log($"IELoadShowAd ended without a result ({state}) --> ShowNotAvailable");
                if (showLoadingMode != ShowLoadingMode.None)
                {
                    // The game was opened offline: no load ran, so OnAdLoadError never told the player why.
                    if ((type == AdType.Reward || type == AdType.RewardInter) && !ADMOB.IsInitialized)
                        AdToast.SetUpdate(AdToast.Text(BaseText.NoInternet), 1f, 1.5f, true);
                    else
                        AdToast.HideLoading();
                }
                result?.Invoke(type, AdState.ShowNotAvailable);
            }
        }

        /// <summary>The player reads a plain sentence; the SDK's error only in debug mode.</summary>
        private string FailedNotice(string debugPrefix) => DebugMode.IsOn ? debugPrefix + error : AdToast.Text(BaseText.NoAd);

        /// <summary>States the state setter forwards to the caller's callback.</summary>
        internal static bool IsTerminalState(AdState s) =>
            s == AdState.LoadAvailable || s == AdState.LoadTimeOut || s == AdState.LoadNotAvailable
            || s == AdState.ShowSuccess || s == AdState.ShowFailed || s == AdState.ShowNotAvailable
            || s == AdState.Close || s == AdState.NotTime;

        public virtual IEnumerator IELoadAd(Action<AdType, AdState> result, string item, float timeOut, ShowLoadingMode showLoadingMode = ShowLoadingMode.None)
        {
            if (!string.IsNullOrEmpty(item))
                this.item = item;
            else
                this.item = GameStateManager.CurrentState.ToString();
            this.result = result;
            this.showLoadingMode = showLoadingMode;

            string notice = noticeOnAdBrake;
            if (DebugMode.IsOn)
                notice += placement.ToString();

            if (showLoadingMode == ShowLoadingMode.Full)
                AdToast.ShowLoading(notice, timeOut * 1.25f, true);
            else if (showLoadingMode == ShowLoadingMode.Toast)
                AdToast.ShowLoading(notice, timeOut * 1.25f, false);

            yield return new WaitForEndOfFrame();
        }

        protected IEnumerator IEWaitLoadAd(float timeOut)
        {
            // Real time: with timeScale 0 (pause menu, a fullscreen ad) a scaled timer never expires and the
            // waterfall step - and the caller waiting on it, e.g. a reward button - would wait forever.
            float end = Time.realtimeSinceStartup + timeOut;
            while (state == AdState.LoadRequest && Time.realtimeSinceStartup < end)
                yield return null;

            if (state == AdState.LoadRequest)
            {
                isStillLoading = false;
                state = AdState.LoadTimeOut;
                LogWarning($"IEWaitLoadAd ID: {id} TIMEOUT! No response within {timeOut} seconds.");
                // Banner / MREC: nobody asks again (full-screen ads load on the next show) and the waterfall stops at a
                // timeout; a slow network used to leave the slot empty until the next game state change.
                if (IsInlineType)
                    ScheduleRetry();
            }
        }

        public virtual void ReloadAd(float delayTime = 0.25f)
        {
            if (AdsManager.IsRemovedAds)
            {
                if (DebugMode.IsOn)
                    LogWarning($"ReloadAd skipped: Ads are removed or an inter/open/reward ad is currently showing.");
                return;
            }

            if (delayTime == 0)
                delayTime = 0.25f;

            UnityMainThreadDispatcher.Enqueue(() =>
            {
                Log($"Ad re-load in {delayTime}s");
                if (reloadCoroutine != null)
                    StopCoroutine(reloadCoroutine);
                reloadCoroutine = StartCoroutine(IEReloadAd(delayTime));
            });
        }

        public virtual IEnumerator IEReloadAd(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            // Bounded: AdSplash.IsShowing stays true if the splash coroutine throws or a game has no splash scene.
            float splashEnd = Time.realtimeSinceStartup + 10f;
            while (AdSplash.IsShowing && Time.realtimeSinceStartup < splashEnd)
                yield return null;

            // A request still in flight answers by itself (its LoadRequest state routes the answer). Setting None here
            // made the answer be ignored and left the slot "still loading" with no request: a banner stuck empty
            // (V02D, Pixel 5: two reload triggers 0.25 s apart).
            if (isStillLoading && !IsLoadStale)
            {
                Log($"Reload skipped: a load is still in flight ({state})");
                reloadCoroutine = null;
                yield break;
            }

            isStillLoading = false;
            state = AdState.None;
            yield return IELoadAd(null, item, config.adLoadTimeout);
            reloadCoroutine = null;
        }

        public virtual IEnumerator IEShowAd(Action<AdType, AdState> result, string item, float delayShow = 0.25f)
        {
            if (!isCanShow)
                yield break;

            state = AdState.ShowRequest;

            if (!string.IsNullOrEmpty(item))
                this.item = item;
            else
                this.item = GameStateManager.CurrentState.ToString();
            this.result = result;

            if (type == AdType.Inter || type == AdType.Reward || type == AdType.RewardInter || type == AdType.AppOpen)
            {
                AdToast.SetUpdate(noticeOnAdBrake, 0.8f, delayShow);
                adBreakNoticeShown = true;   // no auto-hide: DestroyAd hides it (reward ends without its own notice)
                // Realtime: Reward is often shown from a pause menu (timeScale 0), where WaitForSeconds never ends.
                yield return new WaitForSecondsRealtime(delayShow);
            }
        }

        protected IEnumerator IEWaitShowAd()
        {
            float elapsed = 120f;
            while ((state == AdState.Show || state == AdState.ShowSuccess) && elapsed > 0)
            {
                elapsed -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (elapsed <= 0)
            {
                if (type != AdType.Banner && type != AdType.Mrec && type != AdType.InGame)
                    PauseApp(false, "IEWaitShowAd Timeout - Force Close Ad");
            }
        }

        protected virtual void OnAdLoadError(string error, Action onMaxRetry = null)
        {
            isCanShow = false;
#if USE_ADMOB
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    this.error = error;
                    if (this.error.Contains(".")) this.error = this.error.Split(new char[] { '.' }).FirstOrDefault();
                    this.error = this.error.Substring(0, Math.Min(40, this.error.Length));
                }
                state = AdState.LoadNotAvailable;

                if (showLoadingMode != ShowLoadingMode.None)
                {
                    if (type == AdType.Reward || type == AdType.RewardInter)
                    {
                        if (hasInternet)
                            AdToast.SetUpdate(FailedNotice("Ad load FAILED: "), 1f, 1.5f, true);
                        else
                            AdToast.SetUpdate(AdToast.Text(BaseText.NoInternet), 1f, 1.5f, true);
                    }
                    else if (type == AdType.AppOpen || type == AdType.Inter)
                    {
                        AdToast.HideLoading();
                    }
                }

                // A neutral answer (e.g. a native video ad the placement cannot show) before the last ID: the waterfall
                // goes on. At the last ID it asks again without spending the failure budget, up to its own limit.
                bool neutral = retryNeutralError;
                retryNeutralError = false;
                if (id.Equals(idList.LastOrDefault()) && !(neutral && ScheduleNeutralRetry()))
                {
                    if (!ScheduleRetry())
                    {
                        LogWarning("Max retry attempts reached: reloads again on network back, game state change or SDK ready.");
                        onMaxRetry?.Invoke();
                    }
                }
            });
#endif
        }

        protected void OnAdShowFailed(string error)
        {
#if USE_ADMOB
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    this.error = error;
                    if (this.error.Contains(".")) this.error = this.error.Split(new char[] { '.' }).FirstOrDefault();
                    this.error = this.error.Substring(0, Math.Min(40, this.error.Length));
                }
                state = AdState.ShowFailed;

                if (showLoadingMode != ShowLoadingMode.None && (type == AdType.Reward || type == AdType.RewardInter))
                {
                    AdToast.ShowNotice(FailedNotice("Ad show FAILED: "), 1.5f);
                    adBreakNoticeShown = false;   // replaced by the failure notice (auto-hides)
                }

                // Always (not only when a loading UI was shown): the game was paused for this fullscreen ad
                // (timeScale 0, audio off) and IEWaitShowAd exits on ShowFailed without resuming it.
                if (type == AdType.Inter || type == AdType.Reward || type == AdType.RewardInter || type == AdType.AppOpen)
                    PauseApp(false, $"OnAdShowFailed {placement} {type} {item}");
                DestroyAd();
            });
#endif
        }

        protected virtual void OnAdClose()
        {
#if USE_ADMOB
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                if (state == AdState.None)
                    return;

                state = AdState.Close;

                if (type != AdType.Banner && type != AdType.Mrec && type != AdType.InGame)
                {
                    DestroyAd();
                }
            });
#endif
        }

        public virtual void DestroyAd()
        {
#if USE_ADMOB
            if (!UnityMainThreadDispatcher.IsExist)
                return;

            UnityMainThreadDispatcher.Enqueue(() =>
            {
                isCanShow = false;
                // A load in flight belongs to the destroyed ad and never answers: left set, every reload after it was
                // skipped (banner destroyed for an app open while loading stayed empty: V02D, Pixel 5).
                isStillLoading = false;

                state = AdState.None;

                if (type != AdType.Banner && type != AdType.Mrec && type != AdType.InGame)
                {
                    PauseApp(false, $"DestroyAd {placement} {type} {item}");

                    if (type != AdType.Reward && type != AdType.RewardInter)
                    {
                        AdsManager.LastTimeShowAd = DateTime.Now;
                        AdToast.HideLoading();
                    }
                    else if (adBreakNoticeShown && AdToast.instance != null)
                    {
                        // Rewarded closed early / native rewarded: the ad-break toast would stay on screen
                        // (Full mode blocks every touch). A granted reward already replaced it with noticeOnAdClose.
                        AdToast.HideLoading();
                    }
                    adBreakNoticeShown = false;
                }
            });
#endif
        }

        #region LOGGER
        private void ResetLogLoad()
        {
            error = null;
            revenue = 0;
            sourceName = null;
            loadTime = 0;
            loadTimeStart = DateTime.Now;
            durationTime = 0;
            durationTimeStart = DateTime.Now;
        }

        private void ResetLogShow()
        {
            revenue = 0;
            durationTime = 0;
            durationTimeStart = DateTime.Now;
        }

        /// <summary>The event of an ad state: "ad_reward_show_success".</summary>
        internal static string EventName(AdType type, AdState state) =>
            $"ad_{FirebaseManager.ToSnakeCase(type.ToString())}_{FirebaseManager.ToSnakeCase(state.ToString())}";

        public void LogState()
        {
            if (!AnalyticsManager.IsReady)
                return;
            var parameter = AdParameter();
            if (loadTime > 0)
                parameter["ad_load_time"] = loadTime.ToString("#0", culture);
            if (!string.IsNullOrEmpty(error))
                parameter["ad_error"] = error;
            if (durationTime > 0)
                parameter["ad_duration_time"] = durationTime.ToString("#0", culture);

            AnalyticsManager.LogEventExact(EventName(type, state), parameter);

            if (DebugMode.IsOn)
                Log(string.Format("AdParameter ad_status: {0} -- ad_item: {1} -- ad_id: {2} -- ad_source: {3} -- internet: {4} -- loadTime: {5} -- durationTime: {6}",
                                               state.RegexToId(), item, id, sourceName, internet, loadTime.ToString("#0", culture), durationTime.ToString("#0", culture)));
        }

        private static readonly HashSet<int> adMilestones = new HashSet<int>
        {
            5, 10, 20, 30, 40, 50, 100, 150, 200, 300, 400, 500, 750, 1000
        };
        public void LogMilestone()
        {
            if (!AnalyticsManager.IsReady)
                return;
            if (type == AdType.Inter && adMilestones.Contains(userData.adInterstitial))
                AnalyticsManager.LogEventExact($"ad_{FirebaseManager.ToSnakeCase(type.ToString())}_{userData.adInterstitial}_times", AdParameter());

            if ((type == AdType.Reward || type == AdType.RewardInter) && adMilestones.Contains(userData.adRewarded))
                AnalyticsManager.LogEventExact($"ad_{FirebaseManager.ToSnakeCase(type.ToString())}_{userData.adRewarded}_times", AdParameter());

            bool isTrackingType = type == AdType.Inter || type == AdType.Reward || type == AdType.RewardInter;
            if (isTrackingType && adMilestones.Contains(userData.adTotal))
                AnalyticsManager.LogEventExact($"ad_success_{userData.adTotal}_times", AdParameter());
        }

        // AppsFlyer in-app events of the event sheet (ad_interstitial, ad_rewarded): value = shown so far, for UA
        // campaigns that optimise on ad views. Independent of Firebase being ready.
        private void LogAppsFlyerAdCount()
        {
#if USE_APPSFLYER
            string eventName = type == AdType.Inter ? "ad_interstitial"
                : type == AdType.Reward || type == AdType.RewardInter ? "ad_rewarded" : null;
            if (eventName == null || userData == null)
                return;
            int count = eventName == "ad_interstitial" ? userData.adInterstitial : userData.adRewarded;
            try
            {
                AppsFlyer.logEvent(eventName, new Dictionary<string, string> { { "value", count.ToString() } });
            }
            catch (Exception ex) { Debug.LogException(ex); }
#endif
        }

        protected long valueMicros = 0;
        protected double revenue = 0;
        protected string currency = "USD";
        protected CultureInfo culture = CultureInfo.CreateSpecificCulture("en-US");

        /// <summary>
        /// Maps the AdMob ad source name (AdapterResponseInfo.AdSourceName, e.g. "AdMob Network", "Meta Audience Network",
        /// "Liftoff Monetize") to a stable AppsFlyer monetization network name. AdMob keeps "googleadmob" (the previous
        /// value) so existing dashboards stay continuous; unknown sources pass through lower-cased.
        /// </summary>
        internal static string ToMonetizationNetwork(string adSourceName)
        {
            if (string.IsNullOrEmpty(adSourceName)) return "googleadmob";
            string s = adSourceName.ToLowerInvariant();
            if (s.Contains("admob") || s.Contains("google")) return "googleadmob";
            if (s.Contains("meta") || s.Contains("facebook")) return "facebook";
            if (s.Contains("liftoff") || s.Contains("vungle")) return "liftoff";
            if (s.Contains("applovin")) return "applovin";
            if (s.Contains("unity")) return "unityads";
            if (s.Contains("mintegral")) return "mintegral";
            if (s.Contains("pangle")) return "pangle";
            if (s.Contains("ironsource")) return "ironsource";
            return s.Trim();
        }

        public void LogImpressionData(object data)
        {
            try
            {
                // Impression-level revenue is time-sensitive: Google asks to send it OUTSIDE the main-thread hop
                // (developers.google.com/admob/unity/global-settings). The dispatcher runs in Update, which waits while
                // the app is in the background (e.g. the player opened the store from the ad) and is lost if the app is
                // closed meanwhile. This part uses no Unity API.
                long micros = 0;
                double rev = 0;
                string cur = "USD";
                string precision = "Unknown";
#if USE_ADMOB
                if (data is AdValue adValue)
                {
                    micros = adValue.Value;
                    rev = micros / 1000000d;
                    cur = string.IsNullOrEmpty(adValue.CurrencyCode) ? "USD" : adValue.CurrencyCode;
                    precision = adValue.Precision.ToString();
                }
#endif
                // Reset per impression: never re-send the previous impression's value.
                valueMicros = micros;
                revenue = rev;
                currency = cur;

#if USE_APPSFLYER
                try
                {
                    // AppsFlyer: monetizationNetwork = "the network that served the ad" (dev.appsflyer.com/hc/docs/ad-revenue-1),
                    // mediationNetwork = the mediation platform (AdMob for both AdMob and native paths).
                    string media = ToMonetizationNetwork(sourceName);
                    MediationNetwork network = MediationNetwork.GoogleAdMob;
                    Dictionary<string, string> additionalParams = new Dictionary<string, string>
                    {
                        { AdRevenueScheme.AD_UNIT, id },
                        { AdRevenueScheme.AD_TYPE, type.RegexToId() },
                        { AdRevenueScheme.PLACEMENT, item },
                        { "precision", precision }
                    };
                    var adRevenueData = new AFAdRevenueData(media, network, cur, rev);
                    AppsFlyer.logAdRevenue(adRevenueData, additionalParams);
                }
                catch (Exception ex) { Debug.LogException(ex); }
#endif

                // Firebase revenue at once too: on the main-thread queue it waited while the app was in the background
                // and was lost when the app was closed meanwhile (Firebase below AppsFlyer). LogEventExact uses no Unity API.
                AnalyticsManager.LogEventExact("ad_impression_revenue", new Dictionary<string, object>
                {
                    { "value", rev },
                    { "currency", cur },
                    { "ad_format", type.RegexToId() },
                    { "ad_source", sourceName.RegexToId() },
                    { "life_time_value", (userData != null ? userData.lifeTimeValue : 0d) + rev },
                });

                // Unity-side bookkeeping (user data, Taichi PlayerPrefs / Firebase, logs) stays on the main thread.
                UnityMainThreadDispatcher.Enqueue(() =>
                {
                    if (data == null) Debug.LogWarning("LogImpressionData: data NULL");
                    Log($"AdValue: valueMicros={micros} revenue={rev.ToString("#0.000000", culture)} currency={cur} precision={precision}");

                    if (userData != null)
                        userData.lifeTimeValue += rev;
                    if (TaichiManager.Instance != null && userData != null)
                        TaichiManager.Instance.ProcessAdRevenue(rev, cur, userData.lifeTimeValue);
                    else
                        LogWarning("TaichiManager.Instance or userData is null --> revenue not processed by Taichi");

                    Log($"ad_impression {item.RegexToId()} {sourceName.RegexToId()} {rev.ToString("#0.000000", culture)} {cur} lifeTimeValue: {(userData != null ? userData.lifeTimeValue.ToString("#0.000000", culture) : "-")}");
                });
            }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>Firebase ad parameters (ad_platform, ad_format... = FirebaseAnalytics.Parameter* names).</summary>
        protected Dictionary<string, object> AdParameter()
        {
            var parameter = new Dictionary<string, object>
            {
                { "ad_platform", platform.RegexToId() },
                { "ad_format", type.RegexToId() },
                { "ad_unit_name", id.RegexToId() },
                { "ad_source", sourceName.RegexToId() },
                { "value", revenue },
                { "currency", currency },
                { "ad_state", state.RegexToId() },
                { "ad_placement", placementName.RegexToId() },
                { "ad_item", item.RegexToId() },
                { "internet", internet.RegexToId() },
            };
            if (userData != null)
            {
                parameter["session"] = userData.session;
                parameter["level"] = userData.currentLevel;
                parameter["login_day"] = userData.loginDay;
            }
            parameter["ad_ctr"] = Math.Round(AdCtr.Get(id), 3);
            return parameter;
        }
        #endregion

        protected virtual void OnDestroy()
        {
            StopAllCoroutines();
            CancelInvoke();
            AppOpenOnScreen.End(this);   // DestroyAd's state change is enqueued: it may never run for a destroyed object
            DestroyAd();
            LogWarning("OnDestroy");
        }

        internal void PauseApp(bool isPause, string from) { Debug.Log($"{TAG} PauseApp Request: {isPause} triggered from: {from}"); UnityMainThreadDispatcher.Enqueue(() => { AdsManager.HandleAdPauseState(isPause); }); }
        internal void Log(string v) { if (DebugMode.IsOn) Debug.Log(TAG + v); }
        internal void LogWarning(string v) { if (DebugMode.IsOn || Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.LinuxEditor) Debug.LogWarning(TAG + v); }
        internal void LogError(string v) { if (DebugMode.IsOn || Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.LinuxEditor) Debug.LogError(TAG + v); }
    }

    public enum ShowLoadingMode
    {
        None,
        Toast,
        Full
    }

#if !USE_APPSFLYER
    public enum MediationNetwork { GoogleAdMob }
#endif
}