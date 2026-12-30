#if USE_FIREBASE
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
using Firebase.RemoteConfig;
using Firebase.Crashlytics;
#if USE_FIREBASE_MESSAGE
using Firebase.Messaging;
#endif
#endif
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Base
{
    public class FirebaseManager : MonoBehaviour
    {
        public static WaitForSeconds waitTime = null;
        public static string FirebaseToken = "";
        public static Dictionary<string, object> DefaultRemoteConfig = new Dictionary<string, object>();
        public static string TAG = "Firebase ";
        protected static UserData userData => DataManager.UserData;

        internal static int session = 0;
        protected static long firebaseSessionId = 0;
        public static long FirebaseSessionId
        {
            get
            {
                return firebaseSessionId;
            }
            set
            {
                string lastValue = PlayerPrefs.GetString("FirebaseSessionId", "");
                if (lastValue != value.ToString())
                {
                    firebaseSessionId = value;
                    PlayerPrefs.SetString("FirebaseSessionId", value.ToString());
                    session = PlayerPrefs.GetInt("FirebaseSessionIdChangeCount", 0);
                    PlayerPrefs.SetInt("FirebaseSessionIdChangeCount", session + 1);
                }
            }
        }


        [SerializeField]
        private FirebaseStatus status = FirebaseStatus.UnAvailable;
        public static FirebaseStatus Status
        {
            get
            {
                if (instance)
                    return instance.status;
                return FirebaseStatus.Faulted;
            }
            private set
            {
                if (instance)
                    instance.status = value;
            }
        }

#if USE_FIREBASE && USE_FIREBASE_MESSAGE
        public static FirebaseMessage FirebaseMessage { get; set; }
#endif

        public static FirebaseStatus AnalyticStatus = FirebaseStatus.Initialing;
        public static FirebaseStatus RemoteStatus = FirebaseStatus.Initialing;
        public static FirebaseStatus MessageStatus = FirebaseStatus.Initialing;

        protected static FirebaseManager instance { get; set; }

        private void Awake()
        {
            try
            {
                if (instance != null)
                    Destroy(gameObject);
                if (instance == null)
                    instance = this;
                DontDestroyOnLoad(gameObject);
            }
            catch (Exception ex)
            {
                Debug.LogError(TAG + "Exception: " + ex.Message);
            }
        }

        #region Base
        public static IEnumerator DoCheckStatus(Dictionary<string, object> remoteDefaultConfig = null, float timeOut = 2.5f)
        {
            if (instance == null)
            {
                Debug.LogError(TAG + "NULL");
                yield break;
            }
#if !USE_FIREBASE
            Debug.LogWarning(TAG + "Set Symbol USE_FIREBASE in Player Settings");
            yield break;
#else
            if (Status == FirebaseStatus.Available
                && AnalyticStatus == FirebaseStatus.Initialized
                && RemoteStatus == FirebaseStatus.Initialized
                && MessageStatus == FirebaseStatus.Initialized)
            {
                yield break;
            }

            var elapsedTime = 0f;
            Status = FirebaseStatus.Checking;

            Debug.Log(TAG + "CheckDependencies: Checking");
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task != null)
                {
                    if (task.Result == DependencyStatus.Available)
                    {
                        Status = FirebaseStatus.Available;
                        Debug.Log(TAG + "CheckDependencies: " + task.Result);
                    }
                    else
                    {
                        Debug.LogError(TAG + "CheckDependencies: " + task.Result);
                    }
                }
                else
                {
                    Debug.LogError(TAG + "CheckDependencies: task NULL");
                }
            });

            while (Status == FirebaseStatus.Checking && elapsedTime < timeOut)
            {
                elapsedTime += Time.deltaTime;
                yield return waitTime;
            }

            if (Status == FirebaseStatus.Available)
            {
                AnalyticStatus = FirebaseStatus.Initialing;
                Debug.Log(TAG + "Analytics " + "Initialing");

                try
                {
                    FirebaseAnalytics.SetAnalyticsCollectionEnabled(true);

                    //var consentStatus = ConsentInformation.CanRequestAds() ? ConsentStatus.Granted : ConsentStatus.Denied;
                    //IDictionary<ConsentType, ConsentStatus> consentSettings = null;
                    //consentSettings.Add(ConsentType.AdStorage, consentStatus);
                    //consentSettings.Add(ConsentType.AdUserData, consentStatus);
                    //consentSettings.Add(ConsentType.AnalyticsStorage, consentStatus);
                    //consentSettings.Add(ConsentType.AdPersonalization, consentStatus);
                    //FirebaseAnalytics.SetConsent(consentSettings);

                    AnalyticStatus = FirebaseStatus.Initialized;
                    Debug.Log(TAG + "Analytics " + "Initialized");
                }
                catch (FirebaseException ex)
                {
                    Debug.LogError(TAG + "Analytics " + "Initialized " + ex.Message + "\n" + ex.StackTrace);
                    AnalyticStatus = FirebaseStatus.UnknownError;
                }
                catch (Exception ex)
                {
                    Debug.LogError(TAG + "Analytics " + "Initialized " + ex.Message + "\n" + ex.StackTrace);
                    AnalyticStatus = FirebaseStatus.UnknownError;
                }

                // No Firebase app (missing or wrong GoogleService-Info.plist / google-services.json): every other
                // Firebase call throws and would end the caller's coroutine (AdSplash would stop there).
                if (AnalyticStatus != FirebaseStatus.Initialized)
                    yield break;

                FirebaseAnalytics.GetSessionIdAsync().ContinueWithOnMainThread(task =>
                {
                    if (task.IsCompleted && !task.IsCanceled && !task.IsFaulted)
                    {
                        FirebaseSessionId = task.Result;
                        Debug.Log($"Firebase Analytics Session ID obtained: {FirebaseSessionId}");
                    }
                    else
                    {
                        Debug.LogWarning("Failed to obtain Firebase Analytics Session ID.");
                    }
                });

                if (remoteDefaultConfig != null && remoteDefaultConfig.Count > 0)
                {
                    var remoteConfig = FirebaseRemoteConfig.DefaultInstance;
                    if (remoteConfig != null)
                    {
                        DefaultRemoteConfig = remoteDefaultConfig;
                        elapsedTime = 0f;
                        RemoteStatus = FirebaseStatus.Initialing;
                        Debug.Log(TAG + "RemoteConfig " + "Initialing");

                        try
                        {
                            remoteConfig.SetDefaultsAsync(DefaultRemoteConfig).ContinueWithOnMainThread(task =>
                            {
                                RemoteStatus = LogTaskCompletion(task, TAG + "RemoteConfig SetDefaultsAsync");
                            });
                        }
                        catch (FirebaseException ex)
                        {
                            RemoteStatus = FirebaseStatus.Faulted;
                            Debug.LogError(TAG + "RemoteConfig " + "Initialized " + ex.Message + "\n" + ex.StackTrace);
                        }
                        catch (Exception ex)
                        {
                            RemoteStatus = FirebaseStatus.Faulted;
                            Debug.LogError(TAG + "RemoteConfig " + "Initialized " + ex.Message + "\n" + ex.StackTrace);
                        }

                        elapsedTime = 0f;
                        while (RemoteStatus == FirebaseStatus.Initialing && elapsedTime < timeOut)
                        {
                            elapsedTime += Time.deltaTime;
                            yield return waitTime;
                        }
                    }
                    else
                    {
                        Debug.LogError(TAG + "RemoteConfig " + " NULL");
                    }
                }

#if USE_FIREBASE_MESSAGE
                try
                {
                    MessageStatus = FirebaseStatus.Initialing;
                    Debug.Log(TAG + "Messaging " + "Initialing");

                    FirebaseMessaging.TokenReceived += OnTokenReceived;
                    FirebaseMessaging.MessageReceived += OnMessageReceived;

                    ///FirebaseMessaging.SubscribeAsync(topic).ContinueWith(task =>
                    ///{
                    ///    LogTaskCompletion(task, TAG + "SubscribeAsync");
                    ///});

                    // No permission request here: iOS shows its dialog only once, so NotificationManager asks after the
                    // player accepts the reminder offer. FCM uses the same OS permission.
                    MessageStatus = FirebaseStatus.Initialized;
                    Debug.Log(TAG + "Messaging " + "Initialized");
                }
                catch (FirebaseException ex)
                {
                    MessageStatus = FirebaseStatus.Faulted;
                    Debug.LogError(TAG + "Messaging " + "Initialized " + ex.Message + "\n" + ex.StackTrace);
                }
                catch (Exception ex)
                {
                    MessageStatus = FirebaseStatus.Faulted;
                    Debug.LogError(TAG + "Messaging " + "Initialized " + ex.Message + "\n" + ex.StackTrace);
                }

                elapsedTime = 0f;
                while (MessageStatus == FirebaseStatus.Initialing && elapsedTime < timeOut)
                {
                    elapsedTime += Time.deltaTime;
                    yield return waitTime;
                }
#endif
            }
