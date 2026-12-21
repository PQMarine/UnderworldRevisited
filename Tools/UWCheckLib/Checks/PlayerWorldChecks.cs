using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The reference audit of 2026-10-14, the player and the world (fixes of 2026-10-15): the
    /// full stops the original prints after the compass time, the mantra results and Track or
    /// Detect Monsters.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckPlayerWorld(DataImport pOData)
        {
            Check.Group("Player and world, audit 2026-10-14");

            fCheckReachTerrain();
            fCheckPlayerReach();

            fCheckFullStops(pOData);
            fCheckMapNotes();
            fCheckSwimView();
            fCheckArrival(pOData);
            fCheckTravelRequest(pOData);
            fCheckTravelCarry(pOData);
            fCheckTravelPending(pOData);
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

            public bool HasLevel(int piLevel) => Levels != null && piLevel >= 1 && piLevel <= Levels.Count && Levels[piLevel - 1] != null;

            public void CaptureLevel() => Asked.Add("capture");

            public void BuildLevel(int piLevel)
            {
                Asked.Add("build " + piLevel);
                Session.World.CurrentLevel = Levels[piLevel - 1];
            }

            public IList<UWObject> CarriedChain()
            {
                Asked.Add("chain");

                return new List<UWObject>();
            }

            public int CarriedObjectCount() => 0;

            public void PlacePlayer(int piTileX, int piTileY) => Asked.Add("place " + piTileX + "/" + piTileY);

            public void SetHeading(int piHeading) => Asked.Add("heading " + piHeading);

            public void PlayerSetUp() => Asked.Add("setup");

            public void DropFromCeiling(int piTileX, int piTileY) => Asked.Add("drop");

            public void RaisePlayerTo(int piTileX, int piTileY, int piZPos) => Asked.Add("raise " + piZPos);

            public void CatchUpSchedules() => Asked.Add("schedules");

            public void LevelMusic() => Asked.Add("music");

            /// <summary>The black: shown or not as the check says; the two moments are the check's to call.</summary>
            public bool CanShowBlack = true;
            public bool BlackBusy { get; set; }

            public void EndFightAndUseOn() => Asked.Add("end fight");
            public System.Action AtBlack;
            public System.Action AtEnd;

            public bool Black(System.Action pfAtBlack, System.Action pfAtEnd)
            {
                Asked.Add(CanShowBlack ? "black" : "no black");

                if (!CanShowBlack)
                    return false;

                AtBlack = pfAtBlack;
                AtEnd = pfAtEnd;

                return true;
            }

            public string Take()
            {
                string lsAsked = string.Join(", ", Asked);

                Asked.Clear();

                return lsAsked;
            }

            public bool FindArrivalTile(int piTileX, int piTileY, bool pbClear, out int piFoundX, out int piFoundY)
            {
                Asked.Add(piTileX + "/" + piTileY + (pbClear ? " clearing" : " strict"));
                piFoundX = SearchKeepsSquare ? piTileX : piTileX + 1;
                piFoundY = piTileY;

                return HasRoom;
            }

            public void TalkAfterRun(UWNpc pOFighter)
            {
                Asked.Add("talk");
            }
        }

        /// <summary>do_teleport once for both games (UWLevelTravel.Request, cleanup plan 2 E8a): the room test only on the
        /// level the player is on, the level word resolved, the move recorded and counted; a refusal leaves what waits.</summary>
        private static void fCheckTravelRequest(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 8);
            UWLevelTravel lOTravel = lOSession.Travel;
            FakeTravelSeat lOSeat = new FakeTravelSeat();

            fExpectBool("travel request: without a level nothing is taken",
                lOTravel.Request(lOSession, UWTravelTarget.Faded(2, 10, 11), lOSeat) || lOTravel.HasPending, false);

            lOSession.World.CurrentLevel = pOData.Levels[0];

            System.Func<string> lfState = () => lOTravel.HasPending
                ? lOTravel.Pending.Level + " " + lOTravel.Pending.TileX + "/" + lOTravel.Pending.TileY + " count " + lOTravel.Count
                : "none count " + lOTravel.Count;

            bool lbOther = lOTravel.Request(lOSession, UWTravelTarget.Faded(2, 10, 11), lOSeat);

            Check.Str("travel request: another level is taken as asked, no search", lbOther + " " + lfState() + " asked " + lOSeat.Asked.Count,
                "True 2 10/11 count 1 asked 0");

            bool lbHere = lOTravel.Request(lOSession, UWTravelTarget.Faded(0, 20, 21), lOSeat);

            Check.Str("travel request: this level (the word 0) asks the strict search and takes its square, the level named",
                lbHere + " " + lfState() + " asked " + string.Join(",", lOSeat.Asked), "True 1 21/21 count 2 asked 20/21 strict");

            lOSeat.HasRoom = false;

            bool lbFull = lOTravel.Request(lOSession, UWTravelTarget.Faded(1, 30, 31), lOSeat);

            Check.Str("travel request: no room on this level, nothing happens - what waited still waits, not counted",
                lbFull + " " + lfState(), "False 1 21/21 count 2");

            bool lbKnown = lOTravel.Request(lOSession, UWTravelTarget.NowTo(1, 30, 31), lOSeat);
            int liAsked = lOSeat.Asked.Count;
            bool lbEdge = lOTravel.Request(lOSession, UWTravelTarget.Faded(0, UWArrivalRules.NoSearchCoordinate, 31), lOSeat);

            Check.Str("travel request: a known square (0x3F in the original) is not searched, by the target's word or the coordinate",
                lbKnown + " " + lbEdge + " " + lfState() + " asked " + liAsked + " " + lOSeat.Asked.Count,
                "True True 1 " + UWArrivalRules.NoSearchCoordinate + "/31 count 4 asked 2 2");

            bool lbTaken = lOTravel.TakePending(out UWTravelTarget lOMove);
            bool lbAgain = lOTravel.TakePending(out UWTravelTarget _);

            Check.Str("travel request: the waiting move is handed out once", lbTaken + " " + lOMove.TileY + " " + lbAgain + " " + lfState(),
                "True 31 False none count 4");

            lOSeat.HasRoom = true;
            lOTravel.Request(lOSession, UWTravelTarget.Faded(3, 1, 2), lOSeat);
            lOTravel.DropPending();

            Check.Str("travel request: a move made another way drops the waiting one", lfState(), "none count 5");
            Check.Str("travel target: the level word 0 is the player's level",
                UWTravelTarget.Faded(0, 1, 1).LevelFrom(7) + " " + UWTravelTarget.Faded(4, 1, 1).LevelFrom(7), "7 4");
            Check.Str("travel target: the ways - faded and waiting, at once, at once to a known square",
                fWays(UWTravelTarget.Faded(1, 1, 1)) + " | " + fWays(UWTravelTarget.Now(1, 1, 1)) + " | " + fWays(UWTravelTarget.NowTo(1, 1, 1)),
                "True False False | False True False | False True True");
            fExpectBool("travel request: a new session starts with none", new UWGameSession(UWGameProfiles.Uw2, 9).Travel.HasPending, false);
        }

        /// <summary>new_player_pos once for both games (UWLevelTravel.Carry, cleanup plan 2 E8b): the order of the steps by
        /// game on a seat that writes them down - ChangeLevel's only when the level differs (in both games since E8d
        /// candidate 1), its first step the fight's and the use-on mode's end (candidate 4), the search strict and then clearing, the set-up, the second game's schedules and
        /// music after a change; a move right after another is carried out (no lockout since E8d candidate 2).</summary>
        private static void fCheckTravelCarry(DataImport pOData)
        {
            UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 8);
            FakeTravelSeat lOSeat = new FakeTravelSeat { Session = lOFirst, Levels = new List<UWLevel>(pOData.Levels) };

            lOFirst.World.CurrentLevel = pOData.Levels[0];
            lOFirst.Travel.Request(lOFirst, UWTravelTarget.Faded(2, 10, 11), lOSeat);
            lOFirst.Travel.TakePending(out UWTravelTarget lOMove);

            bool lbMoved = lOFirst.Travel.Carry(lOFirst, lOMove, lOSeat);

            Check.Str("travel carry, the first game to another level: the level written down, the carried chain, the level built, the search, the set-up",
                lbMoved + " " + lOFirst.World.CurrentLevel.LevelNumber + ": " + lOSeat.Take(),
                "True 2: end fight, capture, chain, build 2, 10/11 strict, place 11/11, setup");

            bool lbLocked = lOFirst.Travel.Request(lOFirst, UWTravelTarget.Faded(1, 3, 4), lOSeat)
                && lOFirst.Travel.Carry(lOFirst, lOFirst.Travel.Pending, lOSeat);

            Check.Str("travel carry, the first game right after a move: carried out, nothing waits (no lockout, E8d candidate 2)",
                lbLocked + " " + lOFirst.Travel.HasPending + " " + lOFirst.World.CurrentLevel.LevelNumber + ": " + lOSeat.Take(),
                "True False 1: end fight, capture, chain, build 1, 3/4 strict, place 4/4, setup");

            UWGameSession lOSame = new UWGameSession(UWGameProfiles.Uw1, 8);

            lOSeat.Session = lOSame;
            lOSame.World.CurrentLevel = pOData.Levels[0];
            lOSame.Travel.Carry(lOSame, new UWTravelTarget { Level = 1, TileX = 5, TileY = 6, HasHeading = true, Heading = 0x4000, Falls = true }, lOSeat);

            Check.Str("travel carry, the first game on its level: nothing built, no chain (E8d candidate 1); the heading before the place, the fall after the set-up",
                lOSeat.Take(), "5/6 strict, heading 16384, place 6/6, setup, drop");

            UWGameSession lOSecond = new UWGameSession(UWGameProfiles.Uw2, 8);

            lOSeat.Session = lOSecond;
            lOSecond.World.CurrentLevel = pOData.Levels[0];
            lOSecond.Travel.Carry(lOSecond, UWTravelTarget.Faded(0, 5, 6), lOSeat);

            string lsSame = lOSeat.Take();

            lOSecond.Travel.Carry(lOSecond, UWTravelTarget.Faded(2, 5, 6), lOSeat);

            Check.Str("travel carry, the second game: on its level only the search and the set-up | to another the carried chain, the level built, the schedules before the search (E8f), the music at the end",
                lsSame + " | " + lOSeat.Take(),
                "5/6 strict, place 6/6, setup | end fight, capture, chain, build 2, schedules, 5/6 strict, place 6/6, setup, music");

            // The Void's return to a bridge (UWTravelTarget.HasArrivalZPos): the height after the set-up, only on the square
            // asked for.
            UWTravelTarget lOBridge = UWTravelTarget.Faded(0, 5, 6);

            lOBridge.HasArrivalZPos = true;
            lOBridge.ArrivalZPos = 40;
            lOSeat.SearchKeepsSquare = true;
            lOSecond.Travel.Carry(lOSecond, lOBridge, lOSeat);

            string lsBridge = lOSeat.Take();

            lOSeat.SearchKeepsSquare = false;
            lOSecond.Travel.Carry(lOSecond, lOBridge, lOSeat);

            Check.Str("travel carry, an arrival height: raised after the set-up on the square asked for | none where the search moved him",
                lsBridge + " | " + lOSeat.Take(), "5/6 strict, place 5/6, setup, raise 40 | 5/6 strict, place 6/6, setup");

            lOSeat.HasRoom = false;

            bool lbDead = lOSecond.Travel.Carry(lOSecond, UWTravelTarget.Faded(2, 7, 8), lOSeat);
            string lsDead = lOSeat.Take();
            bool lbNowhere = lOSecond.Travel.Carry(lOSecond, UWTravelTarget.Faded(40, 7, 8), lOSeat);

            Check.Str("travel carry, no room: the strict search, the clearing one, the player put on the asked square (to die there), no set-up | a level the world has not: nothing",
                lbDead + " " + lsDead + " | " + lbNowhere + " " + lOSeat.Take(), "True 7/8 strict, 7/8 clearing, place 7/8 | False ");
        }

        /// <summary>The deferral and the fade as named steps (UWLevelTravel.RunPending, cleanup plan 2 E8c; D43, D44): a
        /// fading move waits for the black, is made at full black, and the fade ends after it; meanwhile a request is not
        /// taken. A seat that shows no black, and a move that does not fade, move at once. npp_func runs between the
        /// level's change and the search.</summary>
        private static void fCheckTravelPending(DataImport pOData)
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw2, 8);
            UWLevelTravel lOTravel = lOSession.Travel;
            FakeTravelSeat lOSeat = new FakeTravelSeat { Session = lOSession, Levels = new List<UWLevel>(pOData.Levels) };

            lOSession.World.CurrentLevel = pOData.Levels[0];
            lOTravel.RunPending(lOSession, lOSeat);

            Check.Str("travel pending: nothing waits, nothing happens", lOSeat.Take() + "|" + lOTravel.IsFading, "|False");

            lOTravel.Request(lOSession, new UWTravelTarget { Level = 2, TileX = 5, TileY = 6, Fade = true, AfterLevel = () => lOSeat.Asked.Add("npp_func") }, lOSeat);
            lOTravel.RunPending(lOSession, lOSeat);

            string lsOut = lOSeat.Take() + " " + lOTravel.IsFading + " " + lOTravel.HasPending + " level " + lOSession.World.CurrentLevel.LevelNumber;
            int liCount = lOTravel.Count;
            bool lbAsked = lOTravel.Request(lOSession, UWTravelTarget.Faded(3, 1, 1), lOSeat);

            lOTravel.RunPending(lOSession, lOSeat);
            lsOut += " | " + lbAsked + " " + (lOTravel.Count - liCount) + " " + lOTravel.HasPending + " [" + lOSeat.Take() + "]";
            lOSeat.AtBlack();
            lsOut += " | " + lOSeat.Take() + " " + lOTravel.IsFading;
            lOSeat.AtEnd();
            lsOut += " | " + lOTravel.IsFading;

            Check.Str("travel pending, a fading move: the black asked, fading, nothing moved | a request meanwhile not taken but counted, the stage idle | at the black the move, npp_func between the level and the search, still fading | at the end not",
                lsOut,
                "black True False level 1 | False 1 False [] | end fight, capture, chain, build 2, schedules, npp_func, 5/6 strict, place 6/6, setup, music True | False");

            lOSeat.CanShowBlack = false;
            lOTravel.Request(lOSession, UWTravelTarget.Faded(0, 7, 8), lOSeat);
            lOSeat.Take();
            lOTravel.RunPending(lOSession, lOSeat);

            string lsNoBlack = lOSeat.Take() + " " + lOTravel.IsFading;

            lOSeat.CanShowBlack = true;
            lOTravel.Request(lOSession, new UWTravelTarget { Level = 0, TileX = 9, TileY = 9 }, lOSeat);
            lOSeat.Take();
            lOTravel.RunPending(lOSession, lOSeat);

            // On the level the player is on the request's room test gave the square beside the asked one already; the
            // move searches again from there, as new_player_pos does from the square do_teleport wrote.
            Check.Str("travel pending: a seat that shows no black moves at once | a move that does not fade asks for none",
                lsNoBlack + " | " + lOSeat.Take() + " " + lOTravel.IsFading,
                "no black, 8/8 strict, place 9/8, setup False | 10/9 strict, place 11/9, setup False");

            lOSeat.BlackBusy = true;
            lOTravel.Request(lOSession, UWTravelTarget.Faded(0, 7, 8), lOSeat);
            lOSeat.Take();
            lOTravel.RunPending(lOSession, lOSeat);

            string lsBusy = "[" + lOSeat.Take() + "] " + lOTravel.HasPending + " " + lOTravel.IsFading;

            lOSeat.BlackBusy = false;
            lOTravel.RunPending(lOSession, lOSeat);
            lsBusy += " | " + lOSeat.Take() + " " + lOTravel.HasPending + " " + lOTravel.IsFading;
            lOSeat.AtBlack();
            lOSeat.AtEnd();
            lOSeat.Take();

            Check.Str("travel pending: a fading move waits while another black runs (the night's), then starts its own",
                lsBusy, "[] True False | black False True");

            UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 8);

            lOSeat.Session = lOFirst;
            lOFirst.World.CurrentLevel = pOData.Levels[0];
            lOFirst.Travel.Carry(lOFirst, UWTravelTarget.Faded(2, 5, 6), lOSeat);
            lOSeat.Take();
            lOFirst.Travel.Request(lOFirst, UWTravelTarget.Faded(1, 5, 6), lOSeat);
            lOFirst.Travel.RunPending(lOFirst, lOSeat);

            Check.Str("travel pending, the first game right after a move: its black asked (no lockout, E8d candidate 2)",
                "[" + lOSeat.Take() + "] " + lOFirst.Travel.HasPending + " " + lOFirst.Travel.IsFading + " level " + lOFirst.World.CurrentLevel.LevelNumber,
                "[black] False True level 2");
        }

        private static string fWays(UWTravelTarget pOTarget)
        {
            return pOTarget.Fade + " " + pOTarget.AtOnce + " " + pOTarget.NoRoomTest;
        }

        /// <summary>find_good_x_and_y (event/WORLDEV.C:76-167) on a made-up map: every tile open
        /// unless named, a tile fits when it is in the set of free tiles.</summary>
        /// <summary>BlockingTerrain (UWReachRules.IsBlockedByTerrain) on the level 1 channel of
        /// 2026-10-17: floor 9 at 46/5 and 48/5, water at floor 1 on 47/5 between.</summary>
        private static void fCheckReachTerrain()
        {
            System.Func<int, int, int> lfFloor = (piX, piY) => piX == 47 ? 1 : 9;
            System.Func<int, int, int> lfTerrain = (piX, piY) => piX == 47 ? 1 : 0;
            System.Func<int, int, int> lfNoBridge = (piX, piY) => -1;
            System.Func<int, int, int> lfBridge = (piX, piY) => piX == 47 ? 72 : -1;

            fExpectBool("reach: across the water channel from 46/5 is blocked",
                UWReachRules.IsBlockedByTerrain(46, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    lfFloor, lfTerrain, lfNoBridge), true);
            fExpectBool("reach: ... with the centre over the channel's tile nothing lies between",
                UWReachRules.IsBlockedByTerrain(47, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    lfFloor, lfTerrain, lfNoBridge), false);
            fExpectBool("reach: ... a bridge at the right height carries the line",
                UWReachRules.IsBlockedByTerrain(46, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    lfFloor, lfTerrain, lfBridge), false);
            fExpectBool("reach: ... Telekinesis is never blocked",
                UWReachRules.IsBlockedByTerrain(46, 5, 72, 48, 5, 72, UWReachRules.UnlimitedDistance, false,
                    lfFloor, lfTerrain, lfNoBridge), false);
            fExpectBool("reach: ... a thing on the player's own tile is never blocked",
                UWReachRules.IsBlockedByTerrain(48, 5, 72, 48, 5, 72, UWReachRules.UseDistanceSquared, false,
                    lfFloor, lfTerrain, lfNoBridge), false);
        }

        /// <summary>The one reach service (UWPlayerReach, cleanup plan 2 E7f): the measurement on the grid with the
        /// swimmer's lowering, what differs by game, and the take's refusal lines.</summary>
        private static void fCheckPlayerReach()
        {
            int liUse = UWReachRules.UseDistanceSquared;

            // The user's measurement of 2026-09-18 (UWReachRules): from 36/16 sub-tile 4 the sign at 37/16 sub-tile 7.
            fExpectBool("player reach: eleven eighths away is reached",
                UWPlayerReach.Measure(null, null, (36 << 3) + 4, (16 << 3) + 3, 40, (37 << 3) + 7, (16 << 3) + 4, 40, liUse, false, 0, true)
                    == UWPlayerReach.Result.Reached, true);
            fExpectBool("player reach: twelve eighths and one is out of range",
                UWPlayerReach.Measure(null, null, (36 << 3) + 3, (16 << 3) + 3, 40, (37 << 3) + 7, (16 << 3) + 4, 40, liUse, false, 0, true)
                    == UWPlayerReach.Result.OutOfRange, true);
            fExpectBool("player reach: thirteen steps below the feet is out of range",
                UWPlayerReach.Measure(null, null, 100, 100, 40, 100, 100, 27, liUse, false, 0, true) == UWPlayerReach.Result.OutOfRange, true);
            fExpectBool("player reach: ... the second game's swimmer reaches it",
                UWPlayerReach.Measure(null, null, 100, 100, 40, 100, 100, 27, liUse, false,
                    UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw2.Player, UWPlayerTerrainRules.SwimCounterOnEntering), true) == UWPlayerReach.Result.Reached, true);
            fExpectInt("player reach: the first game's swimmer reaches as anyone",
                UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw1.Player, UWPlayerTerrainRules.SwimCounterOnEntering), 0);
            fExpectInt("player reach: the second game's swim counter 0x60 lowers by its eighth",
                UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw2.Player, 0x60), 12);
            fExpectInt("player reach: ... not up to 0x50", UWPlayerReach.SwimLoweringOf(UWGameProfiles.Uw2.Player, UWReachRules.SwimLoweringFrom), 0);
            fExpectBool("player reach: no session, nothing is reached",
                UWPlayerReach.ForUse(null, 100, 100, 40, false) == UWPlayerReach.Result.OutOfRange, true);

            fExpectInt("player reach: a reached take has no refusal",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.Reached, UWGameProfiles.Uw1.Objects), -1);
            fExpectInt("player reach: out of range, the first game's 'That is too far away to take.'",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.OutOfRange, UWGameProfiles.Uw1.Objects), UWReachRules.TooFarToTakeMessage);
            fExpectInt("player reach: past the terrain, the first game's 'You cannot reach that.'",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.Blocked, UWGameProfiles.Uw1.Objects), UWReachRules.CannotReachMessage);
            fExpectInt("player reach: out of range, the second game's line",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.OutOfRange, UWGameProfiles.Uw2.Objects), 0x6B);
            fExpectInt("player reach: past the terrain, the second game's line",
                UWPlayerReach.TakeRefusalString(UWPlayerReach.Result.Blocked, UWGameProfiles.Uw2.Objects), 0x6C);
        }

        private static void fCheckArrival(DataImport pOData)
        {
            Dictionary<int, UWTile.TileTypeEnum> lOTypes = new Dictionary<int, UWTile.TileTypeEnum>();
            HashSet<int> lOFree = new HashSet<int>();
            List<string> lOTried = new List<string>();

            System.Func<int, int, UWTile.TileTypeEnum> lfType = (piX, piY) =>
                lOTypes.TryGetValue((piX << 8) | piY, out UWTile.TileTypeEnum leType) ? leType : UWTile.TileTypeEnum.open;
            System.Func<int, int, bool> lfFits = (piX, piY) =>
            {
                lOTried.Add(piX + "/" + piY);

                return lOFree.Contains((piX << 8) | piY);
            };

            int liX;
            int liY;

            lOFree.Add((20 << 8) | 20);
            fExpectBool("arrival: a target with room is taken",
                UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY) && liX == 20 && liY == 20, true);

            lOFree.Clear();
            lOFree.Add((20 << 8) | 21);
            lOFree.Add((19 << 8) | 20);
            lOTried.Clear();
            UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY);
            Check.Str("arrival: the first ring in the order -x, -y, +x, +y", liX + "/" + liY + " after " + string.Join(" ", lOTried),
                "19/20 after 20/20 19/20");

            lOFree.Clear();
            lOFree.Add((21 << 8) | 20);
            lOTypes[(20 << 8) | 20] = UWTile.TileTypeEnum.diagonal_ne;
            lOTried.Clear();
            UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY);
            Check.Str("arrival: a diagonal passes on only through its open sides (NE: +x, +y)",
                liX + "/" + liY + " after " + string.Join(" ", lOTried), "21/20 after 20/20 21/20");

            lOTypes.Clear();
            lOFree.Clear();
            lOFree.Add((25 << 8) | 20);
            fExpectBool("arrival: five tiles to the high side are inside the box",
                UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY), true);

            lOFree.Clear();
            lOFree.Add((26 << 8) | 20);
            fExpectBool("arrival: six are not", UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY), false);

            lOFree.Clear();
            lOFree.Add((16 << 8) | 20);
            fExpectBool("arrival: four to the low side are inside",
                UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY), true);

            lOFree.Clear();
            lOFree.Add((15 << 8) | 20);
            fExpectBool("arrival: five are not", UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY), false);

            lOFree.Clear();
            lOFree.Add((0 << 8) | 2);
            fExpectBool("arrival: the box never reaches column 0", UWArrivalRules.FindGoodXAndY(2, 2, lfType, lfFits, null, out liX, out liY), false);

            lOFree.Clear();
            lOTypes[(21 << 8) | 20] = UWTile.TileTypeEnum.solid;
            lOFree.Add((22 << 8) | 20);
            lOTried.Clear();
            UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, null, out liX, out liY);
            fExpectBool("arrival: a wall is tried but passes nothing on (22/20 is reached round it)",
                liX == 22 && liY == 20 && lOTried.Contains("21/20"), true);

            lOTypes.Clear();
            lOFree.Clear();
            List<string> lOCleared = new List<string>();
            fExpectBool("arrival: the second pass clears each tile before it asks",
                UWArrivalRules.FindGoodXAndY(20, 20, lfType, lfFits, (piX, piY) =>
                {
                    lOCleared.Add(piX + "/" + piY);
                    lOFree.Add((piX << 8) | piY);
                }, out liX, out liY) && liX == 20 && liY == 20 && lOCleared.Count == 1, true);

            UWTile lOTile = new UWTile(0, (5u << 4) | (uint)UWTile.TileTypeEnum.open, new ushort[64]);

            fExpectInt("arrival: asked at the floor, height 5 is z 40", UWArrivalRules.GetTestZ(lOTile), 40);

            lOTile.TileType = UWTile.TileTypeEnum.slope_e;
            fExpectInt("arrival: on a slope half a step higher", UWArrivalRules.GetTestZ(lOTile), 44);

            // can_place on the small map of the motion checks (open, floor 2): free, then with a
            // goblin standing on the tile.
            FakeMotionWorld lOWorld = new FakeMotionWorld();
            UWMotionCore lOCore = new UWMotionCore(lOWorld, pOData.CommonObjectProperties);
            UWTile lOFloorTwo = new UWTile(0, (2u << 4) | (uint)UWTile.TileTypeEnum.open, new ushort[64]);

            fExpectBool("arrival: the adventurer fits on an empty tile",
                UWArrivalRules.AdventurerFits(lOCore, lOFloorTwo, 10, 10), true);

            lOWorld.AddBody(10, 10, new UWMotionBody { Index = 5, ItemId = 0x40, XPos = 4, YPos = 4, ZPos = 16,
                IsMobile = true, IsCreature = true });
            fExpectBool("arrival: ... not with a creature standing there",
                UWArrivalRules.AdventurerFits(lOCore, lOFloorTwo, 10, 10), false);
            fExpectBool("arrival: ... but on the tile beside it",
                UWArrivalRules.AdventurerFits(lOCore, lOFloorTwo, 12, 10), true);

            fExpectBool("arrival: the clearing takes a creature",
                UWArrivalRules.IsClearedForArrival(new UWNpc(0x40), pOData.CommonObjectProperties), true);

            int liTall = -1;
            int liFlat = -1;

            for (int liId = 0; liId < 0x200 && (liTall < 0 || liFlat < 0); liId++)
            {
                if (!pOData.CommonObjectProperties.TryGet(liId, out UWCommonObjectProperties.Entry lOEntry))
                    continue;

                if (lOEntry.Height != 0 && liTall < 0)
                    liTall = liId;
                else if (lOEntry.Height == 0 && liFlat < 0)
                    liFlat = liId;
            }

            fExpectBool("arrival: ... a thing with a height",
                liTall >= 0 && UWArrivalRules.IsClearedForArrival(new UWObject((ushort)liTall), pOData.CommonObjectProperties), true);
            fExpectBool("arrival: ... but not a flat one",
                liFlat >= 0 && !UWArrivalRules.IsClearedForArrival(new UWObject((ushort)liFlat), pOData.CommonObjectProperties), true);
        }

        /// <summary>parse_effect's swimming branch (motion/PLAYMOVE.C:527-544).</summary>
        private static void fCheckSwimView()
        {
            fExpectInt("swim view: amplitude at full speed", UWSwimViewRules.GetAmplitude(100f, 100f), 5);
            fExpectInt("swim view: ... at three quarters", UWSwimViewRules.GetAmplitude(75f, 100f), 3);
            fExpectInt("swim view: ... at half speed the floor of 1", UWSwimViewRules.GetAmplitude(50f, 100f), 1);
            fExpectInt("swim view: ... faster than full counts as full", UWSwimViewRules.GetAmplitude(150f, 100f), 5);

            RecordingRandom lORandom = new RecordingRandom(127, 0);
            UWSwimViewRules.Offsets lOView = UWSwimViewRules.GetOriginal(0x60, 0x40, 100f, 100f, false, lORandom.Next);

            Check.Str("swim view: full speed, phase 4: height, bank, heading, pitch [draws]",
                lOView.HeightEighths + " " + lOView.Bank + " " + lOView.Heading + " " + lOView.Pitch
                    + " [" + string.Join(" ", lORandom.Ranges) + "]",
                "20 0 315 -320 [128 128]");

            lORandom = new RecordingRandom(0, 64, 64);
            lOView = UWSwimViewRules.GetOriginal(0x60, 0, 0f, 100f, true, lORandom.Next);

            Check.Str("swim view: standing, phase 0: the bank drawn first, amplitude 1",
                lOView.HeightEighths + " " + lOView.Bank + " " + lOView.Heading + " " + lOView.Pitch
                    + " [" + string.Join(" ", lORandom.Ranges) + "]",
                "-4 -256 0 0 [512 128 128]");

            lORandom = new RecordingRandom(5);
            lOView = UWSwimViewRules.GetOriginal(0x50, 0x80, 100f, 100f, false, lORandom.Next);

            Check.Str("swim view: at a counter of 0x50 nothing moves and nothing is drawn",
                lOView.HeightEighths + " " + lOView.Bank + " " + lOView.Heading + " " + lOView.Pitch
                    + " [" + string.Join(" ", lORandom.Ranges) + "]",
                "0 0 0 0 []");

            lOView = UWSwimViewRules.GetOriginal(0x60, 0x80, 100f, 100f, false, new RecordingRandom(64, 64).Next);
            fExpectInt("swim view: full speed, phase 8: the bank 5 * 4 << 6", lOView.Bank, 1280);
        }

        /// <summary>ManageDungeonMap and DetermineBetterHit (ui/AUTOMAP.C:376-547), with every
        /// character four pixels wide.</summary>
        private static void fCheckMapNotes()
        {
            System.Func<string, int> lfWidth = psText => psText.Length * 4;
            string lsText;

            fExpectBool("map notes: 99 on the page, one more may start", UWMapNoteRules.CanAddNote(99), true);
            fExpectBool("map notes: 100 fill the page", UWMapNoteRules.CanAddNote(100), false);
            fExpectBool("map notes: 'z' (0x7A) is taken, upper-cased",
                UWMapNoteRules.TryAppend("A", 'z', 10, lfWidth, out lsText) && lsText == "AZ", true);
            fExpectBool("map notes: '{' (0x7B) is not", UWMapNoteRules.TryAppend("A", '{', 10, lfWidth, out lsText), false);
            fExpectBool("map notes: '~' is not", UWMapNoteRules.TryAppend("A", '~', 10, lfWidth, out lsText), false);
            fExpectBool("map notes: a control code is not", UWMapNoteRules.TryAppend("A", '\t', 10, lfWidth, out lsText), false);
            fExpectBool("map notes: ending exactly on x 0x13B fits",
                UWMapNoteRules.TryAppend("AB", 'C', UWMapNoteRules.RightEdge - 12, lfWidth, out lsText), true);
            fExpectBool("map notes: one pixel further does not",
                UWMapNoteRules.TryAppend("AB", 'C', UWMapNoteRules.RightEdge - 11, lfWidth, out lsText), false);
            fExpectBool("map notes: the 46th character fits",
                UWMapNoteRules.TryAppend(new string('A', 45), 'B', 0, psText => 0, out lsText), true);
            fExpectBool("map notes: the 47th does not",
                UWMapNoteRules.TryAppend(new string('A', 46), 'B', 0, psText => 0, out lsText), false);

            // Two overlapping notes, both under the pointer at (20, 100): their middles are at
            // y 98 and 99 (two below the top), at x 24 and 30.
            List<UWLevel.MapNote> lONotes = new List<UWLevel.MapNote>
            {
                new UWLevel.MapNote { Text = "AB", X = 20, Y = 100 },
                new UWLevel.MapNote { Text = "ABCDE", X = 20, Y = 101 }
            };

            fExpectInt("map notes: the eraser takes the vertically nearer middle (the later note)",
                UWMapNoteRules.FindNoteToErase(lONotes, 20, 100, lfWidth), 1);

            lONotes[1] = new UWLevel.MapNote { Text = "A", X = 18, Y = 97 };
            fExpectInt("map notes: farther vertically but nearer horizontally wins too (DetermineBetterHit)",
                UWMapNoteRules.FindNoteToErase(lONotes, 20, 97, lfWidth), 1);

            lONotes[1] = new UWLevel.MapNote { Text = "ABCDEFGH", X = 20, Y = 100 };
            fExpectInt("map notes: equal vertically and farther horizontally keeps the first",
                UWMapNoteRules.FindNoteToErase(lONotes, 20, 98, lfWidth), 0);
            fExpectInt("map notes: below a note's five rows nothing is hit",
                UWMapNoteRules.FindNoteToErase(lONotes, 20, 94, lfWidth), -1);
        }

        /// <summary>print_info (ui/INTERACT.C:130), great_advance and report_advance
        /// (game/SKILLS.C:230, 255), print_path_to (sys/MISCUTIL.C:108).</summary>
        private static void fCheckFullStops(DataImport pOData)
        {
            Check.Str("full stop: the compass time", UWStatusReport.GetTimeLine(pOData, 0), "You guess that it is currently night.");
            Check.Str("full stop: a skill mantra", UWShrineRules.GetAdvancedGreatlyLine(pOData, 3), "You have advanced greatly in Sword.");
            Check.Str("full stop: a group mantra",
                UWShrineRules.GetAdvancedLine(pOData, new List<string> { "Sword", "Axe", "Mace" }), "You have advanced in Sword, Axe and Mace.");
            Check.Str("full stop: Detect Monsters", UWMiscSpellRules.GetDetectionLine(pOData.GetGeneralMessage, 2, 3),
                "You detect a few creatures to the East.");
        }
    }
}
