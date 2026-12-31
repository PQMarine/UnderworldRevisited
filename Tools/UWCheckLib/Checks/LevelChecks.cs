using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The level's own rules: the sight line, the respawn distance, the map rewrite, the order
    /// of the allocated mobiles, the scatter, the object limit, a creature made in code and the
    /// removal of a one-shot chain.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SIGHT LINE (UWTilePath.TestBetweenPoints, TestBetweenPoints_seg006_1477_1BD1 with
        /// TestTileTraversal_seg006_1056) on a small map made up here: a corridor of three tiles
        /// running east at y 10, floor 2, the line at zpos 40 through the tile centres.
        /// </summary>
        private static void CheckSightLine()
        {
            Check.Group("Sight line");

            const int Z = 40;
            int x0 = (10 * 8) + 4;
            int x2 = (12 * 8) + 4;
            int y = (10 * 8) + 4;

            UWTile[] map = SightMap(UWTile.TileTypeEnum.open, 2);
            ExpectBool("sight: along an open corridor",
                UWTilePath.TestBetweenPoints(map, x0, y, Z, x2, y, Z), true);

            map = SightMap(UWTile.TileTypeEnum.solid, 2);
            ExpectBool("sight: a solid tile in between",
                UWTilePath.TestBetweenPoints(map, x0, y, Z, x2, y, Z), false);

            // A diagonal tile in the middle: 0x13 (se) closes west and north, 0x15 (sw) east and
            // north - the line east enters by the west and leaves by the east.
            map = SightMap(UWTile.TileTypeEnum.diagonal_se, 2);
            ExpectBool("sight: into a diagonal by its closed side",
                UWTilePath.TestBetweenPoints(map, x0, y, Z, x2, y, Z), false);

            map = SightMap(UWTile.TileTypeEnum.diagonal_sw, 2);
            ExpectBool("sight: out of a diagonal by its closed side",
                UWTilePath.TestBetweenPoints(map, x0, y, Z, x2, y, Z), false);

            // From the south into the middle tile: se has its south open, nw closes it.
            int ySouth = (9 * 8) + 4;
            int xMid = (11 * 8) + 4;

            map = SightMap(UWTile.TileTypeEnum.diagonal_se, 2);
            map[(9 * 64) + 11] = SightTile((9 * 64) + 11, UWTile.TileTypeEnum.open, 2);
            ExpectBool("sight: into a diagonal by an open side",
                UWTilePath.TestBetweenPoints(map, xMid, ySouth, Z, xMid, y, Z), true);

            map = SightMap(UWTile.TileTypeEnum.diagonal_nw, 2);
            map[(9 * 64) + 11] = SightTile((9 * 64) + 11, UWTile.TileTypeEnum.open, 2);
            ExpectBool("sight: the same side closed on the other diagonal",
                UWTilePath.TestBetweenPoints(map, xMid, ySouth, Z, xMid, y, Z), false);

            // A slope closes no side (0x20).
            map = SightMap(UWTile.TileTypeEnum.slope_e, 2);
            ExpectBool("sight: a slope lets it through",
                UWTilePath.TestBetweenPoints(map, x0, y, Z, x2, y, Z), true);

            // A floor above the line: zpos 40 is level 5, a floor of 8 stops it.
            map = SightMap(UWTile.TileTypeEnum.open, 8);
            ExpectBool("sight: a floor higher than the line",
                UWTilePath.TestBetweenPoints(map, x0, y, Z, x2, y, Z), false);
        }

        /// <summary>A tile as a level's reading builds it: type in the low nibble, floor in the
        /// next.</summary>
        private static UWTile SightTile(int index, UWTile.TileTypeEnum type, int floor)
        {
            return new UWTile(index, (uint)(((floor & 0xF) << 4) | ((int)type & 0xF)), new ushort[64]);
        }

        /// <summary>All solid, the corridor 10..12 / 10 open at floor 2, its middle tile of the
        /// given type and floor.</summary>
        private static UWTile[] SightMap(UWTile.TileTypeEnum middle, int middleFloor)
        {
            UWTile[] map = new UWTile[64 * 64];

            for (int at = 0; at < map.Length; at++)
                map[at] = SightTile(at, UWTile.TileTypeEnum.solid, 0);

            map[(10 * 64) + 10] = SightTile((10 * 64) + 10, UWTile.TileTypeEnum.open, 2);
            map[(10 * 64) + 11] = SightTile((10 * 64) + 11, middle, middleFloor);
            map[(10 * 64) + 12] = SightTile((10 * 64) + 12, UWTile.TileTypeEnum.open, 2);

            return map;
        }

        /// <summary>
        /// WHERE A RESPAWN TRAP FIRES (UWRespawnRules.IsNearPlayer,
        /// CheckIfWithin8TilesFromObject_ovr153_14C4): only when it is NOT near the player -
        /// near meaning fewer than eight tiles on both axes. The player stands on 10/10.
        /// </summary>
        private void CheckRespawnDistance(DataImport data)
        {
            Check.Group("Respawn distance");

            UWTilePos player = new UWTilePos(10, 10);

            ExpectBool("respawn: seven tiles east is near", Session.RespawnRules.IsNearPlayer(player, 17, 10), true);
            ExpectBool("respawn: eight tiles east is not", Session.RespawnRules.IsNearPlayer(player, 18, 10), false);
            ExpectBool("respawn: eight tiles south is not", Session.RespawnRules.IsNearPlayer(player, 10, 2), false);
            ExpectBool("respawn: seven on both axes is still near", Session.RespawnRules.IsNearPlayer(player, 3, 3), true);
            ExpectBool("respawn: the player's own tile is near", Session.RespawnRules.IsNearPlayer(player, 10, 10), true);

            // The game clock at real time (seg034_2F89_4E adds the PIT ticks per frame): a tick
            // of 21 seconds is 21 * 256 units, 2,394 seconds were 613,021 in the original.
            ExpectInt("clock: a player tick is 21 seconds of 256 units", UWPlayerTick.PitTicks, 5376);
            ExpectInt("clock: a game minute is 60 real seconds", UWGameClock.UnitsPerMinute / UWPlayerTick.PitTicksPerSecond, 60);

            // Tybal's orb (UWTybalOrbRules): level 7 is index 6, and a broken orb stands nowhere.
            bool orbWas = Session.Story.OrbDestroyed;
            Session.Story.OrbDestroyed = false;
            ExpectBool("orb: stands in the lair, level 7 = index 6", Session.TybalOrbRules.OrbStands(6), true);
            ExpectBool("orb: not on level 8 (index 7, the old mistake)", Session.TybalOrbRules.OrbStands(7), false);
            Session.Story.OrbDestroyed = true;
            ExpectBool("orb: broken, it stands nowhere", Session.TybalOrbRules.OrbStands(6), false);
            ExpectInt("orb: Tybal at 120 is left with 61", UWTybalOrbRules.WeakenedHitPoints(120), 61);
            Session.Story.OrbDestroyed = orbWas;
            UWCommonObjectProperties.Entry orbRock;
            ExpectBool("orb: the orb rock is used on what it hits when thrown",
                data.GameData.CommonObjectProperties != null && data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.OrbRockObjectId, out orbRock) && orbRock.UsedWhenThrown, true);

            // The head bob (PlayerMotion_seg034_2F89_604): table 1 3 4 3 1 -3 0 0 twice, factor
            // speed * 8 / full - 1, at least 2, nothing at a quarter of the full speed or below.
            ExpectInt("head bob: full speed, top of the step", UWHeadBobRules.GetOffset(32f, 200f, 200f), 28);
            ExpectInt("head bob: full speed, the dip", UWHeadBobRules.GetOffset(80f, 200f, 200f), -21);
            ExpectInt("head bob: slow walk keeps factor 2", UWHeadBobRules.GetOffset(32f, 60f, 200f), 8);
            ExpectInt("head bob: a quarter of the speed does not bob", UWHeadBobRules.GetOffset(32f, 50f, 200f), 0);
            ExpectInt("head bob: two steps a second", UWHeadBobRules.GetOffset(160f, 200f, 200f), 28);
            ExpectInt("head bob: a measured speed above full is capped", UWHeadBobRules.GetOffset(32f, 900f, 200f), 28);
            ExpectInt("head bob smooth: passes through the table at a step", (int)System.Math.Round(UWHeadBobRules.GetSmoothOffset(32f, 200f, 200f)), 28);
            ExpectBool("head bob smooth: between 4 and 3 lies between 28 and 21",
                UWHeadBobRules.GetSmoothOffset(40f, 200f, 200f) < 28f && UWHeadBobRules.GetSmoothOffset(40f, 200f, 200f) > 21f, true);

            // The weapon jitter levels (seg036_3087_245D): speed * 2 / 0x31F + 1 against 0x3AC.
            ExpectInt("weapon jitter: standing is level 0", UWHeadBobRules.GetWeaponJitterLevel(0f), 0);
            ExpectInt("weapon jitter: 40 per cent is level 1", UWHeadBobRules.GetWeaponJitterLevel(0.4f), 1);
            ExpectInt("weapon jitter: 60 per cent is level 2", UWHeadBobRules.GetWeaponJitterLevel(0.6f), 2);
            ExpectInt("weapon jitter: full speed is level 3", UWHeadBobRules.GetWeaponJitterLevel(1f), 3);
            ExpectInt("weapon jitter: level 1 rolls 0 to 4", UWHeadBobRules.GetWeaponJitterRange(1), 5);
            ExpectInt("weapon jitter: level 3 keeps the last", UWHeadBobRules.GetWeaponJitterRange(3), -1);
        }

        /// <summary>UWLevel.MarkTileVisited writes a discovered tile again, as seg017_1FDD_DBC does
        /// (a lowered water basin must not stay water on the map); a marker our host
        /// does not recognise is kept. The byte is put back afterwards.</summary>
        private void CheckMapRewrite(DataImport data)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;

            if (level == null)
                return;

            level.EnsureAutomap();

            int x = -1, y = -1;

            for (int at = 0; at < 4096 && x < 0; at++)
            {
                if (level.TileData[at] != null && level.TileData[at].TileType == UWTile.TileTypeEnum.open)
                {
                    x = at % 64;
                    y = at / 64;
                }
            }

            int index = (y * 64) + x;
            byte kept = level.AutomapTiles[index];

            level.AutomapTiles[index] = 0;
            level.MarkTileVisited(x, y, UWLevel.MapDisplayWater);
            ExpectInt("map rewrite: discovered as water", level.AutomapTiles[index] >> 4, UWLevel.MapDisplayWater);

            level.MarkTileVisited(x, y, UWLevel.MapDisplayClear);
            ExpectInt("map rewrite: seen again after the change, no longer water", level.AutomapTiles[index] >> 4, 0);

            level.AutomapTiles[index] = (byte)((UWLevel.MapDisplayDoor << 4) | 1);
            level.MarkTileVisited(x, y, UWLevel.MapDisplayWater);
            ExpectInt("map rewrite: a door we cannot see is kept, the terrain renewed",
                level.AutomapTiles[index] >> 4, UWLevel.MapDisplayDoor | UWLevel.MapDisplayWater);

            level.AutomapTiles[index] = (byte)((UWLevel.MapDisplayStair << 4) | 1);
            level.MarkTileVisited(x, y, UWLevel.MapDisplayWater);
            ExpectInt("map rewrite: a stair the original's rule does not find is cleared",
                level.AutomapTiles[index] >> 4, UWLevel.MapDisplayWater);

            level.AutomapTiles[index] = kept;

            // The stair marker by the original's rule, a wall picture with a stair texture: the
            // stairs down at 27/20 have one, the water hole into level 2 at 47/53 only a trigger
            // and a teleport (so the map there shows no black and red specks).
            UWTileQueries queries = new UWTileQueries(level, data, Session);

            ExpectBool("map stair: level 1 27/20, the stairs down", queries.HasStairMarker(level.GetTile(27, 20)), true);
            ExpectBool("map stair: level 1 47/53, the water hole, none", queries.HasStairMarker(level.GetTile(47, 53)), false);
        }

        /// <summary>UWLevel.GetActiveMobileOrder: the list of allocated mobiles at
        /// 0x7AFC, in whose order Tyball's death takes the first creature of each whoami - on
        /// level 7 the 209 guard #222 comes before #223 and #200, as the original removed.</summary>
        private static void CheckActiveMobileOrder(DataImport data)
        {
            Check.Group("Allocated mobiles");

            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 6 ? data.Session.World.Levels[6] : null;

            if (level == null)
            {
                ExpectBool("mobile order: level 7 loaded", false, true);
                return;
            }

            ExpectBool("mobile order: 209 guard #222 before #223",
                level.GetActiveMobileOrder(222) < level.GetActiveMobileOrder(223), true);
            ExpectBool("mobile order: #223 before #200",
                level.GetActiveMobileOrder(223) < level.GetActiveMobileOrder(200), true);
            ExpectBool("mobile order: 219 guard #216 before #202",
                level.GetActiveMobileOrder(216) < level.GetActiveMobileOrder(202), true);
            ExpectBool("mobile order: 220 guard #197 before #247",
                level.GetActiveMobileOrder(197) < level.GetActiveMobileOrder(247), true);
            ExpectInt("mobile order: #197 is the second entry", level.GetActiveMobileOrder(197), 1);
        }

        private void CheckScatter()
        {
            Check.Group("Scatter around a point");

            int spotX;
            int spotY;
            int minX = int.MaxValue, maxX = int.MinValue;

            for (int run = 0; run < 2000; run++)
            {
                Session.ScatterRules.TryPickSpot(100, 200, UWScatterRules.LootRadius, (x, y) => true, out spotX, out spotY);
                minX = Math.Min(minX, spotX);
                maxX = Math.Max(maxX, spotX);
            }

            ExpectInt("scatter: loot reaches centre - 6", minX, 94);
            ExpectInt("scatter: loot reaches centre + 6", maxX, 106);
            ExpectBool("scatter: no spot fits after 24 tries",
                Session.ScatterRules.TryPickSpot(100, 200, 4, (x, y) => false, out spotX, out spotY), false);
            ExpectInt("scatter: then the point itself", spotX * 1000 + spotY, 100200);
        }

        private void CheckObjectLimit(DataImport data)
        {
            Check.Group("Object limit (GetFreeObject, CullObjects)");

            ExpectBool("limit: range 3 spares the player's own tile",
                UWObjectLimitRules.TileQualifies(10, 10, 10, 10, UWObjectLimitRules.CullRange), false);
            ExpectBool("limit: range 3 takes distance 8 (the apples on 50/2, per the original)",
                UWObjectLimitRules.TileQualifies(14, 14, 10, 10, UWObjectLimitRules.CullRange), true);
            ExpectBool("limit: range 3 spares distance 7 (51/2 kept its apples)",
                UWObjectLimitRules.TileQualifies(13, 14, 10, 10, UWObjectLimitRules.CullRange), false);
            ExpectBool("limit: range 3 takes distance 8 in a column too",
                UWObjectLimitRules.TileQualifies(10, 18, 10, 10, UWObjectLimitRules.CullRange), true);

            UWCommonObjectProperties properties = data.GameData.CommonObjectProperties;
            UWObject potion = new UWObject(0xBB);
            UWObject key = new UWObject(0x100);
            UWObject protectedItem = new UWObject(0xB3) { DoorDirection = true };

            ExpectBool("limit: a potion stays at range 3 (priority 6 - none went in the original)",
                Session.ObjectLimitRules.Culls(potion, UWObjectLimitRules.CullRange, properties, null), false);
            ExpectBool("limit: a key stays at range 3 (priority 12)",
                Session.ObjectLimitRules.Culls(key, UWObjectLimitRules.CullRange, properties, null), false);
            ExpectBool("limit: word 0 bit 13 protects",
                Session.ObjectLimitRules.Culls(protectedItem, UWObjectLimitRules.CullRange, properties, null), false);

            bool fits = true;
            string counts = string.Empty;

            for (int level = 0; data.Session.World.Levels != null && level < data.Session.World.Levels.Count; level++)
            {
                int mobile;
                int staticCount;

                UWObjectLimitRules.CountUsage(data.Session.World.Levels[level], out mobile, out staticCount);
                counts += string.Format(" {0}:{1}/{2}", level + 1, mobile, staticCount);
                fits &= mobile <= UWObjectLimitRules.MobileSlots && staticCount <= UWObjectLimitRules.StaticSlots;
            }

            ExpectBool("limit: every fresh level fits its slots (mobile/static)" + counts, fits, true);
        }

        /// <summary>
        /// A CREATURE MADE IN CODE (zeroed records made a summoned monster turn hostile): it starts
        /// as ovr101_5E sets it up, whatever it held before.
        /// </summary>
        private void CheckNewCreature()
        {
            Check.Group("New creatures");

            UWNpc npc = new UWNpc(70) { Attitude = 3, IsAlly = true, Goal = 4 };

            npc.InitialiseAsNew(40, 0, Session.Game.Critter);

            ExpectInt("creature: new, attitude 2", npc.Attitude, 2);
            ExpectInt("creature: new, goal 8", npc.Goal, 8);
            ExpectBool("creature: new, no ally bit of its own", npc.IsAlly, false);
            ExpectInt("creature: new, hit points vitality * 0x10 / 0x20 at the lowest roll", npc.HitPoints, 20);
            ExpectInt("creature: new, home post x 0x20", npc.HomeX, 0x20);
            ExpectInt("creature: new, home post y 0x20", npc.HomeY, 0x20);
        }

        /// <summary>UWTrapChainRemoval on the lever of level 3, 52/13: its use
        /// trigger is one-shot, and the original's save after it shows the whole chain gone - the
        /// lever's link 0, the trigger, the three change terrain traps, the text trap and both move
        /// triggers on the free list, the traps out of 44/12, 44/8 and 46/7. The check changes
        /// the level; the runner reloads the world afterwards (MutatesData).</summary>
        private static void CheckOneShotChainRemoval(DataImport data)
        {
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 2 ? data.Session.World.Levels[2] : null;
            UWObject lever = level?.GetTile(52, 13)?.ObjectsInTile?.Find(at => at.ID == 0x175);

            if (lever == null)
            {
                Fail("one-shot chain: the lever on level 3, 52/13", "not found");
                return;
            }

            List<UWObject> master = level.Masterlist;
            UWObject trigger = UWObjectMechanics.GetLinkedObject(lever, master);
            UWObject trap = trigger != null ? UWObjectMechanics.GetLinkedObject(trigger, master) : null;
            List<int> chain = new List<int>();

            for (UWObject at = trigger; at != null && chain.Count < 16; at = UWObjectMechanics.GetLinkedObject(at, master))
                chain.Add(master.IndexOf(at));

            ExpectInt("one-shot chain: trigger, three terrain traps, text trap, two move triggers", chain.Count, 7);

            UWTrapRules.RemoveOneShotTrap(trigger, trap, level);

            ExpectInt("one-shot chain: the lever's link is 0", lever.Quantity, 0);
            ExpectBool("one-shot chain: every object of it is on the free list",
                chain.TrueForAll(at => level.IsStaticSlotFree(at)), true);

            foreach ((int x, int y) in new[] { (44, 12), (44, 8), (46, 7) })
                ExpectBool(string.Format("one-shot chain: no terrain trap left in {0}/{1}", x, y),
                    level.GetTile(x, y).ObjectsInTile.Exists(at => at.ID == UWObjectMechanics.ChangeTerrainTrapId), false);
        }
    }
}