#endif
        }

        protected static FirebaseStatus LogTaskCompletion(Task task, string operation)
        {
            FirebaseStatus status = FirebaseStatus.Initialing;
#if USE_FIREBASE
            if (task.IsCanceled)
            {
                Debug.Log(operation + " Canceled");
                status = FirebaseStatus.Canceled;
            }
            else if (task.IsFaulted)
            {
                Debug.Log(operation + " Encounted an error");
                foreach (Exception exception in task.Exception.Flatten().InnerExceptions)
                {
                    string errorCode = "";
                    FirebaseException firebaseEx = exception as FirebaseException;
                    if (firebaseEx != null)
                        errorCode = string.Format("Error.{0}: ", firebaseEx.ErrorCode.ToString());
                    Debug.LogError(errorCode + exception.ToString());
                }
                status = FirebaseStatus.Faulted;
            }
            else if (task.IsCompleted)
            {
                Debug.Log(operation + " Completed");
                status = FirebaseStatus.Completed;
            }
#else
            status = FirebaseStatus.Faulted;
#endif
            return status;
        }
        #endregion

        #region FirebaseRemoteConfigs
        public static IEnumerator DoFetchRemoteData(Action<FirebaseStatus> status, int cacheExpirationHours = 12, float timeOut = 6.8f)
        {
#if !USE_FIREBASE
            Debug.LogWarning(TAG + "Set Symbol USE_FIREBASE in Player Settings");
            status?.Invoke(FirebaseStatus.Faulted);
            yield break;
#else
            Debug.Log(TAG + "DoFetchRemoteData");
            if (instance == null || RemoteStatus != FirebaseStatus.Completed)
            {
                Debug.LogError(TAG + "NULL");
                status?.Invoke(FirebaseStatus.Faulted);
                yield break;
            }

            LogEvent("fetch_remote_data_" + ToSnakeCase(FirebaseStatus.Checking.ToString()));

            var elapsedTime = 0f;

            while (elapsedTime < timeOut && RemoteStatus != FirebaseStatus.Completed)
            {
                elapsedTime += Time.deltaTime;
                yield return waitTime;
            }

            if (!IsConnected)
            {
                Debug.LogError(TAG + "DoFetchRemoteData NoInternet");
                RemoteStatus = FirebaseStatus.NoInternet;
                status?.Invoke(FirebaseStatus.NoInternet);
                LogEvent("fetch_remote_data_" + ToSnakeCase(RemoteStatus.ToString()));
                yield break;
            }

            elapsedTime = 0f;
            RemoteStatus = FirebaseStatus.Fetching;
            LogEvent("fetch_remote_data_" + ToSnakeCase(RemoteStatus.ToString()));

            FetchAsync((s) =>
            {
                if (RemoteStatus == FirebaseStatus.Fetching)
                {
                    RemoteStatus = s;
                    status?.Invoke(RemoteStatus);
                }
                LogEvent("fetch_remote_data_" + ToSnakeCase(RemoteStatus.ToString()));
            }, cacheExpirationHours);

            while (elapsedTime < timeOut && RemoteStatus == FirebaseStatus.Fetching)
            {
                elapsedTime += Time.deltaTime;
                yield return waitTime;
            }

            if (RemoteStatus == FirebaseStatus.Fetching)
            {
                Debug.LogError(TAG + "DoFetchRemoteData TimeOut " + elapsedTime.ToString("0.0"));
                RemoteStatus = FirebaseStatus.TimeOut;
                status?.Invoke(RemoteStatus);
                LogEvent("fetch_remote_data_" + ToSnakeCase(RemoteStatus.ToString()));
            }
#endif
        }

        public static void FetchAsync(Action<FirebaseStatus> status, int cacheExpirationHours = 6)
        {
#if USE_FIREBASE
            if (DebugMode.IsOn)
                cacheExpirationHours = 0;

            FirebaseRemoteConfig.DefaultInstance.FetchAsync(TimeSpan.FromHours(cacheExpirationHours)).ContinueWithOnMainThread((fetchTask) =>
            {
                try
                {
                    if (!fetchTask.IsCompleted)
                    {
                        if (fetchTask?.Exception?.Flatten()?.InnerExceptions != null)
                        {
                            foreach (Exception exception in fetchTask.Exception.Flatten().InnerExceptions)
                            {
                                string errorCode = "";
                                FirebaseException firebaseEx = exception as FirebaseException;
                                if (firebaseEx != null)
                                {
                                    errorCode = string.Format("Error.{0}: ", firebaseEx.ErrorCode.ToString());
                                }
                                Debug.LogError(errorCode + exception.ToString());
                            }
                        }

                        Debug.LogError(TAG + "DoFetchRemoteData Fetch " + fetchTask?.Status + " " + fetchTask?.Exception?.Message);
                        status?.Invoke(FirebaseStatus.Faulted);
                        status = null;
                    }
                    else
                    {
                        Debug.Log(TAG + "DoFetchRemoteData Fetch completed successfully!");
                        var info = FirebaseRemoteConfig.DefaultInstance.Info;
                        switch (info.LastFetchStatus)
                        {
                            case LastFetchStatus.Success:
                                if (RemoteStatus == FirebaseStatus.Fetching)
                                {
                                    FirebaseRemoteConfig.DefaultInstance.ActivateAsync().ContinueWithOnMainThread(task =>
                                    {
                                        Debug.Log(string.Format(TAG + "DoFetchRemoteData Remote data loaded and ready (last fetch time {0}).", info.FetchTime));

                                        string remoteData = TAG + "DoFetchRemoteData";
                                        foreach (var i in FirebaseRemoteConfig.DefaultInstance.Keys)
                                        {
                                            string key = i;
                                            remoteData += "\n" + key + ": " + FirebaseRemoteConfig.DefaultInstance.GetValue(key).StringValue;
                                        }

                                        Debug.Log(remoteData);
                                        status?.Invoke(FirebaseStatus.Success);
                                        status = null;
                                    });
                                }
                                break;
                            case LastFetchStatus.Failure:
                                switch (info.LastFetchFailureReason)
                                {
                                    case FetchFailureReason.Error:
                                        Debug.LogError(TAG + "DoFetchRemoteData LastFetchStatus.Failure:  Error -> Unknown reason");
                                        status?.Invoke(FirebaseStatus.UnknownError);
                                        break;
                                    case FetchFailureReason.Throttled:
                                        Debug.LogError(TAG + "DoFetchRemoteData LastFetchStatus.Failure: Throttled -> until " + info.ThrottledEndTime);
                                        status?.Invoke(FirebaseStatus.TimeOut);
                                        break;
                                    default:
                                        Debug.LogError(TAG + "DoFetchRemoteData LastFetchStatus.Failure: " + info.LastFetchFailureReason.ToString());
                                        status?.Invoke(FirebaseStatus.UnAvailable);
                                        break;
                                }
                                break;
                            case LastFetchStatus.Pending:
                                Debug.LogError(TAG + "DoFetchRemoteData Latest Fetch call still pending.");
                                status?.Invoke(FirebaseStatus.Pending);
                                break;
                            default:
                                Debug.LogError(TAG + "DoFetchRemoteData Unkown " + info.LastFetchStatus.ToString());
                                status?.Invoke(FirebaseStatus.UnAvailable);
                                break;
                        }
                    }
                }
                catch (FirebaseException ex)
                {
                    Debug.LogError(TAG + "DoFetchRemoteData FirebaseException: " + ex.Message);
                    status?.Invoke(FirebaseStatus.UnknownError);
                    status = null;
                }
                catch (Exception ex)
                {
                    Debug.LogError(TAG + "DoFetchRemoteData Exception: " + ex.Message);
                    status?.Invoke(FirebaseStatus.UnknownError);
                    status = null;
                }
            });
#endif
        }

        public static string RemoteGetValueString(string title, string defaultValue)
        {
            try
            {
#if USE_FIREBASE
                if (FirebaseRemoteConfig.DefaultInstance.Keys != null && FirebaseRemoteConfig.DefaultInstance.Keys.Contains(title))
                {
                    var value = FirebaseRemoteConfig.DefaultInstance.GetValue(title).StringValue;
                    //Debug.Log("-------> " + TAG + "Remote: " + title + " | " + value);
                    return value;
                }
                else
                {
                    Debug.LogWarning("-------> " + TAG + "Remote: " + title + " NOT FOUND");
                }
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError(title + " Exception: " + ex.Message);
                Debug.LogException(ex);
            }
            return defaultValue;
        }

        public static int RemoteGetValueInt(string title, int defaultValue)
        {
            try
            {
#if USE_FIREBASE
                if (FirebaseRemoteConfig.DefaultInstance.Keys != null && FirebaseRemoteConfig.DefaultInstance.Keys.Contains(title))
                {
                    var value = FirebaseRemoteConfig.DefaultInstance.GetValue(title).LongValue;
                    //Debug.Log("-------> " + TAG + "Remote: " + title + " | " + value);
                    return (int)value;
                }
                else
                {
                    Debug.LogWarning("-------> " + TAG + "Remote: " + title + " NOT FOUND");
                }
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError(title + " Exception: " + ex.Message);
                Debug.LogException(ex);
            }
            return defaultValue;
        }

        public static bool RemoteGetValueBoolean(string title, bool defaultValue)
        {
            try
            {
#if USE_FIREBASE
                if (FirebaseRemoteConfig.DefaultInstance.Keys != null && FirebaseRemoteConfig.DefaultInstance.Keys.Contains(title))
                {
                    var value = FirebaseRemoteConfig.DefaultInstance.GetValue(title).BooleanValue;
                    //Debug.Log("-------> " + TAG + "Remote: " + title + " | " + value);
                    return value;
                }
                else
                {
                    Debug.LogWarning("-------> " + TAG + "Remote: " + title + " NOT FOUND");
                }
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError("-------> " + TAG + "Remote: " + title + " Exception: " + ex.Message);
                Debug.LogException(ex);
            }
            return defaultValue;
        }

        public static float RemoteGetValueFloat(string title, float defaultValue)
        {
            try
            {
#if USE_FIREBASE

                if (FirebaseRemoteConfig.DefaultInstance.Keys != null && FirebaseRemoteConfig.DefaultInstance.Keys.Contains(title))
                {
                    var style = NumberStyles.Float;
                    var culture = CultureInfo.CreateSpecificCulture("en-US");
                    float value = defaultValue;
                    string stringValue = FirebaseRemoteConfig.DefaultInstance.GetValue(title).StringValue;

                    if (float.TryParse(stringValue, style, culture, out value))
                    {
                        //Debug.Log("-------> " + TAG + "Remote: " + title + "   " + FirebaseRemoteConfig.DefaultInstance.GetValue(title).StringValue + "  |  " + value + " DoubleValue: " + FirebaseRemoteConfig.DefaultInstance.GetValue(title).DoubleValue);
                        return value;
                    }
                    else
                    {
                        return (float)FirebaseRemoteConfig.DefaultInstance.GetValue(title).DoubleValue;
                    }
                }
                else
                {
                    Debug.LogWarning("-------> " + TAG + "Remote: " + title + " NOT FOUND");
                }
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError("-------> " + TAG + "Remote: " + title + " Exception: " + ex.Message);
                Debug.LogException(ex);
            }
            return defaultValue;
        }

        public static byte[] RemoteGetValueArray(string title)
        {
            try
            {
#if USE_FIREBASE
                if (FirebaseRemoteConfig.DefaultInstance.Keys != null && FirebaseRemoteConfig.DefaultInstance.Keys.Contains(title))
                {
                    var value = FirebaseRemoteConfig.DefaultInstance.GetValue(title).ByteArrayValue;
                    //Debug.Log("-------> " + TAG + "Remote: " + title + " | " + value);
                    return (byte[])value;
                }
                else
                {
                    Debug.LogWarning("-------> " + TAG + "Remote: " + title + " NOT FOUND");
                }
#endif
            }
            catch (Exception ex)
            {
                Debug.LogError(title + " Exception: " + ex.Message);
                Debug.LogException(ex);
            }
            return null;
        }
        #endregion

        #region FirebaseAnalytic
        public static void SetUser(string title, object property)
        {
#if USE_FIREBASE
            try
            {
                if (instance == null || AnalyticStatus != FirebaseStatus.Initialized || property == null)
                {
                    if (instance == null)
                    {
                        Debug.LogWarning(TAG + "NULL");
                    }
                    else
                    {
                        Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus);
                    }
                    return;
                }

                FirebaseAnalytics.SetUserProperty(ToFirebaseName(title), property.ToString());   // the gate of user properties
            }
            catch (Exception ex)
            {
                Debug.LogError(TAG + "SetUser: " + ex.Message);
            }
