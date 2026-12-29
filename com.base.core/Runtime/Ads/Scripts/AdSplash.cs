using Base;
using Base.Ads;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

public class AdSplash : MonoBehaviour
{
    public static bool IsShowing = true; [SerializeField, Tooltip("Make sure scene add in build settings")]
    protected int loadSceneMainIndex = 1;
    [SerializeField]
    protected LoadSceneMode loadSceneMainMode = LoadSceneMode.Single;

    [SerializeField]
    protected int loadSceneGameIndex = 0;
    [SerializeField]
    protected LoadSceneMode loadSceneGameMode = LoadSceneMode.Additive;

    [SerializeField, Tooltip("Show the Welcome screen (Terms of Service, Privacy Policy, ACCEPT) once, before the consent check. " +
        "Not required by GDPR, US state laws or Apple: the consent form and ATT are. Off = one tap less at first start.")]
    protected bool showWelcomePopup = false;

    protected AdConfig adConfig;

    // A second (additive) game scene only when it is in the Build Settings: a missing index threw in
    // GetSceneByBuildIndex and stopped the splash with its loading screen on top of the game.
    private bool HasGameScene => loadSceneGameIndex > 1 && loadSceneGameIndex != loadSceneMainIndex &&
                                 loadSceneGameIndex < SceneManager.sceneCountInBuildSettings;

    // Track parallel scene loading operations
    private AsyncOperation mainSceneLoadOp;
    private AsyncOperation gameSceneLoadOp;

    // Cache PlayerPrefs to avoid Disk I/O bottleneck during startup
    private int cachedInterstitialShowCount = -1;

    protected int showInterstitial
    {
        get
        {
            if (AdConfig.Instance != null)
                adConfig = AdConfig.Instance;
            return adConfig != null ? adConfig.adInterOnFTUE : 0;
        }
    }

    public bool isShowInterstitial
    {
        get
        {
            if (cachedInterstitialShowCount == -1)
            {
                cachedInterstitialShowCount = PlayerPrefs.GetInt("isShowInterstitial", 0);
            }
            return cachedInterstitialShowCount < showInterstitial;
        }
        set
        {
            // Note: Preserving the original logic where assigning ANY value increments the counter.
            // Cached in RAM to prevent multiple Disk writes during critical initialization.
            if (cachedInterstitialShowCount == -1)
            {
                cachedInterstitialShowCount = PlayerPrefs.GetInt("isShowInterstitial", 0);
            }

            cachedInterstitialShowCount++;
            PlayerPrefs.SetInt("isShowInterstitial", cachedInterstitialShowCount);
        }
    }

    private void Start()
    {
        IsShowing = true;
        AudioListener.volume = 0;

        StartCoroutine(DOLoad());
    }

    private static void ShowStep(string step, float progress, float duration) => AdToast.SetUpdate(StepText(step), progress, duration);

    // The steps are technical: a game in another language shows "Loading..." instead.
    private static string StepText(string step) => BaseTexts.Language == BaseTexts.English ? step : AdToast.Text(BaseText.Loading);

