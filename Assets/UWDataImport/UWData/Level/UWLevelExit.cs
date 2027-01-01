#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// What the time pass needs from whoever holds the level's creatures. On a level change the
    /// level is torn down afterwards and only the data counts (LeaveLevel); after a night the
    /// creatures stay in the scene, and their bodies follow what the pass wrote (UWSleepRules.Night).
    /// </summary>
    public interface IUWCreatureTimeHost
    {
        /// <summary>A temporary creature leaves the level for good: out of its tile list, its
        /// slot back, its picture gone at once.</summary>
        void RemoveCreature(UWNpc npc);

        /// <summary>The pass rewrote this creature's record (tile, fine position, height, facing,
        /// hit points): the body and its health follow it.</summary>
        void CreatureChanged(UWNpc npc);
    }

    /// <summary>
    /// TIME PASSES FOR A LEVEL'S CREATURES (update_all_critters_whilst_player_snoozes with up_crit,
    /// UnderworldExhumed CRITTIME.C). The original runs it when the player LEAVES a level
    /// (do_level_hacks, GAMEWRAP.C, mode 1) and after every UNDISTURBED NIGHT (player_sleep,
    /// SKILLS.C, right before DoWanderingMonsters(0)); ours does the same.
    ///
    /// It is why a dorg that was pushed away stays
    /// where it is, and is only back in its place after a LEVEL CHANGE.
    ///
    /// For every creature of the level, in up_crit's order:
    ///
    ///   1. A temporary creature (word 0x0D bit 8: summoned, from a trap) is removed.
    ///   2. The fed and ally bits and byte 0x19 bits 0, 1, 4 and 5 (target confirmed, heard
    ///      something, made a stand, relentless) are cleared.
    ///   3. It faces a random eighth - every creature, the one waiting to talk (goal 10) too.
    ///   4. Below its kind's average hit points it heals HALF WAY to the average, never above.
    ///   5. Unless a loner, it counts towards its race's mood: hostile -1, friendly +1.
    ///   6. Away from its home post (quality and owner) it is set down there if it fits.
    ///
    /// Afterwards every creature that is not a loner shifts its attitude by its race's net count,
    /// clamped to 0..3. So whoever antagonises the goblins has to deal with all goblins.
    ///
    /// THE PASS WRITES THE CREATURE RECORD (UWNpc), the bytes the creature's mind reads
    /// and the save writes, so on a level re-entered without saving the mood, the ally
    /// reset and the moved tile take effect at once.
    ///
    /// NOT HERE: up_mob, what the pass does to a mobile object that is not a creature (a missile
    /// or a throw in flight is deleted or dropped). Ours keeps flying things outside the tile lists.
    ///
    /// SCD.ARK, which the reference reads for schedules, DOES NOT EXIST in uw1 at all; scheduled
    /// events are an innovation of uw2.
    /// </summary>
    public sealed class UWLevelExit
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.LevelExit).</summary>
        public UWLevelExit(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The race of a creature is byte 0x09 of the creature table (GenericNameIndex),
        /// the same field the kin alarm uses. Being a byte, it allows at most 256.</summary>
        private const int RaceCount = 256;

        private const int MaxAttitude = UWNpc.MaxAttitude;

        private const int HostileAttitude = UWNpc.AttitudeHostile;

        private const int FriendlyAttitude = UWNpc.AttitudeFriendly;

        /// <summary>The facing eighths a creature may be turned to (rand() % 8).</summary>
        private const int FacingEighths = 8;

        /// <summary>
        /// Cleans up the level the player is leaving, in its data: the level is torn down
        /// afterwards, so nothing has to follow in the scene.
        /// </summary>
        public void LeaveLevel(UWWorldPlacement placement, IUWGameProfile game)
        {
            int removed;
            int sentHome = PassTime(placement, new DataOnlyHost(placement.Edit), out removed, game);

            if (sentHome > 0 || removed > 0)
                UWLog.Info(string.Format("Level left: {0} creatures sent home, {1} removed.", sentHome, removed));
        }

        /// <summary>
        /// The pass over every creature of the level - see the class comment. Returns how many
        /// were sent home; removed how many temporary creatures went. placement: the level's, whose can_place decides who
        /// fits at home.
        /// </summary>
        public int PassTime(UWWorldPlacement placement, IUWCreatureTimeHost host, out int removed, IUWGameProfile game)
        {
            removed = 0;

            if (placement == null || placement.Level == null)
                return 0;

            UWTileQueries queries = placement.Queries;

            List<UWNpc> npcs = CollectNpcs(queries);
            List<UWNpc> kept = new List<UWNpc>();

            int[] mood = new int[RaceCount];
            int sentHome = 0;

            foreach (UWNpc npc in npcs)
            {
                if (npc.IsTemporary)
                {
                    host.RemoveCreature(npc);
                    removed++;
                    continue;
                }

                kept.Add(npc);

                ClearTransientBits(npc);

                // The second game leaves a creature that comes to talk facing as it was (up_crit, uw2 CRITTIME.C:157;
                // UWCritterFacts.TimePassKeepsTalkerFacing).
                if (!game.Facts.Critter.TimePassKeepsTalkerFacing || npc.Goal != UWNpc.GoalWantToTalk)
                    npc.FacingEighth = _session.Random.Next(FacingEighths);

                Heal(queries, npc);
                CountMood(queries, npc, mood);

                if (SendHome(placement, npc))
                    sentHome++;

                host.CreatureChanged(npc);
            }

            SpreadMood(queries, kept, mood);

            return sentHome;
        }

        /// <summary>The ally bit survives the checkup when the roll of four comes up this.</summary>
        private const int AllyKeptRoll = 1;

        /// <summary>
        /// THE FIVE-MINUTE CHECKUP (yearly_checkup, UnderworldExhumed CRITTIME.C, called from
        /// duration_check every 24th player tick, PLAYTIME.C): for every creature of the level the
        /// fed bit becomes a coin (rand() % 2), and the ally bit is cleared unless rand() % 4 is 1 -
        /// an ally (the Ally spell, a conversation) usually stops being one within a block or two
        /// and acts by its attitude again. Written into the record, which the mind reads at once.
        /// </summary>
        public void YearlyCheckup(UWTileQueries queries)
        {
            if (queries == null || queries.Level == null)
                return;

            foreach (UWNpc npc in CollectNpcs(queries))
            {
                npc.Fed = _session.Random.Next(2) == 1;

                if (_session.Random.Next(4) != AllyKeptRoll)
                    npc.IsAlly = false;
            }
        }

        /// <summary>up_crit's first writes: fed, ally and byte 0x19 bits 4, 5, 0 and 1.</summary>
        public static void ClearTransientBits(UWNpc npc)
        {
            npc.Fed = false;
            npc.IsAlly = false;
            npc.MadeStand = false;
            npc.Relentless = false;
            npc.TargetConfirmed = false;
            npc.HeardSomething = false;
        }

        /// <summary>
        /// up_crit's healing: below the kind's average (avghit, table byte 0x04 - our Vitality)
        /// the hit points go half way to it, (hp + avghit) / 2, never above it. A scratched creature
        /// is never lifted above its kind's average (avghit 30, hp 28: 29).
        /// </summary>
        public static int HealedHitPoints(int hitPoints, int average)
        {
            return hitPoints < average ? (hitPoints + average) / 2 : hitPoints;
        }

        /// <summary>The mood shift up_crit counts for one creature: -1 hostile, +1 friendly, 0
        /// otherwise.</summary>
        public static int MoodOf(int attitude)
        {
            if (attitude == HostileAttitude)
                return -1;

            return attitude == FriendlyAttitude ? 1 : 0;
        }

        /// <summary>The attitude after the race's net count, clamped to 0..3.</summary>
        public static int ShiftedAttitude(int attitude, int raceCount)
        {
            return System.Math.Max(0, System.Math.Min(MaxAttitude, attitude + raceCount));
        }

        /// <summary>All creatures of the level, as a separate list - the tile lists change
        /// during the pass.</summary>
        private static List<UWNpc> CollectNpcs(UWTileQueries queries)
        {
            List<UWNpc> found = new List<UWNpc>();

            if (queries.Level == null)
                return found;

            foreach (UWTile tile in queries.Level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    UWNpc? npc = obj as UWNpc;

                    if (npc != null)
                        found.Add(npc);
                }
            }

            return found;
        }

        private static void Heal(UWTileQueries queries, UWNpc npc)
        {
            if (npc.NoLevelExitHealing)
                return;

            UWObjectClassProperties.Critter stats;

            if (!TryGetStats(queries, npc, out stats))
                return;

            npc.HitPoints = HealedHitPoints(npc.HitPoints, stats.Vitality);
        }

        private static void CountMood(UWTileQueries queries, UWNpc npc, int[] mood)
        {
            if (npc.AttitudeLocked)
                return;

            int race;

            if (TryGetRace(queries, npc, out race))
                mood[race] += MoodOf(npc.Attitude);
        }

        private static void SpreadMood(UWTileQueries queries, List<UWNpc> npcs, int[] mood)
        {
            foreach (UWNpc npc in npcs)
            {
                int race;

                if (npc.AttitudeLocked || !TryGetRace(queries, npc, out race) || mood[race] == 0)
                    continue;

                npc.Attitude = ShiftedAttitude(npc.Attitude, mood[race]);
            }
        }

        /// <summary>
        /// Moves a creature to its home post (quality and owner), up_crit's last part.
        ///
        /// WHERE IN THE TILE follows the original (the same spot routine as the
        /// sleep ambush, UWSleepRules.TryGetAmbushSpot): 4/4 on an open tile, a corner of the open
        /// half on a diagonal, and IF IT DOES NOT FIT there the creature stays where it is. A flier
        /// is set halfway between the floor and the top of the level ((floor * 8 + 0x80) / 2 in
        /// zpos), everyone else onto the floor.
        /// THE FIT is the original's can_place (COLLIDE.C; UWWorldPlacement.CreatureFitsAt) with the creature's own slot, its
        /// kind's flier bit and range 8: walls and the closed half of a diagonal, a floor too high, the ceiling, solid
        /// things, the creatures of this tile and the next ones, and the player, whose object lies in the tile lists like
        /// any other - a creature whose home is the sleeper's tile stays beside him (UW2 Talorus, a vorz at home on 56/21).
        /// The current tile is the record's word 0x16, which the original compares with the post.
        /// </summary>
        private static bool SendHome(UWWorldPlacement placement, UWNpc npc)
        {
            UWTileQueries queries = placement.Queries;
            int homeX = npc.HomeX;
            int homeY = npc.HomeY;

            if (npc.RecordTileX == homeX && npc.RecordTileY == homeY)
                return false;

            UWTile? home = queries.GetTile(homeX, homeY);

            if (home == null)
                return false;

            if (!UWSleepRules.TryGetAmbushSpot(home.TileType, out int subX, out int subY))
                return false;

            int floorZ = System.Math.Max(0, System.Math.Min(127,
                UWUnits.RoundToInt(home.FloorHeight / UWWorldScale.ZPosStep)));

            UWObjectClassProperties.Critter stats;

            bool flier = TryGetStats(queries, npc, out stats) && stats.IsFlier;

            if (flier)
                floorZ = (floorZ + FlierHeightTop) / 2;

            if (!placement.CreatureFitsAt(npc, (homeX << 3) + subX, (homeY << 3) + subY, floorZ, flier, HomeRange))
                return false;

            placement.Edit.Move(npc, homeX, homeY);

            // The word at 0x16 is the current tile and must match the tile list, otherwise
            // the creature appears twice in the original (see UWWorldCapture.CaptureCritter).
            npc.RecordTileX = homeX;
            npc.RecordTileY = homeY;
            npc.FineX = subX;
            npc.FineY = subY;
            npc.ZPos = floorZ & UWObjectRecordCodec.ZPosMask;

            return true;
        }

        /// <summary>can_place's range for the way home: how far the floor may lie from the height, in zpos steps.</summary>
        private const int HomeRange = 8;

        /// <summary>The zpos a flier's height is averaged with - the top of the level.</summary>
        private const int FlierHeightTop = 0x80;

        private static bool TryGetStats(UWTileQueries queries, UWNpc npc,
            out UWObjectClassProperties.Critter stats)
        {
            stats = default;

            return queries.Data != null
                && queries.Data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out stats);
        }

        private static bool TryGetRace(UWTileQueries queries, UWNpc npc, out int race)
        {
            UWObjectClassProperties.Critter stats;

            race = 0;

            if (!TryGetStats(queries, npc, out stats))
                return false;

            race = stats.GenericNameIndex;

            return race >= 0 && race < RaceCount;
        }

        /// <summary>The level change's host: the level is torn down afterwards, so a removed
        /// creature only leaves the data (its slot comes back) and nothing has to follow.</summary>
        private sealed class DataOnlyHost : IUWCreatureTimeHost
        {
            private readonly UWWorldEdit _edit;

            public DataOnlyHost(UWWorldEdit edit)
            {
                _edit = edit;
            }

            public void RemoveCreature(UWNpc npc)
            {
                _edit.RemoveCreature(npc);
            }

            public void CreatureChanged(UWNpc npc)
            {
            }
        }
    }
}
