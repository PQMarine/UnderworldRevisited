using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The trap rules on FakeWorld, part of the Traps group (TrapChecks): the door trap, crowding,
    /// the silent firing, the quake and the book, the spell traps, the poison trap, the trigger
    /// setters, the tile height, the ward rune and the pit.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// The a_door trap as a rule over the world's doors (UWLevelDoor.AnswerTrap): at rest the lock is replaced, then the
        /// leaf acts by the quality; a moving door keeps its lock and turns only against the trap's wish; the one who set the
        /// chain off opens it.
        /// </summary>
        private void CheckDoorTrapOnWorld(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            List<UWObject> master = level.Masterlist;
            int firstIndex = master.Count;
            UWTile tile = level.GetTile(1, 1);
            UWObject doorData = new UWObject(0x140) { TileX = 1, TileY = 1 };

            master.Add(new UWObject((ushort)UWObjectMechanics.DoorTrapId) { Quantity = (ushort)(firstIndex + 1) });
            master.Add(new UWObject((ushort)UWObjectMechanics.LockObjectId));
            tile.ObjectsInTile.Add(doorData);

            try
            {
                UWObject trigger = new UWObject((ushort)UWObjectMechanics.UseTriggerId)
                {
                    Quantity = (ushort)firstIndex, Flags = 6, Quality = 1, Owner = 1
                };

                // Close on an open door at rest: the lock is replaced, then it closes.
                master[firstIndex].Quality = (ushort)UWObjectMechanics.DoorTrapCloseAction;

                FakeTrapHost host = new FakeTrapHost(_context, data, 0);
                FakeDoor door = new FakeDoor(host.Fake.Log, doorData, false);

                host.Fake.DoorList.Add(door);
                Session.TrapRules.FireTraps(trigger, null, host);

                ExpectInt("door trap: at rest the lock is replaced, then the door closes",
                    IndexOfSequence(host.Fake.Log, "door 1/1 lock replaced", "door 1/1 closes"), 0);

                // Open, set off by a creature: it opens the door.
                master[firstIndex].Quality = (ushort)UWObjectMechanics.DoorTrapOpenAction;
                host = new FakeTrapHost(_context, data, 0) { HasTriggeringCreature = true };
                host.Fake.DoorList.Add(new FakeDoor(host.Fake.Log, doorData, true));
                Session.TrapRules.FireTraps(trigger, null, host);

                ExpectBool("door trap: a creature's chain opens the door as the creature",
                    host.Fake.Log.Contains("door 1/1 opens") && host.Fake.Log.Contains("door 1/1 moved by Creature"), true);

                // Close on a door swinging shut: the lock stays, nothing moves.
                master[firstIndex].Quality = (ushort)UWObjectMechanics.DoorTrapCloseAction;
                host = new FakeTrapHost(_context, data, 0);
                host.Fake.DoorList.Add(new FakeDoor(host.Fake.Log, doorData, true, true));
                Session.TrapRules.FireTraps(trigger, null, host);

                ExpectBool("door trap: a closing door keeps its lock and goes on closing",
                    host.Fake.Log.Exists(line => line.StartsWith("door 1/1")), false);

                // Open on a door swinging shut: it is turned round, by the player.
                master[firstIndex].Quality = (ushort)UWObjectMechanics.DoorTrapOpenAction;
                host = new FakeTrapHost(_context, data, 0);
                host.Fake.DoorList.Add(new FakeDoor(host.Fake.Log, doorData, true, true));
                Session.TrapRules.FireTraps(trigger, null, host);

                ExpectBool("door trap: a closing door is turned round against the trap's wish, no new lock",
                    host.Fake.Log.Contains("door 1/1 moved by Player") && !host.Fake.Log.Contains("door 1/1 lock replaced"),
                    true);
            }
            finally
            {
                tile.ObjectsInTile.Remove(doorData);
                master.RemoveRange(firstIndex, 2);
            }
        }

        /// <summary>A creation trap whose template is a creature creates nothing while one made
        /// during play stands within four back and five forward (the world's creature search by
        /// the body's tile).</summary>
        private void CheckCrowdingOnWorld(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            List<UWObject> master = level.Masterlist;
            int firstIndex = master.Count;
            UWNpc template = new UWNpc((ushort)(UWObjectClassProperties.CritterFirstId + 1)) { TileX = 20, TileY = 20 };

            master.Add(new UWObject((ushort)UWObjectMechanics.CreateObjectTrapId) { Quantity = (ushort)(firstIndex + 1) });
            master.Add(template);

            try
            {
                FakeTrapHost host = new FakeTrapHost(_context, data, 0) { AlwaysFireCreateObjectTraps = true };

                host.Fake.CreatureList.Add(FakeCreature(1, 25, 25, 25, 25, spawned: true));
                Session.TrapRules.FireTrapInTile(master[firstIndex], 21, 21, host);

                ExpectInt("crowding: a spawned creature five tiles on keeps the trap from creating", host.Spawned.Count, 0);

                host = new FakeTrapHost(_context, data, 0) { AlwaysFireCreateObjectTraps = true };
                host.Fake.CreatureList.Add(FakeCreature(1, 26, 26, 26, 26, spawned: true));
                Session.TrapRules.FireTrapInTile(master[firstIndex], 21, 21, host);

                ExpectInt("crowding: six tiles on it creates, at the template's spot",
                    host.Fake.Log.FindAll(line => line.StartsWith("spawn")).Count, 1);
            }
            finally
            {
                master.RemoveRange(firstIndex, 2);
            }
        }

        /// <summary>A firing without a message channel (the respawn) is the silent scope: a text
        /// trap says nothing, the world still plays.</summary>
        private void CheckSilentFiring(DataImport data)
        {
            FakeTrapHost host = new FakeTrapHost(_context, data, 0);

            ExpectBool("silent firing: a host's world shows messages", host.World.Presentation.ShowsMessages, true);

            IUWWorld silent = UWScopedWorld.With(host.World, UWSilentPresentation.Of(host.World.Presentation));

            ExpectBool("silent firing: the scoped world shows none", silent.Presentation.ShowsMessages, false);
            ExpectBool("silent firing: ... and is the same level", ReferenceEquals(silent.Level, host.World.Level), true);
            ExpectBool("silent firing: ... with the same objects, creatures and blows",
                ReferenceEquals(silent.Objects, host.World.Objects) && ReferenceEquals(silent.Creatures, host.World.Creatures)
                && ReferenceEquals(silent.Blows, host.World.Blows), true);
            ExpectBool("silent firing: scoping it again keeps one layer",
                UWScopedWorld.With(silent, silent.Presentation) == silent, true);
        }

        /// <summary>A59: the quake hack acts only when the player set it off; the exploding book
        /// hack finds the book on the player's tile, inside a bag lying there.</summary>
        private void CheckQuakeAndBook(DataImport data)
        {
            UWObject quake = new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 0x3E };
            FakeTrapHost byCreature = new FakeTrapHost(_context, data, 0) { HasTriggeringCreature = true };
            FakeTrapHost byPlayer = new FakeTrapHost(_context, data, 0);

            Session.TrapRules.SetOffDisarmableTrap(quake, null, null, 0, 0, byCreature);
            Session.TrapRules.SetOffDisarmableTrap(quake, null, null, 0, 0, byPlayer);

            ExpectInt("quake: a creature shakes nothing", byCreature.Shakes + byCreature.Bounces, 0);
            ExpectInt("quake: the player gets shake and bounce", byPlayer.Shakes + byPlayer.Bounces, 2);

            UWLevel level = data.Session.World.Levels[0];

            if (!FindWorldEditTiles(new UWTileQueries(level, data, Session), out UWTilePos open, out UWTilePos _, out UWTilePos _))
                return;

            List<UWObject> bagList = new List<UWObject>
            {
                null,
                new UWObject((ushort)UWObjectIds.FirstContainer) { HasQuantity = false, Quantity = 2 },
                new UWObject((ushort)UWExplodingBook.BookObjectId)
            };

            UWObject bag = bagList[1];

            bag.ResolveContents(bagList);

            UWTile tile = level.GetTile(open.X, open.Y);

            tile.ObjectsInTile.Add(bag);

            FakeTrapHost host = new FakeTrapHost(_context, data, 0) { PlayerTile = open };
            bool quest = Session.Quests.Get(UWExplodingBook.QuestFlag) != 0;

            Session.TrapRules.SetOffDisarmableTrap(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 0x29 }, null, null,
                0, 0, host);

            tile.ObjectsInTile.Remove(bag);
            Session.Quests.Set(UWExplodingBook.QuestFlag, quest ? 1 : 0);

            ExpectInt("exploding book: the book in a bag on the player's tile explodes", host.Curses, 1);
            ExpectInt("exploding book: ... and is gone from the bag", bag.Contents.Count, 0);
        }

        /// <summary>A53: do_spell with the trap as the caster - classes 0-3, 7, 9, 10 and 11 do
        /// nothing, a heal goes to the player who set it off, the rest is cast.</summary>
        private void CheckSpellTrapCaster(DataImport data)
        {
            char[] casts = new char[15];
            List<UWObject> master = data.Session.World.Levels[0].Masterlist;

            for (int spellClass = 0; spellClass < casts.Length; spellClass++)
            {
                FakeTrapHost host = new FakeTrapHost(_context, data, 0);
                UWObject trap = new UWObject((ushort)UWObjectMechanics.SpellTrapId) { Quality = (ushort)spellClass, Owner = 1 };

                master.Add(trap);

                // A repeatable trigger (flags bit 1) - nothing is cleaned up.
                UWObject trigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId)
                {
                    Quantity = (ushort)(master.Count - 1), Flags = 6, Quality = 1, Owner = 1
                };

                // What the rules let act, by the route the game sends it (UWTrapEffects.RouteOf): the class's letter, '-'
                // for nothing. The firing itself runs only for the routes a fake host records (the missile, the player's).
                casts[spellClass] = UWTrapRules.SpellTrapCastsFor(spellClass, false, false)
                    ? "CMPA"[(int)UWTrapEffects.RouteOf(spellClass, Session.Game.Traps)] : '-';

                if (casts[spellClass] == 'P' || casts[spellClass] == 'M')
                {
                    Session.TrapRules.FireTraps(trigger, null, host);

                    if (host.PlayerSpells.Count + host.Launches.Count != 1)
                        casts[spellClass] = '?';
                }

                master.RemoveAt(master.Count - 1);
            }

            ExpectBool("spell trap caster: classes 0-3, 7, 9, 10, 11 do nothing; 4 and 13 the player's, 5 the missile, the rest"
                + " the trap as the caster, 14 a cutscene", new string(casts) == "----PMA-A---APC", true);
            ExpectBool("spell trap caster: a creature that sets off a heal is not healed by the player's spell",
                UWTrapRules.SpellTrapCastsFor(4, true, false), false);
        }

        /// <summary>A11: the spell trap of level 5 (slot 562 at 10/45, fireball 5/3) fires flat along
        /// its heading from its height. Its trigger 561 at 14/45 names 10/45; the corridor 10..13/45
        /// is open, and the ball at z 51 flies within the body of a player standing on the floor of
        /// 14/45 (z 32, height 23) - so it still hits him there when he stands in line.</summary>
        private static void CheckSpellTrapLine(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[4];
            UWObject trap = level.Masterlist.Count > 562 ? level.Masterlist[562] : null;
            UWObject trigger = trap != null ? level.Masterlist[561] : null;

            if (trap == null || trap.ID != UWObjectMechanics.SpellTrapId || trigger == null
                || trigger.ID != UWObjectMechanics.MoveTriggerId)
            {
                Check.Fail("spell trap", "level 5 slots 561/562 are not the trigger and the spell trap");

                return;
            }

            ExpectInt("spell trap: the fireball flies east (heading byte 64)", UWTrapRules.SpellTrapMissileHeading(trap), 64);
            ExpectInt("spell trap: the trigger names the trap's tile", (trigger.Quality << 8) | trigger.Owner, (10 << 8) | 45);

            bool open = true;

            for (int x = 10; x <= 14; x++)
                open &= level.GetTile(x, 45).TileType == UWTile.TileTypeEnum.open;

            ExpectBool("spell trap: the corridor to 14/45 is open", open, true);

            int floorZ = (level.GetTile(14, 45).FloorHeight >> 4) << 3;
            UWCommonObjectProperties.Entry player;
            int playerHeight = data.GameData.CommonObjectProperties.TryGet(UWObjectMechanics.AdventurerObjectId, out player)
                ? player.Height : 0;

            ExpectBool("spell trap: the ball flies within a standing player's body on 14/45",
                trap.ZPos > floorZ && trap.ZPos < floorZ + playerHeight, true);
        }

        /// <summary>A10: whack_thing poisons only past check_res(player, 1, 0x10) - the poison
        /// needles of level 3 (damage trap 828 at 1/10, quality 4, owner 1).</summary>
        private void CheckPoisonTrap(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[2];
            UWObject trap = level.Masterlist.Count > 828 ? level.Masterlist[828] : null;

            if (trap == null || trap.ID != UWObjectMechanics.DamageTrapId || trap.Owner == 0)
            {
                Check.Fail("poison trap", "level 3 slot 828 is no poison trap");

                return;
            }

            FakeTrapHost host = new FakeTrapHost(_context, data, 2);

            Session.TrapRules.SetOffDisarmableTrap(trap, null, null, 1, 10, host);
            ExpectInt("poison trap: poisons with its quality", host.PlayerPoison, trap.Quality);

            host = new FakeTrapHost(_context, data, 2) { PlayerDamageTypeProof = UWDamageTypes.Poison };

            Session.TrapRules.SetOffDisarmableTrap(trap, null, null, 1, 10, host);
            ExpectInt("poison trap: a poison resistance keeps it off", host.PlayerPoison, 0);
            ExpectInt("poison trap: ... and does no damage either", host.PlayerDamage, 0);

            UWPlayerVitals vitals = new UWPlayerVitals(new FakeVitalsHost(), Session);

            vitals.Initialise(null, UWPlayerVitals.StartValues.Default);

            vitals.ApplyPoison(20);
            ExpectInt("poison: the field keeps four bits (20 -> 4)", vitals.Poison, 4);
        }

        /// <summary>UseTrigger (TRIGGER.C) asks who set a trigger off for every kind: the player
        /// uses, looks and picks up, so every use, look and pick-up trigger the shipped levels can
        /// reach - from a tile, along the chains and the special links - must let him
        /// (UWTrapRules.MaySetOff). Records no tile reaches are left over (two on level 9 at 0/0)
        /// and do not count.</summary>
        private static void CheckTriggerSetters(DataImport data)
        {
            int count = 0;
            int refused = 0;

            for (int levelIndex = 0; levelIndex < 9; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];
                List<UWObject> master = level.Masterlist;
                HashSet<UWObject> seen = new HashSet<UWObject>();
                Stack<UWObject> open = new Stack<UWObject>();

                foreach (UWTile tile in level.TileData)
                    if (tile != null && tile.ObjectsInTile != null)
                        foreach (UWObject obj in tile.ObjectsInTile)
                            open.Push(obj);

                while (open.Count > 0)
                {
                    UWObject obj = open.Pop();

                    if (obj == null || !seen.Add(obj))
                        continue;

                    UWObject next = obj.GetNextObjectInLine(master);
                    UWObject linked = UWObjectMechanics.GetLinkedObject(obj, master);

                    if (next != null)
                        open.Push(next);

                    if (linked != null)
                        open.Push(linked);

                    if (obj.ID != UWObjectMechanics.UseTriggerId && obj.ID != UWObjectMechanics.LookTriggerId
                        && obj.ID != UWObjectMechanics.PickUpTriggerId)
                        continue;

                    count++;

                    if (!UWTrapRules.MaySetOff(obj, UWTrapRules.Setter.Player))
                        refused++;
                }
            }

            ExpectBool("trigger setters: use, look and pick-up triggers reached", count > 0, true);
            ExpectInt("trigger setters: every one lets the player set it off", refused, 0);
        }

        /// <summary>change_terrain (WORLDEV.C): a rising tile lifts what lies below the new floor,
        /// a sinking one takes what rests on the old floor; a trigger stays, and a thing above the
        /// old floor stays when the tile sinks (UWTrapRules.SetTileHeight).</summary>
        private void CheckTileHeightCarries(DataImport data)
        {
            UWTile tile = new UWTile(0, (4u << 4) | 1u, data.Session.World.Levels[0].TextureInfos);
            UWObject coin = new UWObject(0xA0) { ZPos = 4 << 3 };
            UWObject high = new UWObject(0xA0) { ZPos = (4 << 3) + 5 };
            UWObject trigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId) { ZPos = 0 };
            FakeTrapHost host = new FakeTrapHost(_context, data, 0);

            tile.ObjectsInTile.Add(coin);
            tile.ObjectsInTile.Add(high);
            tile.ObjectsInTile.Add(trigger);

            Session.TrapRules.SetTileHeight(tile, 6, host);
            ExpectInt("tile height: rising lifts the coin onto the new floor", coin.ZPos, 6 << 3);
            ExpectInt("tile height: rising lifts what lies below the new floor", high.ZPos, 6 << 3);
            ExpectInt("tile height: a trigger stays", trigger.ZPos, 0);

            high.ZPos = (6 << 3) + 5;
            Session.TrapRules.SetTileHeight(tile, 3, host);
            ExpectInt("tile height: sinking takes what rests on the old floor", coin.ZPos, 3 << 3);
            ExpectInt("tile height: sinking leaves what lies above it", high.ZPos, (6 << 3) + 5);
            ExpectInt("tile height: the pictures follow (three moves)", host.HeightMoves, 3);
            ExpectInt("tile height: the floor itself", tile.FloorHeight >> 4, 3);
        }

        /// <summary>cast_trap_spell lays trigger and trap at the head of the tile's list,
        /// any tile, with their numbers; the trigger is a creature's only, one-shot, and the first
        /// creature takes both out again with their slots.</summary>
        private void CheckWardRune(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];
            UWTileQueries queries = new UWTileQueries(level, data, Session);
            UWWorldEdit edit = new UWWorldEdit(queries);

            if (!FindWorldEditTiles(queries, out UWTilePos open, out UWTilePos _, out UWTilePos solid))
            {
                Check.Fail("ward rune", "level 1 has no open tile");

                return;
            }

            string placed = data.GameData.GetGeneralMessage(277) ?? string.Empty;

            ExpectBool("ward rune: message 277 is the placement", placed.StartsWith("The Rune of Warding is placed"), true);

            UWTile tile = level.GetTile(open.X, open.Y);
            int freeBefore = level.FreeStaticSlots.Count;

            ExpectBool("ward rune: laid on an open tile", Session.TrapRules.CastTrapSpell(edit, data.GameData.ObjectFactory,
                open.X, open.Y, UWObjectMechanics.WardTrapId), true);

            UWObject trap = tile.ObjectsInTile.Count > 1 ? tile.ObjectsInTile[0] : null;
            UWObject trigger = tile.ObjectsInTile.Count > 1 ? tile.ObjectsInTile[1] : null;

            if (trap == null || trap.ID != UWObjectMechanics.WardTrapId || trigger == null
                || trigger.ID != UWObjectMechanics.MoveTriggerId)
            {
                Check.Fail("ward rune", "the trap and the trigger are not the head of the tile's list");

                return;
            }

            ExpectInt("ward rune: two static slots taken", level.FreeStaticSlots.Count, freeBefore - 2);
            ExpectInt("ward rune: the trigger links the trap by number", trigger.Quantity, level.Masterlist.IndexOf(trap));
            ExpectInt("ward rune: trigger flags 8", trigger.Flags, 8);
            ExpectBool("ward rune: invisible, door bit and quantity bit", trigger.IsHidden && trigger.DoorDirection
                && trigger.HasQuantity && trap.IsHidden && trap.DoorDirection && trap.HasQuantity, true);
            ExpectInt("ward rune: the trigger aims at its own tile", (trigger.Quality << 8) | trigger.Owner,
                (open.X << 8) | open.Y);
            ExpectInt("ward rune: trap flags 1 (one trigger)", trap.Flags, 1);
            ExpectInt("ward rune: trap quality 0x3F", trap.Quality, 0x3F);
            ExpectInt("ward rune: on the floor", trigger.ZPos, (tile.FloorHeight >> 4) << 3);
            ExpectBool("ward rune: the player never sets it off", UWTrapRules.MaySetOff(trigger, UWTrapRules.Setter.Player), false);
            ExpectBool("ward rune: a thing never sets it off", UWTrapRules.MaySetOff(trigger, UWTrapRules.Setter.Thing), false);

            // An older save of ours laid it with flags 0 on both; reading the level repairs it.
            trigger.Flags = 0;
            trap.Flags = 0;
            ExpectInt("ward rune: an old save's rune is repaired once", UWTrapRules.RepairOldWardRunes(level), 1);
            ExpectBool("ward rune: ... a creature sets it off again, the trap counts one",
                UWTrapRules.MaySetOff(trigger, UWTrapRules.Setter.Creature) && trap.Flags == 1, true);
            ExpectInt("ward rune: ... and a second read finds nothing more", UWTrapRules.RepairOldWardRunes(level), 0);
            ExpectBool("ward rune: a creature sets it off", UWTrapRules.MaySetOff(trigger, UWTrapRules.Setter.Creature), true);

            FakeTrapHost host = new FakeTrapHost(_context, data, 0) { HasTriggeringCreature = true, PlayerCastingSkill = 10 };

            Session.TrapRules.TryFireMoveTrigger(trigger, host);

            ExpectInt("ward rune: the creature is hit once", host.CreatureBlows, 1);
            ExpectBool("ward rune: trigger and trap are gone from the tile",
                tile.ObjectsInTile.Contains(trap) || tile.ObjectsInTile.Contains(trigger), false);
            ExpectInt("ward rune: both slots are free again", level.FreeStaticSlots.Count, freeBefore);

            UWTile wall = level.GetTile(solid.X, solid.Y);

            ExpectBool("ward rune: laid in a wall too", Session.TrapRules.CastTrapSpell(edit, data.GameData.ObjectFactory,
                solid.X, solid.Y, UWObjectMechanics.WardTrapId), true);
            ExpectBool("ward rune: ... in the wall's list", wall.ObjectsInTile.Count > 1
                && wall.ObjectsInTile[0].ID == UWObjectMechanics.WardTrapId, true);
        }

        /// <summary>A trigger in the tile lists of a level whose special link is the given slot.</summary>
        private static UWObject FindTriggerOf(UWLevel level, int trapIndex)
        {
            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj != null && obj.ID >= UWObjectIds.FirstTrigger && obj.ID <= UWObjectIds.LastTrigger
                        && obj.Quantity == trapIndex)
                        return obj;
                }
            }

            return null;
        }

        /// <summary>A1: UseTrap has no case for TRAP_PIT. The one pit trap of the game, level 3 slot
        /// 583 at 6/4, behind the use trigger 995 in the chain of the check trap at 5/5 - its tile
        /// stays the solid wall of height 15 it is.</summary>
        private void CheckPitTrap(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[2];
            UWObject pit = level.Masterlist.Count > 995 ? level.Masterlist[583] : null;
            UWObject trigger = pit != null ? level.Masterlist[995] : null;

            if (pit == null || pit.ID != UWObjectMechanics.PitTrapId || trigger == null || trigger.Quantity != 583)
            {
                Check.Fail("pit trap", "level 3 slot 583 or its trigger 995 not found");

                return;
            }

            UWTile tile = level.GetTile(6, 4);
            FakeTrapHost host = new FakeTrapHost(_context, data, 2);

            ExpectBool("pit trap: the chain runs", Session.TrapRules.FireTraps(trigger, null, host), true);
            ExpectBool("pit trap: level 3, 6/4 stays solid", tile.TileType == UWTile.TileTypeEnum.solid, true);
            ExpectInt("pit trap: ... at height 15", tile.FloorHeight >> 4, 15);
            ExpectInt("pit trap: nothing is rebuilt", host.Rebuilds, 0);
        }
    }
}