#endif
        }

        public static void LogIAP(string screen, string productId, IAPStatus status, string localizedPrice, string isoCurrencyCode, string reason = null)
        {
#if USE_FIREBASE
            if (instance == null || AnalyticStatus != FirebaseStatus.Initialized)
            {
                if (instance == null)
                {
                    Debug.LogWarning(TAG + "NULL");
                }
                else
                {
                    Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus);
                }
                return;
            }

            if (!string.IsNullOrEmpty(productId) && userData != null)
            {
                string id = productId.Split(".").Last();

                if (string.IsNullOrEmpty(screen))
                    screen = GameStateManager.CurrentState.RegexToId();

                var param = new Parameter[]
                {
                    Param("product_id", productId ),
                    Param("placement", screen.RegexToId() ),
                    Param("localized_price", localizedPrice ),
                    Param("iso_currency_code", isoCurrencyCode ),
                    Param("total_play", userData.totalPlay ),
                    Param("total_win", userData.totalWin ),
                    Param("soft_currency", userData.totalSoftCurrency ),
                    Param("hard_currency", userData.totalHardCurrency ),
                    Param("login_day", userData.loginDay ),
                    Param("session", session )
                };

                if (!string.IsNullOrEmpty(reason))
                    param = param.Append(Param("reason", ToSnakeCase(reason))).ToArray();

                Send("iap" + "_" + status.ToString().ToLower(), param);

                if (!string.IsNullOrEmpty(productId) && productId.Split(".").Count() > 1)
                    productId = productId.Split(".").LastOrDefault();
                Send("iap" + "_" + status.ToString().ToLower() + "_" + id, param);
                if (DebugMode.IsOn)
                    Debug.Log($"{TAG}iap_{status.ToString().ToLower()} {id} {screen.RegexToId()} {localizedPrice} {isoCurrencyCode} {ToSnakeCase(reason)}");
            }
