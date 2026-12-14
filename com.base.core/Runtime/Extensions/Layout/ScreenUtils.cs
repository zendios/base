using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fits a ScaleWithScreenSize canvas to any phone, tablet or foldable, portrait or landscape:
///  - Expand: the whole design area (reference resolution) is always visible; the extra space of a longer or wider
///    screen goes to the free axis, where edge-anchored UI spreads out (no more cut top / bottom on 20:9 phones).
///  - One reference resolution per orientation, switched when the device rotates (OnOrientationChanged).
///  - Tablet cap: on big screens a canvas unit may be at most tabletMaxScale times its size on a reference phone,
///    so buttons do not grow to 2-3 cm (needs a real DPI: device or Device Simulator). Measured with the scaler's own
///    match mode (Expand, Shrink, Match) and the physical DPI (ScreenMetrics.Dpi).
/// Runs in play mode only.
/// </summary>
[ExecuteInEditMode]
[RequireComponent(typeof(CanvasScaler))]
public class ScreenUtils : MonoBehaviour
{
    /// <summary>Short side of the reference phone for the tablet cap (6.1" class phone, ~65 mm).</summary>
    public const float ReferencePhoneShortSideMm = 65f;

    [SerializeField] private CanvasScaler canvasScaler;

    [Header("Design size per orientation")]
    [Tooltip("Reference resolution used while the screen is wider than tall.")]
    public Vector2 landscapeReference = new Vector2(1920, 960);
    [Tooltip("Reference resolution used while the screen is taller than wide.")]
    public Vector2 portraitReference = new Vector2(960, 1920);

    [Header("Tablets")]
    [Tooltip("Largest physical size of a canvas unit, relative to a ~65 mm wide phone. 1.3 = UI at most 30% bigger than on that phone. 0 = no cap.")]
    [Min(0)] public float tabletMaxScale = 1.0f;

    /// <summary>Raised with true for portrait when the screen orientation changes (and once at start).</summary>
    public static event Action<bool> OnOrientationChanged;

    /// <summary>Orientation of the last applied screen.</summary>
    public static bool IsPortrait { get; private set; }

    private Vector2Int lastScreen;

    private void Reset() => canvasScaler = GetComponent<CanvasScaler>();

    private void Awake()
    {
        if (canvasScaler == null)
            canvasScaler = GetComponent<CanvasScaler>();
        Apply();
    }

    private void Update()
    {
        if (Screen.width != lastScreen.x || Screen.height != lastScreen.y)
            Apply();
    }

    private void Apply()
    {
        lastScreen = new Vector2Int(Screen.width, Screen.height);
        if (canvasScaler == null || Screen.width <= 0 || Screen.height <= 0)
            return;

        bool portrait = Screen.height >= Screen.width;
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = ReferenceFor(portrait, Screen.width, Screen.height, Base.ScreenMetrics.Dpi, tabletMaxScale,
            UnityEngine.Device.Application.isMobilePlatform);

        if (portrait != IsPortrait || !orientationSent)
        {
            IsPortrait = portrait;
            orientationSent = true;
            OnOrientationChanged?.Invoke(portrait);
        }

        AssignUICamera();
    }

    private void OnValidate() => AssignUICamera();

    /// <summary>Canvas without a camera: the scene's UI_Camera, else Camera.main.</summary>
    private void AssignUICamera()
    {
        var canvas = GetComponent<Canvas>();
        // No renderMode check: a Screen Space - Camera canvas without a camera reports ScreenSpaceOverlay. A camera on a
        // real Overlay canvas is ignored. A prefab asset cannot reference a scene camera.
        if (canvas == null || canvas.worldCamera != null || !gameObject.scene.IsValid())
            return;
        var uiCamera = GameObject.Find(UICameraName);
        canvas.worldCamera = uiCamera != null && uiCamera.TryGetComponent(out Camera camera) ? camera : Camera.main;
    }

    private const string UICameraName = "UI_Camera";

    private static bool orientationSent;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        orientationSent = false;
        OnOrientationChanged = null;
    }

    /// <summary>
    /// Reference resolution for a screen. With Expand the canvas shows at least
    /// this size; on a tablet it is enlarged so a unit stays below tabletMaxScale × its size on the reference phone.
    /// </summary>
    public Vector2 ReferenceFor(bool portrait, int width, int height, float dpi, float maxScale, bool capTablets)
    {
        Vector2 reference = portrait ? portraitReference : landscapeReference;
        if (!capTablets || maxScale <= 0 || dpi <= 0)
            return reference;

        // screen px per unit with the scaler's own match mode. Assuming Expand (the smaller axis scale) under-measured a
        // Shrink or Match canvas on a screen of another aspect, so its UI grew past tabletMaxScale (V02D GUIPortrait,
        // Shrink, on an unfolded Galaxy Z Fold). Enlarging the reference by `ratio` below divides the scale by `ratio`
        // in every mode, so the cap holds whatever the mode.
        float scale = canvasScaler != null
            ? ScaleFor(canvasScaler.screenMatchMode, canvasScaler.matchWidthOrHeight, width / reference.x, height / reference.y)
            : Mathf.Min(width / reference.x, height / reference.y);
        float mmPerUnit = scale / (dpi / 25.4f);
        float phoneMmPerUnit = ReferencePhoneShortSideMm / Mathf.Min(reference.x, reference.y);
        float ratio = mmPerUnit / (phoneMmPerUnit * maxScale);
        return ratio > 1f ? reference * ratio : reference;
    }

    /// <summary>Screen pixels per canvas unit, as CanvasScaler computes it for ScaleWithScreenSize.</summary>
    internal static float ScaleFor(CanvasScaler.ScreenMatchMode mode, float matchWidthOrHeight, float scaleX, float scaleY)
    {
        switch (mode)
        {
            case CanvasScaler.ScreenMatchMode.Shrink:
                return Mathf.Max(scaleX, scaleY);
            case CanvasScaler.ScreenMatchMode.MatchWidthOrHeight:
                return Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(scaleX, 2f), Mathf.Log(scaleY, 2f), matchWidthOrHeight));
            default:   // Expand
                return Mathf.Min(scaleX, scaleY);
        }
    }
}
