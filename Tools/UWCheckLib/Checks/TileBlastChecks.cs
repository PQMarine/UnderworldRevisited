using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE BLAST ON A SQUARE IN THE CORE (cleanup plan 2, phase G step G-b4, 2026-12-17; UWTileBlast found the bodies through
    /// the pictures' components until then): on level 1 of each game every square with things on it is struck in turn by a
    /// fire blast with a fixed seed (UWTileBlastRules.Strike over the session's actors and the bodies by the data) - the
    /// blows, the host's calls (door sound, smoke and its seconds, bag dumped, picture dropped), what was removed and
    /// placed, in order; pinned as counts and a digest per game with the first square of each kind written out. Then the
    /// fixed cases: the player standing there is struck first, a protected thing draws nothing, a bodiless door in a wall
    /// square bursts open with its sound.
    /// Re-record with --only TileBlast --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private const int TileBlastSeed = 0x7C4;

        /// <summary>What a blast asked of the pictures' side, in order.</summary>
        private sealed class LoggingBlastHost : IUWBlastHost
        {
            private readonly List<string> mOLog;

            public LoggingBlastHost(List<string> pOLog, UWWorldPlacement pOPlacement)
            {
                mOLog = pOLog;
                Placement = pOPlacement;
            }

            public UWWorldPlacement Placement { get; }

            public void PlayDoorBurst(UWObject pODoor, UWTilePos pOTile) { mOLog.Add("door sound 0x" + pODoor.ID.ToString("X")); }

            public void ShowSmoke(UWObject pOThing, UWTilePos pOTile, float pfSeconds)
            {
                mOLog.Add("smoke 0x" + pOThing.ID.ToString("X") + " " + pfSeconds.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }

            public void DumpDestroyedBag(UWObject pOBag) { mOLog.Add("dump 0x" + pOBag.ID.ToString("X")); }

            public void DropPicture(UWObject pOThing) { mOLog.Add("drop picture 0x" + pOThing.ID.ToString("X")); }

            public IUWPresentation DjinnScroll => null;
        }

        private static void fCheckTileBlast(CheckContext pOContext)
        {
            Check.Group("TileBlast (phase G step G-b4: the blast on a square in the core)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fBlastLevel("uw1", new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1), 0, UWGame.Uw1, lONow);
                    fBlastCases(pOContext);
                }

                if (pOContext.Uw2DataPath != null)
                    fBlastLevel("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGameProfileUw2.NewGameLevel - 1,
                        UWGame.Uw2, lONow);
                else
                    Check.Pass("tile blast: uw2", "no second game here: skipped");

                fComparePins(pOContext, "tile-blast.txt", "tile blast", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>A fake world over a fixture's level with the session's bodies made by the data, the placement over it
        /// logging what is placed, and the host logging into the same list.</summary>
        private static FakeWorld fBlastWorld(DataImport pOData, int piLevel, UWGame peGame, List<string> pOLog, out LoggingBlastHost pOHost)
        {
            UWLevel lOLevel = pOData.Levels[piLevel];
            MobileFixture lOFixture = fMobileFixture(pOData, lOLevel, peGame);

            UWGameSession.MakeCurrent(lOFixture.Session);
            lOFixture.Session.World.Bodies.MakeAllFor(lOLevel, pOData.CommonObjectProperties);

            FakeWorld lOWorld = new FakeWorld(pOLog)
            {
                Data = pOData, Level = lOLevel, LevelIndex = piLevel, SessionOf = lOFixture.Session, RemovesFromTiles = true
            };

            pOHost = new LoggingBlastHost(pOLog, fRemainsPlacement(pOData, lOLevel, lOFixture.Session.World.Bodies, pOLog));

            return lOWorld;
        }

        /// <summary>FNV-1a over the text, the same on every machine (string.GetHashCode is not).</summary>
        private static string fBlastDigest(string psText)
        {
            uint luHash = 2166136261;

            foreach (char lcChar in psText)
            {
                luHash ^= lcChar;
                luHash *= 16777619;
            }

            return luHash.ToString("X8");
        }

        private static void fBlastLevel(string psGame, DataImport pOData, int piLevel, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            List<string> lOLog = new List<string>();
            FakeWorld lOWorld = fBlastWorld(pOData, piLevel, peGame, lOLog, out LoggingBlastHost lOHost);
            UWLevel lOLevel = lOWorld.Level;
            System.Text.StringBuilder lOAll = new System.Text.StringBuilder();
            int liSquares = 0;
            Dictionary<string, string> lOFirst = new Dictionary<string, string>();

            UWRandom.UseSeed(TileBlastSeed);

            for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
            {
                for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                {
                    UWTile lOTile = lOLevel.GetTile(liX, liY);

                    if (lOTile == null || lOTile.ObjectsInTile == null || lOTile.ObjectsInTile.Count == 0)
                        continue;

                    lOLog.Clear();
                    lOWorld.Blows.Clear();
                    UWTileBlastRules.Strike(lOWorld, lOHost, new UWTilePos(liX, liY), 3, 8, UWDamageTypes.Fire, UWBlow.NoBlastAttacker);

                    if (lOLog.Count == 0 && lOWorld.Blows.Count == 0)
                        continue;

                    liSquares++;

                    string lsLine = liX + "/" + liY + " [" + string.Join("; ", lOWorld.Blows) + "] [" + string.Join("; ", lOLog) + "]";

                    lOAll.Append(lsLine).Append('\n');

                    foreach (string lsKind in new[] { "Creature", "object", "door sound", "smoke", "dump", "remove" })
                    {
                        if (!lOFirst.ContainsKey(lsKind) && lsLine.Contains(lsKind))
                            lOFirst[lsKind] = lsLine;
                    }
                }
            }

            string lsAll = lOAll.ToString();

            Check.Bool("tile blast: " + psGame + " level " + (piLevel + 1) + " struck " + liSquares + " squares with something on them",
                liSquares > 0, true);

            pONow[psGame + " level digest"] = liSquares + " squares, digest " + fBlastDigest(lsAll);

            foreach (KeyValuePair<string, string> lOEntry in lOFirst)
                pONow[psGame + " first " + lOEntry.Key] = lOEntry.Value;
        }

        private static void fBlastCases(CheckContext pOContext)
        {
            DataImport lOData = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);
            List<string> lOLog = new List<string>();
            FakeWorld lOWorld = fBlastWorld(lOData, 0, UWGame.Uw1, lOLog, out LoggingBlastHost lOHost);
            UWLevel lOLevel = lOWorld.Level;
            int liOpen = fGoldenMiddleOpenTile(lOLevel);
            UWTilePos lOOpen = new UWTilePos(liOpen % UWWorldScale.TilesPerAxis, liOpen / UWWorldScale.TilesPerAxis);
            UWTile lOTile = lOLevel.GetTile(lOOpen.X, lOOpen.Y);
            List<UWObject> lOKept = new List<UWObject>(lOTile.ObjectsInTile);

            // The player on the square: struck first, before the list; a protected thing draws no roll.
            lOTile.ObjectsInTile.Clear();

            UWObject lOProtected = new UWObject(0xB7) { DoorDirection = true, Quality = 1 };

            lOTile.ObjectsInTile.Add(lOProtected);
            lOWorld.Body.Feet = new UWSpot(lOOpen, 3, 3, lOTile.FloorHeight * 8);
            UWRandom.UseSeed(TileBlastSeed);

            int liFirst = UWRandom.RollDice(3, 8);

            UWRandom.UseSeed(TileBlastSeed);
            UWTileBlastRules.Strike(lOWorld, lOHost, lOOpen, 3, 8, UWDamageTypes.Fire, UWBlow.NoBlastAttacker);

            Check.Str("tile blast: uw1 the player on the square takes the first roll, a protected thing none",
                string.Join("; ", lOWorld.Blows) + " | " + lOProtected.Quality + " " + lOLog.Count,
                "player takes " + liFirst + " type " + UWDamageTypes.Fire + " | 1 0");

            lOTile.ObjectsInTile.Clear();
            lOTile.ObjectsInTile.AddRange(lOKept);
            lOWorld.Body.Feet = UWSpot.Nowhere;

            // A bodiless door in a wall square (the first of the game): its record wears and bursts open with OpenDoor's sound.
            UWObject lOWallDoor = null;
            UWTilePos lOWallAt = default;
            int liWallLevel = -1;

            for (int liLevel = 0; liLevel < lOData.Levels.Count && lOWallDoor == null; liLevel++)
            {
                for (int liAt = 0; lOData.Levels[liLevel] != null && liAt < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis
                    && lOWallDoor == null; liAt++)
                {
                    UWTile lOWall = lOData.Levels[liLevel].GetTile(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);

                    if (lOWall == null || lOWall.TileType != UWTile.TileTypeEnum.solid || lOWall.ObjectsInTile == null)
                        continue;

                    lOWallDoor = lOWall.ObjectsInTile.Find(o => o != null && UWObjectIds.IsDoor(o.ID) && !o.DoorDirection);
                    lOWallAt = new UWTilePos(liAt % UWWorldScale.TilesPerAxis, liAt / UWWorldScale.TilesPerAxis);
                    liWallLevel = liLevel;
                }
            }

            if (lOWallDoor == null)
            {
                Check.Fail("tile blast: uw1 a bodiless door in a wall square", "none in the first game");

                return;
            }

            lOWorld = fBlastWorld(lOData, liWallLevel, UWGame.Uw1, lOLog, out lOHost);

            lOLog.Clear();
            lOWorld.Blows.Clear();

            int liRounds = 0;

            while (!lOLog.Exists(s => s.StartsWith("door sound")) && liRounds < 50)
            {
                UWTileBlastRules.Strike(lOWorld, lOHost, lOWallAt, 8, 8, UWDamageTypes.Physical, UWBlow.NoBlastAttacker);
                liRounds++;
            }

            Check.Str("tile blast: uw1 a bodiless door in a wall square (level " + (liWallLevel + 1) + " " + lOWallAt.X + "/" + lOWallAt.Y
                + ") wears without a blow, bursts open with its sound, stays a door",
                lOWorld.Blows.Count + " " + lOLog.Exists(s => s.StartsWith("door sound")) + " " + UWObjectIds.IsDoor(lOWallDoor.ID),
                "0 True True");
        }
    }
}
