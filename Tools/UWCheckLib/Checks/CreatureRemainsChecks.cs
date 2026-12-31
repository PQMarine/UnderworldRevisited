using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT IS LEFT OF A SLAIN CREATURE IN THE CORE (UWCreatureRemains, UWSpillRules): on a level of each game the first creature of every kind dies in turn
    /// (UWCreatureRemains.Leave) with a fixed seed - out of its tile list, what was placed (id, tile, eighth, height, the
    /// place in the tile's list), pinned per kind; then the fixed cases: a creature traded with keeps its loot rolled once,
    /// one without a table row only leaves the data, an invisible thing in a spilled chain is reported unseen and the
    /// chain cut (UWSpillRules.Spill).
    /// Re-record with --only CreatureRemains --record when a change is meant.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int CreatureRemainsSeed = 0x6B3;

        private void CheckCreatureRemains(CheckContext context)
        {
            Check.Group("CreatureRemains (phase G step G-b3: the death's remains and the spill in the core)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession before = Session;

            try
            {
                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    DataImport uw1 = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

                    RemainsPerKind("uw1", uw1, 0, UWGame.Uw1, now);
                    RemainsCases(context);
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    RemainsPerKind("uw2", uw2, UWGameProfileUw2.NewGameLevel - 1, UWGame.Uw2, now);
                }
                else
                    Check.Pass("creature remains: uw2", "no second game here: skipped");

                ComparePins(context, "creature-remains.txt", "creature remains", now, key => key.Substring(0, 3));
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>A placement over the fixture's level with every placement written to the log (id, tile, eighth,
        /// height, the place in the tile's list).</summary>
        private UWWorldPlacement RemainsPlacement(DataImport data, UWLevel level, UWBodies bodies, List<string> log)
        {
            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(level, data, Session)) { Bodies = bodies };

            edit.ObjectPlaced += (placed, tileX, tileY) =>
            {
                UWTile tile = level.GetTile(tileX, tileY);
                int at = tile != null && tile.ObjectsInTile != null ? tile.ObjectsInTile.IndexOf(placed) : -1;

                log.Add("0x" + placed.ID.ToString("X") + " " + tileX + "/" + tileY + " " + placed.XPos + "/" + placed.YPos
                    + " z" + placed.ZPos + " #" + at + (placed.Owner != 0 ? " owner " + placed.Owner : ""));
            };

            return new UWWorldPlacement(edit);
        }

        private void RemainsPerKind(string gameLabel, DataImport data, int level, UWGame game, SortedDictionary<string, string> now)
        {
            MobileFixture fixture = MakeMobileFixture(data, data.Session.World.Levels[level], game);
            UWLevel levelData = data.Session.World.Levels[level];
            List<string> log = new List<string>();
            UWWorldPlacement placement = RemainsPlacement(data, levelData, fixture.Session.World.Bodies, log);
            HashSet<int> kinds = new HashSet<int>();
            List<UWCreatureActor> actors = new List<UWCreatureActor>(fixture.Session.World.Actors.Active);
            int killed = 0;
            int left = 0;

            Session = fixture.Session;
            Session.Random.Reseed(CreatureRemainsSeed);

            foreach (UWCreatureActor actor in actors)
            {
                if (actor == null || actor.Npc == null || !kinds.Add(actor.Npc.ID)
                    || !UWCreatureMaking.TryGetRow(data.GameData.ObjectClassProperties, actor.Npc.ID, out UWObjectClassProperties.Critter row))
                    continue;

                UWNpc npc = actor.Npc;
                UWTile tile = levelData.GetTile(npc.TileX, npc.TileY);
                string at = npc.TileX + "/" + npc.TileY + " " + actor.Npc.FineX + "/" + actor.Npc.FineY + " z" + actor.Npc.ZPos;

                log.Clear();
                Session.CreatureRemains.Leave(placement, data, npc, row, null);

                bool gone = tile == null || tile.ObjectsInTile == null || !tile.ObjectsInTile.Contains(npc);

                killed++;
                left += log.Count;

                if (!gone || npc.Contents.Count != 0)
                    Check.Fail("creature remains: " + gameLabel + " kind 0x" + npc.ID.ToString("X"),
                        "still listed " + !gone + ", " + npc.Contents.Count + " left in its chain");

                now[gameLabel + " kind 0x" + npc.ID.ToString("X3")] = "at " + at + " [" + string.Join("; ", log) + "]";
            }

            Check.Bool("creature remains: " + gameLabel + " level " + (level + 1) + " every kind died out of its tile with its chain spilled ("
                + killed + " kinds, " + left + " things placed)", killed > 0, true);
        }

        private void RemainsCases(CheckContext context)
        {
            DataImport data = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);
            UWLevel level = data.Session.World.Levels[0];
            MobileFixture fixture = MakeMobileFixture(data, level, UWGame.Uw1);
            List<string> log = new List<string>();
            UWWorldPlacement placement = RemainsPlacement(data, level, fixture.Session.World.Bodies, log);

            Session = fixture.Session;

            UWCreatureActor traded = MovedActor(fixture, a =>
            {
                if (!a.HasOwnData)
                    return false;

                return a.Npc.Contents.Count > 0;
            });
            UWCreatureActor rowless = MovedActor(fixture, a => a != traded && a.HasOwnData);

            if (traded == null || rowless == null)
            {
                Check.Fail("creature remains: uw1 fixed cases", "fewer than two creatures on level 1");

                return;
            }

            // Traded with: the loot was rolled into its chain then; the death rolls none again and spills what it holds.
            UWCreatureMaking.TryGetRow(data.GameData.ObjectClassProperties, traded.Npc.ID, out UWObjectClassProperties.Critter row);

            int carried = traded.Npc.Contents.Count;

            traded.Npc.LootSpawned = true;
            Session.Random.Reseed(CreatureRemainsSeed);
            Session.CreatureRemains.Leave(placement, data, traded.Npc, row, null);

            int placed = log.Count;
            int remains = (Session.Game.Critter.BloodObject(row.BloodIndex) >= 0 ? 1 : 0);

            Check.Bool("creature remains: uw1 traded with: no second roll, its own chain spilled ("
                + carried + " carried, " + placed + " placed)", placed >= carried + remains && placed <= carried + remains + 1, true);

            // No table row: only out of the data, nothing placed, no draw.
            UWTile tile = level.GetTile(rowless.Npc.TileX, rowless.Npc.TileY);

            log.Clear();
            Session.Random.Reseed(CreatureRemainsSeed);

            int draw = Session.Random.Next(1000);

            Session.Random.Reseed(CreatureRemainsSeed);
            Session.CreatureRemains.Leave(placement, data, rowless.Npc, null, null);
            Check.Str("creature remains: uw1 without a table row: out of its tile, nothing placed, no draw",
                tile.ObjectsInTile.Contains(rowless.Npc) + " " + log.Count + " " + (Session.Random.Next(1000) == draw), "False 0 True");

            // The spill: links cut, the chest empty, an invisible thing reported unseen, a creature not.
            UWObject chest = new UWObject(0x81);
            UWObject lockObject = new UWObject(0x10F) { Link = 7 };
            UWObject apple = new UWObject(0xB7);
            List<string> unseen = new List<string>();

            lockObject.IsHidden = true;

            chest.SetContents(new List<UWObject>());
            chest.Contents.Add(lockObject);
            chest.Contents.Add(apple);

            int openIndex = GoldenMiddleOpenTile(level);
            int x8 = ((openIndex % UWWorldScale.TilesPerAxis) << 3) + 3;
            int y8 = ((openIndex / UWWorldScale.TilesPerAxis) << 3) + 3;
            UWTile openTile = level.GetTile(x8 >> 3, y8 >> 3);

            int spilled = new UWSpillRules(UWGameProfiles.Uw1.Facts.Objects).Spill(placement, chest, x8, y8,
                UWUnits.ZPosToWorld(openTile.FloorHeight * 8), new UWTilePos(x8 >> 3, y8 >> 3), true,
                item => unseen.Add("0x" + item.ID.ToString("X")));

            Check.Str("creature remains: uw1 the spill: both down, the chain cut, the invisible lock unseen",
                spilled + " " + chest.Contents.Count + " " + lockObject.Link + " [" + string.Join("; ", unseen) + "]",
                "2 0 0 [0x10F]");
        }
    }
}
