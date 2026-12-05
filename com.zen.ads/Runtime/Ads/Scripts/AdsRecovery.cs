namespace Base.Ads
{
    /// <summary>
    /// What the ads stack does when the device gets its connection back, or when the SDK is still not initialized
    /// (offline start, a consent check slower than the splash). Pure logic, driven by AdsManager every
    /// <see cref="AdsManager.NetworkPollSeconds"/> (tests: Tests/Editor/AdsRecoveryTests).
    /// <para>NetworkBack: the device went from offline to online. InitRetry: online, the SDK still not initialized and
    /// no attempt for <see cref="InitRetrySeconds"/> (covers a UMP / MobileAds init that failed while online).</para>
    /// </summary>
    internal sealed class AdsNetworkWatch
    {
        public enum Action { None, NetworkBack, InitRetry }

        public const float DefaultInitRetrySeconds = 20f;
        /// <summary>
        /// A connection back within this time of the last action waits for it: a flapping network (polled every
        /// second) ran a recovery on every return, and each one gave every placement its retry budget back.
        /// </summary>
        public const float MinNetworkBackSeconds = 10f;

        public float InitRetrySeconds { get; }

        private bool wasOnline;
        private bool networkBackPending;
        private float lastAttempt = float.NegativeInfinity;

        public AdsNetworkWatch(bool online, float initRetrySeconds = DefaultInitRetrySeconds)
        {
            wasOnline = online;
            InitRetrySeconds = initRetrySeconds;
        }

        /// <summary>Remembers the connection without acting (the splash runs its own consent and init).</summary>
        public void Observe(bool online) => wasOnline = online;

        /// <summary>One poll: the action to run now, if any.</summary>
        public Action Tick(bool online, float now, bool needsInit)
        {
            var action = Action.None;
            if (online && !wasOnline)
                networkBackPending = true;
            if (online && networkBackPending && now - lastAttempt >= MinNetworkBackSeconds)
            {
                networkBackPending = false;
                action = Action.NetworkBack;
            }
            else if (online && needsInit && now - lastAttempt >= InitRetrySeconds)
                action = Action.InitRetry;

            if (action != Action.None)
                lastAttempt = now;   // a NetworkBack starts the init too: no InitRetry right behind it
            wasOnline = online;
            return action;
        }
    }

    /// <summary>Rules shared by the inline ads (banner, MREC) when something should make them load again.</summary>
    internal static class AdsRecovery
    {
        /// <summary>
        /// An inline ad in this state holds no ad and no request in flight: a reload trigger (game state change, network
        /// back, SDK ready, plugin ad ready) may load it. LoadTimeOut and Exception (a load tried before the SDK was
        /// initialized) used to be left out, so such a banner stayed empty until the app was restarted.
        /// </summary>
        public static bool IsEmptyInlineState(AdState state) =>
            state == AdState.None || state == AdState.LoadNotAvailable || state == AdState.LoadTimeOut
            || state == AdState.Exception || state == AdState.ShowFailed || state == AdState.ShowNotAvailable;

        /// <summary>
        /// Native load answers that are not a network or fill failure: the plugin drops a video ad a placement cannot
        /// show (built-in banner layout) and refills its pool, then reports ad_ready. Counting them as failures spent
        /// the whole retry budget in seconds.
        /// </summary>
        public static bool IsRetryNeutralError(string message) =>
            !string.IsNullOrEmpty(message) && (message.Contains("video_blocked") || message.Contains("VideoMode Block"));
    }
}
