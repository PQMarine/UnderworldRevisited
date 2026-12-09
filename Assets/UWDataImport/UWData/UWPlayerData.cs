using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UWDataImport.UWData
{
	/// <summary>
	/// The character stats from "player.dat" (uw-formats.txt 9.2.1). This is
	/// the structure the original uses: three base attributes, twenty skills (attack,
	/// defense and the eighteen named ones in Skill), vitality,
	/// mana, hunger, fatigue, level, experience, carrying capacity and position.
	///
	/// The file in the DATA folder is the starting character ("gronkey") and is UNENCRYPTED.
	/// The player.dat of a save game, on the other hand, has a leading key byte and
	/// 210 encrypted bytes - that is what Decrypt (and Encrypt for writing) is for.
	/// </summary>
	public class UWPlayerData
	{
		/// <summary>The eighteen named skills in file order starting at offset 0x0023. Attack
		/// and defense, the other two of the twenty, sit directly before them (see Attack,
		/// Defense).</summary>
		public enum Skill
		{
			Unarmed,
			Sword,
			Axe,
			Mace,
			Missile,
			Mana,
			Lore,
			Casting,
			Traps,
			Search,
			Track,
			Sneak,
			Repair,
			Charm,
			Picklock,
			Acrobat,
			Appraise,
			Swimming
		}

		/// <summary>The twenty-four runes in the order they sit on the shelf -
		/// it matches objects 232 to 255 (string block 4, entries 233 to 256).</summary>
		public enum Rune
		{
			An,
			Bet,
			Corp,
			Des,
			Ex,
			Flam,
			Grav,
			Hur,
			In,
			Jux,
			Kal,
			Lor,
			Mani,
			Nox,
			Ort,
			Por,
			Quas,
			Rel,
			Sanct,
			Tym,
			Uus,
			Vas,
			Wis,
			Ylem
		}

		private const int NameOffset = UWPlayerRecordLayout.Name;

		/// <summary>The name field, 30 bytes with its terminating zero (UnderworldExhumed player.h,
		/// char name[0x1E]); character creation copies at most 29 characters (CHARGEN.C). Until
		/// 2026-10-12 ours read and wrote only 14, so a longer name from the original loaded cut.
		/// </summary>
		private const int NameFieldLength = 0x1E;

		/// <summary>The most characters a name holds - the field less its terminating zero.</summary>
		public const int MaxNameLength = NameFieldLength - 1;

		private const int StrengthOffset = UWPlayerRecordLayout.Strength;

		public const int SkillsOffset = 0x23;

		/// <summary>Vitality, mana and level in the decrypted block. Until 2026-09-04
		/// they only existed as raw numbers in the readout.</summary>
		public const int CurrentVitalityOffset = UWPlayerRecordLayout.Vitality;

		public const int MaxVitalityOffset = UWPlayerRecordLayout.MaxVitality;

		public const int CurrentManaOffset = UWPlayerRecordLayout.Mana;

		public const int MaxManaOffset = UWPlayerRecordLayout.MaxMana;

		public const int LevelOffset = UWPlayerRecordLayout.CharacterLevel;

		public const int SkillCount = 18;

		/// <summary>String block 2: the skill names begin here, one per skill number
		/// (UWStringIds since 2026-10-11).</summary>
		public const int SkillNameStringIndex = UWStringIds.SkillNameBase;

		/// <summary>Skills top out at 30.</summary>
		public const int MaxSkillValue = 30;

		public const int RuneCount = 24;

		/// <summary>First rune object (An). The shelf images are simply the
		/// inventory icons of these objects from OBJECTS.GR, 14x14 visible in a 16x16 image.
		/// SPELLS.GR was the wrong lead - it holds the spell icons.</summary>
		public const int FirstRuneObjectId = 232;

		/// <summary>The rune bit field: three bytes from 0x44, read from the top down - An
		/// is bit 7 of the first byte. Cross-checked against a save game of the user: it shows
		/// FF FF F9, and in the original exactly Vas and Wis are missing there (2026-09-03).</summary>
		public const int RuneFlagsOffset = UWPlayerRecordLayout.RuneBag;

		/// <summary>The three slots of the selected runes. 24 means empty - decimal, right after Ylem (23), that is how the original writes it. Until 2026-09-10 this said 0x24: it happened to read correctly because 24 lies outside the runes, but it wrote 36.</summary>
		private const int SelectedRunesOffset = UWPlayerRecordLayout.Shelf;

		/// <summary>nrunes: how many runes lie on the shelf, 0x60 bits 2-3.</summary>
		private const int RuneCountOffset = 0x60;

		private const int RuneCountShift = 2;

		private const int RuneCountMask = 3;

		public const int SelectedRuneNone = 24;

		/// <summary>Three slots on the rune shelf.</summary>
		private const int miSelectedRuneSlots = 3;

		// 210, NOT 220: the original only encrypts up to 0xD1. At 0xD2 the number of
		// inventory records is stored in plain text - verified on all four of the user's
		// save games (2026-09-10). The 220 went unnoticed before because reading and
		// writing apply the same XOR and cancel out; with the count field inside it the
		// original would have read a scrambled number.
		private const int EncryptedLength = 210;

		public string Name { get; private set; }

		public int Strength { get; private set; }

		public int Dexterity { get; private set; }

		public int Intelligence { get; private set; }

		public int Attack { get; private set; }

		public int Defense { get; private set; }

		private readonly int[] miSkills = new int[SkillCount];

		private readonly bool[] mbRunes = new bool[RuneCount];

		private readonly int[] miSelectedRunes = new int[3];

		public int CurrentVitality { get; private set; }

		public int MaxVitality { get; private set; }

		public int CurrentMana { get; private set; }

		public int MaxMana { get; private set; }

		public int Hunger { get; private set; }

		public int Fatigue { get; private set; }

		/// <summary>Byte 0x3B: five-minute blocks since the last meal, up to 255 - eating heals an
		/// eighth of it, at most eight (see UWPlayerVitals.ChangeHunger).</summary>
		public int MealHealCounter { get; private set; }

		/// <summary>Byte 0x3C: raised with fatigue every five minutes and read nowhere in UW.EXE
		/// that we know of; kept counting so the save matches the original's.</summary>
		public int Counter3C { get; private set; }

		/// <summary>
		/// player->lore[] from 0xC2 (UnderworldExhumed player.h): get_skill writes the Lore skill
		/// at the dungeon level's number (1 to 8) on every attempt at Lore (SKILLS.C), CHARGEN.C
		/// clears it; UW.EXE reads it nowhere. Level 8 writes one byte past the eight, at 0xCA -
		/// kept, so the save matches the original's (2026-10-13, reference audit, finding of the
		/// fix agents). Indexed by the one-based level number.
		/// </summary>
		public byte[] LoreByLevel { get; private set; } = new byte[LoreByLevelCount];

		/// <summary>See LoreByLevel: 0xC2 plus the level number 0 to 8.</summary>
		public const int LoreByLevelOffset = 0xC2;

		public const int LoreByLevelCount = 9;

		/// <summary>The game clock value - see UWGameClock.</summary>
		public int ClockValue { get; private set; }

		public int Level { get; private set; }

		/// <summary>Carried weight in tenths of a stone. Read from the same field (0x4A) as
		/// CarriedWeight.</summary>
		public int CurrentWeight { get; private set; }

		/// <summary>Carrying capacity in tenths of a stone. The docs give the formula
		/// 300 + 13 * strength, but it does NOT match the stored value. What matches is
		/// STRENGTH TIMES TWENTY: Yulanthe with strength 15 carries 300, strength 21 carries 420, a
		/// character freshly created in the original with strength 25 carries 500 (2026-09-11). From the live record when
		/// this is the session's first-game character (UseRecord, phase E step E11a-2).</summary>
		public int MaxWeight
		{
			get => mORecord != null ? UWPlayerRecord.MaxWeight(mORecord) : miMaxWeight;
			private set => miMaxWeight = value;
		}

		private int miMaxWeight;

		/// <summary>
		/// THE LIVE RECORD (cleanup plan 2 phase E step E11a-2, 2026-12-05): when this is the session's first-game character
		/// (UWPlayerStore.TakeFirstGame), what the game changes on it during play - the rune bag, the incense counter - is
		/// read from and written into the session's PLAYER.DAT record, and the load's limit is read there, as the second
		/// game's rules do on its record; what was parsed stays for the rest (the name, the class, the body, the numbers the
		/// load seeds the session's objects from). Null for a character that is no session's (the second game's
		/// FromSecondGame, the checks' own).
		/// </summary>
		private UWPlayerFile mORecord;

		/// <summary>The session's record of this character from now on (UWPlayerStore.TakeFirstGame only).</summary>
		internal void UseRecord(UWPlayerFile pORecord)
		{
			mORecord = pORecord != null && pORecord.Game == UWGame.Uw1 ? pORecord : null;
		}

		/// <summary>Carried load in tenths of a stone, as stored in the save game.</summary>
		public int CarriedWeight { get; private set; }

		/// <summary>Remaining capacity in tenths of a stone - this is the number the
		/// original shows below the paperdoll, though divided by ten there.</summary>
		public int RemainingCapacity => MaxWeight - CarriedWeight;

		/// <summary>Experience in tenths of a point.</summary>
		public long Experience { get; private set; }

		public int AvailableSkillPoints { get; private set; }

		/// <summary>All skill points ever earned. This decides whether new experience
		/// yields another one - one per full 3000.</summary>
		public int TotalSkillPoints { get; private set; }

		/// <summary>Character class 0 to 7. The name is in string block 2 from 0x17.</summary>
		public int CharacterClass { get; private set; }

		/// <summary>Whether the character is female - decides which half of BODIES.GR is used
		/// and the armour images.</summary>
		public bool IsFemale { get; private set; }

		/// <summary>Body shape 0 to 4. Together with the gender it gives the image in
		/// BODIES.GR: body plus five if female (the reference: uimanager_paperdoll.SetBody).
		/// </summary>
		public int Body { get; private set; }

		/// <summary>Left-handed character: bit 0 of byte 0x64 is clear. UW.EXE takes the weapon
		/// from inventory slot 8 minus that bit (CalculateAttackResults_seg022_230E_6B9,
		/// seg022_230E_F16), so a left-hander fights with the left hand.</summary>
		public bool IsLeftHanded { get; private set; }

		/// <summary>The easy difficulty: byte 0xB4 nonzero (0 Standard, 1 Easy, chosen at the
		/// character creation). UW.EXE halves melee and missile damage to the player on it
		/// (AttackerAppliesFinalDamage_seg022_8A5, label A28). Read since 2026-09-20 (deviation
		/// 47); the save writer starts from the file, so the byte survives a save.</summary>
		public bool IsEasyDifficulty { get; private set; }

		/// <summary>Fine position within the level, NOT a tile index - the values are too large
		/// for that (save game Yulanthe: 823 and 32781).</summary>
		public int PositionX { get; private set; }

		public int PositionY { get; private set; }

		/// <summary>Tile the character stands on - the upper byte of the fine position.</summary>
		public int TileX => PositionX >> 8;

		public int TileY => PositionY >> 8;

		public int ZPosition { get; private set; }

		public int Heading { get; private set; }

		/// <summary>Level, one-based as in the original.</summary>
		public int DungeonLevel { get; private set; }

		/// <summary>
		/// Which level the moonstone lies on - the target of Gate Travel. Zero means
		/// "none", in which case the spell only reports that the stone is not available.
		///
		/// CHECKED AGAINST THE SAVE GAMES (2026-09-07): in all four of the user's save games
		/// the lower nibble holds a 2, and exactly on level 2 lies the only
		/// moonstone in the world (object 0x126 on tile 9/35, counted across all nine
		/// levels of LEV.ARK). The reference also sets 2 for a fresh character.
		///
		/// The UPPER nibble of the same byte holds the level of the silver tree where one
		/// is resurrected - the byte is called "Silver Tree and Moonstone" there
		/// (UWReverseEngineering, 2026-09-08). It is read separately as SilverTreeLevel,
		/// hence the mask here.
		/// </summary>
		public int MoonstoneLevel { get; private set; }

		/// <summary>Upper nibble of 0x5E: the dungeon level (1-based) of the planted silver tree,
		/// 0 for none. Set by UW.EXE PlantSilverSeed_ovr143_12FB, cleared when the tree is taken
		/// back (seg040 SilverTree) or by Armageddon; death teleports there
		/// (DeathAndResurrection_ovr143_1610).</summary>
		public int SilverTreeLevel { get; private set; }

		/// <summary>0x62 bit 2: the talismans can be destroyed in the volcano. Set when
		/// Garamon is buried (UW.EXE UseBones_seg040_719, there "or [bx+62h], 4"; the reference
		/// counts the key byte too and says 0x63).</summary>
		public bool TalismansDestroyable { get; private set; }

		/// <summary>How many incense visions have already been seen (0 to 3) - byte 0x61, bits 0
		/// and 1 (the reference: playerdatquest.IncenseCounter at its 0x62). The first three uses
		/// show the three visions in order, after that it is random (see UWItemDrag). The live record's when there is one
		/// (UseRecord).</summary>
		public int IncenseCounter
		{
			get => mORecord != null ? mORecord.Record[IncenseOffset] & IncenseMask : miIncenseCounter;
			set
			{
				if (mORecord != null)
					mORecord.Record[IncenseOffset] = (byte)((mORecord.Record[IncenseOffset] & ~IncenseMask) | (value & IncenseMask));
				else
					miIncenseCounter = value;
			}
		}

		private int miIncenseCounter;

		/// <summary>The incense counter's byte and bits.</summary>
		private const int IncenseOffset = 0x61;

		private const int IncenseMask = 0x3;

		/// <summary>0x62 bit 3: Garamon is buried - no more dreams of him.</summary>
		public bool GaramonBuried { get; private set; }

		/// <summary>0x60 bit 7: the Cup of Wonder has already appeared (UW.EXE
		/// SpawnCupOfWonder_seg014_14C3, "or [bx+60h], 80h").</summary>
		public bool CupOfWonderFound { get; private set; }

		/// <summary>0x60 bit 6: the Key of Truth was chanted out of the shrine once
		/// (ChantMantraAtShrine_ovr143_48D label 621). It is not given a second time.</summary>
		public bool KeyOfTruthGiven { get; private set; }

		/// <summary>0x60 bit 5: Tybal's orb is destroyed (the orb rock sets it) - see
		/// UWTybalOrbRules.</summary>
		public bool OrbDestroyed { get; private set; }

		/// <summary>0xB0: the maximum mana kept aside while the orb drains it in Tybal's lair -
		/// see UWTybalOrbRules.</summary>
		public int OrbManaBackup { get; private set; }

		/// <summary>
		/// How drunk the character is, 0 to 63. Six bits, and they do NOT sit on a
		/// byte boundary: they are bits 4 to 9 of the word at 0x61 (the reference:
		/// playerdatstatus.intoxication with its mask 0xFC0F at 0x62). In the same word
		/// the mushroom effect sits below, and above it whether Garamon is buried.
		/// </summary>
		public int Intoxication { get; private set; }

		/// <summary>How long the mushroom effect still lasts, 0 to 3. It sits in bits 2
		/// and 3 of the same byte, below the intoxication.</summary>
		public int Hallucination { get; private set; }

		/// <summary>How strongly the character is poisoned, 0 to 15: bits 2 to 5 of the word at
		/// PoisonOffset, below the active spell count (UnderworldExhumed player.h, struct Player's
		/// poison; read_player_data in PLAYDATA.C loads the whole record, and duration_check keeps
		/// the poison working). Read since 2026-10-12 - until then it was written but not read,
		/// and loading a save made while poisoned cured the poison.</summary>
		public int Poison { get; private set; }

		/// <summary>Sound effects on, from bits 0-1 of the settings byte - see
		/// SettingsOffset. In the original this is a per-SAVE setting, not a global one.</summary>
		public bool SoundEnabled { get; private set; }

		/// <summary>Music on, from bits 2-3 of the same byte.</summary>
		public bool MusicEnabled { get; private set; }

		/// <summary>The swim counter at 0xB9 (UW.EXE SetPlayerDataOxB9_seg008_B, SwimSkillCheck_seg028_4AE):
		/// 0x60 on entering water, raised by failed swimming checks, subtracted from the eye
		/// height, above 0x78 the character drowns. Zero out of the water.</summary>
		public int SwimCounter { get; private set; }

		public const int SwimCounterOffset = 0xB9;

		/// <summary>The kin alarm as saved (player.h crithit, typehit, crithittime, hitx, hity at
		/// 0xBA-0xC1; set_creatures_from_saved_game, CRITTIME.C): the victim's mobile index, 0
		/// none; its kind, 0xFF none; the game clock at the blow; the victim's tile. See
		/// UWCritterAlarm.RestoreFrom.</summary>
		public int AlarmIndex { get; private set; }

		public int AlarmKind { get; private set; } = UWCritterAlarm.NoKind;

		public uint AlarmTime { get; private set; }

		public int AlarmTileX { get; private set; }

		public int AlarmTileY { get; private set; }

		private const int AlarmIndexOffset = 0xBA;

		private const int AlarmKindOffset = 0xBB;

		private const int AlarmTimeOffset = 0xBC;

		private const int AlarmTileXOffset = 0xC0;

		private const int AlarmTileYOffset = 0xC1;

		/// <summary>An active spell from the save game - the same three values that
		/// UWActiveSpellEffect keeps at runtime.</summary>
		public struct ActiveSpell
		{
			public int MajorClass;

			public int MinorClass;

			public int Stability;
		}

		/// <summary>
		/// The active spells from the save game, at most three. Contains ONLY the
		/// valid ones - see fParseActiveSpells for why that is not the same as "the three
		/// slots".
		/// </summary>
		public IReadOnlyList<ActiveSpell> ActiveSpells => mOActiveSpells;

		private readonly List<ActiveSpell> mOActiveSpells = new List<ActiveSpell>();

		/// <summary>The first of the three spell slots. One word per slot: lower byte the
		/// id, upper byte the stability.</summary>
		private const int ActiveSpellOffset = UWPlayerRecordLayout.ActiveSpells;

		public const int MaxActiveSpells = 3;

		/// <summary>Word holding the COUNT of active spells - in bits 6 to 9.
		/// </summary>
		private const int ActiveSpellCountOffset = 0x5F;

		/// <summary>
		/// Reads the active spells.
		///
		/// LAYOUT per slot (the reference: playerdatstatus.GetEffectClass/GetEffectStability, its
		/// offsets 0x3F/0x41/0x43 - i.e. ours minus one):
		///
		///   lower byte    the id, with SWAPPED NIBBLES: the major class
		///                 is at the bottom, the minor class at the top. The reference builds it
		///                 on casting as (minor &lt;&lt; 4) + major.
		///   upper byte    the stability, which counts down.
		///
		/// THE COUNT IS ESSENTIAL. A finished spell is not zeroed out, its
		/// slot stays written - only the count goes down. That is exactly what is in
		/// the user's save games (2026-09-08): SAVE1 has count 1 and in slot
		/// zero a light spell (class 0, level 3, stability 28); SAVE2 and SAVE3 have
		/// count 0 but still have leftovers in slot zero (class 3/4 and 0/5, both
		/// with stability 1). Reading the slots without the count brings these leftovers
		/// into the game as active spells.
		/// </summary>
		private void fParseActiveSpells(byte[] pyData)
		{
			mOActiveSpells.Clear();

			int liCount = (UWBinary.Read16OrZero(pyData, ActiveSpellCountOffset) >> 6) & 0xF;

			if (liCount > MaxActiveSpells)
				liCount = MaxActiveSpells;

			for (int liAt = 0; liAt < liCount; liAt++)
			{
				int liWord = UWBinary.Read16OrZero(pyData, ActiveSpellOffset + (liAt * 2));
				int liId = liWord & 0xFF;

				mOActiveSpells.Add(new ActiveSpell
				{
					MajorClass = liId & 0xF,
					MinorClass = (liId >> 4) & 0xF,
					Stability = (liWord >> 8) & 0xFF
				});
			}
		}

		public bool IsLoaded { get; private set; }

		/// <summary>
		/// The quest flags and the game variables from the save game.
		///
		/// READ FROM THE USER'S SAVE GAME (2026-09-07). In SAVE3 five puzzles are
		/// solved, and the values are exactly where the variable traps expect them:
		///
		///   Var 31/32/33 = 7/2/6   the counting puzzle on level 5 (packed: 470)
		///   Var 16 = 51            one of the two targets on level 3
		///   Var 27 = 38            the target on level 4
		///   Var 50/51 = 1          the markers on level 7
		///
		/// The quest flags come before: the first 32 individually as BITS from 0x65, then
		/// six whole bytes from 0x69. The reference reads the same positions one higher
		/// (playerdatquest) because it counts the file's key byte too.
		///
		/// HOW MANY game variables there are is stated neither by the docs nor by the reference - both
		/// simply access them. 64 are read; that covers everything that occurs in uw1
		/// (the highest number used is 51) and stays within the decrypted
		/// range.
		/// </summary>
		private void fReadStoredState(byte[] pyData)
		{
			miQuestFlags = new int[QuestFlagCount];

			for (int liAt = 0; liAt < QuestFlagCount; liAt++)
			{
				miQuestFlags[liAt] = liAt < QuestFlagBitCount
					? (pyData[QuestFlagOffset + (liAt / 8)] >> (liAt % 8)) & 0x1
					: pyData[QuestFlagOffset + (QuestFlagBitCount / 8) + (liAt - QuestFlagBitCount)];
			}

			// The dreams are a WORD (see DreamQuestFlag): bits 8 and 9 sit in 0x6F.
			miQuestFlags[DreamQuestFlag] = UWBinary.Read16OrZero(pyData, DreamsOffset);

			miGameVariables = new int[GameVariableCount];

			for (int liAt = 0; liAt < GameVariableCount; liAt++)
				miGameVariables[liAt] = pyData[GameVariableOffset + liAt];
		}

		private const int QuestFlagOffset = 0x65;

		/// <summary>This many quest flags are stored as single bits, the rest as whole
		/// bytes.</summary>
		private const int QuestFlagBitCount = 32;

		public const int QuestFlagCount = 38;

		private const int GameVariableOffset = 0x70;

		public const int GameVariableCount = 64;

		private int[] miQuestFlags;

		private int[] miGameVariables;

		/// <summary>Number of quest flags read - see fReadStoredState.</summary>
		public int QuestFlags => miQuestFlags == null ? 0 : miQuestFlags.Length;

		/// <summary>Number of game variables read - see fReadStoredState.</summary>
		public int GameVariables => miGameVariables == null ? 0 : miGameVariables.Length;

		public int GetQuestFlag(int piFlag)
		{
			return miQuestFlags != null && piFlag >= 0 && piFlag < miQuestFlags.Length
				? miQuestFlags[piFlag] : 0;
		}

		public int GetGameVariable(int piVariable)
		{
			return miGameVariables != null && piVariable >= 0 && piVariable < miGameVariables.Length
				? miGameVariables[piVariable] : 0;
		}

		public int GetSkill(Skill peSkill)
		{
			int liIndex = (int)peSkill;

			return liIndex >= 0 && liIndex < SkillCount ? miSkills[liIndex] : 0;
		}

		/// <summary>
		/// Empties the rune bag and the three spell slots - for Armageddon, the only thing
		/// in the game that does this (see UWMiscSpell).
		/// </summary>
		public void ClearRunes()
		{
			if (mORecord != null)
				UWPlayerRecord.ClearRuneBag(mORecord);

			for (int liAt = 0; liAt < RuneCount; liAt++)
				mbRunes[liAt] = false;

			for (int liAt = 0; liAt < miSelectedRunes.Length; liAt++)
				miSelectedRunes[liAt] = SelectedRuneNone;
		}

		/// <summary>
		/// A RUNE STONE PUT INTO THE RUNE BAG (read 2026-09-26, ovr119_0, to which the
		/// inventory hands a drop on the bag): the rune is the stone's object id minus
		/// FirstRuneObjectId, its bit is set here and the stone is freed by the caller - no
		/// message. Anything else is refused ("You can only put runes in the rune bag."). The
		/// original lets one id more through, 0x18 above the first stone (object 256), whose
		/// bit would land in the byte after the rune flags - ours takes the 24 stones only.
		/// Until 2026-09-26 the bag took the stone as ordinary contents and no rune was ever
		/// learned (per user, with a fresh character).
		/// </summary>
		public bool TryLearnRuneStone(int piObjectId)
		{
			int liRune = piObjectId - FirstRuneObjectId;

			if (liRune < 0 || liRune >= RuneCount)
				return false;

			if (mORecord != null)
				UWPlayerRecord.SetRune(mORecord, liRune);
			else
				mbRunes[liRune] = true;

			return true;
		}

		/// <summary>Is this rune in the bag? The live record's when there is one (UseRecord).</summary>
		public bool HasRune(Rune peRune)
		{
			int liIndex = (int)peRune;

			if (mORecord != null)
				return UWPlayerRecord.HasRune(mORecord, liIndex);

			return liIndex >= 0 && liIndex < RuneCount && mbRunes[liIndex];
		}

		/// <summary>Which rune sits in the given one of the three spell slots, or -1.
		/// </summary>
		public int GetSelectedRune(int piSlot)
		{
			if (piSlot < 0 || piSlot >= miSelectedRunes.Length)
				return -1;

			int liRune = miSelectedRunes[piSlot];

			return liRune >= 0 && liRune < RuneCount ? liRune : -1;
		}

		/// <summary>
		/// Loads a PLAYER.DAT and decrypts it if necessary.
		///
		/// The template shipped in the data folder is unencrypted and has no
		/// key byte; a save game has both. This is detected via the name field: if it holds
		/// readable text, it is the template.
		/// </summary>
		public UWPlayerData(string psDataPath)
		{
			string lsFile = Path.Combine(psDataPath, "PLAYER.DAT");

			if (!File.Exists(lsFile))
				return;

			byte[] lyRaw = File.ReadAllBytes(lsFile);

			fParse(IsPlainTemplate(lyRaw) ? lyRaw : Decrypt(lyRaw));
		}

		private UWPlayerData()
		{
		}

		/// <summary>The decrypted block that was read from. Needed for a newly
		/// created character that is not in any save game yet - on the first save
		/// it becomes the PLAYER.DAT (see UWSavegameWriter).</summary>
		public byte[] PlainBytes { get; private set; }

		/// <summary>From character creation, not yet in any save game.</summary>
		public bool IsNewCharacter { get; private set; }

		/// <summary>
		/// THE SECOND GAME'S CHARACTER AS THE RULES READ ONE (UW2 plan phase 4 step 0): the rule classes (UWPlayerVitals
		/// and what hangs on it) start from this class and hold their numbers themselves, so the seam is here, at the
		/// start, and not in every rule. The record stays the save's truth (UWPlayerRecordUw2); what the second
		/// game has and the first has not, its quests, variables and X clocks, is read from there.
		/// </summary>
		public static UWPlayerData FromSecondGame(UWPlayerFile pOFile)
		{
			UWPlayerData lOPlayer = new UWPlayerData();

			if (pOFile == null)
				return lOPlayer;

			lOPlayer.Name = UWPlayerRecordUw2.Name(pOFile);
			lOPlayer.Strength = UWPlayerRecordUw2.Strength(pOFile);
			lOPlayer.Dexterity = UWPlayerRecordUw2.Dexterity(pOFile);
			lOPlayer.Intelligence = UWPlayerRecordUw2.Intelligence(pOFile);
			lOPlayer.Attack = UWPlayerRecordUw2.Skill(pOFile, 0);
			lOPlayer.Defense = UWPlayerRecordUw2.Skill(pOFile, 1);

			for (int liAt = 0; liAt < SkillCount; liAt++)
				lOPlayer.miSkills[liAt] = UWPlayerRecordUw2.Skill(pOFile, UWPlayerRecordUw2.NamedSkillsFrom + liAt);

			for (int liAt = 0; liAt < RuneCount; liAt++)
				lOPlayer.mbRunes[liAt] = UWPlayerRecord.HasRune(pOFile, liAt);

			for (int liAt = 0; liAt < lOPlayer.miSelectedRunes.Length; liAt++)
				lOPlayer.miSelectedRunes[liAt] = UWPlayerRecordUw2.ShelfRune(pOFile, liAt) != UWPlayerRecordUw2.NoRune ? UWPlayerRecordUw2.ShelfRune(pOFile, liAt) : -1;

			for (int liAt = 0; liAt < UWPlayerRecordUw2.ActiveSpellCount(pOFile) && liAt < MaxActiveSpells; liAt++)
			{
				int liWord = UWPlayerRecordUw2.ActiveSpell(pOFile, liAt);

				lOPlayer.mOActiveSpells.Add(new ActiveSpell
				{
					MajorClass = liWord & 0xF,
					MinorClass = (liWord >> 4) & 0xF,
					Stability = (liWord >> 8) & 0xFF
				});
			}

			lOPlayer.CurrentVitality = UWPlayerRecordUw2.Vitality(pOFile);
			lOPlayer.MaxVitality = UWPlayerRecordUw2.MaxVitality(pOFile);
			lOPlayer.CurrentMana = UWPlayerRecordUw2.Mana(pOFile);
			lOPlayer.MaxMana = UWPlayerRecordUw2.MaxMana(pOFile);
			lOPlayer.Hunger = pOFile.Record[UWPlayerRecordUw2.HungerOffset];
			lOPlayer.Fatigue = pOFile.Record[UWPlayerRecordUw2.FatigueOffset];
			lOPlayer.MealHealCounter = pOFile.Record[UWPlayerRecordUw2.FoodHealOffset];
			lOPlayer.Counter3C = pOFile.Record[UWPlayerRecordUw2.FoodHealOffset + 1];
			lOPlayer.ClockValue = UWPlayerRecordUw2.GameClock(pOFile);
			lOPlayer.Level = UWPlayerRecordUw2.CharacterLevel(pOFile);
			lOPlayer.CurrentWeight = UWPlayerRecordUw2.Weight(pOFile);
			lOPlayer.CarriedWeight = UWPlayerRecordUw2.Weight(pOFile);
			lOPlayer.MaxWeight = UWPlayerRecord.MaxWeight(pOFile);
			lOPlayer.Experience = UWPlayerRecordUw2.Experience(pOFile);
			lOPlayer.AvailableSkillPoints = UWPlayerRecordUw2.SkillPoints(pOFile);
			lOPlayer.TotalSkillPoints = pOFile.Record[UWPlayerRecordUw2.SkillPointsEarnedOffset];
			lOPlayer.CharacterClass = UWPlayerRecordUw2.CharacterClass(pOFile);
			lOPlayer.IsFemale = UWPlayerRecordUw2.IsFemale(pOFile);
			lOPlayer.Body = UWPlayerRecordUw2.Body(pOFile);
			lOPlayer.IsLeftHanded = UWPlayerRecordUw2.IsLeftHanded(pOFile);
			lOPlayer.IsEasyDifficulty = pOFile.Record[UWPlayerRecordUw2.EasyOffset] != 0;
			lOPlayer.PositionX = UWPlayerRecordUw2.PositionX(pOFile);
			lOPlayer.PositionY = UWPlayerRecordUw2.PositionY(pOFile);
			// In zpos, as the first game's (0x58 >> 3 below): the record holds it times eight.
			lOPlayer.ZPosition = UWPlayerRecordUw2.ZPosition(pOFile) >> 3;
			lOPlayer.Heading = UWPlayerRecordUw2.Heading(pOFile);
			lOPlayer.DungeonLevel = UWPlayerRecordUw2.Level(pOFile);
			lOPlayer.Poison = UWPlayerRecordUw2.Poison(pOFile);
			lOPlayer.Intoxication = UWPlayerRecordUw2.Drunk(pOFile);
			lOPlayer.Hallucination = UWPlayerRecordUw2.Shrooms(pOFile);
			lOPlayer.IsLoaded = true;

			return lOPlayer;
		}

		/// <summary>A character from an unencrypted block - see BuildNewCharacter.
		/// </summary>
		public static UWPlayerData FromPlain(byte[] pyPlain)
		{
			UWPlayerData lOPlayer = new UWPlayerData();

			if (pyPlain != null)
				lOPlayer.fParse(pyPlain);

			lOPlayer.IsNewCharacter = true;

			return lOPlayer;
		}

		/// <summary>What character creation delivers (see UWCharacterGeneration).</summary>
		public class NewCharacter
		{
			public string Name;

			public int CharacterClass;

			public int Body;

			public bool IsFemale;

			public bool IsLeftHanded;

			/// <summary>0 Standard, 1 Easy.</summary>
			public int Difficulty;

			public int Strength;

			public int Dexterity;

			public int Intelligence;

			public int Attack;

			public int Defense;

			/// <summary>The eighteen named skills.</summary>
			public int[] Skills;

			public int MaxVitality;

			public int MaxMana;

			/// <summary>Where the character starts - the middle of the starting room on level 1 (the
			/// rule set's story.start, UWQuestPlaces.StartTileX/Y by default).</summary>
			public int StartTileX = UWRules.Current.Story.Start.TileX;

			public int StartTileY = UWRules.Current.Story.Start.TileY;

			/// <summary>Height in eighths of a zpos step: the tile floor there is 12, so
			/// zpos 96 - that is what the original's fresh save contains.</summary>
			public int StartZ = 96 * 8;
		}

		/// <summary>Byte holding the difficulty (the reference: playerdat.difficuly at 0xB5, our
		/// count one lower).</summary>
		private const int DifficultyOffset = 0xB4;

		/// <summary>
		/// The settings bytes 0xB5, 0xB6 and 0xBB - in a save freshly created in the original
		/// they are 35, 08 and FF (per user, SAVE1, 2026-09-11). Our first attempt wrote 30,
		/// 00, 00, and the original did not load the save.
		///
		/// 0xB5 WAS DECODED ON 2026-09-21, prompted by the user: switch the music off, save,
		/// load again and it is still off, while another save has it on as it was saved. It
		/// holds three settings, and the fresh 0x35 is 0011 01 01 - sound on, music on, detail
		/// level three:
		///
		///   bits 0-1  sound effects, written from seg014_1DC5_754 and read back into it
		///   bits 2-3  music, written from seg014_1DC5_740 (MusicEnabled_dseg_5c99_135)
		///   bits 4-7  the detail level (the reference: DetailLevel; four bits, not two -
		///             UnderworldExhumed player.h, detail:4, corrected 2026-10-12)
		///
		/// 0xB6 starts a word with the movement state (fps, bits 0-2) and the terrain under the
		/// player (bits 3-10). 0xBB IS NO SETTING: it is typehit, the type of the last critical
		/// hit (player.h), 0xFF in a fresh save.
		///
		/// The writing side is ovr133 labels 8E to B9 (380520-380559), the reading side
		/// labels 1A4 to 1C2 (380792-380822), which hands both values straight to the two
		/// toggles. Zero is off, anything else is on; the original only ever writes 0 or 1.
		/// </summary>
		private const int SettingsOffset = 0xB5;

		/// <summary>Bits 0-1 of SettingsOffset: the sound effects.</summary>
		private const int SoundEnabledShift = 0;

		/// <summary>Bits 2-3: the music.</summary>
		private const int MusicEnabledShift = 2;

		private const int SoundSettingMask = 0x3;

		private const int NewSettings = 0x35;

		private const int NewSettings2 = 0x08;

		private const int NewSettings3Offset = 0xBB;

		private const int NewSettings3 = 0xFF;

		/// <summary>
		/// Carrying capacity in tenths of a stone: strength times twenty. Checked against all of the
		/// user's saves - strength 15 carries 300, 21 carries 420, the fresh save with strength 25
		/// carries 500 (2026-09-11).
		/// </summary>
		internal const int WeightPerStrength = 20;

		/// <summary>How the original equips a fresh character, read from the user's fresh save;
		/// clock and talismans follow the reference (InitEmptyPlayer).</summary>
		private const int NewHunger = 0xC0;

		/// <summary>The original writes 0x40, not the reference's 0x30.</summary>
		private const int NewFatigue = 0x40;

		/// <summary>The meal heal counter of a fresh character (InitPlayer_ovr098_0 writes 0x40 to
		/// 0x3B, "food health regen bonus" in the disassembly, and 0 to 0x3C).</summary>
		private const int NewMealHealCounter = 0x40;

		/// <summary>
		/// THE PLAYER OBJECT, 27 bytes from 0xD4 - the same record as a mobile object of the
		/// level, and in LEV.ARK it appears a second time as object 1 of the level the
		/// character is on (the reference: PlayerObjectStoragePTR, there 0xD5).
		///
		/// Cross-checked against four saves of the original: both copies match except for
		/// byte 0 (7F here, 3F in the level) and the link in bytes 6/7 (1 here with a
		/// non-empty inventory, 0 in the level). Established:
		///
		///   0/1    7F 20 - object 127, bit 13 set
		///   2/3    zpos, heading (8 steps), fine offset Y and X (each 0 to 7)
		///   6/7    link: 1 if the inventory has records
		///   8      hit points
		///   15     2C for a fresh character
		///   16/17  tile: X in bits 10-15, Y in bits 4-9
		///   1A     FD
		///
		/// We had zero there, and in the level the data garbage from DATA\LEV.ARK (readable
		/// text fragments) - the original stayed black on loading (per user, 2026-09-11).
		/// </summary>
		public const int PlayerObjectOffset = 0xD4;

		public const int PlayerObjectSize = 27;

		private const int NewClockValue = 0x10B3000;

		/// <summary>Where a new game's moonstone lies, one-based as MoonstoneLevel keeps it.</summary>
		private const int NewMoonstoneLevel = UWLevelIds.NewMoonstone + 1;

		/// <summary>Quest flag 36 counts the talismans still to be destroyed - eight.</summary>
		public const int TalismanQuestFlag = 36;

		/// <summary>Quest flag 37 holds the dream bits - see UWSleepRules. A 16-bit WORD at
		/// DreamsOffset (UnderworldExhumed player.h, uint16 dreams at 0x6E): the dreams 4 to 9 that
		/// SKILLS.C dream picks put bits 8 and 9 into byte 0x6F. Until 2026-10-12 only the byte
		/// 0x6E was read and written, so dreams 8 and 9 could play again after a load.</summary>
		public const int DreamQuestFlag = 37;

		private const int DreamsOffset = 0x6E;

		private const int TalismanCount = 8;

		/// <summary>
		/// Builds the unencrypted PLAYER.DAT of a newly created character.
		///
		/// NOT from the template in the data folder: from 0x34 it holds numbers that match
		/// nothing (vitality 35 of 0, mana 188, level 0, experience in the millions), and
		/// after the inventory counter there is nonsense. The original apparently builds the file
		/// itself, and so does the reference (playerdat.InitEmptyPlayer) - so here too:
		/// all zero, then name, attributes, skills, state and the fixed starting values,
		/// plus an empty inventory (counter one, no records).
		///
		/// The level is 1, the location tile 32/2 - that is where the original places the character too
		/// (the reference: uimanager_mainmenu.JourneyOnwards). The height is
		/// NewCharacter.StartZ, in eighths of a zpos step as in the original's fresh save.
		/// </summary>
		public static byte[] BuildNewCharacter(NewCharacter pOCharacter)
		{
			byte[] lyPlain = new byte[InventoryRecordOffset];

			// The language's Latin-1 letters as their byte since translation 5.1 (the name's entry takes them,
			// UWTextLine.IsTypeableAndStorable; read back as the same character), as the save name and the map notes keep
			// them; the original's fonts have no glyph for them (UWPlayerRecordLayout.WriteName, both games').
			UWPlayerRecordLayout.WriteName(lyPlain, pOCharacter.Name, MaxNameLength);

			int[] liFlags = new int[QuestFlagCount];
			liFlags[TalismanQuestFlag] = TalismanCount;

			int[] liVariables = new int[GameVariableCount];
			UWRulesStory.BullfrogRules lOBullfrog = UWRules.Current.Story.Bullfrog;

			// The attempts at the bullfrog puzzle - the one game variable that starts non-zero.
			if (lOBullfrog.VarRetries < liVariables.Length)
				liVariables[lOBullfrog.VarRetries] = lOBullfrog.RetriesAtStart;

			SavedState lOState = new SavedState
			{
				Hunger = NewHunger,
				Fatigue = NewFatigue,
				ClockValue = NewClockValue,
				MoonstoneLevel = UWRules.Current.Levels.NewMoonstone + 1,
				CurrentVitality = pOCharacter.MaxVitality,
				MaxVitality = pOCharacter.MaxVitality,
				CurrentMana = pOCharacter.MaxMana,
				MaxMana = pOCharacter.MaxMana,
				ActiveSpells = new List<ActiveSpell>(),
				QuestFlags = liFlags,
				GameVariables = liVariables,
				SelectedRunes = new int[0],

				HasCharacter = true,
				Strength = pOCharacter.Strength,
				Dexterity = pOCharacter.Dexterity,
				Intelligence = pOCharacter.Intelligence,
				Attack = pOCharacter.Attack,
				Defense = pOCharacter.Defense,
				Skills = pOCharacter.Skills ?? new int[SkillCount],
				Level = 1,
				Experience = 0,
				AvailableSkillPoints = 1,
				TotalSkillPoints = 0,
				Runes = new bool[RuneCount]
			};

			fWriteCharacter(lyPlain, lOState);
			fWriteState(lyPlain, lOState);

			lyPlain[MealHealCounterOffset] = NewMealHealCounter;
			lyPlain[Counter3COffset] = 0;

			UWBinary.Write16(lyPlain, UWPlayerRecordLayout.Weight, 0);
			UWBinary.Write16(lyPlain, UWPlayerRecordLayout.MaxWeight, pOCharacter.Strength * UWRules.Current.Inventory.CarryPerStrength);

			// Class in the upper three bits, body shape in 2 to 4, gender in bit 1,
			// bit 0 set means right-handed (the reference: playerdat.isLefty).
			lyPlain[0x64] = (byte)(((pOCharacter.CharacterClass & 0x7) << 5)
				| ((pOCharacter.Body & 0x7) << 2)
				| (pOCharacter.IsFemale ? 0x2 : 0)
				| (pOCharacter.IsLeftHanded ? 0 : 0x1));

			lyPlain[DifficultyOffset] = (byte)(pOCharacter.Difficulty & 0xFF);
			lyPlain[SettingsOffset] = NewSettings;
			lyPlain[SettingsOffset + 1] = NewSettings2;
			lyPlain[NewSettings3Offset] = NewSettings3;

			int liPositionX = ((pOCharacter.StartTileX & 0xFF) << 8) | 0x80;
			int liPositionY = ((pOCharacter.StartTileY & 0xFF) << 8) | 0x80;

			UWBinary.Write16(lyPlain, UWPlayerRecordLayout.PositionX, liPositionX);
			UWBinary.Write16(lyPlain, UWPlayerRecordLayout.PositionY, liPositionY);
			UWBinary.Write16(lyPlain, UWPlayerRecordLayout.ZPosition, pOCharacter.StartZ & 0xFFFF);
			UWBinary.Write16(lyPlain, UWPlayerRecordLayout.Heading, 0);
			lyPlain[UWPlayerRecordLayout.Level] = 1;

			// An empty inventory: the number of records plus one.
			UWBinary.Write16(lyPlain, InventoryCountOffset, 1);

			fWritePlayerObject(lyPlain, liPositionX, liPositionY, pOCharacter.StartZ, 0, pOCharacter.MaxVitality);

			return lyPlain;
		}

		/// <summary>
		/// Writes position, hit points, tile and the inventory link into the player object
		/// (see PlayerObjectOffset). What we do not know (motion state in 9 to 14 and
		/// 18) stays as it was. An empty record first gets the original's base form.
		/// </summary>
		private static void fWritePlayerObject(byte[] pyPlain, int piPositionX, int piPositionY,
			int piZEighths, int piHeading, int piHitPoints)
		{
			if (pyPlain.Length < PlayerObjectOffset + PlayerObjectSize)
				return;

			int liAt = PlayerObjectOffset;

			if (pyPlain[liAt] == 0 && pyPlain[liAt + 1] == 0)
			{
				pyPlain[liAt] = 0x7F;
				pyPlain[liAt + 1] = 0x20;
				pyPlain[liAt + 0x15] = 0x2C;
				pyPlain[liAt + 0x1A] = 0xFD;
			}

			// The place, both games' way (UWPlayerRecordLayout.WritePlayerObjectPlace).
			UWPlayerRecordLayout.WritePlayerObjectPlace(pyPlain, liAt, piPositionX, piPositionY, piZEighths, piHeading);

			pyPlain[liAt + 8] = (byte)System.Math.Max(0, System.Math.Min(255, piHitPoints));

			int liRecords = pyPlain.Length > InventoryRecordOffset
				? (pyPlain.Length - InventoryRecordOffset) / InventoryRecordSize : 0;

			UWBinary.Write16(pyPlain, liAt + 6, (UWBinary.Read16OrZero(pyPlain, liAt + 6) & 0x3F) | ((liRecords > 0 ? 1 : 0) << 6));
		}

		/// <summary>
		/// The player object from a save game's PLAYER.DAT, as it belongs in the level as
		/// object 1: object number 3F instead of 7F, no link. Null if there is none.
		/// </summary>
		public static byte[] GetLevelPlayerSlot(string psSaveFolder)
		{
			string lsFile = Path.Combine(psSaveFolder, "PLAYER.DAT");

			if (!File.Exists(lsFile))
				return null;

			byte[] lyRaw = File.ReadAllBytes(lsFile);
			byte[] lyPlain = IsPlainTemplate(lyRaw) ? lyRaw : Decrypt(lyRaw);

			return lyPlain != null ? fLevelPlayerSlot(lyPlain, PlayerObjectOffset) : null;
		}

		/// <summary>The same from the first game's record (phase E step E11a-5): its workspace's player object, which the save
		/// just wrote - LEV.ARK's object 1 from memory, as the original keeps the two alike.</summary>
		public static byte[] GetLevelPlayerSlot(UWPlayerFile pORecord)
		{
			return pORecord != null && pORecord.Game == UWGame.Uw1 ? fLevelPlayerSlot(pORecord.Workspace, 0) : null;
		}

		/// <summary>The player object at piAt as object 1 of a level: number 3F, no link; null when there is none.</summary>
		private static byte[] fLevelPlayerSlot(byte[] pyFrom, int piAt)
		{
			if (pyFrom.Length < piAt + PlayerObjectSize || pyFrom[piAt] == 0)
				return null;

			byte[] lySlot = new byte[PlayerObjectSize];
			System.Array.Copy(pyFrom, piAt, lySlot, 0, PlayerObjectSize);

			lySlot[0] &= 0x3F;
			lySlot[6] &= 0x3F;
			lySlot[7] = 0;

			return lySlot;
		}

		/// <summary>
		/// Writes LOCATION AND LEVEL back into a save game's PLAYER.DAT. With pOState the
		/// state, the character and (if Equipment and Backpack are set) the inventory are
		/// written too; without it everything else - name, attributes, inventory - stays
		/// byte for byte as it was.
		///
		/// Meant for comparing with the original: fly to a spot in noclip mode,
		/// write it in here, load the save game in the original and look there.
		/// Some corners are otherwise hard to reach (per user, 2026-09-06 - the arrow trap
		/// on level 5).
		///
		/// The file is decrypted, changed and encrypted again with THE SAME
		/// key byte. Before the first change a backup is created
		/// as PLAYER.DAT.bak.
		///
		/// THE HEIGHT IS STORED IN EIGHTHS OF A ZPOS STEP. The field at 0x58 is a whole word
		/// and holds zpos * 8, not zpos. Measured on three save games, each against
		/// the floor height of the tile from the LEV.ARK of the same save:
		///
		///   SAVE1  level 1  tile 55/13  field 640  -> 80   tile floor 10 -> zpos 80
		///   SAVE2  level 7  tile 38/31  field 768  -> 96   tile floor 12 -> zpos 96
		///
		/// Previously zpos was written here without the shift, and truncated to one byte.
		/// In SAVE3 the error could be read afterwards: it held 72, i.e. zpos 9,
		/// where the tile requires zpos 72 - 126 world units too deep. That is exactly how the
		/// user described it: the character is stuck below the floor on loading (2026-09-07).
		/// The reference says the same (playerdat.Z with "zpos => Z >> 3").
		///
		/// Hence the FIELD UNIT itself is passed, i.e. eighths of a zpos step. In
		/// both untouched save games the value is divisible by eight, but there
		/// the character was also standing on level ground. On a slope the floor lies
		/// in between, and the three extra bits are exactly for that - the
		/// reference's motion code also keeps the player's height in this
		/// finer unit (motion.playerMotionParams.z_4).
		///
		/// THE HEADING IS A FULL CIRCLE IN 16 BITS, at 0x5A. The suspicion that it was
		/// unresolved was unfounded: the reference keeps it as heading_full, and the
		/// object heading is the same value, only coarser (motion_init: heading << 0xD, i.e.
		/// eight directions of 8192 each). Zero is north, counted clockwise -
		/// the same counting as for every object in the world. Cross-check in SAVE3: it
		/// holds 33143, that is 182 degrees, and the upper byte divided by 32 gives
		/// object heading 4 - south.
		/// </summary>
		/// <returns>An error message, or null on success.</returns>
		/// <param name="pOWorldObjects">Object list of the level the character is on - for
		/// items that were picked up from the world and whose attachments are
		/// listed there. See UWInventoryWorkspace.WriteRecords.</param>
		/// <param name="pOLoadedRecords">The inventory records of the save game that was loaded -
		/// items still carried from it keep their links into that list. See UWInventoryWorkspace.WriteRecords.</param>
		public static string WritePosition(string psSaveFolder, int piLevel, int piPositionX,
			int piPositionY, int piZPosition, int piHeading, SavedState pOState = null,
			List<UWObject> pOWorldObjects = null, List<UWObject> pOLoadedRecords = null)
		{
			string lsFile = Path.Combine(psSaveFolder, "PLAYER.DAT");

			if (!File.Exists(lsFile))
				return "No PLAYER.DAT in " + psSaveFolder;

			string lsError = BuildSavedFile(File.ReadAllBytes(lsFile), piLevel, piPositionX, piPositionY, piZPosition, piHeading,
				pOState, pOWorldObjects, pOLoadedRecords, out byte[] lyFile);

			if (lsError != null)
				return lsError;

			WriteSavedFile(lsFile, lyFile);

			return null;
		}

		/// <summary>The file into its place, a .bak of the one there before the first write.</summary>
		public static void WriteSavedFile(string psFile, byte[] pyFile)
		{
			string lsBackup = psFile + ".bak";

			if (File.Exists(psFile) && !File.Exists(lsBackup))
				File.Copy(psFile, lsBackup);

			File.WriteAllBytes(psFile, pyFile);
		}

		/// <summary>
		/// WritePosition's work on a file's bytes (pyRaw, the base) without the disk (phase E step E11a-5): the place, the
		/// gathered state, the inventory and the player object; the enciphered file in pyFile. Returns an error or null.
		/// </summary>
		public static string BuildSavedFile(byte[] pyRaw, int piLevel, int piPositionX, int piPositionY, int piZPosition, int piHeading,
			SavedState pOState, List<UWObject> pOWorldObjects, List<UWObject> pOLoadedRecords, out byte[] pyFile)
		{
			pyFile = null;

			if (IsPlainTemplate(pyRaw))
				return "This is the unencrypted template, not a save game.";

			byte[] lyPlain = Decrypt(pyRaw);

			if (lyPlain == null || lyPlain.Length <= 0x5C)
				return "PLAYER.DAT is too short.";

			fWritePlace(lyPlain, piLevel, piPositionX, piPositionY, piZPosition, piHeading);

			fWriteState(lyPlain, pOState);
			fWriteCharacter(lyPlain, pOState);

			// The inventory can make the file longer or shorter - so afterwards
			// a new block is due.
			if (pOState != null && pOState.Equipment != null && pOState.Backpack != null)
			{
				string lsError = fWriteInventory(ref lyPlain, pOState.Equipment, pOState.Backpack, pOWorldObjects, pOLoadedRecords);

				if (lsError != null)
					return lsError;
			}

			// After the inventory - the link in the player object depends on the number of records.
			fWritePlayerObject(lyPlain, piPositionX, piPositionY, piZPosition, piHeading,
				pOState != null ? pOState.CurrentVitality : lyPlain[PlayerObjectOffset + 8]);

			pyFile = Encrypt(lyPlain, KeyFor(lyPlain));

			return null;
		}

		/// <summary>
		/// THE FIRST GAME'S SAVE FROM ITS RECORD (phase E step E11a-5, 2026-12-05): the session's live record (pORecord, which
		/// holds the quests, variables, story flags, runes, vitals and what the save's moment wrote into it -
		/// UWSavedStateUw1.WriteMoment) with the place, the inventory and the player object written in, as the original
		/// writes its player record from memory. No base file from the disk, no gathered state. The enciphered file in pyFile.
		/// </summary>
		public static string BuildSavedFile(UWPlayerFile pORecord, int piLevel, int piPositionX, int piPositionY, int piZPosition, int piHeading,
			int piHitPoints, UWObject[] pOEquipment, UWObject[] pOBackpack, List<UWObject> pOWorldObjects, List<UWObject> pOLoadedRecords,
			out byte[] pyFile)
		{
			pyFile = null;

			if (pORecord == null || pORecord.Game != UWGame.Uw1)
				return "No record of the first game to save.";

			byte[] lyPlain = Decrypt(pORecord.ToBytes());

			fWritePlace(lyPlain, piLevel, piPositionX, piPositionY, piZPosition, piHeading);

			if (pOEquipment != null && pOBackpack != null)
			{
				string lsError = fWriteInventory(ref lyPlain, pOEquipment, pOBackpack, pOWorldObjects, pOLoadedRecords);

				if (lsError != null)
					return lsError;
			}

			fWritePlayerObject(lyPlain, piPositionX, piPositionY, piZPosition, piHeading, piHitPoints);

			pyFile = Encrypt(lyPlain, KeyFor(lyPlain));

			return null;
		}

		/// <summary>The place, the facing and the level (1-based).</summary>
		private static void fWritePlace(byte[] pyPlain, int piLevel, int piPositionX, int piPositionY, int piZPosition, int piHeading)
		{
			UWBinary.Write16(pyPlain, UWPlayerRecordLayout.PositionX, piPositionX);
			UWBinary.Write16(pyPlain, UWPlayerRecordLayout.PositionY, piPositionY);
			UWBinary.Write16(pyPlain, UWPlayerRecordLayout.ZPosition, piZPosition & 0xFFFF);
			UWBinary.Write16(pyPlain, UWPlayerRecordLayout.Heading, piHeading & 0xFFFF);

			pyPlain[UWPlayerRecordLayout.Level] = (byte)piLevel;
		}

		/// <summary>
		/// The key byte the game writes: the name's first letter xor 0xAA, worked out anew at every save
		/// (PLAYDATA.C:107, Underworld Exhumed; both games). Until 2026-10-29 this port wrote a new game
		/// with the fixed key 0x2A and kept a file's key on later saves - harmless, the key travels in the
		/// file and any key deciphers, but not the bytes DOS writes (found by the PlayerFiles group).
		/// </summary>
		public static byte KeyFor(byte[] pyPlain)
		{
			return (byte)((pyPlain != null && pyPlain.Length > 0 ? pyPlain[0] : 0) ^ UWPlayerFile.KeyXor);
		}

		/// <summary>
		/// Attributes, skills, experience and rune bag.
		///
		/// All of this was only read until 2026-09-10. Skills raised at the shrine,
		/// a new level or collected runes would have been lost on saving.
		/// </summary>
		/// <summary>The three attributes, attack and defence, the named skills (phase E step E11a-5: the save's moment writes
		/// them into the record through here, the gathered save did too).</summary>
		public static void WriteAttributesAndSkills(byte[] pyPlain, int piStrength, int piDexterity, int piIntelligence, int piAttack, int piDefense,
			IReadOnlyList<int> pOSkills)
		{
			pyPlain[StrengthOffset] = (byte)(piStrength & 0xFF);
			pyPlain[StrengthOffset + 1] = (byte)(piDexterity & 0xFF);
			pyPlain[StrengthOffset + 2] = (byte)(piIntelligence & 0xFF);
			pyPlain[StrengthOffset + 3] = (byte)(piAttack & 0xFF);
			pyPlain[StrengthOffset + 4] = (byte)(piDefense & 0xFF);

			for (int liAt = 0; pOSkills != null && liAt < pOSkills.Count && liAt < SkillCount; liAt++)
				pyPlain[SkillsOffset + liAt] = (byte)(pOSkills[liAt] & 0xFF);
		}

		private static void fWriteCharacter(byte[] pyPlain, SavedState pOState)
		{
			if (pOState == null || !pOState.HasCharacter || pyPlain.Length <= 0x53)
				return;

			WriteAttributesAndSkills(pyPlain, pOState.Strength, pOState.Dexterity, pOState.Intelligence, pOState.Attack, pOState.Defense,
				pOState.Skills);

			pyPlain[LevelOffset] = (byte)(pOState.Level & 0xFF);
			UWBinary.Write32(pyPlain, 0x4E, pOState.Experience);
			pyPlain[0x52] = (byte)(pOState.AvailableSkillPoints & 0xFF);
			pyPlain[0x53] = (byte)(pOState.TotalSkillPoints & 0xFF);

			if (pOState.Runes == null)
				return;

			// Three bytes, read from the top down - An is bit 7 of the first.
			for (int liByte = 0; liByte < 3; liByte++)
				pyPlain[RuneFlagsOffset + liByte] = 0;

			for (int liRune = 0; liRune < RuneCount && liRune < pOState.Runes.Count; liRune++)
			{
				if (pOState.Runes[liRune])
					pyPlain[RuneFlagsOffset + (liRune / 8)] |= (byte)(1 << (7 - (liRune % 8)));
			}
		}

		/// <summary>
		/// Rewrites the inventory: slot table and records.
		///
		/// THE LAYOUT IS THE SAME AS WHEN READING (fParseInventory): from 0xF7 nineteen links
		/// with the record index in bits 6 to 15, from 0x137 the records of eight bytes each. Both lie
		/// after the 210 encrypted bytes and are in plain text.
		///
		/// THE RECORDS ARE RENUMBERED - first the thing in the slot, then its contents,
		/// depth first. The numbers from the loaded save are no longer usable: during play
		/// things are added and disappear, and an item picked up from the world
		/// has a number from the LEVEL list, not from this one.
		///
		/// The objects THEMSELVES ARE NOT CHANGED in the process. The game continues after
		/// saving, and their link fields then still belong to the list they
		/// came from. The new numbers exist only in the file.
		///
		/// WHAT HANGS OFF A THING follows the special link in the quantity field, provided it carries no
		/// quantity: for a container its contents, for a wand its
		/// spell object. It is resolved in order via already opened contents,
		/// the list of the loaded save game and finally the level's object list.
		/// </summary>
		private static string fWriteInventory(ref byte[] pyPlain, UWObject[] pOEquipment, UWObject[] pOBackpack,
			List<UWObject> pOWorldObjects, List<UWObject> pOLoadedRecords)
		{
			// The writer is shared with the second game's workspace since UW2 plan phase 3 step 3
			// (UWInventoryWorkspace.WriteRecords), the same code over this file's offsets.
			return UWInventoryWorkspace.WriteRecords(ref pyPlain, InventoryCountOffset, SlotTableOffset, InventoryRecordOffset,
				pOEquipment, pOBackpack, pOWorldObjects, pOLoadedRecords);
		}

		/// <summary>
		/// What else belongs in the save game besides location and heading. All of it was
		/// only READ until 2026-09-08: saving with us wrote a save in which the
		/// character stood somewhere else but still had the hunger, fatigue, time of day
		/// and active spells from loading.
		/// </summary>
		public class SavedState
		{
			public int Hunger;

			public int Fatigue;

			public int ClockValue;

			/// <summary>The level the moonstone lies on (see MoonstoneLevel), 0 for
			/// nowhere. Below zero leaves the byte as it was.</summary>
			public int MoonstoneLevel = -1;

			/// <summary>Upper nibble of 0x5E, see SilverTreeLevel. Below zero leaves it as it
			/// was.</summary>
			public int SilverTreeLevel = -1;

			/// <summary>How many incense visions have been seen (0x61, bits 0 and 1).</summary>
			public int? IncenseCounter;

			/// <summary>The two endgame bits in 0x62 (see TalismansDestroyable,
			/// GaramonBuried); null leaves them as they were.</summary>
			public bool? TalismansDestroyable;

			public bool? GaramonBuried;

			/// <summary>0x60 bit 7, see CupOfWonderFound; null leaves it as it was.</summary>
			public bool? CupOfWonderFound;

			/// <summary>0x60 bit 6, see KeyOfTruthGiven; null leaves it as it was.</summary>
			public bool? KeyOfTruthGiven;

			/// <summary>0x60 bit 5, see OrbDestroyed; null leaves it as it was.</summary>
			public bool? OrbDestroyed;

			/// <summary>0xB0, see OrbManaBackup; null leaves it as it was.</summary>
			public int? OrbManaBackup;

			public int CurrentVitality;

			public int MaxVitality;

			public int CurrentMana;

			public int MaxMana;

			/// <summary>How much poison is still active, four bits.</summary>
			public int Poison;

			/// <summary>How drunk the character is, six bits.</summary>
			public int Intoxication;

			/// <summary>Byte 0x3B (see MealHealCounter); below zero leaves it as it was.</summary>
			public int MealHealCounter = -1;

			/// <summary>Byte 0x3C (see Counter3C); below zero leaves it as it was.</summary>
			public int Counter3C = -1;

			/// <summary>0xC2 to 0xCA (see LoreByLevel); null leaves them as they were.</summary>
			public byte[] LoreByLevel;

			/// <summary>PLAYER.DAT 0x4A, the carried load in tenths of a stone as the original's
			/// running total (see UWInventoryModel.WeightOffsetTenthStones); below zero leaves it as
			/// it was.</summary>
			public int CarriedWeight = -1;

			/// <summary>How long the mushroom effect still lasts, two bits.</summary>
			public int Hallucination;

			/// <summary>The byte at SwimCounterOffset; below zero leaves it as it was.</summary>
			public int SwimCounter = -1;

			/// <summary>The kin alarm (UWCritterAlarm.SaveInto). An index below zero leaves all
			/// five fields as they were, a tile below zero leaves time and tile.</summary>
			public int AlarmIndex = -1;

			public int AlarmKind = UWCritterAlarm.NoKind;

			public uint AlarmTime;

			public int AlarmTileX = -1;

			public int AlarmTileY = -1;

			/// <summary>Sound effects and music, each 1 on, 0 off, below zero leaves the two
			/// bit pairs of SettingsOffset as they were. The original saves them per save game
			/// and switches to them on loading - see SettingsOffset.</summary>
			public int SoundEnabled = -1;

			public int MusicEnabled = -1;

			/// <summary>At most three; anything beyond that is not written.</summary>
			public IReadOnlyList<ActiveSpell> ActiveSpells;

			/// <summary>All quest flags, numbered from zero. Shorter than
			/// QuestFlagCount is allowed; the rest then stays as it is.</summary>
			public IReadOnlyList<int> QuestFlags;

			/// <summary>All game variables, numbered from zero.</summary>
			public IReadOnlyList<int> GameVariables;

			/// <summary>The runes on the shelf, at most three. Shorter means the
			/// remaining slots are cleared.</summary>
			public IReadOnlyList<int> SelectedRunes;

			// ---- since 2026-09-10, for saving from the options panel

			/// <summary>False means: this group is not written and the old contents
			/// stay. That way SavedState stays usable for a caller that only wants to write
			/// the location.</summary>
			public bool HasCharacter;

			public int Strength;

			public int Dexterity;

			public int Intelligence;

			public int Attack;

			public int Defense;

			/// <summary>The eighteen named skills, in save game
			/// order.</summary>
			public IReadOnlyList<int> Skills;

			public int Level;

			public int Experience;

			public int AvailableSkillPoints;

			public int TotalSkillPoints;

			/// <summary>Which of the 24 runes are in the bag.</summary>
			public IReadOnlyList<bool> Runes;

			/// <summary>Null means: the inventory stays as it is in the file.</summary>
			public UWObject[] Equipment;

			public UWObject[] Backpack;
		}

		// THE SAVE'S MOMENT'S PIECES (phase E step E11a-5, 2026-12-05): what the components hold - the lore per level, the
		// carried load, the kin alarm, the sound switches, the shelf - written into the first game's record when it saves
		// (UWSavedStateUw1.WriteMoment), and by fWriteState for the gathered save, one encoding.

		/// <summary>The Lore skill noted per level (LoreByLevelOffset); null leaves it.</summary>
		public static void WriteLore(byte[] pyPlain, byte[] pyLore)
		{
			for (int liAt = 0; pyLore != null && liAt < LoreByLevelCount && liAt < pyLore.Length; liAt++)
				pyPlain[LoreByLevelOffset + liAt] = pyLore[liAt];
		}

		/// <summary>The carried load in tenth-stones, the original's running total; below zero leaves it.</summary>
		public static void WriteCarriedWeight(byte[] pyPlain, int piWeight)
		{
			if (piWeight >= 0)
				UWBinary.Write16(pyPlain, CarriedWeightOffset, piWeight);
		}

		/// <summary>The kin alarm (0xBA-0xC1, UWCritterAlarm.SaveInto's numbers); an index below zero leaves it, a tile
		/// below zero leaves the time and the tile.</summary>
		public static void WriteAlarm(byte[] pyPlain, int piIndex, int piKind, uint piTime, int piTileX, int piTileY)
		{
			if (piIndex < 0)
				return;

			pyPlain[AlarmIndexOffset] = (byte)(piIndex & 0xFF);
			pyPlain[AlarmKindOffset] = (byte)(piKind & 0xFF);

			if (piTileX >= 0 && piTileY >= 0)
			{
				UWBinary.Write32(pyPlain, AlarmTimeOffset, unchecked((int)piTime));
				pyPlain[AlarmTileXOffset] = (byte)(piTileX & 0xFF);
				pyPlain[AlarmTileYOffset] = (byte)(piTileY & 0xFF);
			}
		}

		/// <summary>Sound and music on (1) or off (0) - below zero leaves a switch (SettingsOffset).</summary>
		public static void WriteSoundSettings(byte[] pyPlain, int piSound, int piMusic)
		{
			if (piSound >= 0)
				pyPlain[SettingsOffset] = (byte)((pyPlain[SettingsOffset] & ~(SoundSettingMask << SoundEnabledShift))
					| ((piSound != 0 ? 1 : 0) << SoundEnabledShift));

			if (piMusic >= 0)
				pyPlain[SettingsOffset] = (byte)((pyPlain[SettingsOffset] & ~(SoundSettingMask << MusicEnabledShift))
					| ((piMusic != 0 ? 1 : 0) << MusicEnabledShift));
		}

		/// <summary>The runes on the shelf and their count.</summary>
		public static void WriteShelf(byte[] pyPlain, IReadOnlyList<int> pOShelf)
		{
			// The three runes on the shelf. An empty slot holds 24, not zero - zero
			// would be the rune An.
			for (int liAt = 0; liAt < miSelectedRuneSlots; liAt++)
			{
				pyPlain[SelectedRunesOffset + liAt] =
					pOShelf != null && liAt < pOShelf.Count
						? (byte)(pOShelf[liAt] & 0xFF)
						: (byte)SelectedRuneNone;
			}

			// THE RUNE COUNT, 0x60 bits 2-3 (nrunes, UnderworldExhumed player.h): the original puts
			// the next rune at shelf[nrunes] (mous_in_rune, RUNES.C) and draws all three slots
			// whatever the count. Ours never wrote it, so a save of ours with two runes on the shelf
			// carried 0, and in the original the next rune overwrote the first slot (2026-10-13).
			int liRuneCount = pOShelf != null ? System.Math.Min(pOShelf.Count, miSelectedRuneSlots) : 0;

			pyPlain[RuneCountOffset] = (byte)((pyPlain[RuneCountOffset] & ~(RuneCountMask << RuneCountShift))
				| ((liRuneCount & RuneCountMask) << RuneCountShift));
		}

		/// <summary>
		/// Writes hunger, fatigue, vitality, mana, clock, moonstone and silver tree level,
		/// quest flags, game variables, selected runes, poison, intoxication, hallucination,
		/// the endgame bits and the active spells.
		///
		/// THE SPELL SLOTS ARE OVERWRITTEN COMPLETELY, including the empty ones. The original
		/// does leave a finished spell in place and only counts the count down (see
		/// fParseActiveSpells), but a leftover nobody reads any more helps nobody - and
		/// a cleanly zeroed slot is harmless with respect to the original, because the count
		/// decides anyway.
		///
		/// THE COUNT is in bits 6 to 9 of a word that also carries other flags (the drawn weapon,
		/// the poison, the rune count, the plot bits of 0x60; UnderworldExhumed player.h). It is
		/// therefore masked in, not written over - the same mask as in the reference (0xFC3F).
		/// </summary>
		private static void fWriteState(byte[] pyPlain, SavedState pOState)
		{
			// The last field is the clock at 0xCE to 0xD1.
			if (pOState == null || pyPlain.Length <= 0xD1)
				return;

			pyPlain[0x39] = (byte)(pOState.Hunger & 0xFF);
			pyPlain[0x3A] = (byte)(pOState.Fatigue & 0xFF);

			if (pOState.MealHealCounter >= 0)
				pyPlain[MealHealCounterOffset] = (byte)(pOState.MealHealCounter & 0xFF);

			if (pOState.Counter3C >= 0)
				pyPlain[Counter3COffset] = (byte)(pOState.Counter3C & 0xFF);

			WriteLore(pyPlain, pOState.LoreByLevel);
			WriteCarriedWeight(pyPlain, pOState.CarriedWeight);

			pyPlain[CurrentVitalityOffset] = (byte)(pOState.CurrentVitality & 0xFF);
			pyPlain[MaxVitalityOffset] = (byte)(pOState.MaxVitality & 0xFF);
			pyPlain[CurrentManaOffset] = (byte)(pOState.CurrentMana & 0xFF);
			pyPlain[MaxManaOffset] = (byte)(pOState.MaxMana & 0xFF);

			UWBinary.Write32(pyPlain, 0xCE, pOState.ClockValue);

			if (pOState.SwimCounter >= 0)
				pyPlain[SwimCounterOffset] = (byte)(pOState.SwimCounter & 0xFF);

			WriteAlarm(pyPlain, pOState.AlarmIndex, pOState.AlarmKind, pOState.AlarmTime, pOState.AlarmTileX, pOState.AlarmTileY);
			WriteSoundSettings(pyPlain, pOState.SoundEnabled, pOState.MusicEnabled);

			// Lower nibble of 0x5E; the upper one is the silver tree and stays.
			if (pOState.MoonstoneLevel >= 0)
				pyPlain[0x5E] = (byte)((pyPlain[0x5E] & 0xF0) | (pOState.MoonstoneLevel & 0xF));

			fWriteQuestFlags(pyPlain, pOState.QuestFlags);
			fWriteGameVariables(pyPlain, pOState.GameVariables);

			WriteShelf(pyPlain, pOState.SelectedRunes);

			// THE POISON SITS IN THE SAME BYTE as the spell count: bit 0 unknown, bit 1 the drawn
			// weapon (play_drawn, UnderworldExhumed player.h and CONVVARS.C; "dream stage" here
			// until 2026-10-12 was wrong), bits 2-5 poison, from bit 6 the count (the reference: playerdatstatus.play_poison with
			// its mask 0xC3 on byte 0x60, i.e. our 0x5F). So first mask in the poison
			// and then the count - each touches only its own bits.
			UWPlayerRecordUw1.WritePoison(pyPlain, pOState.Poison);

			// The intoxication spans a byte boundary - bits 4 to 9 of a word in which
			// the mushroom effect sits below and a plot marker above. So it is also
			// masked in, not written over.
			// The mushroom effect sits directly below, bits 2 and 3 of the same byte (UWPlayerRecordUw1.WriteDrink writes
			// both; until E11a-4 the mushrooms were written further down, after the incense and story bits of 0x61-0x62,
			// which touch other bits).
			UWPlayerRecordUw1.WriteDrink(pyPlain, pOState.Intoxication, pOState.Hallucination);

			// The endgame bits are in the byte above, bits 2 and 3 - the intoxication
			// only occupies bits 0 and 1 there.
			if (pOState.IncenseCounter.HasValue)
				pyPlain[0x61] = (byte)((pyPlain[0x61] & 0xFC) | (pOState.IncenseCounter.Value & 3));

			if (pOState.TalismansDestroyable.HasValue)
				pyPlain[0x62] = (byte)((pyPlain[0x62] & 0xFB) | (pOState.TalismansDestroyable.Value ? 4 : 0));

			if (pOState.GaramonBuried.HasValue)
				pyPlain[0x62] = (byte)((pyPlain[0x62] & 0xF7) | (pOState.GaramonBuried.Value ? 8 : 0));

			if (pOState.SilverTreeLevel >= 0)
				pyPlain[0x5E] = (byte)((pyPlain[0x5E] & 0x0F) | ((pOState.SilverTreeLevel & 0xF) << 4));

			if (pOState.CupOfWonderFound.HasValue)
				pyPlain[0x60] = (byte)((pyPlain[0x60] & 0x7F) | (pOState.CupOfWonderFound.Value ? 0x80 : 0));

			if (pOState.KeyOfTruthGiven.HasValue)
				pyPlain[0x60] = (byte)((pyPlain[0x60] & 0xBF) | (pOState.KeyOfTruthGiven.Value ? 0x40 : 0));

			if (pOState.OrbDestroyed.HasValue)
				pyPlain[0x60] = (byte)((pyPlain[0x60] & 0xDF) | (pOState.OrbDestroyed.Value ? 0x20 : 0));

			if (pOState.OrbManaBackup.HasValue)
				pyPlain[0xB0] = (byte)(pOState.OrbManaBackup.Value & 0xFF);

			int liCount = 0;

			for (int liAt = 0; liAt < MaxActiveSpells; liAt++)
			{
				bool lbHasSpell = pOState.ActiveSpells != null && liAt < pOState.ActiveSpells.Count;

				if (!lbHasSpell)
				{
					UWPlayerRecordUw1.ClearActiveSpell(pyPlain, liAt);

					continue;
				}

				ActiveSpell lOSpell = pOState.ActiveSpells[liAt];

				// Swapped nibbles - see fParseActiveSpells.
				UWPlayerRecordUw1.WriteActiveSpell(pyPlain, liAt, lOSpell.MajorClass, lOSpell.MinorClass, lOSpell.Stability);

				liCount++;
			}

			UWPlayerRecordUw1.WriteActiveSpellCount(pyPlain, liCount);
		}

		/// <summary>Byte holding the poison - see fWriteState. The same as the lower
		/// byte of ActiveSpellCountOffset.</summary>
		private const int PoisonOffset = 0x5F;

		/// <summary>Word holding the intoxication - in bits 4 to 9.</summary>
		private const int IntoxicationOffset = 0x61;

		private const int MealHealCounterOffset = 0x3B;

		/// <summary>The carried load, a running total in the original.</summary>
		private const int CarriedWeightOffset = UWPlayerRecordLayout.Weight;

		private const int Counter3COffset = 0x3C;

		/// <summary>
		/// Writes the quest flags - the first 32 as single bits, the rest as whole
		/// bytes after them. Counterpart to reading in fReadStoredState.
		/// </summary>
		private static void fWriteQuestFlags(byte[] pyPlain, IReadOnlyList<int> pOFlags)
		{
			if (pOFlags == null)
				return;

			for (int liAt = 0; liAt < pOFlags.Count && liAt < QuestFlagCount; liAt++)
			{
				if (liAt < QuestFlagBitCount)
				{
					int liByte = QuestFlagOffset + (liAt / 8);
					int liBit = 1 << (liAt % 8);

					if (pOFlags[liAt] != 0)
						pyPlain[liByte] |= (byte)liBit;
					else
						pyPlain[liByte] &= (byte)~liBit;

					continue;
				}

				// The dreams are a word (DreamQuestFlag).
				if (liAt == DreamQuestFlag)
				{
					UWBinary.Write16(pyPlain, DreamsOffset, pOFlags[liAt] & 0xFFFF);

					continue;
				}

				pyPlain[QuestFlagOffset + (QuestFlagBitCount / 8) + (liAt - QuestFlagBitCount)]
					= (byte)(pOFlags[liAt] & 0xFF);
			}
		}

		/// <summary>Writes the game variables, one byte each. They are six bits wide
		/// (see UWGameVariables), but the whole byte is written - that is also how it is
		/// in the save game.</summary>
		private static void fWriteGameVariables(byte[] pyPlain, IReadOnlyList<int> pOVariables)
		{
			if (pOVariables == null)
				return;

			for (int liAt = 0; liAt < pOVariables.Count && liAt < GameVariableCount; liAt++)
				pyPlain[GameVariableOffset + liAt] = (byte)(pOVariables[liAt] & 0xFF);
		}

		/// <summary>If the file carries its name in plain text, it is the unencrypted
		/// template.</summary>
		public static bool IsPlainTemplate(byte[] pyRaw)
		{
			if (pyRaw == null || pyRaw.Length < 2)
				return true;

			return pyRaw[0] >= 'A' && pyRaw[0] <= 'Z'
				&& (pyRaw[1] == 0 || (pyRaw[1] >= 'A' && pyRaw[1] <= 'Z'));
		}

		/// <summary>For a player.dat from a save game: decrypts the first 210
		/// bytes. The first byte of the file is the seed and is not part of the data.
		/// The counter is reset at 80 and 160 - that is what the format
		/// description says and is not a guess.</summary>
		public static byte[] Decrypt(byte[] pyRaw)
		{
			if (pyRaw == null || pyRaw.Length < 2)
				return pyRaw;

			byte[] lyResult = new byte[pyRaw.Length - 1];
			System.Array.Copy(pyRaw, 1, lyResult, 0, lyResult.Length);

			fXor(lyResult, 0, pyRaw[0]);

			return lyResult;
		}

		/// <summary>
		/// The cipher of PLAYER.DAT over the first EncryptedLength bytes from piOffset: each
		/// byte XOR the key plus a counter that starts at 3, grows by 3 and restarts at bytes
		/// 80 and 160. An XOR is its own inverse, so Decrypt and Encrypt share this one loop
		/// (until 2026-10-11 each had its own copy).
		/// </summary>
		private static void fXor(byte[] pyData, int piOffset, byte pyKey)
		{
			byte lyIncrement = 3;

			for (int liIndex = 0; liIndex < EncryptedLength && piOffset + liIndex < pyData.Length; liIndex++)
			{
				if (liIndex == 80 || liIndex == 160)
					lyIncrement = 3;

				pyData[piOffset + liIndex] ^= (byte)(pyKey + lyIncrement);
				lyIncrement += 3;
			}
		}


		/// <summary>
		/// Counterpart to Decrypt: turns a decrypted block back into a
		/// save game file, with the key byte in front.
		///
		/// The encryption is an XOR and thus its own inverse - it is
		/// the same loop as for reading (fXor).
		/// </summary>
		public static byte[] Encrypt(byte[] pyPlain, byte pyKey)
		{
			if (pyPlain == null)
				return null;

			byte[] lyResult = new byte[pyPlain.Length + 1];

			lyResult[0] = pyKey;
			System.Array.Copy(pyPlain, 0, lyResult, 1, pyPlain.Length);

			fXor(lyResult, 1, pyKey);

			return lyResult;
		}

		/// <summary>The inventory records, counted from 1 - entry 0 is always null, the format
		/// has no record 0. Also serves as the object list for the contents of
		/// containers.</summary>
		public List<UWObject> InventoryRecords { get; private set; } = new List<UWObject>();

		/// <summary>The eleven equipment slots in the original's order: helmet, chest,
		/// gloves, leggings, boots, right shoulder, left shoulder, right hand,
		/// left hand, right ring, left ring. Empty slots are null.</summary>
		public UWObject[] Equipment { get; private set; } = new UWObject[EquipmentSlotCount];

		/// <summary>The eight backpack slots. Empty ones are null.</summary>
		public UWObject[] Backpack { get; private set; } = new UWObject[BackpackSlotCount];

		public const int EquipmentSlotCount = 11;

		public const int BackpackSlotCount = 8;

		private const int SlotTableOffset = 0xF7;

		public const int InventoryRecordOffset = 0x137;

		public const int InventoryRecordSize = UWObjectRecordCodec.RecordSize;

		/// <summary>Number of inventory records plus one, sixteen bits in plain text - see
		/// fWriteInventory. The reference says 0xD3, but counts the key byte too.</summary>
		private const int InventoryCountOffset = 0xD2;

		/// <summary>
		/// Reads the inventory.
		///
		/// From 0x137 follow records of eight bytes each, with the same layout as world objects. From 0xF7
		/// there are 19 links to them: eleven equipment slots and eight backpack slots. The
		/// record index is in BITS 6 TO 15 there, not a plain number - the same
		/// format as an object's chain field.
		///
		/// uw-formats.txt does not describe the records ("how items are stored" is a
		/// TODO there). The details come from UnderworldGodot (MIT) and were recalculated
		/// against real save games.
		/// </summary>
		private void fParseInventory(byte[] pyData)
		{
			InventoryRecords = new List<UWObject> { null };

			for (int liAt = InventoryRecordOffset; liAt + InventoryRecordSize <= pyData.Length; liAt += InventoryRecordSize)
				InventoryRecords.Add(fParseRecord(pyData, liAt));

			Equipment = new UWObject[EquipmentSlotCount];
			Backpack = new UWObject[BackpackSlotCount];

			for (int liSlot = 0; liSlot < EquipmentSlotCount + BackpackSlotCount; liSlot++)
			{
				int liAt = SlotTableOffset + (liSlot * 2);

				if (liAt + 1 >= pyData.Length)
					break;

				int liIndex = UWBinary.Read16OrZero(pyData, liAt) >> 6;

				if (liIndex < 1 || liIndex >= InventoryRecords.Count)
					continue;

				if (liSlot < EquipmentSlotCount)
					Equipment[liSlot] = InventoryRecords[liIndex];
				else
					Backpack[liSlot - EquipmentSlotCount] = InventoryRecords[liIndex];
			}

			// Resolve container contents right here while the correct object list is at
			// hand. Later UWInventory would resolve them against the LEVEL's object list and
			// thereby put completely unrelated things into the sack.
			for (int liRecord = 1; liRecord < InventoryRecords.Count; liRecord++)
			{
				if (InventoryRecords[liRecord] != null)
					InventoryRecords[liRecord].EnsureContentsLoaded(InventoryRecords);
			}
		}

		/// <summary>
		/// The carried objects in the order of their chain: from the player object's own link
		/// (word 3 of the copy at PlayerObjectOffset) record by record along the link field. It is
		/// the order in which RestoreGame puts them into the level (ovr118_573, see
		/// UWCarriedSlots) - not the slot order: an item added during play joins the chain
		/// where the original put it.
		/// </summary>
		public List<UWObject> GetCarriedChain()
		{
			List<UWObject> lOChain = new List<UWObject>();

			if (PlainBytes == null || PlainBytes.Length < PlayerObjectOffset + 8 || InventoryRecords == null)
				return lOChain;

			int liCount = PlainBytes.Length > InventoryCountOffset + 1
				? UWBinary.Read16OrZero(PlainBytes, InventoryCountOffset) - 1
				: InventoryRecords.Count - 1;

			int liFirst = UWBinary.Read16OrZero(PlainBytes, PlayerObjectOffset + 6) >> 6;

			// Only records up to the declared count take part; a circle ends the walk.
			foreach (UWObject lOObject in UWObjectChain.WalkFrom(liFirst, InventoryRecords, liCount + 1,
				InventoryRecords.Count))
				lOChain.Add(lOObject);

			return lOChain;
		}

		/// <summary>One inventory record - the same eight bytes as a level's object record
		/// (UWObjectRecordCodec, 2026-10-12). The caller's loop only passes whole records.</summary>
		private static UWObject fParseRecord(byte[] pyData, int piAt)
		{
			UWObject lOObject = new UWObject((ushort)UWObjectRecordCodec.ReadId(pyData, piAt));

			UWObjectRecordCodec.Read(pyData, piAt, lOObject);

			return lOObject;
		}

		/// <summary>Attaches their images to the inventory items. Separate from reading because
		/// UWPlayerData does not know the textures - DataImport supplies them afterwards.</summary>
		public void AssignTextures(UWTextures pOTextures)
		{
			if (pOTextures == null)
				return;

			for (int liRecord = 1; liRecord < InventoryRecords.Count; liRecord++)
			{
				UWObject lOObject = InventoryRecords[liRecord];

				if (lOObject == null || lOObject.ID > 460)
					continue;

				try
				{
					lOObject.Texture = pOTextures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, lOObject.ID);
				}
				catch
				{
				}
			}
		}
		private void fParse(byte[] pyData)
		{
			if (pyData.Length < 0x60)
				return;

			PlainBytes = (byte[])pyData.Clone();

			StringBuilder lOName = new StringBuilder();

			for (int liIndex = 0; liIndex < NameFieldLength; liIndex++)
			{
				byte lyChar = pyData[NameOffset + liIndex];

				if (lyChar == 0)
					break;

				lOName.Append((char)lyChar);
			}

			Name = lOName.ToString();

			Strength = pyData[StrengthOffset];
			Dexterity = pyData[StrengthOffset + 1];
			Intelligence = pyData[StrengthOffset + 2];
			Attack = pyData[StrengthOffset + 3];
			Defense = pyData[StrengthOffset + 4];

			for (int liIndex = 0; liIndex < SkillCount; liIndex++)
				miSkills[liIndex] = pyData[SkillsOffset + liIndex];

			// The bits run from the top down: An is in bit 7 of the first byte, Ylem in
			// bit 0 of the third.
			for (int liIndex = 0; liIndex < RuneCount; liIndex++)
			{
				int liByte = RuneFlagsOffset + (liIndex / 8);

				mbRunes[liIndex] = liByte < pyData.Length
					&& ((pyData[liByte] >> (7 - (liIndex % 8))) & 1) != 0;
			}

			for (int liSlot = 0; liSlot < miSelectedRunes.Length; liSlot++)
			{
				int liAt = SelectedRunesOffset + liSlot;

				miSelectedRunes[liSlot] = liAt < pyData.Length && pyData[liAt] != SelectedRuneNone
					? pyData[liAt]
					: -1;
			}

			CurrentVitality = pyData[CurrentVitalityOffset];
			MaxVitality = pyData[MaxVitalityOffset];
			CurrentMana = pyData[CurrentManaOffset];
			MaxMana = pyData[MaxManaOffset];
			Hunger = pyData[0x39];
			Fatigue = pyData[0x3A];
			MealHealCounter = pyData[MealHealCounterOffset];
			Counter3C = pyData[Counter3COffset];

			for (int liAt = 0; liAt < LoreByLevelCount && LoreByLevelOffset + liAt < pyData.Length; liAt++)
				LoreByLevel[liAt] = pyData[LoreByLevelOffset + liAt];

			// The game clock, a whole four-byte word. Its unit is given in the
			// reference's conversions: 0x3C00 per game minute, 0xE1000 per hour
			// (playerdatclock.Minute and TwelveHourClock), so one day is 0x1518000.
			ClockValue = (int)UWBinary.Read32OrZero(pyData, 0xCE);
			Level = pyData[LevelOffset];

			CurrentWeight = UWBinary.Read16OrZero(pyData, 0x4A);
			// The original does not compute the carried load on demand but keeps it
			// as a running total. What the game shows, however, is the REMAINING capacity,
			// i.e. maximum load minus carried, divided by ten (per the reference
			// uimanager_views.RefreshWeightDisplay, cross-checked against a save game of the
			// user: 420 minus 345 gives 75, 7 is shown).
			CarriedWeight = UWBinary.Read16OrZero(pyData, CarriedWeightOffset);
			MaxWeight = UWBinary.Read16OrZero(pyData, 0x4C);
			Experience = UWBinary.Read32OrZero(pyData, 0x4E);
			AvailableSkillPoints = pyData[0x52];
			TotalSkillPoints = pyData[0x53];

			// The class is in the upper three bits of a byte otherwise used for other things.
			//
			// Cross-checked against three of the user's save games (2026-09-03): 0x73 gives Tinker,
			// 0x2F Mage, 0x0D Fighter - all three match the original. Byte 0x63
			// was suspected for a while; it happens to give the same result for two of the three
			// characters and only stands out with the third. So there is NO offset shift in
			// the docs here, unlike with the location values.
			CharacterClass = (pyData[0x64] >> 5) & 0x7;

			// THE SAME BYTE carries two more things, and the paperdoll needs both:
			// bit 1 is the gender, bits 2 to 4 the body shape. From the reference
			// (playerdat.Body and playerdat.gender, there at 0x65 - our count is
			// one lower because the file's key byte is not counted).
			IsFemale = ((pyData[0x64] >> 1) & 0x1) != 0;
			Body = (pyData[0x64] >> 2) & 0x7;
			IsLeftHanded = (pyData[0x64] & 0x1) == 0;
			IsEasyDifficulty = pyData.Length > DifficultyOffset && pyData[DifficultyOffset] != 0;

			fReadStoredState(pyData);

			// Until 2026-09-01 the location values were off by one byte and the level by two.
			// Noticed on real save games: the tiles came out as 596 and 768,
			// the level as 11 and 62. With these offsets the same files give tile
			// 30/60 on level 1 and tile 6/27 on level 5 - all within the valid range.
			//
			// The UPPER byte of PositionX is the tile, the lower one the fine position within it.
			PositionX = UWBinary.Read16OrZero(pyData, 0x54);
			PositionY = UWBinary.Read16OrZero(pyData, 0x56);
			// The field holds zpos * 8 - see WritePosition.
			ZPosition = UWBinary.Read16OrZero(pyData, 0x58) >> 3;
			Heading = UWBinary.Read16OrZero(pyData, 0x5A);
			DungeonLevel = pyData[0x5C];
			MoonstoneLevel = pyData[0x5E] & 0xF;
			SilverTreeLevel = (pyData[0x5E] >> 4) & 0xF;
			TalismansDestroyable = (pyData[0x62] & 4) != 0;
			IncenseCounter = pyData[0x61] & 0x3;
			GaramonBuried = (pyData[0x62] & 8) != 0;
			CupOfWonderFound = (pyData[0x60] & 0x80) != 0;
			KeyOfTruthGiven = (pyData[0x60] & 0x40) != 0;
			OrbDestroyed = (pyData[0x60] & 0x20) != 0;
			OrbManaBackup = pyData[0xB0];
			Intoxication = (UWBinary.Read16OrZero(pyData, IntoxicationOffset) >> 4) & 0x3F;
			Hallucination = (pyData[IntoxicationOffset] >> 2) & 0x3;
			Poison = (pyData[PoisonOffset] >> 2) & 0xF;
			SwimCounter = pyData[SwimCounterOffset];

			if (pyData.Length > AlarmTileYOffset)
			{
				AlarmIndex = pyData[AlarmIndexOffset];
				AlarmKind = pyData[AlarmKindOffset];
				AlarmTime = UWBinary.Read32OrZero(pyData, AlarmTimeOffset);
				AlarmTileX = pyData[AlarmTileXOffset];
				AlarmTileY = pyData[AlarmTileYOffset];
			}

			SoundEnabled = ((pyData[SettingsOffset] >> SoundEnabledShift) & SoundSettingMask) != 0;
			MusicEnabled = ((pyData[SettingsOffset] >> MusicEnabledShift) & SoundSettingMask) != 0;

			fParseActiveSpells(pyData);

			fParseInventory(pyData);

			IsLoaded = true;
		}
	}
}
