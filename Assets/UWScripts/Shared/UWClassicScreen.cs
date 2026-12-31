using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE CLASSIC SCREEN'S FIT INTO THE WINDOW, the Unity side: the pixel Scale, the letterbox bars and the help
    /// window's slide, and every
    /// conversion between the original's 320 x 200 pixels and the window's - the arithmetic is
    /// UWClassicGeometry's (engine-free), built here from the window for each question. The pointer
    /// zones (UWPointerZones) measure the 3D view's rectangle here, the camera (UWViewportCamera)
    /// renders into it, the classic HUD parts ask where the pointer is in the original's terms
    /// (IsPointerInOriginalArea), the pictures and the cutscenes where a picture goes.
    ///
    /// The pointer zone logic stays in real screen pixels, since it evaluates the real mouse position -
    /// hence Scale and the margins in pixels, not canvas units.
    /// </summary>
    public sealed class UWClassicScreen
    {
        public UWClassicScreen(UWGameUI ui)
        {
            _ui = ui;
        }

        private readonly UWGameUI _ui;

        /// <summary>Pixel aspect ratio 5:6 of the 320x200 VGA mode on a 4:3 monitor - see
        /// UWViewportCamera.</summary>
        public const float VgaPixelAspectCorrection = UWClassicLayout.Screen.PixelAspect;

        /// <summary>
        /// Horizontal size of one original pixel relative to its height. 1 shows square pixels;
        /// on the classic screen (always at 4:3, UWDisplayAspect) it is 5/6, so the 320x200 picture appears at 4:3 like on
        /// the CRT the game was made for and like DOSBox shows it - for comparing our screenshots
        /// with DOSBox ones. The whole GameFrame is squeezed sideways and
        /// every conversion between original pixels and screen pixels takes the factor on X.
        /// </summary>
        public static float HorizontalPixelFactor
        {
            get
            {
                // Blended to 4:3 while the help window is open (UWHelpLayout).
                return UWHelpLayout.PixelFactor(UWDisplayAspect.Enabled ? VgaPixelAspectCorrection : 1f);
            }
        }

        // Pointer zones, by contrast, work in real screen pixels, since they evaluate the pointer's
        // position (UWPointer: the clamp, the zone classification).
        internal float Scale
        {
            // Fitted whole into the window (UWUiFit): by the height, or by the width when narrow.
            get { return UWUiFit.Scale; }
        }

        internal float ScaleX
        {
            get { return Scale * HorizontalPixelFactor; }
        }

        /// <summary>
        /// GameFrame sits centred in the canvas (anchorMin/Max 0.5/0.5, fixed 320x200 size -
        /// see UWGameUI.BuildCanvas) - on a screen wider than the 320:200 reference
        /// aspect ratio this creates a margin left/right (BackdropLeft/Right,
        /// see UWGameUI.Update()). Without this margin, the game area (and with it camera rect,
        /// pointer zones, world raycast gating) would on such a screen be shifted to the left relative to the
        /// actually visible viewport.
        /// </summary>
        internal float GetLetterboxMarginRefUnits()
        {
            if (_ui._canvasRoot == null || _ui._gameFrame == null)
                return 0f;

            // From the window itself, not from the canvas rect: that one follows the scaler, which may
            // run after this in the frame - while a window is dragged the bars lagged a frame behind.
            float canvasWidth = UWUiFit.CanvasWidth;

            // The frame slides left while the help window is open (UWHelpLayout).
            return Mathf.Max(0f, ((canvasWidth - (_ui._gameFrame.sizeDelta.x * HorizontalPixelFactor)) / 2f)
                + UWHelpLayout.FrameShift(canvasWidth));
        }

        internal float GetLetterboxMarginPixels()
        {
            return GetLetterboxMarginRefUnits() * Scale;
        }

        /// <summary>The fit of this moment: the Scale, the pixel proportion, the bars and the widening,
        /// for the engine-free arithmetic.</summary>
        public UWClassicGeometry Current => new UWClassicGeometry(Scale, HorizontalPixelFactor, GetLetterboxMarginPixels(),
            UWUiFit.BottomMarginPixels, UWClassicWide.Extra);

        /// <summary>A screen point in the original's own terms (UWClassicGeometry.TryGetOriginalPoint):
        /// the column from the left, the row COUNTED FROM THE BOTTOM, 0 to 199. False outside the
        /// frame.</summary>
        public bool TryGetOriginalPoint(Vector2 screen, out int x, out int y)
        {
            return Current.TryGetOriginalPoint(screen.x, screen.y, out x, out y);
        }

        /// <summary>Is the pointer inside an area of the original's table - both ends included, as
        /// the dispatcher tests (UWClickRules)? The position relative to the corner comes back,
        /// as the original hands it to the area's handler.</summary>
        public bool IsPointerInOriginalArea(Vector2 screen, UWClickRules.Area area, out int x, out int y)
        {
            return Current.IsPointerInOriginalArea(screen.x, screen.y, area, out x, out y);
        }

        /// <summary>
        /// Screen rectangle (pixels, origin bottom left) of a picture of the given size in original
        /// pixels, placed in the viewport exactly like the window and gravestone pictures:
        /// horizontally centred in the hole, WindowContentInsetTop below its top edge
        /// (UWClassicGeometry.ViewportPictureCorner). Used by UWCutsceneView for the viewport cutscenes.
        /// </summary>
        public Rect GetViewportPictureScreenRect(Vector2 size)
        {
            return ToRect(Current.ViewportPictureScreenRect(size.x, size.y));
        }

        /// <summary>Top-left corner (original UI pixels, top down) of a picture of the given size
        /// placed like the window pictures - see GetViewportPictureScreenRect.</summary>
        public static Vector2 GetViewportPictureCorner(Vector2 size)
        {
            (float X, float Y) corner = UWClassicGeometry.ViewportPictureCorner(size.x, size.y);

            return new Vector2(corner.X, corner.Y);
        }

        /// <summary>Screen rectangle (pixels, origin bottom left) of a picture whose top-left
        /// corner lies at the given original UI position (top down).</summary>
        public Rect GetUiPictureScreenRect(Vector2 corner, Vector2 size)
        {
            return ToRect(Current.UiPictureScreenRect(corner.x, corner.y, size.x, size.y));
        }

        private static Rect ToRect((float X, float Y, float Width, float Height) rect)
        {
            return new Rect(rect.X, rect.Y, rect.Width, rect.Height);
        }

        // ------------------------------------------------- The 3D view's rectangle

        /// <summary>The hole's edges on the screen (pixels, bottom-left origin), the widening
        /// included - UWClassicGeometry.GameArea*.</summary>
        internal float GameAreaLeft => Current.GameAreaLeft;

        internal float GameAreaRight => Current.GameAreaRight;

        internal float GameAreaTop => Current.GameAreaTop;

        internal float GameAreaBottom => Current.GameAreaBottom;

        /// <summary>The 3D view's rectangle on the screen (pixels, bottom-left origin) - the gamepad's
        /// pointer keeps inside it during a held cursor movement (UWGamepadPointer).</summary>
        public Rect GameAreaRect
        {
            get
            {
                UWClassicGeometry geometry = Current;

                return Rect.MinMaxRect(geometry.GameAreaLeft, geometry.GameAreaBottom, geometry.GameAreaRight, geometry.GameAreaTop);
            }
        }

        /// <summary>The pointer scheme's movement area on the screen (pixels, bottom-left origin):
        /// the original's view window, 172 x 113 at 52/19, which keeps the pointer while the button
        /// is held (UWPointerZones, the gamepad's pointer likewise) - UWClassicGeometry.MovementArea*.
        /// </summary>
        public Rect MovementAreaRect
        {
            get
            {
                UWClassicGeometry geometry = Current;

                return Rect.MinMaxRect(geometry.MovementAreaLeft, geometry.MovementAreaBottom, geometry.MovementAreaRight, geometry.MovementAreaTop);
            }
        }

        /// <summary>Is a screen position inside the small
        /// 3D viewport (original scheme)? A world raycast from outside (e.g. over the
        /// paper doll/backpack panel) would otherwise hit invisible geometry behind the UI, since
        /// the UI does not block the physics query (no EventSystem/GraphicRaycaster).</summary>
        public bool IsScreenPositionInGameArea(Vector2 screenPos)
        {
            return Current.IsInGameArea(screenPos.x, screenPos.y);
        }

        /// <summary>For UWItemDrag (original: drop vs. throw on release in the
        /// 3D viewport) - 0 at the bottom, 1 at the top edge of the viewport. Only meaningful
        /// if IsScreenPositionInGameArea was already true for the same position.</summary>
        public float GetVerticalFractionInGameArea(Vector2 screenPos)
        {
            return Current.VerticalFractionInGameArea(screenPos.y);
        }

        /// <summary>0 at the left, 1 at the right edge of the viewport. Counterpart to
        /// GetVerticalFractionInGameArea - needed for the target direction of
        /// spell projectiles, which the original computes from the horizontal pointer position.</summary>
        public float GetHorizontalFractionInGameArea(Vector2 screenPos)
        {
            return Current.HorizontalFractionInGameArea(screenPos.x);
        }

        /// <summary>The classic message scroll's top edge on the screen (pixels, bottom-left origin) -
        /// the gamepad's letter grid stays above it, where the input line rolls (UWLetterGrid).</summary>
        public float MessageLogTopScreenY => GetUiPictureScreenRect(new Vector2(0f, UWHudMessageLog.MessageLogTop), Vector2.zero).y;
    }
}
