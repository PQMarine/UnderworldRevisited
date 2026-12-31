#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER AS A CASTER, ONCE FOR BOTH GAMES: what the spell rules (UWSpellCasting and the class rules) ask of the player
    /// through IUWSpellHost and IUWSpellHostUw2. One per session (UWSessionCasting). Everything is read at the call from the
    /// session: the vitals, the world, the waiting spell, and the place the motion core's. What
    /// only the front end can show goes through the cast's port (IUWCastPort).
    /// </summary>
    public sealed class UWPlayerCaster : IUWSpellHost, IUWSpellHostUw2
    {
        private readonly UWGameSession _session;

        public UWPlayerCaster(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The front end's port; null without one.</summary>
        private IUWCastPort? Port => _session.Ports.Cast;

        private UWSessionPlayer Player => _session.PlayerState;

        /// <summary>The session's world.</summary>
        public IUWWorld World => _session.World.LevelWorld ?? _session.World.OwnWorld;

        /// <summary>The player casts (a creature's cast is UWCreatureSpellHost's).</summary>
        public UWCastContext Cast => UWCastContext.ThePlayer;

        public DataImport? Data => _session.World.Data;

        /// <summary>do_spell's refusal on the motion core's tile: its anti-magic bit, and the first game's Void
        /// (UWEndgameRules.IsMagicBlocked, the one home of the rule). No core, no block.</summary>
        public bool IsMagicBlocked
        {
            get
            {
                UWPlayerMotion? motion = Player.Motion;

                if (motion == null)
                    return false;

                return _session.EndgameRules.IsMagicBlocked(_session.World.CurrentLevel, World.LevelIndex,
                    new UWTilePos(motion.TileX, motion.TileY));
            }
        }

        // ------------------------------------------------- The caster

        public bool HasPlayer => Player.Vitals != null;

        public int PlayerLevel => Player.Vitals != null ? Player.Vitals.Skills.Level : 0;

        /// <summary>Mana ROUNDED DOWN for the spell rules (the cost check), where the conversation host rounds to the nearest
        /// (UWConversationPlayer.Mana) - two conventions on purpose, kept apart.</summary>
        public int PlayerMana => Player.Vitals != null ? Player.Vitals.CurrentMana : 0;

        public int PlayerCastingSkill => Player.Vitals != null ? Player.Vitals.Skills.GetSkill(UWSkill.Casting) : 0;

        /// <summary>The tym rune's paralysis stops a cast (uw2 RUNES.C:174); the first game's player is never held so.</summary>
        public bool CanAct => !Player.IsParalysedUw2;

        public void SpendMana(int amount)
        {
            Player.Vitals?.SpendMana(amount);
        }

        public long GameTicks => _session.Schedule.Now;

        public void RestoreManaFromSpell(int minorClass)
        {
            Player.Vitals?.RestoreManaFromSpell(minorClass);
        }

        public void Heal(int amount)
        {
            Player.Vitals?.Heal(amount);
        }

        public void HealFully()
        {
            Player.Vitals?.HealFully();
        }

        public bool TryAddActiveSpell(int majorClass, int minorClass, int stability)
        {
            return Player.Vitals != null && Player.Vitals.Spells.TryAddActiveSpell(majorClass, minorClass, stability);
        }

        public void BeginRoamingSightWithoutSpell()
        {
            Port?.BeginRoamingSightWithoutSpell();
        }

        /// <summary>
        /// LEVITATE AND FLY GIVE A SMALL HOP when cast (do_spell calls phys_bounce_up for class 1 minors 3 and 5,
        /// UnderworldExhumed SPELLS.C and PHYSICS.C): on the ground the vertical speed becomes 0x8D, gravity off in any case
        /// (UWPlayerMotion.StopFalling, the same routine). A ring does not come here - it lets one walk normally and only
        /// carries once the ground is gone. Without a motion there is nothing to hop.
        /// </summary>
        public void BouncePlayerUp()
        {
            Player.Motion?.StopFalling();
        }

        public void CurePoison()
        {
            Player.Vitals?.CurePoison();
        }

        public void StartHallucination()
        {
            Player.Vitals?.Needs.StartHallucination();
        }

        // ------------------------------------------------- Sounds and icons

        public void PlaySpellSound()
        {
            World.Presentation.PlaySoundAtPlayer(UWSoundEffectId.Spell);
        }

        public void PlaySpellFailureSound()
        {
            World.Presentation.PlaySoundAtPlayer(UWSoundEffectId.SpellFailure);
        }

        public void RefreshSpellIcons()
        {
            Port?.ShowRunes();
        }

        // ------------------------------------------------- Pending spells

        /// <summary>
        /// The missile waits for its aim, asked at once in the modern scheme (IUWCastPort.SpellWaits).
        ///
        /// THE TABLE VALUE IS THE BASE VALUE FOR THE ROLL, not the damage - for the fireball twenty-eight, so fifteen on
        /// average: a projectile hit goes through the same calculation as a sword swing (missile_thwack -> do_damage rolls it,
        /// UWAttackResolution.Missile, with charge 0x80). The mana a rune-cast projectile costs is paid only when it is
        /// released (UWPendingSpellState.Release).
        /// </summary>
        public void BeginProjectileSpell(int projectileId, int damage, int speed, int manaCost)
        {
            Player.PendingSpell.BeginProjectile(projectileId, damage, speed, manaCost);
            Port?.SpellWaits();
        }

        /// <summary>nail_1area: the spell waits for its clicked target (major class 7 a creature, 11 a thing or a door) with
        /// this caster to cast it and the mana it holds (the second game's; the first game pays a target spell at its cast,
        /// UWMagicVariantUw1.PaysOnRelease).</summary>
        public void BeginTargetSpell(int majorClass, int minorClass, int manaCost = 0)
        {
            Player.PendingSpell.BeginTarget(majorClass, minorClass, manaCost, this);
            Port?.SpellWaits();
        }

        public void FirePendingSpell()
        {
            Port?.ReleaseSpell();
        }

        // ------------------------------------------------- What goes through this cast's channel

        /// <summary>Armageddon: the inventory (its running load with it) and the rune shelf, the whole level cleared
        /// (UWLevelBuild.WipeLevel), and the status refreshed - without equipment, armour, light and movement abilities would
        /// be wrong. The rune bag in the record is the rules'.</summary>
        public void Armageddon()
        {
            Player.Inventory?.ClearAll();
            Player.RuneShelf.Clear();
            Port?.CarriedThingsGone();
            _session.LevelBuild.WipeLevel();
            Player.Host?.RefreshStatus();
        }

        /// <summary>The wand of the Frog resets the bullfrog puzzle (UWTrapRules.FireBullfrog).</summary>
        public void FireBullfrog(int mode)
        {
            _session.TrapRules.FireBullfrog(mode, _session.World.Traps.ThroughChannel());
        }

        /// <summary>sp_true_sight (uw2 SPELLS2.C:439): the first look trigger in the thing's chain goes off as by the player,
        /// his Search raised to searchSkill for the call - by the game's trigger path.</summary>
        public bool FireLookTrigger(UWObject obj, int searchSkill)
        {
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            return obj != null && hosts != null && _session.Game.Traps.SetOff(_session, UWTriggerKind.RevealLook, obj, -1, -1,
                UWTrapRules.Setter.Player, searchSkill, hosts);
        }

        // ------------------------------------------------- IUWSpellHostUw2 (the second game's own spells ask it)

        public UWPlayerRecordUw2 Record => Player.Record.FileUw2
            ?? throw new InvalidOperationException("Only the second game's own spells ask for its record.");

        public UWPlayerVitals Vitals => Player.Vitals ?? throw new InvalidOperationException("The player casts only while he is there.");

        public bool PlayerFitsAt(UWTilePos tile)
        {
            UWLevel? level = _session.World.CurrentLevel;
            UWMotionCore? core = level != null ? _session.World.Placement.ArrivalCore : null;

            return level != null && core != null && UWArrivalRules.AdventurerFits(core, level.GetTile(tile.X, tile.Y), tile.X, tile.Y);
        }

        /// <summary>do_teleport for a spell (Portal, Gate Travel): on the same level only with room at the target, the move
        /// faded (UWLevelWorld.Travel).</summary>
        public void MovePlayer(int level, UWTilePos tile)
        {
            _session.World.LevelWorld?.Travel(UWTravelTarget.Faded(level, tile.X, tile.Y));
        }

        public void SwingView(int steps)
        {
            Port?.SwingView(steps);
        }
    }
}
