using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE AREA SPELLS, PINNED: both games' area spells
    /// on the fake world - the first game's four minors with each target type, the second game's seven with the target
    /// type its table walks, the special weapon's fireball - on five seeds each, with creatures and a loose object in the
    /// area, and what reaches the world and the screen kept per case in Pins/area-spells.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckAreaSpellPin(CheckContext context)
        {
            Check.Group("Area spells (both games on the fake world)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            IUWRandom before = Session.Random.Active;

            try
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    foreach (int type in new[] { 0x00, 0x40, 0x80, 0xC0 })
                    {
                        for (int minor = 1; minor <= 4; minor++)
                            now["uw1 minor " + minor + " type 0x" + type.ToString("X2") + " seed " + seed] = AreaCase(seed, w =>
                                Session.AreaSpellRules.CastAt(minor, type, new UWTilePos(20, 20), new FakeSpellHost(w, UWCastContext.ThePlayer)));
                    }

                    for (int minor = 1; minor <= 7; minor++)
                    {
                        if (!UWAreaSpellRulesUw2.TryGetEntry(minor, out UWAreaSpellRulesUw2.Entry entry))
                            continue;

                        foreach (int type in new[] { 0x00, 0x40, 0x80, 0xC0 })
                            now["uw2 minor " + minor + " type 0x" + type.ToString("X2") + " seed " + seed] = AreaCase(seed, w =>
                                Session.AreaSpellRulesUw2.Cast(minor | type, new FakeSpellHost(w, UWCastContext.ThePlayer)));
                    }

                    now["uw2 weapon fireball seed " + seed] = AreaCase(seed, w =>
                    {
                        Session.AreaSpellRulesUw2.WeaponFireball(w, w.Level.GetTile(20, 20));

                        return true;
                    });
                }
            }
            finally
            {
                Session.Random.Use(before);
            }

            ComparePins(context, "area-spells.txt", "area spells", now, key => key.Substring(0, 3));
        }

        /// <summary>One cast on the cast world with two creatures and a loose object around 20/20 and as many ahead of the player; the logs and the next roll.</summary>
        private string AreaCase(int seed, System.Func<FakeWorld, bool> cast)
        {
            FakeWorld world = CastWorld();
            UWObject item = new UWObject(0x01) { TileX = 21, TileY = 20 };

            world.PutCreature(19, 20, "A");
            world.PutCreature(20, 22, "B");
            world.Level.GetTile(21, 20).ObjectsInTile.Add(item);
            world.Names[item] = "C";

            // Ahead of the player at 10/10 (the second game's casts and Tremor-like walks centre there): two more and a thing.
            UWObject obj = new UWObject(0x01) { TileX = 10, TileY = 15 };

            world.PutCreature(10, 13, "D");
            world.PutCreature(11, 14, "E");
            world.Level.GetTile(10, 15).ObjectsInTile.Add(obj);
            world.Names[obj] = "F";

            Session.Random.Reseed(seed);

            bool castResult = cast(world);

            return castResult + " | " + string.Join("; ", world.Log) + " | " + string.Join("; ", world.Shown.Log) + " | r" + Session.Random.Next(1000);
        }
    }
}
