using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;
#if UNITY_IOS
using System.Runtime.InteropServices;
#endif

#if USE_ADMOB
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
#endif

namespace Base.Ads
{
    public class AdmobBanner : AdmobBase
    {
        [SerializeField] private bool loadOnStart = true;
        [SerializeField] private bool showOnLoaded = true;
        [SerializeField] private int timeAutoReload = 20;
        [SerializeField] private bool reloadOnClick = true;

#if UNITY_IOS && !UNITY_EDITOR
		[DllImport("__Internal")] private static extern float GetScreenScale();
		[DllImport("__Internal")] private static extern float GetScreenNativeScale();
		[DllImport("__Internal")] private static extern bool GetIsDownsampling();
#endif

        private float _screenScale;
        private float screenScale
        {
            get
            {
                if (_screenScale == 0)
                {
#if UNITY_IOS && !UNITY_EDITOR

					bool isDownsampling = GetIsDownsampling();
					float _screenNativeScale = GetScreenNativeScale();
					_screenScale = GetScreenScale();
					LogWarning($"screenScale: isDownsampling: {isDownsampling} NativeScale: {_screenNativeScale} Scale: {_screenScale}");
					if (isDownsampling)
						_screenScale = _screenNativeScale;
#else
                    _screenScale = Screen.dpi / 160f;
#endif
                }
                return _screenScale;
            }
        }

        protected BannerView ad = null;
        /// <summary>The BannerView holds a loaded ad (it may be hidden for an app open or a disabled object).</summary>
        private bool hasLoadedAd;
        private bool hiddenByDisable;
        private bool hiddenForAppOpen;
        /// <summary>The ad was on screen (or loaded to be shown) when the app open came: shown again when it ends.</summary>
        private bool showAfterAppOpen;
#if USE_ADMOB
        /// <summary>Ad unit and width of the BannerView: a reload with the same ones refreshes it in place.</summary>
        private string viewId;
        private int viewWidth;
#endif

#if !USE_ADMOB
        protected class BannerView : FakeAd { }
#endif

        [Header("BANNER NATIVE")]
        [SerializeField]
        protected AdZative zative = null;

        protected override void Start()
        {
            base.Start();

            if (userData != null)
                ApplyRemoveAds(userData.isVIP || userData.isRemovedAds);

            if (loadOnStart && type == AdType.Banner)
                ReloadAd();
        }

        protected override void Awake()
        {
            base.Awake();
            BaseTextLabels.AddTo(gameObject);

            if (config.adBannerFlow == AdFlow.OnlyDefault || config.adBannerFlow == AdFlow.Both)
            {
                if (zative != null)
                    zative.gameObject.SetActive(false);
            }
            else if (config.adBannerFlow == AdFlow.OnlyNative)
            {
                if (zative != null)
                    zative.gameObject.SetActive(true);

                gameObject.SetActive(false);
            }

            if (mainCanvas == null)
                mainCanvas = GetComponentInParent<Canvas>();

            if (mainCanvas == null)
                throw new Exception("mainCanvas NULL");

            if (adPlaceholder == null)
                adPlaceholder = GetComponentInChildren<RectTransform>();

            if (adPlaceholder == null)
                throw new Exception("adPlaceholder NULL");

            isInitialized = true;
        }

        private void OnEnable()
        {
            GameStateManager.OnGameStateChanged += OnGameStateChanged;
            UserDataBase.OnVIPChanged += OnRemoveAdChanged;
            UserDataBase.OnRemovedAdsChanged += OnRemoveAdChanged;
            AppOpenOnScreen.OnChanged += OnAppOpenOnScreenChanged;
            hiddenForAppOpen = AppOpenOnScreen.IsShowing;   // a change while disabled was not heard
            if (hiddenByDisable)
            {
                hiddenByDisable = false;
                if (hiddenForAppOpen)
                {
                    showAfterAppOpen = true;
                }
                else
                {
                    showAfterAppOpen = false;
                    ShowAd(null);
                }
            }
        }

