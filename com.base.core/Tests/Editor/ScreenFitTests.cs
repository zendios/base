using Base;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ScreenUtils tablet cap and ScreenMetrics DPI (com.base.core 1.5.2): the cap measures a canvas unit with the scaler's
/// own match mode, and millimetres come from the physical DPI. Device check: README "Screens" (Galaxy Z Fold folded /
/// unfolded, display size "smaller").
/// </summary>
public class ScreenFitTests
{
    // ---------------------------------------------------------------- ScaleFor = CanvasScaler's own formula

    [TestCase(1.2f, 1.9f)]
    [TestCase(2.0f, 0.5f)]
    [TestCase(1f, 1f)]
    public void ScaleFor_ExpandIsTheSmallerAxis_ShrinkTheLarger(float sx, float sy)
    {
        Assert.AreEqual(Mathf.Min(sx, sy), ScreenUtils.ScaleFor(CanvasScaler.ScreenMatchMode.Expand, 0f, sx, sy), 1e-5f);
        Assert.AreEqual(Mathf.Max(sx, sy), ScreenUtils.ScaleFor(CanvasScaler.ScreenMatchMode.Shrink, 0f, sx, sy), 1e-5f);
    }

    [Test]
    public void ScaleFor_Match_IsTheLogLerpOfBothAxes()
    {
        Assert.AreEqual(1.2f, ScreenUtils.ScaleFor(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0f, 1.2f, 1.9f), 1e-5f);
        Assert.AreEqual(1.9f, ScreenUtils.ScaleFor(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 1f, 1.2f, 1.9f), 1e-5f);
        Assert.AreEqual(Mathf.Sqrt(1.2f * 1.9f), ScreenUtils.ScaleFor(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0.5f, 1.2f, 1.9f), 1e-4f);
    }

    // ---------------------------------------------------------------- ReferenceFor: the cap in every match mode

    private GameObject go;

    [TearDown]
    public void TearDown()
    {
        if (go != null)
            Object.DestroyImmediate(go);
    }

    private ScreenUtils MakeCanvas(CanvasScaler.ScreenMatchMode mode, float match = 0f)
    {
        go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.screenMatchMode = mode;
        scaler.matchWidthOrHeight = match;
        var fit = go.AddComponent<ScreenUtils>();
        fit.landscapeReference = new Vector2(1920, 960);
        fit.portraitReference = new Vector2(960, 1920);
        return fit;
    }

    /// <summary>Millimetres of one canvas unit with this reference, measured as the scaler draws it.</summary>
    private static float MmPerUnit(CanvasScaler.ScreenMatchMode mode, float match, Vector2 reference, int w, int h, float dpi) =>
        ScreenUtils.ScaleFor(mode, match, w / reference.x, h / reference.y) / (dpi / 25.4f);

    private static float CapMm(float maxScale) => ScreenUtils.ReferencePhoneShortSideMm / 960f * maxScale;

    // Unfolded Galaxy Z Fold class screen, landscape: 2176 x 1812 px, ~374 physical dpi.
    private const int FoldW = 2176, FoldH = 1812;
    private const float FoldDpi = 374f;

    [Test]
    public void ShrinkCanvas_UnfoldedFold_IsCappedAtTabletMaxScale()
    {
        // Measured as Expand, this unit is 0.077 mm (below the 0.088 mm cap) and the UI was left at 0.128 mm, 1.9x
        // the reference phone. Measured as Shrink, as the scaler draws it, the cap applies.
        var fit = MakeCanvas(CanvasScaler.ScreenMatchMode.Shrink);
        Vector2 reference = fit.ReferenceFor(false, FoldW, FoldH, FoldDpi, 1.3f, true);
        Assert.Greater(reference.x, 1920f);
        Assert.AreEqual(CapMm(1.3f), MmPerUnit(CanvasScaler.ScreenMatchMode.Shrink, 0f, reference, FoldW, FoldH, FoldDpi), 1e-4f);
    }

