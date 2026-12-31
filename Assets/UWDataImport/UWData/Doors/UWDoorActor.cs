#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>What a door needs of the engine's side: the level in play, the traps it sets off and the doorway test of
    /// the motion core.</summary>
    public interface IUWDoorHost
    {
        /// <summary>The level in play: the lock's master list, the capture.</summary>
        UWLevel? Level { get; }

        UWGameSession Session { get; }

        /// <summary>The second game's door trap at a use (SetOff by the mode's kind, at the door's tile).</summary>
        void CheckDoorTrap(UWObject door, int mode, UWTrapRules.Setter setter);

        /// <summary>The first game's an_open trigger (UWTrapRules.TryFireOpenTrigger).</summary>
        void FireOpenTrigger(UWObject door, UWTrapRules.Setter opener);

        /// <summary>check_door: the closed door would not fit where it stands (UWMobileWorld.ClosedDoorBlocked).</summary>
        bool ClosedDoorBlocked(UWObject door);
    }

    /// <summary>
    /// A DOOR OR A PORTCULLIS OF THE LEVEL IN PLAY: its object, the leaf's motion (UWDoorMotion), its lock, its body
    /// (UWBodies) and the original's ways to move it. The Unity component UWDoor is its view. Made by the level build
    /// with the door's views and kept by the session world (UWDoorActors).
    ///
    /// The lock is resolved ONCE; every change of the door - leaf, lock, hit points - goes into the level data through
    /// the ONE WriteStateToData (the write-through rule: everything game-visible goes into the data the moment it
    /// changes, not at the save); and everyone who operates a door - the player, a creature, the door trap, gronk_door,
    /// the blow that breaks it, the night - calls Toggle, Open, Close, ReplaceLock or BurstOpen; what the
    /// original would do is decided in UWLevelDoor, as which the rules reach it through IUWWorld.Doors.
    /// </summary>
    public sealed class UWDoorActor : UWLevelDoor
    {
        private readonly IUWDoorHost? _host;

        private UWLockState? _lock;

        private bool _writing;

        /// <summary>Made at the level build: the body's blows wired (burst open, the condition written, the spike first,
        /// a broken door stays a door), then the leaf begun where the data has it - open by its id (0x148-0x14F).</summary>
        public UWDoorActor(UWObject data, UWDoorMotion motion, UWBody? body, IUWDoorHost? host) : base(data)
        {
            Motion = motion;
            Body = body;
            _host = host;

            if (Body != null)
            {
                Body.Destroyed += broken => BurstOpen();
                Body.Damaged += hit => WriteStateToData();
                Body.TakesBlowFirst = (damage, damageType) => TryDamageSpike(damage);

                // A BROKEN DOOR STAYS A DOOR: a closed broken door bursts open at the next blow, and it can still be spiked (see
                // UWBody.TakesBlowsWhenBroken).
                Body.TakesBlowsWhenBroken = true;
            }

            // THE DATA FOLLOWS THE LEAF: the motion core reads the door from the level data - an open door's object is lifted
            // 24 above the floor and is no obstacle, a closed one stands in the way - so every state change goes into the
            // object at once.
            Motion.ClosedChanged += WriteStateToData;
            Motion.Begin(data != null && UWObjectIds.IsOpenDoor(data.ID));
        }

        /// <summary>The session world's doors that keep it (UWDoorActors.Add); null on its own.</summary>
        public UWDoorActors? Registry { get; internal set; }

        /// <summary>quick_time of the second game (IUWDoors.Quiet): its views play no sound now.</summary>
        public bool IsQuiet => Registry != null && Registry.Quiet;

        /// <summary>The leaf's motion; its views show it.</summary>
        public UWDoorMotion Motion { get; }

        /// <summary>Its body (the session world's, UWBodies): a door's condition is its quality.</summary>
        public UWBody? Body { get; }

        /// <summary>The engine-free lock state, resolved from the level's master list on first use; never null.</summary>
        public override UWLockState LockState => EnsureLock();

        private UWLockState EnsureLock()
        {
            if (_lock != null && _lock.IsResolved)
                return _lock;

            if (_lock == null)
            {
                _lock = new UWLockState();
                _lock.Changed += WriteStateToData;
            }

            _lock.EnsureResolved(Data);

            return _lock;
        }

        public bool HasLock => LockState.HasLock;

        public int LockId => LockState.LockId;

        public override bool IsClosed => Motion.IsClosed;

        public override bool IsMoving => Motion.IsMoving;

        public override bool IsHeadingClosed => Motion.IsHeadingClosed;

        /// <summary>
        /// Sets the leaf in motion, whatever the lock says: a closed door opens, an open one closes, a swing is turned
        /// round - the same entry point a click uses. Whether the door is to move at all is the caller's question (AnswerUse, Open, Close, AnswerTrap, Gronk).
        ///
        /// A door opened FROM REST loses its spike bit and offers its own trigger chain the open event, whoever opened it
        /// (OpenDoor in USEITEMS.C: the trap, gronk_door and the breaking blow go through it as the player and the
        /// creatures do; a swing turned round fires nothing). Whether the trigger takes it depends on the opener
        /// (UWTrapRules.MaySetOff). An an_open trigger hangs in the door's chain and fires only on OPENING, so the
        /// decision is taken before the leaf moves.
        ///
        /// THE SECOND GAME'S DOOR TRIGGERS (OpenDoor, CloseDoor, changeDoor - uw2 obj/USEITEMS.C): opening sets off the
        /// door's chain with mode 8, closing with 9, by whoever moved it; a door turned round in its swing does so by its
        /// new way, as by nobody. The mode is the game's (IUWTrapVariant.DoorTriggerMode; the first game's doors set off
        /// nothing).
        /// </summary>
        public override void Toggle(UWTrapRules.Setter opener)
        {
            bool opensFromRest = Motion.IsClosed;
            bool wasMoving = Motion.IsMoving;
            bool wasHeadingClosed = Motion.IsHeadingClosed;

            Motion.Use();

            IUWDoorHost host = _host ?? throw new InvalidOperationException("A door in use needs its host.");
            int mode = host.Session.Game.Traps.DoorTriggerMode(wasHeadingClosed);

            if (mode >= 0 && Data != null)
                host.CheckDoorTrap(Data, mode, wasMoving ? UWTrapRules.Setter.Thing : opener);

            if (!opensFromRest)
                return;

            Record?.ClearSpike();

            if (!host.Session.Game.Facts.Traps.OpenTriggerOnDoorOpen)
                return;

            if (Data != null)
                host.FireOpenTrigger(Data, opener);
        }

        public void Unlock()
        {
            LockState.Unlock();
        }

        public void RemoveLock()
        {
            LockState.RemoveLock();
        }

        /// <summary>
        /// The door trap's lock side (AnswerTrap): the lock on the door is taken off and a copy of the template
        /// the trap links to is put on - the same lock however often it fires, so a repeated close trap does not turn it
        /// into locked, unlocked, locked. Without a template the door is lockless afterwards.
        /// </summary>
        public override void ReplaceLock(UWObject? template)
        {
            UWLockState lockState = LockState;

            if (lockState.HasLock)
                lockState.RemoveLock();

            lockState.ApplyLock(template);
        }

        /// <summary>
        /// A door broken by damage (remove_object in combat/DAMAGE.C, the door branch): a closed one springs open -
        /// OpenDoor, with the open event and the spike bit off -, and every lock goes, open or closed; the door itself stays
        /// (its debris is "leave it"). A broken door opens by itself and is no longer locked afterwards.
        /// </summary>
        public void BurstOpen()
        {
            // damage_object passes the attacker to OpenDoor; the body does not keep it. Every open trigger of UW1 answers
            // the player and a thing alike (UWTrapRules.TryFireOpenTrigger), so only a creature breaking such a door would
            // differ.
            if (IsClosed)
                Toggle(UWTrapRules.Setter.Thing);

            RemoveLock();
        }

        /// <summary>
        /// Takes durability off the spike of a spiked, closed door (UWDoorRecord.TryDamageSpike). True if the blow
        /// is used up by that - then the door itself takes nothing. Every blow on the door's body passes here first
        /// (UWBody.TakesBlowFirst), so a creature's bash, a missile, a blast and a spell meet the spike as the player's melee
        /// does (damage_object in DAMAGE.C redirects the damage on a closed spiked door to the spike's strength), after the
        /// quality class shift and never from a protected or class 3 door.
        /// </summary>
        public bool TryDamageSpike(int damage)
        {
            return Record != null && Record.TryDamageSpike(IsClosed, damage);
        }

        /// <summary>check_door for the closing leaf: the closed door would not fit where it stands.</summary>
        public bool ClosedLeafBlocked()
        {
            return Data != null && _host != null && _host.ClosedDoorBlocked(Data);
        }

        /// <summary>One step of the door clock: the leaf's next frame, blocked by anything check_door finds in the doorway -
        /// the player among it, as one of the world's bodies (UWMobileWorld.ClosedDoorBlocked).</summary>
        public void Step()
        {
            Motion.Step(ClosedLeafBlocked);
        }

        /// <summary>
        /// THE DATA FOLLOWS THE DOOR: the open state (once the leaf has begun; before, the data's own), the condition from
        /// the hit points and the lock (UWDoorRecord). Raised by the leaf on every change of
        /// IsClosed, by the lock on every change, by every blow, and by the world's capture (UWWorldCapture.CaptureLevel) before a save or a level change. The
        /// capture itself locks and unlocks the state while it copies a trap's template, hence the guard.
        /// </summary>
        public void WriteStateToData()
        {
            if (_writing || Data == null || Record == null)
                return;

            UWLockState lockState = EnsureLock();

            _writing = true;

            try
            {
                if (Motion.HasBegun)
                    Record.SetOpen(!Motion.IsClosed);

                // The condition of a door is its quality (UWObjectDamageRules.KeepWear, every thing's rule).
                if (Body != null)
                    UWObjectDamageRules.KeepWear(Data, Body.Health.CurrentHealth, Body.Health.InitialHealth);

                Record.KeepLock(lockState);
            }
            finally
            {
                _writing = false;
            }
        }
    }

    /// <summary>
    /// THE DOORS OF THE LEVEL IN PLAY: every door actor the level build made, in that order, and the one of a door
    /// object - IUWDoors. Emptied with every level build.
    ///
    /// THE DOOR CLOCK: the original steps every moving door at once, on one grid of GAME_TIME, once per 0x40 units
    /// (check_physics, UnderworldExhumed uw1 motion/PLAYMOVE.C:324-357). The engine passes the world's time (Advance; a
    /// held clock passes none - a conversation, the options, a prompt, a menu); every 0x40 PIT ticks crossed is one step
    /// of every moving door, in the build's order, and the pictures glide in between. The time comes in fine ticks from
    /// the session's clock (UWSessionClock.FrameFineTicks), so the glide is even at any frame rate.
    /// </summary>
    public sealed class UWDoorActors : IUWDoors
    {
        private readonly List<UWLevelDoor> _all = new List<UWLevelDoor>();

        private readonly List<UWDoorActor> _actors = new List<UWDoorActor>();

        /// <summary>The PIT ticks since the door clock's last step, 0 to 0x40.</summary>
        private double _phase;

        public IReadOnlyList<UWLevelDoor> All => _all;

        public bool Quiet { get; set; }

        /// <summary>The PIT ticks since the last step (for the checks).</summary>
        public double Phase => _phase;

        /// <summary>Every fine tick handed in so far (Advance) - for a check against the clock.</summary>
        public long Fed { get; private set; }

        public void Add(UWDoorActor door)
        {
            _all.Add(door);
            _actors.Add(door);
            door.Registry = this;
        }

        /// <summary>The world's time passes by fineTicks (256 to a PIT tick): a step of every moving door at every 0x40
        /// PIT ticks crossed, the pictures gliding up to each.</summary>
        public void Advance(int fineTicks)
        {
            if (fineTicks <= 0)
                return;

            Fed += fineTicks;

            double left = fineTicks / (double)UWMotionParams.FineTicksPerTick;

            while (left > 0d)
            {
                double take = Math.Min(left, UWDoorMotion.StepPitTicks - _phase);

                for (int at = 0; at < _actors.Count; at++)
                    _actors[at].Motion.Glide(take);

                left -= take;
                _phase += take;

                if (_phase >= UWDoorMotion.StepPitTicks)
                {
                    _phase = 0d;
                    StepAll();
                }
            }
        }

        public void RunFrames(int frames)
        {
            for (int frame = 0; frame < frames; frame++)
                StepAll();

            for (int at = 0; at < _actors.Count; at++)
                _actors[at].Motion.ShowAtFrame();
        }

        /// <summary>update_animobj(1): every moving door one step, over a copy (a door that shuts writes into the data).</summary>
        private void StepAll()
        {
            UWDoorActor[] actors = _actors.ToArray();

            for (int at = 0; at < actors.Length; at++)
                if (actors[at].Motion.IsMoving)
                    actors[at].Step();
        }

        /// <summary>The bodies and the host the door actors are made with (kept by BuildFrom for the doors placed later).</summary>
        private UWBodies? _bodies;

        private IUWDoorHost? _host;

        /// <summary>
        /// THE LEVEL BUILD MAKES THE DOORS: the list is emptied and every door, secret door and portcullis object of the
        /// level gets its actor, in the build's walk (the tiles row by row, the solid ones left out, each tile's list in
        /// order - the order the spawner draws them in), its body the session's (UWBodies), before any picture. The
        /// pictures bind to them (ActorOf). A door the spawner draws no picture for has an actor all the same. Returns how
        /// many.
        /// </summary>
        public int BuildFrom(UWLevel level, UWBodies bodies, IUWDoorHost host)
        {
            Clear();

            _bodies = bodies;
            _host = host;

            for (int y = 0; y < UWWorldScale.TilesPerAxis; y++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                        continue;

                    foreach (UWObject obj in tile.ObjectsInTile)
                        Arrive(obj, level);
                }
            }

            return _actors.Count;
        }

        /// <summary>A door object came into the level (the build, UWWorldEdit's placing): its actor, unless it has one. Null for
        /// an object that is no door.</summary>
        public UWDoorActor? Arrive(UWObject obj, UWLevel? level)
        {
            if (obj == null || obj.GetCategory() != UWObject.ObjectCategoryEnum.Doors)
                return null;

            UWDoorActor? actor = ActorOf(obj);

            if (actor != null)
                return actor;

            UWDoorMotion motion = UWObjectIds.IsPortcullis(obj.ID) ? UWDoorMotion.Portcullis() : UWDoorMotion.Door();

            actor = new UWDoorActor(obj, motion, _bodies != null ? _bodies.Of(obj, null, level) : null, _host);
            Add(actor);

            return actor;
        }

        /// <summary>The actor of this door object; null when it has none.</summary>
        public UWDoorActor? ActorOf(UWObject doorData)
        {
            if (doorData == null)
                return null;

            for (int at = 0; at < _actors.Count; at++)
                if (_actors[at].Data == doorData)
                    return _actors[at];

            return null;
        }

        /// <summary>The door of this door object; null when it has none.</summary>
        public UWLevelDoor? Find(UWObject doorData)
        {
            for (int at = 0; at < _all.Count; at++)
                if (_all[at].Data == doorData)
                    return _all[at];

            return null;
        }

        /// <summary>With every level build. The clock's grid goes on.</summary>
        public void Clear()
        {
            foreach (UWDoorActor door in _actors)
                door.Registry = null;

            _all.Clear();
            _actors.Clear();
            Quiet = false;
        }
    }
}