    private IEnumerator DOLoad()
    {
        Log("Checking App Tracking Transparency...");
        AdToast.ShowLoading(StepText("Checking App Tracking Transparency..."), 60f);
        yield return new WaitForSeconds(0.25f);
        yield return ATTHelper.IECheck();

        Log("Data manager initialize....");
        ShowStep("Data manager initialize....", 0.10f, 10f);
        yield return new WaitForEndOfFrame();
        yield return DataManager.IELoad();

        Log("Checking User Messaging Platform...");
        ShowStep("Checking UMP...", 0.20f, 10f);
        yield return new WaitForEndOfFrame();
        if (showWelcomePopup)
            yield return UMP.Instance.IEShowWelcome();
        yield return UMP.Instance.IECheck();

        // Firebase before AppsFlyer and ads: an event or user property sent before Firebase is ready is dropped (no queue),
        // and Remote Config decides the flow and the ads.
        Log("Firebase initialize...");
        ShowStep("Firebase Manager initialize......", 0.25f, 5f);
        yield return new WaitForEndOfFrame();
        yield return RemoteConfigManager.Init();
        DataManager.UserData?.SendStartUserProperties();

        Log("Getting remote config...");
        ShowStep("Firebase manager getting remote config...", 0.30f, 5f);
        yield return new WaitForEndOfFrame();
        yield return RemoteConfigManager.Fetch();

        // AppsFlyer init and start now; its conversion data (only the is_Non_Organic user property, nothing here reads
        // it) arrives in the background instead of holding the Splash up to 2.5 s. Ad revenue goes to AppsFlyer at the
        // first impression, after start.
        Log("Checking AppsFlyer...");
        ShowStep("Checking AppsFlyer...", 0.35f, 5f);
        StartCoroutine(AppsFlyerHelper.IEInit());

        // Ads SDK in the background, after Firebase (its init events) and AppsFlyer (revenue): the Splash no longer
        // waits up to 6.8 s for it; LoadAds and the placements wait for it.
        if (UMP.CanRequestAds)
            AdsManager.StartInit();

        var userData = DataManager.UserData;
        var gameConfig = DataManager.GameConfig;

        if (gameConfig != null && !string.IsNullOrEmpty(gameConfig.FTUE_LevelVariant))
            userData.abTesting = gameConfig.FTUE_LevelVariant;
        else
            userData.abTesting = "Control";

        Log($"FTUE_LevelVariant: {(gameConfig != null ? gameConfig.FTUE_LevelVariant : "Null")} A/B testing: {userData.abTesting}");

        if ((gameConfig != null && gameConfig.inAppUpdate) || DataManager.IsForceUpdate)
        {
            ShowStep("Checking new version...", 0.40f, 10f);
            yield return new WaitForEndOfFrame();
            bool isAvailable = false;
            yield return InAppUpdate.Instance.CheckForUpdate((available) => { isAvailable = available; });
            // A forced update shows even when Google Play offers none to this device (rollout, no Play Store, iOS):
            // its button then opens the store page.
            if (isAvailable || (DataManager.IsForceUpdate && !Application.isEditor))
                yield return InAppUpdate.Instance.DOShow(null, DataManager.IsForceUpdate);
        }

        if (!AdsManager.IsRemovedAds && isShowInterstitial)
        {
            // FTUE interstitial unchanged: it waits for the SDK as before (up to the init timeout).
            ShowStep("Ads manager init...", 0.50f, 10f);
            while (AdsManager.IsInitializing)
                yield return null;

            bool admobInter = adConfig.adInterFlow == AdFlow.OnlyDefault || adConfig.adInterFlow == AdFlow.Both;
            if (admobInter && !AdsManager.IsInitialized)
            {
                AdsManager.LoadInterOpenOnInit();   // init slower than its timeout: load once it is ready
            }
            else if (admobInter)
            {
                yield return AdsManager.IELoad(PlacementType.AdmobInterOpen, (type, state) =>
                {
                    if (state == AdState.LoadRequest)
                        ShowStep("Checking open data...", 0.60f, 10f);
                }, "ftue", ShowLoadingMode.None);
            }
        }

        ShowStep("Loading scene main...", 0.80f, 10f);
        yield return new WaitForEndOfFrame();
        yield return IELoadGameScene();

        ShowStep("Active scene game...", 0.90f, 10f);
        yield return new WaitForEndOfFrame();
        yield return IEActiveScene();

        while (AudioListener.volume < 1f)
        {
            AudioListener.volume += 0.5f * Time.deltaTime;
            yield return null;
        }

        if (!AdsManager.IsRemovedAds && isShowInterstitial)
        {
            if (adConfig.adInterFlow == AdFlow.OnlyDefault || adConfig.adInterFlow == AdFlow.Both)
            {
                bool isAvaiable = AdsManager.CheckAvailable(PlacementType.AdmobInterOpen, "ftue");
                if (isAvaiable)
                {
                    yield return AdsManager.IEShow(PlacementType.AdmobInterOpen, (type, state) =>
                    {
                        if (state == AdState.ShowSuccess)
                            isShowInterstitial = false;
                    }, "ftue", 0f);
                }
                else if (adConfig.adInterFlow == AdFlow.Both)
                {
                    yield return AdsManager.IELoadShow(PlacementType.AdZativeInterOpen, (type, state) =>
                    {
                        if (state == AdState.ShowSuccess)
                            isShowInterstitial = false;
                    }, "ftue", ShowLoadingMode.None);
                }
            }
            else if (adConfig.adInterFlow == AdFlow.OnlyNative)
            {
                yield return AdsManager.IELoadShow(PlacementType.AdZativeInterOpen, (type, state) =>
                {
                    if (state == AdState.ShowSuccess)
                        isShowInterstitial = false;
                }, "ftue", ShowLoadingMode.None);
            }
        }

        yield return new WaitForEndOfFrame();

        AdsManager.LoadAds();

        AdToast.HideLoading();
        ShowTestAdsNotice();
        IsShowing = false;

        // One scene: the home (Main). Main + game scene: straight into the game (Load); the game's GameManager calls
        // Ready once level, player and map are set up. Enqueued so every listener of the loaded scenes is subscribed.
        if (HasGameScene)
            UnityMainThreadDispatcher.Enqueue(() => GameStateManager.Load());
        else
            UnityMainThreadDispatcher.Enqueue(() => GameStateManager.Main());
    }

