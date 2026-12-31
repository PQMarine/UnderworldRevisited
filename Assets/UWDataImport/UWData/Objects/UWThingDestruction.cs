#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// A THING WORN TO NOTHING (damage_object's checkTrap and remove_object, uw1 and uw2 combat/DAMAGE.C), the one way for a
    /// thing with a body - a barrel, a chest, a bench a blow broke (UWBodies) - and for a loose thing a blast wore out
    /// (UWTileBlastRules). A door is not handled here: its actor bursts it open and it stays a door (UWDoorActor.BurstOpen).
    ///
    /// FIRST ITS USE TRIGGERS FIRE, while the chain is whole (checkTrap with mode 4). Then by its kind:
    /// - A CHEST OR A BARREL loses ONE lock (remove_lock(obj, 0), the lock freed, not spilled) and is used by no one
    ///   (UseCont(0, obj, 0)): a second lock still locked says "The ... is locked." and keeps the contents, else they spill
    ///   without a line. The second game's chest with word 0 bit 13 only breaks (UWSpillRules.DestroyedChestOnlyBreaks).
    /// - A BAG the culling test spares is left as it is, worn to 0 with its contents (Obj_Elem_Fate(10)); otherwise it is
    ///   dumped without a lock test and without a line (DumpTheBag(obj, 0)).
    /// - THE SECOND GAME'S DJINN BOTTLE has its own branch (UWDjinnRulesUw2.Break): absorbed at the sigil it is gone,
    ///   otherwise it becomes plain debris.
    /// - EVERYTHING ELSE, the nightstand too, though it holds things: its chain is freed and the contents are gone with it.
    ///   Under fire it smokes one time in four, and a pile of debris is gone (UWObjectDamageRules.DecideRemains).
    /// What is not gone becomes a pile of debris in its place in the tile's list, on its own spot. The original turns the thing
    /// itself into the pile (SET_ITEM); ours takes the thing out and puts a fresh pile there.
    /// </summary>
    public sealed class UWThingDestruction
    {
        private readonly UWGameSession _session;

        /// <summary>The destruction of things in one game session (UWGameSession.ThingDestruction).</summary>
        public UWThingDestruction(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>A thing's body broke under a blow of damageType (UWBody.Destroyed), on its own tile of the session's
        /// level.</summary>
        public void BodyBroken(UWObject obj, int damageType)
        {
            IUWWorld? world = _session.World.LevelWorld;

            if (world != null)
                Destroy(world, new UWTilePos(obj.TileX, obj.TileY), obj, damageType);
        }

        /// <summary>The thing on the tile is worn to nothing (see the class comment).</summary>
        public void Destroy(IUWWorld world, UWTilePos tile, UWObject obj, int damageType)
        {
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            if (hosts != null)
                _session.Game.Traps.FireTriggersOfDestroyed(_session, obj, tile.X, tile.Y, hosts);

            UWObjectDamageRules.Remains remains = UWObjectDamageRules.Remains.Debris;

            if (UWObjectDamageRules.IsUsedWhenDestroyed(obj.ID))
                SmashContainer(obj);
            else if (UWObjectDamageRules.SpillsWhenDestroyed(obj.ID))
            {
                if (_session.ObjectDamageRules.DestroyedBagIsSpared(obj, CommonOf(world.Data), world.Level?.Masterlist))
                    return;

                _session.ContainerUse.Dump(obj, false, Say, _session.World.BuiltPlacement);
            }
            else
            {
                UWDjinnRulesUw2.BottleOutcome bottle = BreakBottle(world, obj.ID, tile);

                remains = bottle == UWDjinnRulesUw2.BottleOutcome.Absorbed ? UWObjectDamageRules.Remains.Gone
                    : bottle != UWDjinnRulesUw2.BottleOutcome.NotTheBottle ? UWObjectDamageRules.Remains.Debris
                    : _session.ObjectDamageRules.DecideRemains(obj.ID, damageType);
            }

            // THE SMOKE STANDS WHERE THE THING LAY (SpawnClass7Object copies its sub-position and zpos).
            if (remains == UWObjectDamageRules.Remains.DebrisWithSmoke)
            {
                float seconds = _session.ObjectDamageRules.RollSmokeSeconds();

                _session.Ports.World?.ShowSmoke(obj, tile, seconds);
            }

            if (remains == UWObjectDamageRules.Remains.Gone)
                Remove(world.Objects, obj);
            else
                ReplaceWithDebris(world, tile, obj);
        }

        /// <summary>A thing of the session's level becomes its debris where it lies, nothing else (a failed enchantment);
        /// nothing when the level does not hold it any more.</summary>
        public void LeaveDebris(UWObject obj)
        {
            UWWorldPlacement? placement = _session.World.BuiltPlacement;
            IUWWorld? world = _session.World.LevelWorld;

            if (world != null && placement != null && placement.Edit.ListIndexOf(obj) >= 0)
                ReplaceWithDebris(world, new UWTilePos(obj.TileX, obj.TileY), obj);
        }

        private UWCommonObjectProperties? CommonOf(DataImport? data)
        {
            return data != null ? data.GameData.CommonObjectProperties : null;
        }

        private void Say(string line)
        {
            _session.Presentation.AddMessage(line);
        }

        private void SmashContainer(UWObject container)
        {
            if (_session.SpillRules.DestroyedChestOnlyBreaks(container.DoorDirection))
                return;

            _session.SpillRules.TakeFirstLock(container.Contents);
            _session.ContainerUse.Use(container, false, Say, _session.World.BuiltPlacement);
        }

        /// <summary>
        /// remove_object's bottle branch (UWDjinnRulesUw2.Break) for a thing destroyed on a square of the world's level, by a
        /// blast as by its own impact in flight (UWMissileWorld.BecomeDebrisInFlight). Before step 5 the daemon rends the
        /// player; from 5 the view flashes, and at the Sigil of Binding the daemon is absorbed. Absorbed: the bottle is gone;
        /// Rends and Wasted: the caller makes plain debris (no fire branch, no smoke); NotTheBottle: anything else.
        /// </summary>
        public UWDjinnRulesUw2.BottleOutcome BreakBottle(IUWWorld world, int itemId, UWTilePos tile)
        {
            if (itemId != UWDjinnRulesUw2.BottleId || world.Data == null)
                return UWDjinnRulesUw2.BottleOutcome.NotTheBottle;

            return _session.DjinnRulesUw2.Break(itemId, _session.PlayerState.Record.FileUw2, world.LevelIndex + 1, tile.X, tile.Y,
                world.Blows, world.Presentation);
        }

        private void Remove(IUWWorldObjects objects, UWObject obj)
        {
            if (!objects.Remove(obj))
                _session.Ports.World?.DropPicture(obj);
        }

        /// <summary>The pile in the thing's place of its tile's list, on the thing's own spot: debris of the game's kind and
        /// quality, carrying what the thing carried (UWObjectDamageRules.CarryIntoPile).</summary>
        private void ReplaceWithDebris(IUWWorld world, UWTilePos tile, UWObject obj)
        {
            UWCommonObjectProperties? common = CommonOf(world.Data);
            UWWorldPlacement? placement = _session.World.BuiltPlacement;
            int listIndex = placement != null ? placement.Edit.ListIndexOf(obj) : -1;
            bool ownTile = obj.TileX == tile.X && obj.TileY == tile.Y;
            int xPos = ownTile ? obj.XPos : UWTileQueries.WorldToSubTile(UWUnits.TileCentreToWorldAxis(tile.X), tile.X);
            int yPos = ownTile ? obj.YPos : UWTileQueries.WorldToSubTile(UWUnits.TileCentreToWorldAxis(tile.Y), tile.Y);

            Remove(world.Objects, obj);

            if (placement == null)
                return;

            IUWCombatVariant combat = _session.Game.Combat;
            UWCombatFacts combatFacts = _session.Game.Facts.Combat;
            UWObject? debrisPile = placement.PrepareNew(combat.DebrisOf(world.Session, obj.ID, UWDamageTypes.Physical, world.Data), tile.X, tile.Y, 0,
                combatFacts.DebrisQuality, pile => _session.ObjectDamageRules.CarryIntoPile(obj, pile, common));

            if (debrisPile != null)
                placement.PlaceAtFloor(debrisPile, tile.X, tile.Y, xPos, yPos, placement.FloorZPosAtPoint(tile.X, tile.Y,
                    UWUnits.SubTileToWorldAxis(tile.X, xPos), UWUnits.SubTileToWorldAxis(tile.Y, yPos)), UWWorldEdit.Arrival.InPlace,
                    inPlaceAt: listIndex);
        }
    }
}
