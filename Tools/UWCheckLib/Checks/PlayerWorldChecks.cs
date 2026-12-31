using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The player and the world: the full stops the original prints after the compass time, the mantra results and Track or
    /// Detect Monsters.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckPlayerWorld(DataImport data)
        {
            Check.Group("Player and world, audit 2026-10-14");

            CheckReachTerrain();
            CheckPlayerReach();

            CheckFullStops(data);
            CheckMapNotes();
            CheckSwimView();
            CheckArrival(data);
            CheckTravelRequest(data);
            CheckTravelCarry(data);
            CheckTravelPending(data);
        }

        /// <summary>A seat for the travel: the search answers the square beside the asked one, or none; what was asked is
        /// written down, and so is every row of the carrying out, in its order. It has no lists and no world of things -
        /// a level built is the session's level in hand and no more.</summary>
        private sealed class FakeTravelSeat : IUWTravelSeat
        {
            public bool HasRoom = true;
            /// <summary>The search finds the square asked for itself (else the one east of it).</summary>
            public bool SearchKeepsSquare;
            public readonly List<string> Asked = new List<string>();
            public UWGameSession Session;
            public List<UWLevel> Levels;

            public IUWWorld World => null;

            public UWWorldEdit Edit => null;

            public IUWTrapHost Traps => null;

            public bool HasLevel(int level) => Levels != null && level >= 1 && level <= Levels.Count && Levels[level - 1] != null;

            public void CaptureLevel() => Asked.Add("capture");

            public void BuildLevel(int level)
            {
                Asked.Add("build " + level);
                Session.World.CurrentLevel = Levels[level - 1];
            }

            public IList<UWObject> CarriedChain()
            {
                Asked.Add("chain");

                return new List<UWObject>();
            }

            public int CarriedObjectCount() => 0;

            public void PlacePlayer(int tileX, int tileY) => Asked.Add("place " + tileX + "/" + tileY);

            public void SetHeading(int heading) => Asked.Add("heading " + heading);

            public void PlayerSetUp() => Asked.Add("setup");

            public void DropFromCeiling(int tileX, int tileY) => Asked.Add("drop");

            public void RaisePlayerTo(int tileX, int tileY, int zPos) => Asked.Add("raise " + zPos);

            public void CatchUpSchedules() => Asked.Add("schedules");

            public void LevelMusic() => Asked.Add("music");

            /// <summary>The black: shown or not as the check says; the two moments are the check's to call.</summary>
            public bool CanShowBlack = true;
            public bool BlackBusy { get; set; }

            public void EndFightAndUseOn() => Asked.Add("end fight");
            public System.Action AtBlack;
            public System.Action AtEnd;

            public bool Black(System.Action atBlack, System.Action atEnd)
            {
                Asked.Add(CanShowBlack ? "black" : "no black");

                if (!CanShowBlack)
                    return false;

                AtBlack = atBlack;
                AtEnd = atEnd;

                return true;
            }

            public string Take()
            {
                string asked = string.Join(", ", Asked);

                Asked.Clear();

                return asked;
            }

            public bool FindArrivalTile(int tileX, int tileY, bool clear, out int foundX, out int foundY)
            {
                Asked.Add(tileX + "/" + tileY + (clear ? " clearing" : " strict"));
                foundX = SearchKeepsSquare ? tileX : tileX + 1;
                foundY = tileY;

                return HasRoom;
            }

            public void TalkAfterRun(UWNpc fighter)
            {
                Asked.Add("talk");
            }
        }

        /// <summary>do_teleport once for both games (UWLevelTravel.Request): the room test only on the
        /// level the player is on, the level word resolved, the move recorded and counted; a refusal leaves what waits.</summary>
        private static void CheckTravelRequest(DataImport data)
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 8);
            UWLevelTravel travel = session.Travel;
            FakeTravelSeat seat = new FakeTravelSeat();

            ExpectBool("travel request: without a level nothing is taken",
                travel.Request(UWTravelTarget.Faded(2, 10, 11), seat) || travel.HasPending, false);

            session.World.CurrentLevel = data.Session.World.Levels[0];

            System.Func<string> state = () => travel.HasPending
                ? travel.Pending.Level + " " + travel.Pending.TileX + "/" + travel.Pending.TileY + " count " + travel.Count
                : "none count " + travel.Count;

            bool other = travel.Request(UWTravelTarget.Faded(2, 10, 11), seat);

            Check.Str("travel request: another level is taken as asked, no search", other + " " + state() + " asked " + seat.Asked.Count,
                "True 2 10/11 count 1 asked 0");

            bool here = travel.Request(UWTravelTarget.Faded(0, 20, 21), seat);

            Check.Str("travel request: this level (the word 0) asks the strict search and takes its square, the level named",
                here + " " + state() + " asked " + string.Join(",", seat.Asked), "True 1 21/21 count 2 asked 20/21 strict");

            seat.HasRoom = false;

            bool full = travel.Request(UWTravelTarget.Faded(1, 30, 31), seat);

            Check.Str("travel request: no room on this level, nothing happens - what waited still waits, not counted",
                full + " " + state(), "False 1 21/21 count 2");

            bool known = travel.Request(UWTravelTarget.NowTo(1, 30, 31), seat);
            int asked = seat.Asked.Count;
            bool edge = travel.Request(UWTravelTarget.Faded(0, UWArrivalRules.NoSearchCoordinate, 31), seat);

            Check.Str("travel request: a known square (0x3F in the original) is not searched, by the target's word or the coordinate",
                known + " " + edge + " " + state() + " asked " + asked + " " + seat.Asked.Count,
                "True True 1 " + UWArrivalRules.NoSearchCoordinate + "/31 count 4 asked 2 2");

            bool taken = travel.TakePending(out UWTravelTarget move);
            bool again = travel.TakePending(out UWTravelTarget _);

            Check.Str("travel request: the waiting move is handed out once", taken + " " + move.TileY + " " + again + " " + state(),
                "True 31 False none count 4");

            seat.HasRoom = true;
            travel.Request(UWTravelTarget.Faded(3, 1, 2), seat);
            travel.DropPending();

            Check.Str("travel request: a move made another way drops the waiting one", state(), "none count 5");
            Check.Str("travel target: the level word 0 is the player's level",
                UWTravelTarget.Faded(0, 1, 1).LevelFrom(7) + " " + UWTravelTarget.Faded(4, 1, 1).LevelFrom(7), "7 4");
            Check.Str("travel target: the ways - faded and waiting, at once, at once to a known square",
                Ways(UWTravelTarget.Faded(1, 1, 1)) + " | " + Ways(UWTravelTarget.Now(1, 1, 1)) + " | " + Ways(UWTravelTarget.NowTo(1, 1, 1)),
                "True False False | False True False | False True True");
            ExpectBool("travel request: a new session starts with none", new UWGameSession(UWGameProfiles.Uw2, 9).Travel.HasPending, false);
        }

        /// <summary>new_player_pos once for both games (UWLevelTravel.Carry): the order of the steps by
        /// game on a seat that writes them down - ChangeLevel's only when the level differs (in both games), its first step the fight's and the use-on mode's end, the search strict and then clearing, the set-up, the second game's schedules and
        /// music after a change; a move right after another is carried out (no lockout).</summary>
        private static void CheckTravelCarry(DataImport data)
        {
            UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 8);
            FakeTravelSeat seat = new FakeTravelSeat { Session = first, Levels = new List<UWLevel>(data.Session.World.Levels) };

            first.World.CurrentLevel = data.Session.World.Levels[0];
            first.Travel.Request(UWTravelTarget.Faded(2, 10, 11), seat);
            first.Travel.TakePending(out UWTravelTarget move);

            bool moved = first.Travel.Carry(move, seat);

            Check.Str("travel carry, the first game to another level: the level written down, the carried chain, the level built, the search, the set-up",
                moved + " " + first.World.CurrentLevel.LevelNumber + ": " + seat.Take(),
                "True 2: end fight, capture, chain, build 2, 10/11 strict, place 11/11, setup");

            bool locked = first.Travel.Request(UWTravelTarget.Faded(1, 3, 4), seat)
                && first.Travel.Carry(first.Travel.Pending, seat);

            Check.Str("travel carry, the first game right after a move: carried out, nothing waits (no lockout, E8d candidate 2)",
                locked + " " + first.Travel.HasPending + " " + first.World.CurrentLevel.LevelNumber + ": " + seat.Take(),
                "True False 1: end fight, capture, chain, build 1, 3/4 strict, place 4/4, setup");

            UWGameSession same = new UWGameSession(UWGameProfiles.Uw1, 8);

            seat.Session = same;
            same.World.CurrentLevel = data.Session.World.Levels[0];
            same.Travel.Carry(new UWTravelTarget { Level = 1, TileX = 5, TileY = 6, HasHeading = true, Heading = 0x4000, Falls = true }, seat);

            Check.Str("travel carry, the first game on its level: nothing built, no chain (E8d candidate 1); the heading before the place, the fall after the set-up",
                seat.Take(), "5/6 strict, heading 16384, place 6/6, setup, drop");

            UWGameSession second = new UWGameSession(UWGameProfiles.Uw2, 8);

            seat.Session = second;
            second.World.CurrentLevel = data.Session.World.Levels[0];
            second.Travel.Carry(UWTravelTarget.Faded(0, 5, 6), seat);

            string sameLog = seat.Take();

            second.Travel.Carry(UWTravelTarget.Faded(2, 5, 6), seat);

            Check.Str("travel carry, the second game: on its level only the search and the set-up | to another the carried chain, the level built, the schedules before the search (E8f), the music at the end",
                sameLog + " | " + seat.Take(),
                "5/6 strict, place 6/6, setup | end fight, capture, chain, build 2, schedules, 5/6 strict, place 6/6, setup, music");

            // The Void's return to a bridge (UWTravelTarget.HasArrivalZPos): the height after the set-up, only on the square
            // asked for.
            UWTravelTarget bridge = UWTravelTarget.Faded(0, 5, 6);

            bridge.HasArrivalZPos = true;
            bridge.ArrivalZPos = 40;
            seat.SearchKeepsSquare = true;
            second.Travel.Carry(bridge, seat);

            string bridgeLog = seat.Take();

            seat.SearchKeepsSquare = false;
            second.Travel.Carry(bridge, seat);

            Check.Str("travel carry, an arrival height: raised after the set-up on the square asked for | none where the search moved him",
                bridgeLog + " | " + seat.Take(), "5/6 strict, place 5/6, setup, raise 40 | 5/6 strict, place 6/6, setup");

            seat.HasRoom = false;

            bool dead = second.Travel.Carry(UWTravelTarget.Faded(2, 7, 8), seat);
            string deadLog = seat.Take();
            bool nowhere = second.Travel.Carry(UWTravelTarget.Faded(40, 7, 8), seat);
            string nowhereLog = seat.Take();
            UWTravelTarget jump = UWTravelTarget.NowTo(2, 7, 8);

            jump.Unharmed = true;
            second.Travel.Carry(jump, seat);

            string jumpLog = seat.Take() + ", room " + second.Travel.HadRoom;

            Check.Str("travel carry, no room: the strict search, the clearing one, the player put on the asked square (to die there), no set-up | a level the world has not: nothing",
                dead + " " + deadLog + " | " + nowhere + " " + nowhereLog, "True 7/8 strict, 7/8 clearing, place 7/8 | False ");
            Check.Str("travel carry, the debug jump without room: nothing cleared, the player set up on the asked square", jumpLog,
                "7/8 strict, place 7/8, setup, room False");
        }

        /// <summary>The deferral and the fade as named steps (UWLevelTravel.RunPending): a
        /// fading move waits for the black, is made at full black, and the fade ends after it; meanwhile a request is not
        /// taken. A seat that shows no black, and a move that does not fade, move at once. npp_func runs between the
        /// level's change and the search.</summary>
        private static void CheckTravelPending(DataImport data)
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw2, 8);
            UWLevelTravel travel = session.Travel;
            FakeTravelSeat seat = new FakeTravelSeat { Session = session, Levels = new List<UWLevel>(data.Session.World.Levels) };

            session.World.CurrentLevel = data.Session.World.Levels[0];
            travel.RunPending(seat);

            Check.Str("travel pending: nothing waits, nothing happens", seat.Take() + "|" + travel.IsFading, "|False");

            travel.Request(new UWTravelTarget { Level = 2, TileX = 5, TileY = 6, Fade = true, AfterLevel = () => seat.Asked.Add("npp_func") }, seat);
            travel.RunPending(seat);

            string outcome = seat.Take() + " " + travel.IsFading + " " + travel.HasPending + " level " + session.World.CurrentLevel.LevelNumber;
            int count = travel.Count;
            bool asked = travel.Request(UWTravelTarget.Faded(3, 1, 1), seat);

            travel.RunPending(seat);
            outcome += " | " + asked + " " + (travel.Count - count) + " " + travel.HasPending + " [" + seat.Take() + "]";
            seat.AtBlack();
            outcome += " | " + seat.Take() + " " + travel.IsFading;
            seat.AtEnd();
            outcome += " | " + travel.IsFading;

            Check.Str("travel pending, a fading move: the black asked, fading, nothing moved | a request meanwhile not taken but counted, the stage idle | at the black the move, npp_func between the level and the search, still fading | at the end not",
                outcome,
                "black True False level 1 | False 1 False [] | end fight, capture, chain, build 2, schedules, npp_func, 5/6 strict, place 6/6, setup, music True | False");

            seat.CanShowBlack = false;
            travel.Request(UWTravelTarget.Faded(0, 7, 8), seat);
            seat.Take();
            travel.RunPending(seat);

            string noBlack = seat.Take() + " " + travel.IsFading;

            seat.CanShowBlack = true;
            travel.Request(new UWTravelTarget { Level = 0, TileX = 9, TileY = 9 }, seat);
            seat.Take();
            travel.RunPending(seat);

            // On the level the player is on the request's room test gave the square beside the asked one already; the
            // move searches again from there, as new_player_pos does from the square do_teleport wrote.
            Check.Str("travel pending: a seat that shows no black moves at once | a move that does not fade asks for none",
                noBlack + " | " + seat.Take() + " " + travel.IsFading,
                "no black, 8/8 strict, place 9/8, setup False | 10/9 strict, place 11/9, setup False");

            seat.BlackBusy = true;
            travel.Request(UWTravelTarget.Faded(0, 7, 8), seat);
            seat.Take();
            travel.RunPending(seat);

            string busy = "[" + seat.Take() + "] " + travel.HasPending + " " + travel.IsFading;

            seat.BlackBusy = false;
            travel.RunPending(seat);
            busy += " | " + seat.Take() + " " + travel.HasPending + " " + travel.IsFading;
            seat.AtBlack();
            seat.AtEnd();
            seat.Take();

            Check.Str("travel pending: a fading move waits while another black runs (the night's), then starts its own",
                busy, "[] True False | black False True");

            UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 8);

            seat.Session = first;
            first.World.CurrentLevel = data.Session.World.Levels[0];
            first.Travel.Carry(UWTravelTarget.Faded(2, 5, 6), seat);
            seat.Take();
            first.Travel.Request(UWTravelTarget.Faded(1, 5, 6), seat);
            first.Travel.RunPending(seat);

            Check.Str("travel pending, the first game right after a move: its black asked (no lockout, E8d candidate 2)",
                "[" + seat.Take() + "] " + first.Travel.HasPending + " " + first.Travel.IsFading + " level " + first.World.CurrentLevel.LevelNumber,
                "[black] False True level 2");
        }

        private static string Ways(UWTravelTarget target)
        {
            return target.Fade + " " + target.AtOnce + " " + target.NoRoomTest;
        }

        /// <summary>BlockingTerrain (UWReachRules.IsBlockedByTerrain) on the level 1 channel:
        /// floor 9 at 46/5 and 48/5, water at floor 1 on 47/5 between.</summary>
        private void CheckReachTerrain()
        {
            System.Func<int, int, int> floor = (x, y) => x == 47 ? 1 : 9;
            System.Func<int, int, int> terrain = (x, y) => x == 47 ? 1 : 0;
            System.Func<int, int, int> noBridge = (x, y) => -1;
            System.Func<int, int, int> bridge = (x, y) => x == 47 ? 72 : -1;

            ExpectBool("reach: across the water channel from 46/5 is blocked",
                Session.ReachRules.IsBlockedByTerrain(46, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    floor, terrain, noBridge), true);
            ExpectBool("reach: ... with the centre over the channel's tile nothing lies between",
                Session.ReachRules.IsBlockedByTerrain(47, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    floor, terrain, noBridge), false);
            ExpectBool("reach: ... a bridge at the right height carries the line",
                Session.ReachRules.IsBlockedByTerrain(46, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    floor, terrain, bridge), false);
            ExpectBool("reach: ... Telekinesis is never blocked",
                Session.ReachRules.IsBlockedByTerrain(46, 5, 72, 48, 5, 72, UWReachRules.UnlimitedDistance, false,
                    floor, terrain, noBridge), false);
            ExpectBool("reach: ... a thing on the player's own tile is never blocked",
                Session.ReachRules.IsBlockedByTerrain(48, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    floor, terrain, noBridge), false);
        }

        /// <summary>The one reach service (UWPlayerReach): the measurement on the grid with the
        /// swimmer's lowering, what differs by game, and the take's refusal lines.</summary>
        private void CheckPlayerReach()
        {
            int use = UWReachRules.UseDistanceSquared;

            // A measurement in the original (UWReachRules): from 36/16 sub-tile 4 the sign at 37/16 sub-tile 7.
            ExpectBool("player reach: eleven eighths away is reached",
                Session.PlayerReach.Measure(null, null, (36 << 3) + 4, (16 << 3) + 3, 40, (37 << 3) + 7, (16 << 3) + 4, 40, use, false, 0, true)
                    == UWPlayerReach.Result.Reached, true);
            ExpectBool("player reach: twelve eighths and one is out of range",
                Session.PlayerReach.Measure(null, null, (36 << 3) + 3, (16 << 3) + 3, 40, (37 << 3) + 7, (16 << 3) + 4, 40, use, false, 0, true)
                    == UWPlayerReach.Result.OutOfRange, true);
            ExpectBool("player reach: thirteen steps below the feet is out of range",
                Session.PlayerReach.Measure(null, null, 100, 100, 40, 100, 100, 27, use, false, 0, true) == UWPlayerReach.Result.OutOfRange, true);
            ExpectBool("player reach: ... the second game's swimmer reaches it",
                Session.PlayerReach.Measure(null, null, 100, 100, 40, 100, 100, 27, use, false,
                    UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw2.Facts.Player, UWPlayerTerrainRules.SwimCounterOnEntering), true) == UWPlayerReach.Result.Reached, true);
            ExpectInt("player reach: the first game's swimmer reaches as anyone",
                UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw1.Facts.Player, UWPlayerTerrainRules.SwimCounterOnEntering), 0);
            ExpectInt("player reach: the second game's swim counter 0x60 lowers by its eighth",
                UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw2.Facts.Player, 0x60), 12);
            ExpectInt("player reach: ... not up to 0x50", UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw2.Facts.Player, UWReachRules.SwimLoweringFrom), 0);
            ExpectBool("player reach: no session, nothing is reached",
                new UWGameSession(UWGameProfiles.Uw1, 1).PlayerReach.ForUse(100, 100, 40, false) == UWPlayerReach.Result.OutOfRange, true);

            ExpectInt("player reach: a reached take has no refusal",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.Reached, UWGameProfiles.Uw1.Facts.Objects), -1);
            ExpectInt("player reach: out of range, the first game's 'That is too far away to take.'",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.OutOfRange, UWGameProfiles.Uw1.Facts.Objects), UWReachRules.TooFarToTakeMessage);
            ExpectInt("player reach: past the terrain, the first game's 'You cannot reach that.'",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.Blocked, UWGameProfiles.Uw1.Facts.Objects), UWReachRules.CannotReachMessage);
            ExpectInt("player reach: out of range, the second game's line",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.OutOfRange, UWGameProfiles.Uw2.Facts.Objects), 0x6B);
            ExpectInt("player reach: past the terrain, the second game's line",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.Blocked, UWGameProfiles.Uw2.Facts.Objects), 0x6C);
        }

        /// <summary>find_good_x_and_y (event/WORLDEV.C:76-167) on a made-up map: every tile open
        /// unless named, a tile fits when it is in the set of free tiles.</summary>
        private void CheckArrival(DataImport data)
        {
            Dictionary<int, UWTile.TileTypeEnum> types = new Dictionary<int, UWTile.TileTypeEnum>();
            HashSet<int> free = new HashSet<int>();
            List<string> tried = new List<string>();

            System.Func<int, int, UWTile.TileTypeEnum> type = (x, y) =>
                types.TryGetValue((x << 8) | y, out UWTile.TileTypeEnum tileType) ? tileType : UWTile.TileTypeEnum.open;
            System.Func<int, int, bool> fits = (x, y) =>
            {
                tried.Add(x + "/" + y);

                return free.Contains((x << 8) | y);
            };

            int foundX;
            int foundY;

            free.Add((20 << 8) | 20);
            ExpectBool("arrival: a target with room is taken",
                UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY) && foundX == 20 && foundY == 20, true);

            free.Clear();
            free.Add((20 << 8) | 21);
            free.Add((19 << 8) | 20);
            tried.Clear();
            UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY);
            Check.Str("arrival: the first ring in the order -x, -y, +x, +y", foundX + "/" + foundY + " after " + string.Join(" ", tried),
                "19/20 after 20/20 19/20");

            free.Clear();
            free.Add((21 << 8) | 20);
            types[(20 << 8) | 20] = UWTile.TileTypeEnum.diagonal_ne;
            tried.Clear();
            UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY);
            Check.Str("arrival: a diagonal passes on only through its open sides (NE: +x, +y)",
                foundX + "/" + foundY + " after " + string.Join(" ", tried), "21/20 after 20/20 21/20");

            types.Clear();
            free.Clear();
            free.Add((25 << 8) | 20);
            ExpectBool("arrival: five tiles to the high side are inside the box",
                UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY), true);

            free.Clear();
            free.Add((26 << 8) | 20);
            ExpectBool("arrival: six are not", UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY), false);

            free.Clear();
            free.Add((16 << 8) | 20);
            ExpectBool("arrival: four to the low side are inside",
                UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY), true);

            free.Clear();
            free.Add((15 << 8) | 20);
            ExpectBool("arrival: five are not", UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY), false);

            free.Clear();
            free.Add((0 << 8) | 2);
            ExpectBool("arrival: the box never reaches column 0", UWArrivalRules.FindGoodXAndY(2, 2, type, fits, null, out foundX, out foundY), false);

            free.Clear();
            types[(21 << 8) | 20] = UWTile.TileTypeEnum.solid;
            free.Add((22 << 8) | 20);
            tried.Clear();
            UWArrivalRules.FindGoodXAndY(20, 20, type, fits, null, out foundX, out foundY);
            ExpectBool("arrival: a wall is tried but passes nothing on (22/20 is reached round it)",
                foundX == 22 && foundY == 20 && tried.Contains("21/20"), true);

            types.Clear();
            free.Clear();
            List<string> cleared = new List<string>();
            ExpectBool("arrival: the second pass clears each tile before it asks",
                UWArrivalRules.FindGoodXAndY(20, 20, type, fits, (x, y) =>
                {
                    cleared.Add(x + "/" + y);
                    free.Add((x << 8) | y);
                }, out foundX, out foundY) && foundX == 20 && foundY == 20 && cleared.Count == 1, true);

            UWTile tile = new UWTile(0, (5u << 4) | (uint)UWTile.TileTypeEnum.open, new ushort[64]);

            ExpectInt("arrival: asked at the floor, height 5 is z 40", UWArrivalRules.GetTestZ(tile), 40);

            tile.TileType = UWTile.TileTypeEnum.slope_e;
            ExpectInt("arrival: on a slope half a step higher", UWArrivalRules.GetTestZ(tile), 44);

            // can_place on the small map of the motion checks (open, floor 2): free, then with a
            // goblin standing on the tile.
            FakeMotionWorld world = new FakeMotionWorld(_context);
            UWMotionCore core = new UWMotionCore(world, data.GameData.CommonObjectProperties);
            UWTile floorTwo = new UWTile(0, (2u << 4) | (uint)UWTile.TileTypeEnum.open, new ushort[64]);

            ExpectBool("arrival: the adventurer fits on an empty tile",
                UWArrivalRules.AdventurerFits(core, floorTwo, 10, 10), true);

            world.AddBody(10, 10, new UWMotionBody { Index = 5, ItemId = 0x40, XPos = 4, YPos = 4, ZPos = 16,
                IsMobile = true, IsCreature = true });
            ExpectBool("arrival: ... not with a creature standing there",
                UWArrivalRules.AdventurerFits(core, floorTwo, 10, 10), false);
            ExpectBool("arrival: ... but on the tile beside it",
                UWArrivalRules.AdventurerFits(core, floorTwo, 12, 10), true);

            ExpectBool("arrival: the clearing takes a creature",
                UWArrivalRules.IsClearedForArrival(new UWNpc(0x40), data.GameData.CommonObjectProperties), true);

            int tall = -1;
            int flat = -1;

            for (int id = 0; id < 0x200 && (tall < 0 || flat < 0); id++)
            {
                if (!data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry))
                    continue;

                if (entry.Height != 0 && tall < 0)
                    tall = id;
                else if (entry.Height == 0 && flat < 0)
                    flat = id;
            }

            ExpectBool("arrival: ... a thing with a height",
                tall >= 0 && UWArrivalRules.IsClearedForArrival(new UWObject((ushort)tall), data.GameData.CommonObjectProperties), true);
            ExpectBool("arrival: ... but not a flat one",
                flat >= 0 && !UWArrivalRules.IsClearedForArrival(new UWObject((ushort)flat), data.GameData.CommonObjectProperties), true);
        }

        /// <summary>parse_effect's swimming branch (motion/PLAYMOVE.C:527-544).</summary>
        private static void CheckSwimView()
        {
            ExpectInt("swim view: amplitude at full speed", UWSwimViewRules.GetAmplitude(100f, 100f), 5);
            ExpectInt("swim view: ... at three quarters", UWSwimViewRules.GetAmplitude(75f, 100f), 3);
            ExpectInt("swim view: ... at half speed the floor of 1", UWSwimViewRules.GetAmplitude(50f, 100f), 1);
            ExpectInt("swim view: ... faster than full counts as full", UWSwimViewRules.GetAmplitude(150f, 100f), 5);

            RecordingRandom random = new RecordingRandom(127, 0);
            UWSwimViewRules.Offsets view = UWSwimViewRules.GetOriginal(0x60, 0x40, 100f, 100f, false, random.Next);

            Check.Str("swim view: full speed, phase 4: height, bank, heading, pitch [draws]",
                view.HeightEighths + " " + view.Bank + " " + view.Heading + " " + view.Pitch
                    + " [" + string.Join(" ", random.Ranges) + "]",
                "20 0 315 -320 [128 128]");

            random = new RecordingRandom(0, 64, 64);
            view = UWSwimViewRules.GetOriginal(0x60, 0, 0f, 100f, true, random.Next);

            Check.Str("swim view: standing, phase 0: the bank drawn first, amplitude 1",
                view.HeightEighths + " " + view.Bank + " " + view.Heading + " " + view.Pitch
                    + " [" + string.Join(" ", random.Ranges) + "]",
                "-4 -256 0 0 [512 128 128]");

            random = new RecordingRandom(5);
            view = UWSwimViewRules.GetOriginal(0x50, 0x80, 100f, 100f, false, random.Next);

            Check.Str("swim view: at a counter of 0x50 nothing moves and nothing is drawn",
                view.HeightEighths + " " + view.Bank + " " + view.Heading + " " + view.Pitch
                    + " [" + string.Join(" ", random.Ranges) + "]",
                "0 0 0 0 []");

            view = UWSwimViewRules.GetOriginal(0x60, 0x80, 100f, 100f, false, new RecordingRandom(64, 64).Next);
            ExpectInt("swim view: full speed, phase 8: the bank 5 * 4 << 6", view.Bank, 1280);
        }

        /// <summary>ManageDungeonMap and DetermineBetterHit (ui/AUTOMAP.C:376-547), with every
        /// character four pixels wide.</summary>
        private static void CheckMapNotes()
        {
            System.Func<string, int> width = text => text.Length * 4;
            string appended;

            ExpectBool("map notes: 99 on the page, one more may start", UWMapNoteRules.CanAddNote(99), true);
            ExpectBool("map notes: 100 fill the page", UWMapNoteRules.CanAddNote(100), false);
            ExpectBool("map notes: 'z' (0x7A) is taken, upper-cased",
                UWMapNoteRules.TryAppend("A", 'z', 10, width, out appended) && appended == "AZ", true);
            ExpectBool("map notes: '{' (0x7B) is not", UWMapNoteRules.TryAppend("A", '{', 10, width, out appended), false);
            ExpectBool("map notes: '~' is not", UWMapNoteRules.TryAppend("A", '~', 10, width, out appended), false);
            ExpectBool("map notes: a control code is not", UWMapNoteRules.TryAppend("A", '\t', 10, width, out appended), false);
            ExpectBool("map notes: ending exactly on x 0x13B fits",
                UWMapNoteRules.TryAppend("AB", 'C', UWMapNoteRules.RightEdge - 12, width, out appended), true);
            ExpectBool("map notes: one pixel further does not",
                UWMapNoteRules.TryAppend("AB", 'C', UWMapNoteRules.RightEdge - 11, width, out appended), false);
            ExpectBool("map notes: the 46th character fits",
                UWMapNoteRules.TryAppend(new string('A', 45), 'B', 0, text => 0, out appended), true);
            ExpectBool("map notes: the 47th does not",
                UWMapNoteRules.TryAppend(new string('A', 46), 'B', 0, text => 0, out appended), false);

            // Two overlapping notes, both under the pointer at (20, 100): their middles are at
            // y 98 and 99 (two below the top), at x 24 and 30.
            List<UWLevel.MapNote> notes = new List<UWLevel.MapNote>
            {
                new UWLevel.MapNote { Text = "AB", X = 20, Y = 100 },
                new UWLevel.MapNote { Text = "ABCDE", X = 20, Y = 101 }
            };

            ExpectInt("map notes: the eraser takes the vertically nearer middle (the later note)",
                UWMapNoteRules.FindNoteToErase(notes, 20, 100, width), 1);

            notes[1] = new UWLevel.MapNote { Text = "A", X = 18, Y = 97 };
            ExpectInt("map notes: farther vertically but nearer horizontally wins too (DetermineBetterHit)",
                UWMapNoteRules.FindNoteToErase(notes, 20, 97, width), 1);

            notes[1] = new UWLevel.MapNote { Text = "ABCDEFGH", X = 20, Y = 100 };
            ExpectInt("map notes: equal vertically and farther horizontally keeps the first",
                UWMapNoteRules.FindNoteToErase(notes, 20, 98, width), 0);
            ExpectInt("map notes: below a note's five rows nothing is hit",
                UWMapNoteRules.FindNoteToErase(notes, 20, 94, width), -1);
        }

        /// <summary>mdetect's lines for three creatures in the east, one of them known by its kind.</summary>
        private static string DetectionLines(UWGameTexts texts, UWTextFacts facts, int kind)
        {
            return string.Join("|", UWMiscSpellRules.GetDetectionLines(texts, facts,
                new[] { 1, 0, 3, 0, 0, 0, 0, 0 }, new[] { 0, 0, kind, 0, 0, 0, 0, 0 }, 0));
        }

        /// <summary>print_info (ui/INTERACT.C:130), great_advance and report_advance
        /// (game/SKILLS.C:230, 255), print_path_to (sys/MISCUTIL.C:108).</summary>
        private static void CheckFullStops(DataImport data)
        {
            Check.Str("full stop: the compass time", new UWStatusReportUw1(data.Session).GetTimeLine(0), "You guess that it is currently night.");
            Check.Str("full stop: the compass's report starts with a line feed, four lines follow",
                string.Join("|", new UWStatusReportUw1(data.Session).Lines(1)).Substring(0, 2) + " " + new UWStatusReportUw1(data.Session).Lines(1).Count, " | 5");
            Check.Str("full stop: a skill mantra", data.Session.ShrineRules.GetAdvancedGreatlyLine(3), "You have advanced greatly in Sword.");
            Check.Str("full stop: a group mantra",
                data.Session.ShrineRules.GetAdvancedLine(new List<string> { "Sword", "Axe", "Mace" }), "You have advanced in Sword, Axe and Mace.");
            Check.Str("full stop: Detect Monsters", DetectionLines(data.Session.Texts, UWTextVariantUw1.Facts, 0x41),
                "You detect a few creatures to the East.");
        }
    }
}
