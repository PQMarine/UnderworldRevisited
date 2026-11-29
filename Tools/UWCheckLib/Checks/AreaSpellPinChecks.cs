using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE AREA SPELLS, PINNED (cleanup plan 2 phase B step 11, its fourth cluster, 2026-11-29): both games' area spells
    /// on the fake world - the first game's four minors with each target type, the second game's seven with the target
    /// type its table walks, the special weapon's fireball - on five seeds each, with creatures and a loose object in the
    /// area, and what reaches the world and the screen kept per case in Pins/area-spells.txt. Recorded before the copied
    /// helpers were merged into one.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckAreaSpellPin(CheckContext pOContext)
        {
            Check.Group("Area spells (both games on the fake world)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            IUWRandom lIBefore = UWRandom.Source;

            try
            {
                for (int liSeed = 1; liSeed <= 5; liSeed++)
                {
                    foreach (int liType in new[] { 0x00, 0x40, 0x80, 0xC0 })
                    {
                        for (int liMinor = 1; liMinor <= 4; liMinor++)
                            lONow["uw1 minor " + liMinor + " type 0x" + liType.ToString("X2") + " seed " + liSeed] = fAreaCase(liSeed, w =>
                                UWAreaSpellRules.CastAt(liMinor, liType, new UWTilePos(20, 20), new FakeSpellHost(w, UWCastContext.ThePlayer)));
                    }

                    for (int liMinor = 1; liMinor <= 7; liMinor++)
                    {
                        if (!UWAreaSpellRulesUw2.TryGetEntry(liMinor, out UWAreaSpellRulesUw2.Entry lOEntry))
                            continue;

                        foreach (int liType in new[] { 0x00, 0x40, 0x80, 0xC0 })
                            lONow["uw2 minor " + liMinor + " type 0x" + liType.ToString("X2") + " seed " + liSeed] = fAreaCase(liSeed, w =>
                                UWAreaSpellRulesUw2.Cast(liMinor | liType, new FakeSpellHost(w, UWCastContext.ThePlayer)));
                    }

                    lONow["uw2 weapon fireball seed " + liSeed] = fAreaCase(liSeed, w =>
                    {
                        UWAreaSpellRulesUw2.WeaponFireball(w, w.Level.GetTile(20, 20));

                        return true;
                    });
                }
            }
            finally
            {
                UWRandom.Use(lIBefore);
            }

            fComparePins(pOContext, "area-spells.txt", "area spells", lONow, psKey => psKey.Substring(0, 3));
        }

        /// <summary>One cast on the cast world with two creatures and a loose object around 20/20 and as many ahead of the player; the logs and the next roll.</summary>
        private static string fAreaCase(int piSeed, System.Func<FakeWorld, bool> pfCast)
        {
            FakeWorld lOWorld = fCastWorld();
            UWObject lOItem = new UWObject(0x01) { TileX = 21, TileY = 20 };

            lOWorld.PutCreature(19, 20, "A");
            lOWorld.PutCreature(20, 22, "B");
            lOWorld.Level.GetTile(21, 20).ObjectsInTile.Add(lOItem);
            lOWorld.Names[lOItem] = "C";

            // Ahead of the player at 10/10 (the second game's casts and Tremor-like walks centre there): two more and a thing.
            UWObject lOThing = new UWObject(0x01) { TileX = 10, TileY = 15 };

            lOWorld.PutCreature(10, 13, "D");
            lOWorld.PutCreature(11, 14, "E");
            lOWorld.Level.GetTile(10, 15).ObjectsInTile.Add(lOThing);
            lOWorld.Names[lOThing] = "F";

            UWRandom.UseSeed(piSeed);

            bool lbCast = pfCast(lOWorld);

            return lbCast + " | " + string.Join("; ", lOWorld.Log) + " | " + string.Join("; ", lOWorld.Shown.Log) + " | r" + UWRandom.Next(1000);
        }
    }
}
