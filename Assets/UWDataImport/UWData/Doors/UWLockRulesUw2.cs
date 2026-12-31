#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S LOCKPICK: UseLockpickOn and its lines. Its checkLock is the second game's
    /// object variant (IUWObjectVariant.PickLock).
    /// </summary>
    public sealed class UWLockRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.LockRulesUw2).</summary>
        public UWLockRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>"There is no lock on that." (string 3 of block 1, ours + 1).</summary>
        public const int NoLockString = 3 + 1;

        /// <summary>"Your lockpicking attempt failed." (0x85).</summary>
        public const int PickFailedString = 0x85 + 1;

        /// <summary>"You broke your pick." (0x86).</summary>
        public const int PickBrokeString = 0x86 + 1;

        /// <summary>"You succeed in picking the lock." (0x87).</summary>
        public const int PickSucceededString = 0x87 + 1;

        /// <summary>"That is not locked." (0x88).</summary>
        public const int NotLockedString = 0x88 + 1;

        /// <summary>The Dexterity roll that saves a fumbled pick (skill_check(dexterity, 20) &gt; 0).</summary>
        private const int PickSavedByDexterity = 20;

        /// <summary>
        /// UseLockpickOn (uw2 obj/USEITEMS.C): checkLock with minus (Picklock + 1). A fumble breaks the pick unless a
        /// Dexterity roll against 20 succeeds (then it only failed); without any Picklock an unlocked lock says the attempt
        /// failed rather than "That is not locked.". The lines: no lock 3, broke 0x86, failed 0x85, not locked 0x88, picked
        /// 0x87 (with the caller's click, sound 0x13).
        /// </summary>
        public UWLockRules.PickResult PickLock(UWLockState? doorLock, UWObject? container, UWObject? containerLock,
            int picklockSkill, int dexterity)
        {
            int skill = picklockSkill + 1;
            UWLockRules.Outcome outcome = _session.LockRules.Unlock(doorLock, container, containerLock, false, -skill, UWGameProfiles.Uw2.Objects);

            if ((outcome == UWLockRules.Outcome.Fumbled && UWSkillCheck.IsSuccess(_session.SkillCheck.Check(dexterity, PickSavedByDexterity)))
                || (outcome == UWLockRules.Outcome.NotLocked && skill == 1))
                outcome = UWLockRules.Outcome.Failed;

            UWLockRules.PickResult result = new UWLockRules.PickResult { Unlocked = outcome == UWLockRules.Outcome.Unlocked, Broke = outcome == UWLockRules.Outcome.Fumbled };

            switch (outcome)
            {
                case UWLockRules.Outcome.NoLock: result.MessageIndex = NoLockString; break;
                case UWLockRules.Outcome.Fumbled: result.MessageIndex = PickBrokeString; break;
                case UWLockRules.Outcome.NotLocked: result.MessageIndex = NotLockedString; break;
                case UWLockRules.Outcome.Unlocked: result.MessageIndex = PickSucceededString; break;
                default: result.MessageIndex = PickFailedString; break;
            }

            return result;
        }
    }
}
