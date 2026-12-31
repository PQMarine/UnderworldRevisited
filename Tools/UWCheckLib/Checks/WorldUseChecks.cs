using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT A USE IN THE WORLD DOES, in the core for both games: the door with its lock and the automatic key (UWDoorUse),
    /// the container emptied onto the floor (UWContainerUse), a thing broken by a blow (UWThingDestruction), the trap
    /// disarmed (IUWTrapVariant.DisarmTrap) and the anvil's repair (UWAnvilRepair). Runs on the level SessionUse built, with
    /// its recording port; part of the SessionUse group.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const int WorldUseLockId = 7;

        private const int WorldUseKeyId = 0x102;

        private static void CheckWorldUseOfGame(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin,
            bool isUw2, string game)
        {
            CheckDoorUse(session, port, level, coin, isUw2, "door use " + game + ": ");
            CheckContainerUse(session, port, level, coin, isUw2, "container use " + game + ": ");
            CheckThingDestruction(session, port, level, coin, isUw2, "destruction " + game + ": ");
            CheckDisarm(session, coin, "disarm " + game + ": ");
            CheckAnvilRepair(session, port, isUw2, "anvil " + game + ": ");
        }

        // ------------------------------------------------- The door

        private static UWObject WorldUseLock(int lockId, bool locked)
        {
            return new UWObject((ushort)UWObjectMechanics.LockObjectId)
            {
                Quantity = (ushort)(UWObject.SpecialPropertyThreshold + lockId), Flags = (ushort)(locked ? 1 : 0)
            };
        }

        /// <summary>A closed door with a lock on the coin's spot, known to the session's doors.</summary>
        private static UWDoorActor LockedDoorAt(UWGameSession session, UWLevel level, UWObject coin)
        {
            UWObject door = UseThingAt(0x140, coin);

            door.Contents.Add(WorldUseLock(WorldUseLockId, true));

            UWDoorActor actor = new UWDoorActor(door, UWDoorMotion.Door(), null, new FakeDoorHost { Level = level, Session = session });

            session.World.Doors.Add(actor);

            return actor;
        }

        private static string DoorState(UWDoorActor door)
        {
            return (door.IsLocked ? "locked" : "unlocked") + (door.IsMoving ? " moving" : door.IsClosed ? " closed" : " open");
        }

        private static void CheckDoorUse(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin, bool isUw2,
            string pre)
        {
            UWSessionUse use = session.Use;
            UWInventoryModel inventory = session.PlayerState.Inventory;
            UWDoorActor door = LockedDoorAt(session, level, coin);
            string locked = isUw2 ? "Used [line, sound 45, trigger]" : "Used [line, trigger]";

            port.Lines.Clear();

            string refused = UseLog(use, port, door.Data) + " " + DoorState(door);

            Check.Str(pre + "a locked one stays closed and says so" + (isUw2 ? ", with the rattle" : ""), refused, locked + " locked closed");
            Check.Str(pre + "the line names the door", port.Lines[0], session.Texts.Items.IsLocked(door.Data.ID));
            Check.Bool(pre + "no key at hand without one", session.DoorUse.KeyAtHand(door) == null, true);

            // THE KEY IN THE PACK: by itself only where the port says so (the modern scheme).
            UWObject key = new UWObject((ushort)WorldUseKeyId) { Owner = WorldUseLockId };

            inventory.PickUpToCursor(key);
            inventory.DropCursorItemInFirstFreeBackpackSlot();

            Check.Bool(pre + "the key in the pack fits", session.DoorUse.KeyAtHand(door) == key, true);
            Check.Str(pre + "the classic scheme does not use it by itself", UseLog(use, port, door.Data) + " " + DoorState(door),
                locked + " locked closed");

            port.KeyUsedAutomatically = true;
            port.Lines.Clear();

            string opened = UseLog(use, port, door.Data) + " " + DoorState(door);

            port.KeyUsedAutomatically = false;

            Check.Str(pre + "the automatic key unlocks and opens it" + (isUw2 ? ", the lock's own trigger first" : ""), opened,
                (isUw2 ? "Used [trigger, line, trigger]" : "Used [line, trigger]") + " unlocked moving");
            Check.Str(pre + "the key says its name", port.Lines[0], session.Texts.Sentence("msg.door.unlocked_with",
                session.Texts.TheObject(key.ID, UWGrammarCase.Dative)));
            Check.Bool(pre + "no key is at hand for an unlocked door", session.DoorUse.KeyAtHand(door) == null, true);

            inventory.RemoveItem(key);
        }

        // ------------------------------------------------- The container

        /// <summary>A thing of id on the coin's spot, in its tile's list, holding contents.</summary>
        private static UWObject WorldThingAt(UWLevel level, int id, UWObject coin, params UWObject[] contents)
        {
            UWObject thing = UseThingAt(id, coin);

            thing.Quality = 1;
            thing.Contents.AddRange(contents);
            level.GetTile(coin.TileX, coin.TileY).ObjectsInTile.Add(thing);

            return thing;
        }

        private static UWObject WorldUseGem()
        {
            return new UWObject(0xA2) { Quality = 0x28 };
        }

        private static void CheckContainerUse(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin, bool isUw2,
            string pre)
        {
            UWSessionUse use = session.Use;
            UWObject gem = WorldUseGem();
            UWObject lockedChest = WorldThingAt(level, UWObjectMechanics.ChestObjectId, coin, WorldUseLock(WorldUseLockId, true), gem);

            port.Lines.Clear();

            string refused = UseLog(use, port, lockedChest) + " " + lockedChest.Contents.Count + " " + LiesInWorld(level, gem);

            Check.Str(pre + "a locked chest says so and keeps its contents", refused, "Used [line, trigger] 2 False");
            Check.Str(pre + "its line", port.Lines[0], session.Texts.Items.IsLocked(lockedChest.ID));

            // UNLOCKED it is emptied around its spot: the first game's lock falls out, the second game frees it and says so.
            UWObject lockObject = lockedChest.Contents[0];

            UWObjectMechanics.SetLockLocked(lockObject, false);
            port.Lines.Clear();

            string emptied = UseLog(use, port, lockedChest) + " " + lockedChest.Contents.Count + " " + LiesInWorld(level, gem) + " "
                + LiesInWorld(level, lockObject);

            Check.Str(pre + "unlocked its contents lie on the floor" + (isUw2 ? ", the lock freed" : ", the lock with them"), emptied,
                isUw2 ? "Used [line, trigger] 0 True False" : "Used [trigger] 0 True True");

            if (isUw2)
                Check.Str(pre + "\"You empty the ...\"", port.Lines[0], session.Texts.Items.Emptied(lockedChest.ID));

            Check.Bool(pre + "the contents went down within the scatter's six eighths",
                System.Math.Abs((gem.TileX << 3) + gem.XPos - (coin.TileX << 3) - coin.XPos) <= UWScatterRules.LootRadius
                && System.Math.Abs((gem.TileY << 3) + gem.YPos - (coin.TileY << 3) - coin.YPos) <= UWScatterRules.LootRadius, true);

            port.Lines.Clear();
            UseLog(use, port, lockedChest);
            Check.Str(pre + "the empty one says it is empty", string.Join("|", port.Lines), session.Texts.Items.IsEmpty(lockedChest.ID));

            session.World.OwnWorld.Objects.Remove(lockedChest);
            session.World.OwnWorld.Objects.Remove(gem);
            session.World.OwnWorld.Objects.Remove(lockObject);
        }

        // ------------------------------------------------- A thing broken by a blow

        /// <summary>The piles of debris (0xD5 to 0xDC: the first game rolls one of its kinds, the second leaves wood chips of
        /// furniture) that came to lie on the coin's tile since before.</summary>
        private static int DebrisSince(UWLevel level, UWObject coin, List<UWObject> before)
        {
            int count = 0;

            foreach (UWObject lying in level.GetTile(coin.TileX, coin.TileY).ObjectsInTile)
            {
                if (!before.Contains(lying) && lying.ID >= 0xD5 && lying.ID <= 0xDC)
                    count++;
            }

            return count;
        }

        /// <summary>A use trigger with a text trap in two free records of the level, hung under the thing.</summary>
        private static void HangTextTrap(DataImport data, UWLevel level, UWObject thing)
        {
            UWObject trap = new UWObject((ushort)UWObjectMechanics.TextStringTrapId);

            // The first text of the level's block that is not blank.
            while (trap.Owner < 31 && string.IsNullOrWhiteSpace(data.GameData.GetLevelMessage(UWObjectMechanics.GetTextTrapStringIndex(trap))))
                trap.Owner++;

            UWObject trigger = new UWObject((ushort)UWObjectMechanics.UseTriggerId) { Quality = (ushort)thing.TileX, Owner = (ushort)thing.TileY, Flags = 7 };

            level.Masterlist.Add(trap);
            trigger.Quantity = (ushort)(level.Masterlist.Count - 1);
            level.Masterlist.Add(trigger);
            thing.Quantity = (ushort)(level.Masterlist.Count - 1);
            thing.Contents.Add(trigger);
        }

        /// <summary>The thing gets its body and one plain blow that breaks it, through the core world; "gone, one pile".</summary>
        private static string Smash(UWGameSession session, UWLevel level, UWObject coin, UWObject thing)
        {
            List<UWObject> before = new List<UWObject>(level.GetTile(coin.TileX, coin.TileY).ObjectsInTile);
            UWBody body = session.World.Bodies.MakeFor(thing, session.Data.CommonObjectProperties, level);

            session.World.OwnWorld.Blows.Damage(UWDamageTarget.ObjectOf(null, body), UWBlow.PlayerBlow(200));

            return (LiesInWorld(level, thing) ? "stands" : "gone") + " " + DebrisSince(level, coin, before);
        }

        private static void CheckThingDestruction(UWGameSession session, RecordingUsePort port, UWLevel level, UWObject coin, bool isUw2, string pre)
        {
            List<string> log = new List<string>();

            // The session's own trap hosts: the trigger's text is asked for, not that it went off.
            session.World.Traps.UseHostsForChecks(null);
            session.Ports.Presentation = new LoggingPresentation(log);

            try
            {
                UWObject gem = WorldUseGem();
                UWObject chest = WorldThingAt(level, UWObjectMechanics.ChestObjectId, coin, WorldUseLock(WorldUseLockId, true), gem);

                Check.Str(pre + "a smashed chest loses its one lock, spills and becomes debris, no line",
                    Smash(session, level, coin, chest) + " " + LiesInWorld(level, gem) + " " + string.Join("|", log), "gone 1 True ");

                // ITS USE TRIGGER GOES OFF FIRST, also for a thing that is neither chest nor bag.
                UWObject trapped = WorldThingAt(level, UWObjectMechanics.NightstandObjectId, coin);

                HangTextTrap(session.World.Data, level, trapped);
                log.Clear();
                Check.Str(pre + "a use trigger speaks as the thing breaks", Smash(session, level, coin, trapped) + " " + log.Count, "gone 1 1");

                UWObject kept = WorldUseGem();
                UWObject twice = WorldThingAt(level, UWObjectMechanics.ChestObjectId, coin, WorldUseLock(WorldUseLockId, true),
                    WorldUseLock(WorldUseLockId, true), kept);

                log.Clear();
                Check.Str(pre + "a second lock says so and its contents go with it",
                    Smash(session, level, coin, twice) + " " + LiesInWorld(level, kept) + " " + string.Join("|", log),
                    "gone 1 False message " + session.Texts.Items.IsLocked(twice.ID));

                UWObject inside = WorldUseGem();
                UWObject stand = WorldThingAt(level, UWObjectMechanics.NightstandObjectId, coin, inside);

                log.Clear();
                Check.Str(pre + "a nightstand is not used: its contents are gone",
                    Smash(session, level, coin, stand) + " " + LiesInWorld(level, inside) + " " + string.Join("|", log), "gone 1 False ");

                // THE BAG has no body: the blast wears it out (UWTileBlastRules) and hands it over.
                UWObject coinInBag = WorldUseGem();
                UWObject bag = WorldThingAt(level, 0x80, coin, coinInBag);
                UWTilePos tile = new UWTilePos(coin.TileX, coin.TileY);
                bool spared = true;

                for (int tries = 0; tries < 50 && spared; tries++)
                {
                    session.ThingDestruction.Destroy(session.World.OwnWorld, tile, bag, UWDamageTypes.Fire);
                    spared = LiesInWorld(level, bag);
                }

                Check.Str(pre + "a burnt bag the culling test takes spills and is gone", spared + " " + LiesInWorld(level, coinInBag), "False True");

                // DEBRIS WHERE IT LIES, once.
                UWObject wand = WorldThingAt(level, 0x98, coin);
                List<UWObject> before = new List<UWObject>(level.GetTile(coin.TileX, coin.TileY).ObjectsInTile);

                session.ThingDestruction.LeaveDebris(wand);
                session.ThingDestruction.LeaveDebris(wand);
                Check.Str(pre + "a thing left as debris once, nothing for one that is gone",
                    LiesInWorld(level, wand) + " " + (level.GetTile(coin.TileX, coin.TileY).ObjectsInTile.Count - before.Count), "False 0");
            }
            finally
            {
                port.Register(session);
            }
        }

        // ------------------------------------------------- The trap disarmed

        /// <summary>The first trapped thing of the game's levels, with its level the session's; null for none.</summary>
        private static UWObject FirstTrappedThing(UWGameSession session)
        {
            for (int index = 0; index < session.World.Levels.Count; index++)
            {
                UWLevel level = session.World.Levels[index];

                if (level == null)
                    continue;

                session.World.EnterLevel(index, level, session.World.Data);

                foreach (UWObject obj in level.Masterlist)
                {
                    if (obj != null && !(obj is UWNpc) && obj.TileX > 0 && session.Game.Traps.DetectsTrap(session, obj, 100))
                        return obj;
                }
            }

            return null;
        }

        private static void CheckDisarm(UWGameSession session, UWObject coin, string pre)
        {
            List<string> log = new List<string>();
            IUWPresentationPort linesBefore = session.Ports.Presentation;
            int levelBefore = session.World.LevelIndex;

            session.Ports.Presentation = new LoggingPresentation(log);

            try
            {
                session.Game.Traps.DisarmTrap(session, coin, UWTrapDisarming.SpellTrapSkill);
                session.Game.Traps.DisarmTrap(session, null, UWTrapDisarming.SpellTrapSkill);
                Check.Str(pre + "no trap, no word", string.Join("|", log), "");

                UWObject trapped = FirstTrappedThing(session);

                Check.Bool(pre + "a trapped thing lies in the game", trapped != null, true);

                session.Game.Traps.DisarmTrap(session, trapped, 100);
                Check.Str(pre + "a sure hand disarms it with one line, and it is found no more",
                    log.Count + " " + session.Game.Traps.DetectsTrap(session, trapped, 100), "1 False");
            }
            finally
            {
                session.Ports.Presentation = linesBefore;
                session.World.EnterLevel(levelBefore, session.World.Levels[levelBefore], session.World.Data);
                session.World.IsLevelBuilt = true;
            }
        }

        // ------------------------------------------------- The anvil

        private static void CheckAnvilRepair(UWGameSession session, RecordingUsePort port, bool isUw2, string pre)
        {
            UWInventoryModel inventory = session.PlayerState.Inventory;
            UWObject sword = new UWObject(RepairSwordId) { Quality = 20 };

            inventory.PickUpToCursor(sword);
            inventory.DropCursorItemInFirstFreeBackpackSlot();
            port.Log.Clear();
            session.AnvilRepair.Use(sword, port);

            string asked = session.Prompt.IsAskingYesNo + " " + LogOf(port);
            int clockBefore = session.PlayerState.Vitals.ClockValue;

            session.Prompt.Answer(false);
            Check.Str(pre + "a worn sword is estimated, a no changes nothing",
                asked + " " + sword.Quality + " " + (session.PlayerState.Vitals.ClockValue - clockBefore) + " " + LogOf(port), "True [] 20 0 []");

            session.AnvilRepair.Use(sword, port);
            port.Lines.Clear();
            session.Prompt.Answer(true);
            Check.Str(pre + "a yes" + (isUw2 ? "" : " shows the anvil,") + " tries and says how it went", LogOf(port) + " " + port.Lines.Count,
                isUw2 ? "[line] 1" : "[cutscene 104, line] 1");
            Check.Bool(pre + "the attempt takes at least a quarter of an hour",
                session.PlayerState.Vitals.ClockValue - clockBefore >= 15 * UWGameClock.UnitsPerMinute, true);

            port.Log.Clear();
            session.AnvilRepair.Use(new UWObject(RepairBowId) { Quality = 20 }, port);
            Check.Str(pre + "a bow cannot be repaired, nothing asked", session.Prompt.IsAskingYesNo + " " + LogOf(port),
                "False [say " + UWRepairRules.CannotRepairMessageOf(session.Game.Game) + "]");

            inventory.RemoveItem(sword);
        }
    }
}
