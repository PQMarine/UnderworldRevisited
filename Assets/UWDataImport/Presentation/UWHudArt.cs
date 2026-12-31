#nullable enable

using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE MODERN HUD'S FRAMES AND PIECES, cut from the original graphics, engine-free (reusable for
    /// UW2 or another engine). A FACADE over one builder class per piece under HudArt/: UWLeatherBuilder (the
    /// leather and the heading strip), UWSlotBuilder, UWPaperdollBuilder (page, marks, figure),
    /// UWPageFreer, UWShelfBuilder (the flasks' shelf, the flask and gem masks), UWStoneShelfBuilder,
    /// UWFrameCutBuilder (the gem's stand, the rune hollow), UWClassicWideBuilder,
    /// UWConversationArtBuilder and UWCompassDiscBuilder (the modern message scroll's paper,
    /// UWScrollPaperBuilder, is called by UWModernScroll directly). Each has Build
    /// methods that read the game's pictures and Compose cores that work on pictures given, so the
    /// cores run on synthetic input (the self-check's HudArtCompose group). The pixel work they share
    /// is UWPixelOps, UWPixelRules, UWMask, UWMaskText, UWNoise, UWSeededRandom and the grow
    /// algorithm UWTextureSynth, their hand-made masks
    /// UWHudMasks; the frame's places they crop are UWMainFrame's, their by-eye thresholds
    /// UWHudTuning's.
    ///
    /// Everything is composed from the palette colours (rows top down, as the files store them)
    /// and keyed there; the engine turns the pictures into textures, with the colour help applied.
    /// The members here keep the names the callers know.
    /// </summary>
    public static class UWHudArt
    {
        // ------------------------------------------------- The leather and the heading strip (UWLeatherBuilder)

        public const int LeatherLeft = UWLeatherBuilder.LeatherLeft;

        public const int LeatherRight = UWLeatherBuilder.LeatherRight;

        public const int LeatherTop = UWLeatherBuilder.LeatherTop;

        public const int LeatherBottom = UWLeatherBuilder.LeatherBottom;

        public const int StripHeight = UWLeatherBuilder.StripHeight;

        public const int StripClosedWidth = UWLeatherBuilder.StripClosedWidth;

        public const int StripMinOpenHalf = UWLeatherBuilder.StripMinOpenHalf;

        public const int BrandMargin = UWLeatherBuilder.BrandMargin;

        public const int BrandTop = UWLeatherBuilder.BrandTop;

        public const int BrandWidth = UWLeatherBuilder.BrandWidth;

        public const int EyesLeftInBrand = UWLeatherBuilder.EyesLeftInBrand;

        public const int EyesTopInBrand = UWLeatherBuilder.EyesTopInBrand;

        public static UWPicture BuildLeather(UWTextures textures, int width, int height, int variant = 0)
        {
            return UWLeatherBuilder.Build(textures, width, height, variant);
        }

        public static UWPicture BuildLeatherTab(UWTextures textures, int width, int height)
        {
            return UWLeatherBuilder.BuildTab(textures, width, height);
        }

        public static int BrandLeft(int width, int openHalf)
        {
            return UWLeatherBuilder.BrandLeft(width, openHalf);
        }

        public static int BrandCentredLeft(int width)
        {
            return UWLeatherBuilder.BrandCentredLeft(width);
        }

        public static UWPicture BuildHeadingStrip(UWTextures textures, int width, int openHalf, int closedWidth = StripClosedWidth)
        {
            return UWLeatherBuilder.BuildHeadingStrip(textures, width, openHalf, closedWidth);
        }

        public static UWPicture BuildHeadingStripWithBrandAt(UWTextures textures, int width, int brandLeft)
        {
            return UWLeatherBuilder.BuildHeadingStripWithBrandAt(textures, width, brandLeft);
        }

        // ------------------------------------------------- The slot circle (UWSlotBuilder)

        public const int SlotSize = UWSlotBuilder.SlotSize;

        public static UWPicture BuildSlotCircle(UWTextures textures)
        {
            return UWSlotBuilder.BuildCircle(textures);
        }

        public static UWPicture BuildSlotRing(UWTextures textures, List<UWColor32>? carve = null)
        {
            return UWSlotBuilder.BuildRing(textures, carve);
        }

        // ------------------------------------------------- The page freer (UWPageFreer)

        public static UWPicture FreeOnPage(UWTextures textures, UWPicture body, int mainX, int mainY, bool largestOnly = true)
        {
            return UWPageFreer.Free(textures, body, mainX, mainY, largestOnly);
        }

        // ------------------------------------------------- The paperdoll page and figure (UWPaperdollBuilder)

        public static readonly UWRectInt PaperdollPage = UWPaperdollBuilder.PaperdollPage;

        public const int PaperdollPageWidth = UWPaperdollBuilder.PaperdollPageWidth;

        public const int PaperdollShift = UWPaperdollBuilder.PaperdollShift;

        public const int PaperdollBodyX = UWPaperdollBuilder.PaperdollBodyX;

        public const int PaperdollBodyY = UWPaperdollBuilder.PaperdollBodyY;

        public static UWPicture BuildPaperdollPage(UWTextures textures)
        {
            return UWPaperdollBuilder.BuildPage(textures);
        }

        public static int PageColumnToMain(int column)
        {
            return UWPaperdollBuilder.PageColumnToMain(column);
        }

        public static UWPicture BuildPaperdollMarks(UWTextures textures, List<UWColor32>? carve = null)
        {
            return UWPaperdollBuilder.BuildMarks(textures, carve);
        }

        public static UWPicture ComposePaperdoll(UWTextures textures, int body, IList<UWPicture> armour, IList<(int X, int Y)> at,
            out int originX, out int originY)
        {
            return UWPaperdollBuilder.BuildFigure(textures, body, armour, at, out originX, out originY);
        }

        // ------------------------------------------------- The flasks' shelf and masks (UWShelfBuilder)

        public static UWPicture BuildShelf(UWTextures textures, out UWShelfBuilder.ShelfLayout layout, bool gemApart = false)
        {
            return UWShelfBuilder.Build(textures, out layout, gemApart);
        }

        public static bool[]? BuildFlaskMask(UWFlasks flasks)
        {
            return UWShelfBuilder.BuildFlaskMask(flasks);
        }

        public static bool[]? BuildFreeFlaskMask(UWFlasks flasks)
        {
            return UWShelfBuilder.BuildFreeFlaskMask(flasks);
        }

        public static bool[]? BuildGemMask(UWPowerGem gem)
        {
            return UWShelfBuilder.BuildGemMask(gem);
        }

        // ------------------------------------------------- The frame cuts (UWFrameCutBuilder)

        public const int GemStandX = UWFrameCutBuilder.GemStandX;

        public const int GemStandY = UWFrameCutBuilder.GemStandY;

        public const int RuneHollowX = UWFrameCutBuilder.RuneHollowX;

        public const int RuneHollowY = UWFrameCutBuilder.RuneHollowY;

        public const int RuneHollowRuneX = UWFrameCutBuilder.RuneHollowRuneX;

        public const int RuneHollowRuneY = UWFrameCutBuilder.RuneHollowRuneY;

        public const int RuneHollowPitch = UWFrameCutBuilder.RuneHollowPitch;

        public static UWPicture BuildGemStand(UWTextures textures, out int gemX, out int gemY)
        {
            return UWFrameCutBuilder.BuildGemStand(textures, out gemX, out gemY);
        }

        public static UWPicture BuildRuneHollow(UWTextures textures, bool outline)
        {
            return UWFrameCutBuilder.BuildRuneHollow(textures, outline);
        }

        // ------------------------------------------------- The stone shelf (UWStoneShelfBuilder)

        public const int StoneShelfMinWidth = UWStoneShelfBuilder.StoneShelfMinWidth;

        public static UWPicture BuildStoneShelf(UWTextures textures, int width)
        {
            return UWStoneShelfBuilder.Build(textures, width);
        }

        // ------------------------------------------------- Classic Wide (UWClassicWideBuilder)

        public const int ClassicWideTopRows = UWClassicWideBuilder.ClassicWideTopRows;

        public const int ClassicWideLedgeTop = UWClassicWideBuilder.ClassicWideLedgeTop;

        public const int ClassicWideScrollTop = UWClassicWideBuilder.ClassicWideScrollTop;

        public static readonly UWRectInt ClassicWideHole = UWClassicWideBuilder.ClassicWideHole;

        public const int ClassicWideCameraLeft = UWClassicWideBuilder.ClassicWideCameraLeft;

        public const int ClassicWideCameraRight = UWClassicWideBuilder.ClassicWideCameraRight;

        public const int ClassicWideCameraTop = UWClassicWideBuilder.ClassicWideCameraTop;

        public const int ClassicWideCameraBottom = UWClassicWideBuilder.ClassicWideCameraBottom;

        public static int ClassicWideShiftX(int x, int y, int extra)
        {
            return UWClassicWideBuilder.ClassicWideShiftX(x, y, extra);
        }

        public static int ClassicWideCut(int row, int which)
        {
            return UWClassicWideBuilder.ClassicWideCut(row, which);
        }

        public static UWClassicWideBuilder.ClassicWideFrame BuildClassicWideFrame(UWTextures textures, int extra)
        {
            return UWClassicWideBuilder.Build(textures, extra);
        }

        // ------------------------------------------------- The conversation's pieces (UWConversationArtBuilder)

        public static readonly UWRectInt ConversationHeader = UWConversationArtBuilder.ConversationHeader;

        public static readonly UWRectInt ConversationParchment = UWConversationArtBuilder.ConversationParchment;

        /// <summary>The conversation's top: the game's (the second game's from its screen 2 since UW2 plan stage U7 step 3b).</summary>
        public static UWPicture BuildConversationHeader(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildConversationHeader(textures);
        }

        /// <summary>The history's parchment, or with knobRollers the answers' piece: the game's (the second game's answers
        /// are its scroll the block's width, UWConversationLook).</summary>
        public static UWPicture BuildConversationParchment(UWTextures textures, int rows, bool knobRollers = false, int width = -1)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildConversationParchment(textures, rows, knobRollers, width);
        }

        public static UWPicture PadAndOutline(UWPicture picture, bool outline)
        {
            return UWConversationArtBuilder.PadAndOutline(picture, outline);
        }

        // ------------------------------------------------- The compass disc and cross (UWCompassDiscBuilder)

        public const int CompassDiscX = UWCompassDiscBuilder.CompassDiscX;

        public const int CompassDiscY = UWCompassDiscBuilder.CompassDiscY;

        public static UWPicture BuildCompassDisc(UWTextures textures, bool outline)
        {
            return UWCompassDiscBuilder.Build(textures, outline);
        }

        public static int CompassDiscArrowAt(int x, int y)
        {
            return UWCompassDiscBuilder.CompassDiscArrowAt(x, y);
        }

        public static bool[] CompassCrossMask(UWColor32[] pixels, int width, int height)
        {
            return UWCompassDiscBuilder.CompassCrossMask(pixels, width, height);
        }

        public static bool CompassTipKeeps(UWColor32 pixel)
        {
            return UWCompassDiscBuilder.CompassTipKeeps(pixel);
        }
    }
}
