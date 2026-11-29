namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S PLAYER RECORD AS THE SESSION USES IT (Docs/UW2-PLAN.md phase 2 step 6, 2026-10-29):
	/// the fields of PLAYER.DAT's deciphered record (UWPlayerFile.Record) the session reads and writes, at the
	/// offsets of Underworld Exhumed's struct Player (uw2 include/player.h:20) - which agree with the first
	/// game's up to 0x5D: the name from 0, the 20 skills from 0x21 (Swimming the last, 0x34), and where the
	/// game was saved, saved_x and saved_y (PN's x and y: the tile in the high byte, the fine position in the
	/// low), saved_z (PN's z, the first game's ZPosition), saved_facing and saved_level (1-based) from 0x54.
	/// The rest of the record and the workspace are kept as read: what they hold is the second game's
	/// character, which comes with its rules and interface.
	/// </summary>
	public static class UWPlayerRecordUw2
	{
		public const int SkillsOffset = UWPlayerRecordLayout.Skills;

		public const int SwimmingSkill = 19;

		/// <summary>The first game's named skills (UWPlayerData.Skill) count from the third.</summary>
		public const int NamedSkillsFrom = 2;

		public const int PositionXOffset = UWPlayerRecordLayout.PositionX;

		public const int PositionYOffset = UWPlayerRecordLayout.PositionY;

		public const int ZPositionOffset = UWPlayerRecordLayout.ZPosition;

		public const int HeadingOffset = UWPlayerRecordLayout.Heading;

		public const int LevelOffset = UWPlayerRecordLayout.Level;

		/// <summary>The name a session begun without a save is written with (WalkerName until cleanup plan 2 phase B step
		/// 10, from the walk through the levels before the game).</summary>
		public const string NoSaveName = "Avatar";

		public static int PositionX(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, PositionXOffset);

		public static int PositionY(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, PositionYOffset);

		public static int ZPosition(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, ZPositionOffset);

		public static int Heading(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, HeadingOffset);

		/// <summary>The 1-based level the game was saved on.</summary>
		public static int Level(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, LevelOffset);

		public static int Skill(UWPlayerFile pOFile, int piSkill) => pOFile.Record[SkillsOffset + piSkill];

		// ------------------------------------------------- The character on the screen (phase 3 step 2)

		/// <summary>The attributes, then vitality, mana and their maxima, the level, the weight carried and
		/// the most, the experience in tenths, the skill points (struct Player 0x1E to 0x52, as the first
		/// game's).</summary>
		public const int StrengthOffset = UWPlayerRecordLayout.Strength;

		public const int DexterityOffset = UWPlayerRecordLayout.Dexterity;

		public const int IntelligenceOffset = UWPlayerRecordLayout.Intelligence;

		public const int VitalityOffset = UWPlayerRecordLayout.Vitality;

		public const int MaxVitalityOffset = UWPlayerRecordLayout.MaxVitality;

		public const int ManaOffset = UWPlayerRecordLayout.Mana;

		public const int MaxManaOffset = UWPlayerRecordLayout.MaxMana;

		public const int CharacterLevelOffset = UWPlayerRecordLayout.CharacterLevel;

		public const int WeightOffset = UWPlayerRecordLayout.Weight;

		public const int MaxWeightOffset = UWPlayerRecordLayout.MaxWeight;

		public const int ExperienceOffset = UWPlayerRecordLayout.Experience;

		public const int SkillPointsOffset = UWPlayerRecordLayout.SkillPoints;

		/// <summary>The word of drawn (bit 0) and poison (bits 1-4).</summary>
		public const int StateWordOffset = 0x60;

		/// <summary>The byte of lefty (bit 0), female (bit 1), body (bits 2-4) and class (bits 5-7) - the
		/// first game's byte 0x63 one place on.</summary>
		public const int BodyByteOffset = 0x65;

		/// <summary>The player object's hit points in the workspace: the vitality the game keeps on loading
		/// (getPlayerInvCopy overwrites the record's, Underworld Exhumed docs/FORMATS.md "PLAYER.DAT").</summary>
		public const int WorkspaceHitPointsOffset = 8;

		public static int Strength(UWPlayerFile pOFile) => pOFile.Record[StrengthOffset];

		public static int Dexterity(UWPlayerFile pOFile) => pOFile.Record[DexterityOffset];

		public static int Intelligence(UWPlayerFile pOFile) => pOFile.Record[IntelligenceOffset];

		/// <summary>The vitality: the workspace's player object's, else the record's.</summary>
		public static int Vitality(UWPlayerFile pOFile) => pOFile.Workspace.Length > WorkspaceHitPointsOffset
			? pOFile.Workspace[WorkspaceHitPointsOffset] : pOFile.Record[VitalityOffset];

		public static int MaxVitality(UWPlayerFile pOFile) => pOFile.Record[MaxVitalityOffset];

		public static int Mana(UWPlayerFile pOFile) => pOFile.Record[ManaOffset];

		public static int MaxMana(UWPlayerFile pOFile) => pOFile.Record[MaxManaOffset];

		public static int CharacterLevel(UWPlayerFile pOFile) => pOFile.Record[CharacterLevelOffset];

		public static int Weight(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, WeightOffset);

		public static int MaxWeight(UWPlayerFile pOFile) => UWBinary.ReadU16(pOFile.Record, MaxWeightOffset);

		/// <summary>The weight the character can still carry in tenths of a stone (displayEnc).</summary>
		public static int WeightLeft(UWPlayerFile pOFile) => MaxWeight(pOFile) - Weight(pOFile);

		/// <summary>The experience in tenths.</summary>
		public static long Experience(UWPlayerFile pOFile) => (long)UWBinary.ReadU16(pOFile.Record, ExperienceOffset)
			| ((long)UWBinary.ReadU16(pOFile.Record, ExperienceOffset + 2) << 16);

		public static int SkillPoints(UWPlayerFile pOFile) => pOFile.Record[SkillPointsOffset];

		/// <summary>The rune bag (a bit per rune, rune r at bit 7 - (r &amp; 7) of byte r / 8), the shelf's
		/// three runes (0x18 none) and the active spells (three words; their count in bits 5-8 of the word
		/// at 0x60), as the first game's record holds them; the shelf's count is bits 1-2 of the word at 0x61
		/// (UE include/player.h:20, combat/RUNES.C add_rune).</summary>
		public const int RuneBagOffset = UWPlayerRecordLayout.RuneBag;

		public const int ShelfOffset = UWPlayerRecordLayout.Shelf;

		public const int ActiveSpellsOffset = UWPlayerRecordLayout.ActiveSpells;

		public const int RuneCount = 0x18;

		public const int NoRune = 0x18;

		public static bool HasRune(UWPlayerFile pOFile, int piRune) => piRune >= 0 && piRune < RuneCount
			&& ((pOFile.Record[RuneBagOffset + (piRune >> 3)] >> (7 - (piRune & 7))) & 1) != 0;

		public static void SetRune(UWPlayerFile pOFile, int piRune)
		{
			if (piRune >= 0 && piRune < RuneCount)
				pOFile.Record[RuneBagOffset + (piRune >> 3)] |= (byte)(1 << (7 - (piRune & 7)));
		}

		public static int ShelfRune(UWPlayerFile pOFile, int piPlace) => pOFile.Record[ShelfOffset + piPlace];

		/// <summary>The shelf's three runes and their count (word 0x61 bits 1-2).</summary>
		public static void WriteShelf(UWPlayerFile pOFile, int[] piRunes, int piCount)
		{
			for (int liAt = 0; liAt < 3; liAt++)
				pOFile.Record[ShelfOffset + liAt] = (byte)(liAt < piRunes.Length ? piRunes[liAt] : NoRune);

			int liWord = UWBinary.ReadU16(pOFile.Record, StateWordOffset + 1);

			UWBinary.Write16(pOFile.Record, StateWordOffset + 1, (liWord & ~0x6) | ((piCount & 3) << 1));
		}

		public static int ShelfCount(UWPlayerFile pOFile) => (UWBinary.ReadU16(pOFile.Record, StateWordOffset + 1) >> 1) & 3;

		public static int ActiveSpellCount(UWPlayerFile pOFile) => (UWBinary.ReadU16(pOFile.Record, StateWordOffset) >> 5) & 0xF;

		/// <summary>player->paralyzed (player.h, 0x305).</summary>
		public const int ParalysisOffset = 0x305;

		/// <summary>struct Player's swim_count (0x307): 0x60 on entering water, 0 out of it; above 0x50 the head is under
		/// and the swimming check runs (UWPlayerTerrainRules, G2).</summary>
		public const int SwimCountOffset = 0x307;

		public static int SwimCount(UWPlayerFile pOFile) => pOFile.Record[SwimCountOffset];

		public static void SetSwimCount(UWPlayerFile pOFile, int piValue)
		{
			pOFile.Record[SwimCountOffset] = (byte)(piValue & 0xFF);
		}

		/// <summary>xclock[XC_DJINN]'s step at which lava bakes the oily mud on (parse_effect: 3 to 4 and 0x14E).</summary>
		public const int DjinnMudOnStage = 3;

		public const int DjinnMudBakedStage = 4;

		/// <summary>"The oily mud bakes on your skin." (block 1, 0x14E + 1).</summary>
		public const int MudBakesString = 0x14E + 1;

		public static int Paralysis(UWPlayerFile pOFile) => pOFile.Record[ParalysisOffset];

		public static void SetParalysis(UWPlayerFile pOFile, int piValue)
		{
			pOFile.Record[ParalysisOffset] = (byte)piValue;
		}

		/// <summary>clear_runes: the bag empty (Armageddon, uw2 combat/SPELLS2.C:786).</summary>
		public static void ClearRuneBag(UWPlayerFile pOFile)
		{
			for (int liAt = 0; liAt < 3; liAt++)
				pOFile.Record[RuneBagOffset + liAt] = 0;
		}

		/// <summary>player->b60_11 (word 0x61 bit 3, player.h): Armageddon was cast, and every level entered
		/// afterwards is emptied (GAMEWRAP.C:450).</summary>
		private const int ArmageddonBit = 0x8;

		public static bool IsArmageddon(UWPlayerFile pOFile) => pOFile != null && (UWBinary.ReadU16(pOFile.Record, StateWordOffset + 1) & ArmageddonBit) != 0;

		public static void SetArmageddon(UWPlayerFile pOFile)
		{
			UWBinary.Write16(pOFile.Record, StateWordOffset + 1, UWBinary.ReadU16(pOFile.Record, StateWordOffset + 1) | ArmageddonBit);
		}

		/// <summary>player->moonstones[piIndex]: the level a moonstone was left on, 0 none (player.h, 0x5E).</summary>
		public static int Moonstone(UWPlayerFile pOFile, int piIndex) => pOFile.Record[MoonstonesOffset + piIndex];

		/// <summary>player->moonstones[piIndex] set (DoSpecialActions' drop, player_3dget's take).</summary>
		public static void SetMoonstone(UWPlayerFile pOFile, int piIndex, int piLevel) => pOFile.Record[MoonstonesOffset + piIndex] = (byte)piLevel;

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

		/// <summary>The active spells into the record: class, minor << 4, stability << 8, and their count; the
		/// game screen's icons and the save read them here.</summary>
		public static void WriteActiveSpells(UWPlayerFile pOFile, System.Collections.Generic.IReadOnlyList<UWActiveSpellEffect> pOSpells)
		{
			for (int liAt = 0; liAt < pOSpells.Count; liAt++)
				UWBinary.Write16(pOFile.Record, ActiveSpellsOffset + (liAt * 2), pOSpells[liAt].MajorClass + (pOSpells[liAt].MinorClass << 4) + (pOSpells[liAt].Stability << 8));

			int liWord = UWBinary.ReadU16(pOFile.Record, StateWordOffset);

			UWBinary.Write16(pOFile.Record, StateWordOffset, (liWord & ~(0xF << 5)) | (pOSpells.Count << 5));
		}

		public static int ActiveSpell(UWPlayerFile pOFile, int piIndex) => UWBinary.ReadU16(pOFile.Record, ActiveSpellsOffset + (2 * piIndex));

		/// <summary>The poison, 0 to 15 (bits 1-4 of the word at 0x60).</summary>
		public static int Poison(UWPlayerFile pOFile) => (UWBinary.ReadU16(pOFile.Record, StateWordOffset) >> 1) & 0xF;

		public static bool IsPoisoned(UWPlayerFile pOFile) => Poison(pOFile) != 0;

		/// <summary>The word holding shrooms (bits 4-5) and drunk (bits 6-11, player.h): not where the first game keeps them.</summary>
		public const int DrinkWordOffset = 0x61;

		private const int ShroomsShift = 4;

		private const int ShroomsMask = 0x3;

		private const int DrunkShift = 6;

		private const int DrunkMask = 0x3F;

		public static int Drunk(UWPlayerFile pOFile) => (UWBinary.ReadU16(pOFile.Record, DrinkWordOffset) >> DrunkShift) & DrunkMask;

		public static int Shrooms(UWPlayerFile pOFile) => (UWBinary.ReadU16(pOFile.Record, DrinkWordOffset) >> ShroomsShift) & ShroomsMask;

		public static void WriteDrink(UWPlayerFile pOFile, int piDrunk, int piShrooms)
		{
			if (pOFile == null)
				return;

			int liWord = UWBinary.ReadU16(pOFile.Record, DrinkWordOffset) & ~((DrunkMask << DrunkShift) | (ShroomsMask << ShroomsShift));

			UWBinary.Write16(pOFile.Record, DrinkWordOffset, liWord | ((piDrunk & DrunkMask) << DrunkShift) | ((piShrooms & ShroomsMask) << ShroomsShift));
		}

		/// <summary>player->lefty as it stands: 1 for a right-hander, whose weapon is in slot 8 - lefty, the slot our
		/// right hand maps (the first game's bit is the same, UWPlayerData.IsLeftHanded).</summary>
		public static bool LeftyBit(UWPlayerFile pOFile) => (pOFile.Record[BodyByteOffset] & 1) != 0;

		public static bool IsLeftHanded(UWPlayerFile pOFile) => !LeftyBit(pOFile);

		public static bool IsFemale(UWPlayerFile pOFile) => (pOFile.Record[BodyByteOffset] & 2) != 0;

		public static int Body(UWPlayerFile pOFile) => (pOFile.Record[BodyByteOffset] >> 2) & 7;

		public static int CharacterClass(UWPlayerFile pOFile) => (pOFile.Record[BodyByteOffset] >> 5) & 7;

		/// <summary>
		/// Where the object in an Inventory[] slot lies in the workspace, or -1 for an empty slot: the slot
		/// holds the saved object's number in bits 6-15, object n at 0x5B + 8n (numbered from 1).
		/// </summary>
		public static int SlotObjectOffset(UWPlayerFile pOFile, int piSlot)
		{
			int liNumber = pOFile.Slot(piSlot);
			int liAt = UWPlayerFile.WorkspaceHeaderSize + (UWPlayerFile.SavedObjectSize * liNumber);

			return liNumber > 0 && liAt + UWPlayerFile.SavedObjectSize <= pOFile.Workspace.Length ? liAt : -1;
		}

		/// <summary>The item id in a slot, -1 for an empty one.</summary>
		public static int SlotItemId(UWPlayerFile pOFile, int piSlot)
		{
			int liAt = SlotObjectOffset(pOFile, piSlot);

			return liAt >= 0 ? UWObjectRecordCodec.ReadId(pOFile.Workspace, liAt) : -1;
		}

		/// <summary>The quality (word 2, bits 0-5) of the object in a slot.</summary>
		public static int SlotQuality(UWPlayerFile pOFile, int piSlot)
		{
			int liAt = SlotObjectOffset(pOFile, piSlot);

			return liAt >= 0 ? UWBinary.ReadU16(pOFile.Workspace, liAt + 4) & 0x3F : 0;
		}

		/// <summary>The count a slot's stack shows: the quantity of an is_quant object below 0x200 (above it
		/// the link is special), else 1 (displayInventoryArray).</summary>
		public static int SlotCount(UWPlayerFile pOFile, int piSlot)
		{
			int liAt = SlotObjectOffset(pOFile, piSlot);

			if (liAt < 0 || !UWObjectRecordCodec.ReadIsQuantity(pOFile.Workspace, liAt))
				return 1;

			int liQuantity = UWObjectRecordCodec.ReadQuantityOrLink(pOFile.Workspace, liAt);

			return liQuantity < 0x200 && liQuantity > 1 ? liQuantity : 1;
		}

		/// <summary>Where the game is saved: the fine positions, the fine z, the 16-bit facing, the level - and the
		/// same place in the player object at the workspace's start (WritePlayerObjectPosition).</summary>
		public static void WritePosition(UWPlayerFile pOFile, int piPositionX, int piPositionY, int piZPosition, int piHeading, int piLevel)
		{
			UWBinary.Write16(pOFile.Record, PositionXOffset, piPositionX & 0xFFFF);
			UWBinary.Write16(pOFile.Record, PositionYOffset, piPositionY & 0xFFFF);
			UWBinary.Write16(pOFile.Record, ZPositionOffset, piZPosition & 0xFFFF);
			UWBinary.Write16(pOFile.Record, HeadingOffset, piHeading & 0xFFFF);
			UWBinary.Write16(pOFile.Record, LevelOffset, piLevel);

			WritePlayerObjectPosition(pOFile, piPositionX, piPositionY, piZPosition, piHeading);
		}

		/// <summary>
		/// The player object's own place (ThePlayer, which the original moves with the player and INVSAVE.C writes as
		/// it is): zpos (the fine z / 8), the heading's eighth and the fine spot's eighths in word 2, the tile at 0x16
		/// (x bits 10-15, y 4-9, the low four bits kept). read_player_data takes the place from the record, so the
		/// original plays either way, but its saves keep both alike (measured on a DOS save 2026-11-16: record 30/42
		/// fine 35/241 z 646 facing 32497, object 30/42 fine 1/7 zpos 80 heading 3); until that day ours kept the
		/// object at the place it was loaded with. Word 2's other bits are only these. The first game's twin is
		/// UWPlayerData.fWritePlayerObject.
		/// </summary>
		public static void WritePlayerObjectPosition(UWPlayerFile pOFile, int piPositionX, int piPositionY, int piZPosition, int piHeading)
		{
			if (pOFile == null || pOFile.Workspace == null || pOFile.Workspace.Length < PlayerHomeOffset + 2)
				return;

			// The player object starts the workspace (its word 2 and tile word at PlayerPosOffset, PlayerHomeOffset).
			UWPlayerRecordLayout.WritePlayerObjectPlace(pOFile.Workspace, 0, piPositionX, piPositionY, piZPosition, piHeading);
		}

		/// <summary>
		/// A record for a session begun without a save: the name (NoSaveName), its key, everything else zero,
		/// no saved objects - enough for the session to come back to, NOT a character the original could play
		/// (no vitality, no skills; it would come in dead).
		/// </summary>
		/// <summary>
		/// A new file's workspace: the header and the empty record 0, as the count word 1 says (UWPlayerFile.Read takes
		/// header + 8 * count). Until 2026-11-14 a new character's held the header alone, and the first save with
		/// something carried failed - "PLAYER.DAT is too short for an inventory" (per user, a new character with a
		/// honeycomb).
		/// </summary>
		public const int NewWorkspaceSize = UWPlayerFile.WorkspaceHeaderSize + UWPlayerFile.SavedObjectSize;

		public static UWPlayerFile NewWithoutSave()
		{
			byte[] lyRecord = new byte[UWPlayerFile.Uw2RecordSize];

			for (int liAt = 0; liAt < NoSaveName.Length; liAt++)
				lyRecord[liAt] = (byte)NoSaveName[liAt];

			lyRecord[AutomapByteOffset] = AutomapBit;
			lyRecord[MapScrapOffset] = NewMapScrap;

			return UWPlayerFile.Create(UWGame.Uw2, lyRecord, 1, new byte[NewWorkspaceSize]);
		}

		// ------------------------------------------------- A new character (UW2 plan phase 3 step 5)

		/// <summary>init_char's fixed values (Underworld Exhumed uw2 game/CHARGEN.C:73-129) and the fields
		/// they go to (include/player.h:20-106).</summary>
		public const int HungerOffset = 0x39;

		public const int FatigueOffset = 0x3A;

		public const int FoodHealOffset = 0x3B;

		public const int SkillPointsEarnedOffset = 0x53;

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

		private const int NameLength = 0x1E;

		private const int QuestBitCount = 0x80;

		private const int QuestByteCount = 0x10;

		private const int VariableCount = 0x100;

		private const int BodyShift = 2;

		private const int BodyMask = 7;

		/// <summary>Female heads lie five places on in HEADS.GR (strt_converse).</summary>
		private const int FemaleHeads = 5;

		public static string Name(UWPlayerFile pOFile)
		{
			System.Text.StringBuilder lOName = new System.Text.StringBuilder();

			for (int liAt = 0; liAt < NameLength && pOFile.Record[liAt] != 0; liAt++)
				lOName.Append((char)pOFile.Record[liAt]);

			return lOName.ToString();
		}

		/// <summary>The player's head in HEADS.GR.</summary>
		public static int BodyPortrait(UWPlayerFile pOFile) => (IsFemale(pOFile) ? FemaleHeads : 0) + ((pOFile.Record[BodyByteOffset] >> BodyShift) & BodyMask);

		public static bool IsWeaponDrawn(UWPlayerFile pOFile) => (pOFile.Record[StateWordOffset] & 1) != 0;

		public static int GameClock(UWPlayerFile pOFile) => (int)fReadU32(pOFile.Record, GameClockOffset);

		public static bool IsInVoid(UWPlayerFile pOFile) => pOFile != null && (pOFile.Record[PitsByteOffset] & VoidBit) != 0;

		public static bool IsInPits(UWPlayerFile pOFile) => pOFile != null && (pOFile.Record[PitsByteOffset] & PitsBit) != 0;

		/// <summary>The fight in the pits lost: the bit, the fighters, the pit record and Jospur's debt (player_is_dead).</summary>
		public static void ClearPits(UWPlayerFile pOFile)
		{
			if (!IsInPits(pOFile))
				return;

			pOFile.Record[PitsByteOffset] &= unchecked((byte)~PitsBit);

			for (int liAt = 0; liAt < PitFighterCount; liAt++)
				pOFile.Record[PitFightersOffset + liAt] = 0;

			pOFile.Record[QuestBytesOffset + PitRecordByte] = 0;
			pOFile.Record[QuestBytesOffset + JospurDebtByte] = 0;
		}

		/// <summary>remove_opponent (WORLDEV.C): the creature's mobile index leaves the pit fighters; with one or none left
		/// the player is out of the pits. True when it was one of them.</summary>
		public static bool RemovePitOpponent(UWPlayerFile pOFile, int piMobileIndex)
		{
			if (pOFile == null)
				return false;

			bool lbRemoved = false;
			int liCount = 0;

			for (int liAt = 0; liAt < PitFighterCount; liAt++)
			{
				if (pOFile.Record[PitFightersOffset + liAt] == 0)
					continue;

				liCount++;

				if (pOFile.Record[PitFightersOffset + liAt] == piMobileIndex)
				{
					pOFile.Record[PitFightersOffset + liAt] = 0;
					lbRemoved = true;
				}
			}

			if (liCount <= 1)
				pOFile.Record[PitsByteOffset] &= unchecked((byte)~PitsBit);

			return lbRemoved;
		}

		public const int PitFightersOffset = 0x360;

		public const int PitFighterCount = 5;

		/// <summary>player->pit_fighters[piAt]: a mobile index, 0 for none.</summary>
		public static int PitFighter(UWPlayerFile pOFile, int piAt) => pOFile != null && piAt >= 0 && piAt < PitFighterCount ? pOFile.Record[PitFightersOffset + piAt] : 0;

		/// <summary>QB_PIT_RECORD and QB_JOSPUR_DEBT.</summary>
		private const int PitRecordByte = 1;

		private const int JospurDebtByte = 5;

		/// <summary>What a conversation hands back: hunger, hit points (the workspace's player too), mana and
		/// poison (update_converse_data).</summary>
		public static void SetConversationValues(UWPlayerFile pOFile, int piHunger, int piHitPoints, int piMana, int piPoison)
		{
			if (pOFile == null)
				return;

			pOFile.Record[HungerOffset] = (byte)piHunger;
			pOFile.Record[VitalityOffset] = (byte)piHitPoints;

			if (pOFile.Workspace.Length > WorkspaceHitPointsOffset)
				pOFile.Workspace[WorkspaceHitPointsOffset] = (byte)piHitPoints;

			pOFile.Record[ManaOffset] = (byte)piMana;
			pOFile.Record[StateWordOffset] = (byte)((pOFile.Record[StateWordOffset] & ~(PoisonMask << 1)) | ((piPoison & PoisonMask) << 1));
		}

		/// <summary>What the player's clock moves, into the record (UWVitalsUw2).</summary>
		public static void WriteVitals(UWPlayerFile pOFile, int piHunger, int piHitPoints, int piMana, int piPoison, int piFatigue, int piFoodHeal,
			int piCounter3C, int piClock)
		{
			if (pOFile == null)
				return;

			SetConversationValues(pOFile, piHunger, piHitPoints, piMana, piPoison);
			pOFile.Record[FatigueOffset] = (byte)piFatigue;
			pOFile.Record[FoodHealOffset] = (byte)piFoodHeal;
			pOFile.Record[FoodHealOffset + 1] = (byte)piCounter3C;
			UWBinary.Write16(pOFile.Record, GameClockOffset, piClock & 0xFFFF);
			UWBinary.Write16(pOFile.Record, GameClockOffset + 2, (piClock >> 16) & 0xFFFF);
		}

		/// <summary>The maxima a new level gives (player_compute).</summary>
		public static void WriteMaxima(UWPlayerFile pOFile, int piVitality, int piMana)
		{
			if (pOFile == null)
				return;

			pOFile.Record[MaxVitalityOffset] = (byte)piVitality;
			pOFile.Record[MaxManaOffset] = (byte)piMana;
		}

		/// <summary>The twenty skills, attack and defence first (the save's numbering), into the record.</summary>
		public static void WriteSkills(UWPlayerFile pOFile, System.Func<int, int> pfSkill)
		{
			if (pOFile == null || pfSkill == null)
				return;

			for (int liSkill = 0; liSkill <= SwimmingSkill; liSkill++)
				pOFile.Record[SkillsOffset + liSkill] = (byte)pfSkill(liSkill);
		}

		/// <summary>What the player's blows earn, into the record.</summary>
		public static void WriteExperience(UWPlayerFile pOFile, int piExperience, int piLevel, int piSkillPoints, int piSkillPointsEarned)
		{
			if (pOFile == null)
				return;

			UWBinary.Write16(pOFile.Record, ExperienceOffset, piExperience & 0xFFFF);
			UWBinary.Write16(pOFile.Record, ExperienceOffset + 2, (piExperience >> 16) & 0xFFFF);
			pOFile.Record[CharacterLevelOffset] = (byte)piLevel;
			pOFile.Record[SkillPointsOffset] = (byte)piSkillPoints;
			pOFile.Record[SkillPointsEarnedOffset] = (byte)piSkillPointsEarned;
		}

		/// <summary>get_quest: 0 to 127 bits, four to a long, 128 to 143 the bytes, above them bF6.</summary>
		public static int GetQuest(UWPlayerFile pOFile, int piQuest)
		{
			if (pOFile == null || piQuest < 0)
				return 0;

			if (piQuest < QuestBitCount)
				return (int)((fQuestLong(pOFile, piQuest) >> (piQuest & 3)) & 1);

			return piQuest < QuestBitCount + QuestByteCount ? pOFile.Record[QuestBytesOffset + piQuest - QuestBitCount] : pOFile.Record[QuestBytesF6Offset];
		}

		/// <summary>set_quest: a value other than 0 or 1 is added in unmasked and spills into the next bits, as in
		/// the original; above 143 nothing.</summary>
		public static void SetQuest(UWPlayerFile pOFile, int piQuest, int piValue)
		{
			if (pOFile == null || piQuest < 0)
				return;

			if (piQuest < QuestBitCount)
			{
				uint luBit = 1u << (piQuest & 3);

				UWBinary.Write32(pOFile.Record, fQuestAt(piQuest), (int)((fQuestLong(pOFile, piQuest) & ~luBit) + (uint)(piValue << (piQuest & 3))));
			}
			else if (piQuest < QuestBitCount + QuestByteCount)
				pOFile.Record[QuestBytesOffset + piQuest - QuestBitCount] = (byte)piValue;
		}

		private static uint fReadU32(byte[] pyData, int piAt) => (uint)(UWBinary.ReadU16(pyData, piAt) | (UWBinary.ReadU16(pyData, piAt + 2) << 16));

		private static int fQuestAt(int piQuest) => QuestsOffset + ((piQuest >> 2) * 4);

		private static uint fQuestLong(UWPlayerFile pOFile, int piQuest) => fReadU32(pOFile.Record, fQuestAt(piQuest));

		/// <summary>get_numbered_variable: 0 to 0xFF the variables, 0x100 up the quest bits, the bytes, the X
		/// clocks; 0 beyond.</summary>
		public static int GetNumbered(UWPlayerFile pOFile, int piIndex)
		{
			if (pOFile == null || piIndex < 0)
				return 0;

			if (piIndex < VariableCount)
				return UWBinary.ReadU16(pOFile.Record, VariablesOffset + (piIndex * 2));

			int liRest = piIndex - VariableCount;

			if (liRest < QuestBitCount + QuestByteCount)
				return GetQuest(pOFile, liRest);

			liRest -= QuestBitCount + QuestByteCount;

			return liRest < QuestByteCount ? pOFile.Record[XClocksOffset + liRest] : 0;
		}

		/// <summary>set_numbered_variable with its op 2, the plain store x_traps uses: a variable keeps a byte, a
		/// quest bit whether the value is above 0.</summary>
		public static void SetNumbered(UWPlayerFile pOFile, int piIndex, int piValue)
		{
			if (pOFile == null || piIndex < 0)
				return;

			if (piIndex < VariableCount)
			{
				UWBinary.Write16(pOFile.Record, VariablesOffset + (piIndex * 2), (byte)piValue);

				return;
			}

			int liRest = piIndex - VariableCount;

			if (liRest < QuestBitCount)
				SetQuest(pOFile, liRest, piValue > 0 ? 1 : 0);
			else if (liRest < QuestBitCount + QuestByteCount)
				pOFile.Record[QuestBytesOffset + liRest - QuestBitCount] = (byte)piValue;
			else if (liRest < QuestBitCount + QuestByteCount + QuestByteCount)
				pOFile.Record[XClocksOffset + liRest - QuestBitCount - QuestByteCount] = (byte)piValue;
		}

		/// <summary>The time of day's 72 steps.</summary>
		public const int DaySteps = 72;

		/// <summary>duration_check's hour: X clock 0 one step on (PLAYTIME.C).</summary>
		public static void StepDayClock(UWPlayerFile pOFile)
		{
			pOFile.Record[XClocksOffset] = (byte)((pOFile.Record[XClocksOffset] + 1) % DaySteps);
		}

		/// <summary>pass_time: X clock 0 from the clock (WORLDEV.C:167).</summary>
		public static void SetDayClockFromClock(UWPlayerFile pOFile)
		{
			pOFile.Record[XClocksOffset] = (byte)((uint)GameClock(pOFile) / DayStepClock % DaySteps);
		}

		public static int XClock(UWPlayerFile pOFile, int piClock) => pOFile.Record[XClocksOffset + piClock];

		/// <summary>x_clock's store: clock 0 moves the game clock with it.</summary>
		public static void SetXClock(UWPlayerFile pOFile, int piClock, int piValue)
		{
			if (piClock == 0)
				UWBinary.Write32(pOFile.Record, GameClockOffset, GameClock(pOFile) + ((piValue - XClock(pOFile, 0)) * DayStepClock));

			pOFile.Record[XClocksOffset + piClock] = (byte)piValue;
		}

		/// <summary>The automap's state while in the Void (game/GAMEWRAP.C do_level_hacks).</summary>
		public const int SavedAutomapOffset = 0x2F9;

		public const int EasyOffset = 0x301;

		/// <summary>Word 0x302: sound bits 0-1, music 2-3, detail 4-7.</summary>
		public const int DetailByteOffset = 0x302;

		public const int DetailShift = 4;

		/// <summary>The music's bits in the same byte (bits 2-3); the sound's are bits 0-1.</summary>
		public const int MusicShift = 2;

		/// <summary>The sound and music switches of the save (word 0x302 bits 0-1 and 2-3; PLAYDATA.C:97-98 writes
		/// fx_is_on and music_is_on on saving, :121-122 turns both on loading). A switch is on when its bits are not 0.</summary>
		public static bool SoundOn(UWPlayerFile pOFile)
		{
			return (pOFile.Record[DetailByteOffset] & 3) != 0;
		}

		public static bool MusicOn(UWPlayerFile pOFile)
		{
			return ((pOFile.Record[DetailByteOffset] >> MusicShift) & 3) != 0;
		}

		/// <summary>The two switches into the save as the original writes them (1 or 0), the detail bits kept.</summary>
		public static void WriteSoundAndMusic(UWPlayerFile pOFile, bool pbSound, bool pbMusic)
		{
			int liByte = pOFile.Record[DetailByteOffset] & ~0x0F;

			pOFile.Record[DetailByteOffset] = (byte)(liByte | (pbSound ? 1 : 0) | ((pbMusic ? 1 : 0) << MusicShift));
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

		/// <summary>The player object, a mobile object of 27 bytes at the workspace's start.</summary>
		public const int PlayerObjectSize = UWLevArkLayout.MobileRecordSize;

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
		public static UWPlayerFile NewCharacter(UWPlayerData.NewCharacter pOCharacter)
		{
			byte[] lyRecord = new byte[UWPlayerFile.Uw2RecordSize];

			UWPlayerRecordLayout.WriteName(lyRecord, pOCharacter.Name, UWPlayerData.MaxNameLength);

			lyRecord[StrengthOffset] = (byte)pOCharacter.Strength;
			lyRecord[DexterityOffset] = (byte)pOCharacter.Dexterity;
			lyRecord[IntelligenceOffset] = (byte)pOCharacter.Intelligence;
			lyRecord[SkillsOffset] = (byte)pOCharacter.Attack;
			lyRecord[SkillsOffset + 1] = (byte)pOCharacter.Defense;

			for (int liAt = 0; pOCharacter.Skills != null && liAt < pOCharacter.Skills.Length && liAt + 2 < UWCharacterGeneration.SkillNumberCount; liAt++)
				lyRecord[SkillsOffset + 2 + liAt] = (byte)pOCharacter.Skills[liAt];

			lyRecord[VitalityOffset] = (byte)pOCharacter.MaxVitality;
			lyRecord[MaxVitalityOffset] = (byte)pOCharacter.MaxVitality;
			lyRecord[ManaOffset] = (byte)pOCharacter.MaxMana;
			lyRecord[MaxManaOffset] = (byte)pOCharacter.MaxMana;
			lyRecord[HungerOffset] = NewHunger;
			lyRecord[FatigueOffset] = NewFatigue;
			lyRecord[FoodHealOffset] = NewFoodHeal;
			lyRecord[CharacterLevelOffset] = 1;

			for (int liAt = 0; liAt < 3; liAt++)
				lyRecord[ShelfOffset + liAt] = NoRune;

			UWBinary.Write16(lyRecord, MaxWeightOffset, (pOCharacter.Strength * WeightPerStrength) + BaseWeight);
			lyRecord[SkillPointsOffset] = 1;
			lyRecord[MoonstonesOffset] = (byte)NewMoonstones[0];
			lyRecord[MoonstonesOffset + 1] = (byte)NewMoonstones[1];
			lyRecord[AutomapByteOffset] = AutomapBit;
			lyRecord[BodyByteOffset] = (byte)((pOCharacter.IsLeftHanded ? 1 : 0) | (pOCharacter.IsFemale ? 2 : 0)
				| ((pOCharacter.Body & 7) << 2) | ((pOCharacter.CharacterClass & 7) << 5));
			lyRecord[QuestBytesF6Offset] = NewQuestByteF6;
			lyRecord[MapScrapOffset] = NewMapScrap;
			lyRecord[EasyOffset] = (byte)pOCharacter.Difficulty;
			lyRecord[DetailByteOffset] = NewDetail << DetailShift;
			UWBinary.Write32(lyRecord, GameClockOffset, NewGameClock);

			byte[] lyWorkspace = new byte[NewWorkspaceSize];

			UWBinary.Write16(lyWorkspace, 0, PlayerItemId | PlayerDoorDirBit);
			UWBinary.Write16(lyWorkspace, PlayerPosOffset, (PlayerFine << 10) | (PlayerFine << 13));
			lyWorkspace[WorkspaceHitPointsOffset] = (byte)pOCharacter.MaxVitality;
			lyWorkspace[PlayerSequenceOffset] = 1;
			UWBinary.Write16(lyWorkspace, PlayerHomeOffset, (UWGameProfileUw2.NewGameTileX << 10) | (UWGameProfileUw2.NewGameTileY << 4));
			lyWorkspace[PlayerWhoamiOffset] = PlayerWhoami;

			return UWPlayerFile.Create(UWGame.Uw2, lyRecord, 1, lyWorkspace);
		}
	}
}
