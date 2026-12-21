namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S TRAP STEPS (phase 0 step 2, 2026-10-28): what UWFishing and UWTrapRules did
	/// at these steps until then, moved here unchanged.
	/// </summary>
	public sealed class UWTrapVariantUw1 : IUWTrapVariant
	{
		/// <summary>A bite when a roll of 0 to 4 gives 0; the tracking skill plays no part.</summary>
		public const int BiteOneIn = 5;

		public bool Bites(int piTrackSkill)
		{
			return UWRandom.Next(BiteOneIn) == 0;
		}

		public bool SwapsLock(int piTrapOwner)
		{
			return true;
		}

		/// <summary>The move trigger alone.</summary>
		public bool IsMoveTrigger(int piObjectId)
		{
			return piObjectId == UWObjectMechanics.MoveTriggerId;
		}

		public bool MaySetOff(UWObject pOTrigger, UWTrapRules.Setter peSetter)
		{
			return UWTrapRules.MaySetOff(pOTrigger, peSetter);
		}

		/// <summary>None: the first game's doors set off no trigger of their own.</summary>
		public int DoorTriggerMode(bool pbOpening)
		{
			return -1;
		}

		/// <summary>None: a thing at rest is no arrival in the first game's rules.</summary>
		public int RestingThingPlateMode => -1;

		public bool FireTriggersOfDestroyed(UWObject pOSwitch, UWObject pOTrigger, IUWTrapHosts pIHosts)
		{
			return UWTrapRules.FireTraps(pOTrigger, pOSwitch, pIHosts.ThroughInteraction());
		}

		public bool FireTrapInTile(UWObject pOTrap, int piTileX, int piTileY, IUWTrapHost pIHost)
		{
			return UWTrapRules.FireTrapInTile(pOTrap, piTileX, piTileY, pIHost);
		}

		public int ChainTriggerIdMask => 0x1F0;

		public bool IsTimerTrigger(int piObjectId)
		{
			return false;
		}

		public int ArrowSound => -1;

		public int CrystalBallBlindSearch => -1;

		public bool SpellTrapCastsOnPlayer(int piMajorClass)
		{
			return piMajorClass == UWTrapRules.HealSpellClass || piMajorClass == UWTrapRules.SpecialSpellClass;
		}

		/// <summary>The first game's own trigger walks through the interaction (D50); no close or unlock triggers.</summary>
		public bool SetOff(UWTriggerKind peKind, UWObject pOThing, int piTileX, int piTileY, UWTrapRules.Setter peSetter,
			int piSearchSkill, IUWTrapHosts pIHosts)
		{
			IUWTrapHost lIHost = pIHosts.ThroughInteraction();

			switch (peKind)
			{
				case UWTriggerKind.Use:
					return UWTrapRules.TryFireSwitch(pOThing, lIHost);
				case UWTriggerKind.CarriedUse:
					return UWTrapRules.TryFireCarriedUseTrigger(pOThing, lIHost);
				case UWTriggerKind.Look:
					return UWTrapRules.TryFireLookTrigger(pOThing, lIHost, piSearchSkill);
				case UWTriggerKind.RevealLook:
					return UWTrapRules.TryFireLookTriggerInChain(pOThing, lIHost, piSearchSkill);
				case UWTriggerKind.PickUp:
					return UWTrapRules.TryFirePickUpTrigger(pOThing, lIHost);
				case UWTriggerKind.Open:
					return UWTrapRules.TryFireOpenTrigger(pOThing, lIHost, peSetter);
				case UWTriggerKind.Move:
					return FireMoveTrigger(pOThing, lIHost);
				default:
					return false;
			}
		}
	
		public bool DetectsTrap(UWGameSession pOSession, UWObject pOThing, int piSearchSkill)
		{
			UWLevel lOLevel = pOSession.World.CurrentLevel;

			return lOLevel != null && UWTrapDisarming.Detect(pOThing, lOLevel.Masterlist, piSearchSkill);
		}

		public string TrapFoundQuestion(DataImport pOData)
		{
			return UWText.General(pOData, UWTrapDisarming.TrapFoundMessage) + " ";
		}

		public bool FireMoveTrigger(UWObject pOTrigger, IUWTrapHost pIHost)
		{
			return UWTrapRules.TryFireMoveTrigger(pOTrigger, pIHost);
		}

		/// <summary>The first game has neither plates nor timers.</summary>
		public void StepPlatesAndTimers(UWMobileWorld pOMobile, IUWWorld pIWorld, UWLevel pOLevel, IUWLateTriggerHost pITriggers,
			long plNow, bool pbTimeFrozen, ref UWLateTriggerReport pOReport)
		{
		}

		public bool OpenTriggerOnDoorOpen => true;

		public bool NightDoorsQuiet => false;

		public bool RunesOnContact => false;
}
}
