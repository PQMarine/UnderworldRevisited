#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE RUNE SHELF IN ONE PLACE: the up to three runes lying in the
    /// casting hollow (the original's player->shelf, kept with the save game at PLAYER.DAT 0x47),
    /// how a click adds, puts, clears and loads them. Which rune or strip of the rune bag's page (PANELS.GR 1)
    /// lies under a point is UWRuneTabletGeometry's, per game. The Unity views draw the shelf and turn screen points
    /// into the page's pixels: UWHudRunes and UWHudPanel for the classic frame, UWModernRunePanel and
    /// UWModernHud for the modern scheme. Whether a cast may start is UWSpellCasting.CanCast.
    ///
    /// ONE HIT RULE FOR BOTH SCHEMES: RuneCellAt (UWRuneTabletGeometry), the original's gapless cells. The original
    /// has no gaps between the cells: mous_in_rune
    /// (UnderworldExhumed RUNES.C:117) divides the whole panel into tiles of 18 columns by 15 rows
    /// with no gap between them - x from 3 in the panel's mouse area, rows from its bottom from 0x12
    /// on, below that the clear strip.
    ///
    /// BOTH GAMES: the session player's (UWSessionPlayer.RuneShelf). Every change goes into the record's shelf
    /// (player->shelf and nrunes) at once; whoever changes it draws it anew.
    /// </summary>
    public sealed class UWRuneShelfModel
    {
        /// <summary>The shelf of a game over the session's record (null writes no record) in a program run.</summary>
        public UWRuneShelfModel(UWPlayerStore? record, UWGame game, UWProgramRun program)
        {
            _record = record;
            _game = game;
            _program = program;
        }

        private readonly UWPlayerStore? _record;

        private readonly UWGame _game;

        private readonly UWProgramRun _program;

        /// <summary>No more than three: the fourth pushes out the left one. Matches the three slots in the save game
        /// (0x47-0x49).</summary>
        public const int Capacity = 3;

        /// <summary>
        /// A CAST STARTS A NEW SHELF (mous_in_rune and try_cast, UnderworldExhumed RUNES.C): every
        /// cast attempt from the hollow sets a flag - also "Not a spell" and one
        /// refused as too soon - and the next rune clicked empties the hollow first. After In Lor a
        /// click on Ort gives "Ort", not "In Lor Ort". Clicking the hollow again recasts as before.
        /// Without a cast in between the fourth rune still pushes out the first.
        ///
        /// ONE FLAG FOR THE WHOLE SESSION: the original's is a static byte that nothing resets, so a
        /// cast before restoring a game still empties the restored hollow at the first rune. Ours is the
        /// program run's (UWProgramRun.CastSinceLastRune), which a restore does not reset either.
        /// </summary>
        private bool CastSinceLastRune
        {
            get => _program.CastSinceLastRune(_game);
            set => _program.NoteCastSinceLastRune(_game, value);
        }

        /// <summary>The record has the change at once.</summary>
        private void Written()
        {
            _record?.File?.WriteShelf(_selected);
        }

        private readonly List<int> _selected = new List<int>(Capacity);

        /// <summary>The selected runes, from left to right.</summary>
        public IReadOnlyList<int> Selected
        {
            get { return _selected; }
        }

        /// <summary>The selection as a rune sequence (UWRunicMagic.GetSequence), empty slots as
        /// UWRunicMagic.EmptyRune.</summary>
        public int Sequence
        {
            get { return SequenceOf(_selected); }
        }

        /// <summary>The rune at the given slot, or the empty value.</summary>
        public int RuneInSlot(int slot)
        {
            return slot >= 0 && slot < _selected.Count
                ? _selected[slot]
                : UWRunicMagic.EmptyRune;
        }

        /// <summary>A rune into the hollow, appended on the right - from the fourth on the left one
        /// drops out, and the first rune after a cast starts a new shelf (CastSinceLastRune).</summary>
        public void Add(int rune)
        {
            if (CastSinceLastRune)
                _selected.Clear();

            CastSinceLastRune = false;

            _selected.Add(rune);

            while (_selected.Count > Capacity)
                _selected.RemoveAt(0);

            Written();
        }

        /// <summary>Puts the given runes into the casting hollow, replacing what lay there - for the
        /// help window's spell list and the modern panel's (a click equips a spell). The caller makes
        /// sure the runes are in the bag.</summary>
        public void Put(IReadOnlyList<int> runes)
        {
            _selected.Clear();

            // A LAID SPELL COUNTS AS A WHOLE SPELL: the next rune clicked by hand starts a new shelf, as after a cast, because
            // one hardly wants to add a single rune to a spell the help laid.
            CastSinceLastRune = true;

            for (int at = 0; runes != null && at < runes.Count && _selected.Count < Capacity; at++)
                _selected.Add(runes[at]);

            Written();
        }

        /// <summary>Empties the hollow - the clear strip, and Armageddon (UWPlayerCaster). The flag of
        /// the last cast stays, as clear_shelf leaves it (RUNES.C).</summary>
        public void Clear()
        {
            _selected.Clear();
            Written();
        }

        /// <summary>A cast from the hollow was tried (try_cast sets the flag before anything else):
        /// the next rune starts a new shelf.</summary>
        public void NoteCast()
        {
            CastSinceLastRune = true;
        }

        /// <summary>
        /// Takes over the three spell slots from the save game.
        ///
        /// They are at 0x47 in PLAYER.DAT, one byte per slot, 24 for empty (UWPlayerFile.NoRune). Whoever leaves
        /// the game with selected runes finds them in the hollow again on loading.
        ///
        /// The order matters: the list is filled from left to right, and a
        /// fourth rune pushes out the first. The flag of the last cast is the program run's and stays,
        /// and nothing is written: a load, not a change. Null leaves the hollow empty.
        /// </summary>
        public void Load(UWPlayerFile player)
        {
            _selected.Clear();

            for (int slot = 0; player != null && slot < Capacity; slot++)
            {
                int rune = player.ShelfRune(slot);

                if (rune < UWPlayerFile.RuneCount)
                    _selected.Add(rune);
            }
        }

        // ------------------------------------------------- Rune sequences

        /// <summary>The runes of a sequence, first to last, empty slots left out.</summary>
        public static List<int> RunesOf(int sequence)
        {
            List<int> runes = new List<int>(Capacity);

            for (int shift = 10; shift >= 0; shift -= 5)
            {
                int rune = (sequence >> shift) & 0x1F;

                if (rune < UWRunicMagic.EmptyRune)
                    runes.Add(rune);
            }

            return runes;
        }

        /// <summary>The sequence of up to three runes, missing ones as UWRunicMagic.EmptyRune.</summary>
        public static int SequenceOf(IReadOnlyList<int> runes)
        {
            int first = runes != null && runes.Count > 0 ? runes[0] : UWRunicMagic.EmptyRune;
            int second = runes != null && runes.Count > 1 ? runes[1] : UWRunicMagic.EmptyRune;
            int third = runes != null && runes.Count > 2 ? runes[2] : UWRunicMagic.EmptyRune;

            return UWRunicMagic.GetSequence(first, second, third);
        }
    }
}
