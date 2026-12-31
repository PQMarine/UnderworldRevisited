#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MODERN SPELL LIST'S ENTRIES, engine-free: the running
    /// game's spells (UWRunicMagic.AllSpells) in their order, those without runes left out and the hidden ones
    /// (UWKnowledgeSources.HiddenSpells) only where their bit is set, a heading before each new circle with that circle's
    /// first mana cost; each entry's top and height in original rows from the list's top. UWModernRunePanel makes a text,
    /// an icon and a rule for each entry. Built when the shown hidden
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
        public static bool Shows(UWRunicMagic.Spell spell, int shownHidden)
        {
            int at = Array.IndexOf(UWKnowledgeSources.HiddenSpells, spell.Index);

            return at < 0 || (shownHidden & (1 << at)) != 0;
        }

        /// <summary>The entries for these hidden spells shown, and the rows of the whole list (BottomRows included).</summary>
        public static List<Entry> Build(UWRunicMagic magic, int shownHidden, out int listRows)
        {
            List<Entry> entries = new List<Entry>();
            int circle = 0;
            int top = 0;

            foreach (UWRunicMagic.Spell spell in magic.AllSpells)
            {
                if (spell.RuneSequence == UWRunicMagic.EmptySequence || !Shows(spell, shownHidden))
                    continue;

                if (magic.CircleOf(spell) != circle)
                {
                    circle = magic.CircleOf(spell);
                    entries.Add(new Entry { Circle = circle, Sequence = -1, ManaCost = magic.ManaCostOf(spell), Top = top, Rows = HeadingRows });
                    top += HeadingRows;
                }

                entries.Add(new Entry { Circle = circle, Sequence = spell.RuneSequence, Spell = spell, Top = top, Rows = SpellRows });
                top += SpellRows;
            }

            listRows = top + BottomRows;

            return entries;
        }
    }
}