#endif
        }

        /// <summary>
        /// Trigger khi user nhận được tài nguyên
        /// </summary>
        /// <param name="value">Số lượng tài nguyên nhận được</param>
        /// <param name="currencyName">Tên loại tài nguyên</param>
        /// <param name="currencyType">Loại tài nguyên SortCurrency, Booster</param>
        /// <param name="placement">Optional. Màn hình: home_screen, shop_popup, end_game, in_game. Không truyền thì không gửi</param>
        /// <param name="reason">Optional, gửi thành item_name = "source__action". Ví dụ: video_rewarded__x2_gold, daily_login__claim. Không truyền thì không gửi</param>
        /// <param name="level">Optional. Màn chơi thứ mấy (endless, classic: level của user). 0 thì không gửi</param>
        public static void LogResourceEarn(int value, string currencyName, CurrencyType currencyType,
            string placement = null, string reason = null, int level = 0)
        {
#if USE_FIREBASE
            if (instance == null || AnalyticStatus != FirebaseStatus.Initialized)
            {
                if (instance == null)
                {
                    Debug.LogWarning(TAG + "NULL");
                }
                else
                {
                    Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus);
                }
                return;
            }

            var temp = virtualCurrencyParameters(value, currencyName, currencyType, placement, reason, level);
            Send("resource_earn", temp);
