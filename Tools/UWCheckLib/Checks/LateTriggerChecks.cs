using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The late triggers' step of the game tick - nothing without the flights' world or the
    /// scene's hosts; in the second game the plates follow the player (a change of square runs MoverMoved as by the player)
    /// and the timers take their animation steps on the game clock (one per 0x40 ticks, the first call only starts the
    /// count); the first game has neither.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private sealed class LateTriggerStub : IUWLateTriggerHost
        {
            public readonly List<string> Log = new List<string>();

            public IUWTrapHost Trap;

            public IUWSpellHost RuneSpells => null;

            public IUWTrapHost ByPlayer()
            {
                Log.Add("by player");

                return Trap;
            }

            public IUWTrapHost PlayerMoves()
            {
                Log.Add("player moves");

                return Trap;
            }

            public IUWTrapHost ByCreature(UWCreatureActor actor)
            {
                Log.Add("by creature");

                return Trap;
            }

            public IUWTrapHost ByMover(UWCreatureActor actor, int thing)
            {
                Log.Add("by mover");

                return Trap;
            }

            public UWTilePos RoamingEyeTile => UWSpot.Nowhere.Tile;
        }

        private void CheckLateTriggers(DataImport data)
        {
            if (data == null)
                return;

            UWGameSession before = Session;

            try
            {
                foreach (IUWGameProfile game in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    UWGameSession session = new UWGameSession(game, 1);
                    UWLevel level = new UWLevel(0) { TileData = OpenMap() };
                    FakeTrapHost trap = new FakeTrapHost(_context, data, 0);
                    FakeWorld world = trap.Fake;
                    LateTriggerStub triggers = new LateTriggerStub { Trap = trap };
                    List<string> seen = new List<string>();

                    Session = session;
                    world.Level = level;
                    world.Body.Feet = new UWSpot(new UWTilePos(20, 20), 4, 4, 16);
                    world.Body.Floor = world.Body.Feet;

                    TickStub tick = new TickStub { World = world, Session = session };

                    void Frame(string what)
                    {
                        triggers.Log.Clear();
                        session.BeginFrame(new UWFrameInput(0.125, false, false));
                        session.StepScheduler();
                        session.StepLateTriggers();

                        UWLateTriggerReport report = session.LastLateTriggers;

                        seen.Add(what + " " + (report.Plates ? "plates" : "-") + "/" + report.TimerSteps + (report.TimersRan ? " ran" : "")
                            + (triggers.Log.Count > 0 ? " [" + string.Join(", ", triggers.Log) + "]" : ""));
                    }

                    Frame("no-flights");
                    // The session's motion on the level.
                    session.World.EnterLevel(session.World.LevelIndex, level);
                    session.World.MakeMotion(data);
                    tick.LateTriggers = triggers;
                    Frame("first");
                    Frame("second");
                    world.Body.Feet = new UWSpot(new UWTilePos(21, 20), 4, 4, 16);
                    Frame("moved");

                    Check.Str("late triggers, " + game.Game + ": the plates and the timers' steps per frame, the hosts asked",
                        string.Join(", ", seen), game.Game == UWGame.Uw2
                            ? "no-flights -/0, first plates/0, second plates/0, moved plates/1 ran [by player, by player]"
                            : "no-flights -/0, first -/0, second -/0, moved -/0");
                }
            }
            finally
            {
                Session = before;
            }
        }
    }
}
