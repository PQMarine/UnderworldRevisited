namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND HALVES OF A THING USED ON ANOTHER, BOTH GAMES (cleanup plan 2 phase G step G-f3e-3b, 2026-12-20; D168,
	/// D170 to D172 (a)): ObjectActor(target, 1, other) of UseThing (uw1 and uw2 obj/USEITEMS.C) - the key, the lockpick,
	/// the pole, the anvil, the oil flask, the rock hammer, the bones, the spike, the orb rock, the Key of Infinity and the
	/// key gems on what the click named, in the world (pbCarried false, the reach measured by UWSessionUse) or carried.
	/// The wait is UWSessionUse's (Waiting, ApplyOnWorld, ApplyOnCarried), the variant hands over (IUWUseVariant.ActOn).
	/// Door locks come from the session's doors (IUWWorld.Doors), a thing's lock from its chain; what shows - the repair
	/// question, the rock's pieces, the shake, sounds - is the seat's (IUWUseScene). Until this step the first game's rows
	/// were UWItemTargetUse's and the second game's UWLockUseUw2's and UWToolUseUw2's, in Unity.
	/// </summary>
	public static class UWUseOn
	{
		// ------------------------------------------------- The first game

		/// <summary>
		/// The first game's second halves over UWItemTargetRules.OnTarget: every tool answers its own targets with its own
		/// lines (checked by user in the original, 2026-08-28 and 2026-10-15); a combination none answers gets "The ... cannot
		/// be used on that." in the world and nothing carried.
		/// </summary>
		public static void ActOnUw1(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWObject pOTarget, bool pbCarried)
		{
			if (pOSession == null || pIScene == null || pOThing == null || pOTarget == null)
				return;

			IUWWorld lIWorld = pOSession.World.LevelWorld;
			IUWDoor lIDoor = !pbCarried && lIWorld != null && lIWorld.Doors != null ? lIWorld.Doors.Find(pOTarget) : null;
			bool lbIsDoor = lIDoor != null || (!pbCarried && UWObjectIds.IsDoor(pOTarget.ID));
			UWItemTargetRules.TargetSort leSort = pbCarried ? UWItemTargetRules.TargetSort.Carried
				: UWItemTargetRules.SortOf(pOTarget.ID, lbIsDoor);
			UWInventoryModel lOInventory = pOSession.PlayerState.Inventory;
			IUWItemActionHost lIHost = pIScene.ActionHost;

			switch (UWItemTargetRules.OnTarget(pOThing, leSort))
			{
				case UWItemTargetRules.Action.Ignore:
					break;

				// UsePoleOn: the status pass (FixPlayerEquips), then a switch (class 0x17) used as the player's use from afar
				// (UseObj(player, switch, 0): the world use with its tail, D171 (a)) after 0x9D; anything else 0x9E.
				case UWItemTargetRules.Action.FireSwitch:
				case UWItemTargetRules.Action.PoleOnCarried:
					fPole(pOSession, pIScene, pOTarget, pbCarried, UWObject.ObjectCategoryEnum.Switches,
						UWItemTargetRules.PoleTriggersSwitchMessage, UWItemTargetRules.PoleCannotBeUsedMessage);
					break;

				// UseLockpickOn: the Picklock skill against the lock (UWLockRules.PickLock, read 2026-09-25), the pick never
				// lost, a lock without its keep bit gone afterwards; the sound on success.
				case UWItemTargetRules.Action.PickLock:
				{
					fResolveLock(pOSession, pOTarget, lIDoor, pbCarried, out UWLockState lODoorLock, out UWObject lOLock);
					UWPlayerVitals lOVitals = pOSession.PlayerState.Vitals;
					UWLockRules.PickResult lOResult = UWLockRules.PickLock(lODoorLock, lOLock != null ? pOTarget : null, lOLock,
						lOVitals != null ? lOVitals.GetSkill(UWPlayerData.Skill.Picklock) : 0);

					if (lOResult.Unlocked)
						pIScene.PlaySoundAt(UWSoundEffectId.Lockpick, null);

					pIScene.Say(lOResult.MessageIndex);
					break;
				}

				// UseKeyOn: the lock state alone toggles (the door does not move); an open door or chest "That is already
				// open." (K24), a thing without a lock "There is no lock on that.".
				case UWItemTargetRules.Action.ToggleLock:
				{
					fResolveLock(pOSession, pOTarget, lIDoor, pbCarried, out UWLockState lODoorLock, out UWObject lOLock);
					bool lbOpen = lIDoor != null ? !lIDoor.IsClosed : UWLockRules.IsOpenForKey(pOTarget);
					int liMessage = UWLockRules.ToggleWithKey(lODoorLock, lOLock != null ? pOTarget : null, lOLock, lbOpen, pOThing);

					if (liMessage >= 0)
						pIScene.Say(liMessage);

					break;
				}

				case UWItemTargetRules.Action.KeyOfInfinity:
					UWItemApplications.UseKeyOfInfinity(pOTarget, pOSession.World.Data, pOThing, lOInventory, lIHost);
					break;

				// Bones at the gravestone are buried, Garamon's at his grave set the endgame in motion (UWEndgameRules).
				case UWItemTargetRules.Action.Bones:
					UWEndgameRules.ApplyBones(pOThing, pOTarget, lIWorld, lOInventory, lIHost);
					break;

				// SpikeDoor: a closed door takes the spike, anything else "You can only spike closed doors.".
				case UWItemTargetRules.Action.Spike:
					if (pbCarried)
						pIScene.Say(UWItemApplications.SpikeDoor(pOTarget, false).MessageIndex);
					else
						UWItemApplications.ApplySpike(pOTarget, lbIsDoor, lIWorld != null ? lIWorld.Doors : null, pOThing,
							lOInventory, lIHost);

					break;

				case UWItemTargetRules.Action.BreakRock:
					fBreakRock(pIScene, pOTarget, UWToolRows.Uw1);
					break;

				case UWItemTargetRules.Action.OrbRock:
					UWTybalOrbRules.UseOrbRock(lIWorld, pOTarget, pOThing, lOInventory, lIHost);
					break;

				// UseAnvilOn: repair_item on the carried thing (the question and the cutscene are the seat's).
				case UWItemTargetRules.Action.Repair:
					pIScene.Repair(pOTarget);
					break;

				// UseOilOn: "You cannot use oil on that." for anything it does not take (per user 2026-10-12).
				case UWItemTargetRules.Action.Oil:
					UWToolRules.ApplyOil(pOThing, pOTarget, UWToolRows.Uw1, pOSession.World.Data?.Textures, lOInventory,
						pOFlask => lOInventory.TryConsumeOne(pOFlask), pIScene.Say);
					break;

				case UWItemTargetRules.Action.NoEffect:
					pIScene.Say(UWStringIds.NoEffectMessage);
					break;

				default:
					pIScene.SayLine(UWItemMessages.CannotBeUsedOnThat(pOSession.World.Data, pOThing.ID));
					break;
			}
		}

		// ------------------------------------------------- The second game

		/// <summary>
		/// The second game's second halves (uw2 obj/USEITEMS.C): UseKeyOn and UseLockpickOn, UseOilOn (carried), the rock
		/// hammer (in the world), UseAnvilOn (carried), UsePoleOn, UseKeyGem and UseBonesOn.
		/// </summary>
		public static void ActOnUw2(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, UWObject pOTarget, bool pbCarried)
		{
			if (pOSession == null || pIScene == null || pOThing == null || pOTarget == null)
				return;

			UWInventoryModel lOInventory = pOSession.PlayerState.Inventory;

			if (UWToolRulesUw2.IsKeyOrLockpick(pOThing))
			{
				if (pOThing.ID == UWObjectMechanics.LockpickObjectId)
					fPickUw2(pOSession, pIScene, pOThing, pOTarget, pbCarried, lOInventory);
				else
					fKeyUw2(pOSession, pIScene, pOThing, pOTarget, pbCarried);

				return;
			}

			switch (pOThing.ID)
			{
				// UseOilOn: a carried thing only (both games' rule, UWToolRules.ApplyOil, twins Z4).
				case UWToolRulesUw2.OilFlask:
					if (pbCarried)
						UWToolRules.ApplyOil(pOThing, pOTarget, UWToolRows.Uw2, pOSession.World.Data?.Textures, lOInventory,
							pOUsed => UWCarriedUseUw2.UseUp(pOUsed, lOInventory), pIScene.Say);

					break;

				// UseRockHammerOn: a thing in the world only.
				case UWToolRulesUw2.RockHammer:
					if (!pbCarried)
						fBreakRock(pIScene, pOTarget, UWToolRows.Uw2);

					break;

				// UseAnvilOn: a carried thing only (repair_item).
				case UWToolRulesUw2.Anvil:
					if (pbCarried)
						pIScene.Repair(pOTarget);

					break;

				case UWToolRulesUw2.Pole:
					fPole(pOSession, pIScene, pOTarget, pbCarried, null, UWToolRulesUw2.PoleTriggersString, UWToolRulesUw2.PoleCannotString);
					break;

				default:
					if (UWToolRulesUw2.IsKeyGem(pOThing.ID))
						fKeyGem(pOSession, pIScene, pOThing, pOTarget, pbCarried, lOInventory);
					else if (UWToolRulesUw2.IsBones(pOThing.ID))
					{
						// UseBonesOn: on a gravestone the bones find their rest and are used up, on anything else no effect.
						pIScene.Say(UWToolRulesUw2.BonesOn(pOTarget.ID, out bool lbUsedUp));

						if (lbUsedUp)
							UWCarriedUseUw2.UseUp(pOThing, lOInventory);
					}

					break;
			}
		}

		/// <summary>
		/// The automatic key on a closed door (the player's use controller, UWPlayerUse): UseKeyOn's lock rule
		/// (UWLockRules.ToggleWithKey) with the second game's unlock triggers (checkLock's checkTrap 0xB), its line left to
		/// the caller, which names the key. True when the door came unlocked.
		/// </summary>
		public static bool UnlockDoorWithKeyUw2(UWGameSession pOSession, IUWTrapHosts pIHosts, UWObject pOKey, IUWDoor pIDoor)
		{
			if (pOKey == null || pIDoor == null)
				return false;

			int liMessage = UWLockRules.ToggleWithKey(pIDoor.LockState, null, null, !pIDoor.IsClosed, pOKey);

			if (liMessage != UWLockRules.FirstKeyMessage + (int)UWLockRules.Outcome.Unlocked)
				return false;

			if (pIDoor.Data != null)
				fUnlockTriggers(pOSession, pIHosts, pIDoor.Data);

			return true;
		}

		/// <summary>UseKeyOn: checkLock with the key's owner, game_sprint(result + 2); an unlock sets off the thing's unlock
		/// triggers before the line.</summary>
		private static void fKeyUw2(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOKey, UWObject pOTarget, bool pbCarried)
		{
			IUWDoor lIDoor = fDoorOf(pOSession, pOTarget, pbCarried);

			fResolveLock(pOSession, pOTarget, lIDoor, pbCarried, out UWLockState lODoorLock, out UWObject lOLock);

			bool lbOpen = lIDoor != null ? !lIDoor.IsClosed : UWLockRules.IsOpenForKey(pOTarget);
			int liMessage = UWLockRules.ToggleWithKey(lODoorLock, lOLock != null ? pOTarget : null, lOLock, lbOpen, pOKey);

			if (liMessage < 0)
				return;

			if (liMessage == UWLockRules.FirstKeyMessage + (int)UWLockRules.Outcome.Unlocked)
				fUnlockTriggers(pOSession, pIScene.TrapHosts, pOTarget);

			pIScene.Say(liMessage);
		}

		/// <summary>UseLockpickOn: Picklock + 1 against the lock, a fumble breaks the pick unless Dexterity saves it
		/// (using_punt(ObjectActing, 1, 1): one off a stack).</summary>
		private static void fPickUw2(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOPick, UWObject pOTarget, bool pbCarried,
			UWInventoryModel pOInventory)
		{
			UWPlayerVitals lOVitals = pOSession.PlayerState.Vitals;

			if (lOVitals == null)
				return;

			fResolveLock(pOSession, pOTarget, fDoorOf(pOSession, pOTarget, pbCarried), pbCarried, out UWLockState lODoorLock,
				out UWObject lOLock);

			UWLockRules.PickResult lOResult = UWLockRulesUw2.PickLock(lODoorLock, lOLock != null ? pOTarget : null, lOLock,
				lOVitals.GetSkill(UWPlayerData.Skill.Picklock), lOVitals.Dexterity);

			if (lOResult.Unlocked)
			{
				fUnlockTriggers(pOSession, pIScene.TrapHosts, pOTarget);
				pIScene.PlaySoundAt(UWSoundEffectId.Lockpick, null);
			}

			if (lOResult.Broke && pOInventory != null)
			{
				if (UWStackRules.TryTakeOne(pOPick))
					pOInventory.NotifyChanged();
				else
					pOInventory.RemoveItem(pOPick);
			}

			pIScene.Say(lOResult.MessageIndex);
		}

		/// <summary>UseKeyGem: a treated key gem on the large blackrock gem fuses - the tremor before the lines (do_sfx(4,
		/// ...), per user 2026-11-16), the sounds after, the gem used up.</summary>
		private static void fKeyGem(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOKeyGem, UWObject pOTarget, bool pbCarried,
			UWInventoryModel pOInventory)
		{
			UWPlayerStore lORecord = pOSession.PlayerState.Record;
			UWToolRulesUw2.KeyGemResult lOResult = UWToolRulesUw2.UseKeyGem(pOKeyGem, pOTarget.ID, pbCarried,
				lORecord != null ? lORecord.FileUw2 : null);

			if (lOResult.Fused)
				pIScene.Shake(lOResult.ShakeRounds);

			foreach (int liLine in lOResult.Lines)
				pIScene.Say(liLine);

			if (!lOResult.Fused)
				return;

			pIScene.PlaySoundVolume(UWToolRulesUw2.KeyGemSound, UWToolRulesUw2.KeyGemSoundVolume);
			pIScene.PlaySoundVolume(lOResult.AllUsed ? UWToolRulesUw2.KeyGemAllSound : UWToolRulesUw2.KeyGemAfterSound,
				UWToolRulesUw2.KeyGemAfterSoundVolume);
			UWCarriedUseUw2.UseUp(pOKeyGem, pOInventory);
		}

		private static void fUnlockTriggers(UWGameSession pOSession, IUWTrapHosts pIHosts, UWObject pOTarget)
		{
			if (pIHosts != null)
				pOSession.Game.Traps.SetOff(UWTriggerKind.Unlock, pOTarget, -1, -1, UWTrapRules.Setter.Player, 0, pIHosts);
		}

		// ------------------------------------------------- Both games

		/// <summary>
		/// UsePoleOn, the same in both games: UsingPole off and the status pass (FixPlayerEquips), then a switch (class 0x17)
		/// gets the game's line and the player's use from afar (UseObj(player, switch, 0)), anything else the refusal. The
		/// first game names the class by its category, the second by UWToolRulesUw2.IsSwitch (peSwitches null).
		/// </summary>
		private static void fPole(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOTarget, bool pbCarried,
			UWObject.ObjectCategoryEnum? peSwitches, int piTriggers, int piCannot)
		{
			pOSession.PlayerState.Host?.RequestStatusPass();

			bool lbSwitch = !pbCarried && (peSwitches.HasValue ? pOTarget.GetCategory() == peSwitches.Value
				: UWToolRulesUw2.IsSwitch(pOTarget.ID));

			if (!lbSwitch)
			{
				pIScene.Say(piCannot);

				return;
			}

			pIScene.Say(piTriggers);
			pOSession.Use.Use(pOTarget, false);
		}

		/// <summary>
		/// UseRockHammerOn on a thing in the world (both games, twins Z4): a boulder breaks - "The rock breaks into smaller
		/// pieces." first (both originals say it before the pieces), then the pieces (UWToolRules.BreakRock) put down around
		/// it by the seat; anything else "It seems to have no effect.".
		/// </summary>
		private static void fBreakRock(IUWUseScene pIScene, UWObject pOTarget, UWToolRows pORows)
		{
			System.Collections.Generic.List<UWToolRules.RockPiece> lOPieces = UWToolRules.BreakRock(pOTarget.ID, out bool lbBroken);

			if (!lbBroken)
			{
				pIScene.Say(pORows.NoEffectLine);

				return;
			}

			pIScene.Say(pORows.RockBreaksLine);
			pIScene.BreakRock(pOTarget, pORows, lOPieces);
		}

		private static IUWDoor fDoorOf(UWGameSession pOSession, UWObject pOTarget, bool pbCarried)
		{
			IUWWorld lIWorld = pOSession.World.LevelWorld;

			return !pbCarried && lIWorld != null && lIWorld.Doors != null ? lIWorld.Doors.Find(pOTarget) : null;
		}

		/// <summary>The lock of the target: a door's (the session's door), or the lock object in a thing's chain - in the
		/// level's list for a thing in the world, loaded for a carried one (checkLock walks the chain).</summary>
		private static void fResolveLock(UWGameSession pOSession, UWObject pOTarget, IUWDoor pIDoor, bool pbCarried,
			out UWLockState pODoorLock, out UWObject pOLock)
		{
			pODoorLock = null;
			pOLock = null;

			if (pIDoor != null)
			{
				pODoorLock = pIDoor.LockState;

				return;
			}

			if (pbCarried)
			{
				pOLock = UWLockRules.FindLoadedLock(pOTarget);

				return;
			}

			UWLevel lOLevel = pOSession.World.CurrentLevel;

			if (lOLevel != null)
				pOLock = UWLockRules.FindContainerLock(pOTarget, lOLevel.Masterlist);
		}
	}
}
