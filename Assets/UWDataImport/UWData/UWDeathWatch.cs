using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER'S DEATH, DETECTED (cleanup plan 2, phase E step E4-3, 2026-12-06): both games' death loops (UWDeath,
	/// UWDeathUw2) had the same detection of their own - the vitals' Died marks a death pending (cleanup step 4.3: an
	/// event, not a poll), and the death is due on the first frame its gates let it, if the hit points are still at zero
	/// then (healed in the meantime: no death). Vitals taken while already at zero count as a death, as the poll found it.
	/// What a death does - the first game's spared, resurrection or end, the second game's jail, the Void's waking, the
	/// gem - stays with the flows (E10); they hear DeathDue.
	/// </summary>
	public sealed class UWDeathWatch
	{
		private UWPlayerVitals mOVitals;

		/// <summary>Died came (or the vitals were taken at zero) and the death is not handled yet.</summary>
		public bool IsPending { get; private set; }

		/// <summary>The death is due: the flow of the running game takes it.</summary>
		public event Action DeathDue;

		/// <summary>The vitals to listen to (the session player's). Others than before: listened to instead, the death
		/// pending if they are at zero. None: the pending mark stays for the next ones.</summary>
		public void Watch(UWPlayerVitals pOVitals)
		{
			if (pOVitals == mOVitals)
				return;

			if (mOVitals != null)
				mOVitals.Died -= fOnDied;

			mOVitals = pOVitals;

			if (mOVitals == null)
				return;

			mOVitals.Died += fOnDied;
			IsPending = mOVitals.CurrentHP <= 0;
		}

		/// <summary>Pending again while the hit points are at zero: the second game's waking from the Void leaves them, so
		/// the death comes again where the player lay (player_is_dead asked again on the next frame).</summary>
		public void Rearm()
		{
			IsPending = mOVitals != null && mOVitals.CurrentHP <= 0;
		}

		/// <summary>Lets go of the vitals (the session ends).</summary>
		public void Release()
		{
			Watch(null);
		}

		/// <summary>A pending death taken where pbMayHandle (the gates are open): due if the hit points are still at
		/// zero, DeathDue raised. Shut gates keep it pending.</summary>
		public bool Take(bool pbMayHandle)
		{
			if (!IsPending || !pbMayHandle || mOVitals == null)
				return false;

			IsPending = false;

			if (mOVitals.CurrentHP > 0)
				return false;

			DeathDue?.Invoke();

			return true;
		}

		private void fOnDied()
		{
			IsPending = true;
		}
	}
}
