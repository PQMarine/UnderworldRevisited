using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE GOLDEN FLIGHT TRACE: what the core's object motion does with flights on a real level is pinned in
        /// Pins/golden-flights.txt - per flight a hash of its record after every frame, where it ended and how, and a hash
        /// of what it asked of the host (LevelMotionWorld writes it down and changes nothing).
        ///
        /// The flights, from the golden trace's start tile of each game (UW1 level 1's middle open tile, UW2's new game
        /// tile), each in the four headings north, east, south and west: a thrown thing (0x20, pitch 2, speed 0x0F,
        /// quality 0x28 - as UWMissiles.LaunchFromPlayer and the motion checks throw), an arrow (0x12, the ammunition
        /// table's speed, pitch 0, quality 0x28), a fireball (0x14, its table speed, pitch 0, 63 hit points); four
        /// boulders of the quake falling from below the ceiling at the start (UWMissiles.DropBoulder's record, the
        /// generator going on); and the lying thing nearest the start knocked loose in the four headings
        /// (UWSessionMotion.PushObject: MakeMobile, Push with the speed 0xEB, no gravity bit, its body out of its tile).
        /// The clock hands two units a frame (32 PIT ticks), up to 30 seconds of 32 frames. Re-record with
        /// --only GoldenFlights --record when a change of the flights is meant.
        /// </summary>
        private void CheckGoldenFlights(CheckContext context)
        {
            Check.Group("Golden flight trace (throws, arrows, fireballs, boulders, a thing knocked loose on a real level, pinned)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                DataImport uw1 = context.Data;

                if (uw1 != null && uw1.Session.World.Levels != null && uw1.Session.World.Levels.Count > 0)
                {
                    UWLevel level = uw1.Session.World.Levels[0];
                    int tile = GoldenMiddleOpenTile(level);

                    GoldenFlights("uw1", uw1, level, tile % UWWorldScale.TilesPerAxis, tile / UWWorldScale.TilesPerAxis, now);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    if (uw2.Session.World.Levels != null && uw2.Session.World.Levels.Count > 0 && uw2.Session.World.Levels[0] != null)
                        GoldenFlights("uw2", uw2, uw2.Session.World.Levels[0], UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, now);
                }
                else
                {
                    Check.Pass("golden flights: uw2", "no second game here: skipped");
                }

                ComparePins(context, "golden-flights.txt", "golden flights", now, key => key.Substring(0, key.IndexOf(' ', 4)));

                // THE FLIGHT'S RECORD (UWFlight): the player's own by the owner byte alone, no walk-in hit yet.
                UWMobileRecord players = new UWMobileRecord { Owner = UWMissileHitRules.PlayerOwner };
                UWMobileRecord traps = new UWMobileRecord { Owner = 0 };
                UWFlight flight = new UWFlight(players, 5, UWDamageTypes.Physical, -1, false, null, false);

                Check.Bool("golden flights: a flight with the player's owner byte is his", flight.PlayersOwn, true);
                Check.Bool("golden flights: a trap's (owner 0) is nobody's",
                    new UWFlight(traps, 5, UWDamageTypes.Physical, -1, false, null, false).PlayersOwn, false);
                Check.Bool("golden flights: no walk-in hit yet, not touching", flight.LastPlayerHitTick == -1 && !flight.TouchingPlayer, true);
            }
            finally
            {
                Session = before;
            }
        }

        private const int GoldenThrownThing = 0x20;

        private const int GoldenArrow = 0x12;

        private const int GoldenFireball = 0x14;

        /// <summary>The headings of a flight: north, east, south, west (the heading byte, 0 north).</summary>
        private static readonly int[] s_goldenHeadings = { 0x00, 0x40, 0x80, 0xC0 };

        private void GoldenFlights(string game, DataImport data, UWLevel level, int tileX, int tileY,
            SortedDictionary<string, string> now)
        {
            Session = new UWGameSession(data.GameData, 0x1234);

            LevelMotionWorld world = new LevelMotionWorld(_context, level, data.GameData.Terrain, 0x1234);
            UWMobileObjectMotion motion = new UWMobileObjectMotion(world, world, data.GameData.CommonObjectProperties);
            UWCritterClock clock = new UWCritterClock();
            UWCommonObjectProperties.Entry player;
            UWTile start = level.GetTile(tileX, tileY);
            int floorZ = start != null ? ((start.FloorHeight >> 4) & 0xF) * 8 : 0;
            int nextIndex = 1024;
            int flights = 0;

            data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out player);

            UWMobileObjectMotion.Launcher Player(int heading)
            {
                return new UWMobileObjectMotion.Launcher
                {
                    Index = 1,
                    IsCreature = true,
                    IsPlayer = true,
                    TileX = tileX,
                    TileY = tileY,
                    XPos = 4,
                    YPos = 4,
                    ZPos = floorZ,
                    Octant = (heading >> 5) & 7,
                    FineHeadingBits = heading & 0x1F,
                    Height = player.Height,
                    Radius = player.Radius
                };
            }

            UWMobileRecord NewRecord(UWObject obj)
            {
                return new UWMobileRecord { Object = obj, Index = nextIndex++ };
            }

            void Launch(string name, int itemId, int pitch, int speedByte, int hp)
            {
                foreach (int heading in s_goldenHeadings)
                {
                    world.ClearLog();

                    UWMobileRecord record = NewRecord(data.GameData.ObjectFactory.Create(itemId));
                    string key = string.Format("{0} flight {1} heading 0x{2:X2}", game, name, heading);

                    world.Phase = clock.Phase;

                    if (!motion.TryLaunch(record, Player(heading), true, 0, pitch, speedByte))
                    {
                        now[key] = "no room to launch";

                        continue;
                    }

                    record.Hp = hp;
                    record.StaticHeading = record.Octant;
                    now[key] = GoldenFly(world, motion, clock, record);
                    flights++;
                }
            }

            Launch("throw", GoldenThrownThing, 2, 0x0F, 0x28);
            Launch("arrow", GoldenArrow, 0, data.GameData.ObjectProperties.GetRangedSpeed(GoldenArrow), 0x28);
            Launch("fireball", GoldenFireball, 0, data.GameData.ObjectProperties.GetRangedSpeed(GoldenFireball), 0x3F);

            // The quake's boulders (UWMissileWorld.DropBoulder): sub-position 3/3 just below the ceiling, a random heading, speed,
            // period and phase from the world's generator.
            for (int drop = 0; drop < 4; drop++)
            {
                world.ClearLog();

                UWMobileRecord record = NewRecord(data.GameData.ObjectFactory.Create(UWObjectIds.MediumBoulder));
                UWCommonObjectProperties.Entry boulder;

                data.GameData.CommonObjectProperties.TryGet(UWObjectIds.MediumBoulder, out boulder);
                record.TileX = tileX;
                record.TileY = tileY;
                record.XPos = 3;
                record.YPos = 3;
                record.ZPos = 0x6E;
                record.FineX = (tileX << 8) + (3 << 5) + 0xF;
                record.FineY = (tileY << 8) + (3 << 5) + 0xF;
                record.FineZ = 0x6E << 3;
                record.HeadingByte = world.Random() & 0xFF;
                record.SpeedByte = (world.Random() & 3) + 2;
                record.GravityBit = !boulder.IsWeightless;
                record.VzField = 16;
                record.Period = (world.Random() % 3) + 1;
                record.Phase = (clock.Phase + (world.Random() & 3)) & 0xF;
                record.Hp = 0x3F;
                record.Octant = record.HeadingByte >> 5;
                record.StaticHeading = record.Octant;

                now[string.Format("{0} flight boulder {1}", game, drop)] = GoldenFly(world, motion, clock, record);
                flights++;
            }

            // The lying thing nearest the start (a plain object, no creature, door or trap), knocked loose as
            // UWSessionMotion.PushObject does it.
            UWObject lying = GoldenNearestLyingThing(world, level, tileX, tileY);

            if (lying == null)
            {
                now[game + " flight knock-loose"] = "no lying thing on the level";
            }
            else
            {
                int lyingIndex = world.IndexOf(lying);

                now[game + " flight knock-loose thing"] = string.Format("0x{0:X} index {1} at {2}/{3}", lying.ID, lyingIndex,
                    lying.TileX, lying.TileY);

                foreach (int heading in s_goldenHeadings)
                {
                    world.ClearLog();
                    world.Phase = clock.Phase;
                    world.HiddenIndex = lyingIndex;

                    UWMobileRecord record = NewRecord(lying);

                    record.XPos = lying.XPos & 7;
                    record.YPos = lying.YPos & 7;
                    record.ZPos = lying.ZPos & 0x7F;
                    record.Octant = lying.Heading & 7;
                    record.Hp = lying.Quality & 0x3F;

                    motion.MakeMobile(record, lying.TileX, lying.TileY);
                    UWMobileObjectMotion.Push(record, heading << 8, 0xEB, 0);
                    record.GravityBit = false;
                    record.StaticHeading = lying.Heading & 7;

                    now[string.Format("{0} flight knock-loose heading 0x{1:X2}", game, heading)] = GoldenFly(world, motion, clock, record);
                    flights++;
                }

                world.HiddenIndex = -1;
            }

            now[game + " flight end"] = "clock " + clock.Clock + " phase " + clock.Phase + ", the generator at " + world.Random();

            Check.Pass(string.Format("golden flights: {0} ran", game), flights + " flights from " + tileX + "/" + tileY);
        }

        /// <summary>Runs one flight frame by frame on the clock until it rests or leaves the world (or 30 seconds pass); its
        /// pin value.</summary>
        private static string GoldenFly(LevelMotionWorld world, UWMobileObjectMotion motion, UWCritterClock clock, UWMobileRecord record)
        {
            const int MaxFrames = 30 * 32;

            StringBuilder trace = new StringBuilder();
            int frame = 0;
            bool flying = true;

            while (flying && frame < MaxFrames)
            {
                clock.Advance(UWCritterRules.SlotPitTicks * 2, false);
                world.Phase = clock.Phase;
                flying = motion.RunDueSteps(record, clock);
                frame++;

                trace.Append(record.TileX).Append(',').Append(record.TileY).Append(',').Append(record.FineX).Append(',')
                    .Append(record.FineY).Append(',').Append(record.FineZ).Append(',').Append(record.HeadingByte).Append(',')
                    .Append(record.SpeedByte).Append(',').Append(record.VzField).Append(',').Append(record.Phase).Append(',')
                    .Append(record.Hp).Append(';');
            }

            string how = world.Rested ? "rested" : world.Removed ? "removed" : flying ? "still flying" : "gone";

            return string.Format("{0} frames {1}, {2} at {3}/{4} eighth {5}/{6} z{7}, {8} calls {9}", frame, GoldenHash(trace.ToString()),
                how, record.TileX, record.TileY, record.XPos, record.YPos, record.ZPos, world.Log.Count,
                GoldenHash(string.Join("|", world.Log)));
        }

        /// <summary>The lying object nearest the tile (squared tile distance, ties by tile order and list order): a thing
        /// with a master-list index, not a creature, door, trap, trigger or animation. UW2's is a bottle of water (0xBC,
        /// quality 40), which breaks where it lands with its own culling chance (COMOBJ's projectile culling, the
        /// original's rule) - pinned as it is.</summary>
        private static UWObject GoldenNearestLyingThing(LevelMotionWorld world, UWLevel level, int tileX, int tileY)
        {
            UWObject best = null;
            int bestDistance = int.MaxValue;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = level.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile == null)
                        continue;

                    int distance = ((x - tileX) * (x - tileX)) + ((y - tileY) * (y - tileY));

                    if (distance >= bestDistance)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null || obj is UWNpc || obj.ID >= UWObjectIds.FirstDoor || world.IndexOf(obj) <= 0)
                            continue;

                        best = obj;
                        bestDistance = distance;

                        break;
                    }
                }
            }

            return best;
        }
    }
}
