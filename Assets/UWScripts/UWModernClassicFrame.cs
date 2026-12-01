using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// CLASSIC WIDE (per user, 2026-10-10; the name theirs): the original's frame (MAIN.BYT) over the
/// whole screen in the modern scheme - pulled to the screen's width at fixed cuts, the columns put
/// in grown pixel by pixel (UWHudArt.BuildClassicWideFrame) -, the world in its hole, and the
/// pieces freed for Classic+ at the frame's own places: the compass on its base, the power gem on
/// its stand, the flasks on the right ledge, the rune hollow right of the compass, the active
/// spell icons on the left stone by the dragon (per user: as in the original), the message scroll
/// along the bottom, the original's panel at the right (the character page; the stats page on the
/// chain's pull between the flasks, as in the original; the rune tablet on the runes key), the
/// conversation in the original's look over the view, and the dragons on the bars (UWHudDragons).
/// The left command column stays as decoration (per user; only the combat mode is to work -
/// open). The modern parts - the heading strip, the minimap, the action bar, the bags' windows,
/// the modern panels, the backs - stay away.
///
/// GEOMETRY: a frame row is RowScale screen pixels (the screen's height over 200), a column
/// RowScale times the original's pixel proportion (UWModernHudArt.PixelAspectX); the columns put in
/// (Extra) fill the width. The elements take this as their size (UWModernLayout.Scale) and their
/// places from TryGetPlace (UWModernLayout.Place), in the ORIGINAL'S coordinates shifted by their
/// band's cuts (UWHudArt.ClassicWideShiftX), so they lie pixel for pixel on the frame. The camera
/// renders into the classic scheme's area (UWGameUI: x 50 to 226, rows 17 to 138), widened, and
/// the frame covers all of it but the hole.
///
/// THE SECOND GAME'S FRAME (UW2 plan stage U7 step 2, 2026-11-24): BYT.ARK block 4 cut by its own geometry
/// (UWClassicWideGeometry - the right block moves whole, the ledge's hollows spread a quarter each), the camera in its
/// view window at the original's angle (UWGameScreenUw2), its pieces at their places (the compass whole with the gem in
/// it, the rune hollow, the active spells at their slots by the spells' hollow, the flasks on their stone, the scroll
/// from its knobs, the pages at the panel), the gargoyle's eyes, the command bar drawn plain with the fight icon lit
/// and working as the first game's column, the flasks' and the chain's clicks by its rule (UWClickAreasUw2.FlaskAtUw2);
/// no dragons. THE PANEL SLIDES as the original's (step 2b, UWPanelTurn.Slides): the pages moved right by the slide's
/// columns (ApplySquash), the strip they leave in colour 1, the frame right of the panel laid over them so they end at
/// its edge, the chain's pictures on their frames. THE CONVERSATION as the first game's (step 3c, per user after a try at
/// 4:3): the frame stays wide, the original look's block over the view (UWConversationLook.Uw2Wide: a lower parchment,
/// the answers' scroll of its own), the frame's scroll empty under it.
/// </summary>
public class UWModernClassicFrame : MonoBehaviour
{
    public static UWModernClassicFrame Instance { get; private set; }

    /// <summary>The page in the frame's panel: the character page; the stats on the chain's pull;
    /// the rune tablet on the runes key (and back).</summary>
    public enum PageEnum
    {
        Inventory = 0,
        Stats = 1,
        Runes = 2
    }

    public static PageEnum Page => (PageEnum)msOTurn.Side;

    /// <summary>The page and the turn's steps (UWPanelTurn, the classic panel's rule; cleanup 5.9,
    /// 2026-10-20). Static as the page was: it outlives a frame built anew; a turn does not
    /// (Awake cuts it short, as a new frame's step started at rest).</summary>
    private static readonly UWPanelTurn msOTurn = new UWPanelTurn();

    /// <summary>The panel turns (eight steps, UWHudPanel's): the page shown is squeezed across
    /// (ApplySquash), the frame draws the black behind it, the edge and the chain.</summary>
    public static bool IsTurning => Instance != null && msOTurn.IsTurning;

    /// <summary>
    /// Squeezes a page's parts across about the panel's middle while the panel turns, as the
    /// classic scheme's pivot does - the page's content turns with it (per user's screenshot,
    /// 2026-10-10: the turning page was empty). The group's parts lie from its bottom left corner
    /// at the screen's; outside a turn the group stays as it is.
    /// </summary>
    public static void ApplySquash(RectTransform pOContent)
    {
        if (pOContent == null)
            return;

        // THE SECOND GAME'S SLIDE moves the page across instead (UW2 plan stage U7 step 2b).
        if (IsActive && Instance != null && msOTurn.IsTurning && msOTurn.Slides)
        {
            pOContent.localScale = Vector3.one;
            pOContent.anchoredPosition = new Vector2(Instance.miSlideColumns * ColumnScale, 0f);
            return;
        }

        float lfScale = IsActive && Instance != null && msOTurn.IsTurning ? Instance.mfSquash : 1f;
        float lfCentre = OffsetX + ((PanelX + Extra + (PanelWidth * 0.5f)) * ColumnScale);

        pOContent.localScale = new Vector3(lfScale, 1f, 1f);
        pOContent.anchoredPosition = new Vector2(lfCentre * (1f - lfScale), 0f);
    }

    /// <summary>Turns the frame's panel to a page (the rune bag: the tablet).</summary>
    public static void TurnTo(PageEnum pePage)
    {
        if (Instance != null && IsActive)
            Instance.fTurnTo(pePage);
    }

    private float mfSquash = 1f;

    /// <summary>The columns the page shown lies right of the panel while the second game's panel slides.</summary>
    private int miSlideColumns;

    /// <summary>The running game's cuts, hole and rows (UWClassicWideGeometry; the first game's without data).</summary>
    private static UWClassicWideGeometry Geo => UWClassicWideGeometry.Of(UWModernUi.Data != null ? UWModernUi.Data.Textures : null);

    /// <summary>The running game's classic screen (UWGameProfiles.LayoutOf, the first game's without data).</summary>
    private static IUWClassicLayout Layout => UWClassicLayouts.LayoutOf(UWModernUi.Data != null ? UWModernUi.Data.Textures : null);

    /// <summary>
    /// THIS FRAME'S OWN PER-GAME BRANCHES (cleanup plan 2 phase B step 9 left them): the places of the pieces, the
    /// spells' slots, the command bar, the panel's slide and the clicks are this engine component's own code per game,
    /// which goes into a host of its own per game with phase D; until then they ask the layout's game. What the core
    /// knows - the panel's slide - it asks the geometry for.
    /// </summary>
    private static bool fIsSecondGame => Layout.Game == UWGame.Uw2;

    /// <summary>The row the weapon's offsets count from (the first game's wTopOffset row, the second game's view's
    /// bottom edge).</summary>
    public static int WeaponRow => Geo.WeaponRow;

    /// <summary>Under the frame's picture: the weapon goes here, so the frame covers it below the hole.</summary>
    public Transform WeaponLayer { get; private set; }

    public static bool IsActive => UWModernLayout.Preset == UWModernLayout.PresetEnum.Classic;

