#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A DOOR'S RECORD IN THE LEVEL DATA and what is written into it: open or closed, its spike, its lock, its wear, the
    /// end of a motion the level came with. A view on the object and nothing more; the door in play (UWDoorActor) keeps
    /// one, and a door without a body - one in a wall square - has only this.
    /// </summary>
    public sealed class UWDoorRecord
    {
        /// <summary>This much higher stands an open door than a closed one (OpenDoor adds 0x18 to the zpos, CloseDoor
        /// takes it off). The original's data confirms it without exception: on about 800 doors every open one stands 24
        /// above the floor of its tile, almost every closed one exactly on it - portcullises included.</summary>
        public const int OpenRaise = 24;

        /// <summary>The moving door: a door or portcullis while its leaf moves in the original (moveDoor).</summary>
        public const int MovingDoorId = 0x1CF;

        /// <summary>A moving portcullis rises or sinks this much a frame (do_animobj, animation kind 4).</summary>
        public const int PortcullisFrameRise = 6;

        /// <summary>An open door's id is its closed one's plus this.</summary>
        private const int DoorOpenOffset = UWObjectIds.FirstOpenDoor - UWObjectIds.FirstClosedDoor;

        /// <summary>
        /// The flags of a door per state, namely ALL FOUR BITS 9 to 12 of the first word. Measured on
        /// about 800 doors from nine LEV.ARK files, without exception: closed 0, open 13,
        /// open portcullis 12.
        ///
        /// For doors bit 12 is NOT an enchantment but part of the state. Writing only the lower three
        /// bits and leaving bit 12 as it was would give a door closed in our game the value 8 - in
        /// the original it then snapped open and shut several times without animation when opened and
        /// afterwards sat in the floor.
        /// </summary>
        private const int OpenDoorFlags = 13;

        private const int OpenPortcullisFlags = 12;

        private const int ClosedDoorFlags = 0;

        private const int DoorFlagsMask = 0xF;

        /// <summary>Locked bit of the lock object (see UWObjectMechanics.IsLockLocked).</summary>
        private const int LockedFlag = 0x1;

        private const int MaxZPos = 127;

        private readonly UWObject _door;

        public UWDoorRecord(UWObject door)
        {
            _door = door ?? throw new ArgumentNullException(nameof(door));
        }

        /// <summary>Closed by its id (0x140-0x147).</summary>
        public bool IsClosed => UWObjectIds.IsClosedDoor(_door.ID);

        /// <summary>THE HEIGHT A DOOR IS DRAWN AT (for example the door on the bridge in the second game's Ethereal Void,
        /// level 67 13/15): its own zpos, less OpenRaise while its state bits (UWObject.Flags bits 0-2, ID_FLAGS 0x1E00 bits
        /// 9-11) are set - RenderDoor_seg032_2DCA_C56 takes the object's zpos (dseg 34FC, set by the object loop from word
        /// 1) and subtracts 0xC0 (24 in eighths) then. Standing every door on its tile's floor would be the same for all
        /// doors of both games but the Void's two (zpos 96 over the floor 64) and the first game's secret door on level 4
        /// 12/51 (zpos 96 at the step up to 12/50, floor 88).</summary>
        public int DrawnZPos => Math.Max(0, _door.ZPos - ((_door.Flags & 7) != 0 ? OpenRaise : 0));

        /// <summary>The leaf's state into the record: the id, the state flags and the height. Nothing when it is there already.</summary>
        public void SetOpen(bool open)
        {
            if (!UWObjectIds.IsDoor(_door.ID) || open == !IsClosed)
                return;

            _door.ID = (ushort)(_door.ID + (open ? DoorOpenOffset : -DoorOpenOffset));

            int flags = open
                ? (_door.ID == UWObjectIds.OpenPortcullis ? OpenPortcullisFlags : OpenDoorFlags)
                : ClosedDoorFlags;

            _door.Flags = (ushort)((_door.Flags & ~DoorFlagsMask) | flags);

            // An open door stands 24 higher than a closed one (see OpenDoor_seg040_352B_21E6 in UWConversationSession: it adds
            // 0x18 to the zpos, CloseDoor takes it off). Without this, the original would show a
            // door closed in our game as a leaf in the air above the doorway - and the lifted object is what
            // makes an open door passable: its collision record sits above every mover's
            // head. The movers write the state here the moment it changes (DoorMover,
            // PortcullisMover), not only at the save.
            //
            // THE PORTCULLIS TOO: a portcullis opened by a conversation
            // could otherwise not be passed, one worked by a switch could always be passed, closed or
            // not. OpenDoor itself skips the 0x18 for id low bits 6, but
            // only because the original turns the door into an ANIMO (id 0x1CF,
            // seg040_352B_20CD, ProbablyCreateAnimo type 4 for the portcullis, 5 for a door)
            // whose animation RAISES the grate by the same 0x18 over its frames, and the
            // animo has no height, so the doorway is free while it moves. The level data
            // says the same: every open portcullis of the levels sits 24 above its floor
            // (level 1 tile 9/35: floor 96, grate 120), every closed one on the floor. So the
            // end state is one rule for both kinds.
            _door.ZPos = Math.Clamp(_door.ZPos + (open ? OpenRaise : -OpenRaise), 0, MaxZPos);
        }

        // ------------------------------------------------- The spike

        /// <summary>Its spike bit is set (UWObjectMechanics.IsDoorSpiked).</summary>
        public bool IsSpiked => UWObjectMechanics.IsDoorSpiked(_door);

        /// <summary>A fresh spike goes in: the owner field carries it from now on (UWObjectMechanics.FreshDoorSpikeOwner).</summary>
        public void TakeSpike()
        {
            _door.Owner = UWObjectMechanics.FreshDoorSpikeOwner;
        }

        /// <summary>OpenDoor takes the spike bit off a door it opens from rest (owner &amp; 0xFFFE;
        /// the strength bits above it are left as they are, a fresh spike overwrites them anyway).</summary>
        public void ClearSpike()
        {
            _door.Owner = (ushort)(_door.Owner & 0xFFFE);
        }

        /// <summary>
        /// Takes durability off the spike of a spiked, closed door. Returns true if the strike
        /// is used up by that - then the door itself takes nothing. damage_object
        /// (UnderworldExhumed combat/DAMAGE.C) sends the damage of a closed door 0x140-0x147 whose
        /// owner bit 0 is set to the spike while its strength (owner &gt;&gt; 1) is above 0. damage
        /// is what is left AFTER the quality class shift (UWDamageable). A spike worn to 0 keeps the bit and takes
        /// nothing: the blow goes to the door. closed is the leaf's state, which the door in play knows better than the
        /// record.
        /// </summary>
        public bool TryDamageSpike(bool closed, int damage)
        {
            int strength = UWObjectMechanics.GetDoorSpikeStrength(_door);

            if (!closed || !IsSpiked || strength <= 0)
                return false;

            UWObjectMechanics.SetDoorSpikeStrength(_door, strength - damage);

            return true;
        }

        // ------------------------------------------------- The lock

        /// <summary>
        /// The lock hangs on the door as an object (its special link). As long as nobody has asked
        /// for it, it is untouched and stays as it is in the data.
        /// </summary>
        public void KeepLock(UWLockState lockState)
        {
            if (lockState == null || !lockState.IsResolved)
                return;

            if (!lockState.HasLock)
            {
                // Smashed or removed by the door trap: the lock disappears from the door's chain and
                // thus from the level (the reference: door.cs likewise unlinks it when breaking).
                TakeLocksOff();

                return;
            }

            UWObject? lockObject = lockState.LockObject;

            if (lockObject == null)
                return;

            if (!_door.Contents.Contains(lockObject))
            {
                // Created by the door trap from a template. The template hangs on the trap and stays
                // there; the door gets a copy, as in the reference (a_door_trap, UW2 branch).
                bool locked = lockState.IsLocked;

                UWObject copy = UWObject.Clone(lockObject);
                copy.Link = 0;

                TakeLocksOff();
                _door.Contents.Insert(0, copy);

                lockState.ApplyLock(copy);

                if (locked)
                    lockState.Lock();
                else
                    lockState.Unlock();

                lockObject = copy;
            }

            lockObject.Flags = (ushort)((lockObject.Flags & ~LockedFlag) | (lockState.IsLocked ? LockedFlag : 0));
        }

        /// <summary>Every lock out of the door's chain (remove_lock with all).</summary>
        private void TakeLocksOff()
        {
            _door.Contents.RemoveAll(item => item != null && item.ID == UWObjectMechanics.LockObjectId);
        }

        // ------------------------------------------------- The wear

        /// <summary>
        /// DAMAGE_OBJECT ON THE RECORD OF A DOOR WITHOUT A BODY (UnderworldExhumed combat/DAMAGE.C): a door in a wall
        /// square, for which the spawner builds no picture and so no UWDamageable. A blast reaches it (damage_square has no
        /// tile test); LEV.ARK has eight such doors without the protection bit, five secret doors of level 7 among them.
        /// damage_object's order: bit 13 or class 3 take nothing (UWObjectDamageRules.ShrugsOff), the damage is halved once
        /// per class, nothing left takes nothing, a closed door's spike (owner bit 0, strength above 0) takes the blow
        /// (TryDamageSpike), else the quality goes down. damage has been through the resistances.
        /// True when the door broke - BurstOpen follows.
        /// </summary>
        public bool Wear(UWObjectDamageRules rules, int damage, int qualityClass)
        {
            if (rules.ShrugsOff(rules.IsProtected(_door), qualityClass))
                return false;

            int scaledDamage = damage >> qualityClass;

            if (scaledDamage <= 0 || TryDamageSpike(IsClosed, scaledDamage))
                return false;

            bool broken = rules.Wear(_door.Quality, scaledDamage, 0, false, out int quality);

            _door.Quality = (ushort)quality;

            return broken;
        }

        /// <summary>
        /// REMOVE_OBJECT ON THE BROKEN RECORD (DAMAGE.C), the data half of UWDoorActor.BurstOpen for a
        /// door without a body: a closed door opens (OpenDoor, USEITEMS.C: the spike bit off, then
        /// the end state of the swing, SetOpen), and every lock leaves its chain
        /// (remove_lock with all). OpenDoor's open event (checkTrap kind 7) is not fired: none of
        /// the bodiless doors of LEV.ARK has a chain (self-check WallSquares). Returns whether it
        /// opened, for the door's sound.
        /// </summary>
        public bool BurstOpen()
        {
            bool opens = IsClosed;

            if (opens)
            {
                ClearSpike();
                SetOpen(true);
            }

            if (!_door.HasQuantity)
                TakeLocksOff();

            return opens;
        }

        // ------------------------------------------------- The motion a level came with

        /// <summary>
        /// toast_animobj on a moving door after framesLeft more frames (do_animobj: a portcullis moves 6 a frame): its
        /// owner field holds the door's minor class (bits 4-5) and the door it was (bits 0-3), its flag bit 3 says closing.
        /// Closing it becomes the closed door, a door (not a portcullis, low bits 6) 0x18 lower; opening it becomes the open
        /// door. Owner 0, the state flags as the levels' doors carry them (SetOpen's).
        /// </summary>
        public void FinishMoving(int framesLeft)
        {
            if (_door.ID != MovingDoorId)
                return;

            int minor = (_door.Owner >> 4) & 3;
            int state = _door.Owner & 0xF;
            bool closing = (_door.Flags & 8) != 0;
            bool portcullis = (state & 7) == 6;
            int z = _door.ZPos;

            if (portcullis && framesLeft > 0)
                z += (closing ? -PortcullisFrameRise : PortcullisFrameRise) * framesLeft;

            if (closing)
            {
                state &= 7;

                if (!portcullis)
                    z -= OpenRaise;
            }
            else
                state |= 8;

            _door.ID = (ushort)(UWObjectIds.FirstClosedDoor + minor * 16 + state);
            _door.ZPos = Math.Clamp(z, 0, MaxZPos);
            _door.Owner = 0;
            _door.Flags = (ushort)(closing
                ? ClosedDoorFlags
                : (portcullis ? OpenPortcullisFlags : OpenDoorFlags));
        }
    }
}
