#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER STORE OF BOTH GAMES: PLAYER.DAT's record as the session holds it - the one place of the character's numbers,
    /// which UWPlayerVitals moves by the rules. Held by the session's player (UWSessionPlayer.Record), one
    /// for the session; File is null in a second-game session begun without a save until a character is made.
    ///
    /// THE RECORD IS THE CHARACTER: his name, his class, his runes, his load are read from it when they are asked for
    /// (UWPlayerFile), and what play changes on them is written into it. The first game's has 0xD2 bytes, the second's
    /// 0x37D; what only one of them keeps is asked of FileUw1 or FileUw2, null in the other game, so no rule of one game
    /// reads the other's bytes.
    ///
    /// WHAT IT ADDS TO THE RECORD: one owner that says when the record is another one (Replace), so the vitals start anew
    /// from the announcement and need not compare the record every frame.
    ///
    /// NOT CLEARED WITH THE SCENE (UWSessionPlayer.Clear): the record outlives the level change's scene.
    /// </summary>
    public sealed class UWPlayerStore
    {
        /// <summary>The record, null without one - either game's.</summary>
        public UWPlayerFile? File { get; private set; }

        /// <summary>The record when it is the second game's, else null: what the second game's rules read.</summary>
        public UWPlayerRecordUw2? FileUw2 => File as UWPlayerRecordUw2;

        /// <summary>File when it is the first game's record, else null: the quest flags, variables and
        /// story flags of UWGameSession live in it.</summary>
        public UWPlayerRecordUw1? FileUw1 => File as UWPlayerRecordUw1;

        /// <summary>The record is another one (not raised for the same record handed in again).</summary>
        public event Action? Replaced;

        /// <summary>The record is a character just made, not yet in any save game (the first game saves only him or a loaded
        /// one).</summary>
        public bool IsNewCharacter { get; private set; }

        /// <summary>The record from now on: a save's, a new character's, or the one a save without a record made.</summary>
        public void Replace(UWPlayerFile? file, bool isNewCharacter = false)
        {
            if (file == File)
                return;

            File = file;
            IsNewCharacter = isNewCharacter;
            Replaced?.Invoke();
        }

        /// <summary>
        /// THE DRAWN WEAPON: the record's bit, as the original keeps it (player->drawn - the
        /// first game's bit 1 of byte 0x5F, the second game's bit 0 of 0x60), which pick_fightmode and punt_fightmode set and
        /// the creatures, the conversations (play_drawn) and the barter read. False without a record.
        /// </summary>
        public bool IsWeaponDrawn => File != null && File.IsWeaponDrawn;

        /// <summary>The weapon drawn or put away in the record (nothing without one).</summary>
        public void WriteWeaponDrawn(bool drawn) => File?.WriteWeaponDrawn(drawn);
    }
}
