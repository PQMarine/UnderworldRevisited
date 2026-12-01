using System;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
	/// <summary>
	/// THE MODERN MESSAGE SCROLL'S PAPER (MAIN.BYT, SCRLEDGE.GR; cleanup 9.16, 2026-10-25: moved
	/// engine-free out of UWModernScroll.fBuildPaper, a builder like the others). Build reads the
	/// pictures, Compose works on the frame picture and the two edge pictures given; UWModernScroll
	/// keeps the texture, the text and where the scroll goes, and the colour help is applied when the
	/// picture is uploaded (UWUploadPixels), as for the other builders' pictures.
	///
	/// The frame picture (MAIN.BYT) only draws the scroll's OUTLINE - the wooden rollers at both
	/// ends with their knobs, the rims above and below; the paper between them the game fills with
	/// one colour, #8C6854 (UWHudMessageLog). So the picture here is the frame's rows 167-199 over
	/// its whole width, the frame's dark ground around the ends left transparent, the paper filled -
	/// and TALLER on request (per user, 2026-10-09: "extending makes sense"): a row of the rollers'
	/// plain middle (183) is repeated, and the rolling edges (SCRLEDGE.GR, 4x29 at x 11 and 306) get
	/// the same rows in their middle.
	/// </summary>
	public static class UWScrollPaperBuilder
	{
		/// <summary>The frame picture's rows of the scroll, the rim's top to the bottom. Row 166 above
		/// it belongs to the frame hanging over the scroll - the view's wooden bar and the compass's
		/// pedestal (per user, 2026-10-09: "at the top edge some of the UI still shows").</summary>
		public const int SourceTop = 167;

		public const int SourceRows = 33;

		/// <summary>Where the pedestal's outline still lies on the rim's top row (x 131 to 145): the rim
		/// there is taken from the same row this far to the left.</summary>
		private const int PedestalLeft = 131;

		private const int PedestalRight = 145;

		private const int PedestalPatch = 15;

		/// <summary>The upper rods' knobs (rows 167 to 175, x 0-8 and 310-319) lie under the shelves'
		/// dithered shadow; they are drawn as the lower knobs, this many rows down, which are clean
		/// and of the same shape.</summary>
		private const int UpperKnobLast = 175;

		private const int KnobLeftEnd = 8;

		private const int KnobRightStart = 310;

		private const int LowerKnobOffset = 22;

		/// <summary>The frame's dark ground around the scroll's ends (0/0/4) - not black, which outlines
		/// the rods' knobs (per user: the scroll was not freed cleanly; the ground stood as dark boxes
		/// around the knobs while their black outline, palette index 0, was taken for transparent).</summary>
		private static bool fIsGround(UWColor32 pOColour)
		{
			return pOColour.R == 0 && pOColour.G == 0 && pOColour.B == 4;
		}

		/// <summary>The row of the plain middle that is repeated to make it taller.</summary>
		private const int RepeatRow = 183;

		/// <summary>The paper (the classic box): from x 15, rows 169-198.</summary>
		public const int PaperLeft = 15;

		public const int PaperTop = 169;

		public const int PaperWidth = 291;

		private const int PaperRows = 30;

		private const int EdgeLeftX = 11;

		private const int EdgeRightX = 306;

		/// <summary>The edge strips' row repeated for a taller scroll - their middle.</summary>
		private const int EdgeRepeatRow = 14;

		/// <summary>The paper's colour, as the game fills the classic box (UWHudMessageLog).</summary>
		public static readonly UWColor32 Paper = new UWColor32(0x8C, 0x68, 0x54, 255);

		/// <summary>
		/// The scroll's picture, piExtra rows taller than the frame's (fewer for a negative one), the
		/// edges at their frame piEdgeFrame (UWScrollEdgeRules). pOWideFrame: CLASSIC WIDE's widened
		/// frame picture, whose own bottom rows are taken - the right knobs, the right edge and the
		/// pedestal's patch lie where its parts moved; null: MAIN.BYT itself. Null when MAIN.BYT is
		/// missing or not the frame's size.
		/// </summary>
		public static UWPicture Build(UWTextures pOTextures, UWPicture pOWideFrame, int piExtra, int piEdgeFrame, int piWiden = 0)
		{
			return UWClassicLayouts.LayoutOf(pOTextures).BuildScrollPaper(pOTextures, pOWideFrame, piExtra, piEdgeFrame, piWiden);
		}

		/// <summary>The first game's scroll, and either game's on CLASSIC WIDE's widened frame (Build, through the layout;
		/// the second game takes its own, BuildUw2, without one).</summary>
		public static UWPicture BuildFromFrame(UWTextures pOTextures, UWPicture pOWideFrame, int piExtra, int piEdgeFrame, int piWiden)
		{
			UWPicture lOFrame = pOWideFrame;
			int? liPedestalShift = null;

			if (lOFrame == null)
			{
				UWTexture lOMain;

				try
				{
					lOMain = pOTextures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);
				}
				catch
				{
					return null;
				}

				if (lOMain == null || lOMain.Width != UWClassicLayout.Screen.Width || lOMain.Height < SourceTop + SourceRows)
					return null;

				lOFrame = UWMainFrame.Picture(pOTextures);

				if (piWiden > 0)
				{
					lOFrame = Widen(lOFrame, piWiden);
					liPedestalShift = 0;
				}
				else if (piWiden < 0)
				{
					lOFrame = Narrow(lOFrame, -piWiden, out int liNarrowShift);
					liPedestalShift = liNarrowShift;
				}
			}

			return Compose(lOFrame, fEdge(pOTextures, UWScrollEdgeRules.GetMainLeftImage(piEdgeFrame)),
				fEdge(pOTextures, UWScrollEdgeRules.GetMainRightImage(piEdgeFrame)), piExtra, pOWideFrame != null, liPedestalShift);
		}

		// ------------------------------------------------- The second game's scroll (UW2 plan stage U6 step 2b)

		/// <summary>
		/// THE SECOND GAME'S SCROLL (UWClassicLayoutUw2.MessageLog, ScrollPicture): the frame's rows 167 to 199 from the
		/// left knobs to the right ones - the rods above and below, the knobs at both ends -, the frame's dark ground
		/// (0, 0, 4) and the pillars' bluish stone beside the knobs left transparent, everything else opaque; the paper
		/// filled in its colour (palette 0x71) over the rows the classic screen fills (169 to 197, its last row the rod's);
		/// the rolling edges (SCRLEDGE.GR, the left from 0, the right from 5, by the frame of piEdgeFrame) laid on at 12
		/// and 224, opaque as that screen draws them. Taller by the first game's rule (a row of the plain middle repeated,
		/// the edges' middle row too); wider or narrower by a plain column of the rods (Uw2WidenColumn), the knobs and the
		/// edges keeping their shape.
		/// </summary>
		public static UWPicture BuildUw2(UWTextures pOTextures, int piExtra, int piEdgeFrame, int piWiden = 0)
		{
			UWTexture lOMain;

			try
			{
				lOMain = pOTextures.GetTextureByType(UWTexture.TextureTypes.MAIN, 0);
			}
			catch
			{
				return null;
			}

			if (lOMain == null || lOMain.Width != UWClassicLayout.Screen.Width || lOMain.Height < SourceTop + SourceRows)
				return null;

			// The frame picture's own palettes (palette 0, as the classic screen fills the paper).
			UWPalette lOPalette = lOMain.Palettes != null ? lOMain.Palettes.GetPalette(0) : null;
			UWColor32 lOPaper = lOPalette != null ? UWPixelOps.Opaque(lOPalette.GetUWColor(UWClassicLayoutUw2.MessageLog.PaperColour)) : Paper;
			int liFrames = UWClassicLayoutUw2.MessageLog.EdgeFrames;
			int liFrame = ((piEdgeFrame % liFrames) + liFrames) % liFrames;

			return ComposeUw2(UWMainFrame.Picture(pOTextures), fEdge(pOTextures, UWClassicLayoutUw2.MessageLog.EdgeLeftFirst + liFrame),
				fEdge(pOTextures, UWClassicLayoutUw2.MessageLog.EdgeRightFirst + liFrame), lOPaper, piExtra, piWiden);
		}

		/// <summary>The rods' plain column repeated to widen the second game's scroll, and the run taken out to narrow it.</summary>
		public const int Uw2WidenColumn = 120;

		private const int Uw2NarrowFirst = 32;

		/// <summary>The most columns the second game's scroll can be narrowed.</summary>
		public const int Uw2MaxNarrow = 160;

		/// <summary>The second game's scroll's own width (from its left knobs to its right ones) and where its paper begins
		/// in it.</summary>
		public static int Uw2Width => UWClassicLayoutUw2.ScrollPicture.Width;

		public static int Uw2PaperLeft => UWClassicLayoutUw2.MessageLog.Left - UWClassicLayoutUw2.ScrollPicture.Left;

		public static UWPicture ComposeUw2(UWPicture pOMain, UWPicture pOLeftEdge, UWPicture pORightEdge, UWColor32 pOPaper, int piExtra, int piWiden)
		{
			UWRectInt lOPlace = UWClassicLayoutUw2.ScrollPicture.Place;
			int liWiden = Math.Max(-Uw2MaxNarrow, piWiden);
			int liWidth = lOPlace.Width + liWiden;
			int liHeight = SourceRows + piExtra;
			UWPicture lOOut = new UWPicture(liWidth, liHeight);

			for (int liRow = 0; liRow < liHeight; liRow++)
			{
				int liSource = fSourceRow(liRow, SourceTop, RepeatRow, piExtra);

				for (int liX = 0; liX < liWidth; liX++)
				{
					UWColor32 lOColour = pOMain.Get(lOPlace.X + fUw2SourceColumn(liX, liWiden), liSource);

					// The ground and the pillars' stone beside the knobs (bluish) stay clear; rods and knobs are brown.
					if (fIsGround(lOColour) || lOColour.B > lOColour.R)
						continue;

					lOOut.Set(liX, liRow, UWPixelOps.Opaque(lOColour));
				}
			}

			int liPaperLeft = Uw2PaperLeft;
			int liPaperWidth = UWClassicLayoutUw2.MessageLog.Width + liWiden;

			for (int liRow = PaperTop - SourceTop; liRow < PaperTop - SourceTop + UWClassicLayoutUw2.MessageLog.Height - 1 + piExtra; liRow++)
			{
				for (int liX = liPaperLeft; liX < liPaperLeft + liPaperWidth; liX++)
					lOOut.Set(liX, liRow, pOPaper);
			}

			fLayEdge(lOOut, fTop(pOLeftEdge, UWClassicLayoutUw2.MessageLog.EdgeHeight), UWClassicLayoutUw2.MessageLog.EdgeLeft - lOPlace.X, piExtra);
			fLayEdge(lOOut, fTop(pORightEdge, UWClassicLayoutUw2.MessageLog.EdgeHeight), UWClassicLayoutUw2.MessageLog.EdgeRight - lOPlace.X + liWiden, piExtra);

			return lOOut;
		}

		/// <summary>The scroll picture's column taken from the frame (columns from the scroll's left), widened or narrowed.</summary>
		private static int fUw2SourceColumn(int piX, int piWiden)
		{
			int liWiden = Uw2WidenColumn - UWClassicLayoutUw2.ScrollPicture.Left;
			int liNarrow = Uw2NarrowFirst - UWClassicLayoutUw2.ScrollPicture.Left;

			if (piWiden >= 0)
				return piX < liWiden ? piX : piX < liWiden + piWiden ? liWiden : piX - piWiden;

			return piX < liNarrow ? piX : piX - piWiden;
		}

		/// <summary>An edge picture's top rows, all opaque (the classic screen draws them so, cut to EdgeHeight).</summary>
		private static UWPicture fTop(UWPicture pOEdge, int piRows)
		{
			if (pOEdge == null)
				return null;

			UWPicture lOOut = new UWPicture(pOEdge.Width, Math.Min(piRows, pOEdge.Height));

			for (int y = 0; y < lOOut.Height; y++)
			{
				for (int x = 0; x < lOOut.Width; x++)
					lOOut.Set(x, y, UWPixelOps.Opaque(pOEdge.Get(x, y)));
			}

			return lOOut;
		}

		/// <summary>The column of the frame repeated to widen the scroll: right of the compass's pedestal, where the
		/// rims above and below the paper run plain.</summary>
		public const int WidenColumn = 220;

		/// <summary>
		/// THE SCROLL WIDER IN THE MODERN SCHEME (GitHub issue 29, 2026-11-10): the frame picture piExtra columns wider,
		/// column WidenColumn repeated - the rims stay rims, the rollers, knobs and edges keep their shape and move to
		/// the right end; the pedestal stays where it is. Classic Wide has its own widened frame instead.
		/// </summary>
		public static UWPicture Widen(UWPicture pOFrame, int piExtra)
		{
			int liWidth = pOFrame.Width + piExtra;
			UWPicture lOOut = new UWPicture(liWidth, pOFrame.Height);

			for (int liY = 0; liY < pOFrame.Height; liY++)
			{
				for (int liX = 0; liX < liWidth; liX++)
				{
					int liFrom = liX < WidenColumn ? liX : liX < WidenColumn + piExtra ? WidenColumn : liX - piExtra;

					lOOut.Set(liX, liY, pOFrame.Get(liFrom, liY));
				}
			}

			return lOOut;
		}

		/// <summary>The plain runs of the frame's scroll rows (every column of them the same, read from MAIN.BYT
		/// 2026-11-11): taken out to narrow the scroll, the right one first - right of the compass's pedestal, then
		/// left of it.</summary>
		private const int NarrowRightFirst = 160;

		private const int NarrowRightLast = 241;

		private const int NarrowLeftFirst = 36;

		private const int NarrowLeftLast = 115;

		/// <summary>The most columns Narrow can take out.</summary>
		public const int MaxNarrow = (NarrowRightLast - NarrowRightFirst + 1) + (NarrowLeftLast - NarrowLeftFirst + 1);

		/// <summary>
		/// THE SCROLL NARROWER IN THE MODERN SCHEME (GitHub issue 29, per its reporter 2026-11-11: the scroll took too
		/// much room): the frame picture piLess columns narrower (up to MaxNarrow), columns taken out of the plain runs
		/// of its rims - first right of the compass's pedestal, then left of it, so no seam shows; the rollers, knobs
		/// and edges keep their shape. piPedestalShift: how far the pedestal moved left (Compose).
		/// </summary>
		public static UWPicture Narrow(UWPicture pOFrame, int piLess, out int piPedestalShift)
		{
			int liLess = Math.Max(0, Math.Min(piLess, MaxNarrow));
			int liRight = Math.Min(liLess, NarrowRightLast - NarrowRightFirst + 1);
			int liLeft = liLess - liRight;
			int liWidth = pOFrame.Width - liLess;
			UWPicture lOOut = new UWPicture(liWidth, pOFrame.Height);

			piPedestalShift = -liLeft;

			for (int liY = 0; liY < pOFrame.Height; liY++)
			{
				int liTo = 0;

				for (int liX = 0; liX < pOFrame.Width; liX++)
				{
					if ((liX >= NarrowLeftFirst && liX < NarrowLeftFirst + liLeft) || (liX >= NarrowRightFirst && liX < NarrowRightFirst + liRight))
						continue;

					lOOut.Set(liTo++, liY, pOFrame.Get(liX, liY));
				}
			}

			return lOOut;
		}

		/// <summary>An edge picture (SCRLEDGE.GR), null when it is missing or empty.</summary>
		private static UWPicture fEdge(UWTextures pOTextures, int piImage)
		{
			UWTexture lOEdge;

			try
			{
				lOEdge = pOTextures.GetTextureByType(UWTexture.TextureTypes.SCRLEDGE, piImage);
			}
			catch
			{
				return null;
			}

			if (lOEdge == null || lOEdge.Width <= 0 || lOEdge.Height <= 0)
				return null;

			return UWPicture.From(lOEdge);
		}

		/// <summary>
		/// The scroll from the frame picture (MAIN.BYT or Classic Wide's, 320 or more columns wide)
		/// and the left and right edge pictures (null: none laid on): the frame's rows 167-199 over the
		/// full width with the middle row repeated, the ground transparent, everything else opaque,
		/// the paper filled, the edge strips laid on, their middle row repeated as well.
		/// pbKeepUpperKnobs: the upper knobs as the frame has them, with the chains hanging behind
		/// them - in CLASSIC WIDE, where the scroll lies in its own frame and the shelves' shadow is
		/// the frame's too (per user's screenshot, 2026-11-05: the chain at the upper roller was
		/// missing there); elsewhere the lower knobs' clean shape.
		/// </summary>
		public static UWPicture Compose(UWPicture pOFrame, UWPicture pOLeftEdge, UWPicture pORightEdge, int piExtra,
			bool pbKeepUpperKnobs = false, int? piPedestalShift = null)
		{
			int liWidth = pOFrame.Width;
			int liWide = liWidth - UWClassicLayout.Screen.Width;
			// Classic Wide moved the pedestal to the middle of its widened frame; a frame widened by Widen keeps it,
			// one narrowed by Narrow says where it went.
			int liShift = piPedestalShift ?? liWide / 2;
			int liHeight = SourceRows + piExtra;
			UWPicture lOOut = new UWPicture(liWidth, liHeight);

			for (int liRow = 0; liRow < liHeight; liRow++)
			{
				int liSource = fSourceRow(liRow, SourceTop, RepeatRow, piExtra);

				for (int liX = 0; liX < liWidth; liX++)
				{
					int liFrom = liSource == SourceTop && liX >= PedestalLeft + liShift && liX <= PedestalRight + liShift ? liX - PedestalPatch : liX;
					int liFromRow = !pbKeepUpperKnobs && liSource <= UpperKnobLast && (liX <= KnobLeftEnd || liX >= KnobRightStart + liWide)
						? liSource + LowerKnobOffset : liSource;
					UWColor32 lOColour = pOFrame.Get(liFrom, liFromRow);

					if (fIsGround(lOColour))
						continue;

					lOOut.Set(liX, liRow, UWPixelOps.Opaque(lOColour));
				}
			}

			for (int liRow = PaperTop - SourceTop; liRow < PaperTop - SourceTop + PaperRows + piExtra; liRow++)
			{
				for (int liX = PaperLeft; liX < PaperLeft + PaperWidth + liWide; liX++)
					lOOut.Set(liX, liRow, Paper);
			}

			fLayEdge(lOOut, pOLeftEdge, EdgeLeftX, piExtra);
			fLayEdge(lOOut, pORightEdge, EdgeRightX + liWide, piExtra);

			return lOOut;
		}

		/// <summary>Output row to source row: up to the repeated row as they are, then that row for
		/// the extra ones, then the rest shifted.</summary>
		private static int fSourceRow(int piRow, int piTop, int piRepeat, int piExtra)
		{
			int liRepeatAt = piRepeat - piTop;

			if (piRow <= liRepeatAt)
				return piTop + piRow;

			if (piRow <= liRepeatAt + piExtra)
				return piRepeat;

			return piTop + piRow - piExtra;
		}

		/// <summary>Lays an edge strip's visible pixels, opaque, at column piX from the paper's top row,
		/// its middle row repeated piExtra times; what would fall outside the picture is left out.</summary>
		private static void fLayEdge(UWPicture pOOut, UWPicture pOEdge, int piX, int piExtra)
		{
			if (pOEdge == null)
				return;

			int liTop = PaperTop - SourceTop;

			for (int liRow = 0; liRow < pOEdge.Height + piExtra; liRow++)
			{
				int liSource = fSourceRow(liRow, 0, Math.Min(EdgeRepeatRow, pOEdge.Height - 1), piExtra);

				for (int liX = 0; liX < pOEdge.Width; liX++)
				{
					UWColor32 lOPixel = pOEdge.Get(liX, liSource);

					if (lOPixel.A == 0)
						continue;

					// As a run through the rows, as the paper was always laid (a column past the right
					// edge would continue in the next row).
					int liTarget = ((liTop + liRow) * pOOut.Width) + piX + liX;

					if (liTarget >= 0 && liTarget < pOOut.Pixels.Length)
						pOOut.Pixels[liTarget] = UWPixelOps.Opaque(lOPixel);
				}
			}
		}
	}
}