    // Test ads earn nothing: say so on screen in development builds (a release build has no test ads: an empty
    // placement shows nothing, and Build Check warns at the end of the build).
    private static void ShowTestAdsNotice()
    {
        if (!Debug.isDebugBuild)
            return;
        int missing = 0;
        foreach (var ad in AdsManager.Placements.Values)
        {
            if (ad is AdmobBase admob && admob.IsOnFallbackTestId)
                missing++;
        }
        if (AdsManager.UseIdTest)
            AdToast.ShowNotice("Test ads: Test IDs is ON in AdConfig.", 3f);
        else if (missing > 0)
            AdToast.ShowNotice($"Test ads: {missing} ad placements have no ID in AdIds.", 3f);
    }

    protected IEnumerator IELoadGameScene()
    {
#if UNITY_EDITOR
        // Play started in another scene (Base > Play From Splash): back to that scene instead of the main one.
        string openScene = UnityEditor.SessionState.GetString("Base.PlayFromSplash.Scene", "");
        if (!string.IsNullOrEmpty(openScene))
        {
            mainSceneLoadOp = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(openScene,
                new LoadSceneParameters(loadSceneMainMode));
            if (mainSceneLoadOp != null) yield return mainSceneLoadOp;
            yield return new WaitForEndOfFrame();
            yield break;
        }
#endif
        // We only start loading if the scene isn't already loaded (or loading)
        Scene mainScene = SceneManager.GetSceneByBuildIndex(loadSceneMainIndex);
        if (!mainScene.IsValid() || !mainScene.isLoaded)
        {
            AnalyticsManager.LogEvent("load_scene_main");
            mainSceneLoadOp = SceneManager.LoadSceneAsync(loadSceneMainIndex, loadSceneMainMode);
            // Yielding the operation directly is the Unity-standard way to wait for it.
            if (mainSceneLoadOp != null) yield return mainSceneLoadOp;
        }

        if (HasGameScene)
        {
            Scene gameScene = SceneManager.GetSceneByBuildIndex(loadSceneGameIndex);
            if (!gameScene.IsValid() || !gameScene.isLoaded)
            {
                AnalyticsManager.LogEvent("load_scene_game");
                gameSceneLoadOp = SceneManager.LoadSceneAsync(loadSceneGameIndex, loadSceneGameMode);
                if (gameSceneLoadOp != null) yield return gameSceneLoadOp;
            }
        }
        yield return new WaitForEndOfFrame();
    }

    protected IEnumerator IEActiveScene()
    {
        // Defensive check: Ensure parallel loading coroutine is actually finished.
        // If main SDKs loaded faster than scenes, we must wait here.
        while (mainSceneLoadOp != null && !mainSceneLoadOp.isDone)
        {
            yield return null;
        }

        while (gameSceneLoadOp != null && !gameSceneLoadOp.isDone)
        {
            yield return null;
        }

        AnalyticsManager.LogEvent("active_scene_game");

        if (loadSceneGameIndex > 0)
        {
            Scene checkActiveScene;
            if (HasGameScene)
            {
                checkActiveScene = SceneManager.GetSceneByBuildIndex(loadSceneGameIndex);
            }
            else
            {
                checkActiveScene = SceneManager.GetSceneByBuildIndex(loadSceneMainIndex);
            }

            yield return null;

            if (checkActiveScene.IsValid() && checkActiveScene.isLoaded)
            {
                SceneManager.SetActiveScene(checkActiveScene);
                Log($"Active scene set to: {checkActiveScene.name}");
            }
            else
            {
                LogError($"Failed to set active scene. Index {loadSceneGameIndex} is invalid or not loaded.");
            }
        }
        yield return new WaitForEndOfFrame();
    }

    public void Log(string value)
    {
        if (DebugMode.IsOn)
            Debug.Log(value);
    }

    public void LogWarning(string value)
    {
        if (DebugMode.IsOn)
            Debug.LogWarning(value);
    }

    public void LogError(string value)
    {
        if (DebugMode.IsOn)
            Debug.LogError(value);
    }
}