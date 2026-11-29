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
	}
}
