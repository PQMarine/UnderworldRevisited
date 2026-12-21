using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Phase E step E4-8 (2026-12-07): the late triggers' step of the game tick - nothing without the flights' world or the
    /// scene's hosts; in the second game the plates follow the player (a change of square runs MoverMoved as by the player)
    /// and the timers take their animation steps on the game clock (one per 0x40 ticks, the first call only starts the
    /// count); the first game has neither.
    /// </summary>
    public static partial class SelfChecks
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

            public IUWTrapHost ByCreature(UWCreatureActor pOActor)
            {
                Log.Add("by creature");

                return Trap;
            }

            public IUWTrapHost ByMover(UWCreatureActor pOActor, int piThing)
            {
                Log.Add("by mover");

                return Trap;
            }

            public UWTilePos RoamingEyeTile => UWSpot.Nowhere.Tile;
        }

        private static void fCheckLateTriggers(DataImport pOData)
        {
            if (pOData == null)
                return;

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (IUWGameProfile lOGame in new IUWGameProfile[] { UWGameProfiles.Uw1, UWGameProfiles.Uw2 })
                {
                    UWGameSession lOSession = new UWGameSession(lOGame, 1);
                    UWLevel lOLevel = new UWLevel(0) { TileData = fOpenMap() };
                    FakeTrapHost lOTrap = new FakeTrapHost(pOData, 0);
                    FakeWorld lOWorld = lOTrap.Fake;
                    LateTriggerStub lOTriggers = new LateTriggerStub { Trap = lOTrap };
                    List<string> lOSeen = new List<string>();

                    UWGameSession.MakeCurrent(lOSession);
                    lOWorld.Level = lOLevel;
                    lOWorld.Body.Feet = new UWSpot(new UWTilePos(20, 20), 4, 4, 16);
                    lOWorld.Body.Floor = lOWorld.Body.Feet;

                    TickHostStub lOHost = new TickHostStub { World = lOWorld, Session = lOSession };

                    void Frame(string psWhat)
                    {
                        lOTriggers.Log.Clear();
                        lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
                        lOSession.StepScheduler(lOHost);
                        lOSession.StepLateTriggers(lOHost);

                        UWLateTriggerReport lOReport = lOSession.LastLateTriggers;

                        lOSeen.Add(psWhat + " " + (lOReport.Plates ? "plates" : "-") + "/" + lOReport.TimerSteps + (lOReport.TimersRan ? " ran" : "")
                            + (lOTriggers.Log.Count > 0 ? " [" + string.Join(", ", lOTriggers.Log) + "]" : ""));
                    }

                    Frame("no-flights");
                    // The session's motion on the level (G-f3b; the scene's mobile world through the tick host until then).
                    lOSession.World.EnterLevel(lOSession.World.LevelIndex, lOLevel);
                    lOSession.World.MakeMotion(lOSession, pOData);
                    Frame("no-hosts");
                    lOHost.LateTriggers = lOTriggers;
                    Frame("first");
                    Frame("second");
                    lOWorld.Body.Feet = new UWSpot(new UWTilePos(21, 20), 4, 4, 16);
                    Frame("moved");

                    Check.Str("late triggers, " + lOGame.Game + ": the plates and the timers' steps per frame, the hosts asked",
                        string.Join(", ", lOSeen), lOGame.Game == UWGame.Uw2
                            ? "no-flights -/0, no-hosts -/0, first plates/0, second plates/0, moved plates/1 ran [by player, by player]"
                            : "no-flights -/0, no-hosts -/0, first -/0, second -/0, moved -/0");
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }
    }
}