#endif
        }

        /// <summary>
        /// Trigger khi user sử dụng tài nguyên
        /// </summary>
        /// <param name="value">Số lượng tài nguyên đã sử dụng</param>
        /// <param name="currencyName">Tên loại tài nguyên</param>
        /// <param name="currencyType">Loại tài nguyên SortCurrency, Booster</param>
        /// <param name="placement">Optional. Màn hình: home_screen, shop_popup, end_game, in_game. Không truyền thì không gửi</param>
        /// <param name="reason">Optional, gửi thành item_name = "action__reason". Ví dụ: hint__fail_5_times, revive__time_out. Không truyền thì không gửi</param>
        /// <param name="level">Optional. Màn chơi thứ mấy (endless, classic: level của user). 0 thì không gửi</param>
        public static void LogResourceSpend(int value, string currencyName, CurrencyType currencyType,
            string placement = null, string reason = null, int level = 0)
        {
#if USE_FIREBASE
            if (instance == null || AnalyticStatus != FirebaseStatus.Initialized)
            {
                if (instance == null)
                {
                    Debug.LogWarning(TAG + "NULL");
                }
                else
                {
                    Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus);
                }
                return;
            }

            var temp = virtualCurrencyParameters(value, currencyName, currencyType, placement, reason, level);
            Send("resource_spend", temp);
#endif
        }


#if USE_FIREBASE
        // placement, item_name and level are optional: sent only when the game passes them.
        public static Parameter[] virtualCurrencyParameters(int value, string currencyName, CurrencyType currencyType, string placement, string reason, int level)
        {
            var temp = new List<Parameter>
            {
                Param(FirebaseAnalytics.ParameterValue, value),
                Param(FirebaseAnalytics.ParameterVirtualCurrencyName, currencyName.RegexToId()),
                Param("currency_type", StringExtend.RegexToId(currencyType.ToString())),
                Param("session", session),
                Param("login_day", userData.loginDay),
            };
            if (!string.IsNullOrEmpty(placement))
                temp.Add(Param("placement", placement.RegexToId()));
            if (!string.IsNullOrEmpty(reason))
                temp.Add(Param(FirebaseAnalytics.ParameterItemName, reason.RegexToId()));
            if (level > 0)
                temp.Add(Param(FirebaseAnalytics.ParameterLevel, level));
            return temp.ToArray();
        }
