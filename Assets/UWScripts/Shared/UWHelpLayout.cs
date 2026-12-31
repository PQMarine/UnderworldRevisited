using UnderworldRevisited.Setup;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Where the help window goes and what it does to the picture:
    /// while the help is open the classic 320x200 frame is shown at 4:3 and SLIDES TO THE LEFT, and
    /// the help takes the freed width on the right, at most MaxWidthPerHeight of the screen height
    /// wide; on a very wide screen frame and help stand together as one centred block. A screen
    /// without room beside the 4:3 frame (a real 4:3 or 5:4 one) gets the help laid OVER the right
    /// part of the picture instead.
    ///
    /// Everything here is in the canvas units of the classic UI (the frame is 320 x 200 of them, the
    /// canvas is 200 high and as wide as the screen's aspect gives), so it is independent of the
    /// resolution. Opening and closing blend over SlideSeconds; the frame's squeeze and slide follow
    /// Blend, so both run as one movement.
    /// </summary>
    public static class UWHelpLayout
    {
        /// <summary>How long the frame takes to slide, in seconds.</summary>
        public const float SlideSeconds = 0.25f;

        /// <summary>The help's maximum width as a share of the screen height (about 650 px at 1080).</summary>
        public const float MaxWidthPerHeight = 0.6f;

        /// <summary>Below this width beside the frame (canvas units, about 215 px at 1080) the help
        /// is laid over the picture instead.</summary>
        public const float MinSideWidth = 40f;

        /// <summary>Width of the help when it lies over the picture, as a share of the canvas.</summary>
        public const float OverlayShare = 0.45f;

        private const float CanvasHeight = UWDataImport.UWData.UWClassicLayout.Screen.Height;

        private const float FrameWidth = UWDataImport.UWData.UWClassicLayout.Screen.Width;

        /// <summary>The 4:3 pixel width - UWClassicScreen.VgaPixelAspectCorrection.</summary>
        private const float FourByThreeFactor = UWDataImport.UWData.UWClassicLayout.Screen.PixelAspect;

        /// <summary>Whether the help is (being) opened.</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>0 closed, 1 open - moves towards IsOpen over SlideSeconds.</summary>
        public static float Blend { get; private set; }

        /// <summary>
        /// THE HELP KEEPS ITS STATE: open or closed, the tab and the map
        /// tab's zoom are stored in the settings (UWUserSettings) and come back with the next game
        /// and the next start. Only the player's own Tab counts as the wish - a screen menu that
        /// pushes the help aside does not change it, and once the menu is gone (and no intro or
        /// cutscene plays) the help comes back.
        /// </summary>
        public static bool ReopenPending { get; set; }

        /// <summary>Called by the scene's start instead of closing the help: open at once when the
        /// player left it open and nothing covers the picture, otherwise closed and reopened later.
        /// </summary>
        public static void RestoreAfterLoad(UWSceneObjects scene)
        {
            if (scene.Settings.HelpOpen && !UWHelpWindow.IsCovered(scene))
            {
                OpenAtOnce();
                ReopenPending = false;
            }
            else
            {
                CloseAtOnce();
                ReopenPending = scene.Settings.HelpOpen;
            }
        }

        public static void SetOpen(bool open)
        {
            IsOpen = open;
        }

        /// <summary>Open without the slide - when a game is loaded and the help was left open.
        /// </summary>
        public static void OpenAtOnce()
        {
            IsOpen = true;
            s_linear = 1f;
            Blend = 1f;
        }

        /// <summary>Closed without the slide - when a game is loaded.</summary>
        public static void CloseAtOnce()
        {
            IsOpen = false;
            s_linear = 0f;
            Blend = 0f;
        }

        /// <summary>Moves Blend towards IsOpen; eased so the slide starts and ends softly.</summary>
        public static void Tick(float deltaSeconds)
        {
            float step = SlideSeconds > 0f ? deltaSeconds / SlideSeconds : 1f;

            s_linear = Mathf.Clamp01(s_linear + (IsOpen ? step : -step));
            Blend = Mathf.SmoothStep(0f, 1f, s_linear);
        }

        private static float s_linear;

        /// <summary>The horizontal pixel factor of the frame: the setting's, blended to 4:3.</summary>
        public static float PixelFactor(float settingFactor)
        {
            return Mathf.Lerp(settingFactor, FourByThreeFactor, Blend);
        }

        /// <summary>Whether the help goes beside the picture on a canvas of this width.</summary>
        public static bool FitsBeside(float canvasWidth)
        {
            return canvasWidth - (FrameWidth * FourByThreeFactor) >= MinSideWidth;
        }

        /// <summary>
        /// The layout when fully open: how far the frame's centre moves from the canvas centre, and
        /// where the help lies (left edge and width, from the canvas' left edge).
        /// </summary>
        public static void OpenLayout(float canvasWidth, out float frameShift, out float helpLeft,
            out float helpWidth)
        {
            float maxWidth = MaxWidthPerHeight * CanvasHeight;

            if (!FitsBeside(canvasWidth))
            {
                frameShift = 0f;
                helpWidth = Mathf.Min(maxWidth, canvasWidth * OverlayShare);
                helpLeft = canvasWidth - helpWidth;

                return;
            }

            // The classic frame as wide as it is now (UWClassicWide: narrowed to leave the help room).
            float frame = (FrameWidth + UWClassicWide.Extra) * FourByThreeFactor;

            helpWidth = Mathf.Min(canvasWidth - frame, maxWidth);

            float blockLeft = (canvasWidth - (frame + helpWidth)) / 2f;

            frameShift = blockLeft + (frame / 2f) - (canvasWidth / 2f);
            helpLeft = blockLeft + frame;
        }

        /// <summary>The frame's right edge right now (canvas units from the left) - the help lies
        /// BEHIND the frame while it slides, so it is cut off there.</summary>
        public static float FrameRightEdge(float canvasWidth, float pixelFactor)
        {
            return (canvasWidth / 2f) + FrameShift(canvasWidth) + ((FrameWidth + UWClassicWide.Extra) * pixelFactor / 2f);
        }

        /// <summary>The frame's shift right now (canvas units, negative is left).</summary>
        public static float FrameShift(float canvasWidth)
        {
            if (Blend <= 0f)
                return 0f;

            OpenLayout(canvasWidth, out float shift, out float _, out float _);

            return shift * Blend;
        }
    }
}
