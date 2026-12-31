#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PLAYER RECORD AS THE SESSION USES IT:
    /// the fields of PLAYER.DAT's deciphered record (UWPlayerFile.Record) the session reads and writes, at the
    /// offsets of Underworld Exhumed's struct Player (uw2 include/player.h:20) - which agree with the first
    /// game's up to 0x5D and are UWPlayerFile's; here is what the second game keeps in its own place.
    ///
    /// The rules that run on the record alone are its parts: the Ethereal Void (Void), the automap that can be off (Automap),
    /// the story's cutscenes (Story) and the two moonstones (Moonstones).
    /// </summary>
    public sealed class UWPlayerRecordUw2 : UWPlayerFile
    {
        private UWPlayerRecordUw2()
            : base(UWGame.Uw2)
        {
            Void = new UWVoidRulesUw2(this);
            Automap = new UWAutomapStateUw2(this);
            Story = new UWStoryRulesUw2(this);
            Moonstones = new UWMoonstoneRulesUw2(this);
        }

        /// <summary>A save game's PLAYER.DAT; null when it is shorter than the key, the record and the count word.</summary>
        public static UWPlayerRecordUw2? Read(byte[] file)
        {
            UWPlayerRecordUw2 record = new UWPlayerRecordUw2();

            return record.TakeBytes(file) ? record : null;
        }

        /// <summary>A record made from its parts, its key from the name.</summary>
        public static UWPlayerRecordUw2 Create(byte[] record, int countWord, byte[] workspace)
        {
            UWPlayerRecordUw2 made = new UWPlayerRecordUw2();

            made.TakeParts(record, countWord, workspace);

            return made;
        }

        /// <summary>The Ethereal Void's sleep and way back, and Killorn's countdown.</summary>
        public UWVoidRulesUw2 Void { get; }

        /// <summary>The automap that can be off, and the map scraps' switch.</summary>
        public UWAutomapStateUw2 Automap { get; }

        /// <summary>The dreams and the cutscene a conversation leaves pending.</summary>
        public UWStoryRulesUw2 Story { get; }

        /// <summary>The two moonstones' places.</summary>
        public UWMoonstoneRulesUw2 Moonstones { get; }

        /// <summary>The last of the twenty skills (UWSkill.Swimming).</summary>
        public const int SwimmingSkill = 19;

        /// <summary>The name a session begun without a save is written with.</summary>
        public const string NoSaveName = "Avatar";

        /// <summary>The word of drawn (bit 0) and poison (bits 1-4).</summary>
        public const int StateWordOffset = 0x60;

        /// <summary>The byte of lefty (bit 0), female (bit 1), body (bits 2-4) and class (bits 5-7) - the
        /// first game's byte 0x63 one place on.</summary>
        public const int BodyByteOffset = 0x65;

        protected override int BodyByteAt => BodyByteOffset;

        /// <summary>nrunes: bits 1-2 of the word at 0x61 (UE include/player.h:20, combat/RUNES.C add_rune).</summary>
        public override int ShelfCount => (UWBinary.ReadU16(Record, StateWordOffset + 1) >> 1) & 3;

        protected override void WriteShelfCount(int count)
        {
            int word = UWBinary.ReadU16(Record, StateWordOffset + 1);

            UWBinary.Write16(Record, StateWordOffset + 1, (word & ~0x6) | ((count & 3) << 1));
        }

        /// <summary>Bits 5-8 of the word at 0x60.</summary>
        public override int ActiveSpellCount
        {
            get => (UWBinary.ReadU16(Record, StateWordOffset) >> 5) & 0xF;
            internal set => UWBinary.Write16(Record, StateWordOffset, (UWBinary.ReadU16(Record, StateWordOffset) & ~(0xF << 5)) | ((value & 0xF) << 5));
        }

        /// <summary>player->paralyzed (player.h, 0x305).</summary>
        public const int ParalysisOffset = 0x305;

        /// <summary>struct Player's swim_count (0x307): 0x60 on entering water, 0 out of it; above 0x50 the head is under
        /// and the swimming check runs (UWPlayerTerrainRules). Read and written through UWPlayerFile.SwimCount, either game's.</summary>
        public const int SwimCountOffset = 0x307;

        public override int SwimCountAt => SwimCountOffset;

        /// <summary>xclock[XC_DJINN]'s step at which lava bakes the oily mud on (parse_effect: 3 to 4 and 0x14E).</summary>
        public const int DjinnMudOnStage = 3;

        public const int DjinnMudBakedStage = 4;

        /// <summary>"The oily mud bakes on your skin." (block 1, 0x14E + 1).</summary>
        public const int MudBakesString = 0x14E + 1;

        public int Paralysis => Record[ParalysisOffset];

        public void SetParalysis(int value)
        {
            Record[ParalysisOffset] = (byte)value;
        }

        /// <summary>player->b60_11 (word 0x61 bit 3, player.h): Armageddon was cast, and every level entered
        /// afterwards is emptied (GAMEWRAP.C:450).</summary>
        private const int ArmageddonBit = 0x8;

        public override bool IsArmageddon => (UWBinary.ReadU16(Record, StateWordOffset + 1) & ArmageddonBit) != 0;

        public override void SetArmageddon()
        {
            UWBinary.Write16(Record, StateWordOffset + 1, UWBinary.ReadU16(Record, StateWordOffset + 1) | ArmageddonBit);
        }

        /// <summary>player->moonstones[index]: the level a moonstone was left on, 0 none (player.h, 0x5E).</summary>
        public int Moonstone(int index) => Record[MoonstonesOffset + index];

        /// <summary>player->moonstones[index] set (DoSpecialActions' drop, player_3dget's take).</summary>
        public void SetMoonstone(int index, int level) => Record[MoonstonesOffset + index] = (byte)level;

        /// <summary>The two moonstone places of player->moonstones.</summary>
        public const int MoonstoneCount = 2;

        /// <summary>quest_bytes[QB_LINES_OF_POWER]: a bit per world whose line of power is cut (player.h:130).</summary>
        public const int LinesOfPowerQuest = 128;

        /// <summary>quests[3] bit 2: all eight lines cut (SPELLS2.C:840).</summary>
        public const int AllLinesCutQuest = 14;

        /// <summary>quests[13] bit 0: the line of the ice caverns cut (SPELLS2.C:842).</summary>
        public const int IceLineCutQuest = 52;

        /// <summary>XC_DJINN: the djinn capture's progress (player.h:149).</summary>
        public const int DjinnClock = 3;

        /// <summary>The poison, 0 to 15 (bits 1-4 of the word at 0x60).</summary>
        public override int Poison
        {
            get => (UWBinary.ReadU16(Record, StateWordOffset) >> 1) & PoisonMask;
            set => Record[StateWordOffset] = (byte)((Record[StateWordOffset] & ~(PoisonMask << 1)) | ((value & PoisonMask) << 1));
        }

        /// <summary>The word holding shrooms (bits 4-5) and drunk (bits 6-11, player.h): not where the first game keeps them.</summary>
        public const int DrinkWordOffset = 0x61;

        private const int ShroomsShift = 4;

        private const int ShroomsMask = 0x3;

        private const int DrunkShift = 6;

        private const int DrunkMask = 0x3F;

        public override int Drunk
        {
            get => (UWBinary.ReadU16(Record, DrinkWordOffset) >> DrunkShift) & DrunkMask;
            internal set => WriteDrinkBits(DrunkMask, DrunkShift, value);
        }

        public override int Shrooms
        {
            get => (UWBinary.ReadU16(Record, DrinkWordOffset) >> ShroomsShift) & ShroomsMask;
            internal set => WriteDrinkBits(ShroomsMask, ShroomsShift, value);
        }

        private void WriteDrinkBits(int mask, int shift, int value)
        {
            UWBinary.Write16(Record, DrinkWordOffset, (UWBinary.ReadU16(Record, DrinkWordOffset) & ~(mask << shift)) | ((value & mask) << shift));
        }

        /// <summary>player->lefty as it stands: 1 for a right-hander, whose weapon is in slot 8 - lefty, the slot our
        /// right hand maps (IsLeftHanded reads the same bit).</summary>
        public bool LeftyBit => (Record[BodyByteOffset] & 1) != 0;

        /// <summary>
        /// Where the object in an Inventory[] slot lies in the workspace, or -1 for an empty slot: the slot
        /// holds the saved object's number in bits 6-15, object n at 0x5B + 8n (numbered from 1).
        /// </summary>
        public int SlotObjectOffset(int slot)
        {
            int number = Slot(slot);
            int at = UWPlayerFile.WorkspaceHeaderSize + (UWPlayerFile.SavedObjectSize * number);

            return number > 0 && at + UWPlayerFile.SavedObjectSize <= Workspace.Length ? at : -1;
        }

        /// <summary>The item id in a slot, -1 for an empty one.</summary>
        public int SlotItemId(int slot)
        {
            int at = SlotObjectOffset(slot);

            return at >= 0 ? UWObjectRecordCodec.ReadId(Workspace, at) : -1;
        }

        /// <summary>The quality (word 2, bits 0-5) of the object in a slot.</summary>
        public int SlotQuality(int slot)
        {
            int at = SlotObjectOffset(slot);

            return at >= 0 ? UWBinary.ReadU16(Workspace, at + 4) & 0x3F : 0;
        }

        /// <summary>The count a slot's stack shows: the quantity of an is_quant object below 0x200 (above it
        /// the link is special), else 1 (displayInventoryArray).</summary>
        public int StackCount(int slot)
        {
            int at = SlotObjectOffset(slot);

            if (at < 0 || !UWObjectRecordCodec.ReadIsQuantity(Workspace, at))
                return 1;

            int quantity = UWObjectRecordCodec.ReadQuantityOrLink(Workspace, at);

            return quantity < 0x200 && quantity > 1 ? quantity : 1;
        }

        /// <summary>A record of nothing but zeros, without an inventory.</summary>
        public static UWPlayerRecordUw2 Blank() => Create(new byte[Uw2RecordSize], 1, new byte[NewWorkspaceSize]);

        /// <summary>
        /// A record for a session begun without a save: the name (NoSaveName), its key, everything else zero,
        /// no saved objects - enough for the session to come back to, NOT a character the original could play
        /// (no vitality, no skills; it would come in dead).
        /// </summary>
        public static UWPlayerRecordUw2 NewWithoutSave()
        {
            byte[] record = new byte[UWPlayerFile.Uw2RecordSize];

            for (int at = 0; at < NoSaveName.Length; at++)
                record[at] = (byte)NoSaveName[at];

            record[AutomapByteOffset] = AutomapBit;
            record[MapScrapOffset] = NewMapScrap;

            return Create(record, 1, new byte[NewWorkspaceSize]);
        }

        // ------------------------------------------------- A new character (UW2 plan phase 3 step 5)

        /// <summary>init_char's fixed values (Underworld Exhumed uw2 game/CHARGEN.C:73-129) and the fields
        /// they go to (include/player.h:20-106).</summary>
        public const int MoonstonesOffset = 0x5E;

        /// <summary>Word 0x62's bit 4: the automap is on (player->automap).</summary>
        public const int AutomapByteOffset = 0x62;

        public const int AutomapBit = 0x10;

        public const int QuestBytesF6Offset = 0xF6;

        /// <summary>quest_bytes (0xE6)[QB_WORLDS_VISITED = 13]: a bit per world visited, the map's gem.</summary>
        public const int WorldsVisitedOffset = 0xE6 + 13;

        public const int MapScrapOffset = 0xF8;

        /// <summary>quests, 32 longs of four bits each, then the 16 quest bytes and bF6.</summary>
        public const int QuestsOffset = 0x66;

        public const int QuestBytesOffset = 0xE6;

        /// <summary>The numbered variables, 256 words (get_numbered_variable).</summary>
        public const int VariablesOffset = 0xF9;

        /// <summary>The 16 X clocks.</summary>
        public const int XClocksOffset = 0x36D;

        /// <summary>Setting X clock 0 moves the game clock by this per step (x_clock).</summary>
        public const int DayStepClock = 0x4B000;

        /// <summary>The word holding in_pits at bit 2 of byte 0x63.</summary>
        public const int PitsByteOffset = 0x63;

        public const int PitsBit = 4;

        public const int VoidBit = 2;

        private const int PoisonMask = 0xF;

        private const int QuestBitCount = 0x80;

        private const int QuestByteCount = 0x10;

        private const int VariableCount = 0x100;

        /// <summary>Female heads lie five places on in HEADS.GR (strt_converse).</summary>
        private const int FemaleHeads = 5;

        /// <summary>The player's head in HEADS.GR.</summary>
        public int BodyPortrait => (IsFemale ? FemaleHeads : 0) + Body;

        public override bool IsWeaponDrawn => (Record[StateWordOffset] & 1) != 0;

        /// <summary>The drawn weapon into bit 0 of the state word (player->drawn; pick_fightmode and punt_fightmode).</summary>
        public override void WriteWeaponDrawn(bool drawn)
        {
            Record[StateWordOffset] = (byte)(drawn ? Record[StateWordOffset] | 1 : Record[StateWordOffset] & ~1);
        }

        public override int GameClock
        {
            get => (int)ReadU32(Record, GameClockOffset);
            set => UWBinary.Write32(Record, GameClockOffset, value);
        }

        public bool IsInVoid => (Record[PitsByteOffset] & VoidBit) != 0;

        public bool IsInPits => (Record[PitsByteOffset] & PitsBit) != 0;

        /// <summary>The fight in the pits lost: the bit, the fighters, the pit record and Jospur's debt (player_is_dead).</summary>
        public void ClearPits()
        {
            if (!IsInPits)
                return;

            Record[PitsByteOffset] &= unchecked((byte)~PitsBit);

            for (int at = 0; at < PitFighterCount; at++)
                Record[PitFightersOffset + at] = 0;

            Record[QuestBytesOffset + PitRecordByte] = 0;
            Record[QuestBytesOffset + JospurDebtByte] = 0;
        }

        /// <summary>remove_opponent (WORLDEV.C): the creature's mobile index leaves the pit fighters; with one or none left
        /// the player is out of the pits. True when it was one of them.</summary>
        public bool RemovePitOpponent(int mobileIndex)
        {
            bool removed = false;
            int count = 0;

            for (int at = 0; at < PitFighterCount; at++)
            {
                if (Record[PitFightersOffset + at] == 0)
                    continue;

                count++;

                if (Record[PitFightersOffset + at] == mobileIndex)
                {
                    Record[PitFightersOffset + at] = 0;
                    removed = true;
                }
            }

            if (count <= 1)
                Record[PitsByteOffset] &= unchecked((byte)~PitsBit);

            return removed;
        }

        public const int PitFightersOffset = 0x360;

        public const int PitFighterCount = 5;

        /// <summary>player->pit_fighters[at]: a mobile index, 0 for none.</summary>
        public int PitFighter(int at) => at >= 0 && at < PitFighterCount ? Record[PitFightersOffset + at] : 0;

        /// <summary>QB_PIT_RECORD and QB_JOSPUR_DEBT.</summary>
        private const int PitRecordByte = 1;

        private const int JospurDebtByte = 5;

        /// <summary>get_quest: 0 to 127 bits, four to a long, 128 to 143 the bytes, above them bF6.</summary>
        public int GetQuest(int quest)
        {
            if (quest < 0)
                return 0;

            if (quest < QuestBitCount)
                return (int)((QuestLong(quest) >> (quest & 3)) & 1);

            return quest < QuestBitCount + QuestByteCount ? Record[QuestBytesOffset + quest - QuestBitCount] : Record[QuestBytesF6Offset];
        }

        /// <summary>set_quest: a value other than 0 or 1 is added in unmasked and spills into the next bits, as in
        /// the original; above 143 nothing.</summary>
        public void SetQuest(int quest, int value)
        {
            if (quest < 0)
                return;

            if (quest < QuestBitCount)
            {
                uint bit = 1u << (quest & 3);

                UWBinary.Write32(Record, QuestAt(quest), (int)((QuestLong(quest) & ~bit) + (uint)(value << (quest & 3))));
            }
            else if (quest < QuestBitCount + QuestByteCount)
                Record[QuestBytesOffset + quest - QuestBitCount] = (byte)value;
        }

        private static uint ReadU32(byte[] data, int at) => (uint)(UWBinary.ReadU16(data, at) | (UWBinary.ReadU16(data, at + 2) << 16));

        private static int QuestAt(int quest) => QuestsOffset + ((quest >> 2) * 4);

        private uint QuestLong(int quest) => ReadU32(Record, QuestAt(quest));

        /// <summary>get_numbered_variable: 0 to 0xFF the variables, 0x100 up the quest bits, the bytes, the X
        /// clocks; 0 beyond.</summary>
        public int GetNumbered(int index)
        {
            if (index < 0)
                return 0;

            if (index < VariableCount)
                return UWBinary.ReadU16(Record, VariablesOffset + (index * 2));

            int rest = index - VariableCount;

            if (rest < QuestBitCount + QuestByteCount)
                return GetQuest(rest);

            rest -= QuestBitCount + QuestByteCount;

            return rest < QuestByteCount ? Record[XClocksOffset + rest] : 0;
        }

        /// <summary>set_numbered_variable with its op 2, the plain store x_traps uses: a variable keeps a byte, a
        /// quest bit whether the value is above 0.</summary>
        public void SetNumbered(int index, int value)
        {
            if (index < 0)
                return;

            if (index < VariableCount)
            {
                UWBinary.Write16(Record, VariablesOffset + (index * 2), (byte)value);

                return;
            }

            int rest = index - VariableCount;

            if (rest < QuestBitCount)
                SetQuest(rest, value > 0 ? 1 : 0);
            else if (rest < QuestBitCount + QuestByteCount)
                Record[QuestBytesOffset + rest - QuestBitCount] = (byte)value;
            else if (rest < QuestBitCount + QuestByteCount + QuestByteCount)
                Record[XClocksOffset + rest - QuestBitCount - QuestByteCount] = (byte)value;
        }

        /// <summary>set_numbered_variable (TRIGGER.C:169) with one of do_math_op's eight ops: a game variable keeps a byte of
        /// the result; a quest bit is toggled by op 5, left by op 1 and set to right &gt; 0 by the others; a quest byte and an
        /// X clock keep a byte of the result.</summary>
        public void SetNumbered(int index, int op, int right)
        {
            if (index < 0)
                return;

            if (index >= UWTrapRulesUw2.FirstQuestBit && index < UWTrapRulesUw2.FirstQuestByte)
            {
                int quest = index - UWTrapRulesUw2.FirstQuestBit;

                if (op == 5)
                    SetQuest(quest, GetQuest(quest) ^ 1);
                else if (op != 1)
                    SetQuest(quest, right > 0 ? 1 : 0);

                return;
            }

            SetNumbered(index, UWTrapRulesUw2.DoMathOp(GetNumbered(index), op, right));
        }

        /// <summary>quest_bytes[n] += by, a byte that wraps.</summary>
        public void AddQuestByte(int quest, int by)
        {
            SetQuest(quest, (GetQuest(quest) + by) & 0xFF);
        }

        /// <summary>XC_CHANGED one on, so the world rules (block 15) look again.</summary>
        public void StepChangedClock()
        {
            SetXClock(UWScheduleRulesUw2.ChangedClock, XClock(UWScheduleRulesUw2.ChangedClock) + 1);
        }

        /// <summary>Killorn_just_crashed(1): quest 54 and XC_CHANGED on (no Sched_SetAllClocks while entering).</summary>
        public void MarkKeepCrashed()
        {
            SetQuest(UWLevelHacksUw2.KeepCrashedQuest, 1);
            StepChangedClock();
        }

        /// <summary>pass_time (WORLDEV.C:162): the game clock on by the seconds (in 1/256 s), the day clock from it. The
        /// schedules' catching up is the caller's.</summary>
        public void PassTime(int seconds)
        {
            GameClock += seconds << 8;
            SetDayClockFromClock();
        }

        /// <summary>Where the player object keeps its last_hit in the workspace (UWDeathRulesUw2 reads who killed him).</summary>
        public const int PlayerLastHitOffset = 0x12;

        /// <summary>The player object's last_hit: who struck him last (a mobile index), 0 for nobody.</summary>
        public int PlayerLastHit => Workspace.Length > PlayerLastHitOffset ? Workspace[PlayerLastHitOffset] : 0;

        /// <summary>damage_critter on the player: a known attacker is remembered (the caller passes no 0); arriving on
        /// level 1 writes 0.</summary>
        public void SetPlayerLastHit(int who)
        {
            if (Workspace.Length > PlayerLastHitOffset)
                Workspace[PlayerLastHitOffset] = (byte)who;
        }

        /// <summary>The time of day's 72 steps.</summary>
        public const int DaySteps = 72;

        /// <summary>duration_check's hour: X clock 0 one step on (PLAYTIME.C).</summary>
        public void StepDayClock()
        {
            Record[XClocksOffset] = (byte)((Record[XClocksOffset] + 1) % DaySteps);
        }

        /// <summary>pass_time: X clock 0 from the clock (WORLDEV.C:167).</summary>
        public void SetDayClockFromClock()
        {
            Record[XClocksOffset] = (byte)((uint)GameClock / DayStepClock % DaySteps);
        }

        public int XClock(int clock) => Record[XClocksOffset + clock];

        /// <summary>x_clock's store: clock 0 moves the game clock with it.</summary>
        public void SetXClock(int clock, int value)
        {
            if (clock == 0)
                GameClock += (value - XClock(0)) * DayStepClock;

            Record[XClocksOffset + clock] = (byte)value;
        }

        /// <summary>The automap's state while in the Void (game/GAMEWRAP.C do_level_hacks).</summary>
        public const int SavedAutomapOffset = 0x2F9;

        public const int EasyOffset = 0x301;

        public override bool IsEasy => Record[EasyOffset] != 0;

        /// <summary>Word 0x302: sound bits 0-1, music 2-3, detail 4-7.</summary>
        public const int DetailByteOffset = 0x302;

        public const int DetailShift = 4;

        /// <summary>The music's bits in the same byte (bits 2-3); the sound's are bits 0-1.</summary>
        public const int MusicShift = 2;

        /// <summary>The sound and music switches of the save (word 0x302 bits 0-1 and 2-3; PLAYDATA.C:97-98 writes
        /// fx_is_on and music_is_on on saving, :121-122 turns both on loading). A switch is on when its bits are not 0.</summary>
        public override bool SoundOn => (Record[DetailByteOffset] & 3) != 0;

        public override bool MusicOn => ((Record[DetailByteOffset] >> MusicShift) & 3) != 0;

        /// <summary>The two switches into the save as the original writes them (1 or 0), the detail bits kept.</summary>
        public override void WriteSoundAndMusic(bool sound, bool music)
        {
            int detailBits = Record[DetailByteOffset] & ~0x0F;

            Record[DetailByteOffset] = (byte)(detailBits | (sound ? 1 : 0) | ((music ? 1 : 0) << MusicShift));
        }

        public const int GameClockOffset = 0x369;

        public const int NewHunger = 0xC0;

        public const int NewFatigue = 0x30;

        public const int NewFoodHeal = 0x30;

        public const int NewDetail = 3;

        public const int NewGameClock = 0x465000;

        public static readonly int[] NewMoonstones = { 3, 0x2D };

        public const int NewQuestByteF6 = 8;

        public const int NewMapScrap = 1;

        /// <summary>The carrying limit: strength times 13 plus 300 (SKILLS.C:81 player_compute).</summary>
        public const int WeightPerStrength = 13;

        public const int BaseWeight = 300;

        /// <summary>InitPlayerRec's player object (Underworld Exhumed uw2 game/PLAYER.C:91-104): the adventurer
        /// (items.h ITEM_ADVENTURER 0x7F) with the door-direction bit 13 set, whoami 0xFD at 0x1A, no links.
        /// player_setup (motion/PHYSICS.C:521-527) adds the home tile at 0x16 (x bits 10-15, y 4-9), the fine
        /// position 3/3 in word 2 (y bits 10-12, x 13-15) and the sequence 1 at 0x15. The DOS saves' workspaces
        /// begin 7F 20 and end FD (measured).</summary>
        public const int PlayerItemId = 0x7F;

        public const int PlayerDoorDirBit = 0x2000;

        public const int PlayerWhoami = 0xFD;

        public const int PlayerWhoamiOffset = 0x1A;

        public const int PlayerPosOffset = UWPlayerRecordLayout.PlayerObjectPlace;

        public const int PlayerFine = 3;

        public const int PlayerSequenceOffset = 0x15;

        public const int PlayerHomeOffset = UWPlayerRecordLayout.PlayerObjectTile;

        /// <summary>
        /// THE NEW CHARACTER'S PLAYER.DAT (CHARGEN.C create_player): the record as init_char(1) blanks it and
        /// gen_char fills it, and a workspace with the player object and nothing carried.
        ///
        /// The record: the name (29 characters and a zero), the attributes and skills chosen, vitality and
        /// mana at their maxima (roll_stats sets the hit points to avghit, the "Yes" runs player_compute(1),
        /// which fills the mana), level 1, one skill point, hunger 0xC0, fatigue and food_heal 0x30, an empty
        /// shelf, the carrying limit strength * 13 + 300, the moonstones on levels 3 and 0x2D, the automap on,
        /// map_scrap 1, bF6 8, the difficulty, detail 3, the game clock at 0x465000; the X clocks all zero -
        /// init_char sets the time of day to 15 and then clears all sixteen (CHARGEN.C:86 and :116). The byte
        /// 0x65: lefty (the second game asks Right, Left and stores 1 - choice, CHARGEN.C:591 - the first
        /// answer's bit, which UWCharacterGeneration's IsLeftHanded is), female, body, class. No position or
        /// level: the session starts where a new game does (player_setup at 0x13/0x30 on level 1).
        ///
        /// The workspace: the player object as InitPlayerRec and player_setup make it (PlayerItemId and the
        /// rest, its home the start tile, its z left 0 - the session places the player by the floor, and the
        /// original takes PN from the record's position when it restores), its hit points (byte 8) at the
        /// maximum; then the cursor object and the slots, zero.
        /// </summary>
        public static UWPlayerRecordUw2 NewCharacter(UWNewCharacter character)
        {
            UWPlayerRecordUw2 made = Create(new byte[Uw2RecordSize], 1, new byte[NewWorkspaceSize]);

            made.TakeCreation(character, (character.Strength * WeightPerStrength) + BaseWeight, character.IsLeftHanded);

            byte[] record = made.Record;

            record[HungerOffset] = NewHunger;
            record[FatigueOffset] = NewFatigue;
            record[MealHealOffset] = NewFoodHeal;
            record[MoonstonesOffset] = (byte)NewMoonstones[0];
            record[MoonstonesOffset + 1] = (byte)NewMoonstones[1];
            record[AutomapByteOffset] |= AutomapBit;
            record[QuestBytesF6Offset] = NewQuestByteF6;
            record[MapScrapOffset] = NewMapScrap;
            record[EasyOffset] = (byte)character.Difficulty;
            record[DetailByteOffset] = NewDetail << DetailShift;
            UWBinary.Write32(record, GameClockOffset, NewGameClock);

            byte[] workspace = made.Workspace;

            UWBinary.Write16(workspace, 0, PlayerItemId | PlayerDoorDirBit);
            UWBinary.Write16(workspace, PlayerPosOffset, (PlayerFine << 10) | (PlayerFine << 13));
            workspace[PlayerSequenceOffset] = 1;
            UWBinary.Write16(workspace, PlayerHomeOffset, (UWGameProfileUw2.NewGameTileX << 10) | (UWGameProfileUw2.NewGameTileY << 4));
            workspace[PlayerWhoamiOffset] = PlayerWhoami;

            return made;
        }

        /// <summary>SPELLS.GR's first picture of each class of an active spell's word (low four bits); the subclass (bits
        /// 4-7) is added; 0x80 and up no class (uw2 game/PLAYDATA.C:275 spell_class_values).</summary>
        private static readonly int[] s_spellClassFirst = { 0x14, 0xFF, 0x13, 0x05, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x11, 0x80, 0x80, 0x80, 0x80 };

        /// <summary>From this picture on an active spell shows none (uw2 game/PLAYDATA.C:284 memset(out, 0x1E, 3)).</summary>
        public const int NoSpellPicture = 0x1E;

        /// <summary>The picture of a spell class and subclass, NoSpellPicture and up none. In a
        /// byte, as the original adds it: the motion class's 0xFF plus the subclass wraps to 0 to 5.</summary>
        public static int SpellPicture(int spellClass, int subclass)
        {
            return spellClass < s_spellClassFirst.Length ? (s_spellClassFirst[spellClass] + (subclass & 0xF)) & 0xFF : 0xFF;
        }

        /// <summary>The picture of the active spell in a slot.</summary>
        public int ActiveSpellPicture(int slot)
        {
            int word = ActiveSpellWord(slot);

            return SpellPicture(word & 0xF, (word & 0xF0) >> 4);
        }
    }
}