        private void OnDisable()
        {
            GameStateManager.OnGameStateChanged -= OnGameStateChanged;
            UserDataBase.OnVIPChanged -= OnRemoveAdChanged;
            UserDataBase.OnRemovedAdsChanged -= OnRemoveAdChanged;
            AppOpenOnScreen.OnChanged -= OnAppOpenOnScreenChanged;
            // The native view draws over every Unity UI: an MREC of a closed popup (or the AdMob banner replaced by the
            // native one) would stay on screen.
            // NotTime: hidden by the game (stays hidden), unless only for an app open.
            if (hasLoadedAd && (state != AdState.NotTime || showAfterAppOpen))
            {
                hiddenByDisable = true;
                HideAd();
            }
        }

        private void OnApplicationPause(bool pause)
        {
            if (!pause)
            {
                OnGameStateChanged(GameStateManager.CurrentState, GameState.Other, null);
            }
        }

        private void OnGameStateChanged(GameState current, GameState last, object data = null)
        {
            if (isInitialized && type == AdType.Banner && (!isStillLoading || IsLoadStale) && AdsRecovery.IsEmptyInlineState(state)
                && (current == GameState.Main || current == GameState.Play || current == GameState.Resume
                || current == GameState.Lose || current == GameState.Win))
            {
                ResetRetryBudget();   // a new screen is a new opportunity: the retries spent before do not count
                ReloadAd();
            }
        }

        /// <summary>VIP and Remove Ads both hide the ad: the value of one event says nothing about the other.</summary>
        private void OnRemoveAdChanged(bool _) => ApplyRemoveAds(userData != null && (userData.isVIP || userData.isRemovedAds));

        private void ApplyRemoveAds(bool isVip)
        {
            if (isVip)
            {
                AdBannerSpace.Set(0);
                StopAllCoroutines();
                DestroyAd();
            }

            if (adPlaceholder != null)
                adPlaceholder.gameObject.SetActive(!isVip);
        }

        /// <summary>Hidden only while an app open is on screen, not while one loads (it blinked on every background load).</summary>
        private void OnAppOpenOnScreenChanged(bool showing)
        {
            if (type == AdType.Banner || type == AdType.Mrec)
            {
                if (showing)
                {
                    // NotTime: hidden already by the game.
                    showAfterAppOpen |= hasLoadedAd && state != AdState.NotTime;
                    hiddenForAppOpen = true;
                    Log("App open on screen -> Hide banner.");
                    HideAd();
                }
                else if (hiddenForAppOpen)
                {
                    // Only what was on screen comes back: an MREC the game had not shown popped up after every app
                    // open; an empty banner loads.
                    hiddenForAppOpen = false;
                    bool show = showAfterAppOpen || (type == AdType.Banner && !hasLoadedAd);
                    showAfterAppOpen = false;
                    if (show && !hiddenByDisable)
                    {
                        Log("App open left the screen -> Show banner again.");
                        ShowAd(null);
                    }
                }
            }
        }

        public override IEnumerator IELoadAd(Action<AdType, AdState> result, string item, float timeOut = 6.8f, ShowLoadingMode showLoadingMode = ShowLoadingMode.None)
        {
            if (!string.IsNullOrEmpty(item))
                this.item = item;
            else
                this.item = GameStateManager.CurrentState.ToString();
            this.result = result;

            if (!isCanShow)
            {
                yield return base.IELoadAd(result, item, timeOut, showLoadingMode);
                yield return IELoadAdWaterfall(LoadAd, result, item, timeOut);
            }
        }

