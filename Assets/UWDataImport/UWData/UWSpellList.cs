using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE MODERN SPELL LIST'S ENTRIES, engine-free (cleanup plan 2 step F-i, 2026-12-15, D75 (a); until then built
	/// inside UWModernRunePanel, which now makes a text, an icon and a rule for each entry of this list): the running
	/// game's spells (UWRunicMagic.AllSpells) in their order, those without runes left out and the hidden ones
	/// (UWKnowledgeSources.HiddenSpells) only where their bit is set, a heading before each new circle with that circle's
	/// first mana cost; each entry's top and height in original rows from the list's top. Built when the shown hidden
	/// spells change (GitHub issue 19), not every frame.
	/// </summary>
	public static class UWSpellList
	{
		/// <summary>A circle's heading, in original rows.</summary>
		public const int HeadingRows = 11;

		/// <summary>A spell's row, in original rows.</summary>
		public const int SpellRows = 12;

		/// <summary>The room under the last entry.</summary>
		public const int BottomRows = 2;

		/// <summary>An entry: a circle's heading (Sequence -1, ManaCost the circle's first) or a spell.</summary>
		public struct Entry
		{
			public int Circle;

			public int Sequence;

			public UWRunicMagic.Spell Spell;

			public int ManaCost;

			/// <summary>Its top in original rows from the list's top, and its height.</summary>
			public int Top;

			public int Rows;

			public bool IsHeading => Sequence < 0;
		}

		/// <summary>Whether the list shows a spell with these hidden spells shown (a bit each, in the order of
		/// UWKnowledgeSources.HiddenSpells): every spell the manual names, the others only where their bit is set.</summary>
		public static bool Shows(UWRunicMagic.Spell pOSpell, int piShownHidden)
		{
			int liAt = Array.IndexOf(UWKnowledgeSources.HiddenSpells, pOSpell.Index);

			return liAt < 0 || (piShownHidden & (1 << liAt)) != 0;
		}

		/// <summary>The entries for these hidden spells shown, and the rows of the whole list (BottomRows included).</summary>
		public static List<Entry> Build(int piShownHidden, out int piListRows)
		{
			List<Entry> lOEntries = new List<Entry>();
			int liCircle = 0;
			int liTop = 0;

			foreach (UWRunicMagic.Spell lOSpell in UWRunicMagic.AllSpells)
			{
				if (lOSpell.RuneSequence == UWRunicMagic.EmptySequence || !Shows(lOSpell, piShownHidden))
					continue;

				if (lOSpell.Level != liCircle)
				{
					liCircle = lOSpell.Level;
					lOEntries.Add(new Entry { Circle = liCircle, Sequence = -1, ManaCost = lOSpell.ManaCost, Top = liTop, Rows = HeadingRows });
					liTop += HeadingRows;
				}

				lOEntries.Add(new Entry { Circle = liCircle, Sequence = lOSpell.RuneSequence, Spell = lOSpell, Top = liTop, Rows = SpellRows });
				liTop += SpellRows;
			}

			piListRows = liTop + BottomRows;

			return lOEntries;
		}
	}
}
