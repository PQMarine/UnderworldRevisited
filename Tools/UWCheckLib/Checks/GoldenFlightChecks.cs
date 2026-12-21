using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE GOLDEN FLIGHT TRACE (cleanup plan 2, phase D step W0, 2026-12-01): before the flights move into a core
        /// world of their own (W5 to W7), what the core's object motion does with them on a real level is pinned in
        /// Pins/golden-flights.txt - per flight a hash of its record after every frame, where it ended and how, and a hash
        /// of what it asked of the host (LevelMotionWorld writes it down and changes nothing).
        ///
        /// The flights, from the golden trace's start tile of each game (UW1 level 1's middle open tile, UW2's new game
        /// tile), each in the four headings north, east, south and west: a thrown thing (0x20, pitch 2, speed 0x0F,
        /// quality 0x28 - as UWMissiles.LaunchFromPlayer and the motion checks throw), an arrow (0x12, the ammunition
        /// table's speed, pitch 0, quality 0x28), a fireball (0x14, its table speed, pitch 0, 63 hit points); four
        /// boulders of the quake falling from below the ceiling at the start (UWMissiles.DropBoulder's record, the
        /// generator going on); and the lying thing nearest the start knocked loose in the four headings
        /// (UWMotionHost.PushObject: MakeMobile, Push with the speed 0xEB, no gravity bit, its body out of its tile).
        /// The clock hands two units a frame (32 PIT ticks), up to 30 seconds of 32 frames. Re-record with
        /// --only GoldenFlights --record when a change of the flights is meant.
        /// </summary>
        private static void fCheckGoldenFlights(CheckContext pOContext)
        {
            Check.Group("Golden flight trace (throws, arrows, fireballs, boulders, a thing knocked loose on a real level, pinned)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                DataImport lOUw1 = pOContext.Data;

                if (lOUw1 != null && lOUw1.Levels != null && lOUw1.Levels.Count > 0)
                {
                    UWLevel lOLevel = lOUw1.Levels[0];
                    int liTile = fGoldenMiddleOpenTile(lOLevel);

                    fGoldenFlights("uw1", lOUw1, lOLevel, liTile % UWWorldScale.TilesPerAxis, liTile / UWWorldScale.TilesPerAxis, lONow);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    if (lOUw2.Levels != null && lOUw2.Levels.Count > 0 && lOUw2.Levels[0] != null)
                        fGoldenFlights("uw2", lOUw2, lOUw2.Levels[0], UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, lONow);
                }
                else
                {
                    Check.Pass("golden flights: uw2", "no second game here: skipped");
                }

                fComparePins(pOContext, "golden-flights.txt", "golden flights", lONow, lsKey => lsKey.Substring(0, lsKey.IndexOf(' ', 4)));

                // THE FLIGHT'S RECORD (UWFlight, phase D step W5): the player's own by the owner byte alone, no walk-in hit yet.
                UWMobileRecord lOPlayers = new UWMobileRecord { Owner = UWMissileHitRules.PlayerOwner };
                UWMobileRecord lOTraps = new UWMobileRecord { Owner = 0 };
                UWFlight lOFlight = new UWFlight(lOPlayers, 5, UWDamageTypes.Physical, -1, null, null, false);

                Check.Bool("golden flights: a flight with the player's owner byte is his", lOFlight.PlayersOwn, true);
                Check.Bool("golden flights: a trap's (owner 0) is nobody's",
                    new UWFlight(lOTraps, 5, UWDamageTypes.Physical, -1, null, null, false).PlayersOwn, false);
                Check.Bool("golden flights: no walk-in hit yet, not touching", lOFlight.LastPlayerHitTick == -1 && !lOFlight.TouchingPlayer, true);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        private const int GoldenThrownThing = 0x20;

        private const int GoldenArrow = 0x12;

        private const int GoldenFireball = 0x14;

        /// <summary>The headings of a flight: north, east, south, west (the heading byte, 0 north).</summary>
        private static readonly int[] msGoldenHeadings = { 0x00, 0x40, 0x80, 0xC0 };

        private static void fGoldenFlights(string psGame, DataImport pOData, UWLevel pOLevel, int piTileX, int piTileY,
            SortedDictionary<string, string> pONow)
        {
            UWGameSession.MakeCurrent(new UWGameSession(pOData.GameData, 0x1234));

            LevelMotionWorld lOWorld = new LevelMotionWorld(pOLevel, pOData.Terrain, 0x1234);
            UWMobileObjectMotion lOMotion = new UWMobileObjectMotion(lOWorld, lOWorld, pOData.CommonObjectProperties);
            UWCritterClock lOClock = new UWCritterClock();
            UWCommonObjectProperties.Entry lOPlayer;
            UWTile lOStart = pOLevel.GetTile(piTileX, piTileY);
            int liFloorZ = lOStart != null ? ((lOStart.FloorHeight >> 4) & 0xF) * 8 : 0;
            int liNextIndex = 1024;
            int liFlights = 0;

            pOData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out lOPlayer);

            UWMobileObjectMotion.Launcher Player(int piHeading)
            {
                return new UWMobileObjectMotion.Launcher
                {
                    Index = 1,
                    IsCreature = true,
                    IsPlayer = true,
                    TileX = piTileX,
                    TileY = piTileY,
                    XPos = 4,
                    YPos = 4,
                    ZPos = liFloorZ,
                    Octant = (piHeading >> 5) & 7,
                    FineHeadingBits = piHeading & 0x1F,
                    Height = lOPlayer.Height,
                    Radius = lOPlayer.Radius
                };
            }

            UWMobileRecord NewRecord(UWObject pOObject)
            {
                return new UWMobileRecord { Object = pOObject, Index = liNextIndex++ };
            }

            void Launch(string psName, int piItemId, int piPitch, int piSpeedByte, int piHp)
            {
                foreach (int liHeading in msGoldenHeadings)
                {
                    lOWorld.ClearLog();

                    UWMobileRecord lORecord = NewRecord(UWObjectFactory.Create(piItemId, pOData.CommonObjectProperties));
                    string lsKey = string.Format("{0} flight {1} heading 0x{2:X2}", psGame, psName, liHeading);

                    lOWorld.Phase = lOClock.Phase;

                    if (!lOMotion.TryLaunch(lORecord, Player(liHeading), true, 0, piPitch, piSpeedByte))
                    {
                        pONow[lsKey] = "no room to launch";

                        continue;
                    }

                    lORecord.Hp = piHp;
                    lORecord.StaticHeading = lORecord.Octant;
                    pONow[lsKey] = fGoldenFly(lOWorld, lOMotion, lOClock, lORecord);
                    liFlights++;
                }
            }

            Launch("throw", GoldenThrownThing, 2, 0x0F, 0x28);
            Launch("arrow", GoldenArrow, 0, pOData.ObjectProperties.GetRangedSpeed(GoldenArrow), 0x28);
            Launch("fireball", GoldenFireball, 0, pOData.ObjectProperties.GetRangedSpeed(GoldenFireball), 0x3F);

            // The quake's boulders (UWMissileWorld.DropBoulder): sub-position 3/3 just below the ceiling, a random heading, speed,
            // period and phase from the world's generator.
            for (int liDrop = 0; liDrop < 4; liDrop++)
            {
                lOWorld.ClearLog();

                UWMobileRecord lORecord = NewRecord(UWObjectFactory.Create(UWObjectIds.MediumBoulder, pOData.CommonObjectProperties));
                UWCommonObjectProperties.Entry lOBoulder;

                pOData.CommonObjectProperties.TryGet(UWObjectIds.MediumBoulder, out lOBoulder);
                lORecord.TileX = piTileX;
                lORecord.TileY = piTileY;
                lORecord.XPos = 3;
                lORecord.YPos = 3;
                lORecord.ZPos = 0x6E;
                lORecord.FineX = (piTileX << 8) + (3 << 5) + 0xF;
                lORecord.FineY = (piTileY << 8) + (3 << 5) + 0xF;
                lORecord.FineZ = 0x6E << 3;
                lORecord.HeadingByte = lOWorld.Random() & 0xFF;
                lORecord.SpeedByte = (lOWorld.Random() & 3) + 2;
                lORecord.GravityBit = !lOBoulder.IsWeightless;
                lORecord.VzField = 16;
                lORecord.Period = (lOWorld.Random() % 3) + 1;
                lORecord.Phase = (lOClock.Phase + (lOWorld.Random() & 3)) & 0xF;
                lORecord.Hp = 0x3F;
                lORecord.Octant = lORecord.HeadingByte >> 5;
                lORecord.StaticHeading = lORecord.Octant;

                pONow[string.Format("{0} flight boulder {1}", psGame, liDrop)] = fGoldenFly(lOWorld, lOMotion, lOClock, lORecord);
                liFlights++;
            }

            // The lying thing nearest the start (a plain object, no creature, door or trap), knocked loose as
            // UWSessionMotion.PushObject does it.
            UWObject lOLying = fGoldenNearestLyingThing(lOWorld, pOLevel, piTileX, piTileY);

            if (lOLying == null)
            {
                pONow[psGame + " flight knock-loose"] = "no lying thing on the level";
            }
            else
            {
                int liLyingIndex = lOWorld.IndexOf(lOLying);

                pONow[psGame + " flight knock-loose thing"] = string.Format("0x{0:X} index {1} at {2}/{3}", lOLying.ID, liLyingIndex,
                    lOLying.TileX, lOLying.TileY);

                foreach (int liHeading in msGoldenHeadings)
                {
                    lOWorld.ClearLog();
                    lOWorld.Phase = lOClock.Phase;
                    lOWorld.HiddenIndex = liLyingIndex;

                    UWMobileRecord lORecord = NewRecord(lOLying);

                    lORecord.XPos = lOLying.XPos & 7;
                    lORecord.YPos = lOLying.YPos & 7;
                    lORecord.ZPos = lOLying.ZPos & 0x7F;
                    lORecord.Octant = lOLying.Heading & 7;
                    lORecord.Hp = lOLying.Quality & 0x3F;

                    lOMotion.MakeMobile(lORecord, lOLying.TileX, lOLying.TileY);
                    UWMobileObjectMotion.Push(lORecord, liHeading << 8, 0xEB, 0);
                    lORecord.GravityBit = false;
                    lORecord.StaticHeading = lOLying.Heading & 7;

                    pONow[string.Format("{0} flight knock-loose heading 0x{1:X2}", psGame, liHeading)] = fGoldenFly(lOWorld, lOMotion, lOClock, lORecord);
                    liFlights++;
                }

                lOWorld.HiddenIndex = -1;
            }

            pONow[psGame + " flight end"] = "clock " + lOClock.Clock + " phase " + lOClock.Phase + ", the generator at " + lOWorld.Random();

            Check.Pass(string.Format("golden flights: {0} ran", psGame), liFlights + " flights from " + piTileX + "/" + piTileY);
        }

        /// <summary>Runs one flight frame by frame on the clock until it rests or leaves the world (or 30 seconds pass); its
        /// pin value.</summary>
        private static string fGoldenFly(LevelMotionWorld pOWorld, UWMobileObjectMotion pOMotion, UWCritterClock pOClock, UWMobileRecord pORecord)
        {
            const int MaxFrames = 30 * 32;

            StringBuilder lOTrace = new StringBuilder();
            int liFrame = 0;
            bool lbFlying = true;

            while (lbFlying && liFrame < MaxFrames)
            {
                pOClock.Advance(UWCritterRules.SlotPitTicks * 2, false);
                pOWorld.Phase = pOClock.Phase;
                lbFlying = pOMotion.RunDueSteps(pORecord, pOClock);
                liFrame++;

                lOTrace.Append(pORecord.TileX).Append(',').Append(pORecord.TileY).Append(',').Append(pORecord.FineX).Append(',')
                    .Append(pORecord.FineY).Append(',').Append(pORecord.FineZ).Append(',').Append(pORecord.HeadingByte).Append(',')
                    .Append(pORecord.SpeedByte).Append(',').Append(pORecord.VzField).Append(',').Append(pORecord.Phase).Append(',')
                    .Append(pORecord.Hp).Append(';');
            }

            string lsHow = pOWorld.Rested ? "rested" : pOWorld.Removed ? "removed" : lbFlying ? "still flying" : "gone";

            return string.Format("{0} frames {1}, {2} at {3}/{4} eighth {5}/{6} z{7}, {8} calls {9}", liFrame, fGoldenHash(lOTrace.ToString()),
                lsHow, pORecord.TileX, pORecord.TileY, pORecord.XPos, pORecord.YPos, pORecord.ZPos, pOWorld.Log.Count,
                fGoldenHash(string.Join("|", pOWorld.Log)));
        }

        /// <summary>The lying object nearest the tile (squared tile distance, ties by tile order and list order): a thing
        /// with a master-list index, not a creature, door, trap, trigger or animation. UW2's is a bottle of water (0xBC,
        /// quality 40), which breaks where it lands with its own culling chance (COMOBJ's projectile culling, the
        /// original's rule) - pinned as it is.</summary>
        private static UWObject fGoldenNearestLyingThing(LevelMotionWorld pOWorld, UWLevel pOLevel, int piTileX, int piTileY)
        {
            UWObject lOBest = null;
            int liBest = int.MaxValue;

            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = pOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.ObjectsInTile == null)
                        continue;

                    int liDistance = ((liX - piTileX) * (liX - piTileX)) + ((liY - piTileY) * (liY - piTileY));

                    if (liDistance >= liBest)
                        continue;

                    foreach (UWObject lOObject in lOTile.ObjectsInTile)
                    {
                        if (lOObject == null || lOObject is UWNpc || lOObject.ID >= UWObjectIds.FirstDoor || pOWorld.IndexOf(lOObject) <= 0)
                            continue;

                        lOBest = lOObject;
                        liBest = liDistance;

                        break;
                    }
                }
            }

            return lOBest;
        }
    }
}
