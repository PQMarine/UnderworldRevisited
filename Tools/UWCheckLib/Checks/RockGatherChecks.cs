using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Phase E step E4-7b (2026-12-07): the glowing rocks' step of the game tick - a rock on the player's tile or a
    /// neighbour that the moving player touches joins the carried one and leaves the world; a still player gathers only a
    /// rock that came near him since the last step (dropped under him); no carried rock, a rock above the body or two tiles
    /// away stays. The first game's rule (a first game's session), on the COMOBJ table at hand.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckRockGather(DataImport pOData)
        {
            if (pOData == null)
                return;

            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
                FakeMotionWorld lOMotionWorld = new FakeMotionWorld();

                lOMotionWorld.Paint(1, 1, 30, 30, 1, 2, 0);

                UWPlayerMotion lOMotion = new UWPlayerMotion(lOMotionWorld, pOData.CommonObjectProperties);
                FakeWorld lOWorld = new FakeWorld { Level = new UWLevel(0) { TileData = fOpenMap() }, Data = pOData, RemovesFromTiles = true };
                UWInventoryModel lOInventory = new UWInventoryModel(() => pOData, () => null);
                UWObject lOCarried = new UWObject(UWGlowingRockRules.GlowingRockId) { Quantity = 3 };
                TickHostStub lOHost = new TickHostStub { World = lOWorld, Session = lOSession };
                List<string> lOSeen = new List<string>();

                UWPlayerVitals lOVitals = fWoundedVitals(new FakeVitalsHost());

                UWGameSession.MakeCurrent(lOSession);
                lOSession.PlayerState.TakeVitals(lOVitals, null);
                lOSession.PlayerState.TakeMotion(lOMotion);
                lOSession.PlayerState.TakeInventory(lOInventory);
                lOInventory.Backpack[0] = lOCarried;

                UWObject Rock(int piTileX, int piTileY, int piAbove, int piQuantity)
                {
                    UWObject lORock = new UWObject(UWGlowingRockRules.GlowingRockId)
                    {
                        TileX = piTileX, TileY = piTileY, XPos = 4, YPos = 4, ZPos = lOMotion.FeetZPos + piAbove, Quantity = (ushort)piQuantity
                    };

                    lOWorld.Level.GetTile(piTileX, piTileY).ObjectsInTile.Add(lORock);

                    return lORock;
                }

                void Frame(string psWhat)
                {
                    lOSession.BeginFrame(new UWFrameInput(0.125, false, false));
                    lOSession.StepRockGather(lOHost);
                    lOSeen.Add(psWhat + " " + lOSession.RocksGathered.Count);
                }

                void Nudge()
                {
                    lOMotion.PlaceAt(lOMotion.Params.X + 8, lOMotion.Params.Y, lOMotion.Params.Z, 0);
                }

                lOMotion.PlaceInTile(20, 20);
                Frame("far");
                Frame("still");
                Rock(20, 20, 0, 2);
                Frame("dropped-under-still");
                Frame("still-again");
                Rock(10, 10, 0, 4);
                Rock(12, 10, 0, 8);
                lOMotion.PlaceInTile(10, 10);
                Frame("walked-onto");
                lOInventory.Backpack[0] = null;
                Rock(10, 10, 0, 16);
                Nudge();
                Frame("none-carried");
                lOInventory.Backpack[0] = lOCarried;
                // No player in the session (G-f3a: its vitals; the scene's UWCharacter until then).
                lOSession.PlayerState.TakeVitals(null, null);
                Nudge();
                Frame("no-character");
                lOSession.PlayerState.TakeVitals(lOVitals, null);
                Nudge();
                Frame("character-back");
                Rock(10, 10, 40, 32);
                Nudge();
                Frame("one-above");

                Check.Str("rock gather: rocks gathered per step, the carried quantity, what left the world",
                    string.Join(", ", lOSeen) + "; carried " + lOCarried.Quantity + "; removed " + lOWorld.Removed.Count,
                    "far 0, still 0, dropped-under-still 1, still-again 0, walked-onto 1, none-carried 0, no-character 0, character-back 1, "
                    + "one-above 0; carried 25; removed 3");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }
    }
}
