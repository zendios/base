using UnityEngine;

namespace Base
{
    /// <summary>
    /// Physical sizes on the running screen: millimetres, dp and canvas units. Uses UnityEngine.Device so the editor's
    /// Device Simulator reports the simulated phone. 48 dp (Android) ≈ 44 pt (iOS) ≈ 7.6 mm is the minimum touch target.
    /// </summary>
    public static class ScreenMetrics
    {
        public const float MinTouchDp = 48f;

        /// <summary>
        /// Physical screen DPI (millimetres); 160 (Android mdpi baseline) when the platform reports none.
        /// Android: DisplayMetrics.xdpi / ydpi of the current display. Screen.dpi follows the display size setting
        /// (Settings > Display > Screen zoom: 360 instead of 420 on a Galaxy Z Fold set to "smaller"), so millimetres
        /// computed from it were ~15% off and ScreenUtils' tablet cap shrank the UI of phones and foldables. Re-read when
        /// the screen size changes (fold / unfold switches displays).
        /// </summary>
        public static float Dpi
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                var size = new Vector2Int(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height);
                if (size != cachedFor)
                {
                    cachedFor = size;
                    cachedDpi = ReadAndroidPhysicalDpi();
                }
                if (cachedDpi > 0)
                    return cachedDpi;
#endif
                return DensityDpi;
            }
        }

        /// <summary>
        /// Logical density DPI (Screen.dpi, follows the display size setting); 160 when the platform reports none.
        /// dp are logical: 1 dp = DensityDpi / 160 px, as Android lays out its own views.
        /// </summary>
        public static float DensityDpi => UnityEngine.Device.Screen.dpi > 0 ? UnityEngine.Device.Screen.dpi : 160f;

        public static bool IsPortrait => UnityEngine.Device.Screen.height >= UnityEngine.Device.Screen.width;

        public static float PixelsPerMm => Dpi / 25.4f;
        public static float MmToPixels(float mm) => mm * PixelsPerMm;
        public static float PixelsToMm(float px) => px / PixelsPerMm;
        public static float DpToPixels(float dp) => dp * DensityDpi / 160f;

        public static float ShortSideMm => PixelsToMm(Mathf.Min(UnityEngine.Device.Screen.width, UnityEngine.Device.Screen.height));

        /// <summary>Canvas units for a physical size on this canvas (scaleFactor = screen pixels per unit).</summary>
        public static float MmToUnits(float mm, Canvas canvas) => MmToPixels(mm) / Scale(canvas);
        public static float DpToUnits(float dp, Canvas canvas) => DpToPixels(dp) / Scale(canvas);
        public static float UnitsToMm(float units, Canvas canvas) => PixelsToMm(units * Scale(canvas));

        private static float Scale(Canvas canvas) => canvas != null && canvas.rootCanvas.scaleFactor > 0 ? canvas.rootCanvas.scaleFactor : 1f;

        /// <summary>Average of xdpi / ydpi; 0 (use the density DPI) when either is missing or implausible.</summary>
        internal static float PhysicalDpi(float xdpi, float ydpi) =>
            xdpi >= MinPlausibleDpi && ydpi >= MinPlausibleDpi && xdpi <= MaxPlausibleDpi && ydpi <= MaxPlausibleDpi
                ? (xdpi + ydpi) * 0.5f : 0f;

        // Some devices (emulators, a few TV boxes) report 0 or placeholder xdpi / ydpi.
        private const float MinPlausibleDpi = 60f, MaxPlausibleDpi = 1000f;

#if UNITY_ANDROID && !UNITY_EDITOR
        private static Vector2Int cachedFor = new Vector2Int(-1, -1);
        private static float cachedDpi;

        private static float ReadAndroidPhysicalDpi()
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var resources = activity.Call<AndroidJavaObject>("getResources");
                using var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics");
                return PhysicalDpi(metrics.Get<float>("xdpi"), metrics.Get<float>("ydpi"));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[ScreenMetrics] physical DPI not available: " + e.Message);
                return 0f;
            }
        }
#endif
    }
}
