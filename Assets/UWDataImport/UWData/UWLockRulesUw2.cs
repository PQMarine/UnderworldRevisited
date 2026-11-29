namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S LOCKPICK (G4 part A, 2026-11-13): UseLockpickOn and its lines. Until cleanup plan 2 phase B step 8
	/// (2026-11-28) PickLockSecondGame and the Uw2 string constants of UWLockRules; its checkLock is the second game's
	/// object variant (IUWObjectVariant.PickLock).
	/// </summary>
	public static class UWLockRulesUw2
	{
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
		public static UWLockRules.PickResult PickLock(UWLockState pODoorLock, UWObject pOContainer, UWObject pOContainerLock,
			int piPicklockSkill, int piDexterity)
		{
			int liSkill = piPicklockSkill + 1;
			UWLockRules.Outcome leOutcome = UWLockRules.Unlock(pODoorLock, pOContainer, pOContainerLock, false, -liSkill, UWGameProfiles.Uw2.Objects);

			if ((leOutcome == UWLockRules.Outcome.Fumbled && UWSkillCheck.IsSuccess(UWSkillCheck.Check(piDexterity, PickSavedByDexterity)))
				|| (leOutcome == UWLockRules.Outcome.NotLocked && liSkill == 1))
				leOutcome = UWLockRules.Outcome.Failed;

			UWLockRules.PickResult lOResult = new UWLockRules.PickResult { Unlocked = leOutcome == UWLockRules.Outcome.Unlocked, Broke = leOutcome == UWLockRules.Outcome.Fumbled };

			switch (leOutcome)
			{
				case UWLockRules.Outcome.NoLock: lOResult.MessageIndex = NoLockString; break;
				case UWLockRules.Outcome.Fumbled: lOResult.MessageIndex = PickBrokeString; break;
				case UWLockRules.Outcome.NotLocked: lOResult.MessageIndex = NotLockedString; break;
				case UWLockRules.Outcome.Unlocked: lOResult.MessageIndex = PickSucceededString; break;
				default: lOResult.MessageIndex = PickFailedString; break;
			}

			return lOResult;
		}
	}
}
