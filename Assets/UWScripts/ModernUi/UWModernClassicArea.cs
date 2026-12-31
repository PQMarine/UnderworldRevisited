using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// WHERE THE CLASSIC WIDE FRAME'S PIECES LIE: the frame's scale, its place on the screen, the view's hole, the camera's
    /// area, the pieces' places on it and the page in its panel (UWModernUi.ClassicArea). The picture is
    /// UWModernClassicFrame's; the camera, the help and the windows ask here, also before the frame is built.
    /// </summary>
    public sealed class UWModernClassicArea
    {
        private readonly UWModernUi _modern;

        private readonly UWUserSettings _settings;

        public UWModernClassicArea(UWModernUi modern, UWUserSettings settings)
        {
            _modern = modern;
            _settings = settings;
        }

        /// <summary>The page in the frame's panel: the character page; the stats on the chain's pull;
        /// the rune tablet on the runes key (and back).</summary>
        public enum PageEnum
        {
            Inventory = 0,
            Stats = 1,
            Runes = 2
        }

        public PageEnum Page => (PageEnum)Turn.Side;

        /// <summary>The page and the turn's steps (UWPanelTurn, the classic panel's rule). It outlives a
        /// frame built anew; a turn does not (UWModernClassicFrame.Init cuts it short, as a new frame's step starts at rest).</summary>
        public UWPanelTurn Turn { get; } = new UWPanelTurn();

        /// <summary>The panel turns (eight steps, UWHudPanel's): the page shown is squeezed across
        /// (ApplySquash), the frame draws the black behind it, the edge and the chain.</summary>
        public bool IsTurning => _modern.ClassicFrame != null && Turn.IsTurning;

        /// <summary>
        /// Squeezes a page's parts across about the panel's middle while the panel turns, as the
        /// classic scheme's pivot does - the page's content turns with it. The group's parts lie from its bottom left
        /// corner at the screen's; outside a turn the group stays as it is.
        /// </summary>
        public void ApplySquash(RectTransform content)
        {
            if (content == null)
                return;

            // THE SECOND GAME'S SLIDE moves the page across instead (UW2 plan stage U7 step 2b).
            if (IsActive && IsTurning && Turn.Slides)
            {
                content.localScale = Vector3.one;
                content.anchoredPosition = new Vector2(SlideColumns * ColumnScale, 0f);
                return;
            }

            float scale = IsActive && IsTurning ? Squash : 1f;
            float centre = OffsetX + ((UWClassicLayout.Panel.Left + Extra + (UWClassicLayout.Panel.Width * 0.5f)) * ColumnScale);

            content.localScale = new Vector3(scale, 1f, 1f);
            content.anchoredPosition = new Vector2(centre * (1f - scale), 0f);
        }

        /// <summary>Turns the frame's panel to a page (the rune bag: the tablet).</summary>
        public void TurnTo(PageEnum page)
        {
            UWModernClassicFrame frame = _modern.ClassicFrame;

            if (frame != null && IsActive)
                frame.TurnPageTo(page);
        }

        /// <summary>How wide the page shown stands while the panel turns, 1 at rest (UWModernClassicFrame's turn).</summary>
        public float Squash { get; set; } = 1f;

        /// <summary>The columns the page shown lies right of the panel while the second game's panel slides.</summary>
        public int SlideColumns { get; set; }

        /// <summary>The running game's cuts, hole and rows (UWClassicWideGeometry; the first game's without data).</summary>
        public UWClassicWideGeometry Geo => UWClassicWideGeometry.Of(_modern.Data != null ? _modern.Data.GameData.Textures : null);

        /// <summary>The running game's classic screen (UWGameProfiles.LayoutOf, the first game's without data).</summary>
        private IUWClassicLayout Layout => UWClassicLayouts.LayoutOf(_modern.Data != null ? _modern.Data.GameData.Textures : null);

        /// <summary>
        /// THE FRAME'S OWN PER-GAME BRANCHES: the places of the pieces, the
        /// spells' slots, and in UWModernClassicFrame the command bar, the panel's slide and the clicks are the engine side's own
        /// code per game; they ask the layout's game. What the core knows - the panel's slide - it asks the geometry for.
        /// </summary>
        public bool IsUw2 => Layout.Game == UWGame.Uw2;

        /// <summary>The row the weapon's offsets count from (the first game's wTopOffset row, the second game's view's
        /// bottom edge).</summary>
        public int WeaponRow => Geo.WeaponRow;

        public bool IsActive => _modern.Layout.IsClassic;

        public const int FrameWidth = UWClassicLayout.Screen.Width;

        public const int FrameHeight = UWClassicLayout.Screen.Height;

        /// <summary>
        /// Screen pixels per frame row, and per frame column (the original's proportion). THE NARROW WINDOW: in a nearly
        /// square window the frame would run off at the right, where the classic scheme
        /// shrinks, so it takes the smaller of the height's and the width's share and the original's 320 columns always fit; a
        /// frame that does not fill the height then stands in the middle, black above and below (OffsetY).
        /// </summary>
        public float RowScale => Mathf.Min(Screen.height / (float)FrameHeight,
            Screen.width / (FrameWidth * UWModernHudArt.PixelAspectX));

        /// <summary>The screen pixels below the frame (and as many above it) when the width limits it (RowScale).</summary>
        public float OffsetY => Mathf.Max(0f, (Screen.height - (FrameHeight * RowScale)) * 0.5f);

        /// <summary>The frame's top edge in screen pixels from the bottom - the screen's top unless the width limits it.</summary>
        public float TopY => OffsetY + (FrameHeight * RowScale);

        public float ColumnScale => RowScale * UWModernHudArt.PixelAspectX;

        /// <summary>The columns put in to fill the screen's width, and how many of them left of the
        /// middle (UWHudArt.BuildClassicWideFrame takes half). WITH THE HELP BESIDE IT (as UWClassicWide does for the
        /// classic scheme) only as many as leave the help
        /// its full width at the right - set at once when the help opens and kept until it has
        /// closed, so the frame is built anew only then.</summary>
        public int Extra
        {
            get
            {
                if (_settings.ClassicWide4By3)
                    return 0;

                int full = Mathf.Max(0, Mathf.RoundToInt(Screen.width / ColumnScale) - FrameWidth);

                if (!HelpBeside)
                    return full;

                return Mathf.Min(full, Mathf.Max(0, Mathf.FloorToInt((Screen.width - HelpWidth) / ColumnScale) - FrameWidth));
            }
        }

        /// <summary>
        /// THE FRAME AT 4:3: with the preset's "4:3" in the game menu (UWUserSettings.ClassicWide4By3) no
        /// columns are put in and the frame stands in the screen's middle, black at both sides - the
        /// screen pixels it lies right of the screen's left edge. With the help beside it the frame
        /// slides to the left edge as the help opens (UWHelpLayout.Blend), so the help has the room at
        /// the right.
        /// </summary>
        public float OffsetX
        {
            get
            {
                if (!_settings.ClassicWide4By3)
                    return 0f;

                float centre = Mathf.Max(0f, (Screen.width - (FrameWidth * ColumnScale)) * 0.5f);

                return HelpBeside ? centre * (1f - UWHelpLayout.Blend) : centre;
            }
        }

        /// <summary>The help's full width beside the frame, in screen pixels (UWHelpLayout.MaxWidthPerHeight).</summary>
        private float HelpWidth => UWHelpLayout.MaxWidthPerHeight * Screen.height;

        /// <summary>The help window lies beside the frame instead of over it: open or still closing,
        /// and room for at least UWHelpLayout.MinSideWidth beside the original's 320 columns.</summary>
        public bool HelpBeside => IsActive && (UWHelpLayout.IsOpen || UWHelpLayout.Blend > 0f)
            && Screen.width - (FrameWidth * ColumnScale) >= UWHelpLayout.MinSideWidth * RowScale;

        /// <summary>The frame's right edge in screen pixels - the help lies from there on.</summary>
        public float RightEdge => OffsetX + ((FrameWidth + Extra) * ColumnScale);

        public int Left => Extra / 2;

        /// <summary>The camera's area, the classic scheme's widened (UWViewportCamera.Apply).</summary>
        public Rect CameraRect => Span(Geo.CameraLeft, Geo.CameraTop, Geo.CameraRight, Geo.CameraBottom);

        /// <summary>The view's hole in the frame: what the player sees of the world.</summary>
        public Rect Hole => Span(Geo.Hole.X, Geo.Hole.Y, Geo.Hole.X + Geo.Hole.Width, Geo.Hole.Y + Geo.Hole.Height);

        /// <summary>Where the locked pointer aims: the view's straight ahead - the screen's middle without
        /// the frame. With it the original's projection centre (UWViewportCamera.ToProjectionCentre),
        /// two rows above the camera area's middle, in its middle across.</summary>
        public Vector2 ViewCentre => IsActive
            ? new Vector2(CameraRect.center.x, TopY - (Geo.ProjectionCentreRow * RowScale))
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        /// <summary>How far the active spells' row moves right on the widened left stone, at most.</summary>
        private const int SpellsRight = 24;

        /// <summary>The flask pictures' rows (UWFlasks, 24 x 33), under the panel at row 125 (UWGameUI).</summary>
        private const int FlaskTop = UWClassicLayout.Flasks.Top;

        private const int FlaskRows = UWClassicLayout.Flasks.Rows;

        // ------------------------------------------------- Places

        /// <summary>An original column's left edge on the screen, shifted by its band's cuts.</summary>
        public float X(int x, int y)
        {
            return OffsetX + ((x + Geo.ShiftX(x, y, Extra)) * ColumnScale);
        }

        /// <summary>The screen y (from the bottom) of an original row's top edge.</summary>
        public float Top(int row)
        {
            return TopY - (row * RowScale);
        }

        /// <summary>From the original's column x0 to the column before x1, rows y0 to the row
        /// before y1, both ends shifted by their band - the columns put in at a cut on its left edge inside it (the
        /// second game's view cuts at its window's edge, x 16: with the left edge moved along with the window the camera would
        /// leave the columns put in black). The first game's spans start left of
        /// their cuts: the same there.</summary>
        private Rect Span(int x0, int y0, int x1, int y1)
        {
            float left = OffsetX + ((x0 + Geo.ShiftX(x0 - 1, y0, Extra)) * ColumnScale);
            float right = OffsetX + ((x1 + Geo.ShiftX(x1, y0, Extra)) * ColumnScale);

            return new Rect(left, Top(y1), right - left, (y1 - y0) * RowScale);
        }

        /// <summary>A part's rect of its default size with its top left at an original pixel.</summary>
        private Rect At(int x, int top, Rect fallback)
        {
            return new Rect(X(x, top), Top(top) - fallback.height, fallback.width, fallback.height);
        }

        /// <summary>
        /// Where a part goes in the frame (UWModernLayout.Place), its size kept: the pieces at the
        /// places they were cut from, the panel's pages at the panel, the active spells' row ending at
        /// x 100 on the left stone, row 138 (the original's first slot at x 84 to 99), the message
        /// scroll along the bottom, the conversation block over the view as CONV.BYT lies (x 43, the
        /// view's middle). The parts not named stay away in this preset (UWModernLayout).
        /// </summary>
        public bool TryGetPlace(UWModernLayout.ElementEnum element, Rect fallback, out Rect place)
        {
            place = fallback;

            if (!IsActive)
                return false;

            if (IsUw2)
                return TryGetPlaceUw2(element, fallback, out place);

            switch (element)
            {
                case UWModernLayout.ElementEnum.Compass:
                {
                    // The original's disc and needle pictures' box (UWHudCompass.BuildComposite).
                    Vector2Int corner = UWHudCompass.CompositeCorner();

                    place = At(corner.x, corner.y, fallback);
                    return true;
                }

                case UWModernLayout.ElementEnum.PowerGem:
                    place = At(UWHudArt.GemStandX, UWHudArt.GemStandY, fallback);
                    return true;

                case UWModernLayout.ElementEnum.HealthFlask:
                case UWModernLayout.ElementEnum.ManaFlask:
                {
                    // The part's rect stands on the flask's bottom (its value above it, hidden here).
                    int x = element == UWModernLayout.ElementEnum.HealthFlask ? 248 : 284;

                    place = new Rect(X(x, FlaskTop), Top(FlaskTop + FlaskRows), fallback.width, fallback.height);
                    return true;
                }

                case UWModernLayout.ElementEnum.RuneHollow:
                {
                    // At the hollow's own place, without an outline here (UWModernClassicPlus.
                    // RuneHollowOutline: the own layout's outline would show as a black rim).
                    // Off the hollow's own column, not the outline's: the cut at 173 lies right before the
                    // hollow, and column 172 would move only half as far.
                    place = At(UWHudArt.RuneHollowX, UWHudArt.RuneHollowY, fallback);
                    return true;
                }

                case UWModernLayout.ElementEnum.Spells:
                {
                    // The row ends at the original's first slot's right edge (x 86 + 16, row 136), up to SpellsRight
                    // columns further right as the stone widens, so three icons clear the left dragon's head (x 36 to 72).
                    // The icons themselves go to their slots (TryGetSpellIcon).
                    float right = OffsetX + ((UWClassicLayout.ActiveSpells.Right + SpellIconWidth + Mathf.Min(Left, SpellsRight)) * ColumnScale);

                    place = new Rect(right - fallback.width, Top(UWClassicLayout.ActiveSpells.Top) - fallback.height, fallback.width, fallback.height);
                    return true;
                }

                case UWModernLayout.ElementEnum.Messages:
                    place = new Rect(OffsetX, Top(FrameHeight), fallback.width, fallback.height);
                    return true;

                case UWModernLayout.ElementEnum.StatsPanel:
                case UWModernLayout.ElementEnum.RuneTablet:
                case UWModernLayout.ElementEnum.CharacterPage:
                    place = At(236, 7, fallback);
                    return true;

                case UWModernLayout.ElementEnum.Conversation:
                    place = new Rect(OffsetX + ((43 + Left) * ColumnScale), TopY - fallback.height, fallback.width, fallback.height);
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// THE SECOND GAME'S PLACES on its frame (UW2 plan stage U7 step 2): the compass whole over its faces' and needles'
        /// box in the recess (the gem in it, UWModernCompass); the flasks standing on their stone at FL_X, the picture's top
        /// at the empty flask's row; the rune hollow at its own place; the active spells' row ending at the first slot's
        /// right edge (TryGetSpellIcon); the scroll from its left knobs along the bottom; the pages at the panel; the
        /// conversation over the view's middle (the original's look comes with step 3). The gem has no place of its own:
        /// it lies in the compass.
        /// </summary>
        private bool TryGetPlaceUw2(UWModernLayout.ElementEnum element, Rect fallback, out Rect place)
        {
            place = fallback;

            switch (element)
            {
                case UWModernLayout.ElementEnum.Compass:
                {
                    UWRectInt box = CompassBoxUw2();

                    place = At(box.X, box.Y, fallback);
                    return true;
                }

                case UWModernLayout.ElementEnum.HealthFlask:
                case UWModernLayout.ElementEnum.ManaFlask:
                {
                    // The part's rect stands on the picture's bottom (the stone strip under the stand is its foot).
                    int x = element == UWModernLayout.ElementEnum.HealthFlask ? UWClassicLayoutUw2.Flasks.HealthLeft : UWClassicLayoutUw2.Flasks.ManaLeft;
                    Texture2D flask = _modern.Session != null ? _modern.Session.Art.HealthFlask : null;
                    int rows = flask != null ? flask.height : 0;

                    place = new Rect(X(x, UWClassicLayoutUw2.Flasks.Top), Top(UWClassicLayoutUw2.Flasks.Top + rows), fallback.width, fallback.height);
                    return true;
                }

                case UWModernLayout.ElementEnum.RuneHollow:
                    place = At(UWClassicLayoutUw2.RuneHollow.Left, UWClassicLayoutUw2.RuneHollow.Top, fallback);
                    return true;

                case UWModernLayout.ElementEnum.Spells:
                {
                    float right = OffsetX + ((UWClassicLayoutUw2.Runes.SpellX[0] + SpellIconWidth + SpellShiftUw2) * ColumnScale);

                    place = new Rect(right - fallback.width, Top(SpellTopUw2) - fallback.height, fallback.width, fallback.height);
                    return true;
                }

                case UWModernLayout.ElementEnum.Messages:
                    place = new Rect(X(UWClassicLayoutUw2.ScrollPicture.Left, UWClassicLayoutUw2.ScrollPicture.Top), Top(FrameHeight),
                        fallback.width, fallback.height);
                    return true;

                case UWModernLayout.ElementEnum.StatsPanel:
                case UWModernLayout.ElementEnum.RuneTablet:
                case UWModernLayout.ElementEnum.CharacterPage:
                    place = At(UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, fallback);
                    return true;

                case UWModernLayout.ElementEnum.Conversation:
                {
                    // AS THE FIRST GAME'S BLOCK: from screen 2's own top-left corner moved
                    // with the view's middle (half the columns put in), at the frame's top - over the view, the frame's scroll empty.
                    place = new Rect(OffsetX + (Left * ColumnScale), TopY - fallback.height, fallback.width, fallback.height);
                    return true;
                }

                default:
                    return false;
            }
        }

        /// <summary>The second game's compass box (UWCompassDiscBuilder.Uw2CompassBox), kept for the textures it was
        /// measured on.</summary>
        private UWRectInt CompassBoxUw2()
        {
            UWTextures textures = _modern.Data != null ? _modern.Data.GameData.Textures : null;

            if (textures != _compassBoxTextures)
            {
                _compassBox = UWCompassDiscBuilder.Uw2CompassBox(textures);
                _compassBoxTextures = textures;
            }

            return _compassBox;
        }

        private UWTextures _compassBoxTextures;

        private UWRectInt _compassBox;

        /// <summary>The second game's active spells move with its spells' hollow (the ledge's first quarter), and their
        /// top row is spell_y's (199 - 0x37; the icons reach above the hollow, as on the frame).</summary>
        private int SpellShiftUw2 => Geo.ShiftX(UWClassicLayoutUw2.SpellHollow.Left, UWClassicLayoutUw2.SpellHollow.Top, Extra);

        private int SpellTopUw2 => FrameHeight - 1 - UWClassicLayoutUw2.Runes.SpellY;

        /// <summary>The original's spell sprite's width (PANELS.C active_spells, 16 x 18).</summary>
        private const int SpellIconWidth = 16;

        /// <summary>
        /// AN ACTIVE SPELL'S ICON AT THE ORIGINAL'S SLOT: the first at the right, x 86, 69 and 52, row 136
        /// (UWClassicLayout.ActiveSpells, PANELS.C spell_x), moved right with the row on a widened
        /// stone (SpellsRight), in screen pixels from the bottom. False outside this preset.
        /// </summary>
        public bool TryGetSpellIcon(int slot, int width, int height, out Rect rect)
        {
            rect = Rect.zero;

            if (!IsActive || slot < 0)
                return false;

            // The second game's slots (spell_x, the first at the right), moved with its spells' hollow.
            if (IsUw2)
            {
                if (slot >= UWClassicLayoutUw2.Runes.SpellX.Length)
                    return false;

                rect = new Rect(OffsetX + ((UWClassicLayoutUw2.Runes.SpellX[slot] + SpellShiftUw2) * ColumnScale),
                    Top(SpellTopUw2) - (height * RowScale), width * ColumnScale, height * RowScale);
                return true;
            }

            int x = UWClassicLayout.ActiveSpells.Right - (slot * UWClassicLayout.ActiveSpells.Pitch) + Mathf.Min(Left, SpellsRight);

            rect = new Rect(OffsetX + (x * ColumnScale), Top(UWClassicLayout.ActiveSpells.Top) - (height * RowScale),
                width * ColumnScale, height * RowScale);
            return true;
        }

        /// <summary>The gargoyle's eyes' place on the screen (UWModernHeadingStrip draws them there): the game's head.</summary>
        public Rect EyesRect()
        {
            UWRectInt place = UWClassicLayouts.Of(Layout.Game).Eyes;

            return new Rect(X(place.X, place.Y), Top(place.Y + place.Height), place.Width * ColumnScale, place.Height * RowScale);
        }
    }
}
