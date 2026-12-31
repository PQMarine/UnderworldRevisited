#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE TRAPS: what a firing shows and plays - the pictures, the sounds, the remote camera. The rules of a
    /// firing are the session's (UWSessionTraps); without a port nothing is shown.
    /// </summary>
    public interface IUWTrapPort
    {
        /// <summary>A test switch on the scene: every create-object trap fires, whatever its chance.</summary>
        bool AlwaysFireCreateObjectTraps { get; }

        /// <summary>The core stepped a lever or flipped a button in its record: its picture shows the record.</summary>
        void WallControlMoved(UWObject control);

        /// <summary>The level's geometry built again after a terrain change.</summary>
        void RebuildGeometry();

        /// <summary>An object's picture moved with its new height.</summary>
        void ObjectHeightChanged(UWObject obj, int oldZPos);

        /// <summary>The pictures of objects a trap put into a square.</summary>
        void SpawnPendingObjectsInTile(int tileX, int tileY);

        /// <summary>The sound of a trap's missile at its spot (UWTrapLaunch.Sound, at least 0).</summary>
        void MissileSound(UWObject from, UWTrapLaunch launch);

        /// <summary>crystal_ball's view of a square, lit, the light back before ended.</summary>
        bool ShowVision(UWObject trap, int tileX, int tileY, Action ended);

        /// <summary>The square a remote eye looks from while one runs (the late triggers ask it); Nowhere otherwise.</summary>
        UWTilePos RoamingEyeTile { get; }
    }

    /// <summary>
    /// THE TRAPS' HOSTS ARE THE SESSION'S: every host a firing of the trap rules sees - set off by the player's hand, by a
    /// creature, by a thing in flight, by the schedules, by the respawn - is made here from the session's world, its lines
    /// the session's (UWGameSession.Presentation) or dropped; the port adds the pictures and sounds (IUWTrapPort).
    ///
    /// PER FIRING: each host carries whether it speaks and talks, and the one who set it off; this object keeps none of it.
    /// </summary>
    public sealed class UWSessionTraps
    {
        private readonly UWGameSession _session;

        public UWSessionTraps(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Whether a host can be made: the session has a world. Without a port a host fires with no pictures.</summary>
        private IUWWorld? World => _session.World.LevelWorld;

        /// <summary>The hosts a game's entries ask for: through the first game's interaction, or into the second game's
        /// scroll as by a setter. Null without a world.</summary>
        public IUWTrapHosts? Hosts => _hostsForChecks ?? (World != null ? new TrapHosts(this) : null);

        private IUWTrapHosts? _hostsForChecks;

        /// <summary>A check's own hosts in place of the session's; null gives them back.</summary>
        public void UseHostsForChecks(IUWTrapHosts? hosts)
        {
            _hostsForChecks = hosts;
        }

        /// <summary>A firing through the first game's interaction (its talk), by the player or by the
        /// creature or thing given.</summary>
        public IUWTrapHost? ThroughChannel(UWCreatureActor? actor = null, int thing = 0)
        {
            IUWWorld? world = World;

            return world != null ? new UWSessionTrapHost(_session, world, _session.Presentation, true, actor, thing, null) : null;
        }

        /// <summary>A silent firing (the respawn's): no lines, no talk.</summary>
        public IUWTrapHost? Silent()
        {
            IUWWorld? world = World;

            return world != null ? new UWSessionTrapHost(_session, world, UWSilentPresentation.Of(_session.Presentation), false, null, 0, null) : null;
        }

        /// <summary>A firing of the second game by a setter the caller names (a door opened by a creature, the plates, the
        /// schedules' nobody), without the first game's talk; null without a world.</summary>
        public IUWTrapHost? IntoScroll(UWTrapRules.Setter setter)
        {
            IUWWorld? world = World;

            return world != null
                ? new UWSessionTrapHost(_session, world, _session.Presentation, false, null, 0,
                    new UWTrapFiring(setter == UWTrapRules.Setter.Creature, setter == UWTrapRules.Setter.Thing))
                : null;
        }

        /// <summary>A firing by the creature or the thing given, without the first game's talk; null without a world.</summary>
        public IUWTrapHost? IntoScroll(UWCreatureActor? actor, int thing)
        {
            IUWWorld? world = World;

            return world != null ? new UWSessionTrapHost(_session, world, _session.Presentation, false, actor, thing, null) : null;
        }

        /// <summary>A move's host, each game's way.</summary>
        public IUWTrapHost? ForMover(UWCreatureActor? actor, int thing)
        {
            return _session.Game.Facts.Traps.MoverLinesToScroll ? IntoScroll(actor, thing) : ThroughChannel(actor, thing);
        }

        /// <summary>The trap host the second game's schedules fire their triggers through: nobody as the setter
        /// (UseTrigger(0L, 0L, ...), G6 part 1).</summary>
        public IUWTrapHost? ForSchedules() => IntoScroll(UWTrapRules.Setter.Thing);

        /// <summary>The late triggers' hosts (the runes, the second game's plates and timers, the move triggers); null
        /// without a world.</summary>
        public IUWLateTriggerHost? LateTriggers => _lateTriggersForChecks ?? (World != null ? new LateTriggerHost(this) : null);

        private IUWLateTriggerHost? _lateTriggersForChecks;

        /// <summary>A check's own late triggers in place of the session's; null gives them back.</summary>
        public void UseLateTriggersForChecks(IUWLateTriggerHost? triggers)
        {
            _lateTriggersForChecks = triggers;
        }

        /// <summary>A creation trap fired by the respawn, silent, by the game's rules (IUWTrapVariant.FireTrapInTile).</summary>
        public bool FireRespawnTrap(UWObject trap, int tileX, int tileY)
        {
            return _session.Game.Traps.FireTrapInTile(_session, trap, tileX, tileY, Silent());
        }

        /// <summary>The hosts a game's entries ask for (IUWTrapHosts).</summary>
        private sealed class TrapHosts : IUWTrapHosts
        {
            private readonly UWSessionTraps _traps;

            public TrapHosts(UWSessionTraps traps)
            {
                _traps = traps;
            }

            public IUWTrapHost? ThroughInteraction() => _traps.ThroughChannel();

            public IUWTrapHost? IntoScroll(UWTrapRules.Setter setter) => _traps.IntoScroll(setter);
        }

        /// <summary>The late triggers' hosts (IUWLateTriggerHost).</summary>
        private sealed class LateTriggerHost : IUWLateTriggerHost
        {
            private readonly UWSessionTraps _traps;

            public LateTriggerHost(UWSessionTraps traps)
            {
                _traps = traps;
            }

            /// <summary>The second game's runes work on the player as their caster; the first game has none.</summary>
            public IUWSpellHost? RuneSpells => _traps._session.PlayerState.PolicyUw2 != null
                ? _traps._session.Casting.Caster : null;

            /// <summary>The player's own move triggers: each game's mover host, no creature and no thing as the setter.</summary>
            public IUWTrapHost? PlayerMoves() => _traps.ForMover(null, 0);

            public IUWTrapHost? ByPlayer() => _traps.IntoScroll(UWTrapRules.Setter.Player);

            public IUWTrapHost? ByCreature(UWCreatureActor actor) => actor != null ? _traps.IntoScroll(actor, 0) : null;

            public IUWTrapHost? ByMover(UWCreatureActor? actor, int thing) => _traps.ForMover(actor, thing);

            public UWTilePos RoamingEyeTile => _traps._session.Ports.Traps?.RoamingEyeTile ?? UWSpot.Nowhere.Tile;
        }
    }

    /// <summary>
    /// What one firing of the trap rules sees of the game: the session's world with this firing's presentation, who set it
    /// off and, for the rune of warding and the damage trap, the creature or thing that did; the pictures and the sounds
    /// through the port (IUWTrapPort).
    /// </summary>
    public sealed class UWSessionTrapHost : IUWTrapHost
    {
        private readonly UWGameSession _session;

        /// <summary>The world with this firing's presentation.</summary>
        private readonly IUWWorld _world;

        /// <summary>The talk goes through the first game's interaction.</summary>
        private readonly bool _throughChannel;

        /// <summary>The creature that set it off: its actor.</summary>
        private readonly UWCreatureActor? _triggeringActor;

        private readonly int _triggeringThing;

        /// <summary>Who set it off when the host was made for a setter rather than a creature or a thing (null: from those).</summary>
        private readonly UWTrapFiring? _firing;

        public UWSessionTrapHost(UWGameSession session, IUWWorld world, IUWPresentation presentation, bool throughChannel,
            UWCreatureActor? triggeringActor, int triggeringThing, UWTrapFiring? firing)
        {
            _session = session;
            _throughChannel = throughChannel;
            _triggeringActor = triggeringActor;
            _triggeringThing = triggeringThing;
            _firing = firing;
            _world = UWScopedWorld.With(world, presentation);
        }

        /// <summary>The front end's port, null without one.</summary>
        private IUWTrapPort? Port => _session.Ports.Traps;

        public IUWWorld World => _world;

        public UWTrapFiring Firing => _firing ?? new UWTrapFiring(_triggeringActor != null, _triggeringThing != 0, SetterSpot(),
            _triggeringActor != null ? _triggeringActor.Index : 0);

        /// <summary>The triggering creature's record spot (tile, fine x and y, zpos); Nowhere for a thing or the player.</summary>
        private UWSpot SetterSpot()
        {
            UWNpc? npc = _triggeringActor != null ? _triggeringActor.Npc : null;

            return npc != null ? new UWSpot(new UWTilePos(npc.RecordTileX, npc.RecordTileY), npc.FineX, npc.FineY, npc.ZPos)
                : UWSpot.Nowhere;
        }

        public bool AlwaysFireCreateObjectTraps => Port != null && Port.AlwaysFireCreateObjectTraps;

        // ------------------------------------------------- Switches and levers

        public void WallControlMoved(UWObject control)
        {
            Port?.WallControlMoved(control);
        }

        // ------------------------------------------------- The terrain change

        public void RebuildGeometry()
        {
            Port?.RebuildGeometry();
        }

        public void OnObjectHeightChanged(UWObject obj, int oldZPos)
        {
            Port?.ObjectHeightChanged(obj, oldZPos);
        }

        public void SpawnPendingObjectsInTile(int tileX, int tileY)
        {
            Port?.SpawnPendingObjectsInTile(tileX, tileY);
        }

        // ------------------------------------------------- The one who set it off

        /// <summary>A damage trap set off by a thing in flight: destroyed if the hit wears it out, untouched otherwise
        /// (through IUWWorldBlows.Damage).</summary>
        public void StrikeTriggeringThing(int damage)
        {
            if (_triggeringThing == 0)
                return;

            _world.Blows.Damage(UWDamageTarget.InFlight(_triggeringThing), UWBlow.Trap(damage, UWDamageTypes.Physical));
        }

        // ------------------------------------------------- Traps that are engine work

        /// <summary>A trap's missile on the core's values (UWTrapEffects): the flight from the spot
        /// (UWMissileWorld.LaunchFromSpot, nobody's), the game's sound at the spot when there is one.</summary>
        public bool LaunchMissile(UWObject from, UWTrapLaunch launch)
        {
            UWSessionMotion? motion = _session.World.Motion;
            UWMissileWorld? missiles = motion != null ? motion.Missiles : null;
            UWFlight? flight = missiles != null ? missiles.LaunchFromSpot(launch.ItemId, launch.TileX, launch.TileY,
                launch.XPos, launch.YPos, launch.ZPos, launch.Heading, launch.Pitch, launch.SpeedByte,
                launch.BaseDamage, launch.DamageType, launch.ImpactId) : null;

            if (flight == null)
                return false;

            if (launch.Sound >= 0)
                Port?.MissileSound(from, launch);

            return true;
        }

        public bool CastOnPlayer(int majorClass, int minorClass)
        {
            return _session.Casting.CastByClass(majorClass, minorClass);
        }

        public bool ShowVision(UWObject trap, int tileX, int tileY, Action ended)
        {
            return Port != null && Port.ShowVision(trap, tileX, tileY, ended);
        }

        /// <summary>The schedule host of the second game's session (UWSessionSchedulesUw2.Host), null otherwise.</summary>
        public IUWScheduleHost? Schedules => _session.SchedulesUw2.Host();

        public void SleepByTrap(bool bedroll, bool bed)
        {
            _session.Sleep.Night(false, bedroll, bed);
        }

        // ------------------------------------------------- Through this firing's channel

        public bool BeginConversation(int slot)
        {
            return _throughChannel && _session.Talk.TryBegin(slot);
        }

        /// <summary>The first game talks only in a firing through its interaction; the second game's firings have no such
        /// channel, and a trap's talk opens all the same (the pit fighter speaks when the player runs from the fight).</summary>
        public bool TalkTo(UWObject npcData)
        {
            return (_throughChannel || _session.Game.Facts.Traps.MoverLinesToScroll) && _session.Talk.TryTalkTo(npcData);
        }

        public void FlagEndGame(int mode)
        {
            _session.FlagEndGame(mode);
        }
    }
}
