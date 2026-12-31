#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER USES A DOOR (UseRect's minor 0, the same in both originals: uw1 and uw2 obj/USEITEMS.C): the automatic key
    /// of the modern scheme, the locked line with the game's rattle, the toggle. What the games do differently is the game's
    /// (IUWUseVariant.UnlockWithKey, UWUseFacts). UseObj's tail after every outcome is the session's use (UWSessionUse).
    /// </summary>
    public sealed class UWDoorUse
    {
        private readonly UWGameSession _session;

        /// <summary>The door's use of one game session (UWGameSession.DoorUse).</summary>
        public UWDoorUse(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// THE AUTOMATIC KEY'S SEARCH, the same in both games: the key in the pack, in bags too, that fits a closed, locked
        /// door - null for none or for a door that is open or not locked. The door's use and the crosshair's key name
        /// (GitHub issue 30) ask it.
        /// </summary>
        public UWObject? KeyAtHand(UWDoorActor door)
        {
            UWInventoryModel? inventory = _session.PlayerState.Inventory;
            UWLevel? level = _session.World.CurrentLevel;

            if (!door.IsClosed || !door.IsLocked || inventory == null || level == null)
                return null;

            return UWObjectMechanics.FindMatchingKey(inventory.Backpack, door.LockId);
        }

        /// <summary>
        /// A closed door asks its lock (checkLock with key 0) - locked, "The &lt;name&gt; is locked." (the second game with the
        /// rattle), else it opens; an open one closes, whatever its lock (UWLevelDoor.AnswerUse; the second game's UseRect does
        /// not ask the lock of an open door). THE AUTOMATIC KEY (IUWUsePort.KeyUsedAutomatically) comes first: a carried key
        /// that fits unlocks the closed door and names itself (GitHub issue 30), then the door opens. The classic scheme has
        /// none: there a key is used by hand (UseThing, UWUseOn), which works the lock without opening the door.
        /// </summary>
        public void Use(UWObject doorObject, IUWUsePort? port)
        {
            UWDoorActor? door = _session.World.Doors.ActorOf(doorObject);

            if (door == null || port == null)
                return;

            UWObject? key = port.KeyUsedAutomatically ? KeyAtHand(door) : null;

            switch (door.AnswerUse(true, key != null))
            {
                case UWLevelDoor.UseOutcome.Locked:
                    SayLocked(door, port);

                    return;

                case UWLevelDoor.UseOutcome.UnlockAndOpen:
                    // The door asks for this only with a key at hand (AnswerUse).
                    if (key == null)
                        return;

                    if (!_session.Game.Use.UnlockWithKey(_session, key, door))
                    {
                        SayLocked(door, port);

                        return;
                    }

                    if (_session.Data != null)
                        _session.Presentation.AddMessage(_session.Texts.Sentence("msg.door.unlocked_with",
                            _session.Texts.TheObject(key.ID, UWGrammarCase.Dative)));

                    break;
            }

            // The open trigger (an_open in the door's chain) is UWDoorActor.Toggle's, fired on opening.
            door.Toggle(UWTrapRules.Setter.Player);
        }

        /// <summary>"The &lt;name&gt; is locked." (uw1 USEITEMS.C:966-973, uw2 :890-895) and the game's rattle.</summary>
        private void SayLocked(UWDoorActor door, IUWUsePort port)
        {
            UWUseFacts facts = _session.Game.Facts.Use;

            _session.Presentation.AddMessage(door.Data != null && _session.Data != null
                ? _session.Texts.Items.IsLocked(door.Data.ID) : UWText.T(facts.LockedDoorText));

            if (facts.LockedDoorSound >= 0)
                port.PlaySoundAt(facts.LockedDoorSound, null);
        }
    }
}
