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
        [Tooltip("Width / height of the media area: 16:9 = 1.7778, 1.91:1 = 1.91.")]
        [SerializeField] private float mediaAspect = 16f / 9f;
        [Tooltip("Height of the native layout's fixed rows in dp (zen_mrec.xml: 102). Change it with the layout.")]
        [SerializeField] private float chromeDp = 102f;
        [Tooltip("Left + right padding of the native layout in dp (zen_mrec.xml: 6 + 6): the media is that much narrower.")]
        [SerializeField] private float sidePaddingDp = 12f;

        private RectTransform rect;
        private Canvas canvas;
        private DrivenRectTransformTracker tracker;

        private RectTransform Rect => rect != null ? rect : rect = (RectTransform)transform;

        protected override void OnEnable()
        {
            base.OnEnable();
            canvas = GetComponentInParent<Canvas>();
            UpdateHeight();
        }

        protected override void OnDisable()
        {
            tracker.Clear();
            LayoutRebuilder.MarkLayoutForRebuild(Rect);
            base.OnDisable();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            canvas = GetComponentInParent<Canvas>();
            UpdateHeight();
        }

        protected override void OnRectTransformDimensionsChange() => UpdateHeight();

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            mediaAspect = Mathf.Max(0.1f, mediaAspect);
            chromeDp = Mathf.Max(0f, chromeDp);
            sidePaddingDp = Mathf.Max(0f, sidePaddingDp);
            UpdateHeight();
        }
#endif

        /// <summary>Width is left to the layout.</summary>
        public void SetLayoutHorizontal() { }

        /// <summary>Height = width / mediaAspect + chromeDp.</summary>
        public void SetLayoutVertical() => UpdateHeight();

        private void UpdateHeight()
        {
            if (!IsActive())
                return;
            tracker.Clear();
            tracker.Add(this, Rect, DrivenTransformProperties.SizeDeltaY);
            float mediaWidth = Mathf.Max(0f, Rect.rect.width - DpToCanvasUnits(sidePaddingDp));
            float height = mediaWidth / mediaAspect + DpToCanvasUnits(chromeDp);
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        // dp -> pixels with the screen's logical density (Screen.dpi follows it, like Android's dp), then pixels ->
        // canvas units. Device.Screen: the simulated device in the Editor's Device Simulator, not the computer's screen.
        private float DpToCanvasUnits(float dp)
        {
            float deviceDpi = UnityEngine.Device.Screen.dpi;
            float dpi = deviceDpi > 0f ? deviceDpi : 160f;
            float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            return dp * dpi / 160f / Mathf.Max(scale, 0.0001f);
        }
    }
}
