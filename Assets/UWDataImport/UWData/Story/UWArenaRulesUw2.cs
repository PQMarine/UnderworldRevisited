#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PITS OF CARNAGE, from Underworld Exhumed's uw2 conv/BABLHACK.C (babl_hack
    /// modes 0, 1 and 2, set_me_inarena, place_pitfighter), event/WORLDEV.C (in_arena, arena_player_runs, do_teleport's
    /// test) and critter/CRITTIME.C (arena_opponent_runs). The player's side of a fight is in his record:
    /// UWPlayerRecordUw2.IsInPits, the five pit fighters' mobile indexes, the pit record (quest byte 1) and Jospur's debt
    /// (quest byte 5); remove_opponent is UWPlayerRecordUw2.RemovePitOpponent, the deaths' part is UWSpecialDeathsUw2's
    /// and UWDeathRulesUw2's.
    ///
    /// TWO RUNTIME FLAGS, not saved, as the original keeps them in memory: the arrival (npp_func = set_me_inarena: the
    /// player is in the pits after his next new_player_pos, the conversation's teleport into the arena) and
    /// running_away (babl_hack 1 reads and clears it).
    ///
    /// NOT BUILT: hack 31 (maybe_cheat_arena_fire, the rescue from the lava): the original looks the fighter's fine
    /// position up as a tile (Map_GetAddr past 63 gives a null tile, FARNULLTRAP reads the interrupt table), so what it
    /// does is not the arena's rule but the machine's memory; Exhumed leaves open whether it can ever work.
    /// </summary>
    public sealed class UWArenaRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ArenaRulesUw2).</summary>
        public UWArenaRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The arena's centre.</summary>
        public const int Centre = 0x1F;

        /// <summary>babl_hack's modes built here.</summary>
        public const int HackChallenge = 0;

        public const int HackRunningAway = 1;

        public const int HackSetUpFight = 2;

        /// <summary>place_pitfighter's creature: whoami 0x66, a temporary loner attacking the player.</summary>
        public const int PitFighterWhoAmI = 0x66;

        public const int StrongPower = 0x63;

        public const int HumanFirst = 0x75;

        public const int Human78 = 0x78;

        public const int Human7B = 0x7B;

        public const int GreatTroll = 0x5C;

        /// <summary>can_place's range for a pit fighter.</summary>
        public const int PlaceRange = 3;

        public const int PlaceFine = 3;

        /// <summary>Jospur's debt by the fighters placed (2, 3, 4, 5; else 0).</summary>
        public static int DebtFor(int placed)
        {
            switch (placed)
            {
                case 2: return 8;
                case 3: return 12;
                case 4: return 20;
                case 5: return 40;
                default: return 0;
            }
        }

        /// <summary>npp_func = set_me_inarena: the next arrival puts the player in the pits. The session's
        /// (UWSessionQuirks.ArenaOnArrival).</summary>
        public bool InArenaOnArrival
        {
            get => _session.Quirks.ArenaOnArrival;
            set => _session.Quirks.ArenaOnArrival = value;
        }

        /// <summary>running_away: set when the player ran from a fight, read and cleared by babl_hack 1. The session's.</summary>
        public bool RunningAway
        {
            get => _session.Quirks.RunningAway;
            set => _session.Quirks.RunningAway = value;
        }

        /// <summary>babl_hack 1: 1 once after running away.</summary>
        public int TakeRunningAway()
        {
            if (!RunningAway)
                return 0;

            RunningAway = false;

            return 1;
        }

        /// <summary>set_me_inarena, run at the arrival: in the pits.</summary>
        public bool Arrive(UWPlayerRecordUw2 file)
        {
            if (!InArenaOnArrival)
                return false;

            InArenaOnArrival = false;
            file.Record[UWPlayerRecordUw2.PitsByteOffset] |= UWPlayerRecordUw2.PitsBit;

            return true;
        }

        /// <summary>babl_hack 0: the talker challenges the player - pit fighter 0, in the arena after the next arrival.</summary>
        public void Challenge(UWPlayerRecordUw2? file, int talkerIndex)
        {
            if (file == null)
                return;

            InArenaOnArrival = true;
            SetFighter(file, 0, talkerIndex);
        }

        /// <summary>
        /// babl_hack 2(power, side, count): the fighters from the centre towards corner side (0 +x +y, 1 -x +y, 2 -x -y,
        /// 3 +x -y); with 5 the first, always strong, 6 x and 4 y off the centre (its index lands in the byte after the
        /// list, pit_fighters[5], as the original writes it), the rest in a triangle at offsets 4 to 6. A fighter that
        /// cannot be placed uses its place all the same (its index 0). Jospur's debt by the count placed; the player in the
        /// arena after the next arrival. Returns how many were placed. place makes one (place_pitfighter) and returns
        /// its mobile index, 0 when it could not.
        /// </summary>
        public int SetUpFight(UWPlayerRecordUw2? file, int power, int side, int count, Func<int, int, int, int> place)
        {
            if (file == null)
                return 0;

            int dx = side == 1 || side == 2 ? -1 : 1;
            int dy = side > 1 ? -1 : 1;
            int placed = 0;
            int n = count;

            if (n == 5)
            {
                int index = place(StrongPower, (dx * 6) + Centre, (dy * 4) + Centre);

                if (index > 0)
                    placed++;

                SetFighter(file, n, index);
                n--;
            }

            bool done = n <= 0;

            for (int row = 0; row < 3 && !done; row++)
            {
                for (int at = 0; at <= row; at++)
                {
                    int depth = row - at;
                    int index = place(power, (dx * (at + 4)) + Centre, (dy * (depth + 4)) + Centre);

                    if (index > 0)
                        placed++;

                    n--;
                    SetFighter(file, n, index);

                    if (n == 0)
                    {
                        done = true;

                        break;
                    }
                }
            }

            file.SetQuest(JospurDebtQuest, DebtFor(placed));
            InArenaOnArrival = true;

            return placed;
        }

        /// <summary>QB_JOSPUR_DEBT and QB_PIT_RECORD as quests (128 + n).</summary>
        public const int JospurDebtQuest = 0x80 + 5;

        public const int PitRecordQuest = 0x80 + 1;

        /// <summary>XC_PIT_KILLS.</summary>
        public const int PitKillsClock = 14;

        /// <summary>pit_fighters[n] (n up to 5: the sixth is the byte after the list, as the original writes it).</summary>
        private void SetFighter(UWPlayerRecordUw2 file, int at, int index)
        {
            if (at >= 0 && at <= UWPlayerRecordUw2.PitFighterCount)
                file.Record[UWPlayerRecordUw2.PitFightersOffset + at] = (byte)index;
        }

        /// <summary>place_pitfighter's kind and strength from its rolls (rand() each): one in 16 a human 0x75 to 0x77, else
        /// 0x78 or 0x79; with chance power in 3 strong, and then two in five a human 0x7B or a great troll instead, not
        /// strong.</summary>
        public static int RollFighter(int power, Func<int> rand, out bool strong)
        {
            int item = rand() % 16 != 0 ? (rand() % 2) + Human78 : (rand() % 3) + HumanFirst;

            strong = false;

            if (rand() % 3 < power)
            {
                strong = true;

                int roll = rand() % 5;

                if (roll < 2)
                {
                    item = roll != 0 ? Human7B : GreatTroll;
                    strong = false;
                }
            }

            return item;
        }

        /// <summary>place_pitfighter's record once made: home and fine spot here, whoami 0x66, strong as rolled,
        /// temporary, hostile, goal 5 on the player, a loner.</summary>
        public void MakePitFighter(UWNpc npc, int x, int y, bool strong)
        {
            npc.Quality = (ushort)((npc.Quality & ~0x3F) | (x & 0x3F));
            npc.Owner = (ushort)((npc.Owner & ~0x3F) | (y & 0x3F));
            npc.WhoAmI = PitFighterWhoAmI;
            npc.IsStrong = strong;
            npc.IsTemporary = true;
            npc.Attitude = 0;
            npc.Goal = 5;
            npc.GTarg = 1;
            npc.AttitudeLocked = true;
        }

        /// <summary>
        /// place_pitfighter(power, x, y) in the world: the kind rolled, can_place at 3/3 of the tile on its floor (as a
        /// flier, range 3), then CreateObj and creature_obj_init (UWObjectFactory, InitialiseAsNew, as the summons do),
        /// MakePitFighter and the drop. Returns its mobile index, 0 when it could not be placed.
        /// </summary>
        public int PlacePitFighter(IUWWorld? world, int power, int x, int y)
        {
            UWLevel? level = world != null ? world.Level : null;
            UWTile? tile = level != null ? level.GetTile(x, y) : null;

            if (tile == null || world?.Data == null)
                return 0;

            int item = RollFighter(power, () => _session.Random.Next(UWOriginalRandom.Range), out bool strong);
            int z = (tile.FloorHeight >> 4) << 3;

            if (!world.Objects.CanPlace(item, (x << 3) + PlaceFine, (y << 3) + PlaceFine, z, true, PlaceRange))
                return 0;

            if (!(world.Data.GameData.ObjectFactory.CreatePictured(item) is UWNpc npc))
                return 0;

            int vitality = world.Data.GameData.ObjectClassProperties.TryGetCritter(item, out UWObjectClassProperties.Critter row) ? row.Vitality : 0;

            npc.InitialiseAsNew(vitality, _session.Random.Next(UWNpc.NewCreatureHitPointRollRange), _session.Game.Critter);
            npc.RecordTileX = x;
            npc.RecordTileY = y;
            npc.XPos = PlaceFine;
            npc.YPos = PlaceFine;
            MakePitFighter(npc, x, y, strong);

            if (!world.Objects.DropAt(npc, UWUnits.SubTileToWorldAxis(x, PlaceFine), UWUnits.SubTileToWorldAxis(y, PlaceFine)))
                return 0;

            return Math.Max(0, UWAreaWalk.MobileIndexOf(level, npc));
        }

        /// <summary>mpos (sys/MISCUTIL.C:62): the direction of (x, y) in eighths, 0 along +y, 2 +x; a component less than half
        /// the other counts as none.</summary>
        public static int MPos(sbyte x, sbyte y)
        {
            int ax = Math.Abs((int)x);
            int ay = Math.Abs((int)y);

            if (ax / 2 > ay)
                return x > 0 ? 2 : 6;

            if (ay / 2 > ax)
                return y > 0 ? 0 : 4;

            if (x < 0)
                return ((y > 0) ? 2 : 0) + 5;

            return ((y < 0) ? 2 : 0) + 1;
        }

        private static readonly int[] s_limits = { 0xF, 0x10, 0xE, 0xF };

        /// <summary>in_arena: a ring round the centre, at least 3 off on both axes, its outer edge by the quarter.</summary>
        public static bool InArena(int x, int y)
        {
            int dx = x - Centre;
            int dy = y - Centre;
            int quarter = MPos((sbyte)dx, (sbyte)dy) >> 1;

            dx = Math.Abs(dx);
            dy = Math.Abs(dy);

            if (dx < 3 || dy < 3)
                return false;

            return s_limits[quarter] >= dx && s_limits[quarter] >= dy;
        }

        /// <summary>do_teleport's test for the player in the pits: to another level, out of the arena, or into another quarter
        /// of it is running away.</summary>
        public bool TeleportRuns(UWPlayerRecordUw2 file, int destLevel, int currentLevel, int x, int y, int oldX, int oldY)
        {
            if (!file.IsInPits)
                return false;

            return destLevel != currentLevel || !InArena(x, y)
                || (MPos((sbyte)(x - Centre), (sbyte)(y - Centre)) >> 1) != (MPos((sbyte)(oldX - Centre), (sbyte)(oldY - Centre)) >> 1);
        }

        /// <summary>
        /// arena_player_runs: running_away set; every listed fighter stands down (attitude 1, no last hit, goal 1), the
        /// first stays listed for the talk and the rest leave the list; then the first is talked to (talk) and leaves it;
        /// out of the pits, the pit record and Jospur's debt 0. level finds the fighters by their indexes. Returns the
        /// first's index, 0 for none.
        /// </summary>
        public int PlayerRuns(UWPlayerRecordUw2? file, UWLevel? level, Action<UWNpc> talk)
        {
            if (file == null || !file.IsInPits)
                return 0;

            RunningAway = true;

            int first = -1;

            for (int at = 0; at < UWPlayerRecordUw2.PitFighterCount; at++)
            {
                UWNpc? warrior = Fighter(file, level, at);

                if (warrior == null)
                    continue;

                warrior.Attitude = 1;
                warrior.Attacker = 0;
                warrior.Goal = 1;

                if (first == -1)
                    first = at;
                else
                    SetFighter(file, at, 0);
            }

            int firstIndex = 0;

            if (first > -1)
            {
                firstIndex = file.PitFighter(first);

                UWNpc? talker = Fighter(file, level, first);

                if (talker != null)
                    talk(talker);

                SetFighter(file, first, 0);
            }

            file.Record[UWPlayerRecordUw2.PitsByteOffset] &= unchecked((byte)~UWPlayerRecordUw2.PitsBit);
            file.SetQuest(PitRecordQuest, 0);
            file.SetQuest(JospurDebtQuest, 0);

            return firstIndex;
        }

        /// <summary>arena_opponent_runs: the pit record one up (its best in X clock 14), the opponent flees (goal 6) and leaves
        /// the fight (remove_opponent).</summary>
        public void OpponentRuns(UWPlayerRecordUw2? file, UWNpc? npc, int index)
        {
            if (file == null || npc == null)
                return;

            int record = (file.GetQuest(PitRecordQuest) + 1) & 0xFF;

            file.SetQuest(PitRecordQuest, record);

            if (record > file.XClock(PitKillsClock))
                file.SetXClock(PitKillsClock, record);

            npc.Goal = 6;
            file.RemovePitOpponent(index);
        }

        /// <summary>Obj_IntTMem(pit_fighters[n]): the listed creature, null for an empty place or a slot without one.</summary>
        private UWNpc? Fighter(UWPlayerRecordUw2 file, UWLevel? level, int at)
        {
            int index = file.PitFighter(at);

            return level != null && index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] as UWNpc : null;
        }
    }
}
