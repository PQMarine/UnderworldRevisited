#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CLASSIC SCREEN ON THE WINDOW: how the original's 320 x 200 picture lies on the real window, and the
    /// conversions between the two - a screen point back to the original's column and row (as
    /// its click areas are registered, UWClickRules), a picture's place on the screen, the 3D
    /// view's rectangle (the hole in the frame, which the camera renders into and the pointer
    /// zones measure), and where a picture of a given size lands in the view.
    ///
    /// A value of this struct is the fit of one frame: the screen pixels per original row
    /// (UWUiFit.Scale), the width of a column over a row's height (UWClassicScreen.HorizontalPixelFactor:
    /// 1 shows square pixels, 5/6 the CRT's 4:3), the bar left of the frame in screen pixels (the
    /// letterbox plus the help window's slide, UWHelpLayout) and under it (a narrow window fits
    /// the frame by its width, UWUiFit), and the columns the frame is widened by (UWClassicWide.
    /// Extra, 0 at the original's 320). The Unity side (UWClassicScreen) builds it from the
    /// window each time it is asked; nothing here reads the window.
    ///
    /// Screen coordinates are pixels with the origin at the BOTTOM left, as Unity reports the
    /// mouse; the original's rows count from the top of the 200 line screen unless a method says
    /// otherwise.
    /// </summary>
    public readonly struct UWClassicGeometry
    {
        /// <summary>Screen pixels per original row.</summary>
        public readonly float Scale;

        /// <summary>A column's width over a row's height - 1 for square pixels, 5/6 at 4:3.</summary>
        public readonly float PixelFactor;

        /// <summary>The bar left of the frame, in screen pixels: the letterbox margin plus the
        /// help window's slide of the frame.</summary>
        public readonly float LeftMarginPixels;

        /// <summary>The bar under the frame, in screen pixels - a window narrower than the frame.
        /// </summary>
        public readonly float BottomMarginPixels;

        /// <summary>The columns the frame is wider than the original's 320 (Classic Wide).</summary>
        public readonly int Extra;

        /// <summary>The widened frame's cuts (UWClassicWideGeometry): the first game's unless a game hands its own (the
        /// second game's screen).</summary>
        public readonly UWClassicWideGeometry Wide;

        public UWClassicGeometry(float scale, float pixelFactor, float leftMarginPixels, float bottomMarginPixels, int extra,
            UWClassicWideGeometry? wide = null)
        {
            Scale = scale;
            PixelFactor = pixelFactor;
            LeftMarginPixels = leftMarginPixels;
            BottomMarginPixels = bottomMarginPixels;
            Extra = extra;
            Wide = wide ?? UWClassicWideGeometry.Uw1;
        }

        /// <summary>Screen pixels per original column.</summary>
        public float ScaleX => Scale * PixelFactor;

        /// <summary>The frame's width in original columns, the widening included.</summary>
        public int FrameColumns => UWClassicLayout.Screen.Width + Extra;

        // ------------------------------------------------- The original's point of a screen point

        /// <summary>
        /// A screen point in the original's own terms, as its click areas are registered (see
        /// UWClickRules): x the column from the left, y COUNTED FROM THE BOTTOM of the 200 line
        /// screen, 0 to 199, so that the row r from the top is y = 199 - r (the original clamps y at
        /// 199 and its "up" pointer key puts it there). False
        /// outside the 320x200 frame.
        /// </summary>
        public bool TryGetOriginalPoint(float screenX, float screenY, out int x, out int y)
        {
            float frameX = (screenX - LeftMarginPixels) / ScaleX;
            float frameY = (screenY - BottomMarginPixels) / Scale;

            y = (int)Math.Floor(frameY);

            // The widened frame's column back to the original's (UWClassicWide): the columns put in
            // belong to no area.
            x = OriginalColumn((int)Math.Floor(frameX), (UWClassicLayout.Screen.Height - 1) - y);

            return x >= 0 && frameX >= 0f && frameX < FrameColumns && frameY >= 0f && frameY < UWClassicLayout.Screen.Height;
        }

        /// <summary>
        /// THE SAME POINT WITH ITS FRACTIONS, ROWS FROM THE TOP (the second game's screen): the row from the frame's top edge, the column the widened frame's put back to the
        /// original's by the cuts (Wide) with the fraction kept - the command bar's icons read it. False outside the frame
        /// (0 to the widened width, rows 0 to under 200) and on a column put in; the outputs then are not to be read.
        /// </summary>
        public bool TryGetOriginalPointFromTop(float screenX, float screenY, out float column, out float row)
        {
            float wide = (screenX - LeftMarginPixels) / ScaleX;

            row = UWClassicLayout.Screen.Height - ((screenY - BottomMarginPixels) / Scale);
            column = wide;

            if (wide < 0f || wide >= FrameColumns || row < 0f || row >= UWClassicLayout.Screen.Height)
                return false;

            int wideColumn = (int)Math.Floor(wide);
            int wholeColumn = Wide.OriginalColumn(wideColumn, (int)Math.Floor(row), Extra);

            column = wholeColumn + (wide - wideColumn);

            return wholeColumn >= 0;
        }

        /// <summary>Is the pointer inside an area of the original's table - both ends included, as
        /// the dispatcher tests (UWClickRules)? The position relative to the corner comes back,
        /// as the original hands it to the area's handler.</summary>
        public bool IsPointerInOriginalArea(float screenX, float screenY, UWClickRules.Area area, out int x, out int y)
        {
            x = 0;
            y = 0;

            if (!TryGetOriginalPoint(screenX, screenY, out int originalX, out int originalY) || !area.Contains(originalX, originalY))
                return false;

            x = originalX - area.X0;
            y = originalY - area.Y0;

            return true;
        }

        /// <summary>
        /// An original column from a column of the widened frame at a row from the top: -1 in the
        /// columns put in (they belong to no area of the original's click table). The cuts are
        /// Classic Wide's (UWHudArt.ClassicWideCut), the left half of the extra columns at the
        /// left cut, the right half at the right one. The rule is the geometry's
        /// (UWClassicWideGeometry.OriginalColumn, any number of cuts),
        /// the same columns for the first game's two.
        /// </summary>
        public int OriginalColumn(int x, int row)
        {
            return Wide.OriginalColumn(x, row, Extra);
        }

        /// <summary>The same for a frame widened by the given columns (UWClassicWide.OriginalX).</summary>
        public static int OriginalColumn(int x, int row, int extra)
        {
            return UWClassicWideGeometry.Uw1.OriginalColumn(x, row, extra);
        }

        // ------------------------------------------------- Pictures on the screen

        /// <summary>Screen rectangle (pixels, origin bottom left: X, Y, Width, Height) of a picture
        /// whose top-left corner lies at the given original UI position (top down).</summary>
        public (float X, float Y, float Width, float Height) UiPictureScreenRect(float cornerX, float cornerY, float width, float height)
        {
            return (LeftMarginPixels + (cornerX * ScaleX),
                BottomMarginPixels + ((UWClassicLayout.Screen.Height - cornerY - height) * Scale),
                width * ScaleX, height * Scale);
        }

        /// <summary>
        /// Top-left corner (original UI pixels, top down) of a picture of the given size placed in
        /// the viewport exactly like the window and gravestone pictures: horizontally centred in
        /// the hole, WindowContentInsetTop below its top edge. The window picture in CS400.N01 is
        /// a 172x112 block; the hole in MAIN.BYT (176x121, 177x122 with both edge pixels) is 4
        /// pixels wider and 9 taller, so the block is CENTRED IN THE HOLE instead of placed at its
        /// corner (which would sit half the difference too far left and up). For the centring the inclusive count is the right
        /// one - the difference comes out evenly at 2 pixels left/right; vertically the measured inset of 2, not the centred 5.
        /// </summary>
        public static (float X, float Y) ViewportPictureCorner(float width, float height)
        {
            return (UWClassicLayout.Frame.WindowHoleLeft + (float)Math.Floor((UWClassicLayout.Frame.WindowHoleWidthInclusive - width) * 0.5f),
                UWClassicLayout.Frame.WindowHoleTop + UWClassicLayout.Frame.WindowContentInsetTop);
        }

        /// <summary>Screen rectangle (pixels, origin bottom left) of a picture of the given size in
        /// original pixels, placed in the viewport like the window pictures
        /// (ViewportPictureCorner), moved with the widened hole's middle (half the extra
        /// columns, UWClassicWide.Left). Used by UWCutsceneView for the viewport cutscenes.</summary>
        public (float X, float Y, float Width, float Height) ViewportPictureScreenRect(float width, float height)
        {
            (float X, float Y) corner = ViewportPictureCorner(width, height);

            return UiPictureScreenRect(corner.X + (Extra / 2), corner.Y, width, height);
        }

        // ------------------------------------------------- The 3D view's rectangle

        // Readjusted to 53/226/182/69 over several rounds of DOSBox screenshot comparison -
        // the height (113) stayed noticeably smaller than the actual hole, no
        // FOV combination could compensate for that, as it was caused by the aspect ratio (see
        // UWViewportCamera). Instead measured pixel-exactly by flood fill directly from the transparent area in
        // Assets/UWExportedTextures/Main_0.png (320x200, alpha=0 in the hole):
        // hole = X 50..226, Y (image top-down) 17..138 -> 176x121, not 173x113. In
        // bottom-up screen coordinates (200 minus image Y) this gives 183/62.
        public float GameAreaLeft => LeftMarginPixels + (UWClassicLayout.Frame.WindowHoleLeft * ScaleX);

        public float GameAreaRight => LeftMarginPixels + ((UWClassicLayout.Frame.WindowHoleRight + Extra) * ScaleX);

        public float GameAreaTop => BottomMarginPixels + ((UWClassicLayout.Screen.Height - UWClassicLayout.Frame.WindowHoleTop) * Scale);

        public float GameAreaBottom => BottomMarginPixels + ((UWClassicLayout.Screen.Height - UWClassicLayout.Frame.WindowHoleBottom) * Scale);

        /// <summary>Is a screen position inside the small
        /// 3D viewport (original scheme)? A world raycast from outside (e.g. over the
        /// paper doll/backpack panel) would otherwise hit invisible geometry behind the UI, since
        /// the UI does not block the physics query (no EventSystem/GraphicRaycaster).</summary>
        public bool IsInGameArea(float screenX, float screenY)
        {
            return screenX > GameAreaLeft && screenX < GameAreaRight
                && screenY > GameAreaBottom && screenY < GameAreaTop;
        }

        /// <summary>The same with the border counting as inside: during a drag the pointer is clamped
        /// exactly onto it, and with a strict check the zone would not be re-evaluated any more.
        /// The pointer zones test the movement area this way
        /// (IsInMovementAreaOrOnBorder).</summary>
        public bool IsInGameAreaOrOnBorder(float screenX, float screenY)
        {
            return screenX >= GameAreaLeft && screenX <= GameAreaRight && screenY >= GameAreaBottom && screenY <= GameAreaTop;
        }

        // ------------------------------------------------- The pointer scheme's movement area

        // THE VIEW WINDOW THE ORIGINAL PLACES (UWEDIT.C place_3d_view: 52/19, 172 x 113,
        // UWClassicLayout.Frame.ViewWindow*), two columns and two rows inside the hole's top-left
        // corner and seven rows above its bottom edge: the area the pointer scheme measures
        // (seg034_2F89_4E, W = 172, H = 113) and keeps the pointer in while the button is held.
        // Holding the pointer at the hole's edges would hang its picture into the rune hollow below the view.
        // Widened with the frame (Extra).
        public float MovementAreaLeft => LeftMarginPixels + (UWClassicLayout.Frame.ViewWindowLeft * ScaleX);

        public float MovementAreaRight => LeftMarginPixels + ((UWClassicLayout.Frame.ViewWindowLeft + UWClassicLayout.Frame.ViewWindowWidth + Extra) * ScaleX);

        public float MovementAreaTop => BottomMarginPixels + ((UWClassicLayout.Screen.Height - UWClassicLayout.Frame.ViewWindowTop) * Scale);

        public float MovementAreaBottom => BottomMarginPixels + ((UWClassicLayout.Screen.Height - UWClassicLayout.Frame.ViewWindowTop - UWClassicLayout.Frame.ViewWindowHeight) * Scale);

        /// <summary>The movement area with its border counting as inside - the pointer zones
        /// (UWPointerZones): the clamped pointer lies exactly on the border, and there the zone must
        /// still be read.</summary>
        public bool IsInMovementAreaOrOnBorder(float screenX, float screenY)
        {
            return screenX >= MovementAreaLeft && screenX <= MovementAreaRight && screenY >= MovementAreaBottom && screenY <= MovementAreaTop;
        }

        /// <summary>For UWItemDrag (original: drop vs. throw on release in the
        /// 3D viewport) - 0 at the bottom, 1 at the top edge of the viewport. Only meaningful
        /// if IsInGameArea was already true for the same position.</summary>
        public float VerticalFractionInGameArea(float screenY)
        {
            float height = GameAreaTop - GameAreaBottom;

            return height > 0f ? Clamp01((screenY - GameAreaBottom) / height) : 0f;
        }

        /// <summary>0 at the left, 1 at the right edge of the viewport. Counterpart to
        /// VerticalFractionInGameArea - needed for the target direction of
        /// spell projectiles, which the original computes from the horizontal pointer position.</summary>
        public float HorizontalFractionInGameArea(float screenX)
        {
            float width = GameAreaRight - GameAreaLeft;

            return width > 0f ? Clamp01((screenX - GameAreaLeft) / width) : 0f;
        }

        private static float Clamp01(float value)
        {
            if (value < 0f)
                return 0f;

            if (value > 1f)
                return 1f;

            return value;
        }
    }
}
