using System;
using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE MODERN CHARACTER TAB'S ROWS, engine-free (cleanup plan 2 step F-i, 2026-12-15, D75 (a); until then constants
	/// and arithmetic in UWModernPanel, which now places its texts by these and measures the name alone): the tab in
	/// original pixels from its top - the minimap's head when pinned, the name line, the page, a rule, the six values in
	/// three columns, a rule, the skills' heading and the twenty skills in two columns of ten - the rows all of it needs,
	/// and the order in which the class line gives way when the name does not fit beside it.
	/// </summary>
	public static class UWCharacterRows
	{
		/// <summary>The tab's width.</summary>
		public const int Width = 96;

		/// <summary>The room under the panel down to the screen's edge.</summary>
		public const int BottomMargin = 4;

		/// <summary>The minimap in the pinned panel's head: square, as wide as the panel's inside, the name two rows
		/// below it.</summary>
		public const int HeadSize = Width - UWHudArt.LeatherLeft - UWHudArt.LeatherRight;

		public const int NameTop = 4;

		public const int HeadRows = UWHudArt.LeatherTop + HeadSize + 2 - NameTop;

		public const int PageTop = 15;

		/// <summary>Below the page: a gap and a rule, the two rows of values, a rule and the skills' heading.</summary>
		public const int BelowPageRows = 3 + 3 + 26 + 3 + 8;

		/// <summary>The values' columns and the rows from one line of values to the next.</summary>
		public const int ValueColumns = 3;

		public const int ValueLineRows = 12;

		/// <summary>The skills down a column.</summary>
		public const int SkillRows = 10;

		public const float SkillRowHeight = 6f;

		/// <summary>The rows the tab needs, the frame included - with the minimap's head or without; piPageHeight the
		/// running game's page (UWPaperdollGeometry.Page).</summary>
		public static int Rows(bool pbHead, int piPageHeight)
		{
			return (pbHead ? HeadRows : 0) + PageTop + piPageHeight
				+ BelowPageRows + (int)Math.Ceiling(SkillRows * SkillRowHeight) + UWHudArt.LeatherBottom + 1;
		}

		/// <summary>A value's column (0 to 2) and its line (0 or 1).</summary>
		public static int ValueColumn(int piValue)
		{
			return piValue % ValueColumns;
		}

		public static int ValueLine(int piValue)
		{
			return piValue / ValueColumns;
		}

		/// <summary>A skill entry's column (0 or 1) and its row in it, counted from 1.</summary>
		public static int SkillColumn(int piEntry)
		{
			return piEntry / SkillRows;
		}

		public static int SkillRow(int piEntry)
		{
			return (piEntry % SkillRows) + 1;
		}

		/// <summary>The class line as it gives way to a long name (per user, 2026-10-13): whole ("Fighter, level 3"),
		/// then without the word "level" ("Fighter 3"), then the level alone ("3"). The name shrinks against each in turn
		/// and is cut only after the last.</summary>
		public static string[] ClassLines(string psClassWithLevel, string psClassName, string psLevel)
		{
			return new[] { psClassWithLevel, psClassName + " " + psLevel, psLevel };
		}
	}
}
