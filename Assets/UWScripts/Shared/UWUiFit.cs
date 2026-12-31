using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// How the classic 320x200 screen is fitted into the window: as large as it fits WHOLE. A wide window keeps the height
    /// and gets bars left and right, a narrow one (or a monitor turned upright) keeps the width and gets bars at the top
    /// and the bottom, so a window narrower than the frame never cuts its right part off.
    ///
    /// The frame's width in canvas units follows the pixel proportion (UWGameUI.
    /// HorizontalPixelFactor: 320 with square pixels, 266.7 at 4:3), so the switch between the two
    /// ways of fitting lies exactly where the squeezed frame fills the window.
    ///
    /// The canvases do it through UWFitCanvas; the few places that turn canvas units into screen
    /// pixels themselves (UWGameUI, the compass) take Scale and BottomMarginPixels from here.
    /// </summary>
    public static class UWUiFit
    {
        public const float FrameHeight = UWDataImport.UWData.UWClassicLayout.Screen.Height;

        public const float FrameWidthUnits = UWDataImport.UWData.UWClassicLayout.Screen.Width;

        /// <summary>The frame's width in canvas units at the current pixel proportion.</summary>
        public static float FrameWidth => (FrameWidthUnits + UWClassicWide.Extra) * UWClassicScreen.HorizontalPixelFactor;

        /// <summary>The window is narrower than the frame: fit to the width, bars top and bottom.
        /// </summary>
        public static bool IsNarrow => Screen.height > 0 && Screen.width < Screen.height * (FrameWidth / FrameHeight);

        /// <summary>
        /// A SCREEN POINT IN A FRAME'S OWN PIXELS: the column from the frame's left edge and the row from its top, fractions
        /// kept, by its rectangle (any pivot) - used by the first game's conversation (the trade slots) and the second
        /// game's character creation (its answers). False when the point does not reach the frame's plane. The second
        /// game's conversation keeps its own (the trade slots from the middle of the original's 320 columns, also in the
        /// widened frame).
        /// </summary>
        public static bool TryGetFramePoint(RectTransform frame, Vector2 screen, out float column, out float row)
        {
            column = 0f;
            row = 0f;

            if (frame == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, screen, null, out Vector2 local))
                return false;

            Rect rect = frame.rect;

            column = local.x - rect.xMin;
            row = rect.yMax - local.y;

            return true;
        }

        /// <summary>Screen pixels per canvas unit.</summary>
        public static float Scale
        {
            get
            {
                if (Screen.height <= 0)
                    return 1f;

                return IsNarrow ? Screen.width / FrameWidth : Screen.height / FrameHeight;
            }
        }

        /// <summary>The canvas' size in its units, straight from the window - the same as the
        /// scaled canvas rect, but valid in this frame already.</summary>
        public static float CanvasWidth => Screen.width / Scale;

        public static float CanvasHeight => Screen.height / Scale;

        /// <summary>The height of the bar under (and over) the frame, in screen pixels; zero
        /// unless the window is narrow.</summary>
        public static float BottomMarginPixels => Mathf.Max(0f, (Screen.height - (FrameHeight * Scale)) / 2f);

        /// <summary>Sets a classic canvas' scaler to the fitting above - both ways of the
        /// ScaleWithScreenSize mode give exactly Scale: the height against 200, or the width
        /// against the frame's width.</summary>
        public static void Apply(CanvasScaler scaler)
        {
            if (scaler == null)
                return;

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(FrameWidth, FrameHeight);
            scaler.matchWidthOrHeight = IsNarrow ? 0f : 1f;
        }
    }
}
