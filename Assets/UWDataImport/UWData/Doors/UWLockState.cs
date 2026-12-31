#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Runtime lock state of a door: whether it has a lock, whether that is locked, which key opens
    /// it and how hard it is to pick. Engine-free; UWDoor on the Unity side holds one per door GameObject.
    ///
    /// Resolved by EnsureResolved - once, when the door starts (UWDoorActor).
    /// </summary>
    public sealed class UWLockState
    {
        private bool _resolved;
        private UWObject? _lockObject;

        public bool HasLock { get; private set; }

        public bool IsLocked { get; private set; }

        /// <summary>Whether anyone has asked for the lock. Before that it is untouched and stays in
        /// the data as it was loaded - saving then leaves it alone.</summary>
        public bool IsResolved => _resolved;

        /// <summary>The lock object, for writing the locked bit back when saving.</summary>
        public UWObject? LockObject => _lockObject;

        public void EnsureResolved(UWObject doorData)
        {
            if (_resolved || doorData == null)
                return;

            _resolved = true;

            // THE LOCK IS FOUND IN THE CHAIN, not taken as its first object: checkLock in both games looks for it
            // (Obj_InList(link, 0, MAJOR_SPEC, 0, 0xF), uw1 and uw2 obj/USEITEMS.C, OBJUSE.C). Example: the second game's
            // portcullis on level 3, 45/56 has a door trap first and its lock behind it.
            _lockObject = UWLockRules.FindLock(doorData);
            HasLock = _lockObject != null;
            IsLocked = _lockObject != null && UWObjectMechanics.IsLockLocked(_lockObject);
        }

        /// <summary>The key id that fits, -1 without a lock.</summary>
        public int LockId => _lockObject != null ? UWObjectMechanics.GetLockId(_lockObject) : -1;

        /// <summary>
        /// How hard the lock is to pick - the height value of the lock object, which is not a
        /// height here. The reference checks the lockpicking skill against three times that
        /// (lockpick.UseOn).
        /// </summary>
        public int LockDifficulty => _lockObject != null ? _lockObject.ZPos : 0;

        /// <summary>Raised after every change of the lock (unlock, lock, remove, apply), so the
        /// host writes the state into the level data at once: everything game-visible goes into the
        /// data the moment it changes, not at the save.</summary>
        public event System.Action? Changed;

        public void Unlock()
        {
            IsLocked = false;
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            System.Action? changed = Changed;

            if (changed != null)
                changed();
        }

        /// <summary>The same key locks an unlocked door again.</summary>
        public void Lock()
        {
            IsLocked = true;
            RaiseChanged();
        }

        /// <summary>Removes the lock entirely, not just the locked state: per uw-formats.txt an
        /// a_door trap DELETES the associated a_lock. Afterwards the door has none and can be
        /// operated by hand permanently.</summary>
        public void RemoveLock()
        {
            _resolved = true;
            _lockObject = null;
            HasLock = false;
            IsLocked = false;
            RaiseChanged();
        }

        /// <summary>Counterpart to RemoveLock: attaches a lock based on the template the a_door
        /// trap points to. Without a template nothing happens - the door then stays lockless
        /// instead of inventing a lock without a key id.</summary>
        public void ApplyLock(UWObject? template)
        {
            if (template == null)
                return;

            _resolved = true;
            _lockObject = template;
            HasLock = true;
            IsLocked = UWObjectMechanics.IsLockLocked(template);
            RaiseChanged();
        }
    }
}
