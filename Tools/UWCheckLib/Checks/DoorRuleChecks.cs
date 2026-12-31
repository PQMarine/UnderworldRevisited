using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// UWLevelDoor and UWDoorRecord against UnderworldExhumed: UseRect and
        /// checkLock for the use, OpenDoor/CloseDoor/ToggleDoor for gronk_door and the a_door
        /// trap (TRAP_DOOR), DoClosingDoors for the night, remove_object for the breaking blow -
        /// and the lock resolution on the real level 1, which has several doors with a lock.
        /// </summary>
        private static void CheckDoorRules(DataImport data)
        {
            Check.Group("Doors (UWLevelDoor, UWDoorRecord: use, gronk_door, door trap, night, burst, the lock on level 1)");

            // Using a door (UseRect): the lock first, then the spike - for a creature only.
            Check.Int("use: an open door closes, whatever lock or spike",
                (int)RuleDoor(false, false, true, true).AnswerUse(false, false), (int)UWLevelDoor.UseOutcome.Toggle);
            Check.Int("use: a closed plain door opens",
                (int)RuleDoor(true, false, false, false).AnswerUse(true, false), (int)UWLevelDoor.UseOutcome.Toggle);
            Check.Int("use: a locked door refuses the player",
                (int)RuleDoor(true, false, false, true).AnswerUse(true, false), (int)UWLevelDoor.UseOutcome.Locked);
            Check.Int("use: ... and a creature",
                (int)RuleDoor(true, false, false, true).AnswerUse(false, true), (int)UWLevelDoor.UseOutcome.Locked);
            Check.Int("use: the modern scheme's key in the backpack unlocks and opens",
                (int)RuleDoor(true, false, false, true).AnswerUse(true, true), (int)UWLevelDoor.UseOutcome.UnlockAndOpen);
            Check.Int("use: a spiked door keeps a creature out",
                (int)RuleDoor(true, false, true, false).AnswerUse(false, false), (int)UWLevelDoor.UseOutcome.Spiked);
            Check.Int("use: ... not the player (UseRect: who == ThePlayer || !(owner & 1))",
                (int)RuleDoor(true, false, true, false).AnswerUse(true, false), (int)UWLevelDoor.UseOutcome.Toggle);
            Check.Int("use: a locked AND spiked door says locked first",
                (int)RuleDoor(true, false, true, true).AnswerUse(false, false), (int)UWLevelDoor.UseOutcome.Locked);

            // The three entry points decide on the heading.
            Check.Bool("open: acts on a closed door", Moves(true, false, door => door.Open(UWTrapRules.Setter.Player)), true);
            Check.Bool("open: turns a closing door round", Moves(true, true, door => door.Open(UWTrapRules.Setter.Player)), true);
            Check.Bool("open: leaves an open or opening door alone", Moves(false, false, door => door.Open(UWTrapRules.Setter.Player))
                || Moves(false, true, door => door.Open(UWTrapRules.Setter.Player)), false);
            Check.Bool("close: acts on an open door", Moves(false, false, door => door.Close()), true);
            Check.Bool("close: leaves a closed or closing door alone", Moves(true, false, door => door.Close())
                || Moves(true, true, door => door.Close()), false);
            Check.Bool("toggle: a door at rest always moves", RuleDoor(true, false).Gronk(UWConversationSession.GronkDoorToggle) && RuleDoor(false, false).Gronk(UWConversationSession.GronkDoorToggle), true);
            Check.Bool("toggle: an opening door is turned round (0x1CF counts as open)", RuleDoor(false, true).Gronk(UWConversationSession.GronkDoorToggle), true);
            Check.Bool("toggle: a closing door goes on closing", RuleDoor(true, true).Gronk(UWConversationSession.GronkDoorToggle), false);

            // gronk_door (B10: the talking door closes itself and opens again at once).
            Check.Bool("gronk: open on a door still swinging shut turns it round",
                RuleDoor(true, true).Gronk(UWConversationSession.GronkDoorOpen), true);
            Check.Bool("gronk: open on a door opening does nothing",
                RuleDoor(false, true).Gronk(UWConversationSession.GronkDoorOpen), false);
            Check.Bool("gronk: open on a closed door at rest",
                RuleDoor(true, false).Gronk(UWConversationSession.GronkDoorOpen), true);
            Check.Bool("gronk: close on a closing door does nothing",
                RuleDoor(true, true).Gronk(UWConversationSession.GronkDoorClose), false);
            Check.Bool("gronk: close on an open door at rest",
                RuleDoor(false, false).Gronk(UWConversationSession.GronkDoorClose), true);
            Check.Bool("gronk: toggle at rest",
                RuleDoor(false, false).Gronk(UWConversationSession.GronkDoorToggle), true);
            Check.Bool("gronk: toggle on a closing door goes on closing",
                RuleDoor(true, true).Gronk(UWConversationSession.GronkDoorToggle), false);
            Check.Bool("gronk: an unknown mode does nothing", RuleDoor(true, false).Gronk(7), false);

            // The a_door trap: at rest the lock is replaced and the quality decides; in motion the
            // lock stays and only a swing against the wish is turned round.
            UWLevelDoor.TrapOutcome trap = RuleDoor(true, false).AnswerTrap(UWObjectMechanics.DoorTrapOpenAction);

            Check.Bool("trap: open on a closed door at rest replaces the lock", trap.ReplaceLock, true);
            Check.Bool("trap: ... and opens it", trap.Toggle, true);
            Check.Bool("trap: open on an open door leaves the leaf",
                RuleDoor(false, false).AnswerTrap(UWObjectMechanics.DoorTrapOpenAction).Toggle, false);
            Check.Bool("trap: ... but still replaces the lock",
                RuleDoor(false, false).AnswerTrap(UWObjectMechanics.DoorTrapOpenAction).ReplaceLock, true);
            Check.Bool("trap: close on an open door closes it",
                RuleDoor(false, false).AnswerTrap(UWObjectMechanics.DoorTrapCloseAction).Toggle, true);
            Check.Bool("trap: close on a closed door leaves it",
                RuleDoor(true, false).AnswerTrap(UWObjectMechanics.DoorTrapCloseAction).Toggle, false);
            Check.Bool("trap: toggle at rest always moves",
                RuleDoor(true, false).AnswerTrap(UWObjectMechanics.DoorTrapToggleAction).Toggle
                && RuleDoor(false, false).AnswerTrap(UWObjectMechanics.DoorTrapToggleAction).Toggle, true);
            Check.Bool("trap: quality 0 replaces the lock and leaves the leaf",
                RuleDoor(true, false).AnswerTrap(0).ReplaceLock && !RuleDoor(true, false).AnswerTrap(0).Toggle, true);
            Check.Bool("trap: a moving door keeps its lock",
                RuleDoor(true, true).AnswerTrap(UWObjectMechanics.DoorTrapCloseAction).ReplaceLock, false);
            Check.Bool("trap: close on a closing grate does nothing (Drog's grate, level 1 15/33)",
                RuleDoor(true, true).AnswerTrap(UWObjectMechanics.DoorTrapCloseAction).Toggle, false);
            Check.Bool("trap: close on an opening door turns it round",
                RuleDoor(false, true).AnswerTrap(UWObjectMechanics.DoorTrapCloseAction).Toggle, true);
            Check.Bool("trap: open on a closing door turns it round",
                RuleDoor(true, true).AnswerTrap(UWObjectMechanics.DoorTrapOpenAction).Toggle, true);
            Check.Bool("trap: open on an opening door does nothing",
                RuleDoor(false, true).AnswerTrap(UWObjectMechanics.DoorTrapOpenAction).Toggle, false);
            Check.Bool("trap: toggle turns a moving door round either way",
                RuleDoor(true, true).AnswerTrap(UWObjectMechanics.DoorTrapToggleAction).Toggle
                && RuleDoor(false, true).AnswerTrap(UWObjectMechanics.DoorTrapToggleAction).Toggle, true);

            // The night (DoClosingDoors): open at rest, no tile door bit, roll below the chance.
            Check.Bool("night: an open door at rest is a candidate", RuleDoor(false, false).IsNightCandidate(false), true);
            Check.Bool("night: a closed door is not", RuleDoor(true, false).IsNightCandidate(false), false);
            Check.Bool("night: a moving door is not (an animation object then)", RuleDoor(false, true).IsNightCandidate(false), false);
            Check.Bool("night: the tile's door bit spares it", RuleDoor(false, false).IsNightCandidate(true), false);
            Check.Bool("night: roll 2 of chance 3 closes", RuleDoor(false, false).ClosesAtNight(2, 3), true);
            Check.Bool("night: roll 3 does not", RuleDoor(false, false).ClosesAtNight(3, 3), false);
            Check.Bool("night: the raised portcullis is a door object of the open range (B11)",
                UWObjectIds.IsDoor(UWObjectIds.OpenPortcullis) && UWObjectIds.IsOpenDoor(UWObjectIds.OpenPortcullis), true);

            // The breaking blow (remove_object) and the spike OpenDoor takes off.
            UWObject broken = new UWObject((ushort)UWObjectIds.FirstClosedDoor);

            Check.Bool("burst: a closed door springs open", new UWDoorRecord(broken).BurstOpen() && UWObjectIds.IsOpenDoor(broken.ID), true);
            Check.Bool("burst: an open door only loses its lock", new UWDoorRecord(broken).BurstOpen(), false);

            UWObject spiked = new UWObject((ushort)UWObjectIds.FirstClosedDoor) { Owner = UWObjectMechanics.FreshDoorSpikeOwner };

            new UWDoorRecord(spiked).ClearSpike();
            Check.Bool("spike: OpenDoor takes the bit off", UWObjectMechanics.IsDoorSpiked(spiked), false);
            Check.Int("spike: ... the strength bits above it stay (owner & 0xFFFE)", spiked.Owner, UWObjectMechanics.FreshDoorSpikeOwner - 1);

            // The lock resolution, synthetic and on the real level 1.
            UWLockState synthetic = MakeDoorLock(5, 2, true, true, out UWObject syntheticDoor);

            Check.Bool("lock: a synthetic door's lock resolves locked",
                ResolveLock(syntheticDoor).IsLocked && synthetic.LockId == 5, true);
            Check.Bool("lock: a door without a chain has none",
                ResolveLock(new UWObject((ushort)UWObjectIds.FirstClosedDoor)).HasLock, false);

            UWLevel level = data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;
            List<UWObject> doors = FindDoorsWithLock(level);

            Check.Bool("lock: level 1 has doors with a lock", doors.Count > 0, true);

            // checkLock finds the lock in the chain (the second game's portcullis has a door trap first): in
            // this game every locked door holds its lock first, so the change is none here.
            int behind = 0;

            foreach (UWLevel anyLevel in data.Session.World.Levels)
                foreach (UWObject anyDoor in FindDoorsWithLock(anyLevel))
                    if (anyDoor.Contents[0] == null || anyDoor.Contents[0].ID != UWObjectMechanics.LockObjectId)
                        behind++;

            Check.Int("lock: doors of the nine levels whose lock is not their chain's first object", behind, 0);

            bool allResolve = doors.Count > 0;
            int locked = 0;

            foreach (UWObject door in doors)
            {
                UWLockState state = ResolveLock(door);
                UWObject lockObject = UWLockRules.FindLock(door);

                allResolve &= state.IsResolved && state.HasLock && state.LockObject == lockObject
                    && state.IsLocked == UWObjectMechanics.IsLockLocked(lockObject)
                    && state.LockId == UWObjectMechanics.GetLockId(lockObject)
                    && state.LockDifficulty == lockObject.ZPos;

                if (state.IsLocked)
                    locked++;
            }

            Check.Bool("lock: every one of them resolves to its first chain object (" + doors.Count + " doors, "
                + locked + " locked)", allResolve, true);
        }

        /// <summary>A door of the rules alone: where its leaf heads, whether it moves, its spike and its lock.</summary>
        private static FakeDoor RuleDoor(bool headingClosed, bool moving, bool spiked = false, bool locked = false)
        {
            UWLockState lockState = MakeDoorLock(1, 1, locked, true, out UWObject data);

            if (spiked)
                data.Owner = UWObjectMechanics.FreshDoorSpikeOwner;

            FakeDoor door = new FakeDoor(new List<string>(), data, headingClosed, moving);

            door.LockState.ApplyLock(lockState.LockObject);

            return door;
        }

        /// <summary>Whether what is done to a door sets its leaf in motion.</summary>
        private static bool Moves(bool headingClosed, bool moving, System.Action<UWLevelDoor> done)
        {
            FakeDoor door = RuleDoor(headingClosed, moving);

            done(door);

            return door.Closed != headingClosed;
        }

        /// <summary>
        /// The lock a door carries: the first lock object (0x10F) in the door's chain (checkLock walks the door's link for a
        /// MAJOR_SPEC minor 0 item 0xF).
        /// </summary>
        private static UWLockState ResolveLock(UWObject door)
        {
            UWLockState state = new UWLockState();

            state.EnsureResolved(door);

            return state;
        }

        /// <summary>Every door of a level that carries a lock.</summary>
        private static List<UWObject> FindDoorsWithLock(UWLevel level)
        {
            List<UWObject> doors = new List<UWObject>();

            if (level == null || level.Masterlist == null)
                return doors;

            foreach (UWObject obj in level.Masterlist)
            {
                if (obj == null || !UWObjectIds.IsDoor(obj.ID))
                    continue;

                if (UWLockRules.FindLock(obj) != null)
                    doors.Add(obj);
            }

            return doors;
        }
    }
}
