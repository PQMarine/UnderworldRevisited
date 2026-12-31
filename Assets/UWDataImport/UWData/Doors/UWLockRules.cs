#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Lockpick, key and the Unlock spell on a lock - a door's (UWLockState) or the one in the
    /// chain of a barrel or chest (a lock object). Engine-free; the door component, the sound and the
    /// inventory are the callers'.
    ///
    /// ONE ROUTINE DECIDES ALL OF THEM in the original, UnlockDoor_seg040_352B_1D3B (with its callers
    /// PickLock_seg040_498, UseKey_seg040_51D, the Unlock spell and
    /// the creatures' door opening in segment 6). It takes a KEY as the key's id (owner & 0x3F) and
    /// a PICK as MINUS the skill: the player passes his Picklock skill, the Unlock spell 45, a
    /// creature byte 0x2E of its row. See Unlock.
    /// </summary>
    public sealed class UWLockRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.LockRules).</summary>
        public UWLockRules(UWGameSession session)
        {
            _session = session;
        }

        // Numbers in string block 1, in OUR numbering.
        private const int LockpickFailedMessage = 121;

        private const int LockpickSucceededMessage = 122;

        public const int NotLockedMessage = 123;

        private const int NoLockMessage = 4;

        /// <summary>"The key does not fit." - UseKey prints this line plus the outcome
        /// (Outcome.Failed 0 to Outcome.NotLocked 4, "That is already open.").</summary>
        public const int FirstKeyMessage = 3;

        private const int SpellUnlocksMessage = 271;

        private const int SpellNoEffectMessage = UWStringIds.SpellNoEffectMessage;

        /// <summary>This difficulty is never picked.</summary>
        internal const int UnpickableLockDifficulty = 0xF;

        /// <summary>This difficulty needs a skill of at least HardLockSkill.</summary>
        internal const int HardLockDifficulty = 0xE;

        internal const int HardLockSkill = 0x1F;

        /// <summary>The skill the Unlock spell picks with (it passes 0xFFD3).</summary>
        public const int UnlockSpellSkill = 45;

        /// <summary>What UnlockDoor returns.</summary>
        public enum Outcome
        {
            /// <summary>The key does not fit, the pick failed, or nothing to do.</summary>
            Failed = 0,

            NoLock = 1,

            /// <summary>The key locked the lock.</summary>
            Locked = 2,

            Unlocked = 3,

            /// <summary>Not locked (pick), or the door or container is open (key).</summary>
            NotLocked = 4,

            /// <summary>The second game's checkLock only: the pick's roll was a critical failure (skill_check's -1).</summary>
            Fumbled = 5
        }

        /// <summary>The outcome of a lockpick attempt.</summary>
        public struct PickResult
        {
            /// <summary>A line of string block 1.</summary>
            public int MessageIndex;

            /// <summary>The lock sprang open. The door does NOT open with it.</summary>
            public bool Unlocked;

            /// <summary>The second game's fumble: the pick breaks and is used up (UseLockpickOn's using_punt).</summary>
            public bool Broke;
        }

        /// <summary>
        /// UnlockDoor. keyOrMinusSkill is a key id (above 0) or minus a picking skill.
        ///
        /// NO LOCK: 1. A LOCKED LOCK: a pick fails on difficulty 15, on 14 below a skill of 31,
        /// otherwise it needs a success of skill against three times the difficulty (the lock
        /// object's zpos); a key must equal the lock's id, and a lock of id 0 takes no key. On
        /// success 3 - and a lock without its keep bit (UWObjectMechanics.IsLockKeptWhenOpened)
        /// leaves the door or container for good: 3 of the 84 locks in the nine levels (the chest
        /// on level 1 at 3/50, the door on level 3 at 15/26, the chest on level 4 at 19/20).
        /// AN UNLOCKED LOCK: a pick gets 4; a key gets 4 on an open door or container, locks a
        /// fitting lock (2) and fails otherwise.
        ///
        /// NOT BUILT: before the lock goes, the original fires the target's linked trigger with
        /// event 6 (TriggerObjectLink) - which trigger answers event 6 is not read.
        /// </summary>
        public Outcome Unlock(UWLockState? doorLock, UWObject? container, UWObject? containerLock,
            bool targetIsOpen, int keyOrMinusSkill, IUWObjectVariant? pickRules = null)
        {
            if ((doorLock == null || !doorLock.HasLock) && containerLock == null)
                return Outcome.NoLock;

            UWObject? lockObject = doorLock != null ? doorLock.LockObject : containerLock;
            bool locked = doorLock != null ? doorLock.IsLocked : containerLock != null && UWObjectMechanics.IsLockLocked(containerLock);
            int lockId = lockObject != null ? lockObject.Quantity & 0x1FF : 0;

            if (!locked)
            {
                if (keyOrMinusSkill <= 0 || targetIsOpen)
                    return Outcome.NotLocked;

                if (lockId != keyOrMinusSkill)
                    return Outcome.Failed;

                if (doorLock != null)
                    doorLock.Lock();
                else
                    UWObjectMechanics.SetLockLocked(containerLock, true);

                return Outcome.Locked;
            }

            if (keyOrMinusSkill < 0)
            {
                int skill = -keyOrMinusSkill;
                int difficulty = lockObject != null ? lockObject.ZPos : 0;

                // WHOSE PICK: pickRules' - the second game's checkLock for its player's lockpick, the spell and the door hack
                // (IUWObjectVariant.PickLock) - or, without one, the plain pick of lock_pick_check, which a creature's brain uses
                // in both games.
                Outcome? refused = pickRules != null ? pickRules.PickLock(_session, skill, difficulty) : PlainPick(skill, difficulty);

                if (refused.HasValue)
                    return refused.Value;
            }
            else if (keyOrMinusSkill == 0 || lockId == 0 || lockId != keyOrMinusSkill)
            {
                return Outcome.Failed;
            }

            bool keep = UWObjectMechanics.IsLockKeptWhenOpened(lockObject);

            if (doorLock != null)
            {
                if (keep)
                    doorLock.Unlock();
                else
                    doorLock.RemoveLock();
            }
            else if (keep)
            {
                UWObjectMechanics.SetLockLocked(containerLock, false);
            }
            else if (container != null && containerLock != null)
            {
                container.Contents.Remove(containerLock);
            }

            return Outcome.Unlocked;
        }

        /// <summary>The lock object among what a thing holds, or null. checkLock (UnderworldExhumed obj/USEITEMS.C) looks
        /// into any thing's chain, carried or not.</summary>
        public static UWObject? FindLock(UWObject obj)
        {
            if (obj == null)
                return null;

            foreach (UWObject item in obj.Contents)
                if (item != null && item.ID == UWObjectMechanics.LockObjectId)
                    return item;

            return null;
        }

        /// <summary>
        /// Pick a lock (PickLock_seg040_498): Unlock with minus the skill, then the line - failed,
        /// no lock, not locked, or on success the lockpick sound (the caller) and "You succeed in
        /// picking the lock.". The pick is never lost.
        /// </summary>
        public PickResult PickLock(UWLockState? doorLock, UWObject? container, UWObject? containerLock,
            int picklockSkill)
        {
            Outcome outcome = Unlock(doorLock, container, containerLock, false, -picklockSkill);

            PickResult result = new PickResult { Unlocked = outcome == Outcome.Unlocked };

            switch (outcome)
            {
                case Outcome.NoLock: result.MessageIndex = NoLockMessage; break;
                case Outcome.NotLocked: result.MessageIndex = NotLockedMessage; break;
                case Outcome.Unlocked: result.MessageIndex = LockpickSucceededMessage; break;
                default: result.MessageIndex = LockpickFailedMessage; break;
            }

            return result;
        }

        /// <summary>The first game's pick (lock_pick_check, USEITEMS.C): the hard lock wants 0x1F, the unpickable none, then the
        /// skill roll (the session game's PickRoll, as the pick always asked); null when the lock opens.</summary>
        public Outcome? PlainPick(int skill, int difficulty)
        {
            if ((difficulty == HardLockDifficulty && skill < HardLockSkill) || difficulty == UnpickableLockDifficulty)
                return Outcome.Failed;

            if (!UWSkillCheck.IsSuccess(_session.Game.Objects.PickRoll(_session, skill, difficulty)))
                return Outcome.Failed;

            return null;
        }

        /// <summary>
        /// checkLock's "open" for a key (uw1 obj/USEITEMS.C:1015-1017, uw2 obj/OBJUSE.C): an open door (index 8 and up) or an
        /// open container (index below 0xC with the odd id) answers "That is already open." when the lock is unlocked. Both
        /// games ask it.
        /// </summary>
        public static bool IsOpenForKey(UWObject target)
        {
            int objectClass = target.ID & 0x1F0;
            int index = target.ID & 0xF;

            return (objectClass == DoorClass && index >= 8) || (objectClass == ContainerClass && index < 0xC && (target.ID & 1) != 0);
        }

        private const int DoorClass = 0x140;

        private const int ContainerClass = 0x80;

        /// <summary>
        /// A key on a lock (UseKey_seg040_51D): unlocks a locked lock, locks an unlocked one, and
        /// never opens the door. The line is "The key does not fit." plus the outcome. Returns -1
        /// when the item is no key.
        /// </summary>
        public int ToggleWithKey(UWLockState? doorLock, UWObject? container, UWObject? containerLock,
            bool targetIsOpen, UWObject key)
        {
            if (key.GetCategory() != UWObject.ObjectCategoryEnum.KeysLockpickLock)
                return -1;

            // UseKeyOn of the second game is the same: checkLock with the key's owner, game_sprint(result + 2) - its lines
            // stand where the first game's do (ours 3 to 7).
            return FirstKeyMessage + (int)Unlock(doorLock, container, containerLock, targetIsOpen,
                UWObjectMechanics.GetKeyId(key));
        }

        /// <summary>The Unlock spell: Unlock with a pick of skill 45, then "The spell unlocks the
        /// lock." or "The spell has no discernable effect.".</summary>
        public int CastUnlock(UWLockState? doorLock, UWObject? container, UWObject? containerLock)
        {
            return Unlock(doorLock, container, containerLock, false, -UnlockSpellSkill) == Outcome.Unlocked
                ? SpellUnlocksMessage : SpellNoEffectMessage;
        }

        /// <summary>
        /// The lock an Open spell on a thing works on: a door's own lock state for a door of the level, the lock
        /// object in the thing's chain otherwise (a carried thing's too). Sets exactly one of the outs, or neither.
        /// </summary>
        public void FindLockOf(UWObject? target, bool carried, out UWLockState? doorLock, out UWObject? containerLock)
        {
            UWLevelDoor? door = target != null && !carried ? _session.World.Doors.Find(target) : null;

            doorLock = door?.LockState;
            containerLock = door == null && target != null ? FindLock(target) : null;
        }
    }
}
