using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The trap rules (UWTrapRules) against the original's UseTrigger, UseTrap and the hack traps (UnderworldExhumed
    /// TRIGGER.C, WORLDEV.C), on the shipped levels where a trap of the kind exists and on records made here where none
    /// does. A recording host stands in for the game. The levels are changed; the runner reloads the world afterwards.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckTraps(DataImport data)
        {
            Check.Group("Traps (UWTrapRules against TRIGGER.C and WORLDEV.C)");

            if (data.Session.World.Levels == null || data.Session.World.Levels.Count < 9)
            {
                Check.Fail("traps", "the nine levels are not loaded");

                return;
            }

            CheckPitTrap(data);
            CheckWardRune(data);
            CheckTriggerSetters(data);
            CheckTileHeightCarries(data);
            CheckPoisonTrap(data);
            CheckSpellTrapLine(data);
            CheckSpellTrapCaster(data);

            CheckInventoryTrap(data);
            CheckDroppedTrapFound(data);
            CheckConversationTrap(data);
            CheckTerrainBounds(data);
            CheckTrapInDoorRemoved(data);
            CheckOneShotOpenTrigger(data);
            CheckChainGoesOn(data);
            CheckEightPositionSwitch(data);
            CheckTextTrapStrings(data);
            CheckSwitchPassesOn(data);
            CheckQuakeAndBook(data);

            Check.Group("Traps on the world (cleanup step 3.6)");

            CheckQuakeLength(data);
            CheckDoorTrapOnWorld(data);
            CheckCrowdingOnWorld(data);
            CheckSilentFiring(data);

            Check.Group("Traps (UWTrapRules against TRIGGER.C and WORLDEV.C), continued");

            // A42: RemoveTrap names the trap by get_name - a poisoning damage trap too.
            Check.Str("disarm: a poisoning damage trap is a damage trap",
                data.Session.TrapDisarming.GetTrapName(new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Owner = 1 }),
                data.GameData.Texts.ObjectName(UWObjectMechanics.DamageTrapId));

            // A29: rand() * 0x3F / 0x8000 below the quality creates nothing.
            ExpectBool("create roll: quality 0 always creates",
                !UWTrapRules.CreateObjectRollFails(0, 0) && !UWTrapRules.CreateObjectRollFails(0x7FFF, 0), true);
            ExpectBool("create roll: quality 62 creates only on the top draw",
                !UWTrapRules.CreateObjectRollFails(0x7FFF, 62) && UWTrapRules.CreateObjectRollFails(0x7FFF - 0x210, 62), true);
            ExpectBool("create roll: quality 63 never creates", UWTrapRules.CreateObjectRollFails(0x7FFF, 63), true);

            // A20: UseRect clicks for minor class 3 alone.
            ExpectBool("switch click: the buttons 0x170 and 0x17F click, lever, door, texture object and bridge do not",
                UWTrapRules.ClicksWhenUsed(0x170) && UWTrapRules.ClicksWhenUsed(0x17F) && !UWTrapRules.ClicksWhenUsed(0x161)
                && !UWTrapRules.ClicksWhenUsed(0x140) && !UWTrapRules.ClicksWhenUsed(0x16E) && !UWTrapRules.ClicksWhenUsed(0x164),
                true);
        }

        /// <summary>
        /// A THING CARRIED AND DROPPED keeps links that count in the save's records: its resolved chain decides, the level
        /// record its stale link points at must not. Checked with the poisoned potion taken from the pack and put down, which
        /// must ask the trap question. Both forms, the trap straight under the potion and a trigger with the trap behind it.
        /// </summary>
        private static void CheckDroppedTrapFound(DataImport data)
        {
            List<UWObject> save = new List<UWObject>
            {
                null,
                new UWObject(0xBB) { HasQuantity = false, Quantity = 2 },
                new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Quality = 10, Owner = 1 }
            };

            UWObject potion = save[1];

            potion.ResolveContents(save);

            // The level: at the potion's stale link 2 lies something else entirely.
            List<UWObject> level = new List<UWObject> { null, new UWObject(0x80), new UWObject(0x95) };

            bool found = UWObjectMechanics.TryFindDisarmableTrap(potion, level, out UWObject trap, out UWObject trigger);

            ExpectBool("dropped trap: a carried potion's trap is found through its resolved chain", found, true);
            ExpectBool("dropped trap: ... it is the potion's damage trap, no trigger",
                trap == save[2] && trigger == null, true);

            List<UWObject> saveTriggered = new List<UWObject>
            {
                null,
                new UWObject(0xBB) { HasQuantity = false, Quantity = 2 },
                new UWObject((ushort)UWObjectMechanics.MoveTriggerId) { HasQuantity = false, Quantity = 3 },
                new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Quality = 4 }
            };

            foreach (UWObject record in saveTriggered)
                record?.ResolveContents(saveTriggered);

            found = UWObjectMechanics.TryFindDisarmableTrap(saveTriggered[1], level, out trap, out trigger);

            ExpectBool("dropped trap: behind a trigger, through the trigger's resolved chain",
                found && trap == saveTriggered[3] && trigger == saveTriggered[2], true);
        }

        /// <summary>A30: FindObj with how 4 - paperdoll, backpack, then contents; never the cursor;
        /// only the first find is weighed against z. A bag in the pack holds a single crystal
        /// splinter and then a stack of five; the trap asks for two.</summary>
        private void CheckInventoryTrap(DataImport data)
        {
            const int Splinter = 0x111;

            List<UWObject> bagList = new List<UWObject>
            {
                null,
                new UWObject((ushort)UWObjectIds.FirstContainer) { HasQuantity = false, Quantity = 2 },
                new UWObject((ushort)Splinter) { HasQuantity = true, Quantity = 1, Link = 3 },
                new UWObject((ushort)Splinter) { HasQuantity = true, Quantity = 5 }
            };

            UWObject bag = bagList[1];

            bag.ResolveContents(bagList);

            UWInventoryModel model = new UWInventoryModel(() => data, () => null, Session);

            model.Backpack[0] = bag;

            ExpectBool("inventory trap: the first splinter in the bag is found",
                model.FindLikeFindObj(Splinter, out int _) == bagList[2], true);

            // The trap (quality 8, owner 17: 0x111) with z 2, linked to a damage trap of 5.
            List<UWObject> master = data.Session.World.Levels[6].Masterlist;
            UWObject damage = new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Quality = 5 };

            master.Add(damage);

            UWObject trap = new UWObject((ushort)UWObjectMechanics.InventoryTrapId)
            {
                Quality = 8, Owner = 17, ZPos = 2, Quantity = (ushort)(master.Count - 1)
            };

            master.Add(trap);

            UWObject trigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId)
            {
                Quantity = (ushort)(master.Count - 1), Flags = 6, Quality = 21, Owner = 41
            };

            FakeTrapHost host = new FakeTrapHost(_context, data, 6) { Inventory = model };

            Session.TrapRules.FireTraps(trigger, null, host);
            ExpectInt("inventory trap: one splinter first, two asked - the chain ends", host.PlayerDamage, 0);

            trap.ZPos = 1;
            Session.TrapRules.FireTraps(trigger, null, host);
            ExpectInt("inventory trap: one asked - the chain goes on", host.PlayerDamage, 5);

            model.BeginDragFromBackpack(0);
            host.PlayerDamage = 0;
            Session.TrapRules.FireTraps(trigger, null, host);
            ExpectInt("inventory trap: the bag on the cursor is not searched", host.PlayerDamage, 0);

            master.RemoveRange(master.Count - 2, 2);
        }

        /// <summary>A34: do_trap_hack 0x32 - gronk_whoami(0xD8) over the active mobiles finds the
        /// troll guard of level 7 in slot 251; a waiting one (goal 7) is sent home (goal 1) and
        /// talked to.</summary>
        private void CheckConversationTrap(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[6];
            UWNpc troll = UWTrapRules.FindActiveByWhoAmI(level, UWTrapRules.ConversationTrapWhoAmI);

            ExpectInt("conversation trap: the first active critter with conversation 216 is slot 251",
                troll != null ? level.Masterlist.IndexOf(troll) : -1, 251);

            if (troll == null)
                return;

            ExpectInt("conversation trap: the troll waits (goal 7)", troll.Goal, 7);

            FakeTrapHost host = new FakeTrapHost(_context, data, 6);
            UWObject trap = new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 0x32 };

            Session.TrapRules.SetOffDisarmableTrap(trap, null, null, 24, 57, host);
            ExpectBool("conversation trap: the troll is talked to", host.TalkedTo == troll, true);
            ExpectInt("conversation trap: ... and goes home (goal 1)", troll.Goal, 1);
        }

        /// <summary>A40, A57: change_terrain applies a height up to 0xD and a floor below 0xB - the
        /// bullfrog field of level 4 stops at 13; a change terrain trap with height 14 leaves the
        /// height, its floor 10 is written.</summary>
        private void CheckTerrainBounds(DataImport data)
        {
            UWLevel frogLevel = data.Session.World.Levels[UWObjectMechanics.BullfrogLevelIndex];
            int[] saved =
            {
                Session.Variables.Get(UWObjectMechanics.BullfrogVarX), Session.Variables.Get(UWObjectMechanics.BullfrogVarY),
                Session.Variables.Get(UWObjectMechanics.BullfrogVarRetries)
            };

            int gridCentre = UWObjectMechanics.BullfrogGridOrigin + 3;
            UWTile centre = frogLevel.GetTile(gridCentre, gridCentre);
            UWTile beside = frogLevel.GetTile(gridCentre - 1, gridCentre);

            Session.Variables.Set(UWObjectMechanics.BullfrogVarX, 3);
            Session.Variables.Set(UWObjectMechanics.BullfrogVarY, 3);
            Session.Variables.Set(UWObjectMechanics.BullfrogVarRetries, 10);
            centre.FloorHeight = 13 << 4;
            beside.FloorHeight = 12 << 4;

            Session.TrapRules.FireBullfrog(0, new FakeTrapHost(_context, data, UWObjectMechanics.BullfrogLevelIndex));

            ExpectInt("bullfrog: a tile at 13 does not rise", centre.FloorHeight >> 4, 13);
            ExpectInt("bullfrog: its neighbour at 12 rises to 13", beside.FloorHeight >> 4, 13);

            Session.Variables.Set(UWObjectMechanics.BullfrogVarX, saved[0]);
            Session.Variables.Set(UWObjectMechanics.BullfrogVarY, saved[1]);
            Session.Variables.Set(UWObjectMechanics.BullfrogVarRetries, saved[2]);

            UWLevel level = data.Session.World.Levels[0];

            if (!FindWorldEditTiles(new UWTileQueries(level, data, Session), out UWTilePos open, out UWTilePos _, out UWTilePos _))
                return;

            UWTile tile = level.GetTile(open.X, open.Y);
            int heightBefore = tile.FloorHeight >> 4;
            List<UWObject> master = level.Masterlist;

            // Type open (quality bit 0, heading 0), floor 10 (quality 21 >> 1), height 14, wall unchanged.
            master.Add(new UWObject((ushort)UWObjectMechanics.ChangeTerrainTrapId) { Quality = 21, Owner = 63, ZPos = 14 << 3 });

            UWObject trigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId)
            {
                Quantity = (ushort)(master.Count - 1), Flags = 6, Quality = (ushort)open.X, Owner = (ushort)open.Y
            };

            Session.TrapRules.FireTraps(trigger, null, new FakeTrapHost(_context, data, 0));
            master.RemoveAt(master.Count - 1);

            ExpectInt("change terrain: height 14 is not applied", tile.FloorHeight >> 4, heightBefore);
            ExpectInt("change terrain: floor 10 is", (int)((tile.RawTileData >> 10) & 0xF), 10);
        }

        /// <summary>A50: delete_trap finds the trap with Obj_Find, deep - the one-shot trigger of
        /// level 7 at 4/38 aims at door trap 672 inside door 735 at 7/35; after it ran, trap and
        /// lock template are out of the door's chain and their slots free.</summary>
        private static void CheckTrapInDoorRemoved(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[6];
            List<UWObject> master = level.Masterlist;
            UWObject trap = master.Count > 735 ? master[672] : null;
            UWObject door = trap != null ? master[735] : null;
            UWObject trigger = level.GetTile(4, 38)?.ObjectsInTile?.Find(at => at.Quantity == 672
                && at.ID >= UWObjectIds.FirstTrigger && at.ID <= UWObjectIds.LastTrigger);

            if (trap == null || trap.ID != UWObjectMechanics.DoorTrapId || trigger == null)
            {
                Check.Fail("trap in a door", "level 7: door trap 672 or its trigger at 4/38 not found");

                return;
            }

            int lockSlot = trap.Quantity;

            ExpectBool("trap in a door: door 735 holds trap 672", door.Contents.Contains(trap), true);

            UWTrapRules.RemoveOneShotTrap(trigger, trap, level);

            ExpectBool("trap in a door: the trap is out of the door's chain", door.Contents.Contains(trap), false);
            ExpectBool("trap in a door: trap and lock template are on the free list",
                level.IsStaticSlotFree(672) && (lockSlot == 0 || level.IsStaticSlotFree(lockSlot)), true);
        }

        /// <summary>The jailor's portcullis on level 7 (21/56): its open trigger is one-shot and
        /// leaves the door's chain once it has run - opening the portcullis (the jailor's gronk_door)
        /// fires it once and does not throw.</summary>
        private void CheckOneShotOpenTrigger(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[6];
            UWObject door = level.GetTile(21, 56)?.ObjectsInTile?.Find(at => at.ID == 326);

            if (door == null)
            {
                Check.Fail("one-shot open trigger", "level 7: no portcullis at 21/56");

                return;
            }

            UWObject trigger = door.Contents.Find(at => at.ID == UWObjectMechanics.OpenTriggerId);
            string result;

            try
            {
                result = Session.TrapRules.TryFireOpenTrigger(door, new FakeTrapHost(_context, data, 6), UWTrapRules.Setter.Thing)
                    + " " + (trigger != null && door.Contents.Contains(trigger));
            }
            catch (System.Exception exception)
            {
                result = exception.GetType().Name;
            }

            Check.Str("one-shot open trigger: the jailor's portcullis fires it, it leaves the chain, nothing throws",
                result, "True False");
        }

        /// <summary>A54: UseTrap follows the link whatever the kind did - a combination trap (no case
        /// in UW1) and a failing teleport (level 99) pass on to a damage trap; a tell trap ends the
        /// chain.</summary>
        private void CheckChainGoesOn(DataImport data)
        {
            List<UWObject> master = data.Session.World.Levels[0].Masterlist;
            int firstAdded = master.Count;

            master.Add(new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Quality = 3 });
            master.Add(new UWObject(0x18F) { Quantity = (ushort)firstAdded });
            master.Add(new UWObject((ushort)UWTrapRules.TeleportTrapId) { ZPos = 99, Quantity = (ushort)firstAdded });
            master.Add(new UWObject((ushort)UWTrapRules.TellTrapId) { Quality = 0x3F, Quantity = (ushort)firstAdded });

            int[] damage = new int[3];

            for (int at = 0; at < 3; at++)
            {
                FakeTrapHost host = new FakeTrapHost(_context, data, 0);
                UWObject trigger = new UWObject((ushort)UWObjectMechanics.MoveTriggerId)
                {
                    Quantity = (ushort)(firstAdded + 1 + at), Flags = 6, Quality = 1, Owner = 1
                };

                Session.TrapRules.FireTraps(trigger, null, host);
                damage[at] = host.PlayerDamage;
            }

            master.RemoveRange(firstAdded, 4);

            ExpectInt("chain: a combination trap passes on", damage[0], 3);
            ExpectInt("chain: a teleport that fails passes on", damage[1], 3);
            ExpectInt("chain: a tell trap ends it", damage[2], 0);
        }

        /// <summary>A55: eight_pos_switch - height = trap z + lever flags * 8; quality 3 sets the
        /// target tile to height / 8 below 0x68 (z 16, position 2: 4, the user's 64 world units),
        /// quality 4 the z of the trap's linked object.</summary>
        private void CheckEightPositionSwitch(DataImport data)
        {
            UWLevel level = data.Session.World.Levels[0];

            if (!FindWorldEditTiles(new UWTileQueries(level, data, Session), out UWTilePos open, out UWTilePos _, out UWTilePos _))
                return;

            List<UWObject> master = level.Masterlist;
            int firstAdded = master.Count;
            UWObject moved = new UWObject(0x80);
            UWObject lever = new UWObject(0x161) { Flags = 2 };

            // The moved object borrows slot 300 - the link has nine bits.
            UWObject held = master[300];

            master[300] = moved;
            master.Add(null);
            master.Add(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 3, ZPos = 16 });
            master.Add(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 4, ZPos = 16, Quantity = 300 });
            master.Add(new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 3, ZPos = 0x60 });

            UWTile tile = level.GetTile(open.X, open.Y);
            int[] heights = new int[3];

            for (int at = 0; at < 3; at++)
            {
                UWObject trigger = new UWObject((ushort)UWObjectMechanics.UseTriggerId)
                {
                    Quantity = (ushort)(firstAdded + 1 + at), Flags = 6, Quality = (ushort)open.X, Owner = (ushort)open.Y
                };

                tile.FloorHeight = 1 << 4;
                Session.TrapRules.FireTraps(trigger, lever, new FakeTrapHost(_context, data, 0));
                heights[at] = tile.FloorHeight >> 4;
            }

            master.RemoveRange(firstAdded, 4);
            master[300] = held;

            ExpectInt("eight-position switch: z 16, position 2 -> height 4", heights[0], 4);
            ExpectInt("eight-position switch: quality 4 leaves the tile", heights[1], 1);
            ExpectInt("eight-position switch: ... and sets the linked object's z to 32", moved.ZPos, 32);
            ExpectInt("eight-position switch: 0x60 + 16 is not below 0x68 - the tile stays", heights[2], 1);
        }

        /// <summary>A56: TRAP_TEXT_STRING reads string quality &lt;&lt; 5 | owner of block 9. On every
        /// text trap of the nine levels that is the 64 * level + owner the port used before, and
        /// level 1's two give 2 (the orb at 58/13) and 4 (the double door at 31/1).</summary>
        private static void CheckTextTrapStrings(DataImport data)
        {
            int traps = 0;
            int differing = 0;

            for (int levelIndex = 0; levelIndex < 9; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                for (int at = 0; at < level.Masterlist.Count; at++)
                {
                    UWObject obj = level.Masterlist[at];

                    // Slot 469 of five levels is a leftover record on the free list.
                    if (obj == null || obj.ID != UWObjectMechanics.TextStringTrapId || level.IsStaticSlotFree(at))
                        continue;

                    traps++;

                    if (UWObjectMechanics.GetTextTrapStringIndex(obj) != (64 * levelIndex) + obj.Owner + 1)
                        differing++;
                }
            }

            ExpectBool("text trap: the levels hold text traps", traps > 0, true);
            ExpectInt("text trap: quality << 5 | owner is 64 * level + owner on every one", differing, 0);
        }

        /// <summary>A58: a button that is on hands the use to the next trigger of its chain
        /// (UseTrigger). A button with two use triggers: turned on it fires the second, turned off
        /// the first. On the shipped levels no button's trigger has a successor.</summary>
        private void CheckSwitchPassesOn(DataImport data)
        {
            int withSuccessor = 0;

            for (int levelIndex = 0; levelIndex < 9; levelIndex++)
            {
                UWLevel level = data.Session.World.Levels[levelIndex];

                foreach (UWTile tile in level.TileData)
                {
                    foreach (UWObject obj in tile?.ObjectsInTile ?? new List<UWObject>())
                    {
                        UWObject linked = obj != null && UWTrapRules.ClicksWhenUsed(obj.ID)
                            ? UWObjectMechanics.GetLinkedObject(obj, level.Masterlist) : null;

                        if (linked != null && linked.ID == UWObjectMechanics.UseTriggerId && linked.Link != 0)
                            withSuccessor++;
                    }
                }
            }

            ExpectInt("switch: no shipped button's use trigger has a successor", withSuccessor, 0);

            List<UWObject> master = data.Session.World.Levels[0].Masterlist;
            int firstAdded = master.Count;

            master.Add(new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Quality = 3 });
            master.Add(new UWObject((ushort)UWObjectMechanics.DamageTrapId) { Quality = 7 });
            master.Add(new UWObject((ushort)UWObjectMechanics.UseTriggerId)
            {
                Quantity = (ushort)firstAdded, Link = (ushort)(firstAdded + 3), Flags = 6, Quality = 1, Owner = 1
            });
            master.Add(new UWObject((ushort)UWObjectMechanics.UseTriggerId)
            {
                Quantity = (ushort)(firstAdded + 1), Flags = 6, Quality = 1, Owner = 1
            });

            FakeTrapHost off = new FakeTrapHost(_context, data, 0);
            FakeTrapHost on = new FakeTrapHost(_context, data, 0);

            UWObject offButton = new UWObject(0x170) { Quantity = (ushort)(firstAdded + 2) };
            UWObject onButton = new UWObject(0x178) { Quantity = (ushort)(firstAdded + 2) };

            offButton.ResolveContents(master);
            onButton.ResolveContents(master);

            Session.TrapRules.TryFireSwitch(offButton, off);
            Session.TrapRules.TryFireSwitch(onButton, on);

            // THE STATE IS THE RECORD'S: the button's id and the lever's flags move in the core, with no picture
            // to carry them (the fake host draws nothing, it counts the redraws asked for).
            FakeTrapHost leverHost = new FakeTrapHost(_context, data, 0);
            UWObject lever = new UWObject((ushort)UWObjectMechanics.LeverId) { Quantity = (ushort)(firstAdded + 3), Flags = 7 };

            lever.ResolveContents(master);
            Session.TrapRules.TryFireSwitch(lever, leverHost);

            master.RemoveRange(firstAdded, 4);

            Check.Str("switch: uw1 the record moves without a picture (G-c1): a button off and on, the lever from 7, the redraws asked",
                string.Format("0x{0:X} 0x{1:X} {2} | flags {3}, {4}", offButton.ID, onButton.ID, off.Toggles + on.Toggles,
                    lever.Flags, leverHost.Toggles),
                "0x178 0x170 2 | flags 0, 1");

            ExpectInt("switch: pressed from off it is on - the second trigger fires", off.PlayerDamage, 7);
            ExpectInt("switch: pressed from on it is off - the first trigger fires", on.PlayerDamage, 3);
        }

        /// <summary>The quake's shake is always 0x1E, whatever the owner field says (a named variant
        /// in UWTrapRules; Tremor passes its own length); the bounce takes the owner.</summary>
        private void CheckQuakeLength(DataImport data)
        {
            UWObject quake = new UWObject((ushort)UWObjectMechanics.DoTrapId) { Quality = 0x3E, Owner = 5 };
            FakeTrapHost host = new FakeTrapHost(_context, data, 0);

            Session.TrapRules.SetOffDisarmableTrap(quake, null, null, 0, 0, host);

            ExpectBool("quake: the shake is 0x1E whatever the owner (5)", host.Fake.Shown.Log.Contains("shake 30"), true);
            ExpectInt("quake: the player is thrown up", host.Bounces, 1);
        }
    }
}