    private const int FrameWidth = UWClassicLayout.Screen.Width;

    private const int FrameHeight = UWClassicLayout.Screen.Height;

    /// <summary>
    /// Screen pixels per frame row, and per frame column (the original's proportion). THE NARROW WINDOW (per user's
    /// screenshots, 2026-11-06: in a nearly square window the frame ran off at the right, where the classic scheme
    /// shrinks): the smaller of the height's and the width's share, so the original's 320 columns always fit; a
    /// frame that does not fill the height then stands in the middle, black above and below (OffsetY).
    /// </summary>
    public static float RowScale => Mathf.Min(Screen.height / (float)FrameHeight,
        Screen.width / (FrameWidth * UWModernHudArt.PixelAspectX));

    /// <summary>The screen pixels below the frame (and as many above it) when the width limits it (RowScale).</summary>
    public static float OffsetY => Mathf.Max(0f, (Screen.height - (FrameHeight * RowScale)) * 0.5f);

    /// <summary>The frame's top edge in screen pixels from the bottom - the screen's top unless the width limits it.</summary>
    public static float TopY => OffsetY + (FrameHeight * RowScale);

    public static float ColumnScale => RowScale * UWModernHudArt.PixelAspectX;

    /// <summary>The columns put in to fill the screen's width, and how many of them left of the
    /// middle (UWHudArt.BuildClassicWideFrame takes half). WITH THE HELP BESIDE IT (per user,
    /// 2026-10-21, as UWClassicWide does for the classic scheme) only as many as leave the help
    /// its full width at the right - set at once when the help opens and kept until it has
    /// closed, so the frame is built anew only then.</summary>
    public static int Extra
    {
        get
        {
            if (UWUserSettings.ClassicWide4By3)
                return 0;

            int liFull = Mathf.Max(0, Mathf.RoundToInt(Screen.width / ColumnScale) - FrameWidth);

            if (!HelpBeside)
                return liFull;

            return Mathf.Min(liFull, Mathf.Max(0, Mathf.FloorToInt((Screen.width - HelpWidth) / ColumnScale) - FrameWidth));
        }
    }

    /// <summary>
    /// THE FRAME AT 4:3 (per user, 2026-11-05, from a forum post: a player set the desktop to 4:3
    /// for it): with the preset's "4:3" in the game menu (UWUserSettings.ClassicWide4By3) no
    /// columns are put in and the frame stands in the screen's middle, black at both sides - the
    /// screen pixels it lies right of the screen's left edge. With the help beside it the frame
    /// slides to the left edge as the help opens (UWHelpLayout.Blend), so the help has the room at
    /// the right.
    /// </summary>
    public static float OffsetX
    {
        get
        {
            if (!UWUserSettings.ClassicWide4By3)
                return 0f;

            float lfCentre = Mathf.Max(0f, (Screen.width - (FrameWidth * ColumnScale)) * 0.5f);

            return HelpBeside ? lfCentre * (1f - UWHelpLayout.Blend) : lfCentre;
        }
    }

    /// <summary>The help's full width beside the frame, in screen pixels (UWHelpLayout.MaxWidthPerHeight).</summary>
    private static float HelpWidth => UWHelpLayout.MaxWidthPerHeight * Screen.height;

    /// <summary>The help window lies beside the frame instead of over it: open or still closing,
    /// and room for at least UWHelpLayout.MinSideWidth beside the original's 320 columns.</summary>
    public static bool HelpBeside => IsActive && (UWHelpLayout.IsOpen || UWHelpLayout.Blend > 0f)
        && Screen.width - (FrameWidth * ColumnScale) >= UWHelpLayout.MinSideWidth * RowScale;

    /// <summary>The frame's right edge in screen pixels - the help lies from there on.</summary>
    public static float RightEdge => OffsetX + ((FrameWidth + Extra) * ColumnScale);

    public static int Left => Extra / 2;

    /// <summary>The camera's area, the classic scheme's widened (UWViewportCamera.Apply).</summary>
    public static Rect CameraRect => fSpan(Geo.CameraLeft, Geo.CameraTop, Geo.CameraRight, Geo.CameraBottom);

    /// <summary>The view's hole in the frame: what the player sees of the world.</summary>
    public static Rect Hole => fSpan(Geo.Hole.X, Geo.Hole.Y, Geo.Hole.X + Geo.Hole.Width, Geo.Hole.Y + Geo.Hole.Height);

    /// <summary>Where the locked pointer aims: the view's straight ahead - the screen's middle without
    /// the frame. With it the original's projection centre (UWViewportCamera.fToProjectionCentre;
    /// since 2026-11-05), two rows above the camera area's middle, in its middle across.</summary>
    public static Vector2 ViewCentre => IsActive
        ? new Vector2(CameraRect.center.x, TopY - (Geo.ProjectionCentreRow * RowScale))
        : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

    /// <summary>The panel (PANELS.GR 0 to 2, 83 x 114) and its edge picture (3), the chain's
    /// pictures (CHAINS.GR 0 to 7 between the flasks, 8 to 15 the short one above the panel) - as
    /// UWHudPanel.</summary>
    private const int PanelX = UWClassicLayout.Panel.Left;

    private const int PanelY = UWClassicLayout.Panel.Top;

    private const int PanelWidth = UWClassicLayout.Panel.Width;

    private const int PanelHeight = UWClassicLayout.Panel.Height;

    private const int ChainX = UWClassicLayout.Panel.ChainLeft;

    private const int ChainY = UWClassicLayout.Panel.ChainTop;

    private const int ShortChainY = UWClassicLayout.Panel.ShortChainTop;

    private const int ChainFrames = UWClassicLayout.Panel.ChainFrames;

    private const int ShortChainFirst = UWClassicLayout.Panel.ShortChainFirstFrame;

    /// <summary>How far the active spells' row moves right on the widened left stone, at most.</summary>
    private const int SpellsRight = 24;

    /// <summary>The gargoyle's eyes (EYES.GR, 20 x 3) on its head in MAIN.BYT (UWHudArt: the head at
    /// 126/0, the eyes two columns in and three rows down).</summary>
    private const int EyesX = UWClassicLayout.Frame.GargoyleHeadLeft + UWHudArt.EyesLeftInBrand;

    private const int EyesY = UWHudArt.EyesTopInBrand;

    /// <summary>The flask pictures' rows (UWFlasks, 24 x 33), under the panel at row 125 (UWGameUI).</summary>
    private const int FlaskTop = UWClassicLayout.Flasks.Top;

    private const int FlaskRows = UWClassicLayout.Flasks.Rows;

    private Canvas mOCanvas;

    private RawImage mOImage;

    /// <summary>The black right of the frame while it is narrowed for the help or kept at 4:3.</summary>
    private Image mOGap;

    /// <summary>The black left of the frame kept at 4:3 (OffsetX).</summary>
    private Image mOLeftGap;

    /// <summary>The black below and above the frame in a narrow window (OffsetY).</summary>
    private Image mOBottomGap;

    private Image mOTopGap;

    private RectTransform mODragonSpace;

    private UWHudDragons mODragons;

