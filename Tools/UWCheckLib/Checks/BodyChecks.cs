using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE'S BODIES: what a blow lands on, kept in UWBody, the things' bodies by the session world (UWBodies) and a
    /// creature's by its
    /// actor. Pinned per level of both games (Pins/bodies.txt): every thing's body as UWBodies.Make makes it from the data
    /// (hit points, quality type and class, the protected bit, whether it shrugs off every blow, its condition word). The
    /// rules on level 1: a blow and its events in order, the broken thing out of play and the broken door still in it, the
    /// spike before the hit points with the shifted damage, class 3 and bit 13, the creature's body handing the blow to its
    /// mind (DamageNPC) and asking its death machine, the registry, and the remains' tile. Re-record with
    /// --only Bodies --record when a change is meant.
    ///
    /// BY THE SLOT: the bodies are kept under their thing's slot in the level's list
    /// (UWSlotMap) - every lying thing of every level of both games has one, none is kept by reference; and the table's
    /// own rules on a made-up level (CheckSlotMap).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckBodies(CheckContext context)
        {
            Check.Group("Bodies (phase D step W8: the core's bodies, the things' per level pinned, the blow's rules)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            if (context.Data != null && context.Data.Session.World.Levels != null)
            {
                BodiesOf("uw1", context.Data, now);
                CheckBodyRules(context.Data);
                CheckSlotMap();
            }

            if (context.Uw2DataPath != null)
                BodiesOf("uw2", new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), now);
            else
                Check.Pass("bodies: uw2", "no second game here: skipped");

            ComparePins(context, "bodies.txt", "bodies", now, key => key.Substring(0, 3));
        }

        /// <summary>Every thing of every level (no creature), in the level build's order, with the body the data gives it;
        /// the registry keeps each under its object.</summary>
        private void BodiesOf(string game, DataImport data, SortedDictionary<string, string> now)
        {
            int made = 0;
            int registryWrong = 0;
            int withoutSlot = 0;

            for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                if (level == null)
                    continue;

                StringBuilder text = new StringBuilder();
                UWBodies bodies = new UWBodies(Session);
                int levelMade = 0;

                for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
                {
                    for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                    {
                        UWTile tile = level.GetTile(x, y);

                        if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid || tile.ObjectsInTile == null)
                            continue;

                        foreach (UWObject obj in tile.ObjectsInTile)
                        {
                            if (obj == null || UWObjectIds.IsCreature(obj.ID))
                                continue;

                            UWBody body = bodies.MakeFor(obj, data.GameData.CommonObjectProperties, level);
                            UWHealth health = body.Health;

                            if (bodies.Of(obj, null, level) != body)
                                registryWrong++;

                            made++;
                            levelMade++;
                            text.Append(x).Append('/').Append(y).Append(" 0x").Append(obj.ID.ToString("X")).Append(' ')
                                .Append(health.MaxHealth).Append(',').Append(health.QualityType).Append(',').Append(health.QualityClass)
                                .Append(health.IsProtected ? ",P" : ",-").Append(health.IsIndestructible ? "I," : "-,")
                                .Append(health.GetConditionStringIndex()).Append(';');
                        }
                    }
                }

                if (bodies.Count > levelMade)
                    registryWrong++;

                withoutSlot += bodies.WithoutSlot;

                if (text.Length > 0)
                    now[string.Format("{0} level {1:00}", game, levelIndex + 1)] = levelMade + " bodies, " + GoldenHash(text.ToString());
            }

            Check.Int("bodies: " + game + " things the registry does not hand back", registryWrong, 0);
            Check.Int("bodies: " + game + " lying things whose body is not kept under their slot in the level's list", withoutSlot, 0);
            Check.Pass("bodies: " + game, made + " things get a body by the data, each kept under its slot");
        }

        /// <summary>
        /// THE TABLE BY SLOT (UWSlotMap) on a level made without a file: a value under its object's slot, found by
        /// the object and by the slot's number; by reference what has no slot; a slot handed on never gives the old
        /// object's value and the old one's stays findable by its object; a value kept under a slot its object left is
        /// found and removed; the whole table anew from a list; without a level everything by reference.
        /// </summary>
        private static void CheckSlotMap()
        {
            UWLevel level = new UWLevel(0);

            level.MakeObjectStore();

            int slotA = UWLevArkLayout.MobileCount + 10;
            int slotB = UWLevArkLayout.MobileCount + 20;
            UWObject a = level.Masterlist[slotA];
            UWObject b = level.Masterlist[slotB];
            UWObject loose = new UWObject(0x10);
            UWSlotMap<string> map = new UWSlotMap<string>();

            ExpectBool("slot table: the level names an object's slot and the object in a slot; none for a loose one, slot 0 and beyond",
                level.ObjectIndexOf(a) == slotA && level.ObjectAt(slotA) == a && level.ObjectIndexOf(loose) == 0
                && level.ObjectIndexOf(null) == 0 && level.ObjectAt(0) == null && level.ObjectAt(-1) == null
                && level.ObjectAt(UWLevArkLayout.ObjectCount) == null && new UWLevel(0).ObjectIndexOf(a) == 0, true);

            map.Set(level, a, "a");
            map.Set(level, loose, "loose");

            ExpectBool("slot table: a value under its object's slot, found by the object and by the slot",
                map.TryGet(level, a, out string valueA) && valueA == "a" && map.TryGetAt(level, slotA, out string at) && at == "a"
                && map.IsKeptBySlot(level, a) && map.SlotCount == 1, true);
            ExpectBool("slot table: an object without a slot keeps its value by reference",
                map.TryGet(level, loose, out string valueLoose) && valueLoose == "loose" && !map.IsKeptBySlot(level, loose)
                && map.RestCount == 1 && map.Count == 2, true);
            ExpectBool("slot table: nothing for slot 0, an empty slot, an object nothing is kept for and no object",
                !map.TryGetAt(level, 0, out _) && !map.TryGetAt(level, slotB, out _) && !map.TryGet(level, b, out _)
                && !map.TryGet(level, null, out _) && !map.TryGetAt(null, slotA, out _), true);

            map.Set(level, a, "a2");

            ExpectBool("slot table: a value set again takes the first one's place",
                map.TryGet(level, a, out valueA) && valueA == "a2" && map.Count == 2, true);

            // The slot goes to another object while the first one's value is kept (a creature gone, the next in its slot).
            UWObject next = new UWObject(0x11);

            level.Masterlist[slotA] = next;

            ExpectBool("slot table: the slot handed on gives the new object nothing of the old one's, the old one still finds its own",
                !map.TryGet(level, next, out _) && !map.TryGetAt(level, slotA, out _)
                && map.TryGet(level, a, out valueA) && valueA == "a2" && !map.IsKeptBySlot(level, a), true);

            map.Set(level, next, "next");

            ExpectBool("slot table: the new object's value under the slot, the old one's kept by reference beside it",
                map.TryGetAt(level, slotA, out at) && at == "next" && map.TryGet(level, a, out valueA) && valueA == "a2"
                && map.SlotCount == 1 && map.RestCount == 2, true);
            ExpectBool("slot table: removed, the old one's value is gone and the new one's stays",
                map.Remove(level, a) && !map.Remove(level, a) && !map.TryGet(level, a, out _)
                && map.TryGet(level, next, out string valueNext) && valueNext == "next" && map.Count == 2, true);

            // The object leaves its slot while its value is kept there (a thing picked up, its picture removed after).
            map.Set(level, b, "b");
            level.Masterlist[slotB] = null;

            ExpectBool("slot table: a value under a slot its object left is still the object's, not the slot's",
                map.TryGet(level, b, out string valueB) && valueB == "b" && !map.TryGetAt(level, slotB, out _)
                && !map.IsKeptBySlot(level, b), true);
            ExpectBool("slot table: and is removed from there",
                map.Remove(level, b) && !map.TryGet(level, b, out _) && map.SlotCount == 1 && map.Count == 2, true);

            level.Masterlist[slotA] = a;
            level.Masterlist[slotB] = b;

            // The whole table anew.
            map.SetAll(level, new[]
            {
                new KeyValuePair<UWObject, string>(a, "first"), new KeyValuePair<UWObject, string>(loose, "loose 2"),
                new KeyValuePair<UWObject, string>(b, "b 2"), new KeyValuePair<UWObject, string>(null, "none"),
                new KeyValuePair<UWObject, string>(a, "last"),
            });

            ExpectBool("slot table: anew from a list, what was kept before gone, the last value of an object, nothing for no object",
                map.SlotCount == 2 && map.RestCount == 1 && map.TryGet(level, a, out valueA) && valueA == "last"
                && map.TryGetAt(level, slotB, out at) && at == "b 2" && map.TryGet(level, loose, out valueLoose)
                && valueLoose == "loose 2" && !map.TryGet(level, next, out _), true);

            map.Clear();

            ExpectBool("slot table: emptied", map.Count == 0 && !map.TryGet(level, a, out _) && !map.TryGet(level, loose, out _), true);

            map.Set(null, a, "no level");

            ExpectBool("slot table: without a level everything is kept by reference",
                map.RestCount == 1 && map.SlotCount == 0 && map.TryGet(null, a, out valueA) && valueA == "no level"
                && map.TryGet(level, a, out valueA) && valueA == "no level" && map.Remove(level, a) && map.Count == 0, true);
        }

        private UWBody ThingBody(int health, int qualityClass, List<string> log)
        {
            UWHealth bodyHealth = new UWHealth(Session);

            bodyHealth.Initialise(health, 0, 0, 0, 0, -1, qualityClass);

            UWBody thingBody = new UWBody(bodyHealth);

            thingBody.Damaged += body => log.Add("damaged " + body.Health.CurrentHealth);
            thingBody.Destroyed += body => log.Add("destroyed");

            return thingBody;
        }

        private void CheckBodyRules(DataImport data)
        {
            // A blow and its events.
            List<string> log = new List<string>();
            UWBody barrel = ThingBody(10, 0, log);

            ExpectBool("body: a blow takes its damage off, Damaged on it, not destroyed",
                !barrel.ApplyDamage(4, UWDamageTypes.Physical, 7) && barrel.Health.CurrentHealth == 6
                && string.Join("|", log) == "damaged 6" && barrel.LastDamageType == UWDamageTypes.Physical, true);
            log.Clear();
            ExpectBool("body: the last blow destroys it, Damaged before Destroyed, its type kept",
                barrel.ApplyDamage(9, UWDamageTypes.Fire, 7) && barrel.Health.CurrentHealth == 0
                && string.Join("|", log) == "damaged 0|destroyed" && barrel.LastDamageType == UWDamageTypes.Fire, true);
            log.Clear();
            ExpectBool("body: a broken thing takes no blow",
                !barrel.TakesBlows && !barrel.ApplyDamage(5, UWDamageTypes.Physical, 7) && log.Count == 0, true);

            barrel.TakesBlowsWhenBroken = true;
            ExpectBool("body: a broken door takes the next blow and is destroyed again",
                barrel.TakesBlows && barrel.ApplyDamage(5, UWDamageTypes.Physical, 7) && string.Join("|", log) == "damaged 0|destroyed",
                true);

            // The spike, after the class shift.
            log.Clear();
            UWBody door = ThingBody(20, 1, log);
            int seen = -1;

            door.TakesBlowFirst = (damage, type) => { seen = damage; return true; };
            ExpectBool("body: the spike takes the blow after the class shift, the hit points stay",
                !door.ApplyDamage(8, UWDamageTypes.Physical, 7) && seen == 4 && door.Health.CurrentHealth == 20 && log.Count == 0,
                true);
            seen = -1;
            door.ApplyDamage(1, UWDamageTypes.Physical, 7);
            ExpectBool("body: nothing left after the shift does not reach the spike", seen == -1 && door.Health.CurrentHealth == 20,
                true);

            // Class 3 and bit 13.
            log.Clear();
            UWBody pillar = ThingBody(20, 3, log);
            UWBody protectedBody = ThingBody(20, 0, log);

            protectedBody.Health.IsProtected = true;
            ExpectBool("body: class 3 and word 0 bit 13 shrug every blow off",
                !pillar.ApplyDamage(100, UWDamageTypes.Physical, 7) && !protectedBody.ApplyDamage(100, UWDamageTypes.Physical, 7)
                && pillar.Health.CurrentHealth == 20 && protectedBody.Health.CurrentHealth == 20 && log.Count == 0, true);

            // The rule by the data and the registry.
            UWLevel level = data.Session.World.Levels[0];
            UWObject obj = null;
            UWObject creature = null;

            for (int index = 2; index < level.Masterlist.Count; index++)
            {
                UWObject candidate = level.Masterlist[index];

                if (obj == null && candidate != null && candidate.ID >= 0x140 && candidate.ID <= 0x145 && candidate.Quality > 1
                    && candidate.TileX > 0)
                    obj = candidate;

                if (creature == null && candidate is UWNpc npc && UWObjectIds.IsCreature(npc.ID) && npc.HitPoints > 0
                    && npc.TileX > 0 && data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter row)
                    && row.Attacks != null)
                    creature = npc;
            }

            if (obj == null || creature == null)
            {
                Fail("bodies", "level 1 has no door with a quality above 1 or no creature");

                return;
            }

            data.GameData.CommonObjectProperties.TryGet(obj.ID, out UWCommonObjectProperties.Entry common);

            UWBody made = Session.World.Bodies.Make(obj, data.GameData.CommonObjectProperties);

            ExpectBool("bodies: a door's hit points its quality, COMOBJ's type and class, its bit 13",
                made.Health.MaxHealth == obj.Quality && made.Health.CurrentHealth == obj.Quality
                && made.Health.QualityType == common.QualityType && made.Health.QualityClass == common.QualityClass
                && made.Health.IsProtected == Session.ObjectDamageRules.IsProtected(obj), true);
            ExpectInt("bodies: quality 0 gives 1 hit point", Session.World.Bodies.Make(new UWObject(obj.ID), data.GameData.CommonObjectProperties)
                .Health.MaxHealth, 1);

            UWBodies bodies = new UWBodies(Session);
            UWBody first = bodies.MakeFor(obj, data.GameData.CommonObjectProperties, null);
            UWBody again = bodies.MakeFor(obj, data.GameData.CommonObjectProperties, null);

            ExpectBool("bodies: a thing placed again gets a new body in place of the old",
                first != again && bodies.Of(obj, null, null) == again && bodies.Count == 1, true);

            // The wear into the quality at once (damage_object).
            UWObject wornThing = new UWObject(0x15D) { Quality = 40 };
            UWBody barrelBody = Session.World.Bodies.Make(wornThing, null);

            barrelBody.ApplyDamage(7, UWDamageTypes.Physical, 7);
            ExpectInt("bodies: a blow's wear goes into the quality at once", wornThing.Quality, 33);

            UWObject unworn = new UWObject(0x15D);

            Session.World.Bodies.Make(unworn, null).ApplyDamage(0, UWDamageTypes.Physical, 7);
            ExpectInt("bodies: quality 0 unworn stays 0", unworn.Quality, 0);

            // The creature's body is its actor's.
            UWObjectClassProperties.Critter creatureRow;

            data.GameData.ObjectClassProperties.TryGetCritter(creature.ID, out creatureRow);

            UWNpc creatureNpc = (UWNpc)creature;
            FakeCreatureWorld world = ActorWorld(data, level);
            ActorUnderTest actor = MakeActor(world, creatureNpc, creatureRow);
            UWNpc record = actor.Actor.Npc;
            UWLevelActors actors = new UWLevelActors();

            actors.Join(actor.Actor);
            ExpectBool("bodies: a creature's body is its actor's, found by its object, none for a thing unknown",
                actor.Actor.Body != null && actor.Actor.Body.Health == actor.Health
                && bodies.Of(creature, actors, null) == actor.Actor.Body && bodies.Of(new UWObject(0x20), actors, null) == null
                && bodies.Of(null, actors, null) == null, true);

            record.HitPoints = 20;
            record.Attitude = 2;
            record.SetAnimation(Session.Game.Critter, 0);
            ExpectBool("bodies: the blow on a creature's body reaches its mind (DamageNPC: off the record, the attacker kept)",
                !actor.Actor.Body.ApplyDamage(5, UWDamageTypes.Physical, UWCritterBrain.PlayerIndex) && record.HitPoints == 15
                && record.Attacker == UWCritterBrain.PlayerIndex, true);
            ExpectBool("bodies: a creature's body takes blows while its death machine lets them",
                actor.Actor.Body.TakesBlows == actor.Actor.TakesBlows, true);
            ExpectBool("bodies: a creature made without hit points has no body",
                new UWCreatureActor(null, creatureRow, true, world, new FakeCreatureView(), null, Session).Body == null,
                true);

            bodies.Clear();
            ExpectInt("bodies: the level build empties the registry", bodies.Count, 0);

            // The remains' tile.
            UWTilePos open = new UWTilePos(-1, -1);
            UWTilePos solid = new UWTilePos(-1, -1);

            for (int y = 3; y < UWWorldScale.TilesPerAxis - 3 && solid.X < 0; y++)
            {
                for (int x = 3; x < UWWorldScale.TilesPerAxis - 3 && solid.X < 0; x++)
                {
                    UWTile tile = level.GetTile(x, y);
                    UWTile corner = level.GetTile(x - 1, y - 1);

                    if (tile != null && tile.TileType == UWTile.TileTypeEnum.solid && corner != null
                        && corner.TileType != UWTile.TileTypeEnum.solid)
                        solid = new UWTilePos(x, y);

                    if (open.X < 0 && tile != null && tile.TileType != UWTile.TileTypeEnum.solid)
                        open = new UWTilePos(x, y);
                }
            }

            ExpectBool("remains: an open tile is its own", UWCreatureRemains.RemainsTile(level, open).Equals(open), true);
            ExpectBool("remains: a solid one gives way to the first open one of the ring, row by row",
                UWCreatureRemains.RemainsTile(level, solid).Equals(new UWTilePos(solid.X - 1, solid.Y - 1)), true);
            ExpectBool("remains: no level keeps the tile", UWCreatureRemains.RemainsTile(null, solid).Equals(solid), true);
        }
    }
}
