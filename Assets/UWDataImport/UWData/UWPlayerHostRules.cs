namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT THE PLAYER'S HOST RUNS, ONCE FOR BOTH GAMES (cleanup plan 2, phase E step E3, 2026-12-04): the pieces of
	/// the two hosts' sequences (the first game's UWCharacter, the second game's UWVitalsUw2) that were word-for-word
	/// copies, moved here one by one.
	/// </summary>
	public static class UWPlayerHostRules
	{
		/// <summary>
		/// THE LEVEL'S SHARE OF THE FIVE-MINUTE BLOCK (the vitals' FiveMinuteBlockDue; duration_check, uw1 every 24th
		/// player tick, uw2 PLAYTIME.C:139 every 30th), in duration_check's order: the wandering monsters' one-in-four
		/// roll (DoWanderingMonsters(1), the respawner with its distance test), then the creatures' checkup
		/// (UWLevelExit.YearlyCheckup, yearly_checkup). Nothing without a level - no roll is drawn then.
		/// </summary>
		public static void FiveMinuteBlock(IUWWorld pIWorld)
		{
			if (pIWorld == null || pIWorld.Level == null)
				return;

			if (UWRespawnRules.RollOpportunity())
				pIWorld.RunRespawn(false);

			UWLevelExit.YearlyCheckup(pIWorld.Tiles);
		}

		/// <summary>
		/// THE STATUS ANEW (FixPlayerEquips' numbers, step E3b): armour, protection, magic light, the motion's abilities,
		/// the immunities and the curse's dice from what is worn and what is cast (UWArmourProtection.Compute), and
		/// the stealth of the worn things onto the vitals at once, as the original's status pass lowers its two bytes
		/// (ApplyDefenceStealthBonuses_ovr133_65D). Where the light and the motion's abilities go is the caller's -
		/// the scene's lighting and movement, in the first game the maze navigation too.
		///
		/// The objects are handed in, not taken from the session's player: the first game's first refresh runs while
		/// its character is being set up, before its inventory is the session's.
		/// </summary>
		public static void ComputeStatus(UWPlayerVitals pOVitals, UWInventoryModel pOInventory, DataImport pOData,
			UWArmourProtection.Status pOStatus)
		{
			if (pOVitals == null || pOStatus == null)
				return;

			UWArmourProtection.Compute(pOInventory, pOData, pOVitals.ActiveSpells, pOStatus);
			pOVitals.StealthBonus = pOStatus.StealthBonus;
		}

		/// <summary>
		/// THE CURSE STRIKES ON THE ORIGINAL'S STATUS PASS (FixPlayerEquips to player_affected_by class 9 to backfire,
		/// uw1 PLAYDATA.C and SPELLS.C, the same in uw2): the worn curses' summed dice through the damage pipeline,
		/// after the status was made anew. Without a curse the request asks for no dice and the pipeline does nothing
		/// (fBackfire) - the second game's host tested the dice itself until step E3b, the first game's did not.
		/// </summary>
		public static void StrikeWornCurse(UWPlayerVitals pOVitals, UWArmourProtection.Status pOStatus)
		{
			if (pOVitals == null || pOStatus == null)
				return;

			UWDamagePipeline.Apply(pOVitals, UWDamageRequest.Curse(pOStatus.CurseDice));
		}

		/// <summary>
		/// THE PLAYER TICKS THAT CAME DUE (step E3b): each runs the vitals' tick (UWPlayerVitals.RunGameTick, with the
		/// immunities as the status has them at that tick - a tick may end a spell and the status be made anew before
		/// the next) and then the carried lights burn on the same tick and its counter (duration_check, uw1
		/// PlayerUpdates_seg028_2985_13D, uw2 PLAYTIME.C:88).
		/// </summary>
		public static void RunPlayerTicks(int piTicks, UWPlayerVitals pOVitals, UWArmourProtection.Status pOStatus,
			UWInventoryModel pOInventory)
		{
			if (pOVitals == null || pOStatus == null)
				return;

			for (int liTick = 0; liTick < piTicks; liTick++)
			{
				pOVitals.RunGameTick(pOStatus.DamageTypeProof);

				if (pOInventory != null)
					pOInventory.BurnTick(1, pOVitals.TickInCycle);
			}
		}
	}
}
