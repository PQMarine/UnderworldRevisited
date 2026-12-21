using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT IS LEFT OF A SLAIN CREATURE IN THE CORE (cleanup plan 2, phase G step G-b3, 2026-12-17; UWCritterRemains and
    /// UWSpill on the Unity side until then): on a level of each game the first creature of every kind dies in turn
    /// (UWCreatureRemains.Leave) with a fixed seed - out of its tile list, what was placed (id, tile, eighth, height, the
    /// place in the tile's list), pinned per kind; then the fixed cases: a creature traded with keeps its loot rolled once,
    /// one without a table row only leaves the data, an invisible thing in a spilled chain is reported unseen and the
    /// chain cut (UWSpillRules.Spill).
    /// Re-record with --only CreatureRemains --record when a change is meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private const int CreatureRemainsSeed = 0x6B3;

        private static void fCheckCreatureRemains(CheckContext pOContext)
        {
            Check.Group("CreatureRemains (phase G step G-b3: the death's remains and the spill in the core)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    DataImport lOUw1 = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);

                    fRemainsPerKind("uw1", lOUw1, 0, UWGame.Uw1, lONow);
                    fRemainsCases(pOContext);
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    fRemainsPerKind("uw2", lOUw2, UWGameProfileUw2.NewGameLevel - 1, UWGame.Uw2, lONow);
                }
                else
                    Check.Pass("creature remains: uw2", "no second game here: skipped");

                fComparePins(pOContext, "creature-remains.txt", "creature remains", lONow, psKey => psKey.Substring(0, 3));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>A placement over the fixture's level with every placement written to the log (id, tile, eighth,
        /// height, the place in the tile's list).</summary>
        private static UWWorldPlacement fRemainsPlacement(DataImport pOData, UWLevel pOLevel, UWBodies pOBodies, List<string> pOLog)
        {
            UWWorldEdit lOEdit = new UWWorldEdit(new UWTileQueries(pOLevel, pOData)) { Bodies = pOBodies };

            lOEdit.ObjectPlaced += (pOObject, piTileX, piTileY) =>
            {
                UWTile lOTile = pOLevel.GetTile(piTileX, piTileY);
                int liAt = lOTile != null && lOTile.ObjectsInTile != null ? lOTile.ObjectsInTile.IndexOf(pOObject) : -1;

                pOLog.Add("0x" + pOObject.ID.ToString("X") + " " + piTileX + "/" + piTileY + " " + pOObject.XPos + "/" + pOObject.YPos
                    + " z" + pOObject.ZPos + " #" + liAt + (pOObject.Owner != 0 ? " owner " + pOObject.Owner : ""));
            };

            return new UWWorldPlacement(lOEdit);
        }

        private static void fRemainsPerKind(string psGame, DataImport pOData, int piLevel, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            MobileFixture lOFixture = fMobileFixture(pOData, pOData.Levels[piLevel], peGame);
            UWLevel lOLevel = pOData.Levels[piLevel];
            List<string> lOLog = new List<string>();
            UWWorldPlacement lOPlacement = fRemainsPlacement(pOData, lOLevel, lOFixture.Session.World.Bodies, lOLog);
            HashSet<int> lOKinds = new HashSet<int>();
            List<UWCreatureActor> lOActors = new List<UWCreatureActor>(lOFixture.Session.World.Actors.Active);
            int liKilled = 0;
            int liLeft = 0;

            UWGameSession.MakeCurrent(lOFixture.Session);
            UWRandom.UseSeed(CreatureRemainsSeed);

            foreach (UWCreatureActor lOActor in lOActors)
            {
                if (lOActor == null || lOActor.Npc == null || !lOKinds.Add(lOActor.Npc.ID)
                    || !UWCreatureMaking.TryGetRow(pOData.ObjectClassProperties, lOActor.Npc.ID, out UWObjectClassProperties.Critter lORow))
                    continue;

                UWNpc lONpc = lOActor.Npc;
                UWTile lOTile = lOLevel.GetTile(lONpc.TileX, lONpc.TileY);
                string lsAt = lONpc.TileX + "/" + lONpc.TileY + " " + lOActor.Record.FineX + "/" + lOActor.Record.FineY + " z" + lOActor.Record.ZPos;

                lOLog.Clear();
                UWCreatureRemains.Leave(lOPlacement, pOData, lONpc, lOActor.HasOwnData ? lOActor.Record : null, lORow, null);

                bool lbGone = lOTile == null || lOTile.ObjectsInTile == null || !lOTile.ObjectsInTile.Contains(lONpc);

                liKilled++;
                liLeft += lOLog.Count;

                if (!lbGone || lONpc.Contents.Count != 0)
                    Check.Fail("creature remains: " + psGame + " kind 0x" + lONpc.ID.ToString("X"),
                        "still listed " + !lbGone + ", " + lONpc.Contents.Count + " left in its chain");

                pONow[psGame + " kind 0x" + lONpc.ID.ToString("X3")] = "at " + lsAt + " [" + string.Join("; ", lOLog) + "]";
            }

            Check.Bool("creature remains: " + psGame + " level " + (piLevel + 1) + " every kind died out of its tile with its chain spilled ("
                + liKilled + " kinds, " + liLeft + " things placed)", liKilled > 0, true);
        }

        private static void fRemainsCases(CheckContext pOContext)
        {
            DataImport lOData = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);
            UWLevel lOLevel = lOData.Levels[0];
            MobileFixture lOFixture = fMobileFixture(lOData, lOLevel, UWGame.Uw1);
            List<string> lOLog = new List<string>();
            UWWorldPlacement lOPlacement = fRemainsPlacement(lOData, lOLevel, lOFixture.Session.World.Bodies, lOLog);

            UWGameSession.MakeCurrent(lOFixture.Session);

            UWCreatureActor lOTraded = fMovedActor(lOFixture, a =>
            {
                if (!a.HasOwnData)
                    return false;

                a.Npc.EnsureContentsLoaded(lOLevel.Masterlist);

                return a.Npc.Contents != null && a.Npc.Contents.Count > 0;
            });
            UWCreatureActor lORowless = fMovedActor(lOFixture, a => a != lOTraded && a.HasOwnData);

            if (lOTraded == null || lORowless == null)
            {
                Check.Fail("creature remains: uw1 fixed cases", "fewer than two creatures on level 1");

                return;
            }

            // Traded with: the loot was rolled into its chain then; the death rolls none again and spills what it holds.
            UWCreatureMaking.TryGetRow(lOData.ObjectClassProperties, lOTraded.Npc.ID, out UWObjectClassProperties.Critter lORow);
            lOTraded.Npc.EnsureContentsLoaded(lOLevel.Masterlist);

            int liCarried = lOTraded.Npc.Contents.Count;

            lOTraded.Npc.NPCLootSpawned = true;
            UWRandom.UseSeed(CreatureRemainsSeed);
            UWCreatureRemains.Leave(lOPlacement, lOData, lOTraded.Npc, lOTraded.Record, lORow, null);

            int liPlaced = lOLog.Count;
            int liRemains = (UWGameSession.Current.Game.Critter.BloodObject(lORow.BloodIndex) >= 0 ? 1 : 0);

            Check.Bool("creature remains: uw1 traded with: no second roll, its own chain spilled ("
                + liCarried + " carried, " + liPlaced + " placed)", liPlaced >= liCarried + liRemains && liPlaced <= liCarried + liRemains + 1, true);

            // No table row: only out of the data, nothing placed, no draw.
            UWTile lOTile = lOLevel.GetTile(lORowless.Npc.TileX, lORowless.Npc.TileY);

            lOLog.Clear();
            UWRandom.UseSeed(CreatureRemainsSeed);

            int liDraw = UWRandom.Next(1000);

            UWRandom.UseSeed(CreatureRemainsSeed);
            UWCreatureRemains.Leave(lOPlacement, lOData, lORowless.Npc, lORowless.Record, null, null);
            Check.Str("creature remains: uw1 without a table row: out of its tile, nothing placed, no draw",
                lOTile.ObjectsInTile.Contains(lORowless.Npc) + " " + lOLog.Count + " " + (UWRandom.Next(1000) == liDraw), "False 0 True");

            // The spill: links cut, the head too, an invisible thing reported unseen, a creature not.
            UWObject lOChest = new UWObject(0x81) { Quantity = 99 };
            UWObject lOLock = new UWObject(0x10F) { Link = 7 };
            UWObject lOApple = new UWObject(0xB7);
            List<string> lOUnseen = new List<string>();

            lOLock.IsHidden = true;

            lOChest.SetContents(new List<UWObject>());
            lOChest.Contents.Add(lOLock);
            lOChest.Contents.Add(lOApple);

            int liOpen = fGoldenMiddleOpenTile(lOLevel);
            int liX8 = ((liOpen % UWWorldScale.TilesPerAxis) << 3) + 3;
            int liY8 = ((liOpen / UWWorldScale.TilesPerAxis) << 3) + 3;
            UWTile lOOpen = lOLevel.GetTile(liX8 >> 3, liY8 >> 3);

            int liSpilled = UWSpillRules.Spill(lOPlacement, lOChest, new List<UWObject>(lOChest.Contents), liX8, liY8,
                UWUnits.ZPosToWorld(lOOpen.FloorHeight * 8), new UWTilePos(liX8 >> 3, liY8 >> 3), true,
                pOItem => lOUnseen.Add("0x" + pOItem.ID.ToString("X")));

            Check.Str("creature remains: uw1 the spill: both down, the chain cut, the head cleared, the invisible lock unseen",
                liSpilled + " " + lOChest.Contents.Count + " " + lOChest.Quantity + " " + lOLock.Link + " [" + string.Join("; ", lOUnseen) + "]",
                "2 0 0 0 [0x10F]");
        }
    }
}
