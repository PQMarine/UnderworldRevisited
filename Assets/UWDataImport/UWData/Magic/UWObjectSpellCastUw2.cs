#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S SPELLS ON A CLICKED THING, CAST: obj_spells' cases on the thing the target
    /// mode picked, in the world or in the inventory (carried). The numbers and the choices are UWObjectSpellRulesUw2's; here
    /// they act on the level, the doors, the pack and the player.
    ///
    /// THE MANA, as obj_spells: paid at the end, waived only where the spell found nothing to work on - Dispel Rune on what is
    /// no rune, Mending on what cannot be mended, Gate Travel on what is no moonstone. Remove Trap, Name Enchantment, Open and
    /// Detect Trap cost it whatever they find.
    ///
    /// THE TRAPS: Remove Trap and Detect Trap find and disarm with the second game's rules
    /// (UWTrapRulesUw2.DetectTrap, RemoveTrap: a disarmed trap leaves its square, a fumbled one goes off), and Open sets off
    /// the unlock triggers of what it unlocked (checkTrap 0xB).
    /// </summary>
    public sealed class UWObjectSpellCastUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The casts of one game session (UWGameSession.ObjectSpellCastUw2).</summary>
        public UWObjectSpellCastUw2(UWGameSession session)
        {
            _session = session;
        }

        private IUWPresentation Say => _session.Presentation;

        private UWInventoryModel? Inventory => _session.PlayerState.Inventory;

        /// <summary>Runs the spell; true when its mana is to be paid.</summary>
        public bool Cast(int minor, UWObject? target, bool carried, IUWSpellHost? host)
        {
            if (target == null || host == null)
                return false;

            UWLevel? level = _session.World.CurrentLevel;
            int dungeonLevel = _session.World.LevelIndex + 1;

            switch (minor)
            {
                case UWObjectSpellRulesUw2.DispelRune:
                    if (target.ID != UWObjectSpellRulesUw2.FlameRuneId && target.ID != UWObjectSpellRulesUw2.StasisRuneId)
                    {
                        Say.AddGeneralMessage(UWObjectSpellRulesUw2.NotARuneString);

                        return false;
                    }

                    host.World.Objects.Remove(target);

                    return true;

                case UWObjectSpellRulesUw2.Mending:
                    if (!UWObjectSpellRulesUw2.Mendable(target.ID))
                    {
                        Say.AddGeneralMessage(UWObjectSpellRulesUw2.NoNoticeableEffectString);

                        return false;
                    }

                    Say.AddMessage(_session.Texts.General(UWObjectSpellRulesUw2.RepairsString) + _session.Texts.ObjectName(target.ID)
                        + _session.Texts.General(UWObjectSpellRulesUw2.PeriodString, "."));
                    target.Quality = UWObjectSpellRulesUw2.MendedQuality;

                    // FixPlayerEquips and editchng(0x200): what is worn counts anew and the panel redraws (the armour's picture
                    // follows its quality).
                    Inventory?.NotifyChanged();

                    return true;

                case UWObjectSpellRulesUw2.RemoveTrap:
                    RemoveTrap(target, level, dungeonLevel);

                    return true;

                case UWObjectSpellRulesUw2.NameEnchantment:
                    _session.MiscSpellRules.NameEnchantment(target, carried);

                    return true;

                case UWObjectSpellRulesUw2.Open:
                    Open(target, carried);

                    return true;

                case UWObjectSpellRulesUw2.DetectTrap:
                    Say.AddGeneralMessage(DetectTrap(target, level, dungeonLevel)
                        ? UWObjectSpellRulesUw2.DetectedTrapString : UWObjectSpellRulesUw2.NoTrapsString);

                    return true;

                case UWObjectSpellRulesUw2.Enchantment:
                    Enchant(target, carried, level, host);

                    return true;

                case UWObjectSpellRulesUw2.GateTravel:
                    return GateTravel(target, carried, level, dungeonLevel, host);

                default:
                    return false;
            }
        }

        /// <summary>DetectedTrap(target, 45): a trap there and the check against 10 and twice the world passed.</summary>
        private bool DetectTrap(UWObject target, UWLevel? level, int dungeonLevel)
        {
            UWSkillCheck.ResultEnum? found = level != null
                ? _session.TrapRulesUw2.DetectTrap(target, level.Masterlist, UWObjectSpellRulesUw2.SpellSkill, dungeonLevel) : null;

            return found.HasValue && UWSkillCheck.IsSuccess(found.Value);
        }

        /// <summary>obj_spells' case 10: "if (DetectedTrap(target, 0x2D)) RemoveTrap(target, 0x2D)" - a trap found and the
        /// detection anything but a plain failure (a critical one is not 0), then the disarm with 45 against 8 and the world
        /// (UWTrapRulesUw2.RemoveTrap: disarmed and gone from its square, set off, or "Unable to defuse trap."). Found nothing:
        /// no word.</summary>
        private void RemoveTrap(UWObject target, UWLevel? level, int dungeonLevel)
        {
            UWSkillCheck.ResultEnum? found = level != null
                ? _session.TrapRulesUw2.DetectTrap(target, level.Masterlist, UWObjectSpellRulesUw2.SpellSkill, dungeonLevel) : null;

            if (!found.HasValue || found.Value == UWSkillCheck.ResultEnum.Failure)
                return;

            _session.Game.Traps.DisarmTrap(_session, target, UWObjectSpellRulesUw2.SpellSkill);
        }

        /// <summary>A special weapon's door power (UWWeaponPowersUw2): obj_spells with ObjectActorArg 0xC, the Open
        /// spell's pick on a door in the world.</summary>
        public void OpenByWeapon(UWObject target)
        {
            Open(target, false);
        }

        /// <summary>checkLock(player, target, -45): a door's lock or the lock in a chest's chain, picked with 45 - "The spell
        /// unlocks the lock." when it came off, "The spell has no discernable effect." otherwise.</summary>
        private void Open(UWObject target, bool carried)
        {
            _session.LockRules.FindLockOf(target, carried, out UWLockState? doorLock, out UWObject? containerLock);

            bool unlocked = _session.LockRules.Unlock(doorLock, containerLock != null ? target : null, containerLock, false,
                -UWObjectSpellRulesUw2.SpellSkill) == UWLockRules.Outcome.Unlocked;

            // checkLock's unlock sets off the thing's unlock triggers (checkTrap 0xB) before the message.
            if (unlocked)
                SetOffUnlock(target);

            Say.AddGeneralMessage(unlocked ? UWObjectSpellRulesUw2.UnlocksString : UWObjectSpellRulesUw2.NoDiscernableEffectString);
        }

        /// <summary>The thing's unlock triggers, before a level nothing.</summary>
        private void SetOffUnlock(UWObject target)
        {
            UWSessionTraps traps = _session.World.Traps;

            if (traps.Hosts != null)
                _session.Game.Traps.SetOff(_session, UWTriggerKind.Unlock, target, -1, -1, UWTrapRules.Setter.Player, 0, traps.Hosts);
        }

        /// <summary>
        /// obj_spells' case 15 on a moonstone: with one left on another level the player goes there, to that stone (as the
        /// class 11 Gate Travel finds it, UWExtraSpellRulesUw2); with the placed ones on this level to the other moonstone in
        /// the tiles, else to the clicked one's square; none placed: "The moonstone is not available.". As the first game's,
        /// ours stays when the far level holds no stone (Docs/DEVIATIONS.md).
        /// </summary>
        private bool GateTravel(UWObject target, bool carried, UWLevel? level, int dungeonLevel, IUWSpellHost host)
        {
            if (target.ID != UWObjectSpellRulesUw2.MoonstoneId)
            {
                Say.AddGeneralMessage(UWObjectSpellRulesUw2.NotAMoonstoneString);

                return false;
            }

            IUWSpellHostUw2? player = host as IUWSpellHostUw2;

            if (player == null || player.Record == null)
                return true;

            UWObjectSpellRulesUw2.GateEnum gate = UWObjectSpellRulesUw2.DecideGate(player.Record.Moonstone(0),
                player.Record.Moonstone(1), dungeonLevel, out int targetLevel);

            if (gate == UWObjectSpellRulesUw2.GateEnum.NotAvailable)
            {
                Say.AddGeneralMessage(UWObjectSpellRulesUw2.MoonstoneNotAvailableString);

                return true;
            }

            if (gate == UWObjectSpellRulesUw2.GateEnum.OtherLevel)
            {
                UWObject? stone = _session.World.Levels != null && targetLevel <= _session.World.Levels.Count && _session.World.Levels[targetLevel - 1] != null
                    ? UWMoonstoneRules.FindHolderInLevel(_session.World.Levels[targetLevel - 1]) : null;

                if (stone == null)
                    Say.AddGeneralMessage(UWObjectSpellRulesUw2.MoonstoneNotAvailableString);
                else
                    player.MovePlayer(targetLevel, new UWTilePos(stone.TileX, stone.TileY));

                return true;
            }

            UWObject? other = OtherMoonstoneInTiles(level, target);

            if (other != null)
                player.MovePlayer(dungeonLevel, new UWTilePos(other.TileX, other.TileY));
            else if (!carried)
                player.MovePlayer(dungeonLevel, new UWTilePos(target.TileX, target.TileY));

            return true;
        }

        /// <summary>
        /// obj_spells' case 14, sp_enchant (UWEnchantSpellRulesUw2): "You have enchanted the ...", "You cannot enchant
        /// that.", or the blast - "Your attempt to enchant the ... destroys it in a blaze of fire!", the explosion with its
        /// flames and 10d6 of magic and fire on the thing's square (the player's when carried, sp_enchant takes his square);
        /// a blown charge leaves the thing as its debris; a destroyed thing leaves its debris too (carried: "Your ... was
        /// destroyed." and the debris by the player, as DamageInventory with debris; in the world damage_item's remove_object
        /// turns it into its debris in place - a weapon its broken weapon, else a pile).
        /// </summary>
        private void Enchant(UWObject target, bool carried, UWLevel? level, IUWSpellHost host)
        {
            DataImport? data = host.Data;
            UWObjectClassProperties? properties = data != null ? data.GameData.ObjectClassProperties : null;
            string name = _session.Texts.ObjectName(target.ID);
            UWEnchantSpellRulesUw2.OutcomeEnum outcome = _session.EnchantSpellRulesUw2.Enchant(target,
                host.PlayerLevel, host.PlayerCastingSkill, properties, out UWObject? spellGone);

            if (outcome == UWEnchantSpellRulesUw2.OutcomeEnum.CannotEnchant)
            {
                Say.AddGeneralMessage(UWEnchantSpellRulesUw2.CannotEnchantString);

                return;
            }

            if (outcome == UWEnchantSpellRulesUw2.OutcomeEnum.Enchanted)
            {
                Say.AddMessage(_session.Texts.General(UWEnchantSpellRulesUw2.EnchantedString) + _session.Texts.ObjectName(target.ID)
                    + _session.Texts.General(UWObjectSpellRulesUw2.PeriodString, "."));

                if (carried)
                    Inventory?.NotifyChanged();

                return;
            }

            Say.AddMessage(_session.Texts.General(UWEnchantSpellRulesUw2.AttemptString) + name + _session.Texts.General(UWEnchantSpellRulesUw2.BlazeString));

            UWTilePos square;
            int zPos;

            if (carried || level == null)
            {
                // The player's square and feet in the game (G-c3, the motion core), not the drawn body.
                UWPlayerMotion? motion = _session.PlayerState.Motion;

                square = motion != null ? new UWTilePos(motion.Params.X >> 8, motion.Params.Y >> 8) : new UWTilePos(0, 0);
                zPos = motion != null ? motion.FeetZPos : 0;
            }
            else
            {
                square = new UWTilePos(target.TileX, target.TileY);
                zPos = target.ZPos;
            }

            Blast(square, zPos, host);

            if (outcome == UWEnchantSpellRulesUw2.OutcomeEnum.Blown)
            {
                // The spell object out of the thing's chain, the thing its debris (SET_ITEM).
                if (spellGone != null)
                    target.Contents.Remove(spellGone);

                if (carried)
                {
                    Inventory?.NotifyChanged();
                }
                else
                {
                    int debris = target.ID;

                    host.World.Objects.Remove(target);
                    host.World.Objects.SpawnNew(debris, square, 1, UWWorldEdit.Arrival.Created);
                }

                return;
            }

            // Destroyed outright.
            if (carried)
            {
                Inventory?.RemoveItem(target);

                Say.AddMessage("Your " + name + (name.EndsWith("s") ? " were" : " was") + " destroyed.");
                host.World.Objects.SpawnNew(UWEnchantSpellRulesUw2.DebrisOf(target.ID, properties), square, 1, UWWorldEdit.Arrival.Created);

                Inventory?.NotifyChanged();
            }
            else
            {
                // remove_object: the thing becomes its debris where it lay (the blast may have done it already, then
                // there is nothing left to do).
                _session.ThingDestruction.LeaveDebris(target);
            }
        }

        /// <summary>sp_enchant_faildestroymess's blast: the explosion 0x1C2 with its flames (fireball_effect) and damage_square's
        /// 10d6 of magic and fire on the square.</summary>
        private void Blast(UWTilePos square, int zPos, IUWSpellHost host)
        {
            const int Fine = 3;
            IUWPresentation presentation = host.World.Presentation;

            presentation.ShowEffect(UWEnchantSpellRulesUw2.ExplosionId, new UWSpot(square, Fine, Fine, zPos),
                UWExplosionRules.LengthToSeconds(UWExplosionRules.ExplosionLengthTicks));

            foreach (UWExplosionRules.Flame flame in _session.ExplosionRules.ScatterFlames(UWEnchantSpellRulesUw2.ExplosionId, Fine, Fine, zPos))
                presentation.ShowEffect(flame.ObjectId, new UWSpot(square, flame.FineX, flame.FineY, flame.ZPos),
                    UWExplosionRules.LengthToSeconds(flame.LengthTicks), flame.StartFrame);

            host.World.Blows.StrikeTile(square, UWEnchantSpellRulesUw2.BlastDice, UWEnchantSpellRulesUw2.BlastSides,
                UWEnchantSpellRulesUw2.BlastDamageType, host.Cast.AttackerIndex);
        }

        /// <summary>Obj_FindInMap's moonstone: the first in the level's tiles that is not the clicked one.</summary>
        private UWObject? OtherMoonstoneInTiles(UWLevel? level, UWObject clicked)
        {
            if (level == null || level.TileData == null)
                return null;

            foreach (UWTile tile in level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (obj != null && obj != clicked && obj.ID == UWObjectSpellRulesUw2.MoonstoneId)
                        return obj;
                }
            }

            return null;
        }
    }
}
