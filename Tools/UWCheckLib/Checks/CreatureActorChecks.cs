using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup step 4.11 (2026-10-18): the creature's game side as the engine-free UWCreatureActor,
    /// run headless on level 1's own goblins and doors with a fake creature world (on FakeWorld) and
    /// a logging fake view. Pinned: the setup (index, path bit, the spawn spot, a creature saved
    /// while dying), the snapshots of the player, another creature and an object, the doors (use,
    /// lockpick, bash), the blow on nothing, the world, an object, the player and another creature -
    /// with the creature's blow drawing exactly what UWAttackResolution.CreatureBlow draws, seed by
    /// seed - the same side spared without a draw, the damage intake (DamageNPC), the spells on the
    /// creature with their resistance, the music rule, the teleport, the talk, the missile and the
    /// death's events. Needs the installation (the creature table, COMOBJ, level 1).
    /// </summary>
    public static partial class SelfChecks
    {
        private static ActorUnderTest fMakeActor(FakeCreatureWorld pOWorld, UWNpc pONpc, UWObjectClassProperties.Critter pORow,
            int piResistances = 0)
        {
            UWHealth lOHealth = new UWHealth();

            lOHealth.Initialise(System.Math.Max(1, (int)pORow.Vitality), 0, 0, pORow.DefensePower, piResistances,
                System.Math.Max(1, (int)pONpc.HitPoints));

            FakeCreatureView lOView = new FakeCreatureView { Health = lOHealth };
            UWCreatureActor lOActor = new UWCreatureActor(pONpc, pORow, true, pOWorld, lOView, lOHealth, UWGameSession.Current);

            lOView.Actor = lOActor;
            pOWorld.Actors[pONpc] = lOActor;

            return new ActorUnderTest { Actor = lOActor, View = lOView, Health = lOHealth };
        }

        private static void fCheckCreatureActor(DataImport pOData)
        {
            Check.Group("Creature actor (cleanup step 4.11)");

            if (pOData == null || pOData.Levels == null || pOData.Levels.Count == 0 || pOData.ObjectClassProperties == null
                || pOData.CommonObjectProperties == null || pOData.ObjectProperties == null)
            {
                fFail("creature actor", "no data");

                return;
            }

            UWLevel lOLevel = pOData.Levels[0];
            List<UWNpc> lOWalkers = new List<UWNpc>();
            List<UWObjectClassProperties.Critter> lORows = new List<UWObjectClassProperties.Critter>();
            int liDoorIndex = 0;

            for (int liIndex = 2; liIndex < lOLevel.Masterlist.Count; liIndex++)
            {
                UWObject lOObject = lOLevel.Masterlist[liIndex];

                if (lOObject is UWNpc lONpc && lOWalkers.Count < 2 && UWObjectIds.IsCreature(lONpc.ID) && lONpc.HitPoints > 0
                    && lONpc.TileX > 0 && pOData.ObjectClassProperties.TryGetCritter(lONpc.ID, out UWObjectClassProperties.Critter lORow)
                    && !lORow.IsFlier && !lORow.IsSwimmer && lORow.Attacks != null)
                {
                    lOWalkers.Add(lONpc);
                    lORows.Add(lORow);
                }

                if (liDoorIndex == 0 && lOObject != null && lOObject.ID >= 0x140 && lOObject.ID <= 0x145 && lOObject.TileX > 0)
                    liDoorIndex = liIndex;
            }

            if (lOWalkers.Count < 2 || liDoorIndex == 0)
            {
                fFail("creature actor", "level 1 has no two walking creatures and a closed door");

                return;
            }

            fCheckActorSetup(pOData, lOLevel, lOWalkers[0], lORows[0]);
            fCheckActorQueries(pOData, lOLevel, lOWalkers, lORows, liDoorIndex);
            fCheckActorDoors(pOData, lOLevel, lOWalkers[0], lORows[0], liDoorIndex);
            fCheckActorBlows(pOData, lOLevel, lOWalkers, lORows);
            fCheckActorReactions(pOData, lOLevel, lOWalkers[0], lORows[0]);
            fCheckActorEvents(pOData, lOLevel, lOWalkers[0], lORows[0]);
            fCheckLevelActors(pOData, lOLevel, lOWalkers, lORows);
        }

        /// <summary>THE CORE'S CREATURE LIST (UWLevelActors, cleanup plan 2 phase D step W2): the order of joining, a creature
        /// coming back joins at the end, no creature twice, the index table keeps the newest and a former's leaving does not
        /// take it out, the player's index and 0 answer nothing.</summary>
        private static void fCheckLevelActors(DataImport pOData, UWLevel pOLevel, List<UWNpc> pOWalkers, List<UWObjectClassProperties.Critter> pORows)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            UWCreatureActor lOOne = fMakeActor(lOWorld, pOWalkers[0], pORows[0]).Actor;
            UWCreatureActor lOOther = fMakeActor(lOWorld, pOWalkers[1], pORows[1]).Actor;
            UWCreatureActor lOOneAgain = fMakeActor(lOWorld, pOWalkers[0], pORows[0]).Actor;
            UWLevelActors lOList = new UWLevelActors();

            string Order()
            {
                List<string> lsAt = new List<string>();

                foreach (UWCreatureActor lOActor in lOList.Active)
                    lsAt.Add(lOActor == lOOne ? "one" : lOActor == lOOther ? "other" : lOActor == lOOneAgain ? "again" : "?");

                return string.Join(",", lsAt);
            }

            lOList.Join(lOOne);
            lOList.Join(lOOther);
            lOList.Join(lOOne);
            Check.Str("level actors: in the order of joining, none twice", Order(), "one,other");
            fExpectBool("level actors: the index answers", lOList.AtIndex(lOOne.Index) == lOOne && lOList.AtIndex(lOOther.Index) == lOOther, true);

            lOList.Leave(lOOne);
            lOList.Join(lOOne);
            Check.Str("level actors: one coming back joins at the end", Order(), "other,one");

            lOList.Join(lOOneAgain);
            fExpectBool("level actors: the newest of an index answers", lOList.AtIndex(lOOne.Index) == lOOneAgain, true);
            lOList.Leave(lOOne);
            fExpectBool("level actors: the former's leaving keeps the newest", lOList.AtIndex(lOOne.Index) == lOOneAgain, true);
            Check.Str("level actors: the former is out of the order", Order(), "other,again");

            lOList.Leave(lOOneAgain);
            fExpectBool("level actors: the last of an index gone, nothing answers", lOList.AtIndex(lOOne.Index) == null, true);
            fExpectBool("level actors: the player's index and 0 answer nothing", lOList.AtIndex(UWLevelActors.PlayerIndex) == null
                && lOList.AtIndex(0) == null, true);
            fExpectInt("level actors: one left", lOList.Count, 1);

            // THE SEARCH OVER THE LIST (phase D step W3): the creature as the search sees it, the area search and the actor
            // of an object.
            UWLevelActors lOWorldList = new UWLevelActors();

            lOWorldList.Join(lOOne);
            lOWorldList.Join(lOOther);

            UWCreatureRef lORef = lOOne.SearchRef;
            UWCritterRecord lORecord = lOOne.Record;

            fExpectBool("level actors: the search's reference is its object, record and index", lORef.Object == pOWalkers[0]
                && lORef.Record == lORecord && lORef.Index == lOOne.Index && !lORef.IsDead, true);
            fExpectBool("level actors: its body tile is the record's", lORef.BodyTile.X == lORecord.TileX && lORef.BodyTile.Y == lORecord.TileY, true);

            List<UWCreatureRef> lOFound = new List<UWCreatureRef>();
            List<UWCreatureActor> lOFoundActors = new List<UWCreatureActor>();
            UWTileArea lOAround = UWTileArea.Around(new UWTilePos(lORecord.TileX, lORecord.TileY), 0, 0, UWCreatureTile.Body);
            bool lbSameTile = lOOther.Record.TileX == lORecord.TileX && lOOther.Record.TileY == lORecord.TileY;

            fExpectInt("level actors: the search finds the one on its tile", lOWorldList.FindCreatures(lOAround, UWCreatureFilter.Any, lOFound),
                lbSameTile ? 2 : 1);
            fExpectBool("level actors: ... first in the list's order", lOFound.Count > 0 && lOFound[0].Record == lORecord, true);
            fExpectInt("level actors: the actors' search finds the same", lOWorldList.FindActors(lOAround, UWCreatureFilter.Any, lOFoundActors),
                lOFound.Count);
            fExpectInt("level actors: the whole level holds both",
                lOWorldList.FindCreatures(UWTileArea.WholeLevel, UWCreatureFilter.Any, lOFound), 2);
            fExpectBool("level actors: the actor of its object", lOWorldList.ActorOf(pOWalkers[0]) == lOOne
                && lOWorldList.ActorOf(pOWalkers[1]) == lOOther, true);
            fExpectBool("level actors: an object that is no creature in the list has none",
                lOWorldList.ActorOf(new UWObject(0x20)) == null && lOWorldList.ActorOf(null) == null, true);
        }

        private static FakeCreatureWorld fActorWorld(DataImport pOData, UWLevel pOLevel)
        {
            FakeWorld lOWorld = new FakeWorld { Data = pOData, Level = pOLevel, LevelIndex = 0 };

            lOWorld.Body.Numbers = new UWPlayerVitals(null);

            return new FakeCreatureWorld(lOWorld);
        }

        /// <summary>The setup: the index in the master list, no stored path, the spawn spot, the
        /// record as the body's store, and a creature saved while dying.</summary>
        private static void fCheckActorSetup(DataImport pOData, UWLevel pOLevel, UWNpc pONpc, UWObjectClassProperties.Critter pORow)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);

            UWCritterRecord lOProbe = new UWCritterRecord(pONpc);

            lOProbe.HasPath = true;

            ActorUnderTest lOOne = fMakeActor(lOWorld, pONpc, pORow);
            UWCritterRecord lORecord = lOOne.Actor.Record;

            fExpectInt("setup: the index is the master list's", lOOne.Actor.Index, pOLevel.Masterlist.IndexOf(pONpc));

            // THE INDEX THE WORLD'S CREATURE MEMBERS GO BY (cleanup plan 2 phase D2 step W13d): the level's answer for the
            // creature's object is the actor's index; no creature is 0; a level made without a file gets a store to
            // give a creature one.
            fExpectInt("index: the level's creature index of the object is the actor's", pOLevel.CreatureIndexOf(pONpc), lOOne.Actor.Index);
            fExpectInt("index: the world's for a level object is the same", UWWorldCreatures.IndexOf(lOWorld.WorldFake, pONpc), lOOne.Actor.Index);
            fExpectBool("index: nothing, a thing in no list, a static slot's thing and the player's slot are no creature",
                pOLevel.CreatureIndexOf(null) == 0 && pOLevel.CreatureIndexOf(new UWNpc(pONpc.ID)) == 0
                && pOLevel.CreatureIndexOf(pOLevel.Masterlist[UWLevArkLayout.MobileCount]) == 0
                && pOLevel.CreatureIndexOf(pOLevel.Masterlist[UWLevelActors.PlayerIndex]) == 0
                && UWWorldCreatures.IndexOf(null, pONpc) == 0, true);

            UWLevel lOMadeUp = new UWLevel(0);
            UWNpc lOPut = new UWNpc(pONpc.ID);
            bool lbMade = lOMadeUp.MakeObjectStore();

            fExpectBool("index: a level made without a file gets its store once, every slot free",
                lbMade && !lOMadeUp.MakeObjectStore() && lOMadeUp.Masterlist.Count == UWLevArkLayout.ObjectCount
                && lOMadeUp.FreeMobileSlots.Count == UWLevArkLayout.MobileCount - UWLevArkLayout.FirstFreeMobileSlot
                && lOMadeUp.FreeStaticSlots.Count == UWLevArkLayout.ObjectCount - UWLevArkLayout.MobileCount
                && lOMadeUp.ActiveMobiles.Count == 0, true);
            fExpectBool("index: a creature put into it takes the top slot and answers to it",
                lOMadeUp.TryPlaceInFreeMobileSlot(lOPut, out int liPut) && liPut == UWLevArkLayout.MobileCount - 1
                && lOMadeUp.CreatureIndexOf(lOPut) == liPut, true);
            fExpectBool("index: a level read from a file keeps its store", pOLevel.MakeObjectStore(), false);
            fExpectBool("setup: no stored path (clear_paths)", lORecord.HasPath, false);
            fExpectBool("setup: it has not moved", lOOne.Actor.HasMoved, false);
            fExpectBool("setup: the body reads the record", lOOne.Health.HasStore && lOOne.Health.CurrentHealth == lORecord.HitPoints, true);
            fExpectBool("setup: a living one is not loaded dying", lOOne.Actor.IsLoadedDying, false);

            int liFineX = lORecord.FineX;

            lORecord.FineX = (liFineX + 1) & 7;
            fExpectBool("setup: an eighth further it has moved", lOOne.Actor.HasMoved, true);
            lORecord.FineX = liFineX;

            UWNpc lODying = new UWNpc(pONpc.ID) { RawNpcBytes = new byte[19] };
            UWCritterRecord lODyingRecord = new UWCritterRecord(lODying);

            lODyingRecord.HitPoints = 0;
            lODyingRecord.Animation = UWCritterBrain.AnimDying;

            UWCreatureActor lOLoaded = new UWCreatureActor(lODying, pORow, true, lOWorld, new FakeCreatureView(), null,
                UWGameSession.Current);

            fExpectBool("setup: saved while dying loads dying (B11)", lOLoaded.IsLoadedDying, true);
            fExpectInt("setup: an object not in the list has index 0", lOLoaded.Index, 0);

            UWCreatureActor lOScratch = new UWCreatureActor(null, pORow, true, lOWorld, new FakeCreatureView(), null,
                UWGameSession.Current);

            fExpectBool("setup: without data a scratch record, index 0",
                lOScratch.Record != null && lOScratch.Index == 0 && lOScratch.Npc.ID == UWObjectClassProperties.CritterFirstId, true);
        }

        /// <summary>The questions the brain asks: the level, the player, another creature, an
        /// object.</summary>
        private static void fCheckActorQueries(DataImport pOData, UWLevel pOLevel, List<UWNpc> pOWalkers,
            List<UWObjectClassProperties.Critter> pORows, int piDoorIndex)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            ActorUnderTest lOOne = fMakeActor(lOWorld, pOWalkers[0], pORows[0]);
            ActorUnderTest lOOther = fMakeActor(lOWorld, pOWalkers[1], pORows[1]);
            ICritterHost lIHost = lOOne.Host;
            UWCritterRecord lORecord = lOOne.Actor.Record;

            UWTile lOTile = pOLevel.GetTile(lORecord.TileX, lORecord.TileY);

            fExpectInt("queries: the floor level of its tile", lIHost.FloorLevelAt(lORecord.TileX, lORecord.TileY), lOTile.FloorHeight >> 4);
            fExpectInt("queries: off the map, 0", lIHost.FloorLevelAt(-1, 70), 0);
            fExpectInt("queries: the dungeon level, 1-based", lIHost.DungeonLevel, 1);
            fExpectBool("queries: no orb rule on level 1", lIHost.TybalOrbStands, false);

            pOData.CommonObjectProperties.TryGet(pOWalkers[0].ID, out UWCommonObjectProperties.Entry lOOwn);
            fExpectInt("queries: its own height is COMOBJ's (the brain's, step 4.13)", lOOne.Actor.Brain.OwnObjectHeight, lOOwn.Height);

            lOWorld.Player = new CritterTarget { Exists = true, Index = 1, IsPlayer = true, X = 99, Y = 77 };
            CritterTarget lOPlayer = lIHost.GetObject(UWCritterBrain.PlayerIndex);

            fExpectBool("queries: the player is the world's snapshot", lOPlayer.Exists && lOPlayer.X == 99 && lOPlayer.Y == 77, true);

            lOWorld.PlayerThere = false;
            fExpectBool("queries: no player, none", lIHost.GetObject(UWCritterBrain.PlayerIndex).Exists, false);

            CritterTarget lOCreature = lIHost.GetObject(lOOther.Actor.Index);
            UWCritterRecord lOOtherRecord = lOOther.Actor.Record;

            pOData.CommonObjectProperties.TryGet(pOWalkers[1].ID, out UWCommonObjectProperties.Entry lOOtherSize);
            fExpectBool("queries: another creature from its actor's record",
                lOCreature.Exists && lOCreature.IsCreature && lOCreature.X == lOOtherRecord.X && lOCreature.Y == lOOtherRecord.Y
                && lOCreature.HitPoints == lOOtherRecord.HitPoints && lOCreature.ObjectHeight == lOOtherSize.Height
                && lOCreature.Kind == pORows[1].GeneralType, true);

            ((ICritterHost)lOOther.Actor).OnDeathStarted(false);
            fExpectInt("queries: a dead one has 0 hit points", lIHost.GetObject(lOOther.Actor.Index).HitPoints, 0);

            UWObject lODoor = pOLevel.Masterlist[piDoorIndex];
            CritterTarget lODoorTarget = lIHost.GetObject(piDoorIndex);

            fExpectBool("queries: an object from its data",
                lODoorTarget.Exists && !lODoorTarget.IsCreature && lODoorTarget.ItemId == (lODoor.ID & 0x1FF)
                && lODoorTarget.X == (lODoor.TileX << 3) + (lODoor.XPos & 7) && lODoorTarget.HitPoints == 0, true);
            fExpectBool("queries: index 0 and past the list are nothing",
                !lIHost.GetObject(0).Exists && !lIHost.GetObject(pOLevel.Masterlist.Count).Exists, true);

            fExpectBool("queries: no motion core, an empty step and no picture moved",
                !lIHost.RunMotion().Collided && !lOOne.View.Log.Exists(psLine => psLine.StartsWith("place")), true);
            fExpectBool("queries: no route, no straight line and no path",
                !lIHost.IsStraightLineClear(lORecord.TileX + 1, lORecord.TileY)
                && !lIHost.TryFindPath(lORecord.X, lORecord.Y, 0, lORecord.TileX + 1, lORecord.TileY, 0, 0, new List<UWTilePos>(),
                    new List<bool>()), true);
        }

        /// <summary>The doors through the world's doors (UWDoorRules.Use with the creature as the
        /// user, the lockpick only unlocking, the bash charged to the creature).</summary>
        private static void fCheckActorDoors(DataImport pOData, UWLevel pOLevel, UWNpc pONpc, UWObjectClassProperties.Critter pORow,
            int piDoorIndex)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            ActorUnderTest lOOne = fMakeActor(lOWorld, pONpc, pORow);
            ICritterHost lIHost = lOOne.Host;
            UWObject lODoorData = pOLevel.Masterlist[piDoorIndex];
            FakeDoor lODoor = new FakeDoor(lOWorld.WorldFake.Log, lODoorData, true);
            int liOwner = lODoorData.Owner;

            fExpectBool("doors: a door the world does not know stays shut", lIHost.UseDoor(piDoorIndex), false);

            lOWorld.WorldFake.DoorList.Add(lODoor);
            lODoorData.Owner = (ushort)(liOwner & ~1);
            lODoor.LockState.Lock();

            fExpectBool("doors: a locked door refuses", lIHost.UseDoor(piDoorIndex) || !lODoor.Closed, false);

            lODoor.LockState.Unlock();
            lODoorData.Owner = (ushort)(liOwner | 1);
            fExpectBool("doors: a spiked door refuses a creature (UseRect)", lIHost.UseDoor(piDoorIndex) || !lODoor.Closed, false);

            lODoorData.Owner = (ushort)(liOwner & ~1);
            fExpectBool("doors: an unlocked door opens", lIHost.UseDoor(piDoorIndex) && !lODoor.Closed
                && lOWorld.WorldFake.Log.Contains("door " + lODoorData.TileX + "/" + lODoorData.TileY + " moved by Creature"), true);
            fExpectBool("doors: an open door is open", lIHost.UseDoor(piDoorIndex), true);

            lODoor.Closed = true;
            lODoor.LockState.Lock();
            UWRandom.UseSeed(7);
            lIHost.PickDoor(piDoorIndex, 0);
            fExpectBool("doors: a lockpick only unlocks - the door stays shut", lODoor.Closed, true);

            lIHost.BashDoor(piDoorIndex, 5);
            fExpectBool("doors: the bash is shown with the damage times four",
                lOWorld.Log.Contains("door bashed 20"), true);
            fExpectBool("doors: ... and lands on the door charged to the creature",
                lOWorld.WorldFake.Blows.Exists(psBlow => psBlow.StartsWith("object " + lODoorData.ID + " takes")), true);

            lODoorData.Owner = (ushort)liOwner;
        }

        /// <summary>The blow by what it met, and the creature's blow drawing what
        /// UWAttackResolution.CreatureBlow draws (the 4.9b order), seed by seed.</summary>
        private static void fCheckActorBlows(DataImport pOData, UWLevel pOLevel, List<UWNpc> pOWalkers,
            List<UWObjectClassProperties.Critter> pORows)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            ActorUnderTest lOOne = fMakeActor(lOWorld, pOWalkers[0], pORows[0]);
            ActorUnderTest lOOther = fMakeActor(lOWorld, pOWalkers[1], pORows[1]);
            ICritterHost lIHost = lOOne.Host;

            lOOne.Actor.Record.IsAlly = false;
            lOOther.Actor.Record.IsAlly = false;

            lOWorld.Contact = UWMeleeContact.Nothing;
            lIHost.OnBlow(1, 0, 128, 0, 0);
            fExpectBool("blow: nothing in reach is a miss at the attacker",
                lOOne.View.HasEvent("blow 0: nothing in reach") && lOOne.View.Log.Contains("miss")
                && lOWorld.WorldFake.Blows.Count == 0, true);

            lOOne.View.Log.Clear();
            lOWorld.Contact = UWMeleeContact.OfWorld("a wall", null);
            lIHost.OnBlow(1, 1, 128, 0, 0);
            fExpectBool("blow: the world gets the impact, then the miss",
                lOWorld.Log.IndexOf("world blow") >= 0 && lOOne.View.Log.Contains("miss") && lOWorld.WorldFake.Blows.Count == 0, true);
            fExpectInt("blow: the attack index follows the blow", lOOne.Actor.AttackIndex, 1);

            UWObject lOBarrel = new UWObject(0x15F);

            lOWorld.Contact = UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(lOBarrel), true, "barrel", null);
            UWRandom.UseSeed(11);
            lIHost.OnBlow(1, 0, 128, 0, 2);
            UWRandom.UseSeed(11);
            UWAttackOutcome lOObjectOutcome = UWAttackResolution.Resolve(
                UWAttackerStats.Creature(pORows[0], true, 0, lOOne.Actor.Record.IsStrong, lOOne.Actor.Index, 128, 2),
                UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart);
            fExpectBool("blow: an object takes the rolled damage without a check",
                lOWorld.Log.Contains("object blow " + lOObjectOutcome.HitVolume)
                && lOWorld.WorldFake.Blows.Contains("object " + lOBarrel.ID + " takes " + lOObjectOutcome.Blow.Amount + " type "
                    + lOObjectOutcome.Blow.DamageType), true);

            lOWorld.WorldFake.Blows.Clear();
            lOWorld.Contact = UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(lOBarrel), false, "broken barrel", null);
            lIHost.OnBlow(1, 0, 128, 0, 0);
            fExpectInt("blow: an object that takes no blows takes none", lOWorld.WorldFake.Blows.Count, 0);

            // The player: the status pass, the pictures, the request.
            lOWorld.Player = new CritterTarget { Exists = true, Index = 1, IsPlayer = true, ZPos = lOOne.Actor.Record.ZPos };
            lOWorld.Contact = UWMeleeContact.Player();
            lOWorld.Log.Clear();
            UWRandom.UseSeed(3);
            lIHost.OnBlow(1, 0, 128, 0, 0);
            fExpectBool("blow: the player's status first, then the pictures and one request",
                lOWorld.Log.Count == 2 && lOWorld.Log[0] == "player status"
                && (lOWorld.Log[1] == "player struck" || lOWorld.Log[1] == "player blocked")
                && lOWorld.WorldFake.PlayerRequests.Count == 1, true);

            // Another creature of the other side (an ally strikes a hostile one - two of one side spare
            // each other, do_attack), seed by seed against UWAttackResolution.CreatureBlow.
            lOOne.Actor.Record.IsAlly = true;
            lOOther.Actor.Record.IsAlly = false;
            lOOne.Actor.GetOwnSize(out int liOwnRadius, out int liOwnHeight);
            lOOther.Actor.GetOwnSize(out int liOtherRadius, out int liOtherHeight);
            lOWorld.Contact = UWMeleeContact.OfCreature(lOOther.Actor);

            int liSame = 0;
            int liHits = 0;
            int liMisses = 0;
            int liSeeds = 200;

            for (int liSeed = 1; liSeed <= liSeeds; liSeed++)
            {
                lOWorld.WorldFake.Blows.Clear();
                lOOther.View.Log.Clear();

                UWRandom.UseSeed(liSeed);
                lIHost.OnBlow(lOOther.Actor.Index, liSeed % 3, 160, 0, liSeed % 5);
                int liAfter = UWRandom.Next(1000);

                UWRandom.UseSeed(liSeed);
                UWAttackOutcome lOExpected = UWAttackResolution.CreatureBlow(pORows[0], true, liSeed % 3, lOOne.Actor.Record.IsStrong,
                    lOOne.Actor.Index, 160, liSeed % 5, lOOne.Actor.Record.ZPos, liOwnHeight, 0, lOOther.Actor,
                    lOOther.Actor.Record.ZPos, lOOther.Actor.Record.ZPos + liOtherHeight, out UWAttackerStats lOStats);
                int liExpectedAfter = UWRandom.Next(1000);

                string lsLine = "Creature " + lOOther.Actor.Index + " takes " + lOExpected.Blow.Amount + " type "
                    + lOExpected.Blow.DamageType + " by " + lOOne.Actor.Index;
                bool lbEffect = lOOther.View.Log.Exists(psLine => psLine.StartsWith("hit effect"));

                if (lOExpected.Hit)
                    liHits++;
                else
                    liMisses++;

                if (lOWorld.WorldFake.Blows.Count == 1 && lOWorld.WorldFake.Blows[0] == lsLine && liAfter == liExpectedAfter
                    && lOOther.View.Log[0] == (lOExpected.Hit ? "struck" : "blocked") && lbEffect == lOExpected.LeavesTrace)
                    liSame++;
            }

            fExpectInt("blow on a creature: the draws, the blow and its pictures of CreatureBlow, " + liSeeds + " seeds",
                liSame, liSeeds);
            fExpectBool("blow on a creature: the seeds give hits and misses", liHits > 0 && liMisses > 0, true);

            // The same side: refused before any draw - two allies, and two that are no allies.
            lOOther.Actor.Record.IsAlly = true;
            lOWorld.WorldFake.Blows.Clear();
            CountingRandomSource lOCounter = new CountingRandomSource();

            UWRandom.Use(lOCounter);
            lIHost.OnBlow(lOOther.Actor.Index, 0, 160, 0, 0);
            UWRandom.Use(null);
            fExpectBool("blow on a creature: two allies spare each other without a draw",
                lOCounter.Draws == 0 && lOWorld.WorldFake.Blows.Count == 0 && lOOne.View.HasEvent("blow 0 refused"), true);

            lOOne.Actor.Record.IsAlly = false;
            lOOther.Actor.Record.IsAlly = false;
            UWRandom.Use(lOCounter);
            lIHost.OnBlow(lOOther.Actor.Index, 0, 160, 0, 0);
            UWRandom.Use(null);
            fExpectBool("blow on a creature: two hostile creatures spare each other without a draw",
                lOCounter.Draws == 0 && lOWorld.WorldFake.Blows.Count == 0, true);

            // A DYING one is struck as the original strikes it (do_attack has no dying test; since
            // cleanup step 4.12b, 2026-10-19 - it took nothing until then): the draws, the sound and
            // the damage call, no second death. A removed one takes nothing.
            lOOne.Actor.Record.IsAlly = true;
            ((ICritterHost)lOOther.Actor).OnDeathStarted(false);
            lOOther.View.Log.Clear();
            UWRandom.Use(lOCounter);
            lIHost.OnBlow(lOOther.Actor.Index, 0, 160, 0, 0);
            UWRandom.Use(null);
            fExpectBool("blow on a creature: a dying one is struck, no second death",
                lOCounter.Draws > 0 && lOWorld.WorldFake.Blows.Count == 1
                && (lOOther.View.Log.Contains("struck") || lOOther.View.Log.Contains("blocked"))
                && lOOther.Actor.DeathState == UWCreatureDeathState.Dying
                && lOOther.View.Events.FindAll(psEvent => psEvent.StartsWith("dying")).Count == 1, true);

            ((ICritterHost)lOOther.Actor).OnDeathFinished();
            lOWorld.WorldFake.Blows.Clear();
            lOCounter = new CountingRandomSource();
            UWRandom.Use(lOCounter);
            lIHost.OnBlow(lOOther.Actor.Index, 0, 160, 0, 0);
            UWRandom.Use(null);
            fExpectBool("blow on a creature: a removed one takes nothing", lOCounter.Draws == 0 && lOWorld.WorldFake.Blows.Count == 0, true);
        }

        /// <summary>The damage it takes and the spells on it.</summary>
        private static void fCheckActorReactions(DataImport pOData, UWLevel pOLevel, UWNpc pONpc, UWObjectClassProperties.Critter pORow)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            ActorUnderTest lOOne = fMakeActor(lOWorld, pONpc, pORow);
            UWCritterRecord lORecord = lOOne.Actor.Record;

            lORecord.HitPoints = 20;
            lORecord.Attitude = 2;
            lOOne.Actor.TakeBlow(5, UWCritterBrain.PlayerIndex);
            fExpectBool("intake: DamageNPC takes it off the record and keeps the attacker",
                lORecord.HitPoints == 15 && lORecord.Attacker == UWCritterBrain.PlayerIndex, true);

            int liTally = lORecord.DamageTaken;

            // The whole damage into the tally, the byte wrapping (damage_critter's SET_DAMAGE,
            // 2026-10-19, the user's decision "as the original"; at most the hit points until then).
            lOOne.Actor.TakeBlow(500, 7);
            fExpectBool("intake: the whole damage into the tally (a byte), then the death",
                lORecord.HitPoints == 0 && lORecord.DamageTaken == ((liTally + 500) & 0xFF) && lOOne.View.Log.Contains("destroyed")
                && lOOne.Actor.IsDead, true);
            fExpectBool("intake: a dead one is not angered", lOOne.Actor.Anger() == -1, true);

            // A fresh actor over the record the death above left (0 hit points, sequence 0x0C) would be
            // one saved while dying, and starts Dying since the death machine (cleanup step 4.12,
            // 2026-10-19): the record is set living first.
            UWCritterRecord lOLiving = new UWCritterRecord(pONpc);

            lOLiving.HitPoints = 20;
            lOLiving.Animation = 0;

            ActorUnderTest lOFresh = fMakeActor(lOWorld, pONpc, pORow);

            lORecord = lOFresh.Actor.Record;
            lORecord.HitPoints = 20;
            lORecord.Attitude = 2;
            lORecord.Animation = 0;

            fExpectInt("anger: one step of goodwill less", lOFresh.Actor.Anger(), 1);
            fExpectBool("confusion: goal 2, attitude 1, the player as target",
                lOFresh.Actor.Confuse() == UWTargetSpellRules.Result.Shown && lORecord.Goal == 2 && lORecord.Attitude == 1
                && lORecord.GTarg == UWCritterBrain.PlayerIndex, true);
            fExpectBool("paralyse: goal 7",
                lOFresh.Actor.Paralyse() == UWTargetSpellRules.Result.Shown && lORecord.Goal == 7, true);

            // K9 (cleanup plan 2, 2026-11-28): through change_critter_goal - a guard's goal 4 is kept as the old goal and the
            // target becomes the player (uw1 combat/SPELLS.C:366-374, critter/AI.C:1397).
            lORecord.BackupGoal = 0;
            lORecord.Goal = 4;
            lORecord.GTarg = 5;
            fExpectBool("paralyse on a guard: goal 7 for the player, the guarding kept as the old goal",
                lOFresh.Actor.Paralyse() == UWTargetSpellRules.Result.Shown && lORecord.Goal == 7
                && lORecord.GTarg == UWCritterBrain.PlayerIndex && lORecord.BackupGoal == 4, true);
            lORecord.BackupGoal = 0;

            lORecord.IsAlly = false;
            lORecord.GTarg = 1;
            fExpectBool("ally: wandering, bound to nobody, the ally bit, attitude 3",
                lOFresh.Actor.Befriend() == UWTargetSpellRules.Result.Shown && lORecord.Goal == 2 && lORecord.GTarg == 0
                && lORecord.IsAlly && lORecord.Attitude == 3, true);

            fExpectBool("fear: goal 6 against the player", lOFresh.Actor.Flee() == UWTargetSpellRules.Result.Shown
                && lORecord.Goal == 6 && lORecord.GTarg == UWCritterBrain.PlayerIndex, true);
            lOWorld.PlayerThere = false;
            fExpectBool("fear: no player, missed", lOFresh.Actor.Flee() == UWTargetSpellRules.Result.Missed, true);

            ActorUnderTest lOResisting = fMakeActor(lOWorld, pONpc, pORow, 3);

            fExpectBool("resistance 3: every spell spent, nothing written",
                lOResisting.Actor.Confuse() == UWTargetSpellRules.Result.Spent
                && lOResisting.Actor.Paralyse() == UWTargetSpellRules.Result.Spent && lORecord.Goal == 6, true);

            int liFull = System.Math.Max(2, (int)pORow.Vitality);

            lORecord.HitPoints = liFull;
            lOFresh.Actor.WeakenByBrokenOrb();
            fExpectBool("orb: the hit points halved plus one, no healing at the exit",
                lORecord.HitPoints == UWTybalOrbRules.WeakenedHitPoints(liFull) && lORecord.NoLevelExitHealing, true);
            lORecord.NoLevelExitHealing = false;
        }

        /// <summary>The events out of the brain that the actor turns into world and view calls.</summary>
        private static void fCheckActorEvents(DataImport pOData, UWLevel pOLevel, UWNpc pONpc, UWObjectClassProperties.Critter pORow)
        {
            FakeCreatureWorld lOWorld = fActorWorld(pOData, pOLevel);
            ActorUnderTest lOOne = fMakeActor(lOWorld, pONpc, pORow);
            ICritterHost lIHost = lOOne.Host;
            UWCritterRecord lORecord = lOOne.Actor.Record;

            // The music: theme 6 at a swing only while no combat theme plays; the timer always.
            lOWorld.Theme = UWMusicSelector.FirstCombatTheme;
            lIHost.PlayMusic(UWCritterRules.CombatTheme, true);
            fExpectBool("music: a combat theme playing keeps on, the timer starts anew",
                !lOWorld.WorldFake.Shown.Log.Contains("music " + UWCritterRules.CombatTheme) && lOWorld.Log.Contains("mark combat"), true);

            lOWorld.Theme = 1;
            lIHost.PlayMusic(UWCritterRules.CombatTheme, true);
            fExpectBool("music: else the combat theme", lOWorld.WorldFake.Shown.Log.Contains("music " + UWCritterRules.CombatTheme), true);

            // The teleport: refused on a solid tile, else to the tile's centre on its floor.
            UWTilePos lOSolid = new UWTilePos(-1, -1);

            for (int liAt = 0; liAt < 64 * 64 && lOSolid.X < 0; liAt++)
                if (pOLevel.TileData[liAt].TileType == UWTile.TileTypeEnum.solid)
                    lOSolid = new UWTilePos(liAt % 64, liAt / 64);

            int liTileX = lORecord.TileX;
            int liTileY = lORecord.TileY;

            fExpectBool("teleport: a solid tile refuses", lIHost.Teleport(lOSolid.X, lOSolid.Y), false);
            fExpectBool("teleport: its own tile at the centre and the floor, relinked, the body at once",
                lIHost.Teleport(liTileX, liTileY) && lORecord.FineX == 4 && lORecord.FineY == 4
                && lORecord.ZPos == (pOLevel.GetTile(liTileX, liTileY).FloorHeight >> 4) << 3
                && lOWorld.Log.Contains("relink " + liTileX + "/" + liTileY) && lOOne.View.Log.Contains("body now"), true);

            // The sleep ambush's landing (2026-12-03): can_place with its kind, ITS OWN INDEX, its kind's flier bit and the
            // range; then the record at exactly the spot and height handed - whatever ground the tile has (a bridge's
            // square has its floor far below). Until then: the tile's floor, and no land creature onto a water tile.
            int liOldZ = lORecord.ZPos;
            UWTilePos lOOwn = new UWTilePos(liTileX, liTileY);

            lOWorld.WorldFake.Log.Clear();
            lOWorld.WorldFake.CreaturesFit = false;
            fExpectBool("ambush landing: no room, nothing moves",
                !lOOne.Actor.PlaceAtSpot(lOOwn, 6, 1, 96, UWSleepRules.AmbushPlaceRange) && lORecord.FineX == 4 && lORecord.FineY == 4
                && lORecord.ZPos == liOldZ, true);
            lOWorld.WorldFake.CreaturesFit = true;
            fExpectBool("ambush landing: where it fits, the record at the spot and the height handed",
                lOOne.Actor.PlaceAtSpot(lOOwn, 6, 1, 96, UWSleepRules.AmbushPlaceRange) && lORecord.FineX == 6 && lORecord.FineY == 1
                && lORecord.ZPos == 96 && lORecord.TileX == liTileX && lORecord.TileY == liTileY, true);
            Check.Str("ambush landing: can_place asked with its kind, its own index, the point, the height and the range",
                lOWorld.WorldFake.Log.Count > 0 ? lOWorld.WorldFake.Log[lOWorld.WorldFake.Log.Count - 1] : "",
                "fits " + pONpc.ID + " #" + lOOne.Actor.Index + " at " + ((liTileX << 3) + 6) + "/" + ((liTileY << 3) + 1) + " z 96"
                + (lOOne.Actor.IsFlying ? " flier" : "") + " range 8");
            lORecord.FineX = 4;
            lORecord.FineY = 4;
            lORecord.ZPos = liOldZ;

            // The talk: only when a conversation can start.
            lOWorld.Talks = false;
            lIHost.OnTalk();
            fExpectBool("talk: none while a conversation is open", lOWorld.Log.Contains("talk"), false);
            lOWorld.Talks = true;
            lIHost.OnTalk();
            fExpectBool("talk: else the creature's conversation", lOWorld.Log.Contains("talk"), true);

            // The missile: the ammunition of the table at the target, counted when made.
            lOWorld.Player = new CritterTarget { Exists = true, Index = 1, IsPlayer = true };
            lORecord.GTarg = UWCritterBrain.PlayerIndex;
            lIHost.OnMissileLaunched(0, 0);
            fExpectBool("missile: the arrow with its ranged damage, type missile",
                lOWorld.Log.Contains(string.Format("launch {0:X} base {1} type {2}", UWObjectMechanics.FirstAmmunitionObjectId,
                    pOData.ObjectProperties.GetRangedDamage(UWObjectMechanics.FirstAmmunitionObjectId), UWDamageTypes.Missile))
                && lOOne.Actor.ShotsFired == 1, true);

            lOWorld.LaunchRoom = false;
            lIHost.OnMissileLaunched(0, 0);
            fExpectInt("missile: no room at the start, none made", lOOne.Actor.ShotsFired, 1);

            lOWorld.PlayerThere = false;
            lOWorld.LaunchRoom = true;
            int liLaunches = lOWorld.Log.FindAll(psLine => psLine.StartsWith("launch")).Count;

            lIHost.OnMissileLaunched(0, 0);
            fExpectInt("missile: no target, no missile", lOWorld.Log.FindAll(psLine => psLine.StartsWith("launch")).Count, liLaunches);

            // The drowning and the death's events, in the order the remains rely on.
            lIHost.OnDrowned();
            fExpectBool("drowning: the view's splash", lOOne.View.Log.Contains("drowning"), true);

            // Committed once since the death machine (cleanup step 4.12, 2026-10-19): the end commits
            // only a death that never started (a drowning); until then it marked the body again.
            lOOne.View.Log.Clear();
            lIHost.OnDeathStarted(false);
            lIHost.OnDeathFinished();
            // The record's picture right after the commit since cleanup step 4.12b (2026-10-19): the
            // first death picture at once, as the original's renderer draws the record.
            fExpectBool("death: destroyed when it starts, its picture at once, complete at frame 3",
                string.Join(",", lOOne.View.Log) == "destroyed,motion " + lOOne.Actor.Record.Animation + "/"
                + lOOne.Actor.Record.Frame + ",complete death", true);
            fExpectBool("death: no veto without a whoami", lIHost.VetoDeath(), false);
        }
    }
}