#endif

        public static void LogLevelUp(int userLevel = 0)
        {
#if USE_FIREBASE
            if (instance == null || AnalyticStatus != FirebaseStatus.Initialized)
            {
                if (instance == null)
                {
                    Debug.LogWarning(TAG + "NULL");
                }
                else
                {
                    Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus);
                }
                return;
            }

            if (userData == null)
            {
                Debug.LogWarning(TAG + "level_up before the player's data is loaded --> not sent");
                return;
            }

            var temp = new List<Parameter>
            {
                Param(FirebaseAnalytics.ParameterLevel, userLevel),
                Param("session", session ),
                Param("login_day", userData.loginDay )
            };
            Send(FirebaseAnalytics.EventLevelUp, temp.ToArray());
#endif
        }

        /// <summary>
        /// Trigger khi user kết thúc màn chơi
        /// </summary>
        /// <param name="state">Trạng thái của màn chơi</param>
        /// <param name="level">Level mà user chơi là level bao nhiêu</param>
        /// <param name="mode">Mode chơi của level là gì: enum GameMode của game (Base không có GameMode)</param>
        /// <param name="play_type">User chơi level này trong hoàn cảnh nào</param>
        /// <param name="total_play">User chơi level này lần thứ mấy</param>
        /// <param name="total_lose">User đã thua level này mấy lần (trước khi bắt đầu lần chơi này)</param>
        /// <param name="duration_total">Thời gian cho phép chơi ban đầu của level (nếu game play không cho phép tăng thời gian chơi thì chỉ cần tên là total_duration)</param>
        /// <param name="duration_play">Thời gian user chơi level, tính từ lúc trigger level_start đến khi trigger level_end</param>
        /// <param name="item_total">Tổng số item cần xử lý trong level</param>
        /// <param name="item_cleared">Số item mà user đã xử lý được</param>
        /// <param name="player_rank">Hạng của người chơi như số sao 0,1,2,3</param>
        /// <param name="lose_by">Lý do thua (trong trường hợp user thua)</param>
        /// <param name="action_seq">Chuỗi hành động mà user thực hiện trong level - "GD gán alias cho mỗi action là 1, 2, 3, 4, 5,... => Dev log sequence theo thứ tự thực hiện action của user (lưu ý: trong chuỗi không có dầu cách sau dấu phẩy)"</param>
        public static void LogLevel(GameState state, int level, Enum mode, PlayType play_type,
                                        int total_play, int total_lose,
                                        float duration_play = 0, int item_cleared = 0,
                                        float duration_total = 0, int item_total = 0,
                                        int player_rank = 0,
                                        string lose_by = null,
                                        string action_seq = null)
        {
            LogLevel(state, "level_" + level.ToString("#000000"), level, mode, play_type, total_play, total_lose,
                duration_play, item_cleared, duration_total, item_total, player_rank, lose_by, action_seq);
        }

        /// <summary>
        /// Level event for a level with a text id (community level, level made in the Editor): level_name is
        /// <paramref name="levelId"/> as given, level is <paramref name="levelIndex"/> (0 when the level has no number).
        /// </summary>
        public static void LogLevel(GameState state, string levelId, int levelIndex, Enum mode, PlayType play_type,
                                        int total_play, int total_lose,
                                        float duration_play = 0, int item_cleared = 0,
                                        float duration_total = 0, int item_total = 0,
                                        int player_rank = 0,
                                        string lose_by = null,
                                        string action_seq = null)
        {
            if (state == GameState.Win)
                LogAppsFlyerLevelWin(levelIndex);
#if USE_FIREBASE
            var parameter = levelParameter(levelIndex, levelId, mode, play_type, total_play, total_lose, duration_total, item_total);
            if (state != GameState.None)
                parameter = parameter.Append(Param("state", state.RegexToId())).ToArray();

            if (duration_play > 0)
                parameter = parameter.Append(Param("duration_play", Mathf.FloorToInt(duration_play))).ToArray();

            if (duration_total > 0)
                parameter = parameter.Append(Param("duration_remain", Mathf.FloorToInt(duration_total - duration_play))).ToArray();

            if (item_cleared > 0)
                parameter = parameter.Append(Param("item_cleared", item_cleared)).ToArray();

            if (player_rank > 0)
                parameter = parameter.Append(Param("player_rank", player_rank)).ToArray();

            if (!string.IsNullOrEmpty(lose_by))
                parameter = parameter.Append(Param("lose_by", lose_by.RegexToId())).ToArray();

            if (!string.IsNullOrEmpty(action_seq))
                parameter = parameter.Append(Param("action_seq", action_seq)).ToArray();

            if (state == GameState.Play && userData != null && levelIndex > 0)
                userData.currentLevel = levelIndex;

            LogEvent(LevelEventName(state), parameter);
#endif
        }

        /// <summary>
        /// Firebase event name of a level state, as in the event sheet: Play is level_start, Quit is level_exit, the
        /// other states are level_ + the state (level_win, level_lose, level_restart).
        /// </summary>
        public static string LevelEventName(GameState state)
        {
            switch (state)
            {
                case GameState.Play: return "level_start";
                case GameState.Quit: return "level_exit";
                default: return "level_" + state.RegexToId();
            }
        }

        // AppsFlyer level_win_10, level_win_20 … level_win_990 (value = level) for UA campaigns that optimise on progress.
        private static void LogAppsFlyerLevelWin(int level)
        {
#if USE_APPSFLYER
            if (level < 10 || level > 990 || level % 10 != 0)
                return;
            try
            {
                AppsFlyerSDK.AppsFlyer.logEvent("level_win_" + level,
                    new Dictionary<string, string> { { "value", level.ToString() } });
            }
            catch (Exception ex) { Debug.LogException(ex); }
#endif
        }

