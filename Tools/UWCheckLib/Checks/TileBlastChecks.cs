using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE BLAST ON A SQUARE IN THE CORE: on level 1 of each game every square with things on it is struck in turn by a
    /// fire blast with a fixed seed (UWTileBlastRules.Strike over the session's actors and the bodies by the data) - the
    /// blows, the port's calls (door sound, smoke and its seconds, picture dropped), what was removed and
    /// placed, in order; pinned as counts and a digest per game with the first square of each kind written out. Then the
    /// fixed cases: the player standing there is struck first, a protected thing draws nothing, a bodiless door in a wall
    /// square bursts open with its sound.
    /// Re-record with --only TileBlast --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int TileBlastSeed = 0x7C4;

        private void CheckTileBlast(CheckContext context)
        {
            Check.Group("TileBlast (phase G step G-b4: the blast on a square in the core)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    BlastLevel("uw1", new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1), 0, UWGame.Uw1, now);
                    BlastCases(context);
                }

                if (context.Uw2DataPath != null)
                    BlastLevel("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGameProfileUw2.NewGameLevel - 1,
                        UWGame.Uw2, now);
                else
                    Check.Pass("tile blast: uw2", "no second game here: skipped");

                ComparePins(context, "tile-blast.txt", "tile blast", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>A fake world over a fixture's level with the session's bodies made by the data, the placement over it
        /// logging what is placed, and the world's port logging into the same list.</summary>
        private FakeWorld BlastWorld(DataImport data, int level, UWGame game, List<string> log)
        {
            UWLevel levelData = data.Session.World.Levels[level];
            MobileFixture fixture = MakeMobileFixture(data, levelData, game);

            Session = fixture.Session;
            fixture.Session.World.Bodies.MakeAllFor(levelData, data.GameData.CommonObjectProperties);

            FakeWorld world = new FakeWorld(_context, log)
            {
                Data = data, Level = levelData, LevelIndex = level, SessionOf = fixture.Session, RemovesFromTiles = true
            };

            fixture.Session.World.UsePlacementForChecks(RemainsPlacement(data, levelData, fixture.Session.World.Bodies, log));
            fixture.Session.Ports.World = new WorldPortLog(log);

            return world;
        }

        /// <summary>FNV-1a over the text, the same on every machine (string.GetHashCode is not).</summary>
        private static string BlastDigest(string text)
        {
            uint hash = 2166136261;

            foreach (char letter in text)
            {
                hash ^= letter;
                hash *= 16777619;
            }

            return hash.ToString("X8");
        }

        private void BlastLevel(string gameName, DataImport data, int level, UWGame game, SortedDictionary<string, string> now)
        {
            List<string> log = new List<string>();
            FakeWorld world = BlastWorld(data, level, game, log);
            UWLevel levelData = world.Level;
            System.Text.StringBuilder allLines = new System.Text.StringBuilder();
            int squares = 0;
            Dictionary<string, string> first = new Dictionary<string, string>();

            Session.Random.Reseed(TileBlastSeed);

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = levelData.GetTile(x, y);

                    if (tile == null || tile.ObjectsInTile == null || tile.ObjectsInTile.Count == 0)
                        continue;

                    log.Clear();
                    world.BlowLines.Clear();
                    Session.TileBlastRules.Strike(world, new UWTilePos(x, y), 3, 8, UWDamageTypes.Fire, UWBlow.NoBlastAttacker);

                    if (log.Count == 0 && world.BlowLines.Count == 0)
                        continue;

                    squares++;

                    string line = x + "/" + y + " [" + string.Join("; ", world.BlowLines) + "] [" + string.Join("; ", log) + "]";

                    allLines.Append(line).Append('\n');

                    foreach (string kind in new[] { "Creature", "object", "door sound", "smoke", "remove" })
                    {
                        if (!first.ContainsKey(kind) && line.Contains(kind))
                            first[kind] = line;
                    }
                }
            }

            string all = allLines.ToString();

            Check.Bool("tile blast: " + gameName + " level " + (level + 1) + " struck " + squares + " squares with something on them",
                squares > 0, true);

            now[gameName + " level digest"] = squares + " squares, digest " + BlastDigest(all);

            foreach (KeyValuePair<string, string> entry in first)
                now[gameName + " first " + entry.Key] = entry.Value;
        }

        private void BlastCases(CheckContext context)
        {
            DataImport data = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);
            List<string> log = new List<string>();
            FakeWorld world = BlastWorld(data, 0, UWGame.Uw1, log);
            UWLevel level = world.Level;
            int open = GoldenMiddleOpenTile(level);
            UWTilePos openTile = new UWTilePos(open % UWWorldScale.TilesPerAxis, open / UWWorldScale.TilesPerAxis);
            UWTile tile = level.GetTile(openTile.X, openTile.Y);
            List<UWObject> kept = new List<UWObject>(tile.ObjectsInTile);

            // The player on the square: struck first, before the list; a protected thing draws no roll.
            tile.ObjectsInTile.Clear();

            UWObject protectedThing = new UWObject(0xB7) { DoorDirection = true, Quality = 1 };

            tile.ObjectsInTile.Add(protectedThing);
            world.Body.Feet = new UWSpot(openTile, 3, 3, tile.FloorHeight * 8);
            Session.Random.Reseed(TileBlastSeed);

            int first = Session.Random.RollDice(3, 8);

            Session.Random.Reseed(TileBlastSeed);
            Session.TileBlastRules.Strike(world, openTile, 3, 8, UWDamageTypes.Fire, UWBlow.NoBlastAttacker);

            Check.Str("tile blast: uw1 the player on the square takes the first roll, a protected thing none",
                string.Join("; ", world.BlowLines) + " | " + protectedThing.Quality + " " + log.Count,
                "player takes " + first + " type " + UWDamageTypes.Fire + " | 1 0");

            tile.ObjectsInTile.Clear();
            tile.ObjectsInTile.AddRange(kept);
            world.Body.Feet = UWSpot.Nowhere;

            // A bodiless door in a wall square (the first of the game): its record wears and bursts open with OpenDoor's sound.
            UWObject wallDoor = null;
            UWTilePos wallAt = default;
            int wallLevel = -1;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count && wallDoor == null; levelIndex++)
            {
                for (int at = 0; data.Session.World.Levels[levelIndex] != null && at < UWWorldScale.TilesPerAxis * UWWorldScale.TilesPerAxis
                    && wallDoor == null; at++)
                {
                    UWTile wall = data.Session.World.Levels[levelIndex].GetTile(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);

                    if (wall == null || wall.TileType != UWTile.TileTypeEnum.solid || wall.ObjectsInTile == null)
                        continue;

                    wallDoor = wall.ObjectsInTile.Find(o => o != null && UWObjectIds.IsDoor(o.ID) && !o.DoorDirection);
                    wallAt = new UWTilePos(at % UWWorldScale.TilesPerAxis, at / UWWorldScale.TilesPerAxis);
                    wallLevel = levelIndex;
                }
            }

            if (wallDoor == null)
            {
                Check.Fail("tile blast: uw1 a bodiless door in a wall square", "none in the first game");

                return;
            }

            world = BlastWorld(data, wallLevel, UWGame.Uw1, log);

            log.Clear();
            world.BlowLines.Clear();

            int rounds = 0;

            while (!log.Exists(s => s.StartsWith("door sound")) && rounds < 50)
            {
                Session.TileBlastRules.Strike(world, wallAt, 8, 8, UWDamageTypes.Physical, UWBlow.NoBlastAttacker);
                rounds++;
            }

            Check.Str("tile blast: uw1 a bodiless door in a wall square (level " + (wallLevel + 1) + " " + wallAt.X + "/" + wallAt.Y
                + ") wears without a blow, bursts open with its sound, stays a door",
                world.BlowLines.Count + " " + log.Exists(s => s.StartsWith("door sound")) + " " + UWObjectIds.IsDoor(wallDoor.ID),
                "0 True True");
        }
    }
}