        public bool IsEditor
        {
            get
            {
#if UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        protected override void LoadAd()
        {
            base.LoadAd();
            if (!LoadStarted)
                return;
#if USE_ADMOB
            int adWidth = type == AdType.Mrec ? 0 : BannerWidth();
            // Same ad unit and width: the BannerView loads its next ad in place (the refresh of the Google SDK); the
            // current ad stays on screen meanwhile instead of an empty strip until the new one arrives.
            if (ad != null && !ad.IsDestroyed && viewId == id && viewWidth == adWidth)
            {
                ad.LoadAd(new AdRequest());
                return;
            }

            if (ad != null && !ad.IsDestroyed)
            {
                ad.OnBannerAdLoaded -= OnAdLoaded;
                ad.OnBannerAdLoadFailed -= OnAdLoadError;
                ad.OnAdImpressionRecorded -= OnSuccess;
                ad.OnAdPaid -= OnAdPaid;
                ad.OnAdClicked -= OnAdClicked;
                ad.Destroy();
            }
            hasLoadedAd = false;
            viewId = id;
            viewWidth = adWidth;

            if (type == AdType.Mrec)
            {
                if (nativeX > 0)
                    ad = new BannerView(id, AdSize.MediumRectangle, nativeX, nativeY);
                else
                    ad = new BannerView(id, AdSize.MediumRectangle, AdPosition.Center);
            }
            else
            {
                AdSize adaptiveSize = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(adWidth);
                // Clear the banner's height before it loads (dp -> px -> canvas units); OnAdLoaded corrects it, a
                // failed load keeps it so the UI does not jump between reloads.
                if (mainCanvas != null && mainCanvas.scaleFactor > 0f)
                    AdBannerSpace.Set(adaptiveSize.Height * MobileAds.Utils.GetDeviceScale() / mainCanvas.scaleFactor);
                if (nativeX > 0)
                    ad = new BannerView(id, adaptiveSize, nativeX, nativeY);
                else
                    ad = new BannerView(id, adaptiveSize, AdPosition.Bottom);
            }

            if (!showOnLoaded || hiddenByDisable || hiddenForAppOpen)
                ad.Hide();
            ad.OnBannerAdLoaded += OnAdLoaded;
            ad.OnBannerAdLoadFailed += OnAdLoadError;
            ad.OnAdImpressionRecorded += OnSuccess;
            ad.OnAdPaid += OnAdPaid;
            ad.OnAdClicked += OnAdClicked;

            AdRequest request = new AdRequest();
            ad.LoadAd(request);
#endif
        }

#if USE_ADMOB
        /// <summary>Full-width adaptive banner width (dp) of the safe area.</summary>
        private static int BannerWidth()
        {
            int adWidth = AdSize.FullWidth;
            if (adWidth < 0)
            {
                float deviceScale = MobileAds.Utils.GetDeviceScale();
                if (deviceScale <= 0f)
                    deviceScale = 1f;
                int safeWidth = Mathf.RoundToInt(Screen.safeArea.width / deviceScale);
                if (safeWidth > 0)
                    adWidth = safeWidth;
            }
            return adWidth;
        }
#endif

        /// <summary>
        /// Seconds to the next ad after an impression: banner Remote Config adBannerReload (as AdZative), else the
        /// prefab timeAutoReload; at least 30 s (the minimum refresh rate of AdMob). 0 = off.
        /// </summary>
        private int ReloadSeconds
        {
            get
            {
                int seconds = type == AdType.Banner && config != null && config.adBannerReload > 0
                    ? config.adBannerReload : timeAutoReload;
                return seconds > 0 ? Mathf.Max(AdZative.MinInlineReloadSec, seconds) : 0;
            }
        }

        protected override void OnAdPaid(AdValue adValue)
        {
            // Revenue first, on the SDK thread (LogImpressionData sends AppsFlyer immediately, Unity work is enqueued).
            try
            {
                LogImpressionData(adValue);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                int seconds = ReloadSeconds;
                if (seconds > 0)
                    ReloadAd(seconds);
            });
        }

        private void OnAdClicked()
        {
            if (reloadOnClick)
            {
                Log("Ad clicked --> Reload Ad in 0.5s");
                ReloadAd();
            }
        }

        private void OnAdLoaded()
        {
#if USE_ADMOB
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                if (ad == null || ad.IsDestroyed)
                    return;
                hasLoadedAd = true;
                if (state != AdState.LoadRequest)
                {
                    // Late fill after its step timed out: the strip is empty, so take it and drop the retry in flight.
                    // Hidden (app open / disabled object): kept for ShowAd.
                    if (!AdsRecovery.IsEmptyInlineState(state))
                        return;
                    Log($"Late fill kept ({state})");
                    if (reloadCoroutine != null)
                    {
                        StopCoroutine(reloadCoroutine);
                        reloadCoroutine = null;
                    }
                    isStillLoading = false;
                }
                GetSourceInfo(ad.GetResponseInfo());
                state = AdState.LoadAvailable;
                SetAdCustomPosition();

                if (showOnLoaded && hiddenForAppOpen)
                    showAfterAppOpen = true;
                else if (showOnLoaded && !hiddenByDisable)
                    ad.Show();
            });
#endif
        }

