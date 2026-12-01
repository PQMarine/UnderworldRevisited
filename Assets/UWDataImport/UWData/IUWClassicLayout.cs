using System.Collections.Generic;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE CLASSIC SCREEN AS THE GAME'S VARIANT (cleanup plan 2 phase B step 9, 2026-11-29): what the geometry classes and
	/// the art builders asked with their own game tests (pOTextures.Game == UWGame.Uw2, IsSecondGame) - the game's pieces
	/// of the classic screen, the frame's measures and the pictures that are built another way per game. Implemented by
	/// the two tables themselves (UWClassicLayout, UWClassicLayoutUw2, one instance each), handed out by game
	/// (UWClassicLayouts.Of) and, for the art, by the data's game (UWClassicLayouts.LayoutOf). Until cleanup plan 2, phase
	/// C step 7 the profile handed it out (IUWGameProfile.ClassicLayout), which tied the rules to the screen.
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

		// ------------------------------------------------- The frame's measures

		/// <summary>The frame picture is a whole screen without a clear pixel (the second game's BYT.ARK block 4): every
		/// pixel is made opaque after decoding (UWMainFrame).</summary>
		bool FrameIsWholeScreen { get; }

		/// <summary>The panel picture's measures (UWLeatherBuilder).</summary>
		UWLeatherBuilder.Frame LeatherFrame { get; }

		/// <summary>The gargoyle head's mask (UWHudMasks).</summary>
		UWMaskText GargoyleHead { get; }

		/// <summary>The rune hollow's rectangle on the frame (UWFrameCutBuilder).</summary>
		UWRectInt RuneHollow { get; }

		/// <summary>Where the first prepared rune lies in the hollow, and the step to the next.</summary>
		void RuneHollowRunes(out int piX, out int piY, out int piPitch);

		// ------------------------------------------------- The pictures built per game

		/// <summary>The compass disc (UWCompassDiscBuilder.Build).</summary>
		UWPicture BuildCompassDisc(UWTextures pOTextures, bool pbOutline);

		/// <summary>The message scroll's paper (UWScrollPaperBuilder.Build); pOWideFrame as there.</summary>
		UWPicture BuildScrollPaper(UWTextures pOTextures, UWPicture pOWideFrame, int piExtra, int piEdgeFrame, int piWiden);

		/// <summary>The stone shelf (UWStoneShelfBuilder.Build).</summary>
		UWPicture BuildStoneShelf(UWTextures pOTextures, int piWidth);

		/// <summary>The inventory page (UWPaperdollBuilder.BuildPage).</summary>
		UWPicture BuildPaperdollPage(UWTextures pOTextures);

		/// <summary>The page's marks (UWPaperdollBuilder.BuildMarks).</summary>
		UWPicture BuildPaperdollMarks(UWTextures pOTextures, List<UWColor32> pOCarve);

		/// <summary>The figure with its armour (UWPaperdollBuilder.BuildFigure), the body picture already read.</summary>
		UWPicture BuildPaperdollFigure(UWTextures pOTextures, int piBody, UWPicture pOBody, IList<UWPicture> pOArmour,
			IList<(int X, int Y)> pOAt, out int piOriginX, out int piOriginY);

		/// <summary>One slot circle (UWSlotBuilder.BuildCircle).</summary>
		UWPicture BuildSlotCircle(UWTextures pOTextures);

		/// <summary>The slot ring without its back (UWSlotBuilder.BuildRing).</summary>
		UWPicture BuildSlotRing(UWTextures pOTextures, List<UWColor32> pOCarve);

		/// <summary>The conversation's top (UWHudArt.BuildConversationHeader).</summary>
		UWPicture BuildConversationHeader(UWTextures pOTextures);

		/// <summary>The history's parchment or the answers' piece (UWHudArt.BuildConversationParchment).</summary>
		UWPicture BuildConversationParchment(UWTextures pOTextures, int piRows, bool pbKnobRollers, int piWidth);
	}

	/// <summary>The classic screens of the two games (cleanup plan 2, phase C step 7: the UI models' side of the game
	/// profile).</summary>
	public static class UWClassicLayouts
	{
		/// <summary>The game's classic screen; the first game's for a game without one.</summary>
		public static IUWClassicLayout Of(UWGame peGame)
		{
			return peGame == UWGame.Uw2 ? (IUWClassicLayout)UWClassicLayoutUw2.Instance : UWClassicLayout.Instance;
		}

		/// <summary>
		/// The classic screen of the data's game (UWTextures.Game): the art builders' and the geometry classes' one way to
		/// it. Without data the first game's - the one place that still assumes it, for pictures asked for before any data.
		/// </summary>
		public static IUWClassicLayout LayoutOf(UWTextures pOTextures)
		{
			return Of(pOTextures != null ? pOTextures.Game : UWGame.Uw1);
		}
	}
}
