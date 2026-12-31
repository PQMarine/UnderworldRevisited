using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Who an area spell or a
    /// blast strikes comes from the squares and their object lists, as process_area and
    /// damage_square choose it (UnderworldExhumed SPELLS.C) - no physics. Checked on the fake
    /// world's level: the walk order (x, then y, then the list), the square reaching centre +
    /// radius + 1, the caster left out, the count that ends the walk in the middle of a square,
    /// the class 7 spell on the first creature, AREA_RANDOM's roll, its five passes and the
    /// clipping at the map's edge, and the blast's order on one square. On the real level 1: the
    /// tile lists hold the creatures, and the caster's own index is left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckAreaWalk()
        {
            Check.Group("Area walk (UWAreaWalk: process_area, damage_square - cleanup step 4.0)");

            CheckAreaWalkOrder();
            CheckAreaWalkCount();
            CheckAreaWalkClassSeven();
            CheckAreaWalkConfusionCount();
            CheckAreaWalkRandom();
            CheckAreaWalkMapEdge();
            CheckAreaWalkOpenSquares();
            CheckDamageSquare();
        }

        /// <summary>The second game's AREA_OBJECTS (uw2 process_area): every open square handed over with no object,
        /// before that square's list; the first game's walk hands over only the list.</summary>
        private void CheckAreaWalkOpenSquares()
        {
            FakeWorld world = CastWorld();

            world.PutCreature(20, 20, "D");

            List<string> allSeen = new List<string>();

            Session.AreaWalk.Square(world.Level, new UWTilePos(20, 20), 1, 99, UWCritterBrain.PlayerIndex, UWAreaWalk.Objects,
                (tile, target) =>
                {
                    allSeen.Add(world.NameOf(target) + "@" + tile.X + "/" + tile.Z);

                    return false;
                }, true);

            int open = 0;

            for (int x = 19; x <= 21 + 1; x++)
            {
                for (int y = 19; y <= 21 + 1; y++)
                {
                    if (world.Level.GetTile(x, y).TileType != UWTile.TileTypeEnum.solid)
                        open++;
                }
            }

            ExpectInt("area walk uw2: every open square handed over with no object",
                allSeen.FindAll(seen => seen.StartsWith("nothing@")).Count, open);
            ExpectBool("area walk uw2: a square before its list (" + string.Join(", ", allSeen.FindAll(seen => seen.EndsWith("@20/20"))) + ")",
                allSeen.IndexOf("D@20/20") == allSeen.IndexOf("nothing@20/20") + 1, true);
        }

        /// <summary>The fake world of a cast with a handler that notes every creature it is handed
        /// and never counts, so the whole walk shows.</summary>
        private List<string> WalkAll(FakeWorld world, UWTilePos centre, int radius, int type)
        {
            List<string> seen = new List<string>();

            Session.AreaWalk.Square(world.Level, centre, radius, 99, UWCritterBrain.PlayerIndex, type,
                (tile, target) =>
                {
                    seen.Add(world.NameOf(target) + "@" + tile.X + "/" + tile.Z);

                    return false;
                });

            return seen;
        }

        /// <summary>x ascending, within it y ascending, within a square the list order; the square
        /// from centre - 2 to centre + 3 both ways; AREA_CRITTERS hands over no item.</summary>
        private void CheckAreaWalkOrder()
        {
            FakeWorld world = CastWorld();

            world.PutCreature(21, 19, "A");
            world.PutCreature(19, 21, "B");
            world.PutCreature(19, 19, "C");
            world.PutCreature(20, 20, "D");

            UWObject item = new UWObject(0x01) { TileX = 20, TileY = 20 };

            world.Level.GetTile(20, 20).ObjectsInTile.Add(item);
            world.Names[item] = "item";
            world.PutCreature(20, 20, "E");
            world.PutCreature(23, 23, "F");
            world.PutCreature(17, 20, "G");
            world.PutCreature(20, 17, "H");

            List<string> allSeen = WalkAll(world, new UWTilePos(20, 20), 2, UWAreaWalk.Critters);

            ExpectBool("area walk: creatures by x, then y, then the square's list (" + string.Join(", ", allSeen) + ")",
                string.Join(", ", allSeen) == "C@19/19, B@19/21, D@20/20, E@20/20, A@21/19, F@23/23", true);
            ExpectBool("area walk: centre - 3 lies outside, on both axes",
                !allSeen.Exists(seen => seen.StartsWith("G@") || seen.StartsWith("H@")), true);

            allSeen = WalkAll(world, new UWTilePos(20, 20), 2, UWAreaWalk.Objects);

            ExpectBool("area walk: AREA_OBJECTS hands over the item in its place in the list",
                allSeen.IndexOf("item@20/20") == allSeen.IndexOf("D@20/20") + 1
                && allSeen.IndexOf("E@20/20") == allSeen.IndexOf("item@20/20") + 1, true);
        }

        /// <summary>The count ends the walk at once, in the middle of a square; a call that does not
        /// take effect uses none; the caster's own index is no target (shown on level 1 below).</summary>
        private void CheckAreaWalkCount()
        {
            FakeWorld world = CastWorld();

            world.PutCreature(20, 20, "D");
            world.PutCreature(20, 20, "E");
            world.PutCreature(20, 20, "F");
            world.PutCreature(21, 20, "G");

            List<string> hit = new List<string>();

            Session.AreaWalk.Square(world.Level, new UWTilePos(20, 20), 2, 2, UWCritterBrain.PlayerIndex, UWAreaWalk.Critters,
                (tile, target) =>
                {
                    hit.Add(world.NameOf(target));

                    // D finds nothing to act on and passes it on (Smite Undead on the living).
                    return world.NameOf(target) != "D";
                });

            ExpectBool("area walk: count 2 ends after E and F, inside the square (" + string.Join(", ", hit) + ")",
                string.Join(", ", hit) == "D, E, F", true);
        }

        /// <summary>A class 7 spell (count 1): the first creature in the walk takes it; one that
        /// finds nothing to act on passes it on; of two on one square the first in the list; the
        /// tile right in front of the player lies outside the area.</summary>
        private void CheckAreaWalkClassSeven()
        {
            // The player on 10/10 looking north: the centre is 10/14, the square 8..13 / 12..17.
            FakeWorld world = CastWorld();

            world.PutCreature(10, 11, "near");
            world.PutCreature(10, 13, "first");
            world.PutCreature(10, 13, "second");

            Session.AreaSpellRules.CastTargetSpellInArea(4, new FakeSpellHost(world, UWCastContext.ThePlayer));

            ExpectBool("class 7: of two on one square the first in the list takes it",
                world.Log.Contains("target spell 4 on first") && !world.Log.Contains("target spell 4 on second"), true);
            ExpectBool("class 7: the tile right in front of the player is not in the area",
                world.Log.Contains("target spell 4 on near"), false);

            // Smite Undead (minor 2) on a living creature: Missed, the next one takes it.
            world = CastWorld();
            UWNpc living = world.PutCreature(9, 14, "living");

            world.PutCreature(11, 14, "undead");
            world.Answers[living] = UWTargetSpellRules.Result.Missed;

            Session.AreaSpellRules.CastTargetSpellInArea(2, new FakeSpellHost(world, UWCastContext.ThePlayer));

            ExpectInt("class 7: Smite Undead passes the living on to the undead behind it",
                IndexOfSequence(world.Log, "target spell 2 on living", "target spell 2 on undead"), 0);
            ExpectBool("class 7: ... the living one shows no picture", world.Log.Contains("effect 455 at living"), false);

            // A resisted spell (Spent) still uses the cast: nobody after it.
            world = CastWorld();
            UWNpc resists = world.PutCreature(9, 14, "resists");

            world.PutCreature(11, 14, "behind");
            world.Answers[resists] = UWTargetSpellRules.Result.Spent;

            Session.AreaSpellRules.CastTargetSpellInArea(5, new FakeSpellHost(world, UWCastContext.ThePlayer));

            ExpectBool("class 7: a resisted spell is used up on the first",
                world.Log.Contains("target spell 5 on resists") && !world.Log.Contains("target spell 5 on behind"), true);
        }

        /// <summary>Confusion's count is 3d4 creatures: with the lowest roll three of five on one
        /// square, the first three of the list.</summary>
        private void CheckAreaWalkConfusionCount()
        {
            Session.Random.Use(new FixedRandomSource(false));

            try
            {
                FakeWorld world = CastWorld();

                foreach (string name in new[] { "c1", "c2", "c3", "c4", "c5" })
                    world.PutCreature(20, 20, name);

                Session.AreaSpellRules.CastAt(3, UWAreaWalk.Critters, new UWTilePos(20, 20),
                    new FakeSpellHost(world, UWCastContext.ThePlayer));

                ExpectBool("confusion: 3d4 at its lowest confuses the first three of the square",
                    world.Log.Contains("confuse c3") && !world.Log.Contains("confuse c4"), true);
                ExpectInt("confusion: ... three in all", world.Log.FindAll(line => line.StartsWith("confuse")).Count, 3);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>AREA_RANDOM: a square is struck when rand() % (w * h + 3) lies below the count
        /// left; solid squares draw no roll; up to five passes; the count ends the walk.</summary>
        private void CheckAreaWalkRandom()
        {
            FakeWorld world = CastWorld();
            ScriptedAreaRandom random = new ScriptedAreaRandom();
            List<string> struck = new List<string>();

            Session.Random.Use(random);

            try
            {
                // Radius 1: w = h = 3, the walk 19..22 on both axes (16 squares), the roll % 12.
                Session.AreaWalk.Square(world.Level, new UWTilePos(20, 20), 1, 2, UWCritterBrain.PlayerIndex,
                    UWAreaWalk.RandomSquares, (tile, target) => { struck.Add(tile.X + "/" + tile.Z); return true; });

                ExpectInt("AREA_RANDOM: nothing below the count - five passes of 16 rolls", random.Ranges.Count, 80);
                ExpectBool("AREA_RANDOM: each roll % (w * h + 3) = 12", random.Ranges.TrueForAll(range => range == 12), true);
                ExpectInt("AREA_RANDOM: ... and nothing struck", struck.Count, 0);

                // Rolls 1 and 0: 1 below the two left, then 0 below the one left - the count ends
                // the walk.
                random = new ScriptedAreaRandom(1, 0);
                struck.Clear();
                world.Level.GetTile(19, 19).TileType = UWTile.TileTypeEnum.solid;
                Session.Random.Use(random);

                Session.AreaWalk.Square(world.Level, new UWTilePos(20, 20), 1, 2, UWCritterBrain.PlayerIndex,
                    UWAreaWalk.RandomSquares, (tile, target) => { struck.Add(tile.X + "/" + tile.Z); return true; });

                ExpectBool("AREA_RANDOM: the solid square draws no roll, the next two are struck (" + string.Join(", ", struck) + ")",
                    string.Join(", ", struck) == "19/20, 19/21", true);
                ExpectInt("AREA_RANDOM: the count ends the walk at once", random.Ranges.Count, 2);

                // A stroke that does not take effect uses no count: the second pass goes on.
                random = new ScriptedAreaRandom(0);
                struck.Clear();
                Session.Random.Use(random);

                Session.AreaWalk.Square(world.Level, new UWTilePos(20, 20), 1, 1, UWCritterBrain.PlayerIndex,
                    UWAreaWalk.RandomSquares, (tile, target) => { struck.Add(tile.X + "/" + tile.Z); return false; });

                ExpectInt("AREA_RANDOM: a stroke without effect leaves the count, all five passes run",
                    random.Ranges.Count, 75);
                ExpectInt("AREA_RANDOM: ... the one low roll struck once", struck.Count, 1);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>process_area clips the area to the map first; the clipped size is the roll's,
        /// and the walk still runs to x0 + w inclusive.</summary>
        private void CheckAreaWalkMapEdge()
        {
            FakeWorld world = CastWorld();
            ScriptedAreaRandom random = new ScriptedAreaRandom();

            Session.Random.Use(random);

            try
            {
                // Centre 62/62, radius 2: x0 60 + 5 = 65 clips both sizes to 4; the walk 60..63.
                Session.AreaWalk.Square(world.Level, new UWTilePos(62, 62), 2, 1, UWCritterBrain.PlayerIndex,
                    UWAreaWalk.RandomSquares, (tile, target) => false);

                ExpectInt("area walk at the far edge: both sizes clipped to 4 - the roll % 19",
                    random.Ranges.Count > 0 ? random.Ranges[0] : -1, 19);
                ExpectInt("area walk at the far edge: 60..63 on both axes, five passes", random.Ranges.Count, 5 * 16);

                // Centre 1/1, radius 2: x0 and y0 -1 clip both to 0 and the sizes to 4.
                random = new ScriptedAreaRandom();
                Session.Random.Use(random);

                Session.AreaWalk.Square(world.Level, new UWTilePos(1, 1), 2, 1, UWCritterBrain.PlayerIndex,
                    UWAreaWalk.RandomSquares, (tile, target) => false);

                ExpectInt("area walk at the corner 0/0: both sizes 4 - the roll % 19",
                    random.Ranges.Count > 0 ? random.Ranges[0] : -1, 19);
                ExpectInt("area walk at the corner 0/0: 0..4 on both axes, five passes", random.Ranges.Count, 5 * 25);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>damage_square: the player first, then the list as it was - what leaves the square
        /// meanwhile is passed over, what joins it is not struck.</summary>
        private void CheckDamageSquare()
        {
            FakeWorld world = CastWorld();
            UWTile tile = world.Level.GetTile(20, 20);

            world.PutCreature(20, 20, "D");

            UWObject item = new UWObject(0x01) { TileX = 20, TileY = 20 };

            tile.ObjectsInTile.Add(item);
            world.Names[item] = "item";
            world.PutCreature(20, 20, "E");

            List<string> struck = new List<string>();

            UWAreaWalk.DamageSquare(tile, () => struck.Add("player"), obj =>
            {
                struck.Add(world.NameOf(obj));

                // D dies at once: its remains join the square, and the item burns with it.
                if (world.NameOf(obj) == "D")
                {
                    tile.ObjectsInTile.Remove(item);
                    tile.ObjectsInTile.Add(new UWObject(0x01) { TileX = 20, TileY = 20 });
                }
            });

            ExpectBool("damage_square: the player, then the list; gone ones passed over, new ones not struck ("
                + string.Join(", ", struck) + ")", string.Join(", ", struck) == "player, D, E", true);
        }

        /// <summary>On level 1 as loaded: the tile lists hold the creatures, the walk finds the one
        /// on a square, and leaves it out when it is the caster.</summary>
        private void CheckAreaWalkOnLevel(DataImport data)
        {
            Check.Group("Area walk on level 1 (cleanup step 4.0)");

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null || level.TileData == null)
            {
                Check.Bool("area walk on level 1: the level loads", false, true);

                return;
            }

            UWTile tile = null;
            UWObject creature = null;

            foreach (UWTile candidate in level.TileData)
            {
                creature = candidate != null && candidate.ObjectsInTile != null
                    ? candidate.ObjectsInTile.Find(obj => obj != null
                        && UWObjectIds.Major(obj.ID) == UWObjectIds.CreatureMajorClass)
                    : null;

                if (creature != null)
                {
                    tile = candidate;

                    break;
                }
            }

            ExpectBool("area walk on level 1: a tile list holds a creature", creature != null, true);

            if (creature == null)
                return;

            int index = UWAreaWalk.MobileIndexOf(level, creature);
            UWTilePos at = new UWTilePos(tile.X, tile.Z);
            List<UWObject> found = new List<UWObject>();
            UWAreaWalk.Handler note = (tileData, target) =>
            {
                found.Add(target);

                return false;
            };

            ExpectBool("area walk on level 1: the creature has a mobile index (" + index + ")",
                index > UWCritterBrain.PlayerIndex && index < 256, true);

            Session.AreaWalk.Square(level, at, 0, 99, UWCritterBrain.PlayerIndex, UWAreaWalk.Critters, note);
            ExpectBool("area walk on level 1: the player's walk finds it", found.Contains(creature), true);

            found.Clear();
            Session.AreaWalk.Square(level, at, 0, 99, index, UWAreaWalk.Critters, note);
            ExpectBool("area walk on level 1: its own walk leaves it out", found.Contains(creature), false);
        }
    }
}
