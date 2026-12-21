using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// BODIES BY THE DATA (cleanup plan 2, phase G step G-a1, 2026-12-17): which things have a body is the core's
    /// (UWBodies.HasBody), made with the level build (MakeAllFor) and as UWWorldEdit places a thing (Renew, before
    /// ObjectPlaced) - until then the spawner made a body while it built the picture, by the kind of picture. Per level of
    /// both games the spawner's rule as it stood (fSpawnerRule, kept here only to show the difference) against the core's:
    /// every case where they differ is listed by kind and pinned (Pins/core-bodies.txt), so a change of either shows (D113:
    /// each one decided before the merge). DECIDED 2026-12-17 per user after reading the original: the wall things
    /// (levers, switches, buttons, pull chains, the force field, the special tmap object 0x16F) have a body by the data -
    /// the only difference, pinned as 'only the data's rule'. The core's bodies are those of the Bodies group (UWBodies.Make, the same hit
    /// points). The placement on a made-up level: a chest placed has its body before the views hear of it, a thing without
    /// a height none, a kind changed takes its new body (Renew). Re-record with --only CoreBodies --record when a change is
    /// meant.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckCoreBodies(CheckContext pOContext)
        {
            Check.Group("CoreBodies (phase G step G-a1: which things have a body is the data's, the spawner's rule against it)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);

            if (pOContext.Data != null && pOContext.Data.Levels != null)
            {
                fCoreBodiesOf("uw1", pOContext.Data, null, lONow);
                fCheckCoreBodyPlacement(pOContext.Data);
            }

            if (pOContext.Uw2DataPath != null)
            {
                string lsUw2Exe = DataPath.FindExe(pOContext.Uw2DataPath, UWGameProfiles.Uw2);
                UW3DModelImport lOModels = lsUw2Exe != null ? new UW3DModelImport(lsUw2Exe, UWGameProfiles.Uw2.Models) : null;

                fCoreBodiesOf("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lOModels, lONow);
            }
            else
                Check.Pass("core bodies: uw2", "no second game here: skipped");

            fComparePins(pOContext, "core-bodies.txt", "core bodies", lONow, psKey => psKey.Substring(0, 3));
        }

        /// <summary>The first game's models the spawner drew among the decals' and switches' kinds (fFirstGameModelIndex):
        /// pillar, bridge, gravestone. Every other kind of those two classes was a decal or a switch and had no body.</summary>
        private static bool fFirstGameModelAmongDecals(int piObjectId)
        {
            return piObjectId == 0x160 || piObjectId == UWObjectIds.Bridge || piObjectId == UWEndgameRules.GravestoneObjectId;
        }

        /// <summary>
        /// THE SPAWNER'S RULE UNTIL G-a1, for the comparison only: no picture for a trap or a trigger (but the second game's
        /// shown rune); a door's picture always took a body; a model one with a height that is not the bridge, the arrow or
        /// the bolt; a decal or a switch none; a sprite one with a height that is no creature. A kind is a model in the second
        /// game by its own model table (faces > 1) as UWObjectSpawner.fGet3DModelIndex found it.
        /// </summary>
        private static bool fSpawnerRule(UWObject pOObject, UWCommonObjectProperties pOCommon, bool pbUw2, UW3DModelImport pOUw2Models)
        {
            UWObject.ObjectCategoryEnum leCategory = pOObject.GetCategory();

            if ((leCategory == UWObject.ObjectCategoryEnum.Traps || leCategory == UWObject.ObjectCategoryEnum.Triggers)
                && !(pbUw2 && UWRuneRulesUw2.IsRune(pOObject.ID) && !pOObject.IsHidden))
                return false;

            bool lbHeight = pOCommon != null && pOCommon.TryGet(pOObject.ID, out UWCommonObjectProperties.Entry lOEntry)
                && lOEntry.Height != 0 && lOEntry.IsSolid;

            if (leCategory == UWObject.ObjectCategoryEnum.Doors)
                return true;

            bool lbModel = fFirstGameModelAmongDecals(pOObject.ID) || fUw2Model(pOObject.ID, pbUw2, pOUw2Models);

            if (lbModel)
                return lbHeight && pOObject.ID != UWObjectIds.Bridge && pOObject.ID != UWObjectMechanics.ArrowObjectId
                    && pOObject.ID != UWObjectMechanics.CrossbowBoltObjectId;

            if (leCategory == UWObject.ObjectCategoryEnum.PillarSomeDecalsForceFieldSpecialTmapObj
                || leCategory == UWObject.ObjectCategoryEnum.Switches)
                return false;

            return !UWObjectIds.IsCreature(pOObject.ID) && lbHeight;
        }

        private static bool fUw2Model(int piObjectId, bool pbUw2, UW3DModelImport pOModels)
        {
            if (!pbUw2 || pOModels == null)
                return false;

            int liModel = pOModels.GetObjectModel(piObjectId);
            UW3DModel lOModel = liModel >= 0 ? pOModels.GetModel(liModel) : null;

            return lOModel != null && lOModel.Faces != null && lOModel.Faces.Count > 1;
        }

        /// <summary>Every level: the core's bodies (MakeAllFor) against the spawner's rule, the differing kinds counted.</summary>
        private static void fCoreBodiesOf(string psGame, DataImport pOData, UW3DModelImport pOUw2Models, SortedDictionary<string, string> pONow)
        {
            bool lbUw2 = psGame == "uw2";
            int liMade = 0;
            int liSame = 0;
            int liWrongMade = 0;
            int liNewWorn = 0;
            SortedDictionary<string, int> lOOnlySpawner = new SortedDictionary<string, int>(StringComparer.Ordinal);
            SortedDictionary<string, int> lOOnlyCore = new SortedDictionary<string, int>(StringComparer.Ordinal);

            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null)
                    continue;

                UWBodies lOBodies = new UWBodies();
                int liLevelMade = lOBodies.MakeAllFor(lOLevel, pOData.CommonObjectProperties);

                if (liLevelMade != lOBodies.Count)
                    liWrongMade++;

                liMade += liLevelMade;

                for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
                {
                    for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
                    {
                        UWTile lOTile = lOLevel.GetTile(liX, liY);

                        if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid || lOTile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject lOObject in lOTile.ObjectsInTile)
                        {
                            if (lOObject == null)
                                continue;

                            bool lbCore = lOBodies.Of(lOObject, null, lOLevel) != null;
                            bool lbSpawner = fSpawnerRule(lOObject, pOData.CommonObjectProperties, lbUw2, pOUw2Models);

                            if (lbCore != UWBodies.HasBody(lOObject, pOData.CommonObjectProperties))
                                liWrongMade++;

                            if (lbCore == lbSpawner)
                            {
                                if (lbCore)
                                    liSame++;

                                continue;
                            }

                            // A body only the data gives (a wall thing) takes no harm: quality class 3.
                            if (lbCore && !lOBodies.Of(lOObject, null, lOLevel).Health.IsIndestructible)
                                liNewWorn++;

                            SortedDictionary<string, int> lOInto = lbSpawner ? lOOnlySpawner : lOOnlyCore;
                            string lsKey = "0x" + lOObject.ID.ToString("X3");

                            lOInto[lsKey] = (lOInto.TryGetValue(lsKey, out int liCount) ? liCount : 0) + 1;
                        }
                    }
                }
            }

            Check.Int("core bodies: " + psGame + " a body made for a thing HasBody refuses, or missing for one it gives", liWrongMade, 0);
            Check.Int("core bodies: " + psGame + " bodies only the data gives that a blow can wear (not class 3)", liNewWorn, 0);

            pONow[psGame + " made"] = liMade + " bodies by the data, " + liSame + " where the spawner gave one too";
            pONow[psGame + " only the spawner's rule"] = fKindsText(lOOnlySpawner);
            pONow[psGame + " only the data's rule"] = fKindsText(lOOnlyCore);

            Check.Pass("core bodies: " + psGame, liMade + " bodies by the data; only the spawner's rule: " + fKindsText(lOOnlySpawner)
                + "; only the data's: " + fKindsText(lOOnlyCore));
        }

        private static string fKindsText(SortedDictionary<string, int> pOKinds)
        {
            if (pOKinds.Count == 0)
                return "none";

            StringBuilder lOText = new StringBuilder();

            foreach (KeyValuePair<string, int> lOPair in pOKinds)
            {
                if (lOText.Length > 0)
                    lOText.Append(", ");

                lOText.Append(lOPair.Key).Append(" x").Append(lOPair.Value);
            }

            return lOText.ToString();
        }

        /// <summary>
        /// THE PLACEMENT (UWWorldEdit with the session's bodies) on the first game's level 1: a chest placed has its body
        /// when the views hear of it, a coin (no height) none; the chest's kind changed to a coin, Renew takes its body; a
        /// barrel's kind for the coin, Renew gives the barrel's (its quality class from COMOBJ).
        /// </summary>
        private static void fCheckCoreBodyPlacement(DataImport pOData)
        {
            UWLevel lOLevel = pOData.Levels.Count > 0 ? pOData.Levels[0] : null;
            if (lOLevel == null)
            {
                Check.Fail("core bodies: placement", "no first level");

                return;
            }

            UWTilePos lOTile = fFirstOpenTile(lOLevel, 32, 32);

            if (!lOTile.IsOnMap)
            {
                Check.Fail("core bodies: placement", "no open tile on the first game's level 1");

                return;
            }

            UWCommonObjectProperties lOCommon = pOData.CommonObjectProperties;
            UWBodies lOBodies = new UWBodies();
            UWWorldEdit lOEdit = new UWWorldEdit(new UWTileQueries(lOLevel, pOData)) { Bodies = lOBodies };
            List<string> lOHeard = new List<string>();

            lOEdit.ObjectPlaced += (pOObject, piX, piY) =>
                lOHeard.Add("0x" + pOObject.ID.ToString("X") + (lOBodies.Of(pOObject, null, lOLevel) != null ? " with" : " without"));

            UWObject lOChest = UWObjectFactory.Create(UWObjectMechanics.ChestObjectId, lOCommon, UWObjectFactory.Unset, 20);
            UWObject lOCoin = UWObjectFactory.Create(0xA0, lOCommon);

            try
            {
                lOEdit.Place(lOChest, lOTile.X, lOTile.Y, 3, 3, 0, false,
                    UWWorldEdit.Arrival.Created);
                lOEdit.Place(lOCoin, lOTile.X, lOTile.Y, 4, 4, 0, false,
                    UWWorldEdit.Arrival.Created);

                Check.Str("core bodies: placed, each as the views hear of it", string.Join(", ", lOHeard), "0x15D with, 0xA0 without");

                UWBody lOChestBody = lOBodies.Of(lOChest, null, lOLevel);

                Check.Int("core bodies: the chest's hit points are its quality", lOChestBody != null ? lOChestBody.Health.MaxHealth : -1, 20);

                lOChest.ID = 0xA0;

                Check.Bool("core bodies: a chest become a coin has no body after Renew",
                    lOBodies.Renew(lOChest, lOCommon, lOLevel) == null && lOBodies.Of(lOChest, null, lOLevel) == null, true);

                lOCoin.ID = UWObjectMechanics.BarrelObjectId;
                lOCoin.Quality = 30;

                UWBody lOBarrel = lOBodies.Renew(lOCoin, lOCommon, lOLevel);

                Check.Bool("core bodies: a coin become a barrel has the barrel's body after Renew",
                    lOBarrel != null && lOBodies.Of(lOCoin, null, lOLevel) == lOBarrel && lOBarrel.Health.MaxHealth == 30, true);
            }
            finally
            {
                // The level is the shared data: both things out again.
                lOEdit.Remove(lOChest);
                lOEdit.Remove(lOCoin);
            }
        }
    }
}
