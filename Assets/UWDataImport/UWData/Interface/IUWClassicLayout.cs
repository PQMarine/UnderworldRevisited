#nullable enable

using System.Collections.Generic;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CLASSIC SCREEN AS THE GAME'S VARIANT: the game's pieces
    /// of the classic screen, the frame's measures and the pictures that are built another way per game, so the
    /// geometry classes and the art builders need no game tests of their own (textures.Game == UWGame.Uw2,
    /// IsSecondGame). Implemented by
    /// the two tables themselves (UWClassicLayout, UWClassicLayoutUw2, one instance each), handed out by game
    /// (UWClassicLayouts.Of) and, for the art, by the data's game (UWClassicLayouts.LayoutOf).
    ///
    /// The builders keep their entry points (UWCompassDiscBuilder.Build and the rest) and hand the game's part to the
    /// layout; each game's own composing stays in the builder (Compose / ComposeUw2), the layout only says which.
    /// </summary>
    public interface IUWClassicLayout
    {
        UWGame Game { get; }

        // ------------------------------------------------- The game's pieces

        UWPaperdollGeometry Paperdoll { get; }

        UWCompassGeometry Compass { get; }

        UWStatsPageGeometry StatsPage { get; }

        UWRuneTabletGeometry RuneTablet { get; }

        UWClassicWideGeometry ClassicWide { get; }

        UWConversationLook Conversation { get; }

        /// <summary>The conversation's text: its widths, lines and inks.</summary>
        UWConversationMeasures ConversationMeasures { get; }

        // ------------------------------------------------- The frame's measures

        /// <summary>The frame picture is a whole screen without a clear pixel (the second game's BYT.ARK block 4): every
        /// pixel is made opaque after decoding (UWMainFrame).</summary>
        bool FrameIsWholeScreen { get; }

        /// <summary>The panel picture's measures (UWLeatherBuilder).</summary>
        UWLeatherBuilder.Frame LeatherFrame { get; }

        /// <summary>The message scroll's text box.</summary>
        UWRectInt MessageScroll { get; }

        /// <summary>The gargoyle head's mask (UWHudMasks).</summary>
        UWMaskText GargoyleHead { get; }

        /// <summary>The place of the gargoyle's eyes (EYES.GR) on the frame, over its head.</summary>
        UWRectInt Eyes { get; }

        /// <summary>The rune hollow's rectangle on the frame (UWFrameCutBuilder).</summary>
        UWRectInt RuneHollow { get; }

        /// <summary>Where the first prepared rune lies in the hollow, and the step to the next.</summary>
        void RuneHollowRunes(out int x, out int y, out int pitch);

        // ------------------------------------------------- The pictures built per game

        /// <summary>The compass disc (UWCompassDiscBuilder.Build).</summary>
        UWPicture BuildCompassDisc(UWTextures textures, bool outline);

        /// <summary>The message scroll's paper (UWScrollPaperBuilder.Build); wideFrame as there.</summary>
        UWPicture? BuildScrollPaper(UWTextures textures, UWPicture wideFrame, int extra, int edgeFrame, int widen);

        /// <summary>The stone shelf (UWStoneShelfBuilder.Build).</summary>
        UWPicture BuildStoneShelf(UWTextures textures, int width);

        /// <summary>The inventory page (UWPaperdollBuilder.BuildPage).</summary>
        UWPicture BuildPaperdollPage(UWTextures textures);

        /// <summary>The page's marks (UWPaperdollBuilder.BuildMarks).</summary>
        UWPicture BuildPaperdollMarks(UWTextures textures, List<UWColor32>? carve);

        /// <summary>The figure with its armour (UWPaperdollBuilder.BuildFigure), the body picture already read.</summary>
        UWPicture BuildPaperdollFigure(UWTextures textures, int body, UWPicture bodyPicture, IList<UWPicture> armour,
            IList<(int X, int Y)> at, out int originX, out int originY);

        /// <summary>One slot circle (UWSlotBuilder.BuildCircle).</summary>
        UWPicture BuildSlotCircle(UWTextures textures);

        /// <summary>The slot ring without its back (UWSlotBuilder.BuildRing).</summary>
        UWPicture BuildSlotRing(UWTextures textures, List<UWColor32>? carve);

        /// <summary>The conversation's top (UWHudArt.BuildConversationHeader).</summary>
        UWPicture BuildConversationHeader(UWTextures textures);

        /// <summary>The history's parchment or the answers' piece (UWHudArt.BuildConversationParchment).</summary>
        UWPicture BuildConversationParchment(UWTextures textures, int rows, bool knobRollers, int width);
    }

    /// <summary>The classic screens of the two games (the UI models' side of the game profile).</summary>
    public static class UWClassicLayouts
    {
        /// <summary>The game's classic screen; the first game's for a game without one.</summary>
        public static IUWClassicLayout Of(UWGame game)
        {
            return game == UWGame.Uw2 ? (IUWClassicLayout)UWClassicLayoutUw2.Instance : UWClassicLayout.Instance;
        }

        /// <summary>
        /// The classic screen of the data's game (UWTextures.Game): the art builders' and the geometry classes' one way to
        /// it. Without data the first game's - the one place that still assumes it, for pictures asked for before any data.
        /// </summary>
        public static IUWClassicLayout LayoutOf(UWTextures textures)
        {
            return Of(textures != null ? textures.Game : UWGame.Uw1);
        }
    }
}
