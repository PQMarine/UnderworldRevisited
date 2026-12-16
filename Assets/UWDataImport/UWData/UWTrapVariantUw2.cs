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

		public int ArrowSound => 0xA;

		public int CrystalBallBlindSearch => 45;

		public bool SpellTrapCastsOnPlayer(int piMajorClass)
		{
			return piMajorClass == UWSpecialSpellRulesUw2.MajorClass;
		}

		/// <summary>The second game's checkTrap with the kind's mode into its scroll as by the setter; the move trigger and
		/// Reveal's look through UseTrigger (D50).</summary>
		public bool SetOff(UWTriggerKind peKind, UWObject pOThing, int piTileX, int piTileY, UWTrapRules.Setter peSetter,
			int piSearchSkill, IUWTrapHosts pIHosts)
		{
			IUWTrapHost lIHost = pOThing != null ? pIHosts.IntoScroll(peSetter) : null;

			if (lIHost == null)
				return false;

			if (piTileX < 0)
			{
				piTileX = pOThing.TileX;
				piTileY = pOThing.TileY;
			}

			switch (peKind)
			{
				case UWTriggerKind.Move:
					return UWTrapRulesUw2.UseTrigger(null, pOThing, UWTrapRulesUw2.MoveMode, lIHost);
				case UWTriggerKind.RevealLook:
					return UWTrapRulesUw2.RevealLook(pOThing, lIHost, piSearchSkill);
			}

			UWTrapRulesUw2.CheckTrap(pOThing, ModeOf(peKind), piTileX, piTileY, lIHost, piSearchSkill);

			return true;
		}

		/// <summary>checkTrap's mode of a kind (TRIGGER.C).</summary>
		public static int ModeOf(UWTriggerKind peKind)
		{
			switch (peKind)
			{
				case UWTriggerKind.CarriedUse:
				case UWTriggerKind.Use:
					return UWTrapRulesUw2.UseMode;
				case UWTriggerKind.Look:
					return UWTrapRulesUw2.LookMode;
				case UWTriggerKind.PickUp:
					return UWTrapRulesUw2.PickUpMode;
				case UWTriggerKind.Open:
					return UWTrapRulesUw2.OpenMode;
				case UWTriggerKind.Close:
					return UWTrapRulesUw2.CloseMode;
				case UWTriggerKind.Unlock:
					return UWTrapRulesUw2.UnlockMode;
				default:
					return UWTrapRulesUw2.MoveMode;
			}
		}

		/// <summary>The kind of a door's mode (DoorTriggerMode): open or close.</summary>
		public static UWTriggerKind KindOfDoorMode(int piMode)
		{
			return piMode == UWTrapRulesUw2.CloseMode ? UWTriggerKind.Close : UWTriggerKind.Open;
		}
	}
}