        protected void OnAdLoadError(LoadAdError error)
        {
#if USE_ADMOB
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                // An answer after its step timed out was already counted as a failure (and retried).
                if (state != AdState.LoadRequest)
                    return;
                base.OnAdLoadError(error, () =>
                {
                    if (zative != null)
                    {
                        Log("Show Zative Banner as fallback");
                        gameObject.SetActive(false);
                        zative.gameObject.SetActive(true);
                        zative.ReloadAd();
                    }
                });
            });
#endif
        }

        public void HideAd()
        {
            ad?.Hide();
            state = AdState.NotTime;
        }

        /// <summary>Shows the loaded ad again (after HideAd); with none loaded, loads one.</summary>
        public void ShowAd(Action<AdType, AdState> result)
        {
            this.result = result;
            if (hasLoadedAd && ad != null)
            {
                state = AdState.Show;
                ad.Show();
            }
            else
            {
                state = AdState.ShowNotAvailable;
                if (isActiveAndEnabled && !AdsManager.IsRemovedAds)
                    ReloadAd();
            }
        }

        public override void DestroyAd()
        {
#if USE_ADMOB
            if (ad != null && !ad.IsDestroyed)
            {
                ad.OnBannerAdLoaded -= OnAdLoaded;
                ad.OnBannerAdLoadFailed -= OnAdLoadError;
                ad.OnAdImpressionRecorded -= OnSuccess;
                ad.OnAdPaid -= OnAdPaid;
                ad.OnAdClicked -= OnAdClicked;
                ad.Destroy();
                Log($"DestroyAd {placement} SUCCESS");
            }
            hasLoadedAd = false;
            viewId = null;
#endif
            base.DestroyAd();
        }

        public void SetAdCustomPosition()
        {
#if USE_ADMOB
            UnityMainThreadDispatcher.Enqueue(() =>
            {
                try
                {
                    if (ad == null)
                    {
                        LogWarning("Optimus: Cannot set position. BannerView is null.");
                        return;
                    }

                    float adWidth = 320;
                    float adHeight = 50;
                    float scaleFactor = mainCanvas.scaleFactor;
                    if (type == AdType.Mrec)
                    {
                        adWidth = ad.GetWidthInPixels() / scaleFactor;
                        adHeight = ad.GetHeightInPixels() / scaleFactor;
                        adPlaceholder.sizeDelta = new Vector2(adWidth, adHeight);
                    }
                    else
                    {
                        adWidth = ad.GetWidthInPixels() / scaleFactor;
                        adHeight = ad.GetHeightInPixels() / scaleFactor;
                        adPlaceholder.sizeDelta = new Vector2(0, adHeight);

                        AdBannerSpace.Set(adHeight);
                    }

                    adPlaceholder.ForceUpdateRectTransforms();
                    adPlaceholder.GetWorldCorners(worldCorners);

                    Vector3 topLeftWorldPosition = worldCorners[1];
                    Vector2 screenPosition;

                    if (mainCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        // For Overlay, world position IS screen position (mostly), but GetWorldCorners handles it safely.
                        screenPosition = topLeftWorldPosition;
                    }
                    else
                    {
                        if (uiCamera == null)
                            uiCamera = Camera.allCameras.FirstOrDefault(x => x.orthographic);

                        // For Screen Space - Camera or World Space
                        if (uiCamera != null)
                        {
                            screenPosition = uiCamera.WorldToScreenPoint(topLeftWorldPosition);
                        }
                        else
                        {
                            // Fallback safe mode
                            screenPosition = RectTransformUtility.WorldToScreenPoint(null, adPlaceholder.position);
                        }
                    }

                    // 1. Invert Y-Axis
                    // Unity: (0,0) is Bottom-Left.
                    // AdMob: (0,0) is Top-Left.
                    // We need to calculate the distance from the TOP of the screen.
                    var safeArea = Screen.safeArea;
                    Vector2 anchorMin = safeArea.position;
                    float bottomHeight = anchorMin.y;
                    Vector2 anchorMax = safeArea.position + safeArea.size;
                    float topHeight = Screen.height - bottomHeight - safeArea.height;

                    float yFromTop = 0;
                    float xFromLeft = 0;

                    yFromTop = Screen.height - screenPosition.y;
                    xFromLeft = screenPosition.x;

                    // 2. Convert Pixels to Native Units (Dp or Points)
                    if (Application.platform == RuntimePlatform.IPhonePlayer || Application.platform == RuntimePlatform.OSXPlayer)
                    {
                        if (type == AdType.Mrec)
                        {
                            nativeX = ScalePixelsToNativeUnits(xFromLeft - anchorMin.x);
                        }
                        else
                        {
                            nativeX = ScalePixelsToNativeUnits(xFromLeft);
                        }
                        nativeY = ScalePixelsToNativeUnits(yFromTop - topHeight);
                    }
                    else
                    {
                        nativeX = ScalePixelsToNativeUnits(xFromLeft);
                        nativeY = ScalePixelsToNativeUnits(yFromTop);
                    }

                    Log($"screen ({Screen.width}x{Screen.height}) safeArea {safeArea} anchorMin: {anchorMin} anchorMax: {anchorMax} topHeight: {topHeight} bottomHeight: {bottomHeight} scaleFactor: {scaleFactor} screenPosition: {screenPosition} xFromLeft: {xFromLeft} yFromTop: {yFromTop} -> Native: ({nativeX}, {nativeY}) AdSize: ({adWidth}x{adHeight})");

                    // 3. Apply to AdMob
                    if (type == AdType.Banner && Application.platform == RuntimePlatform.Android)
                        ad.SetPosition(AdPosition.Bottom);
                    else
                        ad.SetPosition(nativeX, nativeY);

#if UNITY_EDITOR
                    if (type == AdType.Banner)
                        ad.SetPosition(AdPosition.Bottom);
#endif
                }
                catch (Exception ex)
                {
                    LogError("Failed to set ad position: " + ex.Message);
                }
            });
#endif
        }

        /// <summary>
        /// Converts Unity physical pixels to Device Independent Pixels (Android) or Points (iOS).
        /// </summary>
        private int ScalePixelsToNativeUnits(float pixelValue)
        {
            Log($"ScalePixelsToNativeUnits: pixelValue: {pixelValue} dpi: {Screen.dpi} screenScale: {screenScale}");
            return Mathf.RoundToInt(pixelValue / screenScale);
        }

        [Header("OPTIONs")]
        [SerializeField] private Camera uiCamera;
        private Vector3[] worldCorners = new Vector3[4];
        [SerializeField] protected Canvas mainCanvas;
        [SerializeField] protected RectTransform adPlaceholder;
        private int nativeX;
        private int nativeY;
    }
}
