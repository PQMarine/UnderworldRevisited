namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S TRAP STEPS (G3 part H1, 2026-11-13): the fishing bite and the door trap's lock, from Underworld
	/// Exhumed's uw2 sources.
	/// </summary>
	public sealed class UWTrapVariantUw2 : IUWTrapVariant
	{
		/// <summary>go_fish (WORLDEV.C:538): no luck when rand() % 5 is above (Track + 7) / 8.</summary>
		public bool Bites(int piTrackSkill)
		{
			return UWRandom.Next(5) <= (piTrackSkill + 7) / 8;
		}

		/// <summary>TRAP_DOOR (TRIGGER.C:594): the lock is swapped only when the trap's owner is set.</summary>
		public bool SwapsLock(int piTrapOwner)
		{
			return piTrapOwner != 0;
		}

		/// <summary>do_objhit (OBJPHYS.C:179): every trigger class (0x1A0-0x1BF) is handed UseTrigger with mode 0, so the
		/// hidden move trigger 0x1B0 too; its own setter test decides (a thing needs id bit 9).</summary>
		public bool IsMoveTrigger(int piObjectId)
		{
			return UWTrapRulesUw2.IsTrigger(piObjectId) && UWTrapRulesUw2.ModeOf(piObjectId) == UWTrapRulesUw2.MoveMode;
		}

		public bool MaySetOff(UWObject pOTrigger, UWTrapRules.Setter peSetter)
		{
			return UWTrapRulesUw2.MaySetOff(pOTrigger, peSetter);
		}

		public int DoorTriggerMode(bool pbOpening)
		{
			return pbOpening ? UWTrapRulesUw2.OpenMode : UWTrapRulesUw2.CloseMode;
		}

		/// <summary>set_phys_data's enter, then the plates.</summary>
		public int RestingThingPlateMode => UWTrapRulesUw2.EnterMode;

		public bool FireTriggersOfDestroyed(UWObject pOSwitch, UWObject pOTrigger, IUWTrapHosts pIHosts)
		{
			IUWTrapHost lIHost = pIHosts.IntoScroll(UWTrapRules.Setter.Player);

			return lIHost != null && UWTrapRulesUw2.UseTrigger(pOSwitch, pOTrigger, UWTrapRulesUw2.UseMode, lIHost);
		}

		public bool FireTrapInTile(UWObject pOTrap, int piTileX, int piTileY, IUWTrapHost pIHost)
		{
			return UWTrapRulesUw2.FireWanderingTrap(pOTrap, piTileX, piTileY, pIHost);
		}

		public int ChainTriggerIdMask => 0x1E0;

		public bool IsTimerTrigger(int piObjectId)
		{
			return UWTrapRulesUw2.ModeOf(piObjectId) == UWTrapRulesUw2.TimerMode;
		}
	}
}
