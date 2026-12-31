using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The creature's game side as the engine-free UWCreatureActor,
    /// run headless on level 1's own goblins and doors with a fake creature world (on FakeWorld) and
    /// a logging fake view. Pinned: the setup (index, path bit, the spawn spot, a creature saved
    /// while dying), the snapshots of the player, another creature and an object, the doors (use,
    /// lockpick, bash), the blow on nothing, the world, an object, the player and another creature -
    /// with the creature's blow drawing exactly what UWAttackResolution.CreatureBlow draws, seed by
    /// seed - the same side spared without a draw, the damage intake (DamageNPC), the spells on the
    /// creature with their resistance, the music rule, the teleport, the talk, the missile and the
    /// death's events. Needs the installation (the creature table, COMOBJ, level 1).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private ActorUnderTest MakeActor(FakeCreatureWorld world, UWNpc npc, UWObjectClassProperties.Critter row,
            int resistances = 0)
        {
            UWHealth health = new UWHealth(Session);

            health.Initialise(System.Math.Max(1, (int)row.Vitality), 0, 0, row.DefensePower, resistances,
                System.Math.Max(1, (int)npc.HitPoints));

            FakeCreatureView view = new FakeCreatureView { Health = health };
            UWCreatureActor actor = new UWCreatureActor(npc, row, true, world, view, health, Session);

            view.Actor = actor;
            world.Actors[npc] = actor;

            return new ActorUnderTest { Actor = actor, View = view, Health = health };
        }

        private void CheckCreatureActor(DataImport data)
        {
            Check.Group("Creature actor (cleanup step 4.11)");

            if (data == null || data.Session.World.Levels == null || data.Session.World.Levels.Count == 0 || data.GameData.ObjectClassProperties == null
                || data.GameData.CommonObjectProperties == null || data.GameData.ObjectProperties == null)
            {
                Fail("creature actor", "no data");

                return;
            }

            UWLevel level = data.Session.World.Levels[0];
            List<UWNpc> walkers = new List<UWNpc>();
            List<UWObjectClassProperties.Critter> rows = new List<UWObjectClassProperties.Critter>();
            int doorIndex = 0;

            for (int index = 2; index < level.Masterlist.Count; index++)
            {
                UWObject candidate = level.Masterlist[index];

                if (candidate is UWNpc npc && walkers.Count < 2 && UWObjectIds.IsCreature(npc.ID) && npc.HitPoints > 0
                    && npc.TileX > 0 && data.GameData.ObjectClassProperties.TryGetCritter(npc.ID, out UWObjectClassProperties.Critter row)
                    && !row.IsFlier && !row.IsSwimmer && row.Attacks != null)
                {
                    walkers.Add(npc);
                    rows.Add(row);
                }

                if (doorIndex == 0 && candidate != null && candidate.ID >= 0x140 && candidate.ID <= 0x145 && candidate.TileX > 0)
                    doorIndex = index;
            }

            if (walkers.Count < 2 || doorIndex == 0)
            {
                Fail("creature actor", "level 1 has no two walking creatures and a closed door");

                return;
            }

            CheckActorSetup(data, level, walkers[0], rows[0]);
            CheckActorQueries(data, level, walkers, rows, doorIndex);
            CheckActorDoors(data, level, walkers[0], rows[0], doorIndex);
            CheckActorBlows(data, level, walkers, rows);
            CheckActorReactions(data, level, walkers[0], rows[0]);
            CheckActorEvents(data, level, walkers[0], rows[0]);
            CheckLevelActors(data, level, walkers, rows);
        }

        /// <summary>THE CORE'S CREATURE LIST (UWLevelActors): the order of joining, a creature
        /// coming back joins at the end, no creature twice, the index table keeps the newest and a former's leaving does not
        /// take it out, the player's index and 0 answer nothing.</summary>
        private void CheckLevelActors(DataImport data, UWLevel level, List<UWNpc> walkers, List<UWObjectClassProperties.Critter> rows)
        {
            FakeCreatureWorld world = ActorWorld(data, level);
            UWCreatureActor one = MakeActor(world, walkers[0], rows[0]).Actor;
            UWCreatureActor other = MakeActor(world, walkers[1], rows[1]).Actor;
            UWCreatureActor oneAgain = MakeActor(world, walkers[0], rows[0]).Actor;
            UWLevelActors list = new UWLevelActors();

            string Order()
            {
                List<string> at = new List<string>();

                foreach (UWCreatureActor actor in list.Active)
                    at.Add(actor == one ? "one" : actor == other ? "other" : actor == oneAgain ? "again" : "?");

                return string.Join(",", at);
            }

            list.Join(one);
            list.Join(other);
            list.Join(one);
            Check.Str("level actors: in the order of joining, none twice", Order(), "one,other");
            ExpectBool("level actors: the index answers", list.AtIndex(one.Index) == one && list.AtIndex(other.Index) == other, true);

            list.Leave(one);
            list.Join(one);
            Check.Str("level actors: one coming back joins at the end", Order(), "other,one");

            list.Join(oneAgain);
            ExpectBool("level actors: the newest of an index answers", list.AtIndex(one.Index) == oneAgain, true);
            list.Leave(one);
            ExpectBool("level actors: the former's leaving keeps the newest", list.AtIndex(one.Index) == oneAgain, true);
            Check.Str("level actors: the former is out of the order", Order(), "other,again");

            list.Leave(oneAgain);
            ExpectBool("level actors: the last of an index gone, nothing answers", list.AtIndex(one.Index) == null, true);
            ExpectBool("level actors: the player's index and 0 answer nothing", list.AtIndex(UWLevelActors.PlayerIndex) == null
                && list.AtIndex(0) == null, true);
            ExpectInt("level actors: one left", list.Count, 1);

            // THE SEARCH OVER THE LIST: the creature as the search sees it, the area search and the actor
            // of an object.
            UWLevelActors worldList = new UWLevelActors();

            worldList.Join(one);
            worldList.Join(other);

            UWCreatureRef searchRef = one.SearchRef;
            UWNpc npc = one.Npc;

            ExpectBool("level actors: the search's reference is its object, record and index", searchRef.Object == walkers[0]
                && searchRef.Npc == npc && searchRef.Index == one.Index && !searchRef.IsDead, true);
            ExpectBool("level actors: its body tile is the record's", searchRef.BodyTile.X == npc.RecordTileX && searchRef.BodyTile.Y == npc.RecordTileY, true);

            List<UWCreatureRef> found = new List<UWCreatureRef>();
            List<UWCreatureActor> foundActors = new List<UWCreatureActor>();
            UWTileArea around = UWTileArea.Around(new UWTilePos(npc.RecordTileX, npc.RecordTileY), 0, 0, UWCreatureTile.Body);
            bool sameTile = other.Npc.RecordTileX == npc.RecordTileX && other.Npc.RecordTileY == npc.RecordTileY;

            ExpectInt("level actors: the search finds the one on its tile", worldList.FindCreatures(around, UWCreatureFilter.Any, found),
                sameTile ? 2 : 1);
            ExpectBool("level actors: ... first in the list's order", found.Count > 0 && found[0].Npc == npc, true);
            ExpectInt("level actors: the actors' search finds the same", worldList.FindActors(around, UWCreatureFilter.Any, foundActors),
                found.Count);
            ExpectInt("level actors: the whole level holds both",
                worldList.FindCreatures(UWTileArea.WholeLevel, UWCreatureFilter.Any, found), 2);
            ExpectBool("level actors: the actor of its object", worldList.ActorOf(walkers[0]) == one
                && worldList.ActorOf(walkers[1]) == other, true);
            ExpectBool("level actors: an object that is no creature in the list has none",
                worldList.ActorOf(new UWObject(0x20)) == null && worldList.ActorOf(null) == null, true);
        }

        private FakeCreatureWorld ActorWorld(DataImport data, UWLevel level)
        {
            FakeWorld world = new FakeWorld(_context) { Data = data, Level = level, LevelIndex = 0 };

            world.Body.Numbers = new UWPlayerVitals(null, Session);

            return new FakeCreatureWorld(world);
        }

        /// <summary>The setup: the index in the master list, no stored path, the spawn spot, the
        /// record as the body's store, and a creature saved while dying.</summary>
        private void CheckActorSetup(DataImport data, UWLevel level, UWNpc npc, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, level);

            npc.HasPath = true;

            ActorUnderTest one = MakeActor(world, npc, row);
            UWNpc record = one.Actor.Npc;

            ExpectInt("setup: the index is the master list's", one.Actor.Index, level.Masterlist.IndexOf(npc));

            // THE INDEX THE WORLD'S CREATURE MEMBERS GO BY: the level's answer for the
            // creature's object is the actor's index; no creature is 0; a level made without a file gets a store to
            // give a creature one.
            ExpectInt("index: the level's creature index of the object is the actor's", level.CreatureIndexOf(npc), one.Actor.Index);
            ExpectInt("index: the world's for a level object is the same", world.WorldFake.Creatures.IndexOf(npc), one.Actor.Index);
            ExpectBool("index: nothing, a thing in no list, a static slot's thing and the player's slot are no creature",
                level.CreatureIndexOf(null) == 0 && level.CreatureIndexOf(new UWNpc(npc.ID)) == 0
                && level.CreatureIndexOf(level.Masterlist[UWLevArkLayout.MobileCount]) == 0
                && level.CreatureIndexOf(level.Masterlist[UWLevelActors.PlayerIndex]) == 0, true);

            UWLevel madeUp = new UWLevel(0);
            UWNpc critter = new UWNpc(npc.ID);
            bool made = madeUp.MakeObjectStore();

            ExpectBool("index: a level made without a file gets its store once, every slot free",
                made && !madeUp.MakeObjectStore() && madeUp.Masterlist.Count == UWLevArkLayout.ObjectCount
                && madeUp.FreeMobileSlots.Count == UWLevArkLayout.MobileCount - UWLevArkLayout.FirstFreeMobileSlot
                && madeUp.FreeStaticSlots.Count == UWLevArkLayout.ObjectCount - UWLevArkLayout.MobileCount
                && madeUp.ActiveMobiles.Count == 0, true);
            ExpectBool("index: a creature put into it takes the top slot and answers to it",
                madeUp.TryPlaceInFreeMobileSlot(critter, out int put) && put == UWLevArkLayout.MobileCount - 1
                && madeUp.CreatureIndexOf(critter) == put, true);
            ExpectBool("index: a level read from a file keeps its store", level.MakeObjectStore(), false);
            ExpectBool("setup: no stored path (clear_paths)", record.HasPath, false);
            ExpectBool("setup: it has not moved", one.Actor.Movement.HasMoved, false);
            ExpectBool("setup: the body reads the record", one.Health.HasStore && one.Health.CurrentHealth == record.HitPoints, true);
            ExpectBool("setup: a living one is not loaded dying", one.Actor.Death.IsLoadedDying, false);

            int fineX = record.FineX;

            record.FineX = (fineX + 1) & 7;
            ExpectBool("setup: an eighth further it has moved", one.Actor.Movement.HasMoved, true);
            record.FineX = fineX;

            UWNpc dying = new UWNpc(npc.ID);

            dying.HitPoints = 0;
            dying.SetAnimation(Session.Game.Critter, UWCritterBrain.AnimDying);

            UWCreatureActor loaded = new UWCreatureActor(dying, row, true, world, new FakeCreatureView(), null,
                Session);

            ExpectBool("setup: saved while dying loads dying (B11)", loaded.Death.IsLoadedDying, true);
            ExpectInt("setup: an object not in the list has index 0", loaded.Index, 0);

            UWCreatureActor scratch = new UWCreatureActor(null, row, true, world, new FakeCreatureView(), null,
                Session);

            ExpectBool("setup: without data a scratch record, index 0",
                scratch.Npc != null && scratch.Index == 0 && scratch.Npc.ID == UWObjectClassProperties.CritterFirstId, true);
        }

        /// <summary>The questions the brain asks: the level, the player, another creature, an
        /// object.</summary>
        private void CheckActorQueries(DataImport data, UWLevel level, List<UWNpc> walkers,
            List<UWObjectClassProperties.Critter> rows, int doorIndex)
        {
            FakeCreatureWorld world = ActorWorld(data, level);
            ActorUnderTest one = MakeActor(world, walkers[0], rows[0]);
            ActorUnderTest other = MakeActor(world, walkers[1], rows[1]);
            ICritterHost host = one.Host;
            UWNpc npc = one.Actor.Npc;

            UWTile tile = level.GetTile(npc.RecordTileX, npc.RecordTileY);

            ExpectInt("queries: the floor level of its tile", host.FloorLevelAt(npc.RecordTileX, npc.RecordTileY), tile.FloorHeight >> 4);
            ExpectInt("queries: off the map, 0", host.FloorLevelAt(-1, 70), 0);
            ExpectInt("queries: the dungeon level, 1-based", host.DungeonLevel, 1);
            ExpectBool("queries: no orb rule on level 1", host.TybalOrbStands, false);

            data.GameData.CommonObjectProperties.TryGet(walkers[0].ID, out UWCommonObjectProperties.Entry own);
            ExpectInt("queries: its own height is COMOBJ's (the brain's, step 4.13)", one.Actor.Brain.OwnObjectHeight, own.Height);

            world.Player = new CritterTarget { Exists = true, Index = 1, IsPlayer = true, X = 99, Y = 77 };
            CritterTarget player = host.GetObject(UWCritterBrain.PlayerIndex);

            ExpectBool("queries: the player is the world's snapshot", player.Exists && player.X == 99 && player.Y == 77, true);

            world.PlayerThere = false;
            ExpectBool("queries: no player, none", host.GetObject(UWCritterBrain.PlayerIndex).Exists, false);

            CritterTarget creature = host.GetObject(other.Actor.Index);
            UWNpc otherRecord = other.Actor.Npc;

            data.GameData.CommonObjectProperties.TryGet(walkers[1].ID, out UWCommonObjectProperties.Entry otherSize);
            ExpectBool("queries: another creature from its actor's record",
                creature.Exists && creature.IsCreature && creature.X == otherRecord.EighthsX && creature.Y == otherRecord.EighthsY
                && creature.HitPoints == otherRecord.HitPoints && creature.ObjectHeight == otherSize.Height
                && creature.Kind == rows[1].GeneralType, true);

            other.Actor.Host.OnDeathStarted(false);
            ExpectInt("queries: a dead one has 0 hit points", host.GetObject(other.Actor.Index).HitPoints, 0);

            UWObject door = level.Masterlist[doorIndex];
            CritterTarget doorTarget = host.GetObject(doorIndex);

            ExpectBool("queries: an object from its data",
                doorTarget.Exists && !doorTarget.IsCreature && doorTarget.ItemId == (door.ID & 0x1FF)
                && doorTarget.X == (door.TileX << 3) + (door.XPos & 7) && doorTarget.HitPoints == 0, true);
            ExpectBool("queries: index 0 and past the list are nothing",
                !host.GetObject(0).Exists && !host.GetObject(level.Masterlist.Count).Exists, true);

            ExpectBool("queries: no motion core, an empty step and no picture moved",
                !host.RunMotion().Collided && !one.View.Log.Exists(line => line.StartsWith("place")), true);
            ExpectBool("queries: no route, no straight line and no path",
                !host.IsStraightLineClear(npc.RecordTileX + 1, npc.RecordTileY)
                && !host.TryFindPath(npc.EighthsX, npc.EighthsY, 0, npc.RecordTileX + 1, npc.RecordTileY, 0, 0, new List<UWTilePos>(),
                    new List<bool>()), true);
        }

        /// <summary>The doors through the world's doors (UWLevelDoor.AnswerUse with the creature as the
        /// user, the lockpick only unlocking, the bash charged to the creature).</summary>
        private void CheckActorDoors(DataImport data, UWLevel level, UWNpc npc, UWObjectClassProperties.Critter row,
            int doorIndex)
        {
            FakeCreatureWorld world = ActorWorld(data, level);
            ActorUnderTest one = MakeActor(world, npc, row);
            ICritterHost host = one.Host;
            UWObject doorData = level.Masterlist[doorIndex];
            FakeDoor door = new FakeDoor(world.WorldFake.Log, doorData, true);
            int owner = doorData.Owner;

            ExpectBool("doors: a door the world does not know stays shut", host.UseDoor(doorIndex), false);

            world.WorldFake.DoorList.Add(door);
            doorData.Owner = (ushort)(owner & ~1);
            door.LockState.Lock();

            ExpectBool("doors: a locked door refuses", host.UseDoor(doorIndex) || !door.Closed, false);

            door.LockState.Unlock();
            doorData.Owner = (ushort)(owner | 1);
            ExpectBool("doors: a spiked door refuses a creature (UseRect)", host.UseDoor(doorIndex) || !door.Closed, false);

            doorData.Owner = (ushort)(owner & ~1);
            ExpectBool("doors: an unlocked door opens", host.UseDoor(doorIndex) && !door.Closed
                && world.WorldFake.Log.Contains("door " + doorData.TileX + "/" + doorData.TileY + " moved by Creature"), true);
            ExpectBool("doors: an open door is open", host.UseDoor(doorIndex), true);

            door.Closed = true;
            door.LockState.Lock();
            Session.Random.Reseed(7);
            host.PickDoor(doorIndex, 0);
            ExpectBool("doors: a lockpick only unlocks - the door stays shut", door.Closed, true);

            host.BashDoor(doorIndex, 5);
            // No sound and no show: damage_item plays nothing.
            ExpectBool("doors: the bash lands on the door charged to the creature",
                world.WorldFake.BlowLines.Exists(blow => blow.StartsWith("object " + doorData.ID + " takes")), true);

            doorData.Owner = (ushort)owner;
        }

        /// <summary>The blow by what it met, and the creature's blow drawing what
        /// UWAttackResolution.CreatureBlow draws (the 4.9b order), seed by seed.</summary>
        private void CheckActorBlows(DataImport data, UWLevel level, List<UWNpc> walkers,
            List<UWObjectClassProperties.Critter> rows)
        {
            FakeCreatureWorld world = ActorWorld(data, level);
            ActorUnderTest one = MakeActor(world, walkers[0], rows[0]);
            ActorUnderTest other = MakeActor(world, walkers[1], rows[1]);
            ICritterHost host = one.Host;

            one.Actor.Npc.IsAlly = false;
            other.Actor.Npc.IsAlly = false;

            world.Contact = UWMeleeContact.Nothing;
            host.OnBlow(1, 0, 128, 0, 0);
            ExpectBool("blow: nothing in reach is a miss at the attacker",
                one.View.HasEvent("blow 0: nothing in reach") && one.View.Log.Contains("miss")
                && world.WorldFake.BlowLines.Count == 0, true);

            one.View.Log.Clear();
            world.Contact = UWMeleeContact.OfWorld("a wall", null);
            host.OnBlow(1, 1, 128, 0, 0);
            ExpectBool("blow: the world gets the impact, then the miss",
                world.Log.IndexOf("world blow") >= 0 && one.View.Log.Contains("miss") && world.WorldFake.BlowLines.Count == 0, true);
            ExpectInt("blow: the attack index follows the blow", one.Actor.Melee.AttackIndex, 1);

            UWObject barrel = new UWObject(0x15F);

            world.Contact = UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(barrel), true, "barrel", null);
            Session.Random.Reseed(11);
            host.OnBlow(1, 0, 128, 0, 2);
            Session.Random.Reseed(11);
            UWAttackOutcome objectOutcome = Session.AttackResolution.Resolve(
                Session.AttackResolution.CreatureAttacker(rows[0], true, 0, one.Actor.Npc.IsStrong, one.Actor.Index, 128, 2),
                UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart);
            ExpectBool("blow: an object takes the rolled damage without a check",
                world.Log.Contains("object blow " + objectOutcome.HitVolume)
                && world.WorldFake.BlowLines.Contains("object " + barrel.ID + " takes " + objectOutcome.Blow.Amount + " type "
                    + objectOutcome.Blow.DamageType), true);

            world.WorldFake.BlowLines.Clear();
            world.Contact = UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(barrel), false, "broken barrel", null);
            host.OnBlow(1, 0, 128, 0, 0);
            ExpectInt("blow: an object that takes no blows takes none", world.WorldFake.BlowLines.Count, 0);

            // The player: the status pass, the pictures, the request.
            world.Player = new CritterTarget { Exists = true, Index = 1, IsPlayer = true, ZPos = one.Actor.Npc.ZPos };
            world.Contact = UWMeleeContact.Player();
            world.Log.Clear();
            Session.Random.Reseed(3);
            host.OnBlow(1, 0, 128, 0, 0);
            ExpectBool("blow: the player's status first, then the pictures and one request",
                world.Log.Count == 2 && world.Log[0] == "player status"
                && (world.Log[1] == "player struck" || world.Log[1] == "player blocked")
                && world.WorldFake.PlayerRequests.Count == 1, true);

            // Another creature of the other side (an ally strikes a hostile one - two of one side spare
            // each other, do_attack), seed by seed against UWAttackResolution.CreatureBlow.
            one.Actor.Npc.IsAlly = true;
            other.Actor.Npc.IsAlly = false;
            one.Actor.GetOwnSize(out int ownRadius, out int ownHeight);
            other.Actor.GetOwnSize(out int otherRadius, out int otherHeight);
            world.Contact = UWMeleeContact.OfCreature(other.Actor);

            int same = 0;
            int hits = 0;
            int misses = 0;
            int seeds = 200;

            for (int seed = 1; seed <= seeds; seed++)
            {
                world.WorldFake.BlowLines.Clear();
                other.View.Log.Clear();

                Session.Random.Reseed(seed);
                host.OnBlow(other.Actor.Index, seed % 3, 160, 0, seed % 5);
                int after = Session.Random.Next(1000);

                Session.Random.Reseed(seed);
                UWAttackOutcome expected = Session.AttackResolution.CreatureBlow(rows[0], true, seed % 3, one.Actor.Npc.IsStrong,
                    one.Actor.Index, 160, seed % 5, one.Actor.Npc.ZPos, ownHeight, 0, other.Actor,
                    other.Actor.Npc.ZPos, other.Actor.Npc.ZPos + otherHeight, out UWAttackerStats stats);
                int expectedAfter = Session.Random.Next(1000);

                string expectedLine = "Creature " + other.Actor.Index + " takes " + expected.Blow.Amount + " type "
                    + expected.Blow.DamageType + " by " + one.Actor.Index;
                bool effect = other.View.Log.Exists(line => line.StartsWith("hit effect"));

                if (expected.Hit)
                    hits++;
                else
                    misses++;

                if (world.WorldFake.BlowLines.Count == 1 && world.WorldFake.BlowLines[0] == expectedLine && after == expectedAfter
                    && other.View.Log[0] == (expected.Hit ? "struck" : "blocked") && effect == expected.LeavesTrace)
                    same++;
            }

            ExpectInt("blow on a creature: the draws, the blow and its pictures of CreatureBlow, " + seeds + " seeds",
                same, seeds);
            ExpectBool("blow on a creature: the seeds give hits and misses", hits > 0 && misses > 0, true);

            // The same side: refused before any draw - two allies, and two that are no allies.
            other.Actor.Npc.IsAlly = true;
            world.WorldFake.BlowLines.Clear();
            CountingRandomSource counter = new CountingRandomSource();

            Session.Random.Use(counter);
            host.OnBlow(other.Actor.Index, 0, 160, 0, 0);
            Session.Random.Use(null);
            ExpectBool("blow on a creature: two allies spare each other without a draw",
                counter.Draws == 0 && world.WorldFake.BlowLines.Count == 0 && one.View.HasEvent("blow 0 refused"), true);

            one.Actor.Npc.IsAlly = false;
            other.Actor.Npc.IsAlly = false;
            Session.Random.Use(counter);
            host.OnBlow(other.Actor.Index, 0, 160, 0, 0);
            Session.Random.Use(null);
            ExpectBool("blow on a creature: two hostile creatures spare each other without a draw",
                counter.Draws == 0 && world.WorldFake.BlowLines.Count == 0, true);

            // A DYING one is struck as the original strikes it (do_attack has no dying test): the draws, the sound and
            // the damage call, no second death. A removed one takes nothing.
            one.Actor.Npc.IsAlly = true;
            other.Actor.Host.OnDeathStarted(false);
            other.View.Log.Clear();
            Session.Random.Use(counter);
            host.OnBlow(other.Actor.Index, 0, 160, 0, 0);
            Session.Random.Use(null);
            ExpectBool("blow on a creature: a dying one is struck, no second death",
                counter.Draws > 0 && world.WorldFake.BlowLines.Count == 1
                && (other.View.Log.Contains("struck") || other.View.Log.Contains("blocked"))
                && other.Actor.Death.State == UWCreatureDeathState.Dying
                && other.View.Events.FindAll(entry => entry.StartsWith("dying")).Count == 1, true);

            other.Actor.Host.OnDeathFinished();
            world.WorldFake.BlowLines.Clear();
            counter = new CountingRandomSource();
            Session.Random.Use(counter);
            host.OnBlow(other.Actor.Index, 0, 160, 0, 0);
            Session.Random.Use(null);
            ExpectBool("blow on a creature: a removed one takes nothing", counter.Draws == 0 && world.WorldFake.BlowLines.Count == 0, true);
        }

        /// <summary>The damage it takes and the spells on it.</summary>
        private void CheckActorReactions(DataImport data, UWLevel level, UWNpc npc, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, level);
            ActorUnderTest one = MakeActor(world, npc, row);
            UWNpc record = one.Actor.Npc;

            record.HitPoints = 20;
            record.Attitude = 2;
            one.Actor.TakeBlow(5, UWCritterBrain.PlayerIndex);
            ExpectBool("intake: DamageNPC takes it off the record and keeps the attacker",
                record.HitPoints == 15 && record.Attacker == UWCritterBrain.PlayerIndex, true);

            int tally = record.DamageTaken;

            // The whole damage into the tally, the byte wrapping (damage_critter's SET_DAMAGE, as the original).
            one.Actor.TakeBlow(500, 7);
            ExpectBool("intake: the whole damage into the tally (a byte), then the death",
                record.HitPoints == 0 && record.DamageTaken == ((tally + 500) & 0xFF) && one.View.Log.Contains("destroyed")
                && one.Actor.IsDead, true);
            ExpectBool("intake: a dead one is not angered", one.Actor.Anger() == -1, true);

            // A fresh actor over the record the death above left (0 hit points, sequence 0x0C) would be
            // one saved while dying, and starts Dying (the death machine): the record is set living first.

            npc.HitPoints = 20;
            npc.SetAnimation(Session.Game.Critter, 0);

            ActorUnderTest fresh = MakeActor(world, npc, row);

            record = fresh.Actor.Npc;
            record.HitPoints = 20;
            record.Attitude = 2;
            record.SetAnimation(Session.Game.Critter, 0);

            ExpectInt("anger: one step of goodwill less", fresh.Actor.Anger(), 1);
            ExpectBool("confusion: goal 2, attitude 1, the player as target",
                fresh.Actor.SpellEffects.Confuse() == UWTargetSpellRules.Result.Shown && record.Goal == 2 && record.Attitude == 1
                && record.GTarg == UWCritterBrain.PlayerIndex, true);
            ExpectBool("paralyse: goal 7",
                fresh.Actor.SpellEffects.Paralyse() == UWTargetSpellRules.Result.Shown && record.Goal == 7, true);

            // Through change_critter_goal - a guard's goal 4 is kept as the old goal and the
            // target becomes the player (uw1 combat/SPELLS.C:366-374, critter/AI.C:1397).
            record.BackupGoal = 0;
            record.Goal = 4;
            record.GTarg = 5;
            ExpectBool("paralyse on a guard: goal 7 for the player, the guarding kept as the old goal",
                fresh.Actor.SpellEffects.Paralyse() == UWTargetSpellRules.Result.Shown && record.Goal == 7
                && record.GTarg == UWCritterBrain.PlayerIndex && record.BackupGoal == 4, true);
            record.BackupGoal = 0;

            record.IsAlly = false;
            record.GTarg = 1;
            ExpectBool("ally: wandering, bound to nobody, the ally bit, attitude 3",
                fresh.Actor.SpellEffects.Befriend() == UWTargetSpellRules.Result.Shown && record.Goal == 2 && record.GTarg == 0
                && record.IsAlly && record.Attitude == 3, true);

            ExpectBool("fear: goal 6 against the player", fresh.Actor.SpellEffects.Flee() == UWTargetSpellRules.Result.Shown
                && record.Goal == 6 && record.GTarg == UWCritterBrain.PlayerIndex, true);
            world.PlayerThere = false;
            ExpectBool("fear: no player, missed", fresh.Actor.SpellEffects.Flee() == UWTargetSpellRules.Result.Missed, true);

            ActorUnderTest resisting = MakeActor(world, npc, row, 3);

            ExpectBool("resistance 3: every spell spent, nothing written",
                resisting.Actor.SpellEffects.Confuse() == UWTargetSpellRules.Result.Spent
                && resisting.Actor.SpellEffects.Paralyse() == UWTargetSpellRules.Result.Spent && record.Goal == 6, true);

            int full = System.Math.Max(2, (int)row.Vitality);

            record.HitPoints = full;
            fresh.Actor.SpellEffects.WeakenByBrokenOrb();
            ExpectBool("orb: the hit points halved plus one, no healing at the exit",
                record.HitPoints == UWTybalOrbRules.WeakenedHitPoints(full) && record.NoLevelExitHealing, true);
            record.NoLevelExitHealing = false;
        }

        /// <summary>The events out of the brain that the actor turns into world and view calls.</summary>
        private void CheckActorEvents(DataImport data, UWLevel level, UWNpc npc, UWObjectClassProperties.Critter row)
        {
            FakeCreatureWorld world = ActorWorld(data, level);
            ActorUnderTest one = MakeActor(world, npc, row);
            ICritterHost host = one.Host;
            UWNpc record = one.Actor.Npc;

            // The music: theme 6 at a swing only while no combat theme plays; the timer always.
            world.Theme = UWMusicSelector.FirstCombatTheme;
            host.PlayMusic(UWCritterRules.CombatTheme, true);
            ExpectBool("music: a combat theme playing keeps on, the timer starts anew",
                !world.WorldFake.Shown.Log.Contains("music " + UWCritterRules.CombatTheme) && world.Log.Contains("mark combat"), true);

            world.Theme = 1;
            host.PlayMusic(UWCritterRules.CombatTheme, true);
            ExpectBool("music: else the combat theme", world.WorldFake.Shown.Log.Contains("music " + UWCritterRules.CombatTheme), true);

            // The teleport: refused on a solid tile, else to the tile's centre on its floor.
            UWTilePos solid = new UWTilePos(-1, -1);

            for (int at = 0; at < 64 * 64 && solid.X < 0; at++)
                if (level.TileData[at].TileType == UWTile.TileTypeEnum.solid)
                    solid = new UWTilePos(at % 64, at / 64);

            int tileX = record.RecordTileX;
            int tileY = record.RecordTileY;

            ExpectBool("teleport: a solid tile refuses", host.Teleport(solid.X, solid.Y), false);
            ExpectBool("teleport: its own tile at the centre and the floor, relinked, the body at once",
                host.Teleport(tileX, tileY) && record.FineX == 4 && record.FineY == 4
                && record.ZPos == (level.GetTile(tileX, tileY).FloorHeight >> 4) << 3
                && world.Log.Contains("relink " + tileX + "/" + tileY) && one.View.Log.Contains("body now"), true);

            // The sleep ambush's landing: can_place with its kind, ITS OWN INDEX, its kind's flier bit and the
            // range; then the record at exactly the spot and height handed - whatever ground the tile has (a bridge's
            // square has its floor far below). No land creature goes onto a water tile.
            int oldZ = record.ZPos;
            UWTilePos own = new UWTilePos(tileX, tileY);

            world.WorldFake.Log.Clear();
            world.WorldFake.CreaturesFit = false;
            ExpectBool("ambush landing: no room, nothing moves",
                !one.Actor.Movement.PlaceAtSpot(own, 6, 1, 96, UWSleepRules.AmbushPlaceRange) && record.FineX == 4 && record.FineY == 4
                && record.ZPos == oldZ, true);
            world.WorldFake.CreaturesFit = true;
            ExpectBool("ambush landing: where it fits, the record at the spot and the height handed",
                one.Actor.Movement.PlaceAtSpot(own, 6, 1, 96, UWSleepRules.AmbushPlaceRange) && record.FineX == 6 && record.FineY == 1
                && record.ZPos == 96 && record.RecordTileX == tileX && record.RecordTileY == tileY, true);
            Check.Str("ambush landing: can_place asked with its kind, its own index, the point, the height and the range",
                world.WorldFake.Log.Count > 0 ? world.WorldFake.Log[world.WorldFake.Log.Count - 1] : "",
                "fits " + npc.ID + " #" + one.Actor.Index + " at " + ((tileX << 3) + 6) + "/" + ((tileY << 3) + 1) + " z 96"
                + (one.Actor.IsFlying ? " flier" : "") + " range 8");
            record.FineX = 4;
            record.FineY = 4;
            record.ZPos = oldZ;

            // The talk: only when a conversation can start.
            world.Talks = false;
            host.OnTalk();
            ExpectBool("talk: none while a conversation is open", world.Log.Contains("talk"), false);
            world.Talks = true;
            host.OnTalk();
            ExpectBool("talk: else the creature's conversation", world.Log.Contains("talk"), true);

            // The missile: the ammunition of the table at the target, counted when made.
            world.Player = new CritterTarget { Exists = true, Index = 1, IsPlayer = true };
            record.GTarg = UWCritterBrain.PlayerIndex;
            host.OnMissileLaunched(0, 0);
            ExpectBool("missile: the arrow with its ranged damage, type missile",
                world.Log.Contains(string.Format("launch {0:X} base {1} type {2}", UWObjectMechanics.FirstAmmunitionObjectId,
                    data.GameData.ObjectProperties.GetRangedDamage(UWObjectMechanics.FirstAmmunitionObjectId), UWDamageTypes.Missile))
                && one.Actor.Missiles.ShotsFired == 1, true);

            world.LaunchRoom = false;
            host.OnMissileLaunched(0, 0);
            ExpectInt("missile: no room at the start, none made", one.Actor.Missiles.ShotsFired, 1);

            world.PlayerThere = false;
            world.LaunchRoom = true;
            int launches = world.Log.FindAll(line => line.StartsWith("launch")).Count;

            host.OnMissileLaunched(0, 0);
            ExpectInt("missile: no target, no missile", world.Log.FindAll(line => line.StartsWith("launch")).Count, launches);

            // The drowning and the death's events, in the order the remains rely on.
            host.OnDrowned();
            ExpectBool("drowning: the view's splash", one.View.Log.Contains("drowning"), true);

            // Committed once by the death machine: the end commits
            // only a death that never started (a drowning).
            one.View.Log.Clear();
            host.OnDeathStarted(false);
            host.OnDeathFinished();
            // The record's picture right after the commit: the
            // first death picture at once, as the original's renderer draws the record.
            ExpectBool("death: destroyed when it starts, its picture at once, complete at frame 3",
                string.Join(",", one.View.Log) == "destroyed,motion " + one.Actor.Npc.Animation(Session.Game.Critter) + "/"
                + one.Actor.Npc.Frame + ",complete death", true);
            ExpectBool("death: no veto without a whoami", host.VetoDeath(), false);
        }
    }
}