#if USE_FIREBASE
        /// <param name="level">Level mà user chơi là level bao nhiêu</param>
        /// <param name="levelName">level_name: id của level</param>
        /// <param name="mode">Mode chơi của level là gì: enum GameMode của game (Base không có GameMode)</param>
        /// <param name="play_type">User chơi level này trong hoàn cảnh nào</param>
        /// <param name="play_index">User chơi level này lần thứ mấy</param>
        /// <param name="lose_index">User đã thua level này mấy lần (trước khi bắt đầu lần chơi này)</param>
        /// <param name="duration_total">Tổng số thời gian cho phép hoàn thành level</param>
        /// <param name="item_total">Tổng số item cần xử lý trong level</param>
        protected static Parameter[] levelParameter(long level, string levelName, Enum mode, PlayType play_type,
                                                    long play_index, long lose_index,
                                                    float duration_total, long item_total)
        {
            var parameter = new Parameter[] {
                        Param(FirebaseAnalytics.ParameterLevel, level),
                        Param(FirebaseAnalytics.ParameterLevelName, levelName),
                        Param("mode", mode.RegexToId()),
                        Param("play_type",play_type.RegexToId()),
                        Param("play_index", play_index),
                        Param("lose_index", lose_index)
            };

            if (duration_total > 0)
                parameter = parameter.Append(Param("duration_total", Mathf.FloorToInt(duration_total))).ToArray();
            if (item_total > 0)
                parameter = parameter.Append(Param("item_total", Mathf.FloorToInt(item_total))).ToArray();
            if (userData != null)
                parameter = parameter.Append(Param("login_day", userData.loginDay)).ToArray();
            return parameter;
        }
#endif

        /// <summary>Firebase Analytics limits: name length (event, parameter), text value length, parameters per event.</summary>
        internal const int MaxNameLength = 40;
        internal const int MaxTextValueLength = 100;
        internal const int MaxParameters = 25;

#if USE_FIREBASE
        /// <summary>
        /// The one place Base hands an event to Firebase: the name goes through <see cref="ToFirebaseName"/>. Parameters
        /// are made with <see cref="Param(string, string)"/>, which does the same for their names (FirebaseGateTests
        /// fails when a file of Base calls FirebaseAnalytics.LogEvent or new Parameter anywhere else).
        /// </summary>
        internal static void Send(string eventName, Parameter[] parameters) =>
            FirebaseAnalytics.LogEvent(ToFirebaseName(eventName), parameters);

        /// <summary>A parameter whose name went through <see cref="ToFirebaseName"/>; the value is sent as given.</summary>
        internal static Parameter Param(string name, string value) => new Parameter(ToFirebaseName(name), value ?? "");
        internal static Parameter Param(string name, long value) => new Parameter(ToFirebaseName(name), value);
        internal static Parameter Param(string name, double value) => new Parameter(ToFirebaseName(name), value);

        /// <summary>
        /// Sends the parameters as given plus "session" (do not add it yourself); the name as <see cref="ToFirebaseName"/>.
        /// </summary>
        public static void LogEvent(string eventName, Parameter[] parameters)
        {
            try
            {
                if (!IsReadyToLog(eventName))
                    return;

                var withSession = (parameters ?? new Parameter[0]).Append(Param("session", session)).ToArray();
                Send(eventName, withSession);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
#endif

        /// <summary>Sends the event with the parameters of <see cref="ToParameterValues"/>.</summary>
        public static void LogEvent(string eventName, Dictionary<string, object> dictionary = null)
        {
#if USE_FIREBASE
            try
            {
                if (!IsReadyToLog(eventName))
                    return;

                var parameters = ToParameterValues(dictionary, session).Select(x =>
                {
                    switch (x.Value)
                    {
                        case long l: return Param(x.Key, l);
                        case double d: return Param(x.Key, d);
                        default: return Param(x.Key, (string)x.Value);
                    }
                }).ToArray();
                Send(eventName, parameters);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
#endif
        }

        /// <summary>
        /// Event or parameter name as Base has always sent it (lower case, "_" for space and "-"), any other character
        /// Firebase refuses (not a-z, 0-9, "_") as "_", cut to Firebase's 40 characters with a warning (a "..." ending
        /// made Firebase drop the event).
        /// </summary>
        internal static string ToFirebaseName(string name)
        {
            string id = name.RegexToId(int.MaxValue);
            if (id.Any(c => !IsNameCharacter(c)))
                id = new string(id.Select(c => IsNameCharacter(c) ? c : '_').ToArray());
            if (id.Length <= MaxNameLength)
                return id;
            Debug.LogWarning($"{TAG}name longer than {MaxNameLength} characters, cut: {id}");
            return id.Substring(0, MaxNameLength);
        }

        /// <summary>An enum name in an event or a value: "UserCancelled" is sent as "user_cancelled".</summary>
        internal static string ToSnakeCase(string value) =>
            string.Concat((value ?? "").Select((c, i) => i > 0 && char.IsUpper(c) && char.IsLower(value[i - 1]) ? "_" + c : c.ToString())).ToLowerInvariant();

        private static bool IsNameCharacter(char c) => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';

        /// <summary>
        /// Parameters of a dictionary event: a new list (the caller's dictionary is not changed) with "session" unless
        /// the caller set it, keys as <see cref="ToFirebaseName"/>, bool as 1 / 0, int / long as long, float / double as
        /// double, any other value as its text (up to 100 characters, not changed otherwise), at most 25 parameters.
        /// </summary>
        internal static List<KeyValuePair<string, object>> ToParameterValues(Dictionary<string, object> dictionary, long session)
        {
            var values = new List<KeyValuePair<string, object>>();
            if (dictionary != null)
            {
                foreach (var x in dictionary)
                {
                    if (x.Key != null && x.Value != null)
                        values.Add(new KeyValuePair<string, object>(ToFirebaseName(x.Key), ToParameterValue(x.Value)));
                }
            }

            if (!values.Any(x => x.Key == "session"))
                values.Insert(0, new KeyValuePair<string, object>("session", session));

            if (values.Count > MaxParameters)
            {
                Debug.LogWarning($"{TAG}{values.Count} parameters, Firebase takes {MaxParameters}: "
                    + string.Join(", ", values.Skip(MaxParameters).Select(x => x.Key)) + " not sent");
                values.RemoveRange(MaxParameters, values.Count - MaxParameters);
            }
            return values;
        }

        private static object ToParameterValue(object value)
        {
            switch (value)
            {
                case bool b: return b ? 1L : 0L;
                case int i: return (long)i;
                case long l: return l;
                case float f: return (double)f;
                case double d: return d;
                default:
                    string text = value.ToString();
                    return text.Length > MaxTextValueLength ? text.Substring(0, MaxTextValueLength) : text;
            }
        }

#if USE_FIREBASE
        private static bool IsReadyToLog(string eventName)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                Debug.LogWarning("eventName IsNullOrEmpty");
                return false;
            }

            if (instance == null)
            {
                Debug.LogWarning(TAG + "NULL");
                return false;
            }

            if (AnalyticStatus != FirebaseStatus.Initialized)
            {
                Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus + " " + eventName);
                return false;
            }
            return true;
        }
