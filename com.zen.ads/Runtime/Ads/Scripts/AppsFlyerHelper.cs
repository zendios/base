using System;
using System.Collections;
using System.Collections.Generic;
using Base.Ads;
using UnityEngine;
#if USE_APPSFLYER
using AppsFlyerSDK;
#endif

#if APPSFLYER_TOO_OLD
#error Base needs AppsFlyer 7.0.0 or newer: Base > Hub > Setup, AppsFlyer row, "Use 7.0.3".
#endif

#if !USE_APPSFLYER
/// <summary>AppsFlyer not installed: the Splash still calls IEInit, which does nothing.</summary>
public class AppsFlyerHelper : MonoBehaviour
{
    /// <summary>Nothing to start without AppsFlyer.</summary>
    public static IEnumerator IEInit()
    {
        yield break;
    }
}
#else
/// <summary>
/// Starts AppsFlyer 7 from the Splash (on ADsManager.prefab) and keeps the install's conversion data: isNonOrganic and
/// the ua_* install source. Order from the SDK's BasicIntegration.md: OnSessionReady, init, listeners, start on session
/// ready.
/// </summary>
public class AppsFlyerHelper : MonoBehaviour
{
    private const string Tag = "[AppsFlyer] ";
    /// <summary>Longest wait for the SDK calls of IEInit.</summary>
    private const float InitTimeoutSeconds = 5f;
    /// <summary>Longest wait for OnSessionReady before start() is called anyway: on Android the first launch after
    /// install can miss it (BasicIntegration.md, Session Ready Listener).</summary>
    private const float SessionReadyTimeoutSeconds = 5f;

    [Tooltip("Receive the install's conversion data (isNonOrganic, ua_* install source).")]
    [SerializeField] private bool getConversionData = true;
    [Tooltip("IEInit waits until AppsFlyer is initialized (at most 5 s). It never waits for the conversion data.")]
    [SerializeField] private bool waitInitDone = true;

    private static AppsFlyerHelper instance;
    private static bool isInitDone;
    private static bool isSessionStarted;

    private void Awake()
    {
        instance = this;
        // AppsFlyer 7 sends every native callback (session ready, conversion data, deep links) as
        // UnitySendMessage(name of this GameObject, "onRPCEvent"), and only the SDK's AppsFlyer component has that
        // method. Added here, not in the prefab: a game without AppsFlyer would get a missing script.
        if (!TryGetComponent<AppsFlyer>(out _))
            gameObject.AddComponent<AppsFlyer>();
    }

    /// <summary>Initializes AppsFlyer; start() follows on its own once the session is ready.</summary>
    public static IEnumerator IEInit()
    {
        if (instance == null)
            throw new Exception($"{Tag}no AppsFlyerHelper: it lives on ADsManager.prefab, in the Splash scene.");

        AdConfig config = AdConfig.Instance;
        if (config == null || string.IsNullOrEmpty(config.devKey))
        {
            Debug.LogError($"{Tag}devKey is empty in AdConfig");
            yield break;
        }

        isInitDone = false;
        _ = InitAndStart(config.devKey, config.appId);
        if (!instance.waitInitDone)
            yield break;

        float elapsed = 0;
        while (!isInitDone && elapsed < InitTimeoutSeconds)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        Log($"init in {elapsed:0.0}s");
    }

    private static async Awaitable InitAndStart(string devKey, string appId)
    {
        isSessionStarted = false;
        try
        {
            AppsFlyer.OnSessionReady -= OnSessionReady;
            AppsFlyer.OnSessionReady += OnSessionReady;
            // init first: on Android it opens the RPC bridge the other calls go through
            await AppsFlyer.init(devKey, appId, instance);
            await AppsFlyer.enableDebug(DebugMode.IsOn);
            if (instance.getConversionData)
                await AppsFlyer.registerConversionListener(OnConversionDataSuccess, OnConversionDataFail);
            await AppsFlyer.registerSessionReadyListener();
            Log("waiting for session ready");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
        finally
        {
            isInitDone = true;
        }

        float waited = 0;
        while (!isSessionStarted && waited < SessionReadyTimeoutSeconds)
        {
            await Awaitable.NextFrameAsync();
            waited += Time.unscaledDeltaTime;
        }
        if (!isSessionStarted)
        {
            Log($"no session ready after {SessionReadyTimeoutSeconds} s, starting anyway");
            await StartSession();
        }
    }

    private static void OnSessionReady(object sender, EventArgs e)
    {
        Log("session ready");
        _ = StartSession();
    }

    private static async Awaitable StartSession()
    {
        if (isSessionStarted)
            return;
        isSessionStarted = true;
        AppsFlyer.OnSessionReady -= OnSessionReady;
        try
        {
            await AppsFlyer.start();
            Log("started");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
        }
    }

    private static void OnConversionDataSuccess(string conversionData)
    {
        if (string.IsNullOrEmpty(conversionData))
            return;
        Dictionary<string, object> data = AppsFlyer.CallbackStringToDictionary(conversionData);
        bool isOrganic = data != null && "Organic".Equals(Text(data, "af_status"));
        DataManager.UserData.isNonOrganic = !isOrganic;
        Log($"conversion data: isNonOrganic {!isOrganic}");
        SaveInstallSource(data);
    }

    private static void OnConversionDataFail(string error) => Log("conversion data failed: " + error);

    // AppsFlyer caches the conversion data of the install and returns the same data on every launch
    // (dev.appsflyer.com/hc/docs/conversion-data-android). The ua_* user properties show the campaign in Firebase; the
    // ua_attribution event, sent once, keeps the full names (event values up to 100 characters, user properties 36).
    private static void SaveInstallSource(Dictionary<string, object> data)
    {
        var user = DataManager.UserData;
        if (data == null || user == null || !Base.AnalyticsManager.IsReady)
            return;   // Firebase would drop the properties: try again on the next launch

        bool firstTime = string.IsNullOrEmpty(user.ua_network);
        bool organic = Text(data, "af_status") == "Organic";
        user.ua_network = organic ? "organic" : Text(data, "media_source");
        if (!organic)
        {
            user.ua_campaign = Text(data, "campaign");
            user.ua_adgroup = Text(data, "af_adset");
            user.ua_creative = Text(data, "af_ad");
        }
        if (!firstTime || string.IsNullOrEmpty(user.ua_network))
            return;

        var parameters = new Dictionary<string, object> { { "ua_network", user.ua_network } };
        AddIfSet(parameters, "ua_campaign", Text(data, "campaign"));
        AddIfSet(parameters, "ua_campaign_id", Text(data, "campaign_id"));
        AddIfSet(parameters, "ua_adgroup", Text(data, "af_adset"));
        AddIfSet(parameters, "ua_creative", Text(data, "af_ad"));
        AddIfSet(parameters, "ua_channel", Text(data, "af_channel"));
        Base.AnalyticsManager.LogEvent("ua_attribution", parameters);
    }

    private static string Text(Dictionary<string, object> data, string key) =>
        data.TryGetValue(key, out var value) && value != null ? value.ToString() : null;

    private static void AddIfSet(Dictionary<string, object> parameters, string key, string value)
    {
        if (!string.IsNullOrEmpty(value))
            parameters[key] = value;
    }

    private static void Log(string message)
    {
        if (DebugMode.IsOn)
            Debug.Log(Tag + message);
    }
}
#endif
