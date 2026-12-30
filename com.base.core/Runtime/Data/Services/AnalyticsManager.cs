#if USE_FIREBASE
using Firebase.Analytics;
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Base
{
    /// <summary>
    /// Analytics events of Base and the game, sent to Firebase Analytics (FirebaseManager). Without Firebase they do
    /// nothing, so a game without it still compiles and runs.
    /// </summary>
    public static class AnalyticsManager
    {
        /// <summary>True when events are recorded now (Firebase Analytics initialized).</summary>
        public static bool IsReady => FirebaseManager.AnalyticStatus == FirebaseStatus.Initialized;

        public static void LogEvent(string eventName, Dictionary<string, object> parameters = null) =>
            FirebaseManager.LogEvent(eventName, parameters);

        /// <summary>
        /// Sends the event with its values as given, no "session" added, no readiness check (revenue events). Names go
        /// through the Firebase gate (FirebaseManager.Send / Param): lower case, a-z 0-9 "_". Values: string, int / long,
        /// float / double.
        /// </summary>
        public static void LogEventExact(string eventName, Dictionary<string, object> parameters)
        {
#if USE_FIREBASE
            try
            {
                var list = (parameters ?? new Dictionary<string, object>()).Where(x => x.Key != null && x.Value != null).Select(x =>
                {
                    switch (x.Value)
                    {
                        case string s: return FirebaseManager.Param(x.Key, s);
                        case int i: return FirebaseManager.Param(x.Key, i);
                        case long l: return FirebaseManager.Param(x.Key, l);
                        case float f: return FirebaseManager.Param(x.Key, f);
                        case double d: return FirebaseManager.Param(x.Key, d);
                        default: return FirebaseManager.Param(x.Key, x.Value.ToString());
                    }
                }).ToArray();
                FirebaseManager.Send(eventName, list);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
#endif
        }

        public static void SetUser(string property, object value) => FirebaseManager.SetUser(property, value);

        /// <summary>Event iap_&lt;status&gt;; reason (why a purchase failed or was cancelled) is sent only when given.</summary>
        public static void LogIAP(string screen, string productId, IAPStatus status, string localizedPrice, string isoCurrencyCode, string reason = null) =>
            FirebaseManager.LogIAP(screen, productId, status, localizedPrice, isoCurrencyCode, reason);

        /// <summary>
        /// A paid purchase that was granted: AppsFlyer af_purchase (af_revenue = the store's price in af_currency,
        /// af_content_id, af_quantity, af_order_id). Called by IAPManager; does nothing without AppsFlyer.
        /// </summary>
        public static void LogPurchase(string productId, decimal price, string isoCurrencyCode, string transactionId)
        {
#if USE_APPSFLYER
            try
            {
                string revenue = price.ToString(System.Globalization.CultureInfo.InvariantCulture);
                AppsFlyerSDK.AppsFlyer.logEvent(AFInAppEvents.PURCHASE, new Dictionary<string, string>
                {
                    { AFInAppEvents.REVENUE, revenue },
                    { AFInAppEvents.CURRENCY, isoCurrencyCode ?? "" },
                    { AFInAppEvents.CONTENT_ID, productId ?? "" },
                    { AFInAppEvents.QUANTITY, "1" },
                    { AFInAppEvents.ORDER_ID, transactionId ?? "" },
                });
                if (DebugMode.IsOn)
                    Debug.Log($"AppsFlyer af_purchase {productId} {revenue} {isoCurrencyCode} {transactionId}");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
#endif
        }

        /// <summary>resource_earn. placement, reason (sent as item_name) and level are optional: sent only when given.</summary>
        public static void LogResourceEarn(int value, string currencyName, CurrencyType currencyType,
            string placement = null, string reason = null, int level = 0) =>
            FirebaseManager.LogResourceEarn(value, currencyName, currencyType, placement, reason, level);

        /// <summary>resource_spend, value positive. placement, reason (sent as item_name) and level are optional.</summary>
        public static void LogResourceSpend(int value, string currencyName, CurrencyType currencyType,
            string placement = null, string reason = null, int level = 0) =>
            FirebaseManager.LogResourceSpend(value, currencyName, currencyType, placement, reason, level);
    }
}
