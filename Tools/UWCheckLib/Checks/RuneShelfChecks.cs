using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The rune selection and the rune bag page's hit tests live in UWRuneShelfModel, the
    /// castability checks in UWSpellCasting.CanCast. Pinned: append-then-trim, a cast starting a
    /// new shelf (also across a restore), Put and Load, the sequence helpers, the hit test of both
    /// schemes with its edges (the original's gapless 18 x 15 cells), the clear strip, and the order of
    /// CanCast's reasons.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckRuneShelf()
        {
            Check.Group("Rune shelf (UWRuneShelfModel, UWSpellCasting.CanCast - cleanup step 5.10)");

            UWProgramRun run = new UWProgramRun();
            UWRuneShelfModel shelf = new UWRuneShelfModel(null, UWGame.Uw1, run);

            // Put clears the flag of a cast, so the checks below start from a known state.
            shelf.Put(null);
            shelf.Add(1);
            shelf.Add(2);
            shelf.Add(3);
            shelf.Add(4);
            Check.Str("shelf: the fourth rune pushes out the first", FormatRunes(shelf.Selected), "2 3 4");

            shelf.NoteCast();
            shelf.Add(14);
            Check.Str("shelf: the first rune after a cast starts a new shelf (mous_in_rune)", FormatRunes(shelf.Selected), "14");

            shelf.Add(8);
            Check.Str("shelf: ... and the next one appends again", FormatRunes(shelf.Selected), "14 8");

            shelf.NoteCast();
            shelf.Put(new[] { 8, 11, 14, 15 });
            Check.Str("shelf: Put replaces, at most three", FormatRunes(shelf.Selected), "8 11 14");
            shelf.Put(new[] { 8, 11 });
            shelf.Add(14);
            Check.Str("shelf: a laid spell counts as a whole one, the next rune starts anew (per user 2026-11-26)", FormatRunes(shelf.Selected), "14");

            shelf.Put(new[] { 8, 11 });
            ExpectInt("shelf: In Lor is sequence 8568", shelf.Sequence, 8568);
            ExpectInt("shelf: an empty slot reads as the empty rune", shelf.RuneInSlot(2), UWRunicMagic.EmptyRune);
            ExpectInt("shelf: ... and so does a slot past the list", shelf.RuneInSlot(-1), UWRunicMagic.EmptyRune);
            shelf.Clear();
            ExpectInt("shelf: Clear empties it", shelf.Selected.Count, 0);
            ExpectInt("shelf: the empty shelf is the empty sequence", shelf.Sequence, UWRunicMagic.EmptySequence);

            // Load: the save game's slots (PLAYER.DAT 0x47), an empty one skipped; the flag of a
            // cast before the restore survives it (as in the original).
            UWPlayerRecordUw1 player = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            player.Record[0x47] = 8;
            player.Record[0x48] = UWPlayerFile.NoRune;
            player.Record[0x49] = 11;

            player.TryLearnRuneStone(UWPlayerFile.FirstRuneObjectId + 8);
            player.TryLearnRuneStone(UWPlayerFile.FirstRuneObjectId + 11);

            shelf.Load(player);
            Check.Str("shelf: Load skips the empty slot", FormatRunes(shelf.Selected), "8 11");

            UWRuneShelfModel restored = new UWRuneShelfModel(null, UWGame.Uw1, run);

            shelf.NoteCast();
            restored.Load(player);
            restored.Add(14);
            Check.Str("shelf: a cast before a restore still empties the restored hollow", FormatRunes(restored.Selected), "14");

            // The sequence helpers.
            Check.Str("sequence: RunesOf In Lor", FormatRunes(UWRuneShelfModel.RunesOf(8568)), "8 11");
            ExpectInt("sequence: SequenceOf In Lor", UWRuneShelfModel.SequenceOf(new[] { 8, 11 }), 8568);
            ExpectBool("sequence: In Lor is in this bag", player.HasRunes(8568), true);
            ExpectBool("sequence: In Ort is not", player.HasRunes(UWRuneShelfModel.SequenceOf(new[] { 8, 14 })), false);

            CheckRuneShelfRecord();
            CheckRuneShelfHits();
            CheckCanCast(player);
        }

        /// <summary>A shelf over a record (both games play on it): every change stands in the record at once, a load is no
        /// change, and the flag of a cast is each game's own.</summary>
        private static void CheckRuneShelfRecord()
        {
            UWPlayerRecordUw2 saved = UWPlayerRecordUw2.NewWithoutSave();
            UWPlayerStore record = new UWPlayerStore();
            UWProgramRun run = new UWProgramRun();
            UWRuneShelfModel shelf = new UWRuneShelfModel(record, UWGame.Uw2, run);

            record.Replace(saved);
            saved.WriteShelf(new[] { 3, 4 });

            shelf.Load(saved);
            shelf.Add(5);
            shelf.Add(6);
            Check.Str("shelf over a record: the fourth rune pushes out the first, the record has it at once", RecordShelf(saved, UWGame.Uw2), "4 5 6");

            shelf.NoteCast();
            Check.Str("shelf over a record: a cast sets its own game's flag, not the other's",
                run.CastSinceLastRune(UWGame.Uw2) + " " + run.CastSinceLastRune(UWGame.Uw1), "True False");
            shelf.Add(14);
            Check.Str("shelf over a record: the first rune after the cast starts a new shelf", RecordShelf(saved, UWGame.Uw2), "14");
            shelf.Clear();
            Check.Str("shelf over a record: Clear empties the record's too", RecordShelf(saved, UWGame.Uw2), string.Empty);
        }

        /// <summary>The shelf a record holds, as a shelf loaded from it shows it.</summary>
        private static string RecordShelf(UWPlayerFile record, UWGame game)
        {
            UWRuneShelfModel shelf = new UWRuneShelfModel(null, game, new UWProgramRun());

            shelf.Load(record);

            return FormatRunes(shelf.Selected);
        }

        /// <summary>The page's grid (8/5, pitch 18/15) and the original's cells on it.</summary>
        private static void CheckRuneShelfHits()
        {
            System.Func<int, bool> all = rune => true;
            System.Func<int, bool> none = rune => false;
            System.Func<int, bool> notFirst = rune => rune != 0;
            UWRuneTabletGeometry uw1 = UWRuneTabletGeometry.Uw1;

            ExpectInt("grid: rune 5's left", uw1.SlotLeft(5), 26);
            ExpectInt("grid: rune 5's top", uw1.SlotTop(5), 20);

            // The click area: the panel's mouse region (BeginInventory, INVPANEL.C:161) on the page.
            ExpectBool("area: the panel's mouse region, x 0xF0 to 0x13B, y 0x52 to 0xBD from the bottom",
                UWClassicLayout.RuneShelf.HitLeft == 0xF0 - UWClassicLayout.Panel.Left
                && UWClassicLayout.RuneShelf.HitRight == 0x13B - UWClassicLayout.Panel.Left
                && UWClassicLayout.RuneShelf.HitTop == 199 - 0xBD - UWClassicLayout.Panel.Top
                && UWClassicLayout.RuneShelf.HitBottom == 199 - 0x52 - UWClassicLayout.Panel.Top, true);
            ExpectBool("area: the clear strip is its rows y < 0x12 (mous_in_rune)",
                UWClassicLayout.RuneShelf.ClearBottom == UWClassicLayout.RuneShelf.HitBottom
                && UWClassicLayout.RuneShelf.ClearTop == UWClassicLayout.RuneShelf.HitBottom - 0x12 + 1, true);

            // Both schemes: the original's gapless 18 x 15 cells.
            ExpectInt("cell: the first compartment's corner", uw1.RuneCellAt(8f, 5f, all), 0);
            ExpectInt("cell: the region's top-left pixel", uw1.RuneCellAt(4f, 3f, all), 0);
            ExpectInt("cell: above the region nothing", uw1.RuneCellAt(10f, 2.9f, all), -1);
            ExpectInt("cell: left of the region nothing", uw1.RuneCellAt(3.9f, 10f, all), -1);
            ExpectInt("cell: the first column ends on x 24", uw1.RuneCellAt(24.9f, 10f, all), 0);
            ExpectInt("cell: the second begins on 25", uw1.RuneCellAt(25f, 10f, all), 1);
            ExpectInt("cell: the third begins on 43", uw1.RuneCellAt(43f, 10f, all), 2);
            ExpectInt("cell: the fourth begins on 61", uw1.RuneCellAt(61f, 10f, all), 3);
            ExpectInt("cell: ... and ends on 78", uw1.RuneCellAt(78.9f, 10f, all), 3);
            ExpectInt("cell: x 79 is column 4, the next row's first rune", uw1.RuneCellAt(79f, 10f, all), 4);
            ExpectInt("cell: ... below the last row nothing", uw1.RuneCellAt(79f, 85f, all), -1);
            ExpectInt("cell: right of the region nothing", uw1.RuneCellAt(80f, 10f, all), -1);
            ExpectInt("cell: the first row ends on row 17", uw1.RuneCellAt(10f, 17.9f, all), 0);
            ExpectInt("cell: the second begins on 18, the compartment's bottom row", uw1.RuneCellAt(10f, 18f, all), 4);
            ExpectInt("cell: the gap between two compartments", uw1.RuneCellAt(23f, 19f, all), 4);
            ExpectInt("cell: the last row begins on 78", uw1.RuneCellAt(70f, 78f, all), 23);
            ExpectInt("cell: ... and ends on 92", uw1.RuneCellAt(70f, 92.9f, all), 23);
            ExpectInt("cell: the clear strip is no cell", uw1.RuneCellAt(70f, 93f, all), -1);
            ExpectInt("cell: a rune not in the bag", uw1.RuneCellAt(8f, 5f, none), -1);
            ExpectInt("cell: ... leaves its cell to nobody", uw1.RuneCellAt(10f, 17f, notFirst), -1);

            // Every pixel of the region: one rune or the clear strip, each rune's cell 18 x 15
            // (the first column 21 wide), all within one rectangle; only x 79 is the original's odd
            // column above.
            int missed = 0;
            int both = 0;
            int[] count = new int[UWPlayerFile.RuneCount];

            for (int row = UWClassicLayout.RuneShelf.HitTop; row <= UWClassicLayout.RuneShelf.HitBottom; row++)
            {
                for (int x = UWClassicLayout.RuneShelf.HitLeft; x < UWClassicLayout.RuneShelf.HitRight; x++)
                {
                    int rune = uw1.RuneCellAt(x + 0.5f, row + 0.5f, all);
                    bool clear = uw1.IsClearStrip(row);

                    if (rune < 0 && !clear)
                        missed++;
                    else if (rune >= 0 && clear)
                        both++;
                    else if (rune >= 0)
                        count[rune]++;
                }
            }

            ExpectInt("cells: no pixel of the region misses", missed, 0);
            ExpectInt("cells: no pixel is a rune and the clear strip", both, 0);

            bool sizes = true;

            for (int rune = 0; rune < UWPlayerFile.RuneCount; rune++)
                sizes &= count[rune] == (rune % UWClassicLayout.RuneShelf.Columns == 0 ? 21 : 18) * 15;

            ExpectBool("cells: 18 x 15 each, the first column 21 x 15", sizes, true);

            // The clear strip, both edge rows in.
            ExpectBool("clear strip: row 93", uw1.IsClearStrip(93f), true);
            ExpectBool("clear strip: row 110", uw1.IsClearStrip(110f), true);
            ExpectBool("clear strip: above it", uw1.IsClearStrip(92.9f), false);
            ExpectBool("clear strip: below it", uw1.IsClearStrip(110.1f), false);

            CheckRuneTabletUw2();
        }

        /// <summary>
        /// The second game's page: ShowRune's places, the panel's mouse
        /// region of BeginInventory, and for every pixel of it the same answer as mous_in_rune (uw2 RUNES.C:99-104),
        /// written out here as the classic page of UWGameScreenUw2 computes it on the screen.
        /// </summary>
        private static void CheckRuneTabletUw2()
        {
            UWRuneTabletGeometry uw2 = UWRuneTabletGeometry.Uw2;
            System.Func<int, bool> all = rune => true;

            ExpectInt("uw2 page: 79 wide", uw2.PageWidth, 79);
            ExpectInt("uw2 page: 112 high", uw2.PageHeight, 112);
            ExpectInt("uw2 grid: rune 0's left, x 0xF1 on the screen", uw2.SlotLeft(0), 6);
            ExpectInt("uw2 grid: rune 0's top, y 0xBC from the bottom", uw2.SlotTop(0), 4);
            ExpectInt("uw2 grid: rune 5's left", uw2.SlotLeft(5), 24);
            ExpectInt("uw2 grid: rune 5's top", uw2.SlotTop(5), 19);
            ExpectInt("uw2 grid: rune 23's top, the last row", uw2.SlotTop(23), 79);
            ExpectBool("uw2 area: x 0xF0 to 0x13B, y 0x51 to 0xBE from the bottom",
                uw2.HitLeft == 5 && uw2.HitRight == 80 && uw2.HitTop == 2 && uw2.HitBottom == 111, true);
            ExpectBool("uw2 area: the clear strip its rows y < 0x12", uw2.ClearTop == 94 && uw2.ClearBottom == 111, true);
            ExpectBool("uw2 area: the page's game (its tablet opaque)", uw2.TabletOpaque && !UWRuneTabletGeometry.Uw1.TabletOpaque, true);

            int differ = 0;
            int runes = 0;
            int clear = 0;

            for (int row = uw2.HitTop; row <= uw2.HitBottom; row++)
            {
                for (int x = uw2.HitLeft; x <= uw2.HitRight; x++)
                {
                    // mous_in_rune on the screen: x and y from the bottom, relative to 0xF0 and 0x51.
                    int screenX = x + UWClassicLayoutUw2.Panel.Left;
                    int screenY = UWClassicLayout.Screen.Height - 1 - (row + UWClassicLayoutUw2.Panel.Top);
                    int relX = screenX - UWClassicLayoutUw2.Statistics.Left;
                    int relY = screenY - UWClassicLayoutUw2.Statistics.AreaBottomY;
                    bool originalClear = relY < UWClassicLayoutUw2.Runes.ClearStrip;
                    int original = -1;

                    if (!originalClear)
                    {
                        original = UWClassicLayoutUw2.Runes.TopRowFirst
                            - (((relY - UWClassicLayoutUw2.Runes.ClearStrip) / UWClassicLayoutUw2.Runes.StepY) << 2)
                            + (relX / UWClassicLayoutUw2.Runes.StepX);

                        if (original < 0 || original >= UWPlayerFile.RuneCount)
                            original = -1;
                    }

                    int ours = uw2.RuneCellAt(x + 0.5f, row + 0.5f, all);
                    bool oursClear = uw2.IsClearStrip(row);

                    if (ours != original || oursClear != originalClear)
                        differ++;
                    else if (oursClear)
                        clear++;
                    else if (ours >= 0)
                        runes++;
                }
            }

            ExpectInt("uw2 cells: every pixel of the region as mous_in_rune", differ, 0);
            ExpectInt("uw2 cells: the clear strip's pixels (76 x 18)", clear, 76 * 18);
            ExpectBool("uw2 cells: every row above it a rune or the region's odd last columns", runes > 0, true);
            ExpectInt("uw2 cell: off the region nothing", uw2.RuneCellAt(4.9f, 10f, all), -1);
        }

        /// <summary>CanCast: the bag first, then lookup, circle and mana as player_cast.</summary>
        private void CheckCanCast(UWPlayerFile bag)
        {
            int circleTwo = -1;

            foreach (UWRunicMagic.Spell spell in Session.RunicMagic.AllSpells)
            {
                if (Session.RunicMagic.CircleOf(spell) == 2 && spell.RuneSequence != UWRunicMagic.EmptySequence)
                {
                    circleTwo = spell.RuneSequence;
                    break;
                }
            }

            int noSpell = UWRuneShelfModel.SequenceOf(new[] { 0 });

            ExpectInt("circle: level 1", UWSpellCasting.CircleOf(1), 1);
            ExpectInt("circle: level 2", UWSpellCasting.CircleOf(2), 1);
            ExpectInt("circle: level 3", UWSpellCasting.CircleOf(3), 2);
            ExpectInt("circle: level 16", UWSpellCasting.CircleOf(16), 8);

            ExpectInt("can cast: In Lor at level 1 with 3 mana",
                (int)Session.SpellCasting.CanCast(8568, 1, 3, bag), (int)UWSpellCasting.CastCheckEnum.Ok);
            ExpectInt("can cast: 2 mana is too little",
                (int)Session.SpellCasting.CanCast(8568, 1, 2, bag), (int)UWSpellCasting.CastCheckEnum.NotEnoughMana);
            ExpectInt("can cast: a circle-2 spell at level 2",
                (int)Session.SpellCasting.CanCast(circleTwo, 2, 99, null), (int)UWSpellCasting.CastCheckEnum.NotExperienced);
            ExpectInt("can cast: ... at level 3",
                (int)Session.SpellCasting.CanCast(circleTwo, 3, 99, null), (int)UWSpellCasting.CastCheckEnum.Ok);
            ExpectInt("can cast: An alone is no spell",
                (int)Session.SpellCasting.CanCast(noSpell, 16, 99, null), (int)UWSpellCasting.CastCheckEnum.NotASpell);
            ExpectInt("can cast: a rune not in the bag comes first",
                (int)Session.SpellCasting.CanCast(noSpell, 1, 0, bag), (int)UWSpellCasting.CastCheckEnum.RuneMissing);
            ExpectInt("can cast: without a bag the runes are not asked",
                (int)Session.SpellCasting.CanCast(8568, 1, 3, null), (int)UWSpellCasting.CastCheckEnum.Ok);
        }

        private static string FormatRunes(IReadOnlyList<int> runes)
        {
            return string.Join(" ", runes);
        }
    }
}