#endif

        public static void LogException(Exception ex)
        {
#if USE_FIREBASE
            if (instance == null || AnalyticStatus != FirebaseStatus.Initialized)
            {
                if (instance == null)
                {
                    Debug.LogWarning(TAG + "NULL");
                }
                else
                {
                    Debug.LogWarning(TAG + "AnalyticStatus: " + AnalyticStatus);
                }
                return;
            }

            Crashlytics.LogException(ex);
#endif
        }

        #region FirebaseMessage
#if USE_FIREBASE && USE_FIREBASE_MESSAGE
        private static void OnTokenReceived(object sender, TokenReceivedEventArgs token)
        {
            FirebaseToken = token.Token;
#if UNITY_ANDROID && USE_APPSFLYER
            AppsFlyerSDK.AppsFlyer.updateServerUninstallToken(FirebaseToken);
#endif

            Debug.Log(TAG + "On Token Received:" + "\n" + FirebaseToken);
        }


        public static void OnMessageReceived(object sender, MessageReceivedEventArgs e)
        {
            FirebaseMessage = e.Message;

            if (FirebaseMessage != null)
            {
                string logData = "FirebaseMessage: Received a new message";
                var notification = FirebaseMessage?.Notification;
                if (notification != null)
                {
                    logData += "\n" + "Title: " + notification.Title;
                    logData += "\n" + "Body: " + notification.Body;
                    var android = notification.Android;
                    if (android != null)
                        logData += "\n" + "ChannelId: " + android.ChannelId;
                }

                if (FirebaseMessage.From.Length > 0)
                    logData += "\n" + "From: " + e.Message.From;

                if (FirebaseMessage.Link != null)
                    logData += "\n" + "Link: " + e.Message.Link.ToString();

                if (FirebaseMessage.Data != null)
                {
                    logData += "\n" + "Data:";
                    foreach (KeyValuePair<string, string> i in e.Message.Data)
                        logData += "\n" + i.Key + ": " + i.Value;
                }
            }
        }
#endif
        #endregion

        public static bool IsConnected
        {
            get
            {
                switch (Application.internetReachability)
                {
                    case NetworkReachability.ReachableViaLocalAreaNetwork:
                        return true;
                    case NetworkReachability.ReachableViaCarrierDataNetwork:
                        return true;
                    case NetworkReachability.NotReachable:
                    default:
                        return false;
                }
            }
        }

        public static void LogStatus()
        {
            string remoteData = "------------------";
            remoteData += "\n" + "Firebase Status: " + Status;
            remoteData += "\n" + "Analytic Status: " + AnalyticStatus;
            remoteData += "\n" + "Remote Status: " + RemoteStatus;
            remoteData += "\n" + "Message Status: " + MessageStatus;

#if USE_FIREBASE
            remoteData += "\n" + JsonUtility.ToJson(DataManager.GameConfig);
#endif
            Debug.Log(remoteData);
        }
    }

    public enum FirebaseStatus
    {
        UnAvailable,
        Checking,
        Available,
        Initialing,
        Initialized,
        Getting,
        Completed,
        Faulted,
        Canceled,
        TimeOut,
        NoInternet,
        UnknownError,
        Success,
        Fetching,
        Pending
    }
    #endregion
}