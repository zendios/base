using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Base.Ads
{
    /// <summary>
    /// Sizes a native ad slot (MREC) so its media area keeps an aspect ratio on every screen:
    /// height = (width - side padding) / mediaAspect + the native layout's fixed rows (header, CTA, spacing) in dp.
    /// An AspectRatioFitter cannot do "ratio + fixed band": on the whole slot it squeezes the media.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class AdZativeSlotFitter : UIBehaviour, ILayoutSelfController
    {
        /// <summary>Which side of the slot is given, as in AspectRatioFitter. The media keeps mediaAspect in all of them.</summary>
        public enum FitMode
        {
            /// <summary>The layout sets the width, the fitter the height.</summary>
            WidthControlsHeight = 0,
            /// <summary>The layout sets the height, the fitter the width.</summary>
            HeightControlsWidth = 1,
            /// <summary>The largest slot that fits in the parent, centered.</summary>
            FitInParent = 2,
            /// <summary>The smallest slot that covers the parent, centered.</summary>
            EnvelopeParent = 3,
        }

        [Tooltip("Which side is given: the width (default), the height, or the parent's rect (fit inside / cover).")]
        [SerializeField] private FitMode fitMode = FitMode.WidthControlsHeight;
        [Tooltip("Width / height of the media area: 16:9 = 1.7778, 1.91:1 = 1.91.")]
        [SerializeField] private float mediaAspect = 16f / 9f;
        [Tooltip("Height of the native layout's fixed rows in dp (zen_mrec.xml: 102). Change it with the layout.")]
        [SerializeField] private float chromeDp = 102f;
        [Tooltip("Left + right padding of the native layout in dp (zen_mrec.xml: 6 + 6): the media is that much narrower.")]
        [SerializeField] private float sidePaddingDp = 12f;

        private RectTransform rect;
        private Canvas canvas;
        private DrivenRectTransformTracker tracker;
        private float sizedUnitsPerDp;

        private RectTransform Rect => rect != null ? rect : rect = (RectTransform)transform;

        /// <summary>
        /// Slot size in the units of width / height / parent. chrome and side: the fixed rows and the side padding in
        /// those units. The media is (width - side) x (height - chrome) and keeps aspect.
        /// </summary>
        internal static Vector2 Size(FitMode mode, float width, float height, Vector2 parent, float aspect, float chrome, float side)
        {
            switch (mode)
            {
                case FitMode.HeightControlsWidth:
                    return new Vector2(WidthFor(height, aspect, chrome, side), height);
                case FitMode.FitInParent:
                    width = Mathf.Min(parent.x, WidthFor(parent.y, aspect, chrome, side));
                    break;
                case FitMode.EnvelopeParent:
                    width = Mathf.Max(parent.x, WidthFor(parent.y, aspect, chrome, side));
                    break;
                default:
                    break;
            }
            return new Vector2(width, Mathf.Max(0f, width - side) / aspect + chrome);
        }

        private static float WidthFor(float height, float aspect, float chrome, float side) => Mathf.Max(0f, height - chrome) * aspect + side;

        protected override void OnEnable()
        {
            base.OnEnable();
            canvas = GetComponentInParent<Canvas>();
            UpdateSize();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update += Update;   // edit mode calls Update only when the scene changes
#endif
        }

        protected override void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= Update;
#endif
            tracker.Clear();
            LayoutRebuilder.MarkLayoutForRebuild(Rect);
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            canvas = GetComponentInParent<Canvas>();
            UpdateSize();
        }

        protected override void OnRectTransformDimensionsChange() => UpdateSize();

        // The density or the canvas scale changed with the slot's own rect unchanged (a foldable switching screens, the
        // Device Simulator opened or closed): nothing else calls the fitter then
        private void Update()
        {
            if (UnitsPerDp != sizedUnitsPerDp)
                UpdateSize();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            mediaAspect = Mathf.Max(0.1f, mediaAspect);
            chromeDp = Mathf.Max(0f, chromeDp);
            sidePaddingDp = Mathf.Max(0f, sidePaddingDp);
            UpdateSize();
        }

#endif

        /// <summary>Width from the height (HeightControlsWidth) or from the parent; otherwise left to the layout.</summary>
        public void SetLayoutHorizontal() => UpdateSize();

        /// <summary>Height = (width - side padding) / mediaAspect + chromeDp.</summary>
        public void SetLayoutVertical() => UpdateSize();

        private void UpdateSize()
        {
            if (!IsActive())
                return;
            tracker.Clear();
            sizedUnitsPerDp = UnitsPerDp;
            Vector2 parent = Rect.parent is RectTransform parentRect ? parentRect.rect.size : Vector2.zero;
            Vector2 size = Size(fitMode, Rect.rect.width, Rect.rect.height, parent, mediaAspect, DpToCanvasUnits(chromeDp), DpToCanvasUnits(sidePaddingDp));
            switch (fitMode)
            {
                case FitMode.WidthControlsHeight:
                    tracker.Add(this, Rect, DrivenTransformProperties.SizeDeltaY);
                    Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, size.y);
                    break;
                case FitMode.HeightControlsWidth:
                    tracker.Add(this, Rect, DrivenTransformProperties.SizeDeltaX);
                    Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, size.x);
                    break;
                default:
                    tracker.Add(this, Rect, DrivenTransformProperties.Anchors | DrivenTransformProperties.AnchoredPosition | DrivenTransformProperties.SizeDelta);
                    Rect.anchorMin = Rect.anchorMax = new Vector2(0.5f, 0.5f);
                    Rect.anchoredPosition = (Rect.pivot - new Vector2(0.5f, 0.5f)) * size;
                    Rect.sizeDelta = size;
                    break;
            }
        }

        // dp -> pixels with the screen's logical density (Screen.dpi follows it, like Android's dp), then pixels ->
        // canvas units. Device.Screen: the simulated device in the Editor's Device Simulator, not the computer's screen.
        private float UnitsPerDp
        {
            get
            {
                float dpi = UnityEngine.Device.Screen.dpi;
                float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
                return (dpi > 0f ? dpi : 160f) / 160f / Mathf.Max(scale, 0.0001f);
            }
        }

        private float DpToCanvasUnits(float dp) => dp * UnitsPerDp;
    }
}
