using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SEQUENCE ON THE CORE (cleanup plan 2, phase G step G-f4c-1, D180 (a), 2026-12-20): a cutscene the rules ask for
	/// in the game (the night's dream, the death's return and end) is the session's while it plays - its number and what
	/// runs after it. The presenter (the scene's cutscene player) shows it and ends it at its own end; a run without
	/// pictures (the trace's script, the facade of G-f4c-2) ends it itself. It holds what was held before: the death's
	/// clock is the death seat's hold (UWClockHolds' death hold), the dream holds nothing. Until G-f4c-1 the cutscene player
	/// alone knew a sequence played and called the waiting seat back.
	///
	/// ONE AT A TIME: a sequence asked while one plays takes its place, and the one before is forgotten with what was to run
	/// after it (the cutscene player's Stop did the same).
	/// </summary>
	public sealed class UWSessionSequence
	{
		private Action mfThen;

		/// <summary>A sequence plays.</summary>
		public bool IsPlaying { get; private set; }

		/// <summary>The cutscene playing or played last, -1 before the first.</summary>
		public int Cutscene { get; private set; } = -1;

		/// <summary>Counts the sequences asked: the presenter's end of one belongs to it alone.</summary>
		public int Serial { get; private set; }

		/// <summary>The sequence of this serial ended (by the presenter or by the run): its picture goes.</summary>
		public event Action<int> Ended;

		/// <summary>The sequence begins; pfThen runs at its end (not when another takes its place). Returns its serial.</summary>
		public int Play(int piCutscene, Action pfThen)
		{
			Serial++;
			Cutscene = piCutscene;
			IsPlaying = true;
			mfThen = pfThen;

			return Serial;
		}

		/// <summary>The sequence playing ends: its picture goes (Ended), then what was to run after it. Nothing when none
		/// plays.</summary>
		public void End()
		{
			if (!IsPlaying)
				return;

			IsPlaying = false;

			Action lfThen = mfThen;

			mfThen = null;
			Ended?.Invoke(Serial);
			lfThen?.Invoke();
		}
	}

	public sealed partial class UWGameSession
	{
		private UWSessionSequence mOSequence;

		/// <summary>The cutscene the rules asked for, while it plays (G-f4c-1, D180 (a)).</summary>
		public UWSessionSequence Sequence => mOSequence ?? (mOSequence = new UWSessionSequence());
	}
}