    /// <summary>The frame, built for the width and the colours (UWVersionedTexture).</summary>
    private readonly UWVersionedTexture mOTexture = new UWVersionedTexture();

    private UWClassicWideBuilder.ClassicWideFrame mOFrame;

    private int miExtra = -1;

    // The panel's turn: when the next step comes (the steps are msOTurn's).
    private float mfStepAt;

    private RawImage mOPanelBlack;

    private RawImage mOPanelPage;

    private RawImage mOPanelEdge;

    private RawImage mOChainBlack;

    private RawImage mOChain;

    private RawImage mOShortChainBlack;

    private RawImage mOShortChain;

    private Texture2D[] mOPages;

    private Texture2D mOEdgeTexture;

    private Texture2D[] mOChainTextures;

    private Texture2D[] mOShortChainTextures;

    /// <summary>The widened frame's picture (the scroll builds its paper from its bottom rows).</summary>
    public UWPicture Picture => mOFrame != null ? mOFrame.Picture : null;

    public void Init()
    {
    }

    private void Awake()
    {
        Instance = this;
        msOTurn.Cancel();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ------------------------------------------------- Places

    /// <summary>An original column's left edge on the screen, shifted by its band's cuts.</summary>
    private static float fX(int piX, int piY)
    {
        return OffsetX + ((piX + Geo.ShiftX(piX, piY, Extra)) * ColumnScale);
    }

    /// <summary>The screen y (from the bottom) of an original row's top edge.</summary>
    private static float fTop(int piRow)
    {
        return TopY - (piRow * RowScale);
    }

    /// <summary>From the original's column piX0 to the column before piX1, rows piY0 to the row
    /// before piY1, both ends shifted by their band - the columns put in at a cut on its left edge inside it (the
    /// second game's view cuts at its window's edge, x 16: the left edge moved with the window and the camera left the
    /// columns put in black; per user's screenshot, UW2 plan stage U7 step 2a). The first game's spans start left of
    /// their cuts: the same there.</summary>
    private static Rect fSpan(int piX0, int piY0, int piX1, int piY1)
    {
        float lfLeft = OffsetX + ((piX0 + Geo.ShiftX(piX0 - 1, piY0, Extra)) * ColumnScale);
        float lfRight = OffsetX + ((piX1 + Geo.ShiftX(piX1, piY0, Extra)) * ColumnScale);

        return new Rect(lfLeft, fTop(piY1), lfRight - lfLeft, (piY1 - piY0) * RowScale);
    }

    /// <summary>A part's rect of its default size with its top left at an original pixel.</summary>
    private static Rect fAt(int piX, int piTop, Rect pODefault)
    {
        return new Rect(fX(piX, piTop), fTop(piTop) - pODefault.height, pODefault.width, pODefault.height);
    }

    /// <summary>
    /// Where a part goes in the frame (UWModernLayout.Place), its size kept: the pieces at the
    /// places they were cut from, the panel's pages at the panel, the active spells' row ending at
    /// x 100 on the left stone, row 138 (the original's first slot at x 84 to 99), the message
    /// scroll along the bottom, the conversation block over the view as CONV.BYT lies (x 43, the
    /// view's middle). The parts not named stay away in this preset (UWModernLayout).
    /// </summary>
    public static bool TryGetPlace(UWModernLayout.ElementEnum peElement, Rect pODefault, out Rect pOPlace)
    {
        pOPlace = pODefault;

        if (!IsActive)
            return false;

        if (fIsSecondGame)
            return fTryGetPlaceUw2(peElement, pODefault, out pOPlace);

        switch (peElement)
        {
            case UWModernLayout.ElementEnum.Compass:
            {
                // The original's disc and needle pictures' box (UWHudCompass.BuildComposite).
                Vector2Int lOCorner = UWHudCompass.CompositeCorner();

                pOPlace = fAt(lOCorner.x, lOCorner.y, pODefault);
                return true;
            }

            case UWModernLayout.ElementEnum.PowerGem:
                pOPlace = fAt(UWHudArt.GemStandX, UWHudArt.GemStandY, pODefault);
                return true;

            case UWModernLayout.ElementEnum.HealthFlask:
            case UWModernLayout.ElementEnum.ManaFlask:
            {
                // The part's rect stands on the flask's bottom (its value above it, hidden here).
                int liX = peElement == UWModernLayout.ElementEnum.HealthFlask ? 248 : 284;

                pOPlace = new Rect(fX(liX, FlaskTop), fTop(FlaskTop + FlaskRows), pODefault.width, pODefault.height);
                return true;
            }

            case UWModernLayout.ElementEnum.RuneHollow:
            {
                // At the hollow's own place, without an outline here (UWModernClassicPlus.
                // RuneHollowOutline; until 2026-11-05 the own layout's outline showed as a black rim).
                // Off the hollow's own column, not the outline's: the cut at 173 lies right before the
                // hollow, and column 172 would move only half as far (per user's screenshot,
                // 2026-10-10: the hollow stood left of the frame's).
                pOPlace = fAt(UWHudArt.RuneHollowX, UWHudArt.RuneHollowY, pODefault);
                return true;
            }

            case UWModernLayout.ElementEnum.Spells:
            {
                // The row ends at the original's first slot's right edge (x 86 + 16, row 136; until
                // 2026-11-14 at 100, row 138), up to SpellsRight columns further right as the stone
                // widens, so three icons clear the left dragon's head (x 36 to 72; per user's
                // screenshot, 2026-10-10: "the active spells a little further right"). The icons
                // themselves go to their slots (TryGetSpellIcon).
                float lfRight = OffsetX + ((UWClassicLayout.ActiveSpells.Right + SpellIconWidth + Mathf.Min(Left, SpellsRight)) * ColumnScale);

                pOPlace = new Rect(lfRight - pODefault.width, fTop(UWClassicLayout.ActiveSpells.Top) - pODefault.height, pODefault.width, pODefault.height);
                return true;
            }

            case UWModernLayout.ElementEnum.Messages:
                pOPlace = new Rect(OffsetX, fTop(FrameHeight), pODefault.width, pODefault.height);
                return true;

            case UWModernLayout.ElementEnum.StatsPanel:
            case UWModernLayout.ElementEnum.RuneTablet:
            case UWModernLayout.ElementEnum.CharacterPage:
                pOPlace = fAt(236, 7, pODefault);
                return true;

            case UWModernLayout.ElementEnum.Conversation:
                pOPlace = new Rect(OffsetX + ((43 + Left) * ColumnScale), TopY - pODefault.height, pODefault.width, pODefault.height);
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
    private static bool fTryGetPlaceUw2(UWModernLayout.ElementEnum peElement, Rect pODefault, out Rect pOPlace)
    {
        pOPlace = pODefault;

        switch (peElement)
        {
            case UWModernLayout.ElementEnum.Compass:
            {
                UWRectInt lOBox = fCompassBoxUw2();

                pOPlace = fAt(lOBox.X, lOBox.Y, pODefault);
                return true;
            }

            case UWModernLayout.ElementEnum.HealthFlask:
            case UWModernLayout.ElementEnum.ManaFlask:
            {
                // The part's rect stands on the picture's bottom (the stone strip under the stand is its foot).
                int liX = peElement == UWModernLayout.ElementEnum.HealthFlask ? UWClassicLayoutUw2.Flasks.HealthLeft : UWClassicLayoutUw2.Flasks.ManaLeft;
                Texture2D lOFlask = UWModernUi.Session != null ? UWModernUi.Session.Art.HealthFlask : null;
                int liRows = lOFlask != null ? lOFlask.height : 0;

                pOPlace = new Rect(fX(liX, UWClassicLayoutUw2.Flasks.Top), fTop(UWClassicLayoutUw2.Flasks.Top + liRows), pODefault.width, pODefault.height);
                return true;
            }

            case UWModernLayout.ElementEnum.RuneHollow:
                pOPlace = fAt(UWClassicLayoutUw2.RuneHollow.Left, UWClassicLayoutUw2.RuneHollow.Top, pODefault);
                return true;

            case UWModernLayout.ElementEnum.Spells:
            {
                float lfRight = OffsetX + ((UWClassicLayoutUw2.Runes.SpellX[0] + SpellIconWidth + fSpellShiftUw2) * ColumnScale);

                pOPlace = new Rect(lfRight - pODefault.width, fTop(fSpellTopUw2) - pODefault.height, pODefault.width, pODefault.height);
                return true;
            }

            case UWModernLayout.ElementEnum.Messages:
                pOPlace = new Rect(fX(UWClassicLayoutUw2.ScrollPicture.Left, UWClassicLayoutUw2.ScrollPicture.Top), fTop(FrameHeight),
                    pODefault.width, pODefault.height);
                return true;

            case UWModernLayout.ElementEnum.StatsPanel:
            case UWModernLayout.ElementEnum.RuneTablet:
            case UWModernLayout.ElementEnum.CharacterPage:
                pOPlace = fAt(UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, pODefault);
                return true;

            case UWModernLayout.ElementEnum.Conversation:
            {
                // AS THE FIRST GAME'S BLOCK (per user 2026-11-24, after a try at 4:3): from screen 2's own top-left corner moved
                // with the view's middle (half the columns put in), at the frame's top - over the view, the frame's scroll empty.
                pOPlace = new Rect(OffsetX + (Left * ColumnScale), TopY - pODefault.height, pODefault.width, pODefault.height);
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary>The second game's compass box (UWCompassDiscBuilder.Uw2CompassBox), kept for the textures it was
    /// measured on.</summary>
    private static UWRectInt fCompassBoxUw2()
    {
        UWTextures lOTextures = UWModernUi.Data != null ? UWModernUi.Data.Textures : null;

        if (lOTextures != msOCompassBoxTextures)
        {
            msOCompassBox = UWCompassDiscBuilder.Uw2CompassBox(lOTextures);
            msOCompassBoxTextures = lOTextures;
        }

        return msOCompassBox;
    }

    private static UWTextures msOCompassBoxTextures;

    private static UWRectInt msOCompassBox;

    /// <summary>The second game's active spells move with its spells' hollow (the ledge's first quarter), and their
    /// top row is spell_y's (199 - 0x37; the icons reach above the hollow, as on the frame).</summary>
    private static int fSpellShiftUw2 => Geo.ShiftX(UWClassicLayoutUw2.SpellHollow.Left, UWClassicLayoutUw2.SpellHollow.Top, Extra);

    private static int fSpellTopUw2 => FrameHeight - 1 - UWClassicLayoutUw2.Runes.SpellY;

    /// <summary>The original's spell sprite's width (PANELS.C active_spells, 16 x 18).</summary>
    private const int SpellIconWidth = 16;

    /// <summary>
    /// AN ACTIVE SPELL'S ICON AT THE ORIGINAL'S SLOT (per user 2026-11-14: in the modern scheme with
    /// the classic frame they sat slightly off): the first at the right, x 86, 69 and 52, row 136
    /// (UWClassicLayout.ActiveSpells, PANELS.C spell_x), moved right with the row on a widened
    /// stone (SpellsRight), in screen pixels from the bottom. False outside this preset.
    /// </summary>
    public static bool TryGetSpellIcon(int piSlot, int piWidth, int piHeight, out Rect pORect)
    {
        pORect = Rect.zero;

        if (!IsActive || piSlot < 0)
            return false;

        // The second game's slots (spell_x, the first at the right), moved with its spells' hollow.
        if (fIsSecondGame)
        {
            if (piSlot >= UWClassicLayoutUw2.Runes.SpellX.Length)
                return false;

            pORect = new Rect(OffsetX + ((UWClassicLayoutUw2.Runes.SpellX[piSlot] + fSpellShiftUw2) * ColumnScale),
                fTop(fSpellTopUw2) - (piHeight * RowScale), piWidth * ColumnScale, piHeight * RowScale);
            return true;
        }

        int liX = UWClassicLayout.ActiveSpells.Right - (piSlot * UWClassicLayout.ActiveSpells.Pitch) + Mathf.Min(Left, SpellsRight);

        pORect = new Rect(OffsetX + (liX * ColumnScale), fTop(UWClassicLayout.ActiveSpells.Top) - (piHeight * RowScale),
            piWidth * ColumnScale, piHeight * RowScale);
        return true;
    }

    /// <summary>Whether a screen point lies on the frame, not in its hole: no click goes into the
    /// world there (UWModernUi.IsOverUi).</summary>
    public bool IsOverFrame(Vector2 pOPointer)
    {
        return IsActive && mOCanvas != null && mOCanvas.enabled && !Hole.Contains(pOPointer);
    }

    // ------------------------------------------------- Drawing

    /// <summary>The dragons' canvas of their own - it draws even with the frame's switched off,
    /// so it is switched with it (per user's screenshots, 2026-10-10: the dragons stayed in the
    /// Modern and Custom presets after Classic Wide had been chosen).</summary>
    private Canvas mODragonCanvas;

    private void fSetShown(bool pbShown)
    {
        if (mOCanvas != null && mOCanvas.enabled != pbShown)
            mOCanvas.enabled = pbShown;

        if (mODragonCanvas != null && mODragonCanvas.enabled != pbShown)
            mODragonCanvas.enabled = pbShown;

        // The slide's cover is a canvas of its own as well: off with the frame (it shows only while sliding).
        if (!pbShown && mOSlideCoverCanvas != null)
            mOSlideCoverCanvas.enabled = false;
    }

    /// <summary>Once a frame from UWModernHud: shown with the HUD and in a conversation (the
    /// original keeps its frame there).</summary>
    public void Tick(bool pbShown)
    {
        if (!pbShown || !IsActive || UWModernUi.Session == null || UWModernUi.Data == null)
        {
            fSetShown(false);
            return;
        }

        if (mOCanvas == null)
            fBuild();

        fEnsureTexture();

        if (mOTexture.Texture == null)
        {
            fSetShown(false);
            return;
        }

        fSetShown(true);

        RectTransform lORect = mOImage.rectTransform;
        float lfOffset = OffsetX;

        float lfOffsetY = OffsetY;

        lORect.anchoredPosition = new Vector2(lfOffset, lfOffsetY);
        lORect.sizeDelta = new Vector2((FrameWidth + Extra) * ColumnScale, FrameHeight * RowScale);

        // Black below and above a frame the width limits (OffsetY).
        mOBottomGap.enabled = lfOffsetY > 0.5f;
        mOTopGap.enabled = mOBottomGap.enabled;

        if (mOBottomGap.enabled)
        {
            UWUiKit.SetRect(mOBottomGap.rectTransform, 0f, 0f, Screen.width, lfOffsetY);
            UWUiKit.SetRect(mOTopGap.rectTransform, 0f, TopY, Screen.width, Screen.height - TopY);
        }

        // Black right of a frame narrowed for the help or kept at 4:3, and left of it at 4:3: the
        // camera draws only into the hole.
        float lfGap = Screen.width - RightEdge;

        mOGap.enabled = lfGap > 0.5f;

        if (mOGap.enabled)
            UWUiKit.SetRect(mOGap.rectTransform, RightEdge, 0f, lfGap, Screen.height);

        mOLeftGap.enabled = lfOffset > 0.5f;

        if (mOLeftGap.enabled)
            UWUiKit.SetRect(mOLeftGap.rectTransform, 0f, 0f, lfOffset, Screen.height);

        // The dragons in the frame's own pixels: their pictures sized in them, the space scaled.
        mODragonSpace.localScale = new Vector3(ColumnScale, RowScale, 1f);
        mODragonSpace.anchoredPosition = new Vector2(lfOffset, -lfOffsetY);

        if (mODragons != null && !UWModernUi.IsMapOpen && !UWModernUi.IsConversationOpen)
            mODragons.Tick();

        // In a conversation the dragons go under it (GitHub issue 15: at 4:3 their heads covered the answers).
        int liDragonOrder = UWModernUi.IsConversationOpen ? UWUiSorting.ClassicWideDragonsTalking : UWUiSorting.ClassicWideDragons;

        if (mODragonCanvas != null && mODragonCanvas.sortingOrder != liDragonOrder)
            mODragonCanvas.sortingOrder = liDragonOrder;

        fHoldForConversation();
        fUpdateInput();
        fUpdateTurn();
        fUpdateFightIcon();
    }

    /// <summary>The fight icon lit (LFTI.GR 9 at 8/80, UWHudCommands) while the weapon is drawn,
    /// however it was drawn; the idle one is the frame's own.</summary>
    private void fUpdateFightIcon()
    {
        if (fIsSecondGame)
        {
            fUpdateCommandBarUw2();
            return;
        }

        bool lbLit = UWModernUi.Session != null && UWModernUi.Session.World.IsFightMode;

        if (lbLit && mOFightLit == null)
            mOFightLit = fPicture(UWTexture.TextureTypes.LFTI, FightLitArt);

        if (!lbLit || mOFightLit == null)
        {
            mOFightIcon.enabled = false;
            return;
        }

        fPlace(mOFightIcon, mOFightLit, FightX, FightY, mOFightLit.width, mOFightLit.height);
    }

    private const int FightLitArt = 9;

    private const int FightX = 8;

    private const int FightY = 80;

    private RawImage mOFightIcon;

    private Texture2D mOFightLit;

    /// <summary>
    /// THE SECOND GAME'S COMMAND BAR (UW2 plan stage U7 step 2; per user the same day, decoration as the first game's
    /// column): the frame leaves its place black, so the bar is drawn plain (OPTB.GR 0 at 0xF3, row 171) with the right
    /// block, and while the weapon is drawn the fight icon lit over it (OPTB.GR 1's first icon, 26 x 15, as
    /// new_IconSelect copies it).
    /// </summary>
    private void fUpdateCommandBarUw2()
    {
        if (mOCommandBarPlain == null)
            mOCommandBarPlain = fOpaquePicture(UWTexture.TextureTypes.OPTB, 0, null);

        int liX = UWClassicLayoutUw2.Commands.Left + Geo.ShiftX(UWClassicLayoutUw2.Commands.Left, UWClassicLayoutUw2.Commands.Top, Extra);

        if (mOCommandBarPlain != null)
            fPlace(mOCommandBar, mOCommandBarPlain, liX, UWClassicLayoutUw2.Commands.Top, mOCommandBarPlain.width, mOCommandBarPlain.height);
        else
            mOCommandBar.enabled = false;

        bool lbLit = UWModernUi.Session != null && UWModernUi.Session.World.IsFightMode;

        if (lbLit && mOFightLit == null)
            mOFightLit = fOpaquePicture(UWTexture.TextureTypes.OPTB, 1,
                new UWRectInt(0, 0, UWClassicLayoutUw2.Commands.IconWidth, UWClassicLayoutUw2.Commands.IconHeight));

        if (!lbLit || mOFightLit == null)
        {
            mOFightIcon.enabled = false;
            return;
        }

        fPlace(mOFightIcon, mOFightLit, liX, UWClassicLayoutUw2.Commands.Top, mOFightLit.width, mOFightLit.height);
    }

    private RawImage mOCommandBar;

    private Texture2D mOCommandBarPlain;

    /// <summary>A picture of the game's files whole and opaque (the second game's (0, 0, 4) black stays), cut to a
    /// rect when given, or null.</summary>
    private Texture2D fOpaquePicture(UWTexture.TextureTypes peType, int piIndex, UWRectInt? pOCut)
    {
        UWTexture lOSource = fFind(peType, piIndex);

        if (lOSource == null || lOSource.Width <= 0 || lOSource.Height <= 0)
            return null;

        UWPicture lOPicture = UWPicture.FromOpaque(lOSource);

        if (pOCut.HasValue)
            lOPicture = lOPicture.Crop(pOCut.Value);

        return UWTextureFactory.FromPicture(lOPicture, UWModernUi.Filter, "UWModernClassicFrame " + peType + " " + piIndex);
    }

    private void fBuild()
    {
        // Under the HUD's parts (40) and the conversation (39).
        mOCanvas = UWUiKit.CreateOverlayCanvas(transform, "Classic wide frame", UWUiSorting.ClassicWideFrame);

        // The weapon's layer first, so the frame lies over it.
        WeaponLayer = UWUiKit.CreateStretchedGroup(mOCanvas.transform, "Weapon layer");

        mOImage = UWUiKit.CreateRawImage(mOCanvas.transform, "Frame", true);
        UWPixelArtUI.Apply(mOImage);

        mOGap = UWUiKit.CreateImage(mOCanvas.transform, "Help gap", Color.black);
        mOGap.raycastTarget = false;

        mOLeftGap = UWUiKit.CreateImage(mOCanvas.transform, "Left gap", Color.black);
        mOLeftGap.raycastTarget = false;

        mOBottomGap = UWUiKit.CreateImage(mOCanvas.transform, "Bottom gap", Color.black);
        mOBottomGap.raycastTarget = false;

        mOTopGap = UWUiKit.CreateImage(mOCanvas.transform, "Top gap", Color.black);
        mOTopGap.raycastTarget = false;

        // The dragons over the parts (the rune hollow lies under the right one's head, per user,
        // 2026-10-10): a canvas of their own above the HUD's.
        mODragonCanvas = UWUiKit.CreateLayerCanvas(mOCanvas.transform, "Dragons", UWUiSorting.ClassicWideDragons);

        mODragonSpace = (RectTransform)mODragonCanvas.transform;
        mODragonSpace.anchorMin = UWUiKit.TopLeft;
        mODragonSpace.anchorMax = UWUiKit.TopLeft;
        mODragonSpace.pivot = UWUiKit.TopLeft;
        mODragonSpace.sizeDelta = Vector2.zero;

        // The turn's pictures in a space of their own, in the frame's pixels as the dragons'.
        mOTurnSpace = UWUiKit.CreateGroup(mOCanvas.transform, "Panel turn", UWUiKit.TopLeft);
        mOTurnSpace.sizeDelta = Vector2.zero;

        mOPanelBlack = fTurnImage("Panel black", new Vector2(0f, 1f), Color.black);
        mOPanelPage = fTurnImage("Panel page", new Vector2(0.5f, 1f), Color.white);
        mOPanelEdge = fTurnImage("Panel edge", new Vector2(0.5f, 1f), Color.white);
        mOChainBlack = fTurnImage("Chain black", new Vector2(0f, 1f), Color.black);
        mOChain = fTurnImage("Chain", new Vector2(0f, 1f), Color.white);
        mOShortChainBlack = fTurnImage("Short chain black", new Vector2(0f, 1f), Color.black);
        mOShortChain = fTurnImage("Short chain", new Vector2(0f, 1f), Color.white);
        mOCommandBar = fTurnImage("Command bar", new Vector2(0f, 1f), Color.white);
        mOCommandBar.enabled = false;

        // Over the pages while the second game's panel slides (fUpdateSlideUw2): the frame right of the panel.
        mOSlideCoverCanvas = UWUiKit.CreateLayerCanvas(mOCanvas.transform, "Slide cover", UWUiSorting.ClassicWideSlideCover);
        UWUiKit.Stretch((RectTransform)mOSlideCoverCanvas.transform);
        mOSlideCover = UWUiKit.CreateRawImage(mOSlideCoverCanvas.transform, "Frame right of the panel", true);
        UWPixelArtUI.Apply(mOSlideCover);
        mOSlideCover.raycastTarget = false;
        mOSlideCoverGap = UWUiKit.CreateImage(mOSlideCoverCanvas.transform, "Black right of the frame", Color.black);
        mOSlideCoverGap.raycastTarget = false;
        mOSlideCoverCanvas.enabled = false;
        mOFightIcon = fTurnImage("Fight icon", new Vector2(0f, 1f), Color.white);
    }

    private RectTransform mOTurnSpace;

    private RawImage fTurnImage(string psName, Vector2 pOPivot, Color pOColour)
    {
        RawImage lOImage = UWUiKit.CreateRawImage(mOTurnSpace, psName, UWUiKit.TopLeft, pOPivot);
        lOImage.color = pOColour;
        UWPixelArtUI.Apply(lOImage);

        return lOImage;
    }

    /// <summary>A picture of the game's files as a texture (rows bottom-up), or null.</summary>
    private Texture2D fPicture(UWTexture.TextureTypes peType, int piIndex)
    {
        UWTexture lOSource = fFind(peType, piIndex);

        if (lOSource == null || lOSource.Width <= 0 || lOSource.Height <= 0)
            return null;

        return UWTextureFactory.FromTexture(lOSource, UWModernUi.Filter, "UWModernClassicFrame " + peType + " " + piIndex,
            TextureWrapMode.Clamp);
    }

    /// <summary>A picture of the game's files, or null (UWTextures.Find; no data, no picture).</summary>
    private static UWTexture fFind(UWTexture.TextureTypes peType, int piIndex)
    {
        return UWModernUi.Data != null && UWModernUi.Data.Textures != null ? UWModernUi.Data.Textures.Find(peType, piIndex) : null;
    }

    private void fEnsureTurnArt()
    {
        if (mOPages != null)
            return;

        mOPages = new[] { fPicture(UWTexture.TextureTypes.PANELS, 0), fPicture(UWTexture.TextureTypes.PANELS, 2), fPicture(UWTexture.TextureTypes.PANELS, 1) };
        mOEdgeTexture = fPicture(UWTexture.TextureTypes.PANELS, 3);
        mOChainTextures = new Texture2D[ChainFrames];
        mOShortChainTextures = new Texture2D[ChainFrames];

        for (int liFrame = 0; liFrame < ChainFrames; liFrame++)
        {
            mOChainTextures[liFrame] = fPicture(UWTexture.TextureTypes.CHAINS, liFrame);
            mOShortChainTextures[liFrame] = fPicture(UWTexture.TextureTypes.CHAINS, ShortChainFirst + liFrame);
        }
    }

    /// <summary>
    /// THE INVENTORY SHOWS DURING A CONVERSATION, as on the classic panel (UWHudPanel, per user on
    /// the original, 2026-09-18): the stats page or the rune tablet gives way to the character
    /// page without a turn, a turn under way is cut short, and afterwards the page from before is
    /// back. Per user, 2026-10-20: in a conversation one cannot turn the panel or open the rune
    /// bag, so the inventory must show for the trade; this frame used to keep whatever page was up.
    /// The hold is UWPanelTurn's, the classic panel's.
    /// </summary>
    private void fHoldForConversation()
    {
        if (UWModernUi.IsConversationOpen)
        {
            if (msOTurn.HoldForConversation().TurnCut)
            {
                mfSquash = 1f;
                miSlideColumns = 0;
            }

            return;
        }

        msOTurn.ReleaseAfterConversation();
    }

    /// <summary>Starts the panel's turn to a page, as the original's chain does (UWHudPanel).</summary>
    private void fTurnTo(PageEnum pePage)
    {
        // The second game's panel slides (UWPanelTurn.Slides), the first game's turns.
        if (!msOTurn.IsTurning)
            msOTurn.Slides = Geo.PanelSlides;

        if (!msOTurn.Begin((UWPanelTurn.SideEnum)pePage))
            return;

        mfStepAt = Time.unscaledTime;
    }

    /// <summary>
    /// THE PANEL'S TURN (per user's screenshot, 2026-10-10: the chain's pull had no animation),
    /// as the classic scheme's (UWHudPanel.fUpdatePanelRotation): eight steps of
    /// UWClassicLayout.Panel.TurnStepSeconds, the page's width the cosine over 180 degrees, in the middle
    /// step the panel's edge picture and the page turned; the chain turns along in its own
    /// pictures. Under the turning page the panel's place is black (the frame has the inventory's
    /// circles baked in). The pages themselves hide meanwhile (IsTurning).
    /// </summary>
    private void fUpdateTurn()
    {
        mOTurnSpace.localScale = new Vector3(ColumnScale, RowScale, 1f);
        mOTurnSpace.anchoredPosition = new Vector2(OffsetX, -OffsetY);

        // THE SECOND GAME'S PANEL SLIDES (UW2 plan stage U7 step 2b).
        if (fIsSecondGame)
        {
            fUpdateSlideUw2();
            return;
        }

        if (!msOTurn.IsTurning)
        {
            mOPanelBlack.enabled = false;
            mOPanelPage.enabled = false;
            mOPanelEdge.enabled = false;
            mOChainBlack.enabled = false;
            mOChain.enabled = false;
            mOShortChainBlack.enabled = false;
            mOShortChain.enabled = false;
            return;
        }

        fEnsureTurnArt();

        if (Time.unscaledTime >= mfStepAt)
        {
            // The step's picture and the page's flip on the edge step: UWPanelTurn.Advance.
            UWPanelTurn.Frame lOFrame = msOTurn.Advance();

            if (lOFrame.Finished)
            {
                mfSquash = 1f;
                fUpdateTurn();
                return;
            }

            mfStepAt = Time.unscaledTime + UWClassicLayout.Panel.TurnStepSeconds;

            bool lbEdge = lOFrame.OnEdge;
            float lfX = PanelX + Extra;

            // The page itself is squeezed (ApplySquash); on its edge it is gone.
            mfSquash = lOFrame.Scale;

            fPlace(mOPanelBlack, null, lfX, PanelY, PanelWidth, PanelHeight);
            mOPanelPage.enabled = false;

            fPlace(mOPanelEdge, mOEdgeTexture, lfX + (PanelWidth * 0.5f), PanelY, mOEdgeTexture != null ? mOEdgeTexture.width : 0f,
                mOEdgeTexture != null ? mOEdgeTexture.height : 0f);
            mOPanelEdge.enabled = lbEdge && mOEdgeTexture != null;

            fPlaceChain(mOChainBlack, mOChain, mOChainTextures[lOFrame.ChainFrame], ChainX + Extra, ChainY);
            fPlaceChain(mOShortChainBlack, mOShortChain, mOShortChainTextures[lOFrame.ChainFrame], ChainX + Extra, ShortChainY);
        }
    }

    /// <summary>
    /// THE SECOND GAME'S PANEL SLIDE (do_panel_frame, UWPanelTurn.Slides; UW2 plan stage U7 step 2b): a frame each
    /// PanelSlide.FrameSeconds on the unscaled clock, the first at once; the page shown moved by the frame's columns
    /// (ApplySquash), under it the panel's place in colour 1 (the strip the page leaves), over it the frame right of the
    /// panel and black to the screen's edge (the original's page ends at the panel's edge); the chain's picture of the
    /// last frame that drew one, kept after the slide as the classic screen keeps it.
    /// </summary>
    private void fUpdateSlideUw2()
    {
        mOPanelEdge.enabled = false;
        mOChainBlack.enabled = false;
        mOShortChainBlack.enabled = false;
        mOShortChain.enabled = false;

        if (msOTurn.IsTurning && Time.unscaledTime >= mfStepAt)
        {
            fEnsureSlideArtUw2();

            UWPanelTurn.Frame lOFrame = msOTurn.Advance();

            if (lOFrame.Finished)
                miSlideColumns = 0;
            else
            {
                mfStepAt = Time.unscaledTime + UWClassicLayoutUw2.PanelSlide.FrameSeconds;
                miSlideColumns = lOFrame.Offset;

                if (lOFrame.ChainFrame >= 0 && lOFrame.ChainFrame < mOSlideChains.Length)
                    mOSlideChain = mOSlideChains[lOFrame.ChainFrame];
            }
        }

        mfSquash = 1f;

        int liShift = Geo.ShiftX(UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, Extra);
        bool lbSliding = msOTurn.IsTurning;

        if (mOSlideChain != null)
            fPlace(mOChain, mOSlideChain, UWClassicLayoutUw2.PanelSlide.ChainLeft + liShift, UWClassicLayoutUw2.PanelSlide.ChainTop,
                mOSlideChain.width, mOSlideChain.height);
        else
            mOChain.enabled = false;

        if (!lbSliding)
        {
            mOPanelBlack.enabled = false;
            mOPanelPage.enabled = false;
            mOSlideCoverCanvas.enabled = false;
            return;
        }

        // The panel's place in colour 1 under the page.
        mOPanelBlack.color = fPaletteColour(UWClassicLayoutUw2.PanelSlide.StripColour);
        fPlace(mOPanelBlack, null, UWClassicLayoutUw2.Panel.Left + liShift, UWClassicLayoutUw2.Panel.Top, miSlidePageWidth, miSlidePageHeight);
        mOPanelPage.enabled = false;

        // The frame right of the panel over the page, and black on to the screen's edge.
        int liRight = UWClassicLayoutUw2.Panel.Left + miSlidePageWidth;
        int liTop = UWClassicLayoutUw2.Panel.Top;
        int liWidth = FrameWidth + Extra;
        float lfLeft = fX(liRight, liTop);
        float lfBottom = fTop(liTop + miSlidePageHeight);

        mOSlideCoverCanvas.enabled = true;
        mOSlideCover.texture = mOImage.texture;
        mOSlideCover.uvRect = new Rect((liRight + liShift) / (float)liWidth, (FrameHeight - liTop - miSlidePageHeight) / (float)FrameHeight,
            (liWidth - liRight - liShift) / (float)liWidth, miSlidePageHeight / (float)FrameHeight);
        UWUiKit.SetRect(mOSlideCover.rectTransform, lfLeft, lfBottom, RightEdge - lfLeft, miSlidePageHeight * RowScale);
        UWUiKit.SetRect(mOSlideCoverGap.rectTransform, RightEdge, lfBottom, Mathf.Max(0f, Screen.width - RightEdge), miSlidePageHeight * RowScale);
    }

    /// <summary>The slide's pictures: CHAINS.GR 0 to 3 opaque, the page's size (PANELS.GR 0).</summary>
    private void fEnsureSlideArtUw2()
    {
        if (mOSlideChains != null)
            return;

        mOSlideChains = new Texture2D[UWClassicLayoutUw2.PanelSlide.ChainFrames.Length];

        for (int liAt = 0; liAt < mOSlideChains.Length; liAt++)
            mOSlideChains[liAt] = fOpaquePicture(UWTexture.TextureTypes.CHAINS, liAt, null);

        UWTexture lOPage = null;

        try
        {
            lOPage = UWModernUi.Data.Textures.GetTextureByType(UWTexture.TextureTypes.PANELS, 0);
        }
        catch
        {
        }

        miSlidePageWidth = lOPage != null ? lOPage.Width : UWStatsPageGeometry.Of(UWModernUi.Data.Textures).PageWidth;
        miSlidePageHeight = lOPage != null ? lOPage.Height : UWTextures.Uw2PanelEdgeHeight;
    }

    /// <summary>A colour of the game's first palette.</summary>
    private static Color fPaletteColour(int piIndex)
    {
        UWPalette lOPalette = UWModernUi.Data != null && UWModernUi.Data.Palettes != null ? UWModernUi.Data.Palettes.GetPalette(0) : null;
        UWColor32 lOColour = lOPalette != null ? lOPalette.GetUWColor(piIndex) : new UWColor32(0, 0, 0, 255);

        return new Color32(lOColour.R, lOColour.G, lOColour.B, 255);
    }

    private Texture2D[] mOSlideChains;

    private Texture2D mOSlideChain;

    private int miSlidePageWidth;

    private int miSlidePageHeight;

    private Canvas mOSlideCoverCanvas;

    private RawImage mOSlideCover;

    private Image mOSlideCoverGap;

    private static void fPlace(RawImage pOImage, Texture2D pOTexture, float pfX, float pfY, float pfWidth, float pfHeight)
    {
        if (pOTexture != null)
            pOImage.texture = pOTexture;

        pOImage.enabled = true;

        RectTransform lORect = pOImage.rectTransform;

        lORect.anchoredPosition = new Vector2(pfX, -pfY);
        lORect.sizeDelta = new Vector2(pfWidth, pfHeight);
    }

    private static void fPlaceChain(RawImage pOBlack, RawImage pOChain, Texture2D pOTexture, float pfX, float pfY)
    {
        if (pOTexture == null)
        {
            pOBlack.enabled = false;
            pOChain.enabled = false;
            return;
        }

        fPlace(pOBlack, null, pfX, pfY, pOTexture.width, pOTexture.height);
        fPlace(pOChain, pOTexture, pfX, pfY, pOTexture.width, pOTexture.height);
    }

    /// <summary>The frame for the screen's width, built anew when the width or the colour help
    /// changes; the dragons with it (the right one moves with the right bar).</summary>
    private void fEnsureTexture()
    {
        int liExtra = Extra;

        UWArtStamp lOStamp = UWVersionedTexture.Colours(liExtra);

        if (mOTexture.IsCurrent(lOStamp))
            return;

        mOImage.texture = mOTexture.Set(lOStamp, UWModernHudArt.BuildClassicWideFrame(UWModernUi.Data.Textures, liExtra, UWModernUi.Filter, out mOFrame));

        if (Geo.HasDragons && (miExtra != liExtra || mODragons == null))
        {
            for (int liAt = mODragonSpace.childCount - 1; liAt >= 0; liAt--)
                Destroy(mODragonSpace.GetChild(liAt).gameObject);

            mODragons?.Release();
            mODragons = new UWHudDragons(mODragonSpace, UWModernUi.Session.Art.DragonSprite, liExtra);
        }

        miExtra = liExtra;
    }

    /// <summary>The runes key turns the panel to the tablet and back; a click with the pointer free
    /// on the flasks' area does what the original's does (UWClickRules.Flasks, FlaskAt): the
    /// vitality's or the mana's message, the chain's pull the turn to the stats - and from any
    /// other page back to the inventory (per user, 2026-10-10: the flasks' clicks did not work).</summary>
    private void fUpdateInput()
    {
        UWControlScheme lOScheme = UWScene.ControlScheme;
        UWModernHud lOHud = UWModernHud.Instance;

        if (lOScheme == null || lOScheme.IsUIModalOpen || UWControls.IsTextEntryActive || lOHud == null || lOHud.IsOpen
            || UWModernUi.IsConversationOpen)
            return;

        UWControls lOControls = lOScheme.Controls;

        if (lOControls != null && lOControls.Player.ModernRunes.WasPressedThisFrame())
            fTurnTo((PageEnum)msOTurn.RuneBagTarget);

        if (!UWModernPointer.IsFree || !UWPointer.HasMouse || (!UWMouseButtons.LeftPressed && !UWMouseButtons.RightPressed)
            || UWModernPointer.PanelsHeld)
            return;

        // The original's point: right of both cuts in these rows, so Extra columns off; rows from
        // the bottom, as the click table counts.
        Vector2 lOPointer = UWPointer.Position - new Vector2(OffsetX, OffsetY);
        int liX = Mathf.FloorToInt(lOPointer.x / ColumnScale) - Extra;
        int liY = Mathf.FloorToInt(lOPointer.y / RowScale);

        if (fIsSecondGame)
        {
            fClickUw2(liX, liY);
            return;
        }

        // THE LEFT COMMAND COLUMN (per user, 2026-10-10: decoration, only the fight works): its
        // area as the original's (UWClickRules.CommandIcons, CommandIconAt), left of every cut;
        // the fight icon draws or sheathes the weapon as the combat key does, with the left button.
        int liLeftX = Mathf.FloorToInt(lOPointer.x / ColumnScale);
        UWClickRules.Area lOIcons = UWClickRules.CommandIcons;

        if (lOIcons.Contains(liLeftX, liY))
        {
            if (UWMouseButtons.LeftPressed && UWClickRules.CommandIconAt(liY - lOIcons.Y0) == UWCommandMode.Fight
                && UWModernUi.Session != null && !UWRoamingSight.IsAnyRunning)
                UWModernUi.Session.World.ToggleFightMode();

            return;
        }

        UWClickRules.Area lOArea = UWClickRules.Flasks;

        if (!lOArea.Contains(liX, liY))
            return;

        UWClickRules.FlaskPart lePart = UWClickRules.FlaskAt(liX - lOArea.X0, liY - lOArea.Y0);

        if (lePart == UWClickRules.FlaskPart.Chain)
            fTurnTo((PageEnum)msOTurn.ChainTarget);
        else if (UWModernUi.Session != null)
            UWModernUi.Session.Character.DescribeFlask(lePart);
    }

    /// <summary>
    /// THE SECOND GAME'S CLICKS on the right block (its columns piExtra off, rows from the bottom; UW2 plan stage U7 step
    /// 2): the command bar as decoration but for the fight icon, which draws or sheathes the weapon with the left button
    /// as the first game's column does (per user the same day); the flasks' area by the classic screen's rule
    /// (UWClickAreasUw2.FlaskAtUw2) - the vitality's or the mana's words, the chain's pull the turn to the stats and back.
    /// </summary>
    private static void fClickUw2(int piX, int piY)
    {
        int liIcon = UWClickAreasUw2.CommandIconAtUw2(piX, FrameHeight - 1 - piY);

        if (liIcon >= 0)
        {
            if (UWMouseButtons.LeftPressed && liIcon == UWClickAreasUw2.FightIconUw2 && UWModernUi.Session != null && !UWRoamingSight.IsAnyRunning)
                UWModernUi.Session.World.ToggleFightMode();

            return;
        }

        if (!UWClickAreasUw2.IsInFlasksUw2(piX, piY))
            return;

        UWClickRules.FlaskPart lePart = UWClickAreasUw2.FlaskAtUw2(piX - UWClassicLayoutUw2.FlaskClicks.Left, piY - UWClassicLayoutUw2.FlaskClicks.BottomY);

        if (lePart == UWClickRules.FlaskPart.Chain)
        {
            if (Instance != null)
                Instance.fTurnTo((PageEnum)msOTurn.ChainTarget);
        }
        else if (lePart != UWClickRules.FlaskPart.None && UWModernUi.Session != null)
            UWModernUi.Session.Character.DescribeFlask(lePart);
    }

    /// <summary>The gargoyle's eyes' place on the screen (UWModernHeadingStrip draws them there): the game's head.</summary>
    public static Rect EyesRect(int piWidth, int piHeight)
    {
        int liX = fIsSecondGame ? UWClassicLayoutUw2.Eyes.Left : EyesX;
        int liY = fIsSecondGame ? UWClassicLayoutUw2.Eyes.Top : EyesY;

        return new Rect(fX(liX, liY), fTop(liY + piHeight), piWidth * ColumnScale, piHeight * RowScale);
    }
}
