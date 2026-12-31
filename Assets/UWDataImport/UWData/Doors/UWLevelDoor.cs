#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// A DOOR OF THE LEVEL AS THE RULES SEE IT: its object in the level data, where its leaf is, its lock, and what it does
    /// when someone operates it - by hand, by a creature, by the door trap, by gronk_door in a conversation, by a bash that
    /// breaks it, by the night. The door in play is UWDoorActor, which writes every change into the level data at once and
    /// fires the door's open trigger; the night's closing doors, the door trap and gronk_door reach the level's doors
    /// through this class, so their rules can be checked without a scene.
    ///
    /// THE ORIGINAL HAS THREE ENTRY POINTS (UnderworldExhumed obj/USEITEMS.C): OpenDoor, CloseDoor and ToggleDoor. A
    /// door at rest is a door object (0x140-0x14F); while it swings it is the moving door 0x1CF with its direction in
    /// its owner field. OpenDoor acts on a door that is closed or still closing (it turns the swing round), does
    /// nothing on one that is open or opening; CloseDoor the other way round. So every caller decides on WHERE THE DOOR
    /// IS HEADING (IsHeadingClosed), not on where the leaf stands right now - the talking door of level 6
    /// closes itself and opens again in the same breath, and the close trap before Drog's grate (level 1, 15/33) fires
    /// again while the grate is on its way down and must not turn it round.
    ///
    /// WHAT OPENING DOES BESIDES THE SWING (OpenDoor): a door opened from rest loses its spike bit and fires its own
    /// trigger chain with the open event (checkTrap kind 7) - whoever opens it, the player, a creature, the trap,
    /// gronk_door or the blow that breaks it. A swing turned round fires nothing.
    /// </summary>
    public abstract class UWLevelDoor
    {
        /// <param name="data">The door object in the level data; null for a door without one.</param>
        protected UWLevelDoor(UWObject data)
        {
            Data = data;
            Record = data != null ? new UWDoorRecord(data) : null;
        }

        /// <summary>The door object in the level data; null when the door has none.</summary>
        public UWObject Data { get; }

        /// <summary>What is written into that object; null when the door has none.</summary>
        public UWDoorRecord? Record { get; }

        /// <summary>At rest and shut. False while the leaf moves, either way.</summary>
        public abstract bool IsClosed { get; }

        public abstract bool IsMoving { get; }

        /// <summary>Shut, or on its way to shut - what OpenDoor and CloseDoor of the original
        /// decide on.</summary>
        public abstract bool IsHeadingClosed { get; }

        /// <summary>The engine-free lock state; never null.</summary>
        public abstract UWLockState LockState { get; }

        public bool IsLocked => LockState.IsLocked;

        public bool IsSpiked => Record != null && Record.IsSpiked;

        /// <summary>Sets the leaf in motion, whatever the lock says (see UWDoorActor.Toggle).</summary>
        public abstract void Toggle(UWTrapRules.Setter opener);

        /// <summary>The door trap's lock side: the lock goes, a copy of the template comes.</summary>
        public abstract void ReplaceLock(UWObject? template);

        // ------------------------------------------------- The use

        /// <summary>What the door's own "use" decides (UseRect in USEITEMS.C, the door case).</summary>
        public enum UseOutcome
        {
            /// <summary>The leaf moves: a closed door opens, an open one closes, a swing turns round.</summary>
            Toggle,

            /// <summary>A locked door stays shut; the player reads "The door is locked".</summary>
            Locked,

            /// <summary>A spiked door stays shut for a creature.</summary>
            Spiked,

            /// <summary>The modern scheme's convenience: a fitting key in the backpack unlocks and opens in one step (the
            /// classic scheme has no such automatic check).</summary>
            UnlockAndOpen
        }

        /// <summary>
        /// Using a door (UseRect): a door that is not at rest and closed simply moves - closing needs no key, and a swing is
        /// turned round with no questions asked (UseObj on the moving door 0x1CF). A closed door asks its lock first
        /// (checkLock with key 0: locked is locked, whoever asks), then the spike: "a critter cannot open one whose owner
        /// bit 0, the spike, is set" - THE PLAYER CAN. The spike keeps creatures out, not the player; OpenDoor then takes
        /// the spike bit off. The original prints "The door is spiked." only when looking (SpecialLook in LOOK.C), not when
        /// using.
        /// </summary>
        public UseOutcome AnswerUse(bool byPlayer, bool keyAtHand)
        {
            if (!IsClosed)
                return UseOutcome.Toggle;

            if (IsLocked)
                return byPlayer && keyAtHand ? UseOutcome.UnlockAndOpen : UseOutcome.Locked;

            if (IsSpiked && !byPlayer)
                return UseOutcome.Spiked;

            return UseOutcome.Toggle;
        }

        // ------------------------------------------------- The three entry points

        /// <summary>OpenDoor: moves the leaf when the door is closed or closing.</summary>
        public void Open(UWTrapRules.Setter opener)
        {
            if (IsHeadingClosed)
                Toggle(opener);
        }

        /// <summary>CloseDoor: moves the leaf when the door is open or opening.</summary>
        public void Close()
        {
            if (!IsHeadingClosed)
                Toggle(UWTrapRules.Setter.Thing);
        }

        /// <summary>
        /// ToggleDoor looks at the object id alone: a closed door (0x140-0x147) gets OpenDoor,
        /// anything else CloseDoor - and the moving door 0x1CF is "anything else". So a door at
        /// rest always moves, a swing is turned round only while it is OPENING; a closing door
        /// goes on closing.
        /// </summary>
        private bool ToggleActs => !IsMoving || !IsHeadingClosed;

        /// <summary>
        /// gronk_door (conv/BABLHACK.C): mode 0 open, 1 close, 2 toggle - the three entry points
        /// above, which is why a door still swinging shut is opened by "open" and left alone by
        /// "close". Any other mode does nothing. gronk_door passes no opener (OpenDoor(0, door)). Returns whether the leaf was
        /// set in motion.
        /// </summary>
        public bool Gronk(int mode)
        {
            bool acts = mode switch
            {
                UWConversationSession.GronkDoorOpen => IsHeadingClosed,
                UWConversationSession.GronkDoorClose => !IsHeadingClosed,
                UWConversationSession.GronkDoorToggle => ToggleActs,
                _ => false
            };

            if (acts)
                Toggle(UWTrapRules.Setter.Thing);

            return acts;
        }

        // ------------------------------------------------- The door trap

        /// <summary>What one firing of the a_door trap does to its door.</summary>
        public struct TrapOutcome
        {
            /// <summary>The lock on the door goes and a copy of the trap's template takes its place
            /// (also when there is no template: the door is then lockless).</summary>
            public bool ReplaceLock;

            /// <summary>The leaf is to be set in motion.</summary>
            public bool Toggle;
        }

        /// <summary>
        /// The a_door trap (TRAP_DOOR in event/TRIGGER.C): on a door AT REST the lock is replaced first - taken off and a
        /// copy of the trap's linked lock put on, the same lock however often it fires -, then quality 1 opens, 2 closes, 3
        /// toggles and any other quality leaves the leaf alone. On a MOVING door the lock is not touched; "close" and
        /// "toggle" turn an opening door round, "open" and "toggle" a closing one, nothing else happens.
        /// </summary>
        public TrapOutcome AnswerTrap(int action)
        {
            TrapOutcome outcome = new TrapOutcome();

            if (IsMoving)
            {
                outcome.Toggle = IsHeadingClosed
                    ? action == UWObjectMechanics.DoorTrapOpenAction || action == UWObjectMechanics.DoorTrapToggleAction
                    : action == UWObjectMechanics.DoorTrapCloseAction || action == UWObjectMechanics.DoorTrapToggleAction;

                return outcome;
            }

            outcome.ReplaceLock = true;

            switch (action)
            {
                case UWObjectMechanics.DoorTrapOpenAction: outcome.Toggle = IsHeadingClosed; break;
                case UWObjectMechanics.DoorTrapCloseAction: outcome.Toggle = !IsHeadingClosed; break;
                case UWObjectMechanics.DoorTrapToggleAction: outcome.Toggle = true; break;
            }

            return outcome;
        }

        // ------------------------------------------------- The night

        /// <summary>
        /// A door that is open AT REST on a tile without the tile's door bit is a candidate for the night (DoClosingDoors in
        /// event/TRIGGER.C walks every door object of the level - a moving door is an animation object then and is not
        /// found - with an id of the open range, the portcullis 0x14E and the secret door 0x14F included).
        /// </summary>
        public bool IsNightCandidate(bool tileHasDoorBit)
        {
            return !IsClosed && !IsMoving && !tileHasDoorBit;
        }

        /// <summary>The night's roll for a candidate: rand() * 10 / 0x8000 below the chance in ten (3 for sleep,
        /// UWSleepRules). The night draws the roll only for a candidate, so the random sequence stays the same.</summary>
        public bool ClosesAtNight(int roll, int chanceInTen)
        {
            return roll < chanceInTen;
        }
    }
}
