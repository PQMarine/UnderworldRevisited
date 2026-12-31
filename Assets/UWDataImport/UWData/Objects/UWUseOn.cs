#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND HALVES OF A THING USED ON ANOTHER, BOTH GAMES: ObjectActor(target, 1, other) of UseThing (uw1 and uw2
    /// obj/USEITEMS.C) - the key, the lockpick,
    /// the pole, the anvil, the oil flask, the rock hammer, the bones, the spike, the orb rock, the Key of Infinity and the
    /// key gems on what the click named, in the world (carried false, the reach measured by UWSessionUse) or carried.
    /// The wait is UWSessionUse's (Waiting, ApplyOnWorld, ApplyOnCarried), the variant hands over (IUWUseVariant.ActOn).
    /// Door locks come from the session's doors (IUWWorld.Doors), a thing's lock from its chain; the lines and the
    /// shake go through the session's presentation, a sound at a thing and the anvil's picture through the port (IUWUsePort).
    /// </summary>
    public sealed class UWUseOn
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.UseOn).</summary>
        public UWUseOn(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- The first game

        /// <summary>
        /// The first game's second halves over UWItemTargetRules.OnTarget: every tool answers its own targets with its own
        /// lines; a combination none answers gets "The ... cannot
        /// be used on that." in the world and nothing carried.
        /// </summary>
        public void ActOnUw1(IUWUsePort port, UWObject obj, UWObject target, bool carried)
        {
            if (port == null)
                return;

            IUWWorld? world = _session.World.LevelWorld;
            UWLevelDoor? door = !carried && world != null ? world.Doors.Find(target) : null;
            bool isDoor = door != null || (!carried && UWObjectIds.IsDoor(target.ID));
            UWItemTargetRules.TargetSort sort = carried ? UWItemTargetRules.TargetSort.Carried
                : UWItemTargetRules.SortOf(target.ID, isDoor);
            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            switch (UWItemTargetRules.OnTarget(obj, sort))
            {
                case UWItemTargetRules.Action.Ignore:
                    break;

                // UsePoleOn: the status pass (FixPlayerEquips), then a switch (class 0x17) used as the player's use from afar
                // (UseObj(player, switch, 0): the world use with its tail, D171 (a)) after 0x9D; anything else 0x9E.
                case UWItemTargetRules.Action.FireSwitch:
                case UWItemTargetRules.Action.PoleOnCarried:
                    Pole(target, carried, UWObject.ObjectCategoryEnum.Switches,
                        UWItemTargetRules.PoleTriggersSwitchMessage, UWItemTargetRules.PoleCannotBeUsedMessage);
                    break;

                // UseLockpickOn: the Picklock skill against the lock (UWLockRules.PickLock), the pick never
                // lost, a lock without its keep bit gone afterwards; the sound on success.
                case UWItemTargetRules.Action.PickLock:
                {
                    ResolveLock(target, door, out UWLockState? doorLock, out UWObject? lockObject);
                    UWPlayerVitals? vitals = _session.PlayerState.Vitals;
                    UWLockRules.PickResult result = _session.LockRules.PickLock(doorLock, lockObject != null ? target : null, lockObject,
                        vitals != null ? vitals.Skills.GetSkill(UWSkill.Picklock) : 0);

                    if (result.Unlocked)
                        port.PlaySoundAt(UWSoundEffectId.Lockpick, null);

                    _session.Presentation.AddGeneralMessage(result.MessageIndex);
                    break;
                }

                // UseKeyOn: the lock state alone toggles (the door does not move); an open door or chest "That is already
                // open.", a thing without a lock "There is no lock on that.".
                case UWItemTargetRules.Action.ToggleLock:
                {
                    ResolveLock(target, door, out UWLockState? doorLock, out UWObject? lockObject);
                    bool open = door != null ? !door.IsClosed : UWLockRules.IsOpenForKey(target);
                    int message = _session.LockRules.ToggleWithKey(doorLock, lockObject != null ? target : null, lockObject, open, obj);

                    if (message >= 0)
                        _session.Presentation.AddGeneralMessage(message);

                    break;
                }

                case UWItemTargetRules.Action.KeyOfInfinity:
                    UseKeyOfInfinity(target, obj, inventory);
                    break;

                // Bones at the gravestone are buried, Garamon's at his grave set the endgame in motion (UWEndgameRules).
                case UWItemTargetRules.Action.Bones:
                    _session.EndgameRules.ApplyBones(obj, target, world, inventory);
                    break;

                // SpikeDoor: a closed door takes the spike, anything else "You can only spike closed doors.".
                case UWItemTargetRules.Action.Spike:
                    if (carried)
                        _session.Presentation.AddGeneralMessage(OnlyClosedDoorsMessage);
                    else
                        ApplySpike(target, isDoor, door, obj, inventory);

                    break;

                case UWItemTargetRules.Action.BreakRock:
                    BreakRock(target, UWToolRows.Uw1);
                    break;

                case UWItemTargetRules.Action.OrbRock:
                    if (world != null)
                        world.Session.TybalOrbRules.UseOrbRock(world, target, obj, inventory);

                    break;

                // UseAnvilOn: repair_item on the carried thing (UWAnvilRepair).
                case UWItemTargetRules.Action.Repair:
                    _session.AnvilRepair.Use(target, port);
                    break;

                // UseOilOn: "You cannot use oil on that." for anything it does not take.
                case UWItemTargetRules.Action.Oil:
                    _session.ToolRules.ApplyOil(obj, target, UWToolRows.Uw1, _session.World.Data?.GameData.Textures, inventory,
                        flask => inventory?.TryConsumeOne(flask), _session.Presentation.AddGeneralMessage);
                    break;

                case UWItemTargetRules.Action.NoEffect:
                    _session.Presentation.AddGeneralMessage(UWStringIds.NoEffectMessage);
                    break;

                default:
                    _session.Presentation.AddMessage(_session.Texts.Items.CannotBeUsedOnThat(obj.ID));
                    break;
            }
        }

        // ------------------------------------------------- The spike and the Key of Infinity

        // String block 1, our numbering.
        private const int OnlyClosedDoorsMessage = 129;

        private const int DoorNowSpikedMessage = 130;

        /// <summary>The message a spiked door answers everything with - look as well as use.</summary>
        public const int DoorIsSpikedMessage = 132;

        /// <summary>
        /// The spike on a thing: it wedges a closed door (UWDoorRecord.TakeSpike), and is used up from the inventory by
        /// that. An open door, and anything else in the world or carried, gets "You can only spike closed doors." (the
        /// spike's second half in USEITEMS.C, named in UWItemTargetRules, takes the closed door ids 0x140..0x147 only). door
        /// is the world's door, whose leaf says whether it is closed; a door without one counts as closed.
        /// </summary>
        public void ApplySpike(UWObject target, bool isDoor, UWLevelDoor? door, UWObject spike,
            UWInventoryModel? inventory)
        {
            if (!isDoor || (door != null && !door.IsClosed))
            {
                _session.Presentation.AddGeneralMessage(OnlyClosedDoorsMessage);

                return;
            }

            new UWDoorRecord(target).TakeSpike();
            _session.Presentation.AddGeneralMessage(DoorNowSpikedMessage);

            if (inventory != null)
                inventory.TryConsumeOne(spike);
        }

        /// <summary>
        /// The Key of Infinity (its routine named in UWItemTargetRules, USEITEMS.C): it works only on a wall panel (0x16E) whose
        /// texture is of the terrain type "textured door" (TERRAIN.DAT 0x0B, w64_types) - there the key is used up and the
        /// panel's open triggers fire (checkTrap kind 7); on anything else "It seems to have no effect.", as the original.
        /// </summary>
        public void UseKeyOfInfinity(UWObject target, UWObject key, UWInventoryModel? inventory)
        {
            UWTerrain? terrain = _session.World.Data?.GameData.Terrain;
            bool doorPanel = target != null && target.ID == UWObjectIds.WallPanel && target.Texture != null
                && terrain != null && terrain.IsLoaded
                && terrain.GetWallTerrain(target.Texture.Index) == UWTerrain.TerrainType.TexturedDoor;

            if (target == null || !doorPanel)
            {
                _session.Presentation.AddGeneralMessage(UWStringIds.NoEffectMessage);

                return;
            }

            if (inventory != null)
                inventory.TryConsumeOne(key);

            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            if (hosts != null)
                _session.Game.Traps.SetOff(_session, UWTriggerKind.Open, target, -1, -1, UWTrapRules.Setter.Player, 0, hosts);
        }

        // ------------------------------------------------- The second game

        /// <summary>
        /// The second game's second halves (uw2 obj/USEITEMS.C): UseKeyOn and UseLockpickOn, UseOilOn (carried), the rock
        /// hammer (in the world), UseAnvilOn (carried), UsePoleOn, UseKeyGem and UseBonesOn.
        /// </summary>
        public void ActOnUw2(IUWUsePort port, UWObject obj, UWObject target, bool carried)
        {
            if (port == null)
                return;

            UWInventoryModel? inventory = _session.PlayerState.Inventory;

            if (UWToolRulesUw2.IsKeyOrLockpick(obj))
            {
                if (obj.ID == UWObjectMechanics.LockpickObjectId)
                    PickUw2(port, obj, target, carried, inventory);
                else
                    KeyUw2(port, obj, target, carried);

                return;
            }

            switch (obj.ID)
            {
                // UseOilOn: a carried thing only (both games' rule, UWToolRules.ApplyOil).
                case UWToolRulesUw2.OilFlask:
                    if (carried)
                        _session.ToolRules.ApplyOil(obj, target, UWToolRows.Uw2, _session.World.Data?.GameData.Textures, inventory,
                            used => inventory?.TryConsumeOne(used), _session.Presentation.AddGeneralMessage);

                    break;

                // UseRockHammerOn: a thing in the world only.
                case UWToolRulesUw2.RockHammer:
                    if (!carried)
                        BreakRock(target, UWToolRows.Uw2);

                    break;

                // UseAnvilOn: a carried thing only (repair_item).
                case UWToolRulesUw2.Anvil:
                    if (carried)
                        _session.AnvilRepair.Use(target, port);

                    break;

                case UWToolRulesUw2.Pole:
                    Pole(target, carried, null, UWToolRulesUw2.PoleTriggersString, UWToolRulesUw2.PoleCannotString);
                    break;

                default:
                    if (UWToolRulesUw2.IsKeyGem(obj.ID))
                        KeyGem(port, obj, target, carried, inventory);
                    else if (UWToolRulesUw2.IsBones(obj.ID))
                    {
                        // UseBonesOn: on a gravestone the bones find their rest and are used up, on anything else no effect.
                        _session.Presentation.AddGeneralMessage(UWToolRulesUw2.BonesOn(target.ID, out bool usedUp));

                        if (usedUp)
                            inventory?.TryConsumeOne(obj);
                    }

                    break;
            }
        }

        /// <summary>
        /// The automatic key on a closed door (UWDoorUse): UseKeyOn's lock rule
        /// (UWLockRules.ToggleWithKey) with the second game's unlock triggers (checkLock's checkTrap 0xB), its line left to
        /// the caller, which names the key. True when the door came unlocked.
        /// </summary>
        public bool UnlockDoorWithKeyUw2(UWObject key, UWLevelDoor door)
        {
            int message = _session.LockRules.ToggleWithKey(door.LockState, null, null, !door.IsClosed, key);

            if (message != UWLockRules.FirstKeyMessage + (int)UWLockRules.Outcome.Unlocked)
                return false;

            if (door.Data != null)
                UnlockTriggers(door.Data);

            return true;
        }

        /// <summary>UseKeyOn: checkLock with the key's owner, game_sprint(result + 2); an unlock sets off the thing's unlock
        /// triggers before the line.</summary>
        private void KeyUw2(IUWUsePort port, UWObject key, UWObject target, bool carried)
        {
            UWLevelDoor? door = DoorOf(target, carried);

            ResolveLock(target, door, out UWLockState? doorLock, out UWObject? lockObject);

            bool open = door != null ? !door.IsClosed : UWLockRules.IsOpenForKey(target);
            int message = _session.LockRules.ToggleWithKey(doorLock, lockObject != null ? target : null, lockObject, open, key);

            if (message < 0)
                return;

            if (message == UWLockRules.FirstKeyMessage + (int)UWLockRules.Outcome.Unlocked)
                UnlockTriggers(target);

            _session.Presentation.AddGeneralMessage(message);
        }

        /// <summary>UseLockpickOn: Picklock + 1 against the lock, a fumble breaks the pick unless Dexterity saves it
        /// (using_punt(ObjectActing, 1, 1): one off a stack).</summary>
        private void PickUw2(IUWUsePort port, UWObject pick, UWObject target, bool carried,
            UWInventoryModel? inventory)
        {
            UWPlayerVitals? vitals = _session.PlayerState.Vitals;

            if (vitals == null)
                return;

            ResolveLock(target, DoorOf(target, carried), out UWLockState? doorLock,
                out UWObject? lockObject);

            UWLockRules.PickResult result = _session.LockRulesUw2.PickLock(doorLock, lockObject != null ? target : null, lockObject,
                vitals.Skills.GetSkill(UWSkill.Picklock), vitals.Skills.Dexterity);

            if (result.Unlocked)
            {
                UnlockTriggers(target);
                port.PlaySoundAt(UWSoundEffectId.Lockpick, null);
            }

            if (result.Broke && inventory != null)
            {
                if (pick.TryTakeOne())
                    inventory.NotifyChanged();
                else
                    inventory.RemoveItem(pick);
            }

            _session.Presentation.AddGeneralMessage(result.MessageIndex);
        }

        /// <summary>UseKeyGem: a treated key gem on the large blackrock gem fuses - the tremor before the lines (do_sfx(4,
        /// ...)), the sounds after, the gem used up.</summary>
        private void KeyGem(IUWUsePort port, UWObject keyGem, UWObject target, bool carried,
            UWInventoryModel? inventory)
        {
            UWPlayerStore record = _session.PlayerState.Record;
            UWToolRulesUw2.KeyGemResult result = _session.ToolRulesUw2.UseKeyGem(keyGem, target.ID, carried,
                record.FileUw2);

            if (result.Fused)
                _session.Presentation.ShakeScreen(result.ShakeRounds);

            foreach (int line in result.Lines)
                _session.Presentation.AddGeneralMessage(line);

            if (!result.Fused)
                return;

            _session.Presentation.PlaySoundAtPlayer(UWToolRulesUw2.KeyGemSound, UWToolRulesUw2.KeyGemSoundVolume);
            _session.Presentation.PlaySoundAtPlayer(result.AllUsed ? UWToolRulesUw2.KeyGemAllSound : UWToolRulesUw2.KeyGemAfterSound,
                UWToolRulesUw2.KeyGemAfterSoundVolume);
            inventory?.TryConsumeOne(keyGem);
        }

        private void UnlockTriggers(UWObject target)
        {
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            if (hosts != null)
                _session.Game.Traps.SetOff(_session, UWTriggerKind.Unlock, target, -1, -1, UWTrapRules.Setter.Player, 0, hosts);
        }

        // ------------------------------------------------- Both games

        /// <summary>
        /// UsePoleOn, the same in both games: UsingPole off and the status pass (FixPlayerEquips), then a switch (class 0x17)
        /// gets the game's line and the player's use from afar (UseObj(player, switch, 0)), anything else the refusal. The
        /// first game names the class by its category, the second by UWToolRulesUw2.IsSwitch (switches null).
        /// </summary>
        private void Pole(UWObject target, bool carried,
            UWObject.ObjectCategoryEnum? switches, int triggers, int cannot)
        {
            _session.PlayerState.Host?.RequestStatusPass();

            bool isSwitch = !carried && (switches.HasValue ? target.GetCategory() == switches.Value
                : UWToolRulesUw2.IsSwitch(target.ID));

            if (!isSwitch)
            {
                _session.Presentation.AddGeneralMessage(cannot);

                return;
            }

            _session.Presentation.AddGeneralMessage(triggers);
            _session.Use.Use(target, false);
        }

        /// <summary>
        /// UseRockHammerOn on a thing in the world (both games): a boulder breaks - "The rock breaks into smaller
        /// pieces." first (both originals say it before the pieces), then the pieces (UWToolRules.BreakRock) go down around
        /// it; anything else "It seems to have no effect.".
        /// </summary>
        private void BreakRock(UWObject target, UWToolRows rows)
        {
            System.Collections.Generic.List<UWToolRules.RockPiece> pieces = _session.ToolRules.BreakRock(target.ID, out bool broken);

            if (!broken)
            {
                _session.Presentation.AddGeneralMessage(rows.NoEffectLine);

                return;
            }

            _session.Presentation.AddGeneralMessage(rows.RockBreaksLine);
            PlacePieces(target, rows, pieces);
        }

        /// <summary>
        /// The pieces of a broken boulder put down 6 eighths around its spot.
        ///
        /// THE FIRST GAME'S PIECES ARE THE BOULDER'S COPIES (uw1 obj/USEITEMS.C): CreateObj, then the boulder's whole record
        /// copied over it before the smaller id is set, so they carry its quality, owner and flags, and the boulder goes only
        /// after the loop (Obj_Punt). EACH PIECE MUST FIT AS put_at TESTS IT, with the boulder still lying there:
        /// drop_around_place asks can_place against every solid object, and a piece that finds no spot in 24 tries goes to the
        /// boulder's spot unless the culling test takes it. In the original often no piece appears at all, depending on the
        /// room. THE SECOND GAME (uw2 obj/USEITEMS.C) puts the boulder away first and makes new things.
        /// </summary>
        private void PlacePieces(UWObject boulder, UWToolRows rows, System.Collections.Generic.List<UWToolRules.RockPiece> pieces)
        {
            UWWorldPlacement? placement = _session.World.BuiltPlacement;

            if (placement == null)
                return;

            UWTilePos tile = new UWTilePos(boulder.TileX, boulder.TileY);
            int centreX8 = (boulder.TileX << 3) + boulder.XPos;
            int centreY8 = (boulder.TileY << 3) + boulder.YPos;
            int z = boulder.ZPos;

            if (!rows.PiecesCopyBoulder)
                _session.World.LevelWorld?.Objects.Remove(boulder);

            foreach (UWToolRules.RockPiece piece in pieces)
            {
                UWObject? rock = rows.PiecesCopyBoulder ? CopyOf(boulder, piece) : NewPiece(piece);

                if (rock == null)
                    break;

                placement.ScatterAround(rock, centreX8, centreY8, UWUnits.ZPosToWorld(z), UWToolRules.PieceScatter, tile,
                    fitsLikeCanPlace: true, z: z);
            }

            if (rows.PiecesCopyBoulder)
                _session.World.LevelWorld?.Objects.Remove(boulder);
        }

        private UWObject CopyOf(UWObject boulder, UWToolRules.RockPiece piece)
        {
            UWObject rock = UWObject.Clone(boulder);

            rock.Link = 0;
            UWObjectMechanics.SetObjectId(rock, piece.ObjectId, _session.Data?.Textures);

            if (piece.Quantity > 0)
            {
                rock.HasQuantity = true;
                rock.Quantity = (ushort)piece.Quantity;
            }

            return rock;
        }

        private UWObject? NewPiece(UWToolRules.RockPiece piece)
        {
            UWObject? rock = _session.Data?.ObjectFactory.CreatePictured(piece.ObjectId,
                piece.Quantity > 0 ? piece.Quantity : UWObjectFactory.Unset);

            if (rock != null)
                rock.WasSpawned = true;

            return rock;
        }

        private UWLevelDoor? DoorOf(UWObject target, bool carried)
        {
            IUWWorld? world = _session.World.LevelWorld;

            return !carried && world != null ? world.Doors.Find(target) : null;
        }

        /// <summary>The lock of the target: a door's (the session's door), or the lock object in a thing's chain (checkLock
        /// walks the chain).</summary>
        private static void ResolveLock(UWObject target, UWLevelDoor? door, out UWLockState? doorLock, out UWObject? lockObject)
        {
            doorLock = null;
            lockObject = null;

            if (door != null)
            {
                doorLock = door.LockState;

                return;
            }

            lockObject = UWLockRules.FindLock(target);
        }
    }
}
