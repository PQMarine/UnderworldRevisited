#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A CREATURE OF THE LEVEL: a mobile object, whose 27-byte record holds the creature's whole mind
    /// (Docs/AI/creature-ai.md section 2.1) - the goal, the target, the attitude, the hit points, the swing charge, the
    /// blocked bit, the destination.
    ///
    /// THE BYTES ARE THE ONE STORE, as in the original: every property here reads and writes them, so whoever changes a
    /// creature - the mind, a conversation, a trap, a spell - changes what everyone else reads and what the save writes. A
    /// save written mid-fight carries everything, and a save of the original loads into the same state.
    ///
    /// OFFSETS: RawNpcBytes holds the 19 extra bytes after the 8 common ones, so record offset 0x08 + n is
    /// RawNpcBytes[n]; the offsets and masks are UWNpcRecordCodec's. The common bytes (the id, zpos, facing eighth, fine
    /// position, quality and owner) are UWObject's fields.
    /// </summary>
    public sealed class UWNpc : UWObject, IUWHitPointStore
    {
        /// <summary>The goal values the game logic tells apart: 5 attacks, 10 wants to talk.</summary>
        public const int GoalAttack = 5;

        public const int GoalWantToTalk = 10;

        /// <summary>Attitude 0 is hostile, 3 friendly - and the highest value.</summary>
        public const int AttitudeHostile = 0;

        public const int AttitudeFriendly = 3;

        public const int MaxAttitude = 3;

        /// <summary>Hit points are one byte.</summary>
        public const int MaxHitPoints = 255;

        /// <summary>The nineteen extra bytes of the record, never null: a creature made in code starts with zeros
        /// (InitialiseAsNew gives it the original's start).</summary>
        public byte[] RawNpcBytes { get; private set; } = new byte[UWNpcRecordCodec.ByteCount];

        public UWNpc(ushort itemId)
            : base(itemId)
        {
        }

        /// <summary>The copy has bytes of its own: sharing them would let a bit set on one change the other.</summary>
        protected override UWObject CopyFields()
        {
            UWNpc copy = (UWNpc)base.CopyFields();

            copy.RawNpcBytes = (byte[])RawNpcBytes.Clone();

            return copy;
        }

        /// <summary>Where a new creature's home post and tile start (ovr101_5E writes 0x20 into
        /// both); a caller that places it overwrites the tile, not the home post.</summary>
        public const int NewCreaturePost = 0x20;

        /// <summary>Attitude of a new creature: 2, mellow.</summary>
        public const int NewCreatureAttitude = 2;

        /// <summary>Goal of a new creature: 8.</summary>
        public const int NewCreatureGoal = 8;

        /// <summary>
        /// A CREATURE THAT COMES INTO BEING (ovr101_5E, reached through
        /// stub101_2A by the summoning): tile and home post 0x20/0x20, hit points = the table's
        /// vitality * (0x10 + RNG % 0x18) / 0x20, the fine heading from the object's heading, goal
        /// 8 with no target, attitude 2, update interval 4, pitch 16, animation 0x20, everything
        /// else - backup goal, destination, damage, attacker, speed, path, ally and the other
        /// state bits, whoami - zero. Nineteen zeros alone would mean attitude 0 (hostile), so a summoned
        /// monster would turn on the player. game: whose way of holding the animation the record takes.
        /// </summary>
        public void InitialiseAsNew(int vitality, int roll, IUWCritterVariant game)
        {
            Array.Clear(RawNpcBytes, 0, RawNpcBytes.Length);

            HitPoints = (vitality * (0x10 + roll)) / 0x20;
            FineHeading = (Heading & 7) << 5;
            Goal = NewCreatureGoal;
            GTarg = 0;
            BackupGoal = 0;
            Attitude = NewCreatureAttitude;
            Interval = 4;
            Pitch = 16;
            SetAnimation(game, UWCritterBrain.AnimStanding);
            RecordTileX = NewCreaturePost;
            RecordTileY = NewCreaturePost;
            IsAlly = false;
            FacingResidual = 0;

            Quality = (ushort)((Quality & ~0x3F) | NewCreaturePost);
            Owner = (ushort)((Owner & ~0x3F) | NewCreaturePost);
        }

        /// <summary>The roll InitialiseAsNew takes: RNG % 0x18.</summary>
        public const int NewCreatureHitPointRollRange = 0x18;

        private int Word(int at)
        {
            byte[] raw = RawNpcBytes;

            return raw[at] | (raw[at + 1] << 8);
        }

        private void SetWord(int at, int value)
        {
            byte[] raw = RawNpcBytes;

            raw[at] = (byte)(value & 0xFF);
            raw[at + 1] = (byte)((value >> 8) & 0xFF);
        }

        private void SetBits(int at, int mask, int value)
        {
            byte[] raw = RawNpcBytes;

            raw[at] = (byte)((raw[at] & ~mask) | (value & mask));
        }

        private void SetWordBits(int at, int mask, int value)
        {
            SetWord(at, (Word(at) & ~mask) | (value & mask));
        }

        private bool Bit(int at, int bit)
        {
            return (RawNpcBytes[at] & (1 << bit)) != 0;
        }

        private void SetBit(int at, int bit, bool value)
        {
            SetBits(at, 1 << bit, value ? 1 << bit : 0);
        }

        // ------------------------------------------------- Word 0 and word 2 (common bytes)

        /// <summary>Word 0 bits 0-8: the item id; its low six bits select the creature table row.</summary>
        public int ItemId => ID & 0x1FF;

        public int TableRow => ID & 0x3F;

        /// <summary>Word 0 bit 13 (the port's DoorDirection on a creature): excluded from the
        /// path range budget (seg007_1798_340A, 54283).</summary>
        public bool ExcludedFromPathBudget => DoorDirection;

        /// <summary>Zpos in floor height levels, zpos &gt;&gt; 3.</summary>
        public int FloorLevel => ZPos >> 3;

        /// <summary>Word 2 bits 7-9: the facing eighth 0..7, 0 = +Y, clockwise. The picture's
        /// direction; the full facing adds the residual of byte 0x18.</summary>
        public int FacingEighth
        {
            get { return Heading & 7; }
            set { Heading = (ushort)(value & 7); }
        }

        /// <summary>Word 2 bits 13-15 and 10-12: the fine position inside the tile in eighths.</summary>
        public int FineX
        {
            get { return XPos & 7; }
            set { XPos = (ushort)(value & 7); }
        }

        public int FineY
        {
            get { return YPos & 7; }
            set { YPos = (ushort)(value & 7); }
        }

        /// <summary>The position in eighths of a tile: tile * 8 + fine (the coordinate globals
        /// of NPCInitialProcessing_seg007_2488, 52900-52960).</summary>
        public int EighthsX => (RecordTileX << 3) + FineX;

        public int EighthsY => (RecordTileY << 3) + FineY;

        // ------------------------------------------------- Bytes 4 and 6: the home post

        /// <summary>Byte 4 bits 0-5 ("quality"): the home post x.</summary>
        public int HomeX => Quality & 0x3F;

        /// <summary>Byte 6 bits 0-5 ("owner"): the home post y.</summary>
        public int HomeY => Owner & 0x3F;

        // ------------------------------------------------- Byte 8: hit points

        /// <summary>Byte 8, the creature's one store of hit points: its body's UWHealth keeps them
        /// here (IUWHitPointStore).</summary>
        public int HitPoints
        {
            get { return RawNpcBytes[UWNpcRecordCodec.HitPointsByte]; }
            set
            {
                RawNpcBytes[UWNpcRecordCodec.HitPointsByte] = (byte)(value & 0xFF);
            }
        }

        // ------------------------------------------------- Byte 9: the fine heading

        /// <summary>Byte 9: the moving heading, 256 steps per turn, 0 = +Y, 64 = +X.</summary>
        public int FineHeading
        {
            get { return RawNpcBytes[UWNpcRecordCodec.FineHeadingByte]; }
            set { RawNpcBytes[UWNpcRecordCodec.FineHeadingByte] = (byte)(value & 0xFF); }
        }

        // ------------------------------------------------- Byte 0x0A

        /// <summary>Byte 0x0A bits 0-3: the due slot of the 16-slot clock (53373, 54807).</summary>
        public int DueSlot
        {
            get { return RawNpcBytes[UWNpcRecordCodec.StateByte] & 0xF; }
            set { SetBits(UWNpcRecordCodec.StateByte, 0xF, value); }
        }

        /// <summary>Byte 0x0A bits 4-6: the tile state of the last physics step (the host's).</summary>
        public int TileState
        {
            get { return (RawNpcBytes[UWNpcRecordCodec.StateByte] >> 4) & 7; }
            set { SetBits(UWNpcRecordCodec.StateByte, 0x70, value << 4); }
        }

        /// <summary>Byte 0x0A bit 7: attitude locked - skipped by the kin alarm, theft and the
        /// kind balancing (scripts only).</summary>
        public bool AttitudeLocked
        {
            get { return Bit(UWNpcRecordCodec.StateByte, 7); }

            // SET_LONER: the second game's random castle monster (UWTrapRulesUw2).
            set { SetBit(UWNpcRecordCodec.StateByte, 7, value); }
        }

        // ------------------------------------------------- Word 0x0B: goal, gtarg, frame

        public int Goal
        {
            get { return Word(UWNpcRecordCodec.GoalWord) & UWNpcRecordCodec.GoalMask; }
            set
            {
                SetWordBits(UWNpcRecordCodec.GoalWord, UWNpcRecordCodec.GoalMask, value);
            }
        }

        /// <summary>Word 0x0B bits 4-11: the goal target's object index, 1 = the player.</summary>
        public int GTarg
        {
            get { return (Word(UWNpcRecordCodec.GoalWord) >> UWNpcRecordCodec.GTargShift) & UWNpcRecordCodec.GTargMask; }
            set
            {
                SetWordBits(UWNpcRecordCodec.GoalWord, UWNpcRecordCodec.GTargMask << UWNpcRecordCodec.GTargShift, value << UWNpcRecordCodec.GTargShift);
            }
        }

        /// <summary>Word 0x0B bits 12-15: the animation frame; the goal routines cycle it 0..3
        /// as a phase counter, the attack machine counts it to 4.</summary>
        public int Frame
        {
            get { return (Word(UWNpcRecordCodec.GoalWord) >> 12) & 0xF; }
            set { SetWordBits(UWNpcRecordCodec.GoalWord, 0xF000, value << 12); }
        }

        /// <summary>frame := (frame + 1) &amp; 3, the goal routines' "frame++".</summary>
        public void AdvancePhase()
        {
            Frame = (Frame + 1) & 3;
        }

        // ------------------------------------------------- Word 0x0D

        /// <summary>Word 0x0D bits 0-3: the backup goal, only ever 4 or 0 (SetNewGoalAndGtarg
        /// 54350).</summary>
        public int BackupGoal
        {
            get { return Word(UWNpcRecordCodec.AttitudeWord) & UWNpcRecordCodec.BackupGoalMask; }
            set
            {
                SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.BackupGoalMask, value);
            }
        }

        /// <summary>Word 0x0D bits 4-7: the destination height in floor levels
        /// (SetNPCTargetDestination_seg006_1477_28EA, 46574).</summary>
        public int DestinationHeight
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) >> 4) & 0xF; }
            set { SetWordBits(UWNpcRecordCodec.AttitudeWord, 0xF0, value << 4); }
        }

        /// <summary>Word 0x0D bit 8 (OBJ_TEMP): made during play. The original deletes such creatures as soon as the
        /// player leaves the level, so trap monsters do not survive a level change.</summary>
        public bool IsTemporary
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) & UWNpcRecordCodec.SpawnedBit) != 0; }
            set { SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.SpawnedBit, value ? UWNpcRecordCodec.SpawnedBit : 0); }
        }

        /// <summary>Word 0x0D bit 9: no healing when the player leaves the level (CalmNPCS_ovr104_115
        /// skips it) - breaking Tybal's orb sets it on him. </summary>
        public bool NoLevelExitHealing
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) & UWNpcRecordCodec.NoHealingBit) != 0; }
            set
            {
                SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.NoHealingBit, value ? UWNpcRecordCodec.NoHealingBit : 0);
            }
        }

        /// <summary>Word 0x0D bit 10: a strong individual, combat bonuses (spec 8.3).</summary>
        public bool IsStrong
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) & UWNpcRecordCodec.StrongBit) != 0; }

            // SET_POWERFUL: the second game's transform_talker (G5 part 2).
            set { SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.StrongBit, value ? UWNpcRecordCodec.StrongBit : 0); }
        }

        /// <summary>Word 0x0D bit 12: the creature's belongings have been rolled. The original only rolls them when
        /// someone looks inside - when trading or on death - and remembers that here so it does not happen twice.</summary>
        public bool LootSpawned
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) & UWNpcRecordCodec.LootSpawnedBit) != 0; }
            set { SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.LootSpawnedBit, value ? UWNpcRecordCodec.LootSpawnedBit : 0); }
        }

        /// <summary>Word 0x0D bit 13: talked to (conversation).</summary>
        public bool TalkedTo
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) & UWNpcRecordCodec.TalkedToBit) != 0; }
            set { SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.TalkedToBit, value ? UWNpcRecordCodec.TalkedToBit : 0); }
        }

        /// <summary>Word 0x0D bits 14-15: 0 hostile, 1 upset, 2 mellow, 3 friendly.</summary>
        public int Attitude
        {
            get { return (Word(UWNpcRecordCodec.AttitudeWord) >> UWNpcRecordCodec.AttitudeShift) & UWNpcRecordCodec.AttitudeMask; }
            set
            {
                SetWordBits(UWNpcRecordCodec.AttitudeWord, UWNpcRecordCodec.AttitudeMask << UWNpcRecordCodec.AttitudeShift, value << UWNpcRecordCodec.AttitudeShift);
            }
        }

        // ------------------------------------------------- Word 0x0F: destination and charge

        /// <summary>Word 0x0F bits 0-5 and 6-11: the destination tile.</summary>
        public int DestinationX
        {
            get { return Word(UWNpcRecordCodec.DestinationWord) & 0x3F; }
            set { SetWordBits(UWNpcRecordCodec.DestinationWord, 0x3F, value); }
        }

        public int DestinationY
        {
            get { return (Word(UWNpcRecordCodec.DestinationWord) >> 6) & 0x3F; }
            set { SetWordBits(UWNpcRecordCodec.DestinationWord, 0xFC0, value << 6); }
        }

        /// <summary>Word 0x0F bits 12-15: the swing charge index 0..15 (ChooseMeleeAttackToMake
        /// 49540-49555, cleared at the blow 53070).</summary>
        public int ChargeIndex
        {
            get { return (Word(UWNpcRecordCodec.DestinationWord) >> 12) & 0xF; }
            set { SetWordBits(UWNpcRecordCodec.DestinationWord, 0xF000, value << 12); }
        }

        // ------------------------------------------------- Bytes 0x11, 0x12: damage and attacker

        /// <summary>Byte 0x11: damage taken since the last decision (DamageNPC adds, NPCBehaviours clears).</summary>
        public int DamageTaken
        {
            get { return RawNpcBytes[UWNpcRecordCodec.DamageByte]; }
            set { RawNpcBytes[UWNpcRecordCodec.DamageByte] = (byte)(value & 0xFF); }
        }

        /// <summary>Byte 0x12: the index of the last attacker, 1 the player, 0 none.</summary>
        public int Attacker
        {
            get { return RawNpcBytes[UWNpcRecordCodec.AttackerByte]; }
            set { RawNpcBytes[UWNpcRecordCodec.AttackerByte] = (byte)(value & 0xFF); }
        }

        // ------------------------------------------------- Byte 0x13: speed

        /// <summary>Byte 0x13 bits 0-6: the speed; momentum = speed * 0x2F.</summary>
        public int Speed
        {
            get { return RawNpcBytes[UWNpcRecordCodec.SpeedByte] & 0x7F; }
            set { SetBits(UWNpcRecordCodec.SpeedByte, 0x7F, value); }
        }

        /// <summary>Byte 0x13 bit 7: gravity on (the physics').</summary>
        public bool Gravity
        {
            get { return Bit(UWNpcRecordCodec.SpeedByte, 7); }
            set { SetBit(UWNpcRecordCodec.SpeedByte, 7, value); }
        }

        // ------------------------------------------------- Byte 0x14: interval and pitch

        /// <summary>Byte 0x14 bits 0-2: the update interval in slots.</summary>
        public int Interval
        {
            get { return RawNpcBytes[UWNpcRecordCodec.IntervalByte] & 7; }
            set { SetBits(UWNpcRecordCodec.IntervalByte, 7, value); }
        }

        /// <summary>Byte 0x14 bits 3-7: the pitch, 16 level (fliers).</summary>
        public int Pitch
        {
            get { return (RawNpcBytes[UWNpcRecordCodec.IntervalByte] >> 3) & 0x1F; }
            set { SetBits(UWNpcRecordCodec.IntervalByte, 0xF8, value << 3); }
        }

        // ------------------------------------------------- Byte 0x15: animation

        /// <summary>
        /// Byte 0x15 bits 0-5 as the game keeps them (OBJ_SEQ): the first game's animation slot, the second game's
        /// sequence number. The brain's slot is Animation, through the game's variant.
        /// </summary>
        public int Sequence
        {
            get { return RawNpcBytes[UWNpcRecordCodec.AnimationByte] & UWNpcRecordCodec.AnimationMask; }
            set { SetBits(UWNpcRecordCodec.AnimationByte, UWNpcRecordCodec.AnimationMask, value); }
        }

        /// <summary>The animation slot the brain works with (0 combat idle, 1-3 swings, 5 missile, 7 backing off, 0x0C
        /// dying, 0x0D spell, 0x20 standing, 0x2C walking), as this game's record holds it.</summary>
        public int Animation(IUWCritterVariant game)
        {
            return game.SlotOfRecord(Sequence, SpellSlot);
        }

        /// <summary>The brain's animation slot into the record, as this game holds it.</summary>
        public void SetAnimation(IUWCritterVariant game, int slot)
        {
            Sequence = game.RecordOfSlot(slot);
        }

        /// <summary>Byte 0x15 bit 6: standing, no motion needed.</summary>
        public bool IsStanding
        {
            get { return Bit(UWNpcRecordCodec.AnimationByte, 6); }
            set { SetBit(UWNpcRecordCodec.AnimationByte, 6, value); }
        }

        /// <summary>Byte 0x15 bit 7: has a path (its slot in word 0x16 bits 0-3). The host's
        /// path search keeps no slots; the bit still marks "following a path".</summary>
        public bool HasPath
        {
            get { return Bit(UWNpcRecordCodec.AnimationByte, 7); }
            set { SetBit(UWNpcRecordCodec.AnimationByte, 7, value); }
        }

        // ------------------------------------------------- Word 0x16: path slot and current tile

        public int PathSlot
        {
            get { return Word(UWNpcRecordCodec.HomeWord) & 0xF; }
            set { SetWordBits(UWNpcRecordCodec.HomeWord, 0xF, value); }
        }

        /// <summary>Word 0x16 bits 10-15: the current tile x (the asm's "XHome"; written by the
        /// physics on every relink, 100871) - in every file of the original the tile in whose list the creature
        /// hangs. The home post is in quality and owner.</summary>
        public int RecordTileX
        {
            get { return (Word(UWNpcRecordCodec.HomeWord) >> UWNpcRecordCodec.HomeXShift) & UWNpcRecordCodec.HomeMask; }
            set
            {
                SetWordBits(UWNpcRecordCodec.HomeWord, UWNpcRecordCodec.HomeMask << UWNpcRecordCodec.HomeXShift, value << UWNpcRecordCodec.HomeXShift);
            }
        }

        /// <summary>Word 0x16 bits 4-9: the current tile y.</summary>
        public int RecordTileY
        {
            get { return (Word(UWNpcRecordCodec.HomeWord) >> UWNpcRecordCodec.HomeYShift) & UWNpcRecordCodec.HomeMask; }
            set
            {
                SetWordBits(UWNpcRecordCodec.HomeWord, UWNpcRecordCodec.HomeMask << UWNpcRecordCodec.HomeYShift, value << UWNpcRecordCodec.HomeYShift);
            }
        }

        // ------------------------------------------------- Byte 0x18: facing residual and path bits

        /// <summary>Byte 0x18 bits 0-4: the fine part of the facing.</summary>
        public int FacingResidual
        {
            get { return RawNpcBytes[UWNpcRecordCodec.FacingByte] & UWNpcRecordCodec.FacingResidualMask; }
            set
            {
                SetBits(UWNpcRecordCodec.FacingByte, UWNpcRecordCodec.FacingResidualMask, value);
            }
        }

        /// <summary>The full facing eighth * 32 + residual, 0..255 (seg007_1798_1FDC, 52016-52040).</summary>
        public int FullFacing => (FacingEighth << 5) + FacingResidual;

        /// <summary>Writes a full facing into word 2 bits 7-9 and byte 0x18 bits 0-4.</summary>
        public void SetFullFacing(int full)
        {
            FacingEighth = (full >> 5) & 7;
            FacingResidual = full & 0x1F;
        }

        /// <summary>A goal routine setting the facing: eighth written, residual cleared.</summary>
        public void SetFacing(int eighth)
        {
            FacingEighth = eighth & 7;
            FacingResidual = 0;
        }

        /// <summary>Byte 0x18 bit 5: a new destination this update (SetNPCTargetDestination sets,
        /// NPCBehaviours clears).</summary>
        public bool NewDestination
        {
            get { return Bit(UWNpcRecordCodec.FacingByte, 5); }
            set { SetBit(UWNpcRecordCodec.FacingByte, 5, value); }
        }

        /// <summary>Byte 0x18 bit 6: blocked (NPC_Goto 46937, 47000-47020).</summary>
        public bool Blocked
        {
            get { return Bit(UWNpcRecordCodec.FacingByte, 6); }
            set { SetBit(UWNpcRecordCodec.FacingByte, 6, value); }
        }

        /// <summary>Byte 0x18 bit 7: the straight tile line to the destination is known clear
        /// (NPC_Goto 47040).</summary>
        public bool StraightLineKnown
        {
            get { return Bit(UWNpcRecordCodec.FacingByte, 7); }
            set { SetBit(UWNpcRecordCodec.FacingByte, 7, value); }
        }

        // ------------------------------------------------- Byte 0x19: perception and temper

        /// <summary>Bit 0: target confirmed, in view or known.</summary>
        public bool TargetConfirmed
        {
            get { return Bit(UWNpcRecordCodec.FlagsByte, 0); }
            set { SetBit(UWNpcRecordCodec.FlagsByte, 0, value); }
        }

        /// <summary>Bit 1: heard something, searching.</summary>
        public bool HeardSomething
        {
            get { return Bit(UWNpcRecordCodec.FlagsByte, 1); }
            set { SetBit(UWNpcRecordCodec.FlagsByte, 1, value); }
        }

        /// <summary>Bits 2-3: the spell slot to cast at animation 0x0D frame 4 (1 = table byte
        /// 0x2A, 2 = 0x2B, 3 = 0x2C), 0 none.</summary>
        public int SpellSlot
        {
            get { return (RawNpcBytes[UWNpcRecordCodec.FlagsByte] >> 2) & 3; }
            set { SetBits(UWNpcRecordCodec.FlagsByte, 0x0C, value << 2); }
        }

        /// <summary>Bit 4: has made a stand - the next hit gives goal 9 without a morale check.</summary>
        public bool MadeStand
        {
            get { return Bit(UWNpcRecordCodec.FlagsByte, 4); }
            set { SetBit(UWNpcRecordCodec.FlagsByte, 4, value); }
        }

        /// <summary>Bit 5: pursues without morale check and without leash (the far-hit reaction).</summary>
        public bool Relentless
        {
            get { return Bit(UWNpcRecordCodec.FlagsByte, 5); }
            set { SetBit(UWNpcRecordCodec.FlagsByte, 5, value); }
        }

        /// <summary>Bit 6: ally of the player.</summary>
        public bool IsAlly
        {
            get { return Bit(UWNpcRecordCodec.FlagsByte, 6); }
            set
            {
                SetBit(UWNpcRecordCodec.FlagsByte, 6, value);
            }
        }

        /// <summary>Bit 7: fed (OBJ_FED; the conversation imports npc_hunger 0x10 when set, 0xC0
        /// when clear - CONVVARS.C update_converse_data). No reader in the AI. Written by the
        /// time pass (cleared, CRITTIME.C up_crit) and the five-minute block (a coin,
        /// yearly_checkup).</summary>
        public bool Fed
        {
            get { return Bit(UWNpcRecordCodec.FlagsByte, 7); }
            set { SetBit(UWNpcRecordCodec.FlagsByte, 7, value); }
        }

        // ------------------------------------------------- Byte 0x1A

        /// <summary>Byte 0x1A: the conversation slot; nonzero lets SpecialDeathCases veto a death.</summary>
        public int WhoAmI
        {
            get { return RawNpcBytes[UWNpcRecordCodec.WhoAmIByte]; }
            set { RawNpcBytes[UWNpcRecordCodec.WhoAmIByte] = (byte)(value & 0xFF); }
        }

        // ------------------------------------------------- Goal writers of the original

        /// <summary>SetNewGoalAndGtarg_seg007_348E (54350-54393): if the CURRENT goal is 4, copy
        /// 4 into the backup nibble; then write goal and gtarg. Nothing else is ever saved.</summary>
        public void SetNewGoal(int goal, int gTarg)
        {
            if (Goal == 4)
                BackupGoal = 4;

            Goal = goal;
            GTarg = gTarg;
        }

        /// <summary>ResetGoalAndGtarg_seg007_1798_34FD (54399-54446): a nonzero backup nibble
        /// becomes the goal with gtarg 1 and is cleared; else goal 2, gtarg 0.</summary>
        public void ResetGoal()
        {
            int backup = BackupGoal;

            if (backup != 0)
            {
                Goal = backup;
                GTarg = 1;
                BackupGoal = 0;
            }
            else
            {
                Goal = 2;
                GTarg = 0;
            }
        }

        /// <summary>SetNPCTargetDestination_seg006_1477_28EA (46574-46646): the destination tile
        /// and height; when any of the three changed, the new-destination bit is set and the
        /// blocked bit cleared.</summary>
        public void SetDestination(int tileX, int tileY, int height)
        {
            if (DestinationX == (tileX & 0x3F) && DestinationY == (tileY & 0x3F)
                && DestinationHeight == (height & 0xF))
                return;

            DestinationX = tileX;
            DestinationY = tileY;
            DestinationHeight = height;
            NewDestination = true;
            Blocked = false;
        }
    }
}
