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
        /// THE CREATURES THE CORE MAKES (cleanup plan 2, phase D step W4, 2026-12-01): on every level of both games, in the
        /// level build's order (tiles row by row, the solid ones left out, each tile's list in order), which creature gets
        /// an actor from UWCreatureMaking and its body's hit points (maximum, current, armour, defence, resistances) - pinned
        /// per level in Pins/creature-making.txt. The rules came from the spawner unchanged; the pin holds them while the
        /// actors move to the level build. Re-record with --only CreatureMaking --record when a change is meant.
        /// </summary>
        private static void fCheckCreatureMaking(CheckContext pOContext)
        {
            Check.Group("Creature making (which creature gets a body and a brain, its hit points, per level, pinned)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            if (pOContext.Data != null && pOContext.Data.Levels != null)
                fCreatureMakingOf("uw1", pOContext.Data, UWGame.Uw1, lONow);

            if (pOContext.Uw2DataPath != null)
                fCreatureMakingOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), UWGame.Uw2, lONow);
            else
                Check.Pass("creature making: uw2", "no second game here: skipped");

            fComparePins(pOContext, "creature-making.txt", "creature making", lONow, lsKey => lsKey.Substring(0, 3));
        }

        private static void fCreatureMakingOf(string psGame, DataImport pOData, UWGame peGame, SortedDictionary<string, string> pONow)
        {
            int liMade = 0;
            int liLeft = 0;
            int liPrepareWrong = 0;
            Dictionary<int, UWObject> lOFirst = new Dictionary<int, UWObject>();
            UWGameSession lOServices = new UWGameSession(pOData.GameData, 0x1234);

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                StringBuilder lOText = new StringBuilder();
                int liLevelMade = 0;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid || lOTile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (lOObject == null || !UWObjectIds.IsCreature(lOObject.ID))
                                continue;

                            if (!UWCreatureMaking.TryGetRow(pOData.ObjectClassProperties, lOObject.ID, out UWObjectClassProperties.Critter lORow))
                            {
                                liLeft++;
                                lOText.Append(liX).Append('/').Append(liY).Append(" 0x").Append(lOObject.ID.ToString("X")).Append(" none;");

                                continue;
                            }

                            UWHealth lOHealth = UWCreatureMaking.MakeHealth(lOObject.ID, lOObject as UWNpc, lORow, pOData.CommonObjectProperties, peGame);

                            liMade++;
                            liLevelMade++;

                            if (lOObject is UWNpc && !lOFirst.ContainsKey(liLevel))
                                lOFirst[liLevel] = lOObject;
                            lOText.Append(liX).Append('/').Append(liY).Append(" 0x").Append(lOObject.ID.ToString("X")).Append(' ')
                                .Append(lOHealth.MaxHealth).Append(',').Append(lOHealth.CurrentHealth).Append(',').Append(lOHealth.Armour).Append(',')
                                .Append(lOHealth.Defence).Append(',').Append(lOHealth.Resistances).Append(';');
                        }
                    }
                }

                if (lOText.Length > 0)
                    pONow[string.Format("{0} level {1:00}", psGame, liLevel + 1)] = liLevelMade + " made, " + fGoldenHash(lOText.ToString());

                // The level build's making (UWLevelActors.BuildFrom, phase D step W4b; joined by the data since phase G step
                // G-f1a): the same creatures, all in the world without a picture, each found by its object, leaving with it.
                UWLevelActors lOActors = new UWLevelActors();
                int liPrepared = lOActors.BuildFrom(lOLevel, pOData.ObjectClassProperties, pOData.CommonObjectProperties, peGame, null,
                    lOServices);

                if (liPrepared != liLevelMade || lOActors.Count != liLevelMade)
                    liPrepareWrong++;

                for (int liAt = 0; liAt < lOActors.Count; liAt++)
                    if (lOActors.Active[liAt].HasPicture || lOActors.Active[liAt].Joined != lOActors)
                        liPrepareWrong++;

                if (lOFirst.TryGetValue(liLevel, out UWObject lOFirstMade))
                {
                    UWCreatureActor lOTaken = lOActors.MadeFor(lOFirstMade);

                    lOActors.LeaveObject(lOFirstMade);

                    if (lOTaken == null || lOTaken.Npc != lOFirstMade || lOActors.MadeFor(lOFirstMade) != null || lOTaken.Joined != null
                        || lOActors.Count != liPrepared - 1)
                        liPrepareWrong++;

                    lOActors.Clear();

                    if (lOActors.Count != 0 || lOActors.AtIndex(lOTaken != null ? lOTaken.Index : 0) != null)
                        liPrepareWrong++;
                }
            }

            Check.Int("creature making: " + psGame + " levels whose build prepares other creatures than made here", liPrepareWrong, 0);
            Check.Pass("creature making: " + psGame, liMade + " creatures get a body and a brain, " + liLeft + " stay pictures");
        }
    }
}
