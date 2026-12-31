using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The glowing rocks' step of the game tick - a rock on the player's tile or a
    /// neighbour that the moving player touches joins the carried one and leaves the world; a still player gathers only a
    /// rock that came near him since the last step (dropped under him); no carried rock, a rock above the body or two tiles
    /// away stays. The first game's rule (a first game's session), on the COMOBJ table at hand.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckRockGather(DataImport data)
        {
            if (data == null)
                return;

            UWGameSession before = Session;

            try
            {
                UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
                FakeMotionWorld motionWorld = new FakeMotionWorld(_context);

                motionWorld.Paint(1, 1, 30, 30, 1, 2, 0);

                UWPlayerMotion motion = new UWPlayerMotion(motionWorld, data.GameData.CommonObjectProperties);
                FakeWorld world = new FakeWorld(_context) { Level = new UWLevel(0) { TileData = OpenMap() }, Data = data, RemovesFromTiles = true };
                UWInventoryModel inventory = new UWInventoryModel(() => data, () => null, Session);
                UWObject carried = new UWObject(UWGlowingRockRules.GlowingRockId) { Quantity = 3 };
                TickStub tick = new TickStub { World = world, Session = session };
                List<string> seen = new List<string>();

                UWPlayerVitals vitals = WoundedVitals(new FakeVitalsHost());

                Session = session;
                session.PlayerState.TakeVitals(vitals, null);
                session.PlayerState.TakeMotion(motion);
                session.PlayerState.TakeInventory(inventory);
                inventory.Backpack[0] = carried;

                UWObject Rock(int tileX, int tileY, int above, int quantity)
                {
                    UWObject rock = new UWObject(UWGlowingRockRules.GlowingRockId)
                    {
                        TileX = tileX, TileY = tileY, XPos = 4, YPos = 4, ZPos = motion.FeetZPos + above, Quantity = (ushort)quantity
                    };

                    world.Level.GetTile(tileX, tileY).ObjectsInTile.Add(rock);

                    return rock;
                }

                void Frame(string what)
                {
                    session.BeginFrame(new UWFrameInput(0.125, false, false));
                    session.StepRockGather();
                    seen.Add(what + " " + session.RocksGathered.Count);
                }

                void Nudge()
                {
                    motion.PlaceAt(motion.Params.X + 8, motion.Params.Y, motion.Params.Z, 0);
                }

                motion.PlaceInTile(20, 20);
                Frame("far");
                Frame("still");
                Rock(20, 20, 0, 2);
                Frame("dropped-under-still");
                Frame("still-again");
                Rock(10, 10, 0, 4);
                Rock(12, 10, 0, 8);
                motion.PlaceInTile(10, 10);
                Frame("walked-onto");
                inventory.Backpack[0] = null;
                Rock(10, 10, 0, 16);
                Nudge();
                Frame("none-carried");
                inventory.Backpack[0] = carried;
                // No player in the session: no vitals.
                session.PlayerState.TakeVitals(null, null);
                Nudge();
                Frame("no-character");
                session.PlayerState.TakeVitals(vitals, null);
                Nudge();
                Frame("character-back");
                Rock(10, 10, 40, 32);
                Nudge();
                Frame("one-above");

                Check.Str("rock gather: rocks gathered per step, the carried quantity, what left the world",
                    string.Join(", ", seen) + "; carried " + carried.Quantity + "; removed " + world.Removed.Count,
                    "far 0, still 0, dropped-under-still 1, still-again 0, walked-onto 1, none-carried 0, no-character 0, character-back 1, "
                    + "one-above 0; carried 25; removed 3");
            }
            finally
            {
                Session = before;
            }
        }
    }
}
