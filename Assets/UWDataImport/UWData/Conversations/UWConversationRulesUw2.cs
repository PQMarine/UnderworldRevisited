#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CONVERSATION EFFECTS ON THE PLAYER, from Underworld Exhumed's
    /// uw2 conv/BABLHACK.C: what x_skills' values mean, babl_hack 10's signet ring and babl_hack 7's wand charges.
    /// x_exp goes through the shared experience (UWExperience.Change with the second game's halving) and the advance
    /// by a skill point through UWPlayerSkills.GrantSkillAdvance; the session (UWConversationSessionUw2) calls them.
    /// </summary>
    public sealed class UWConversationRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ConversationRulesUw2).</summary>
        public UWConversationRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>x_skills: a value above this spends a skill point (the trainers' 10001).</summary>
        public const int SkillPointAbove = 10000;

        /// <summary>x_skills: exactly this raises the skill through get_skill without a point.</summary>
        public const int SkillRaiseWithoutPoint = 10000;

        /// <summary>x_skills sets a skill to a value up to this; anything else only reads.</summary>
        public const int MaxSetSkill = 30;

        /// <summary>ITEM_GUARDIAN_SIGNET_RING (uw2 items.h:189).</summary>
        public const int GuardianSignetRing = 0x35;

        /// <summary>babl_hack's modes built here.</summary>
        public const int HackWandCharges = 7;

        public const int HackSignetRing = 10;

        public enum SkillCallEnum
        {
            /// <summary>Above 10000: grant_skill_advance with a skill point; returns 1 or 0.</summary>
            AdvanceByPoint,

            /// <summary>Exactly 10000: get_skill; returns the skill.</summary>
            RaiseWithoutPoint,

            /// <summary>0 to 30: the skill set; returns it.</summary>
            Set,

            /// <summary>Anything else (the data's 9999): returns the skill.</summary>
            Read
        }

        /// <summary>What x_skills does with this value (BABLHACK.C:414-431).</summary>
        public static SkillCallEnum SkillCall(int value)
        {
            if (value > SkillPointAbove)
                return SkillCallEnum.AdvanceByPoint;

            if (value == SkillRaiseWithoutPoint)
                return SkillCallEnum.RaiseWithoutPoint;

            return value >= 0 && value <= MaxSetSkill ? SkillCallEnum.Set : SkillCallEnum.Read;
        }

        /// <summary>babl_hack 10: the Guardian's signet ring on either hand (Inventory[9] and [10]).</summary>
        public static bool WearsSignetRing(UWObject? rightRing, UWObject? leftRing)
        {
            return (rightRing != null && rightRing.ID == GuardianSignetRing) || (leftRing != null && leftRing.ID == GuardianSignetRing);
        }

        // ------------------------------------------------- G5 part 2: the talker

        /// <summary>babl_hack 5: the loner bit for a whoami.</summary>
        public const int HackLoner = 5;

        /// <summary>FIRST_CREATURE (uw2 items.h): transform_creature's item counts from here.</summary>
        public const int FirstCreature = 0x40;

        /// <summary>can_place's range for teleport_critter and transform_creature.</summary>
        public const int PlaceRange = 8;

        /// <summary>A flier is teleported half way up to this zpos.</summary>
        public const int FlierCeiling = 0x80;

        /// <summary>set_mob_seq_n_frame: the frame is the low three bits.</summary>
        public const int FrameMask = 7;

        /// <summary>babl_hack 5 (gronk_whoami(who, 0, ...), set_me_loner): the FIRST active creature with that whoami becomes
        /// a loner (byte 0x0A bit 7) - set_race_attitude and the kin alarm pass it by. False without one.</summary>
        public bool MakeLoner(UWLevel? level, int whoAmI)
        {
            UWNpc? npc = UWTrapRules.FindActiveByWhoAmI(level, whoAmI);

            if (npc == null)
                return false;

            npc.AttitudeLocked = true;

            return true;
        }

        /// <summary>set_sequence(whoami, sequence, frame) (BABLHACK.C:263): the first active creature with that whoami
        /// shows that sequence at that frame (seq * 8 + frame, the frame's three bits). Sequence 7 is the dying one: the
        /// creature's update plays it to its last frame and leaves the corpse (Nelson, conversation 139). False without one.</summary>
        public bool SetSequence(UWLevel? level, int whoAmI, int sequence, int frame)
        {
            UWNpc? npc = UWTrapRules.FindActiveByWhoAmI(level, whoAmI);

            if (npc == null)
                return false;

            int packed = (sequence << 3) | (frame & FrameMask);

            npc.Sequence = packed >> 3;
            npc.Frame = packed & FrameMask;

            return true;
        }

        /// <summary>
        /// teleport_critter(talker, x, y) as do_babl_teleport runs it when the conversation is over (CRITTIME.C:374):
        /// nothing to do on its own tile; else the spot of set_gridx_and_y_based_on_tile_type (UWSleepRules.TryGetAmbushSpot,
        /// none on a solid tile), the floor or for a flier half way up to 0x80, can_place with range 8, then the move.
        /// False when it stays.
        /// </summary>
        public bool TeleportCritter(IUWWorld? world, UWNpc npc, int tileX, int tileY, bool flier)
        {
            if (world == null || npc == null || world.Level == null)
                return false;

            if (npc.RecordTileX == tileX && npc.RecordTileY == tileY)
                return true;

            UWTile? tile = world.Level.GetTile(tileX, tileY);

            if (tile == null || !UWSleepRules.TryGetAmbushSpot(tile.TileType, out int subX, out int subY))
                return false;

            int floor = (tile.FloorHeight >> 4) << 3;
            int z = flier ? (floor + FlierCeiling) >> 1 : floor;

            if (!world.Objects.CanPlace(npc.ID, (tileX << 3) + subX, (tileY << 3) + subY, z, flier, PlaceRange))
                return false;

            return world.Creatures.Teleport(world.Creatures.IndexOf(npc), new UWTilePos(tileX, tileY), subX, subY, z);
        }

        /// <summary>
        /// transform_creature(talker, item, whoami, powerful, terrain) (WORLDEV.C:1775): the creature id from item's six bits
        /// (-1 keeps it), the whoami, the powerful bit and the terrain bits of byte 0x0A (-1 keeps each; the code's last
        /// parameter is called attitude but is written to the terrain field, kept as the original does it). Unless the new
        /// kind flies, a can_place asked with the TILE numbers as fine coordinates and the tile's height unshifted may set
        /// that height as zpos - both as the original passes them. The caller redraws the creature.
        /// </summary>
        public void TransformCreature(UWNpc npc, int item, int whoAmI, int powerful, int terrain,
            UWObjectClassProperties? properties, IUWWorld? world)
        {
            int x = npc.RecordTileX;
            int y = npc.RecordTileY;
            UWTile? tile = world != null && world.Level != null ? world.Level.GetTile(x, y) : null;
            int height = tile != null ? tile.FloorHeight >> 4 : 0;

            if (item != -1)
                npc.ID = (ushort)(FirstCreature + (item & 0x3F));

            if (whoAmI != -1)
                npc.WhoAmI = whoAmI;

            if (powerful != -1)
                npc.IsStrong = (powerful & 1) != 0;

            if (terrain != -1)
                npc.TileState = terrain & 7;

            bool flier = properties != null && properties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter critter) && critter.IsFlier;

            if (!flier && world != null && world.Objects.CanPlace(npc.ID, x, y, height, false, PlaceRange))
                npc.ZPos = height & UWObjectRecordCodec.ZPosMask;
        }

        /// <summary>babl_hack 7: useNSpellCharges(thing, n) on a carried thing - Merzan's recharge passes -5, five charges
        /// more (up to the most a thing holds); returns the charges left as useNSpellCharges does, 0 without a spell.</summary>
        public int ChangeCharges(UWObject? obj, int count)
        {
            return _session.CarriedSpellRulesUw2.UseCharges(obj, count);
        }
    }
}
