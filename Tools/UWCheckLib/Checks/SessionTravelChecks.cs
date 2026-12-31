using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE TRAVEL, THE TRAPS AND THE SCHEDULES ON THE SESSION: a new
    /// character of the first game changes level at once over the session's travel seat (UWSessionTravelSeat) with no
    /// picture - built, placed on the arrival tile, carrying as many things - and back; a teleport trap of the real level
    /// fired through the session's trap host (UWSessionTraps) asks for a faded move, which the next frame starts and the
    /// view's black, stepped by hand, carries out with the clock held only meanwhile. The second game's schedules run over
    /// the session's host (UWSessionScheduleHost). No port is registered but where the travel's pictures are checked.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionTravel(CheckContext context)
        {
            Check.Group("Session travel (G-f4b: the travel seat, the trap hosts and the schedules on the session; G-f4c-1: the "
                + "sequence, the night and the seats without a scene)");

            UWGameSession before = Session;

            try
            {
                CheckSequence();

                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    CheckTravelUw1(context.DataPath);
                    CheckNightUw1(context.DataPath);
                }
                else
                    Check.Pass("session travel: the first game", "no data here: skipped");

                if (context.Uw2DataPath != null)
                    CheckSchedulesUw2(context.Uw2DataPath);
                else
                    Check.Pass("session travel: the second game's schedules", "no second game here: skipped");
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The session's sequence: playing until ended, its continuation once, the port's picture gone first; a
        /// sequence asked while one plays takes its place, and the end of the picture before is no longer heard.</summary>
        private static void CheckSequence()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionSequence sequence = session.Sequence;
            List<string> seen = new List<string>();
            HeldSequencePort port = new HeldSequencePort(seen);

            session.Ports.Sequence = port;
            sequence.Play(0x102, () => seen.Add("first's then"));

            Action firstsEnd = port.Ended;

            sequence.Play(0x103, () => seen.Add("second's then"));
            firstsEnd();
            seen.Add("playing " + sequence.IsPlaying + " " + sequence.Cutscene);
            port.Ended();
            port.Ended();
            sequence.End();
            seen.Add("playing " + sequence.IsPlaying);

            Check.Str("session travel: the session's sequence plays until its picture ends, the picture gone before the "
                + "continuation, once; a second takes the first's place", string.Join(" | ", seen),
                "show 258 | show 259 | playing True 259 | stop 259 | second's then | playing False");

            port.CanShow = false;
            session.Ports.Presentation = new LoggingPresentation();
            Check.Str("session travel: a trap's cutscene is not played where none can be shown, and is the session's without a port",
                session.Presentation.PlayCutscene(5) + " " + sequence.IsPlaying + " | " + WithoutSequencePort(session), "False False | True True 5");
        }

        private static string WithoutSequencePort(UWGameSession session)
        {
            session.Ports.Sequence = null;

            return session.Presentation.PlayCutscene(5) + " " + session.Sequence.IsPlaying + " " + session.Sequence.Cutscene;
        }

        /// <summary>The cutscene's port that writes each call; the check ends the picture.</summary>
        private sealed class HeldSequencePort : IUWSequencePort
        {
            private readonly List<string> _log;

            public HeldSequencePort(List<string> log)
            {
                _log = log;
            }

            public bool CanShow { get; set; } = true;

            public Action Ended { get; private set; }

            public void Show(int cutscene, Action ended)
            {
                _log.Add("show " + cutscene);
                Ended = ended;
            }

            public void Stop(int cutscene) => _log.Add("stop " + cutscene);
        }

        /// <summary>The level's port that writes down what it was asked.</summary>
        private sealed class LevelPortLog : IUWLevelPort
        {
            private readonly List<string> _log;

            public LevelPortLog(List<string> log)
            {
                _log = log;
            }

            public void Entered() => _log.Add("entered");

            public void Draw() => _log.Add("draw");

            public void LevelBuilt() => _log.Add("built");

            public void PlayerMoved() => _log.Add("player");

            public void LevelMusic() => _log.Add("music");

            public void NightMusic() => _log.Add("night music");

            public void EndUseOn() => _log.Add("end use-on");
        }

        /// <summary>A night on the ground without a scene: the session's seat and lines, silent; the night runs.</summary>
        private void CheckNightUw1(string data)
        {
            DataImport dataImport = new DataImport(data, null, null, UWGameProfiles.Uw1);
            UWGameSession session = dataImport.Session;

            Session = session;
            session.PlayerState.Record.Replace(UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Night" }), true);
            session.Start.StartFirstGame(dataImport);

            bool slept = session.Sleep.Night(false, false, false);

            Check.Str("session travel: uw1 a night on the ground without a scene runs on the session's seat",
                (session.World.SleepSeat is UWSessionSleepSeat) + " " + slept, "True True");
        }

        private void CheckTravelUw1(string data)
        {
            DataImport dataImport = new DataImport(data, null, null, UWGameProfiles.Uw1);
            UWGameSession session = dataImport.Session;

            Session = session;
            session.PlayerState.Record.Replace(UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Travel" }), true);
            session.Start.StartFirstGame(dataImport);

            List<string> pictures = new List<string>();

            session.Ports.Level = new LevelPortLog(pictures);

            UWTilePos start = PlayerTile(session);

            // Something to carry: a weapon lying on level 1 handed to him (the backpack).
            UWObject weapon = FirstLying(session.World.CurrentLevel, id => id < 0x40);

            if (weapon != null && session.PlayerState.Inventory != null)
                session.PlayerState.Inventory.GiveToPlayer(weapon, true);

            int carried = session.World.CarriedObjectCount();
            int roots = session.PlayerState.Inventory != null ? session.PlayerState.Inventory.CarriedRoots().Count : -1;

            // The stairs of level 1 to level 2 (35/20), at once.
            bool moved = session.World.LevelWorld.Travel(UWTravelTarget.Now(2, 35, 20));
            UWTilePos there = PlayerTile(session);

            Check.Str("session travel: uw1 a move at once to level 2 without a picture: moved, level, built",
                moved + " " + (session.World.LevelIndex + 1) + " " + session.World.IsLevelBuilt, "True 2 True");
            Check.Bool("session travel: uw1 the player stands on the arrival tile (35/20, or the nearest with room) of level 2",
                Math.Abs(there.X - 35) <= 4 && Math.Abs(there.Y - 20) <= 4
                && session.World.CurrentLevel.GetTile(there.X, there.Y).TileType != UWTile.TileTypeEnum.solid, true);
            Check.Str("session travel: uw1 he carries as many things (roots, objects with contents)",
                (session.PlayerState.Inventory != null ? session.PlayerState.Inventory.CarriedRoots().Count : -1) + " "
                + session.World.CarriedObjectCount(), roots + " " + carried);

            session.World.LevelWorld.Travel(UWTravelTarget.Now(1, start.X, start.Y));

            Check.Str("session travel: uw1 and back to level 1 on his start tile",
                (session.World.LevelIndex + 1) + " " + PlayerTile(session).X + "/" + PlayerTile(session).Y,
                "1 " + start.X + "/" + start.Y);

            // A teleport of the real data (the first level that has one behind a move trigger), set off by the player
            // through the session's host on its level.
            UWObject trap = null;
            UWObject trigger = null;
            int trapLevel = -1;

            for (int level = 0; level < dataImport.Session.World.Levels.Count && trap == null; level++)
            {
                List<UWObject> list = dataImport.Session.World.Levels[level] != null ? dataImport.Session.World.Levels[level].Masterlist : null;

                for (int i = 0; list != null && i < list.Count && trap == null; i++)
                {
                    UWObject obj = list[i];
                    UWObject linked = obj != null && session.Game.Traps.IsMoveTrigger(obj.ID) && obj.Link != 0
                        && obj.Link < list.Count ? list[obj.Link] : null;

                    if (linked != null && linked.ID == UWTrapRules.TeleportTrapId && IsLying(dataImport.Session.World.Levels[level], obj))
                    {
                        trigger = obj;
                        trap = linked;
                        trapLevel = level;
                    }
                }
            }

            if (trap == null)
            {
                Check.Pass("session travel: uw1 a teleport trap", "none found: skipped");

                return;
            }

            int targetLevel = trap.ZPos == 0 ? trapLevel : trap.ZPos - 1;

            if (trapLevel != session.World.LevelIndex)
                session.World.LevelWorld.Travel(UWTravelTarget.Now(trapLevel + 1, trigger.TileX, trigger.TileY));

            IUWTrapHost host = session.World.Traps.ThroughChannel();
            bool fired = session.Game.Traps.FireMoveTrigger(session, trigger, host);

            Check.Str("session travel: uw1 a teleport trap fired through the session's host asks for a faded move",
                fired + " " + session.Travel.HasPending, "True True");

            session.BeginFrame(new UWFrameInput(0.125, false, false));
            bool started = session.StepNewPlayerPos();
            bool held = session.Program.ClockHolds.IsHeldBy(UWClockHolds.TravelHold);
            int steps = 0;

            while ((session.Black.IsBusy || session.Program.ClockHolds.IsHeldBy(UWClockHolds.TravelHold)) && steps < 400)
            {
                session.Black.Step(0.05);
                steps++;
            }

            UWTilePos arrived = PlayerTile(session);

            Check.Str("session travel: uw1 the next frame starts it, the clock held through the black, released at its end",
                started + " " + held + " " + session.Program.ClockHolds.IsHeldBy(UWClockHolds.TravelHold) + " " + session.Travel.HasPending,
                "True True False False");
            Check.Bool("session travel: uw1 the teleport of level " + (trapLevel + 1) + " puts him at the trap's tile ("
                + trap.Quality + "/" + trap.Owner + ", or the nearest with room) on level " + (targetLevel + 1) + ": "
                + (session.World.LevelIndex + 1) + " " + arrived.X + "/" + arrived.Y,
                session.World.LevelIndex == targetLevel && Math.Abs(arrived.X - trap.Quality) <= 4 && Math.Abs(arrived.Y - trap.Owner) <= 4, true);

            Check.Bool("session travel: uw1 the port draws each level change once: the use-on mode ended, the level entered and drawn, "
                + "refreshed, the player in his place, the music (" + string.Join(", ", pictures) + ")",
                string.Join(" ", pictures).Contains("entered draw built") && pictures.Contains("end use-on") && pictures.Contains("player")
                && pictures.FindAll(line => line == "entered").Count == pictures.FindAll(line => line == "built").Count, true);
            session.Ports.Level = null;

            int before = session.World.LevelIndex;
            bool hosts = session.World.Traps.Hosts != null && session.World.Traps.IntoScroll(UWTrapRules.Setter.Player) != null;
            bool movedUnseated = session.World.LevelWorld.Travel(UWTravelTarget.Now(2, 35, 20));

            Check.Str("session travel: uw1 without a port the session makes its trap hosts (silent lines) and carries a move "
                + "out (G-f4c-1)", hosts + " " + movedUnseated + " level " + (session.World.LevelIndex + 1),
                "True True level 2");

            session.World.LevelWorld.Travel(UWTravelTarget.Now(before + 1, 35, 20));
        }

        private void CheckSchedulesUw2(string data)
        {
            DataImport dataImport = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWGameSession session = dataImport.Session;

            Session = session;
            session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Schedules" });
            session.Start.StartSecondGame(dataImport);

            UWSessionScheduleHost host = session.SchedulesUw2.Host();
            UWScheduleBookUw2 book = session.SchedulesUw2.Book();

            Check.Str("session travel: uw2 the session's schedule host: made, its level, its trap host without a port too "
                + "(G-f4c-1)", (host != null) + " " + (host != null ? host.LevelNumber : -1) + " " + (host != null && host.Traps != null),
                "True " + (session.World.LevelIndex + 1) + " True");

            if (book == null || host == null)
            {
                Check.Pass("session travel: uw2 the schedules", "no schedule file: skipped");

                return;
            }

            Check.Int("session travel: uw2 every schedule runs over the session's host (Sched_SetAllClocks, no error)",
                Session.ScheduleRulesUw2.SetAllClocks(book, session.SchedulesUw2.Host()), 0);
            Check.Bool("session travel: uw2 the schedules' trap host is the session's, by nobody",
                session.SchedulesUw2.Host().Traps is UWSessionTrapHost && session.SchedulesUw2.Host().Traps.Firing.ByThing, true);

            Check.Bool("session travel: uw2 no host in the first game", new UWGameSession(UWGameProfiles.Uw1, 1).SchedulesUw2.Host() == null, true);
        }

        /// <summary>The first object lying on a tile of the level whose id passes the test.</summary>
        private static UWObject FirstLying(UWLevel level, Func<int, bool> id)
        {
            for (int y = 0; level != null && y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj != null && id(obj.ID))
                            return obj;
                    }
                }
            }

            return null;
        }

        /// <summary>Whether the object lies in its tile's list (not in a container or a chain).</summary>
        private static bool IsLying(UWLevel level, UWObject obj)
        {
            UWTile tile = level.GetTile(obj.TileX, obj.TileY);

            return tile != null && tile.ObjectsInTile != null && tile.ObjectsInTile.Contains(obj);
        }

        private static UWTilePos PlayerTile(UWGameSession session)
        {
            UWPlayerMotion motion = session.PlayerState.Motion;

            return motion != null ? new UWTilePos((motion.Params.X >> 8) & 0x3F, (motion.Params.Y >> 8) & 0x3F) : new UWTilePos(-1, -1);
        }
    }
}
