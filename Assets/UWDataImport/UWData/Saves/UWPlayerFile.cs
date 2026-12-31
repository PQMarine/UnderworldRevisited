#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A SAVE GAME'S PLAYER.DAT OF EITHER GAME, AS A FILE:
    /// the key byte, the player record deciphered, the plain count word and the inventory workspace
    /// (Underworld Exhumed, docs/FORMATS.md "PLAYER.DAT"; INVSAVE.C:94 and :243, PLAYDATA.C:86 and
    /// :101). Read and written back byte for byte. THE RECORD IS AN OBJECT OF ITS GAME (UWPlayerRecordUw1,
    /// UWPlayerRecordUw2): what both games keep alike is here - the bytes to 0x5D agree (UWPlayerRecordLayout) -, what lies
    /// in another place is asked of the game's own class. It IS the character: the name, the class, the attributes, the
    /// runes, the load and the place are read here when they are asked for, no copy stands beside it.
    ///
    /// THE FILE: the key (the name's first letter xor 0xAA), the record enciphered (0xD2 bytes in the
    /// first game, 0x37D in the second), a word - the saved objects plus one - and the workspace of
    /// that many times 8 plus 0x5B bytes, plain: the player object (0x1B), the object on the cursor
    /// (8), 0x1C slot words (0 to 0x12 used), then the saved objects from number 1, 8 bytes each.
    ///
    /// THE CIPHERS, each its own inverse, over blocks of 0x50 bytes with the chain restarting in each:
    /// the first game xors byte i with key + 3 (i + 1) (UW1 MISCUTIL.C:268); the second builds a table of 0x50 from the key and xors byte i with the table plus the
    /// previous plain and enciphered bytes (MISCUTIL.C:281-297: a block shorter than 2 bytes stays as it
    /// is).
    /// </summary>
    public abstract class UWPlayerFile
    {
        public const int Uw1RecordSize = 0xD2;

        public const int Uw2RecordSize = 0x37D;

        public const int CipherBlock = 0x50;

        /// <summary>The key byte is the name's first letter xor this.</summary>
        public const int KeyXor = 0xAA;

        public const int WorkspaceHeaderSize = 0x5B;

        public const int PlayerObjectSize = 0x1B;

        public const int CursorObjectOffset = 0x1B;

        public const int SlotsOffset = 0x23;

        public const int SlotCount = 0x1C;

        /// <summary>Slots 0 to 0x12 are used; the words after them hold whatever was there.</summary>
        public const int UsedSlotCount = 0x13;

        public const int SavedObjectSize = 8;

        /// <summary>
        /// A new file's workspace: the header and the empty record 0, as the count word 1 says (header + 8 * count). A header
        /// alone would make the first save with something carried fail with "PLAYER.DAT is too short for an inventory".
        /// </summary>
        public const int NewWorkspaceSize = WorkspaceHeaderSize + SavedObjectSize;

        /// <summary>The rune bag: a bit per rune, rune r at bit 7 - (r &amp; 7) of byte r / 8 (An at bit 7 of the first
        /// byte, Ylem at bit 0 of the third; UE include/player.h:20).</summary>
        public const int RuneBagOffset = UWPlayerRecordLayout.RuneBag;

        public const int RuneCount = 0x18;

        /// <summary>The load's limit in tenths of a stone, made once with the character (the first game Str x 20, the
        /// second Str x 13 + 300) and never rewritten.</summary>
        public const int MaxWeightOffset = UWPlayerRecordLayout.MaxWeight;

        public const int HungerOffset = 0x39;

        public const int FatigueOffset = 0x3A;

        /// <summary>The meal's heal counter (food_heal).</summary>
        public const int MealHealOffset = 0x3B;

        public const int Counter3COffset = 0x3C;

        /// <summary>The player object's hit points in the workspace: the vitality the game keeps on loading
        /// (getPlayerInvCopy overwrites the record's, Underworld Exhumed docs/FORMATS.md "PLAYER.DAT").</summary>
        public const int WorkspaceHitPointsOffset = 8;

        /// <summary>The name field, 30 bytes with its terminating zero (UnderworldExhumed player.h, char name[0x1E]);
        /// character creation copies at most 29 characters (CHARGEN.C), so a longer name from the original is read and
        /// written whole.</summary>
        private const int NameLength = 0x1E;

        /// <summary>The most characters a name holds - the field less its terminating zero.</summary>
        public const int MaxNameLength = NameLength - 1;

        /// <summary>The named skills (UWSkill) count from the third of the twenty, after attack and defence.</summary>
        public const int NamedSkillsFrom = 2;

        /// <summary>How many skills have a name (UWSkill).</summary>
        public const int SkillCount = 18;

        /// <summary>Skills top out at 30.</summary>
        public const int MaxSkillValue = 30;

        /// <summary>First rune object (An). The shelf images are simply the inventory icons of these objects from OBJECTS.GR,
        /// 14x14 visible in a 16x16 image. SPELLS.GR was the wrong lead - it holds the spell icons.</summary>
        public const int FirstRuneObjectId = 232;

        /// <summary>Three places on the rune shelf.</summary>
        public const int ShelfSize = 3;

        /// <summary>An empty place of the shelf: 24, right after Ylem (23) - decimal, not 0x24.</summary>
        public const int NoRune = 0x18;

        public const int MaxActiveSpells = 3;

        protected UWPlayerFile(UWGame game)
        {
            Game = game;
            ActiveSpells = new UWActiveSpellList(this);
        }

        public UWGame Game { get; }

        public byte Key { get; private set; }

        /// <summary>The player record, deciphered.</summary>
        public byte[] Record { get; private set; } = Array.Empty<byte>();

        /// <summary>The saved objects plus one, as stored.</summary>
        public int CountWord { get; private set; }

        public byte[] Workspace { get; private set; } = Array.Empty<byte>();

        /// <summary>What follows the workspace in the file; empty in every save measured.</summary>
        public byte[] Trailing { get; private set; } = Array.Empty<byte>();

        public static int RecordSize(UWGame game) => game == UWGame.Uw1 ? Uw1RecordSize : Uw2RecordSize;

        /// <summary>A new inventory workspace and its count word (UWInventoryWorkspace.WriteInto, UW2 plan
        /// phase 3 step 3); the file ends with it, as the original writes it.</summary>
        public void SetWorkspace(int countWord, byte[] workspace)
        {
            CountWord = countWord;
            Workspace = workspace;
            Trailing = new byte[0];
        }

        /// <summary>A save game's PLAYER.DAT as its game's record; null when it is shorter than the key, the record and the
        /// count word.</summary>
        public static UWPlayerFile? Read(byte[] file, UWGame game)
        {
            return game == UWGame.Uw1 ? (UWPlayerFile?)UWPlayerRecordUw1.Read(file) : UWPlayerRecordUw2.Read(file);
        }

        /// <summary>The key a save is written with: the name's first letter xor 0xAA, worked out anew at every save
        /// (PLAYDATA.C:107, Underworld Exhumed; both games). This gives the bytes DOS writes, although the key travels in the
        /// file and any key deciphers.</summary>
        public void KeyFromName()
        {
            Key = (byte)(Record[0] ^ KeyXor);
        }

        /// <summary>The file's parts into this record; false when it is shorter than the key, the record and the count
        /// word.</summary>
        protected bool TakeBytes(byte[] file)
        {
            int recordSize = RecordSize(Game);

            if (file.Length < 1 + recordSize + 2)
                return false;

            byte[] plain = new byte[file.Length - 1];
            byte[] record = new byte[recordSize];

            Array.Copy(file, 1, plain, 0, plain.Length);
            Array.Copy(plain, record, recordSize);
            Cipher(record, file[0], Game).CopyTo(plain, 0);
            TakePlain(plain);
            Key = file[0];

            return true;
        }

        /// <summary>The parts of a file without the key byte and the cipher (ToPlain), the key from the name; false when it is
        /// shorter than the record and the count word.</summary>
        protected bool TakePlain(byte[] plain)
        {
            int start = RecordSize(Game) + 2;

            if (plain.Length < start)
                return false;

            Record = new byte[start - 2];
            Array.Copy(plain, Record, Record.Length);
            KeyFromName();
            CountWord = UWBinary.ReadU16(plain, start - 2);

            int workspace = Math.Min(plain.Length - start, WorkspaceHeaderSize + (SavedObjectSize * CountWord));

            Workspace = new byte[workspace];
            Array.Copy(plain, start, Workspace, 0, workspace);
            Trailing = new byte[plain.Length - start - workspace];
            Array.Copy(plain, start + workspace, Trailing, 0, Trailing.Length);

            return true;
        }

        /// <summary>The record made from its parts (UW2 plan phase 2 step 6): the key is the name's first letter
        /// xor 0xAA, as the game writes it; nothing trails the workspace.</summary>
        protected void TakeParts(byte[] record, int countWord, byte[] workspace)
        {
            Record = record;
            KeyFromName();
            CountWord = countWord;
            Workspace = workspace;
            Trailing = new byte[0];
        }

        /// <summary>The file again: the key, the record enciphered with it, the count word, the workspace.</summary>
        public byte[] ToBytes()
        {
            byte[] file = new byte[1 + Record.Length + 2 + Workspace.Length + Trailing.Length];

            file[0] = Key;
            Cipher(Record, Key, Game).CopyTo(file, 1);
            file[1 + Record.Length] = (byte)CountWord;
            file[2 + Record.Length] = (byte)(CountWord >> 8);
            Workspace.CopyTo(file, 3 + Record.Length);
            Trailing.CopyTo(file, 3 + Record.Length + Workspace.Length);

            return file;
        }

        /// <summary>The file without its cipher and without the key byte: the record, the count word, the workspace - what the
        /// offsets of the first game's file count from.</summary>
        public byte[] ToPlain()
        {
            byte[] file = ToBytes();
            byte[] plain = new byte[file.Length - 1];

            Array.Copy(file, 1, plain, 0, plain.Length);
            Record.CopyTo(plain, 0);

            return plain;
        }

        /// <summary>The name at the record's start, up to its zero, each byte its Latin-1 letter
        /// (UWPlayerRecordLayout.WriteName).</summary>
        public string Name
        {
            get
            {
                System.Text.StringBuilder name = new System.Text.StringBuilder();

                for (int at = 0; at < NameLength && Record[at] != 0; at++)
                    name.Append((char)Record[at]);

                return name.ToString();
            }
        }

        /// <summary>Whether the key is the name's first letter xor 0xAA, as the game writes it.</summary>
        public bool KeyFitsName => Record.Length > 0 && Key == (byte)(Record[0] ^ KeyXor);

        public int SavedObjectCount => Math.Max(0, CountWord - 1);

        /// <summary>The first object of the inventory: the player object's link field.</summary>
        public int InventoryHead => Workspace.Length >= 8 ? UWBinary.ReadU16(Workspace, 6) >> 6 : 0;

        /// <summary>An inventory slot's object number (0 empty), bits 6-15 as the first game's records.</summary>
        public int Slot(int slot) => Workspace.Length >= SlotsOffset + (2 * (slot + 1)) ? UWBinary.ReadU16(Workspace, SlotsOffset + (2 * slot)) >> 6 : 0;

        // ------------------------------------------------- What both games keep alike

        public int Strength
        {
            get => Record[UWPlayerRecordLayout.Strength];
            internal set => Record[UWPlayerRecordLayout.Strength] = (byte)value;
        }

        public int Dexterity
        {
            get => Record[UWPlayerRecordLayout.Dexterity];
            internal set => Record[UWPlayerRecordLayout.Dexterity] = (byte)value;
        }

        public int Intelligence
        {
            get => Record[UWPlayerRecordLayout.Intelligence];
            internal set => Record[UWPlayerRecordLayout.Intelligence] = (byte)value;
        }

        /// <summary>The character's own attack value, the first of the twenty skills.</summary>
        public int Attack => Skill(0);

        /// <summary>The defence, the second.</summary>
        public int Defense => Skill(1);

        /// <summary>One of the twenty skills: 0 attack, 1 defence, then the named ones.</summary>
        public int Skill(int skill) => Record[UWPlayerRecordLayout.Skills + skill];

        public int Skill(UWSkill skill) => Skill(NamedSkillsFrom + (int)skill);

        internal void WriteSkill(int skill, int value)
        {
            Record[UWPlayerRecordLayout.Skills + skill] = (byte)value;
        }

        public int MaxVitality
        {
            get => Record[UWPlayerRecordLayout.MaxVitality];
            internal set => Record[UWPlayerRecordLayout.MaxVitality] = (byte)value;
        }

        public int MaxMana
        {
            get => Record[UWPlayerRecordLayout.MaxMana];
            internal set => Record[UWPlayerRecordLayout.MaxMana] = (byte)value;
        }

        /// <summary>The character's experience level.</summary>
        public int CharacterLevel
        {
            get => Record[UWPlayerRecordLayout.CharacterLevel];
            internal set => Record[UWPlayerRecordLayout.CharacterLevel] = (byte)value;
        }

        /// <summary>Experience in tenths of a point.</summary>
        public long Experience
        {
            get => UWBinary.Read32OrZero(Record, UWPlayerRecordLayout.Experience);
            internal set => UWBinary.Write32(Record, UWPlayerRecordLayout.Experience, (int)value);
        }

        public int SkillPoints
        {
            get => Record[UWPlayerRecordLayout.SkillPoints];
            internal set => Record[UWPlayerRecordLayout.SkillPoints] = (byte)value;
        }

        /// <summary>All skill points ever earned. This decides whether new experience yields another one - one per full
        /// 3000.</summary>
        public int SkillPointsEarned
        {
            get => Record[UWPlayerRecordLayout.SkillPointsEarned];
            internal set => Record[UWPlayerRecordLayout.SkillPointsEarned] = (byte)value;
        }

        /// <summary>Where the game was saved: the fine positions, the tile in the upper byte.</summary>
        public int PositionX => UWBinary.ReadU16(Record, UWPlayerRecordLayout.PositionX);

        public int PositionY => UWBinary.ReadU16(Record, UWPlayerRecordLayout.PositionY);

        /// <summary>The tile the character stands on - the upper byte of the fine position.</summary>
        public int TileX => PositionX >> 8;

        public int TileY => PositionY >> 8;

        /// <summary>
        /// THE HEIGHT IN EIGHTHS OF A ZPOS STEP: a whole word holding zpos * 8, not zpos. Against the floor height of the tile
        /// from the LEV.ARK of the same save:
        ///
        ///   level 1  tile 55/13  field 640  -> 80   tile floor 10 -> zpos 80
        ///   level 7  tile 38/31  field 768  -> 96   tile floor 12 -> zpos 96
        ///
        /// On level ground the value is divisible by eight; on a slope the floor lies in between, and the three extra bits are
        /// for that - the reference's motion code keeps the player's height in the same unit (motion.playerMotionParams.z_4).
        /// </summary>
        public int ZPosition => UWBinary.ReadU16(Record, UWPlayerRecordLayout.ZPosition);

        /// <summary>THE HEADING IS A FULL CIRCLE IN 16 BITS (the reference's heading_full); an object's heading is the same
        /// value, only coarser (eight directions of 8192 each). Zero is north, counted clockwise. 33143 is 182 degrees, and the
        /// upper byte divided by 32 gives object heading 4 - south.</summary>
        public int Heading => UWBinary.ReadU16(Record, UWPlayerRecordLayout.Heading);

        /// <summary>The 1-based level the game was saved on.</summary>
        public int Level => UWBinary.ReadU16(Record, UWPlayerRecordLayout.Level);

        /// <summary>Where the game is saved: the fine positions, the fine z, the 16-bit facing, the level - and the
        /// same place in the player object at the workspace's start (WritePlayerObjectPosition).</summary>
        public void WritePosition(int positionX, int positionY, int zPosition, int heading, int level)
        {
            UWBinary.Write16(Record, UWPlayerRecordLayout.PositionX, positionX & 0xFFFF);
            UWBinary.Write16(Record, UWPlayerRecordLayout.PositionY, positionY & 0xFFFF);
            UWBinary.Write16(Record, UWPlayerRecordLayout.ZPosition, zPosition & 0xFFFF);
            UWBinary.Write16(Record, UWPlayerRecordLayout.Heading, heading & 0xFFFF);
            UWBinary.Write16(Record, UWPlayerRecordLayout.Level, level);

            WritePlayerObjectPosition(positionX, positionY, zPosition, heading);
        }

        /// <summary>
        /// The player object's own place (ThePlayer, which the original moves with the player and INVSAVE.C writes as
        /// it is): zpos (the fine z / 8), the heading's eighth and the fine spot's eighths in word 2, the tile at 0x16
        /// (x bits 10-15, y 4-9, the low four bits kept). read_player_data takes the place from the record, so the
        /// original plays either way, but its saves keep both alike (measured on a DOS save of the second game: record 30/42
        /// fine 35/241 z 646 facing 32497, object 30/42 fine 1/7 zpos 80 heading 3), and ours do too. Word 2's other bits are
        /// only these.
        /// </summary>
        public void WritePlayerObjectPosition(int positionX, int positionY, int zPosition, int heading)
        {
            if (Workspace.Length < UWPlayerRecordLayout.PlayerObjectTile + 2)
                return;

            UWPlayerRecordLayout.WritePlayerObjectPlace(Workspace, 0, positionX, positionY, zPosition, heading);
        }

        /// <summary>
        /// Left-handed character: bit 0 of the body's byte is clear. UW.EXE takes the weapon from inventory slot 8 minus that bit
        /// (CalculateAttackResults_seg022_230E_6B9, seg022_230E_F16), so a left-hander fights with the left hand.
        /// </summary>
        public bool IsLeftHanded => (Record[BodyByteAt] & 1) == 0;

        /// <summary>Whether the character is female - decides which half of BODIES.GR is used and the armour images.</summary>
        public bool IsFemale => (Record[BodyByteAt] & 2) != 0;

        /// <summary>Body shape 0 to 4. Together with the gender it gives the image in BODIES.GR: body plus five if female (the
        /// reference: uimanager_paperdoll.SetBody).</summary>
        public int Body => (Record[BodyByteAt] >> 2) & 7;

        /// <summary>Character class 0 to 7. The name is in string block 2 from 0x17.</summary>
        public int CharacterClass => (Record[BodyByteAt] >> 5) & 7;

        public bool HasRune(UWRune rune) => HasRune((int)rune);

        /// <summary>Whether every rune of the sequence (UWRunicMagic.GetSequence) is in the bag.</summary>
        public bool HasRunes(int sequence)
        {
            foreach (int rune in UWRuneShelfModel.RunesOf(sequence))
            {
                if (!HasRune(rune))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// A RUNE STONE PUT INTO THE RUNE BAG (ovr119_0, to which the inventory hands a drop on the bag): the rune is the stone's
        /// object id minus FirstRuneObjectId, its bit is set here and the stone is freed by the caller - no message. Anything else
        /// is refused ("You can only put runes in the rune bag."). The original lets one id more through, 0x18 above the first
        /// stone (object 256), whose bit would land in the byte after the rune flags - ours takes the 24 stones only.
        /// </summary>
        public bool TryLearnRuneStone(int objectId)
        {
            int rune = objectId - FirstRuneObjectId;

            if (rune < 0 || rune >= RuneCount)
                return false;

            SetRune(rune);

            return true;
        }

        /// <summary>The rune on a place of the shelf, NoRune for none.</summary>
        public int ShelfRune(int place) => Record[UWPlayerRecordLayout.Shelf + place];

        /// <summary>The runes on the shelf, at most three, and their count: the original puts the next rune at shelf[nrunes]
        /// (mous_in_rune, RUNES.C) and draws all three places whatever the count, so an empty one holds NoRune - zero would be
        /// the rune An.</summary>
        public void WriteShelf(IReadOnlyList<int>? runes)
        {
            int count = runes != null ? Math.Min(runes.Count, ShelfSize) : 0;

            for (int at = 0; at < ShelfSize; at++)
                Record[UWPlayerRecordLayout.Shelf + at] = (byte)(runes != null && at < count ? runes[at] : NoRune);

            WriteShelfCount(count);
        }

        /// <summary>The running spells, at most three.</summary>
        public UWActiveSpellList ActiveSpells { get; }

        /// <summary>A running spell's word (UWActiveSpellEffect.Word).</summary>
        public int ActiveSpellWord(int slot) => UWBinary.ReadU16(Record, UWPlayerRecordLayout.ActiveSpells + (2 * slot));

        internal void WriteActiveSpellWord(int slot, int word)
        {
            UWBinary.Write16(Record, UWPlayerRecordLayout.ActiveSpells + (2 * slot), word);
        }

        /// <summary>Is this rune in the bag? Three bytes read from the top down: a save game of the first game shows FF FF F9, and
        /// in the original exactly Vas and Wis are missing there.</summary>
        public bool HasRune(int rune) => rune >= 0 && rune < RuneCount
            && ((Record[RuneBagOffset + (rune >> 3)] >> (7 - (rune & 7))) & 1) != 0;

        public void SetRune(int rune)
        {
            if (rune >= 0 && rune < RuneCount)
                Record[RuneBagOffset + (rune >> 3)] |= (byte)(1 << (7 - (rune & 7)));
        }

        /// <summary>clear_runes: the bag empty (Armageddon; uw2 combat/SPELLS2.C:786, the first game's the same spell).</summary>
        public void ClearRuneBag()
        {
            for (int at = 0; at < 3; at++)
                Record[RuneBagOffset + at] = 0;
        }

        /// <summary>The most the character carries, in tenths of a stone (MaxWeightOffset).</summary>
        public int MaxWeight => UWBinary.ReadU16(Record, MaxWeightOffset);

        /// <summary>The carried load in tenths of a stone, a running total in the original. What the game shows is what is left of
        /// the limit (WeightLeft), divided by ten: 420 minus 345 gives 75, 7 is shown.</summary>
        public int Weight => UWBinary.ReadU16(Record, UWPlayerRecordLayout.Weight);

        public void WriteWeight(int weight)
        {
            UWBinary.Write16(Record, UWPlayerRecordLayout.Weight, weight & 0xFFFF);
        }

        /// <summary>The weight the character can still carry in tenths of a stone (displayEnc).</summary>
        public int WeightLeft => MaxWeight - Weight;

        public int Hunger
        {
            get => Record[HungerOffset];
            internal set => Record[HungerOffset] = (byte)value;
        }

        public int Fatigue
        {
            get => Record[FatigueOffset];
            internal set => Record[FatigueOffset] = (byte)value;
        }

        /// <summary>Five-minute blocks since the last meal, up to 255 - eating heals an eighth of it, at most eight (see
        /// UWPlayerNeeds.ChangeHunger).</summary>
        public int MealHeal
        {
            get => Record[MealHealOffset];
            internal set => Record[MealHealOffset] = (byte)value;
        }

        /// <summary>Raised with fatigue every five minutes and read nowhere in UW.EXE that we know of; kept counting so the save
        /// matches the original's.</summary>
        public int Counter3C
        {
            get => Record[Counter3COffset];
            internal set => Record[Counter3COffset] = (byte)value;
        }

        /// <summary>The vitality: the workspace's player object's, which the original keeps on loading in both games (INVSAVE.C
        /// getPlayerInvCopy), else the record's. Written into both.</summary>
        public int Vitality
        {
            get => Workspace.Length > WorkspaceHitPointsOffset
                ? Workspace[WorkspaceHitPointsOffset] : Record[UWPlayerRecordLayout.Vitality];

            internal set
            {
                Record[UWPlayerRecordLayout.Vitality] = (byte)value;

                if (Workspace.Length > WorkspaceHitPointsOffset)
                    Workspace[WorkspaceHitPointsOffset] = (byte)value;
            }
        }

        public int Mana
        {
            get => Record[UWPlayerRecordLayout.Mana];
            internal set => Record[UWPlayerRecordLayout.Mana] = (byte)value;
        }

        /// <summary>The swim counter (UWPlayerTerrainRules): 0x60 on entering water, 0 out of it.</summary>
        public int SwimCount => Record[SwimCountAt];

        public void SetSwimCount(int value)
        {
            Record[SwimCountAt] = (byte)(value & 0xFF);
        }

        /// <summary>
        /// WHAT A NEW CHARACTER OF EITHER GAME BEGINS WITH, into a blank record: the name (29 characters and a zero), the
        /// attributes and skills chosen, vitality and mana at their maxima, level 1, one skill point, an empty shelf, the load's
        /// limit, female, body and class in their byte. handBit is that byte's bit 0, which the two creations answer
        /// differently.
        /// </summary>
        protected void TakeCreation(UWNewCharacter character, int maxWeight, bool handBit)
        {
            UWPlayerRecordLayout.WriteName(Record, character.Name, MaxNameLength);
            KeyFromName();
            Strength = character.Strength;
            Dexterity = character.Dexterity;
            Intelligence = character.Intelligence;
            WriteSkill(0, character.Attack);
            WriteSkill(1, character.Defense);

            for (int skill = 0; character.Skills != null && skill < character.Skills.Length && skill < SkillCount; skill++)
                WriteSkill(NamedSkillsFrom + skill, character.Skills[skill]);

            MaxVitality = character.MaxVitality;
            MaxMana = character.MaxMana;
            Vitality = character.MaxVitality;
            Mana = character.MaxMana;
            CharacterLevel = 1;
            SkillPoints = 1;
            WriteShelf(null);
            UWBinary.Write16(Record, MaxWeightOffset, maxWeight);
            Record[BodyByteAt] = (byte)((handBit ? 1 : 0) | (character.IsFemale ? 2 : 0) | ((character.Body & 7) << 2)
                | ((character.CharacterClass & 7) << 5));
        }

        // ------------------------------------------------- What each game keeps in its own place

        /// <summary>The byte of lefty (bit 0), female (bit 1), body (bits 2-4) and class (bits 5-7): the first game's 0x64, the
        /// second's 0x65.</summary>
        protected abstract int BodyByteAt { get; }

        /// <summary>The easy difficulty (0 Standard, 1 Easy, chosen at the character creation). UW.EXE halves melee and missile
        /// damage to the player on it (AttackerAppliesFinalDamage_seg022_8A5, label A28).</summary>
        public abstract bool IsEasy { get; }

        /// <summary>The sound effects' switch, kept in each save, not globally.</summary>
        public abstract bool SoundOn { get; }

        public abstract bool MusicOn { get; }

        /// <summary>The two switches as the original writes them (1 or 0), the detail bits beside them kept.</summary>
        public abstract void WriteSoundAndMusic(bool sound, bool music);

        /// <summary>How many runes lie on the shelf (nrunes).</summary>
        public abstract int ShelfCount { get; }

        protected abstract void WriteShelfCount(int count);

        /// <summary>How many of the active spells' words count.</summary>
        public abstract int ActiveSpellCount { get; internal set; }

        /// <summary>How drunk the character is, 0 to 63.</summary>
        public abstract int Drunk { get; internal set; }

        /// <summary>How long the mushrooms still last, 0 to 3.</summary>
        public abstract int Shrooms { get; internal set; }

        /// <summary>The Lore skill noted at a dungeon level's number; 0 where the game keeps none.</summary>
        public virtual int LoreAt(int level) => 0;

        /// <summary>The Lore skill noted for a level, where the game keeps it.</summary>
        public virtual void NoteLoreAt(int level, int lore)
        {
        }

        /// <summary>The swim counter's place: the first game's 0xB9, the second's swim_count at 0x307.</summary>
        public abstract int SwimCountAt { get; }

        /// <summary>The poison, 0 to 15.</summary>
        public abstract int Poison { get; set; }

        public bool IsPoisoned => Poison != 0;

        /// <summary>The game clock (UWGameClock): what the watch, the conversations, the schedules and the save read.</summary>
        public abstract int GameClock { get; set; }

        /// <summary>player->drawn: the weapon is drawn (pick_fightmode and punt_fightmode set it, play_drawn reads it).</summary>
        public abstract bool IsWeaponDrawn { get; }

        public abstract void WriteWeaponDrawn(bool drawn);

        /// <summary>Armageddon was cast in this game: every level entered afterwards is emptied.</summary>
        public abstract bool IsArmageddon { get; }

        public abstract void SetArmageddon();

        /// <summary>The record enciphered or deciphered with the game's cipher (each its own inverse).</summary>
        public static byte[] Cipher(byte[] data, byte key, UWGame game)
        {
            byte[] output = new byte[data.Length];

            if (game == UWGame.Uw1)
            {
                for (int at = 0; at < data.Length; at++)
                    output[at] = (byte)(data[at] ^ (byte)(key + (3 * ((at % CipherBlock) + 1))));

                return output;
            }

            byte[] table = Table(key);

            for (int block = 0; block < data.Length; block += CipherBlock)
            {
                int length = Math.Min(CipherBlock, data.Length - block);

                if (length < 2)
                {
                    Array.Copy(data, block, output, block, length);

                    continue;
                }

                output[block] = (byte)(data[block] ^ table[0]);

                for (int at = 1; at < length; at++)
                    output[block + at] = (byte)(data[block + at] ^ (byte)(table[at] + output[block + at - 1] + data[block + at - 1]));
            }

            return output;
        }

        /// <summary>The second game's table of 0x50 bytes from the key, in the original's five passes.</summary>
        private static byte[] Table(byte key)
        {
            byte[] table = new byte[CipherBlock];
            byte tableByte = (byte)(key + 0x71);

            for (int at = 0x3C; at < CipherBlock; at++)
            {
                tableByte = (byte)(tableByte + at + 2);
                table[at] = tableByte;
            }

            for (int at = 0; at < CipherBlock; at++)
            {
                tableByte = (byte)(tableByte + 6);
                table[at] = tableByte;
            }

            for (int at = 0; at < 0x10; at++)
            {
                tableByte = (byte)(tableByte + 7);
                table[5 * at] = tableByte;
            }

            for (int at = 0; at < 4; at++)
            {
                tableByte = (byte)(tableByte + 0x29);
                table[12 * at] = tableByte;
            }

            for (int at = 0; at < 11; at++)
            {
                tableByte = (byte)(tableByte + 0x49);
                table[7 * at] = tableByte;
            }

            return table;
        }
    }
}
