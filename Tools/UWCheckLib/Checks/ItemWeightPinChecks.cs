using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A THING'S WEIGHT, PINNED (cleanup plan 2 phase B step 11, its eleventh cluster, 2026-11-29): every object lying in a
    /// square of the shipped levels of both games weighed by the second game's ItemWeight (UWTrapRulesUw2, the plates) with the level's
    /// list for its contents, kept per level as a hash in Pins/item-weight.txt. Recorded before ItemWeight became the
    /// inventory's one weight (UWInventoryWeight).
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckItemWeightPin(CheckContext pOContext)
        {
            Check.Group("A thing's weight (every shipped object of both games)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            if (pOContext.Data != null)
                fWeighLevels("uw1", pOContext.Data, lONow);

            if (pOContext.Uw2DataPath != null)
                fWeighLevels("uw2", new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2), lONow);

            fComparePins(pOContext, "item-weight.txt", "item weight", lONow, psKey => psKey.Substring(0, 3));
        }

        private static void fWeighLevels(string psGame, DataImport pOData, SortedDictionary<string, string> pONow)
        {
            for (int liLevel = 0; liLevel < pOData.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOData.Levels[liLevel];

                if (lOLevel == null || lOLevel.Masterlist == null)
                    continue;

                StringBuilder lOText = new StringBuilder();
                uint luHash = 2166136261u;
                long llTotal = 0;
                int liWeighed = 0;

                // The things lying in the squares (a freed record's chain may run in a circle; the game weighs only these).
                List<UWObject> lOLying = new List<UWObject>();

                foreach (UWTile lOTile in lOLevel.TileData)
                {
                    if (lOTile != null && lOTile.ObjectsInTile != null)
                        lOLying.AddRange(lOTile.ObjectsInTile);
                }

                foreach (UWObject lOThing in lOLying)
                {
                    if (lOThing == null)
                        continue;

                    int liAt = lOLevel.Masterlist.IndexOf(lOThing);

                    int liWeight = UWInventoryWeight.GetItemTenthStones(lOThing, pOData.CommonObjectProperties, lOLevel.Masterlist);

                    luHash = (luHash ^ (uint)liAt) * 16777619u;
                    luHash = (luHash ^ (uint)liWeight) * 16777619u;
                    llTotal += liWeight;
                    liWeighed++;
                }

                pONow[psGame + " level " + (liLevel + 1).ToString("D2")] = liWeighed + " things, " + llTotal + " tenths, " + luHash.ToString("X8");
            }
        }
    }
}
