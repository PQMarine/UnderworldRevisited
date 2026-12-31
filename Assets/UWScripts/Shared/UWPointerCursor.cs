using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE POINTER'S PICTURE: which of the original's pointers (CURSORS.GR) the pointer shows and where its
    /// hotspot lies - handed to UWPointer, which draws it as our own pointer in the running game and gives it
    /// to the free system pointer in the menus.
    ///
    ///   - THE CLASSIC SCHEME (ApplyClassic, at the end of UWGameUI.Update): the movement arrows of
    ///     the pointer zones (UWPointerZones.CursorMovement), the
    ///     red X of look, get and use, the cross in menus and conversations, the quill and the eraser
    ///     on the map, the target pointer of a waiting spell or a drawn ranged weapon;
    ///   - THE MODERN SCHEME (ApplyModern): the cross, the target pointer, the layout editor's arrows;
    ///   - THE CROSSHAIR'S PICTURE of the modern scheme with the pointer locked (CrosshairPicture,
    ///     for UWModernCrosshair);
    ///   - the pictures at the size the frame is drawn at (the scaled copies, kept per scale);
    ///   - THE MODERN BAGS' THING ON THE FREE POINTER hides the system pointer behind it
    ///     (UWModernPointer.ShowForBags, for both games);
    ///   - THE HELD POINTER of the classic walk is just the pointer: it is ours in the game and the clamp
    ///     holds our position (UWPointer.ClampTo).
    ///
    /// A picture is set only while the pointer is to be seen (UWPointer.IsShown): whoever hides it - the
    /// classic drag (UWDragIcon), the bags' thing, a prompt, UWControlScheme's holds - leaves the picture
    /// alone. Nothing here writes the pointer's visibility each frame.
    /// </summary>
    public sealed class UWPointerCursor
    {
        public UWPointerCursor(UWGameUI ui)
        {
            _ui = ui;
        }

        private readonly UWGameUI _ui;

        private UWModernUi Modern => _ui.Scene.Modern;

        private UWInput Input => _ui.Scene.Input;

        /// <summary>The original's fifteen pointer pictures (CURSORS.GR), as loaded - also the map's
        /// quill (UWHudMap) and the modern crosshair. Null until UWGameUI.Init.</summary>
        internal List<Texture2D> Pictures
        {
            get
            {
                FollowColourHelp();

                return _pictures;
            }
        }

        private List<Texture2D> _pictures;

        /// <summary>The colour help the pictures were uploaded with (UWColourVision.Version).</summary>
        private int _pictureColours;

        /// <summary>The pictures from the game data (UWGameUI.Init).</summary>
        internal void Load(DataImport data, FilterMode filter)
        {
            _pictures = new List<Texture2D>();

            for (int i = 0; i < 15; i++)
            {
                UWTexture cursorTex = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.CURSORS, i);
                _pictures.Add(UWTextureFactory.FromTexture(cursorTex, filter, "UWGameUI cursor"));
            }

            // The stamp after the uploads: the first one loads the colour help (UWColourVision), which
            // moves the version.
            _pictureColours = UWColourVision.Version;
        }

        /// <summary>
        /// THE COLOUR HELP CHANGED: the pictures themselves take their new pixels in place with every picture
        /// UWTextureFactory made (UWTextureFactory.FollowColourHelp), so whoever holds one (the map's
        /// quill, the crosshair) keeps a living texture; the scaled copies are this class's own and are
        /// made again. The pointer's picture is handed to UWPointer every frame it shows, so the system
        /// pointer (Cursor.SetCursor) and our own drawn one both get the new colours at once.
        /// </summary>
        private void FollowColourHelp()
        {
            if (_pictures == null || _pictureColours == UWColourVision.Version)
                return;

            _pictureColours = UWColourVision.Version;

            ReleaseScaledCursors();
        }

        // ------------------------------------------------- The modern scheme

        /// <summary>The modern scheme's pointer, every frame while the classic frame is off.</summary>
        internal void ApplyModern()
        {
            // THE MODERN SCHEME'S POINTER (the bags, the menu) is always the cross, whatever the
            // classic one showed last - the arrows, the red X. The choice
            // below is never reached in this scheme, so the last classic pointer would otherwise stay.
            // A spell waiting for its target shows the original's target pointer instead (with the
            // pointer locked UWModernHud puts it in the crosshair's place).
            // A ranged weapon drawn far enough shows the same pointer as in the classic scheme
            // (IsLauncherAiming: so one sees when the charge suffices).
            bool worldPointer = !Modern.IsMenuOpen;
            int modernCursor = UWPendingSpell.Of(_ui.Scene.Session).IsTargeting && worldPointer
                ? UWPendingSpell.Of(_ui.Scene.Session).Cursor
                : _ui.Scene.Controller.IsLauncherAiming && worldPointer
                ? UWHudRunes.SpellTargetCursor
                : (int)UWCursors.CursorEnum.Center;

            if (TryShowEditorPointer(Modern, Input.Pointer))
                return;

            // ALSO WHILE THE POINTER IS HIDDEN (GitHub issue 28): in the look mode the pointer is hidden, the picture last set
            // would stay the map's quill after the full map, and the frame that frees the pointer would draw it before this runs.
            // Setting the field is cheap.
            if (Pictures != null && modernCursor < Pictures.Count)
            {
                // As large as the crosshair's picture with the pointer locked (UWModernCrosshair:
                // the modern pixel scale, the columns 5/6 of the rows), so locking and freeing keep
                // the size.
                Texture2D cross = GetScaledCursor(modernCursor, ModernPointerScale(Modern), UWModernHudArt.PixelAspectX);

                Input.Pointer.SetPicture(cross, new Vector2(cross.width * 0.5f, cross.height * 0.5f));
            }
        }

        /// <summary>
        /// The layout editor's arrows (UWModernLayoutEditor.PointerTile: four ways to move, left and
        /// right for a width, up and down for the lines or the dock), as large as the game's own pointers, the middle where
        /// they point - true when one is shown. Both games' pointers ask it.
        /// </summary>
        internal static bool TryShowEditorPointer(UWModernUi modern, UWPointer pointer)
        {
            if (!pointer.IsShown || !modern.Layout.IsEditing || modern.LayoutEditor == null
                || modern.LayoutEditor.PointerTile < 0)
                return false;

            Texture2D arrow = UWGlyphs.Pointer(modern.LayoutEditor.PointerTile, ModernPointerScale(modern));

            if (arrow == null)
                return false;

            pointer.SetPicture(arrow, new Vector2(arrow.width * 0.5f, arrow.height * 0.5f));

            return true;
        }

        /// <summary>The modern scheme's pointer at the MODERN UI'S SCALE (UWModernUi.PixelScale,
        /// rounded to whole pixels), the size the crosshair's picture has with the pointer locked. The
        /// classic frame's scale is too big for the full-screen view. Both games' pointers
        /// follow it.</summary>
        internal static int ModernPointerScale(UWModernUi modern) => Mathf.Max(1, Mathf.RoundToInt(modern.PixelScale));

        /// <summary>A pointer picture at a whole-number scale of its rows, its columns at aspectX of the rows - nearest
        /// neighbour along the columns, whole-number along the rows. Both games' pointers (GetScaledCursor, the second
        /// game's screen).</summary>
        internal static Texture2D ScalePicture(Texture2D source, int scale, float aspectX, TextureWrapMode wrap, string name)
        {
            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale * aspectX));
            int height = source.height * scale;

            Color32[] sourcePixels = source.GetPixels32();
            Color32[] pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                int sourceRow = (y / scale) * source.width;

                for (int x = 0; x < width; x++)
                    pixels[(y * width) + x] = sourcePixels[sourceRow + ((x * source.width) / width)];
            }

            return UWTextureFactory.FromColours(pixels, width, height, FilterMode.Point, wrap, name);
        }

        /// <summary>
        /// The picture in the middle of the modern view with the pointer locked (UWModernCrosshair),
        /// null where it shows none (the pointer free: the free pointer stands for it) or the
        /// pictures are missing.
        ///
        /// A spell waiting for its target (UWPendingSpell.Begin) shows the original's target
        /// pointer instead of the crosshair - the free pointer turns into it (ApplyModern).
        /// A ranged weapon drawn back likewise (UWSessionCommand.IsLauncherAiming: the red circle shows
        /// when the shot is ready, at the end of the wind-up, as in the original).
        ///
        /// THE CROSSHAIR IS THE GAME'S OWN POINTER - the cross the free pointer shows as well (ApplyModern),
        /// so locking and freeing look the same; with the pointer free that one stands for it and the middle stays empty.
        /// </summary>
        internal Texture2D CrosshairPicture(bool locked)
        {
            bool waiting = locked && (UWPendingSpell.Of(_ui.Scene.Session).IsTargeting || _ui.Scene.Controller.IsLauncherAiming);
            int cursor = !waiting ? (int)UWCursors.CursorEnum.Center : UWPendingSpell.Of(_ui.Scene.Session).Cursor;

            return locked && Pictures != null && cursor < Pictures.Count ? Pictures[cursor] : null;
        }

        // ------------------------------------------------- The classic scheme

        /// <summary>The classic scheme's pointer, at the end of UWGameUI.Update (after the pointer
        /// zones, UWPointerZones).</summary>
        internal void ApplyClassic()
        {
            int cursorIndex = ClassicCursor();

            if (!Input.Pointer.IsShown)
                return;

            if (cursorIndex >= 0 && cursorIndex < Pictures.Count)
            {
                Texture2D cursor = GetScaledCursor(cursorIndex);

                // The hotspot lies in the CENTRE - where the pointer visually points. That
                // matters especially for the target cursor: the mouse reports its position
                // independent of the hotspot, but whoever aims at the centre of the crosshair
                // and hits the top-left corner misses.
                //
                // Computed from the SCALED texture: GetScaledCursor brings the pointers to
                // screen size, so a fixed 8,8 (right for the 16x16 of the original) would lie almost
                // in the corner.
                //
                // The eraser stone on the map, by contrast, grips at the LEFT centre, so that it hits the
                // line where it touches it. The flat quill's hot spot is its BOTTOM-LEFT CORNER, the tip
                // (the note begins at the tip's column, its top four rows above the tip's row -
                // UWClassicLayout.Map.NoteColumnOffset and NoteRowsAboveClick measured from there).
                // The decompilation's set_mouse_data names the picture's middle; the game draws the
                // quill with the tip at the pointer anyway.
                Vector2 hotspot = _ui.Map.IsMapVisible
                    ? (_ui.Map.IsErasing ? new Vector2(0f, cursor.height * 0.5f) : new Vector2(0f, cursor.height))
                    : new Vector2(cursor.width * 0.5f, cursor.height * 0.5f);

                Input.Pointer.SetPicture(cursor, hotspot);
            }
        }

        /// <summary>Which of the original's pointers the classic scheme shows now (an index into
        /// Pictures).</summary>
        private int ClassicCursor()
        {
            UWHudMap map = _ui.Map;

            // On the map you hold a quill, when erasing the eraser stone.
            // A projectile spell waits for its target and shows its own pointer for that.
            // When shooting, the same pointer as for the projectile spell shows as soon as the
            // wind-up is through - see UWSessionCommand.IsLauncherAiming.
            // In the main menu and in character creation only the cross - the viewport below
            // would otherwise show the arrows.
            // In conversation likewise only the cross.
            // In a conversation the red X of look, get and use STAYS (as in the original, with a
            // goal-10 NPC addressing the player in use mode) - only the function is the usual one there.
            // Over the setup bar and its menus and dialogs, which fold out over the options
            // panel, only the cross as well.
            return _ui.Scene.Screens.IsConversationOpen && _ui.Scene.Session.Command.ShowsRedX
                ? (int)UWCursors.CursorEnum.Use
                : _ui.Scene.IsScreenMenuOpen || _ui.Scene.Screens.IsConversationOpen || !IsFirstImageShown() || _ui.Scene.Screens.MenuBarTakesInput
                ? (int)UWCursors.CursorEnum.Center
                : map.IsMapVisible
                ? (map.IsErasing ? UWHudMap.MapEraseCursor : UWHudMap.MapQuillCursor)
                : (UWPendingSpell.Of(_ui.Scene.Session).IsTargeting
                    ? UWPendingSpell.Of(_ui.Scene.Session).Cursor
                    : (_ui.Scene.Controller.IsLauncherAiming
                        ? UWHudRunes.SpellTargetCursor
                        // Look, get and use: the red X instead of the movement arrows
                        // (as in the original); talk keeps them.
                        : (_ui.Scene.Session.Command.ShowsRedX
                            ? (int)UWCursors.CursorEnum.Use
                            : (int)_ui.PointerZones.CursorMovement)));
        }

        // The held pointer of the classic walk needs no canvas or sprites of its own: in the
        // game the pointer is ours and the clamp holds it (UWPointer.ClampTo). The pointer's draw mode
        // (PointerCursorMode) is UWPointer's.

        /// <summary>Has the freshly built scene been drawn at least once? See IsFirstImageShown.
        /// </summary>
        private bool _firstImageShown;

        private int _firstImageFrame = -1;

        /// <summary>Longest frame that still counts as "the picture is there", in seconds.</summary>
        private const float FirstImageFrameSeconds = 0.1f;

        /// <summary>
        /// Keeps the crosshair until the game picture is actually on screen. After loading a save
        /// game from the menu the first frames of the new scene take long (level geometry, GPU
        /// upload, shader warm-up) while the menu picture is still visible - the movement cursor
        /// would show up over the menu. The first quick frame after at least
        /// two frames marks the moment the new picture has been presented.
        /// </summary>
        private bool IsFirstImageShown()
        {
            if (_firstImageShown)
                return true;

            if (_firstImageFrame < 0)
                _firstImageFrame = Time.frameCount;

            if (Time.frameCount >= _firstImageFrame + 2 && Time.unscaledDeltaTime < FirstImageFrameSeconds)
                _firstImageShown = true;

            return _firstImageShown;
        }

        // ------------------------------------------------- The pictures at the frame's size

        /// <summary>
        /// The mouse pointer at the size at which the original shows it.
        ///
        /// Unity draws the pointer in real screen pixels, while the whole game is scaled up from
        /// 320x200 - a pointer of forty pixels therefore looks tiny next to
        /// everything else (for example the quill of the map). Here it is
        /// enlarged with the same integer factor as the frame, with nearest neighbour,
        /// so that the pixels stay hard.
        ///
        /// The enlarged pictures are kept; they are only rebuilt on a changed
        /// window size.
        /// </summary>
        private Texture2D[] _scaledCursors;

        private int _cursorScale;

        private float _cursorAspectX = 1f;

        private Texture2D GetScaledCursor(int index)
        {
            return GetScaledCursor(index, Mathf.Max(1, Mathf.FloorToInt(UWUiFit.Scale)));
        }

        /// <summary>The picture at the given whole-number scale of its rows: the frame's for the
        /// classic scheme, the modern UI's for the modern one (ModernPointerScale), there with the
        /// columns at aspectX of the rows (5/6, as the modern HUD draws the original's pictures).
        /// The cache holds one scale; a scheme switch rebuilds it once.</summary>
        private Texture2D GetScaledCursor(int index, int scale, float aspectX = 1f)
        {
            int effectiveScale = scale;

            if (effectiveScale <= 1 && aspectX == 1f)
                return Pictures[index];

            if (_scaledCursors == null || _cursorScale != effectiveScale || _cursorAspectX != aspectX)
            {
                // The pictures of the old scale are destroyed, or they would stay behind on every change of
                // the window size. The pointer is set to the new picture in the same frame.
                ReleaseScaledCursors();
                _scaledCursors = new Texture2D[Pictures.Count];
                _cursorScale = effectiveScale;
                _cursorAspectX = aspectX;
            }

            if (_scaledCursors[index] != null)
                return _scaledCursors[index];

            Texture2D scaled = ScalePicture(Pictures[index], effectiveScale, aspectX, TextureWrapMode.Repeat, "UWGameUI scaled picture");

            _scaledCursors[index] = scaled;

            return scaled;
        }

        /// <summary>The scaled copies go (a changed scale, UWGameUI.OnDestroy).</summary>
        internal void ReleaseScaledCursors()
        {
            if (_scaledCursors == null)
                return;

            foreach (Texture2D scaled in _scaledCursors)
            {
                if (scaled != null)
                {
                    // Unity gives the picture back before it goes (UWPointer.ReleasePicture).
                    Input.Pointer.ReleasePicture(scaled);
                    UnityEngine.Object.Destroy(scaled);
                }
            }

            _scaledCursors = null;
        }
    }
}