    [TestCase(CanvasScaler.ScreenMatchMode.Expand, 0f)]
    [TestCase(CanvasScaler.ScreenMatchMode.Shrink, 0f)]
    [TestCase(CanvasScaler.ScreenMatchMode.MatchWidthOrHeight, 0.5f)]
    public void Tablet_EveryMode_NeverPastTheCap(CanvasScaler.ScreenMatchMode mode, float match)
    {
        var fit = MakeCanvas(mode, match);
        const int w = 2560, h = 1600;   // 10" tablet, ~300 dpi
        Vector2 reference = fit.ReferenceFor(false, w, h, 300f, 1.3f, true);
        Assert.LessOrEqual(MmPerUnit(mode, match, reference, w, h, 300f), CapMm(1.3f) + 1e-4f);
    }

    [TestCase(CanvasScaler.ScreenMatchMode.Expand)]
    [TestCase(CanvasScaler.ScreenMatchMode.Shrink)]
    public void Phone_ReferenceUnchanged(CanvasScaler.ScreenMatchMode mode)
    {
        var fit = MakeCanvas(mode);
        // 20:9 phone, 2400 x 1080 px, ~400 dpi: a unit is below the cap.
        Assert.AreEqual(new Vector2(1920, 960), fit.ReferenceFor(false, 2400, 1080, 400f, 1.3f, true));
    }

    [Test]
    public void NoCap_WhenDisabledOrNotMobile()
    {
        var fit = MakeCanvas(CanvasScaler.ScreenMatchMode.Shrink);
        Assert.AreEqual(new Vector2(1920, 960), fit.ReferenceFor(false, FoldW, FoldH, FoldDpi, 0f, true));
        Assert.AreEqual(new Vector2(1920, 960), fit.ReferenceFor(false, FoldW, FoldH, FoldDpi, 1.3f, false));
    }

    [Test]
    public void DensityDpiBelowPhysical_MadeTheCapBite_PhysicalDoesNot()
    {
        // Display size "smaller": Screen.dpi 360 on a ~420 dpi phone screen (2160 x 1000 px, ~131 x 61 mm). With 360
        // a unit looked 17% bigger (0.073 mm) and crossed the 1.0 cap (0.068 mm); with the physical DPI (0.063 mm) it
        // stays a phone.
        var fit = MakeCanvas(CanvasScaler.ScreenMatchMode.Expand);
        const int w = 2160, h = 1000;
        Assert.AreEqual(new Vector2(1920, 960), fit.ReferenceFor(false, w, h, 420f, 1.0f, true));
        Assert.Greater(fit.ReferenceFor(false, w, h, 360f, 1.0f, true).x, 1920f);
    }

    // ---------------------------------------------------------------- ScreenMetrics.PhysicalDpi

    [TestCase(420f, 418f, 419f)]
    [TestCase(374.5f, 373.5f, 374f)]
    public void PhysicalDpi_AveragesBothAxes(float x, float y, float expected)
    {
        Assert.AreEqual(expected, ScreenMetrics.PhysicalDpi(x, y), 1e-4f);
    }

    [TestCase(0f, 420f)]
    [TestCase(420f, 0f)]
    [TestCase(1f, 1f)]          // placeholder values (emulators)
    [TestCase(5000f, 5000f)]
    public void PhysicalDpi_Implausible_FallsBackToDensity(float x, float y)
    {
        Assert.AreEqual(0f, ScreenMetrics.PhysicalDpi(x, y));
    }

    [Test]
    public void Dp_UseTheDensityDpi()
    {
        // Editor: Dpi falls back to the density DPI, and dp always follow it (Android lays out dp with densityDpi).
        Assert.AreEqual(ScreenMetrics.DensityDpi, ScreenMetrics.Dpi);
        Assert.AreEqual(48f * ScreenMetrics.DensityDpi / 160f, ScreenMetrics.DpToPixels(48f), 1e-4f);
    }
}
