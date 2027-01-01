#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S PLAYER RECORD AS THE SESSION USES IT:
    /// what both games keep alike is UWPlayerFile's; here is what the first game keeps in its own place - the quest flags,
    /// the game variables, the story's bits, the settings, the alarm -, read and written in the session's PLAYER.DAT record
    /// (UWPlayerStore.FileUw1) as UWPlayerRecordUw2 does it for the second game. Offsets are the deciphered record's
    /// (player.h of UnderworldExhumed; the reference UnderworldGodot counts the file's key byte too and is one higher).
    ///
    /// The quest flags (BABLHACK.C get_quest/set_quest): 0 to 31 one bit each from 0x65 (a value other than zero sets
    /// the bit, so it reads back as 1), 32 to 36 a byte each from 0x69, 37 the dreams' word at 0x6E. The game variables:
    /// a byte each from 0x70, six bits kept (VariableMask). A save with five puzzles solved holds the values exactly where
    /// the variable traps expect them: variables 31, 32 and 33 the counting puzzle on level 5, 16 one of the two targets on
    /// level 3, 27 the target on level 4, 50 and 51 the markers on level 7.
    /// </summary>
    public sealed class UWPlayerRecordUw1 : UWPlayerFile
    {
        private UWPlayerRecordUw1()
            : base(UWGame.Uw1)
        {
        }

        /// <summary>A save game's PLAYER.DAT; null when it is shorter than the key, the record and the count word.</summary>
        public static UWPlayerRecordUw1? Read(byte[] file)
        {
            UWPlayerRecordUw1 record = new UWPlayerRecordUw1();

            return record.TakeBytes(file) ? record : null;
        }

        /// <summary>The record from a file without key and cipher (ToPlain, DATA's template); null when it is too short.</summary>
        public static UWPlayerRecordUw1? FromPlain(byte[] plain)
        {
            UWPlayerRecordUw1 record = new UWPlayerRecordUw1();

            return record.TakePlain(plain) ? record : null;
        }

        /// <summary>
        /// The PLAYER.DAT of a folder, null without one: a save's has the key byte and the cipher, the template in the data
        /// folder ("GRONKEY") has neither. The template is no character: from 0x34 it holds numbers that match nothing
        /// (vitality 35 of 0, mana 188, level 0, experience in the millions).
        /// </summary>
        public static UWPlayerRecordUw1? Load(string folder)
        {
            string file = Path.Combine(folder, UWSaveCodec.PlayerFileName);

            if (!File.Exists(file))
                return null;

            byte[] raw = File.ReadAllBytes(file);

            return IsPlainTemplate(raw) ? FromPlain(raw) : Read(raw);
        }

        /// <summary>Whether a file carries its name in plain text: the template without key and cipher.</summary>
        public static bool IsPlainTemplate(byte[] raw)
        {
            if (raw.Length < 2)
                return true;

            return raw[0] >= 'A' && raw[0] <= 'Z' && (raw[1] == 0 || (raw[1] >= 'A' && raw[1] <= 'Z'));
        }

        /// <summary>A record of nothing but zeros, without an inventory.</summary>
        public static UWPlayerRecordUw1 Blank()
        {
            UWPlayerRecordUw1 blank = new UWPlayerRecordUw1();

            blank.TakeParts(new byte[Uw1RecordSize], 1, new byte[NewWorkspaceSize]);

            return blank;
        }

        // ------------------------------------------------- A new character

        private const int NewHunger = 0xC0;

        /// <summary>The original writes 0x40, not the reference's 0x30 (read from a save made fresh in the original).</summary>
        private const int NewFatigue = 0x40;

        /// <summary>InitPlayer_ovr098_0 writes 0x40 to 0x3B, "food health regen bonus" in the disassembly.</summary>
        private const int NewMealHeal = 0x40;

        private const int NewClock = 0x10B3000;

        internal const int TalismanCount = 8;

        /// <summary>Sound on, music on, detail level three (SettingsOffset). 30, 00 and 00 for this, the next byte and the
        /// alarm's kind made the original refuse the save; 35, 08 and FF are a fresh save's.</summary>
        private const int NewSettings = 0x35;

        /// <summary>0xB6 starts a word with the movement state (fps, bits 0-2) and the terrain under the player (bits 3-10).</summary>
        private const int MotionStateOffset = 0xB6;

        private const int NewMotionState = 0x08;

        /// <summary>Carrying capacity in tenths of a stone per point of strength: strength 15 carries 300, 21 carries 420, a
        /// character freshly made in the original with strength 25 carries 500. The docs' 300 + 13 * strength is the second
        /// game's.</summary>
        internal const int WeightPerStrength = 20;

        /// <summary>
        /// THE NEW CHARACTER'S PLAYER.DAT, NOT from the template in the data folder (Load): the original builds the file itself,
        /// and so does the reference (playerdat.InitEmptyPlayer). All zero, then what the creation chose, the fixed starting
        /// values, the first game variable that is not zero - the bullfrog puzzle's attempts -, the eight talismans, and an
        /// empty inventory. He stands on level 1 on the start square (the reference: uimanager_mainmenu.JourneyOnwards),
        /// at UWNewCharacter.StartZ.
        /// </summary>
        public static UWPlayerRecordUw1 NewCharacter(UWNewCharacter character)
        {
            UWPlayerRecordUw1 made = Blank();

            made.EnsurePlayerObject();
            made.TakeCreation(character, character.Strength * character.Rules.Inventory.CarryPerStrength, !character.IsLeftHanded);

            made.Hunger = NewHunger;
            made.Fatigue = NewFatigue;
            made.MealHeal = NewMealHeal;
            made.GameClock = NewClock;
            made.SetMoonstoneLevel(character.Rules.Levels.NewMoonstone + 1);
            made.SetQuest(TalismanQuestFlag, TalismanCount);

            UWRulesStory.BullfrogRules bullfrog = character.Rules.Story.Bullfrog;

            made.SetVariable(bullfrog.VarRetries, bullfrog.RetriesAtStart);

            made.Record[EasyOffset] = (byte)character.Difficulty;
            made.Record[SettingsOffset] = NewSettings;
            made.Record[MotionStateOffset] = NewMotionState;
            made.Record[AlarmKindOffset] = UWCritterAlarm.NoKind;

            made.WritePosition(((character.StartTileX & 0xFF) << 8) | 0x80, ((character.StartTileY & 0xFF) << 8) | 0x80,
                character.StartZ, 0, 1);

            return made;
        }

        // ------------------------------------------------- The player object

        /// <summary>
        /// THE PLAYER OBJECT, 27 bytes at the workspace's start - the same record as a mobile object of the level, and in
        /// LEV.ARK it appears a second time as object 1 of the level the character is on (the reference:
        /// PlayerObjectStoragePTR). In the original's saves both copies match except for byte 0 (7F here, 3F in the level) and
        /// the link in bytes 6/7 (1 here with a non-empty inventory, 0 in the level):
        ///
        ///   0/1    7F 20 - object 127, bit 13 set
        ///   2/3    zpos, heading (8 steps), fine offset Y and X (each 0 to 7)
        ///   6/7    link: 1 if the inventory has records
        ///   8      hit points
        ///   15     2C for a fresh character
        ///   16/17  tile: X in bits 10-15, Y in bits 4-9
        ///   1A     FD
        ///
        /// Both copies must be written: with zeros here and garbage from DATA\LEV.ARK in the level (readable text fragments) the
        /// original stays black on loading. An empty one gets this base form; what we do not know (the motion state in 9 to 14
        /// and 18) stays as it was.
        /// </summary>
        public void EnsurePlayerObject()
        {
            if (Workspace.Length < PlayerObjectSize || Workspace[0] != 0 || Workspace[1] != 0)
                return;

            Workspace[0] = 0x7F;
            Workspace[1] = 0x20;
            Workspace[0x15] = 0x2C;
            Workspace[0x1A] = 0xFD;
        }

        /// <summary>The player object as object 1 of a level: number 3F instead of 7F, no link; null when there is none.</summary>
        public byte[]? LevelPlayerSlot()
        {
            if (Workspace.Length < PlayerObjectSize || Workspace[0] == 0)
                return null;

            byte[] slot = new byte[PlayerObjectSize];

            System.Array.Copy(Workspace, slot, PlayerObjectSize);
            slot[0] &= 0x3F;
            slot[6] &= 0x3F;
            slot[7] = 0;

            return slot;
        }

        // ------------------------------------------------- The character

        protected override int BodyByteAt => 0x64;

        /// <summary>The difficulty (the reference: playerdat.difficuly).</summary>
        private const int EasyOffset = 0xB4;

        public override bool IsEasy => Record[EasyOffset] != 0;

        /// <summary>
        /// Three settings: bits 0-1 the sound effects (written from seg014_1DC5_754 and read back into it), bits 2-3 the music
        /// (seg014_1DC5_740, MusicEnabled_dseg_5c99_135), bits 4-7 the detail level (UnderworldExhumed player.h, detail:4). The
        /// writing side is ovr133 labels 8E to B9, the reading side labels 1A4 to 1C2, which hands both values straight to the
        /// two toggles. Zero is off, anything else is on; the original only ever writes 0 or 1.
        /// </summary>
        private const int SettingsOffset = 0xB5;

        private const int MusicShift = 2;

        private const int SettingMask = 3;

        public override bool SoundOn => (Record[SettingsOffset] & SettingMask) != 0;

        public override bool MusicOn => ((Record[SettingsOffset] >> MusicShift) & SettingMask) != 0;

        public override void WriteSoundAndMusic(bool sound, bool music)
        {
            Record[SettingsOffset] = (byte)((Record[SettingsOffset] & ~0x0F) | (sound ? 1 : 0) | ((music ? 1 : 0) << MusicShift));
        }

        /// <summary>nrunes: bits 2-3 of the story bits' byte (UnderworldExhumed player.h).</summary>
        private const int ShelfCountShift = 2;

        private const int ShelfCountMask = 3;

        public override int ShelfCount => (Record[StoryBitsOffset] >> ShelfCountShift) & ShelfCountMask;

        protected override void WriteShelfCount(int count)
        {
            Record[StoryBitsOffset] = (byte)((Record[StoryBitsOffset] & ~(ShelfCountMask << ShelfCountShift)) | (count << ShelfCountShift));
        }

        public override int ActiveSpellCount
        {
            get => (UWBinary.ReadU16(Record, ActiveSpellCountOffset) >> 6) & 0xF;
            internal set => UWBinary.Write16(Record, ActiveSpellCountOffset,
                (UWBinary.ReadU16(Record, ActiveSpellCountOffset) & 0xFC3F) | ((value & 0xF) << 6));
        }

        /// <summary>Bits 4-9 of the word, masked in.</summary>
        public override int Drunk
        {
            get => (UWBinary.ReadU16(Record, DrinkWordOffset) >> 4) & 0x3F;
            internal set => UWBinary.Write16(Record, DrinkWordOffset, (UWBinary.ReadU16(Record, DrinkWordOffset) & 0xFC0F) | ((value & 0x3F) << 4));
        }

        public override int Shrooms
        {
            get => (Record[DrinkWordOffset] >> 2) & 0x3;
            internal set => Record[DrinkWordOffset] = (byte)((Record[DrinkWordOffset] & 0xF3) | ((value & 0x3) << 2));
        }

        /// <summary>How many incense visions have been seen, 0 to 3: bits 0 and 1 of the drink's word (the reference:
        /// playerdatquest.IncenseCounter). The first three uses show the three visions in order, after that it is random
        /// (UWItemUse).</summary>
        public int IncenseCounter
        {
            get => Record[DrinkWordOffset] & IncenseMask;
            set => Record[DrinkWordOffset] = (byte)((Record[DrinkWordOffset] & ~IncenseMask) | (value & IncenseMask));
        }

        private const int IncenseMask = 0x3;

        /// <summary>
        /// player->lore[] (UnderworldExhumed player.h): get_skill writes the Lore skill at the dungeon level's number (1 to 8)
        /// on every attempt at Lore (SKILLS.C), CHARGEN.C clears it; UW.EXE reads it nowhere. Level 8 writes one byte past the
        /// eight, at 0xCA - kept, so the save matches the original's.
        /// </summary>
        private const int LoreOffset = 0xC2;

        public const int LoreLevelCount = 9;

        public override int LoreAt(int level) => level >= 0 && level < LoreLevelCount ? Record[LoreOffset + level] : 0;

        public override void NoteLoreAt(int level, int lore)
        {
            if (level >= 0 && level < LoreLevelCount)
                Record[LoreOffset + level] = (byte)lore;
        }

        // ------------------------------------------------- The kin alarm (UWCritterAlarm)

        /// <summary>player.h crithit, typehit, crithittime, hitx, hity (set_creatures_from_saved_game, CRITTIME.C): the victim's
        /// mobile index, 0 none; its kind, 0xFF none; the game clock at the blow; the victim's tile.</summary>
        private const int AlarmIndexOffset = 0xBA;

        private const int AlarmKindOffset = 0xBB;

        private const int AlarmTimeOffset = 0xBC;

        private const int AlarmTileXOffset = 0xC0;

        private const int AlarmTileYOffset = 0xC1;

        public int AlarmIndex => Record[AlarmIndexOffset];

        public int AlarmKind => Record[AlarmKindOffset];

        public uint AlarmTime => UWBinary.Read32(Record, AlarmTimeOffset);

        public int AlarmTileX => Record[AlarmTileXOffset];

        public int AlarmTileY => Record[AlarmTileYOffset];

        public void WriteAlarm(int index, int kind, uint time, int tileX, int tileY)
        {
            Record[AlarmIndexOffset] = (byte)index;
            Record[AlarmKindOffset] = (byte)kind;
            UWBinary.Write32(Record, AlarmTimeOffset, unchecked((int)time));
            Record[AlarmTileXOffset] = (byte)tileX;
            Record[AlarmTileYOffset] = (byte)tileY;
        }

        /// <summary>No victim: only its index and kind, the stale time and tile stay as in the original.</summary>
        public void WriteNoAlarm()
        {
            Record[AlarmIndexOffset] = 0;
            Record[AlarmKindOffset] = UWCritterAlarm.NoKind;
        }

        // ------------------------------------------------- The world's state

        public const int QuestBitsOffset = 0x65;

        public const int QuestBitCount = 32;

        public const int QuestBytesOffset = QuestBitsOffset + QuestBitCount / 8;

        /// <summary>The dreams' word (DreamQuestFlag).</summary>
        public const int DreamsOffset = 0x6E;

        public const int QuestCount = 38;

        /// <summary>Quest flag 36 counts the talismans still to be destroyed - eight.</summary>
        public const int TalismanQuestFlag = 36;

        /// <summary>Quest flag 37 holds the dream bits (UWSleepRules), a WORD (UnderworldExhumed player.h, uint16 dreams): the
        /// dreams 4 to 9 that SKILLS.C dream picks put bits 8 and 9 into byte 0x6F, so both bytes are read and
        /// written.</summary>
        public const int DreamQuestFlag = 37;

        public const int VariablesOffset = 0x70;

        /// <summary>How many there are neither the docs nor the reference say, both simply access them. 64 cover everything that
        /// occurs in the first game (the highest number used is 51) and stay within the record.</summary>
        public const int VariableCount = 64;

        /// <summary>A GAME VARIABLE KEEPS SIX BITS: the original masks every arithmetic result of the variable traps (397 and
        /// 398) with 0x3F, not only when storing it. The puzzle on level 3 relies on it: variable 16 is set to 56 and shifted
        /// left once, 112, of which 48 remains, and the trap there checks against 48. The variables are not the quest flags,
        /// which lie apart in the savegame (from 0x65).</summary>
        public const int VariableMask = 0x3F;

        /// <summary>The swim counter (UW.EXE SetPlayerDataOxB9_seg008_B, SwimSkillCheck_seg028_4AE): 0x60 on entering water,
        /// raised by failed swimming checks, subtracted from the eye height, above 0x78 the character drowns. Zero out of the
        /// water.</summary>
        public const int SwimCountOffset = 0xB9;

        public override int SwimCountAt => SwimCountOffset;

        /// <summary>The moonstone's level (low nibble) and the silver tree's (high nibble), "Silver Tree and Moonstone" in
        /// UWReverseEngineering. The moonstone's is the target of Gate Travel, zero for none: a fresh character's is 2, and on
        /// level 2 lies the only moonstone of the world (object 0x126 on tile 9/35, counted across all nine levels of
        /// LEV.ARK). The silver tree's is set by PlantSilverSeed_ovr143_12FB and cleared when the tree is taken back (seg040
        /// SilverTree) or by Armageddon; death teleports there (DeathAndResurrection_ovr143_1610).</summary>
        public const int StoryNibblesOffset = 0x5E;

        /// <summary>Bit 7 the Cup of Wonder has appeared (SpawnCupOfWonder_seg014_14C3, "or [bx+60h], 80h"), bit 6 the Key of
        /// Truth was chanted out of the shrine once (ChantMantraAtShrine_ovr143_48D label 621), bit 5 the orb destroyed, bit 4
        /// Armageddon cast, bits 2-3 the shelf's count.</summary>
        public const int StoryBitsOffset = 0x60;

        /// <summary>Bit 2 the talismans destroyable, set when Garamon is buried (UseBones_seg040_719, "or [bx+62h], 4"), bit 3
        /// Garamon buried.</summary>
        public const int EndgameBitsOffset = 0x62;

        /// <summary>The orb's mana kept when it was destroyed.</summary>
        public const int OrbManaOffset = 0xB0;

        public const int CupOfWonderBit = 0x80;

        public const int KeyOfTruthBit = 0x40;

        public const int OrbDestroyedBit = 0x20;

        /// <summary>Armageddon cast (uw1 player.h armageddon:1, bit 4 beside nrunes): every level entered afterwards is
        /// cleared. The record keeps it, so a save keeps it as the original's does.</summary>
        public const int ArmageddonBit = 0x10;

        public const int TalismansDestroyableBit = 0x04;

        public const int GaramonBuriedBit = 0x08;

        public override bool IsArmageddon => GetBit(StoryBitsOffset, ArmageddonBit);

        public override void SetArmageddon() => SetBit(StoryBitsOffset, ArmageddonBit, true);

        public int GetQuest(int quest)
        {
            if (quest < 0 || quest >= QuestCount)
                return 0;

            if (quest < QuestBitCount)
                return (Record[QuestBitsOffset + (quest >> 3)] >> (quest & 7)) & 1;

            if (quest == DreamQuestFlag)
                return UWBinary.ReadU16(Record, DreamsOffset);

            return Record[QuestBytesOffset + quest - QuestBitCount];
        }

        /// <summary>A bit set for any value but zero, a byte's
        /// low eight bits, the dreams' low sixteen.</summary>
        public void SetQuest(int quest, int value)
        {
            if (quest < 0 || quest >= QuestCount)
                return;

            if (quest < QuestBitCount)
            {
                int byteIndex = QuestBitsOffset + (quest >> 3);
                int bit = 1 << (quest & 7);

                Record[byteIndex] = (byte)(value != 0 ? Record[byteIndex] | bit : Record[byteIndex] & ~bit);

                return;
            }

            if (quest == DreamQuestFlag)
            {
                UWBinary.Write16(Record, DreamsOffset, value & 0xFFFF);

                return;
            }

            Record[QuestBytesOffset + quest - QuestBitCount] = (byte)(value & 0xFF);
        }

        public int GetVariable(int variable)
        {
            return variable >= 0 && variable < VariableCount ? Record[VariablesOffset + variable] & VariableMask : 0;
        }

        /// <summary>The value's six bits as the whole byte.</summary>
        public void SetVariable(int variable, int value)
        {
            if (variable >= 0 && variable < VariableCount)
                Record[VariablesOffset + variable] = (byte)(value & VariableMask);
        }

        public bool GetBit(int offset, int bit) => (Record[offset] & bit) != 0;

        public void SetBit(int offset, int bit, bool on)
        {
            Record[offset] = (byte)(on ? Record[offset] | bit : Record[offset] & ~bit);
        }

        // ------------------------------------------------- The vitals

        /// <summary>The game clock, a long: 0x3C00 a game minute, 0xE1000 an hour (the reference: playerdatclock.Minute and
        /// TwelveHourClock), so a day is 0x1518000.</summary>
        public const int ClockOffset = 0xCE;

        /// <summary>The byte holding the poison in bits 2-5 (bit 1 the drawn weapon) - the lower byte of the word whose
        /// bits 6-9 count the active spells (ActiveSpellCountOffset).</summary>
        public const int PoisonOffset = 0x5F;

        public const int ActiveSpellCountOffset = 0x5F;

        /// <summary>The word holding the mushrooms in bits 2-3 and the drink in bits 4-9 (a plot marker above).</summary>
        public const int DrinkWordOffset = 0x61;

        /// <summary>Bit 1 of the poison's byte: the weapon is drawn (player->drawn, UnderworldExhumed player.h; play_drawn).</summary>
        public const int WeaponDrawnBit = 0x02;

        public override bool IsWeaponDrawn => GetBit(PoisonOffset, WeaponDrawnBit);

        public override void WriteWeaponDrawn(bool drawn) => SetBit(PoisonOffset, WeaponDrawnBit, drawn);

        public override int Poison
        {
            get => (Record[PoisonOffset] >> 2) & 0xF;
            set => Record[PoisonOffset] = (byte)((Record[PoisonOffset] & 0xC3) | ((value & 0xF) << 2));
        }

        public override int GameClock
        {
            get => (int)((uint)UWBinary.ReadU16(Record, ClockOffset) | ((uint)UWBinary.ReadU16(Record, ClockOffset + 2) << 16));
            set => UWBinary.Write32(Record, ClockOffset, value);
        }

        public int MoonstoneLevel => Record[StoryNibblesOffset] & 0xF;

        public void SetMoonstoneLevel(int level)
        {
            Record[StoryNibblesOffset] = (byte)((Record[StoryNibblesOffset] & 0xF0) | (level & 0xF));
        }

        public int SilverTreeLevel => (Record[StoryNibblesOffset] >> 4) & 0xF;

        public void SetSilverTreeLevel(int level)
        {
            Record[StoryNibblesOffset] = (byte)((Record[StoryNibblesOffset] & 0x0F) | ((level & 0xF) << 4));
        }
    }
}
