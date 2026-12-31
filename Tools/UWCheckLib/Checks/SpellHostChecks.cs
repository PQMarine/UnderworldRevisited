using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The spell rules on the fake world. The spell host is the
    /// caster (FakeSpellHost below), the creature caster a value (UWCastContext). Checked here
    /// without a scene: Confusion's walk over the targets, Sheet Lightning's
    /// strikes charged to the caster, the class 7 spell on the first creature in process_area's
    /// order, Detect Monsters on the world's creatures, and Tremor's boulders, shake and rumble.
    /// The area spells find the creatures in the fake level's
    /// tile lists (FakeWorld.PutCreature); the walk itself is
    /// checked in AreaWalkChecks.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSpellHost()
        {
            Check.Group("Spells on the world (cleanup step 3.6)");

            CheckCastContext();

            Session.Random.Use(new FixedRandomSource(true));

            try
            {
                CheckAreaConfusion();
                CheckTargetSpellInArea();
                CheckDetectOnWorld();
            }
            finally
            {
                Session.Random.Use(null);
            }

            Session.Random.Use(new FixedRandomSource(false));

            try
            {
                CheckSheetLightningCaster();
                CheckTremorOnWorld();
                CheckAreaSpellsUw2();
            }
            finally
            {
                Session.Random.Use(null);
            }
        }

        /// <summary>The caster as a value: the player's blasts are his, a creature's its own.</summary>
        private static void CheckCastContext()
        {
            ExpectBool("cast: the player is no creature", UWCastContext.ThePlayer.ByCreature, false);
            ExpectInt("cast: the player's blasts are charged to him", UWCastContext.ThePlayer.AttackerIndex,
                UWCritterBrain.PlayerIndex);
            ExpectBool("cast: a creature casts", UWCastContext.Creature(7, UWSpot.Nowhere, 0).ByCreature, true);
            ExpectInt("cast: a creature's blasts are charged to it", UWCastContext.Creature(7, UWSpot.Nowhere, 0).AttackerIndex, 7);
        }

        /// <summary>
        /// THE SECOND GAME'S AREA SPELLS (UWAreaSpellRulesUw2) with every roll at 0: Shockwave
        /// around the player strikes the creature beside him with Casting / 2 + 15 of magic, not the one far off, and
        /// splashes the empty squares; Flame Wind strikes one square per stroke, its count of 10 (no cross); Frost
        /// gives the creature 10 of magic and cold and lays frost on the empty squares without using its count.
        /// </summary>
        private void CheckAreaSpellsUw2()
        {
            FakeWorld world = CastWorld();
            FakeSpellHost host = new FakeSpellHost(world, UWCastContext.ThePlayer);

            world.PutCreature(11, 10, "A");
            world.PutCreature(15, 15, "B");
            Session.AreaSpellRulesUw2.Cast(0x86, host);

            ExpectInt("uw2 shockwave: the creature beside the player takes Casting / 2 + 15 of magic",
                world.BlowLines.FindAll(blow => blow.EndsWith("takes 30 type 3 by " + UWCritterBrain.PlayerIndex)).Count, 1);
            ExpectBool("uw2 shockwave: the empty squares splash", world.Shown.Log.Exists(line => line.StartsWith("effect 459 ")), true);

            world = CastWorld();
            host = new FakeSpellHost(world, UWCastContext.ThePlayer);
            Session.AreaSpellRulesUw2.Cast(0x84, host);

            ExpectInt("uw2 flame wind: ten strokes of 10d6 fire, each on its own square",
                world.Log.FindAll(line => line.StartsWith("strike ") && line.Contains(" 10d6 type 11")).Count, 10);

            world = CastWorld();
            host = new FakeSpellHost(world, UWCastContext.ThePlayer);
            world.PutCreature(10, 13, "F");
            Session.AreaSpellRulesUw2.Cast(0x87, host);

            ExpectInt("uw2 frost: the creature takes 10 of magic and cold",
                world.BlowLines.FindAll(blow => blow.EndsWith("takes 10 type 35 by " + UWCritterBrain.PlayerIndex)).Count, 1);
            ExpectBool("uw2 frost: frost on the empty squares", world.Shown.Log.Exists(line => line.StartsWith("effect 458 ")), true);
        }

        /// <summary>A world for one cast: the player on 10/10 looking north on an open level.</summary>
        private FakeWorld CastWorld()
        {
            FakeWorld world = NightWorld();

            world.Body.Floor = new UWSpot(new UWTilePos(10, 10), 4, 4, 16);

            return world;
        }

        /// <summary>Confusion (minor 3, creatures only) at 20/20: the creature in the area is
        /// confused and shows the sparkle; an object in the area and a creature outside it are
        /// left.</summary>
        private void CheckAreaConfusion()
        {
            FakeWorld world = CastWorld();
            UWObject item = new UWObject(0x01) { TileX = 20, TileY = 20 };

            world.PutCreature(19, 20, "A");
            world.Level.GetTile(20, 20).ObjectsInTile.Add(item);
            world.Names[item] = "B";
            world.PutCreature(30, 30, "C");

            ExpectBool("confusion: cast", Session.AreaSpellRules.CastAt(3, 0x00, new UWTilePos(20, 20),
                new FakeSpellHost(world, UWCastContext.ThePlayer)), true);
            ExpectInt("confusion: the creature in the area is confused and sparkles",
                IndexOfSequence(world.Log, "confuse A", "effect 455 at A"), 0);
            ExpectBool("confusion: the object in the area is left", world.Log.Contains("confuse B"), false);
            ExpectBool("confusion: the creature outside is left", world.Log.Contains("confuse C"), false);

            // Resisted: it counts, without the picture.
            world = CastWorld();
            world.TargetAnswer = UWTargetSpellRules.Result.Spent;
            world.PutCreature(19, 20, "A");
            Session.AreaSpellRules.CastAt(3, 0x00, new UWTilePos(20, 20), new FakeSpellHost(world, UWCastContext.ThePlayer));
            ExpectBool("confusion: resisted, no sparkle", world.Log.Contains("confuse A")
                && !world.Log.Contains("effect 455 at A"), true);
        }

        /// <summary>A class 7 spell in the area (process_area's order): of two creatures on one row
        /// the western one takes it, and only one.</summary>
        private void CheckTargetSpellInArea()
        {
            FakeWorld world = CastWorld();
            FakeSpellHost host = new FakeSpellHost(world, UWCastContext.ThePlayer);
            UWTilePos centre = Session.AreaSpellRules.GetCentreTile(host);

            world.PutCreature(centre.X + 1, centre.Y, "E");
            world.PutCreature(centre.X - 1, centre.Y, "W");

            ExpectBool("target spell in the area: cast", Session.AreaSpellRules.CastTargetSpellInArea(6, host), true);
            ExpectBool("target spell in the area: the western creature takes it",
                world.Log.Contains("target spell 6 on W") && world.Log.Contains("effect 455 at W"), true);
            ExpectBool("target spell in the area: exactly one", world.Log.Contains("target spell 6 on E"), false);
            ExpectInt("target spell in the area: the centre is four tiles north of 10/10", centre.Y, 14);
        }

        /// <summary>Detect Monsters asks the world's creature search: nobody there, "no activity".</summary>
        private void CheckDetectOnWorld()
        {
            FakeWorld world = CastWorld();

            ExpectBool("detect: cast", Session.MiscSpellRules.Track(new FakeSpellHost(world, UWCastContext.ThePlayer), 0x2D), true);
            ExpectBool("detect: nobody near says so", world.Shown.Log.Contains("general 63"), true);
        }

        /// <summary>Sheet Lightning (minor 2, tiles) with the lowest rolls: three strokes on the
        /// first open tiles of the area, 6d5 pure magic each, charged to the caster.</summary>
        private void CheckSheetLightningCaster()
        {
            FakeWorld world = CastWorld();

            Session.AreaSpellRules.CastAt(2, 0x40, new UWTilePos(20, 20), new FakeSpellHost(world, UWCastContext.ThePlayer));

            string first = "strike 18/18 6d5 type " + UWDamageTypes.Magic + " by " + UWCritterBrain.PlayerIndex;

            ExpectBool("sheet lightning: the player's stroke is his (" + first + ")", world.Log.Contains(first), true);
            ExpectInt("sheet lightning: three strokes with the lowest roll",
                world.Log.FindAll(line => line.StartsWith("strike")).Count, 3);
            ExpectInt("sheet lightning: a flash for each", world.Shown.Log.FindAll(line => line.StartsWith("effect 453")).Count, 3);

            world = CastWorld();
            Session.AreaSpellRules.CastAt(2, 0x40, new UWTilePos(20, 20), new FakeSpellHost(world, UWCastContext.Creature(7, UWSpot.Nowhere, 0)));
            ExpectBool("sheet lightning: a creature's stroke is charged to it",
                world.Log.Contains("strike 18/18 6d5 type " + UWDamageTypes.Magic + " by 7"), true);
        }

        /// <summary>Tremor: boulders through the world, then the shake and the rumble.</summary>
        private void CheckTremorOnWorld()
        {
            FakeWorld world = CastWorld();

            ExpectBool("tremor: cast", Session.MiscSpellRules.Cast(UWMiscSpellRules.TremorSpell, 0,
                new FakeSpellHost(world, UWCastContext.ThePlayer)), true);
            ExpectBool("tremor: boulders fall", world.Log.Exists(line => line.StartsWith("boulder")), true);
            ExpectInt("tremor: then the shake (0x28) and the rumble (0x12)",
                IndexOfSequence(world.Shown.Log, "shake 40", "sound 18"), 0);
        }
    }
}
