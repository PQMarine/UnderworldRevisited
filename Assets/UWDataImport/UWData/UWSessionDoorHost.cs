namespace UWDataImport.UWData
{
	/// <summary>
	/// THE DOORS' HOST ON THE SESSION (cleanup plan 2 phase G step G-f4a, 2026-12-20; the scene's UWDoorHost until then, which
	/// read the loader): the session's level, the door's trap and open trigger set off through the game's SetOff with the
	/// trap hosts of the scene's world seat (none without a picture: then nothing goes off), the motion's closed-door test.
	/// </summary>
	public sealed class UWSessionDoorHost : IUWDoorHost
	{
		private readonly UWGameSession mOSession;

		public UWSessionDoorHost(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		public UWLevel Level => mOSession != null ? mOSession.World.CurrentLevel : null;

		public UWGameSession Session => mOSession;

		public void CheckDoorTrap(UWObject pODoor, int piMode, UWTrapRules.Setter peSetter)
		{
			fSetOff(UWTrapVariantUw2.KindOfDoorMode(piMode), pODoor, peSetter);
		}

		public void FireOpenTrigger(UWObject pODoor, UWTrapRules.Setter peOpener)
		{
			fSetOff(UWTriggerKind.Open, pODoor, peOpener);
		}

		public bool ClosedDoorBlocked(UWObject pODoor)
		{
			UWSessionMotion lOMotion = mOSession != null ? mOSession.World.Motion : null;

			return pODoor != null && lOMotion != null && lOMotion.Mobile.ClosedDoorBlocked(pODoor);
		}

		/// <summary>The one entry of a trigger set off (IUWTrapVariant.SetOff), through the seat's trap hosts.</summary>
		private void fSetOff(UWTriggerKind peKind, UWObject pODoor, UWTrapRules.Setter peSetter)
		{
			IUWTrapHosts lIHosts = mOSession != null ? mOSession.World.Traps.Hosts : null;

			if (pODoor != null && lIHosts != null)
				mOSession.Game.Traps.SetOff(peKind, pODoor, -1, -1, peSetter, 0, lIHosts);
		}
	}
}
