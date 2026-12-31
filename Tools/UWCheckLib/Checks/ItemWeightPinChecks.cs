using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// A THING'S WEIGHT, PINNED: every object lying in a square of the shipped levels of both games weighed by the second
    /// game's ItemWeight (UWTrapRulesUw2, the plates) with the level's list for its contents, kept per level as a hash in
    /// Pins/item-weight.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckItemWeightPin(CheckContext context)
        {
            Check.Group("A thing's weight (every shipped object of both games)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            if (context.Data != null)
                WeighLevels("uw1", context.Data, now);

            if (context.Uw2DataPath != null)
                WeighLevels("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), now);

            ComparePins(context, "item-weight.txt", "item weight", now, key => key.Substring(0, 3));
        }

        private static void WeighLevels(string game, DataImport data, SortedDictionary<string, string> now)
        {
            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null || level.Masterlist == null)
                    continue;

                StringBuilder text = new StringBuilder();
                uint hash = 2166136261u;
                long total = 0;
                int weighed = 0;

                // The things lying in the squares (a freed record's chain may run in a circle; the game weighs only these).
                List<UWObject> lying = new List<UWObject>();

                foreach (UWTile tile in level.TileData)
                {
                    if (tile != null && tile.ObjectsInTile != null)
                        lying.AddRange(tile.ObjectsInTile);
                }

                foreach (UWObject obj in lying)
                {
                    // A trap or trigger has no contents, its link names what it works on.
                    if (obj == null || UWObjectIds.Major(obj.ID) == UWObjectMechanics.TrapMajorClass)
                        continue;

                    int at = level.Masterlist.IndexOf(obj);

                    int weight = data.GameData.CommonObjectProperties.WeighTenthStones(obj);

                    hash = (hash ^ (uint)at) * 16777619u;
                    hash = (hash ^ (uint)weight) * 16777619u;
                    total += weight;
                    weighed++;
                }

                now[game + " level " + (levelIndex + 1).ToString("D2")] = weighed + " things, " + total + " tenths, " + hash.ToString("X8");
            }
        }
    }
}
