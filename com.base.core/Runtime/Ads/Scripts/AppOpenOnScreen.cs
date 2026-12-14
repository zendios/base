using System;
using System.Collections.Generic;

namespace Base.Ads
{
    /// <summary>
    /// App open ads actually on screen (from Show to Close / ShowFailed / destroyed), over every app open placement.
    /// Banners and MRECs hide while one is on screen. Following the load cycle instead hid the banner while an app open
    /// only loaded (it blinked on every background load), and showed it again over an AdZative app open on screen when
    /// the AdMob one answered no fill (V02D, Pixel 5, Base 1.8.0). Tests: com.base.core Tests/Editor/AppOpenOnScreenTests.
    /// </summary>
    public static class AppOpenOnScreen
    {
        private static readonly HashSet<object> showing = new HashSet<object>();

        /// <summary>True while at least one app open ad is on screen.</summary>
        public static bool IsShowing => showing.Count > 0;

        /// <summary>Raised with true when the first app open comes on screen, with false when the last one leaves.</summary>
        public static event Action<bool> OnChanged;

        /// <summary>The app open <paramref name="ad"/> came on screen (a second call for the same ad changes nothing).</summary>
        internal static void Begin(object ad)
        {
            if (showing.Add(ad) && showing.Count == 1)
                OnChanged?.Invoke(true);
        }

        /// <summary>The app open <paramref name="ad"/> left the screen, or never came on it (nothing happens then).</summary>
        internal static void End(object ad)
        {
            if (showing.Remove(ad) && showing.Count == 0)
                OnChanged?.Invoke(false);
        }

        /// <summary>No app open on screen, no listener (Play without domain reload; tests).</summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            showing.Clear();
            OnChanged = null;
        }
    }
}
