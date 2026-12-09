using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER'S HOST, ONE FOR BOTH GAMES (cleanup plan 2, phase E step E3c, 2026-12-04): what the first game's
	/// UWCharacter and the second game's UWVitalsUw2 each ran with lines of their own around the vitals - the worn
	/// status, made anew when it is stale and on the original's status pass (FixPlayerEquips) with the worn curse's
	/// strike, and the frame's order: the game clock, the player ticks that came due and the status pass (RunFrame).
	/// What differs between the games is the game's policy (IUWPlayerHostPolicy); where the status's motion goes is the
	/// game's around it, told by StatusRefreshed, and its light is the session's player's (UWSessionPlayer, step E3g).
	///
	/// MADE BY THE GAME'S COMPONENT, like the vitals, and handed to the session's player with them
	/// (UWSessionPlayer.TakeHost): one per scene, as the component that runs it. The session making it is phase E's
	/// one game tick (E4).
	/// </summary>
	public sealed class UWPlayerHost
	{
		/// <param name="pbStartsStale">The status is made anew at the first frame (the first game); the second game's first
		/// status waits for its screen's inventory, its policy's.</param>
		/// <param name="piTickPitTicks">The player tick's length in PIT ticks: 21 seconds in the first game
		/// (UWPlayerTick.PitTicks), 20 in the second (UWPlayerVariantUw2.TickPitTicks).</param>
		public UWPlayerHost(bool pbStartsStale, int piTickPitTicks)
		{
			IsStatusStale = pbStartsStale;
			mOTicks = new UWPlayerTickCounter(piTickPitTicks);
		}

		/// <summary>The player tick, counted in PIT ticks of the session's clock (step E1b).</summary>
		private readonly UWPlayerTickCounter mOTicks;

		/// <summary>The PIT ticks handed to the player tick so far, for the smoke run's check against the clock.</summary>
		public long TicksFed => mOTicks.Fed;

		/// <summary>The count starts with time already gone (the first game's first frame after a load,
		/// UWCharacter.mbGameTickPreloadDue).</summary>
		public void PreloadTicks(long plTicks)
		{
			mOTicks.Preload(plTicks);
		}

		/// <summary>
		/// THE PLAYER'S FRAME, ONE ORDER FOR BOTH GAMES (step E3c): what the game does first (the second game's guard of
		/// its record); the status when it is stale; the frame's game time onto the vitals' clock (none while the game is
		/// held or a conversation is open); the game's own after the clock (the first game's count preloaded after a load,
		/// the second game's record clock and paralysis); the player ticks that came due counted; the game's own after
		/// the count (the first game's timer of the last tick, the second game's first status); each tick run with the
		/// carried lights (UWPlayerHostRules.RunPlayerTicks); the status pass; the game's own after the ticks (the second
		/// game's spells, status and record); the noise on the frames' time. Until this step each game's component ran its
		/// own copy of this order.
		/// </summary>
		public void RunFrame(UWSessionClock pOClock)
		{
			if (mIPolicy == null)
				return;

			mIPolicy.OnFrameStart();
			RefreshStatusIfStale();

			int liFrameTicks = mIPolicy.TakeFrameTicks(pOClock);
			UWPlayerVitals lOVitals = mIPolicy.Vitals;

			// THE SAVED GAME TIME RUNS WITH THE CLOCK (step E1c): the frame's game time onto the game clock, as check_physics
			// adds its delta.
			if (lOVitals != null)
				lOVitals.AdvanceClock(liFrameTicks);

			mIPolicy.OnClockAdvanced(liFrameTicks);

			int liTicks = mOTicks.Advance(liFrameTicks);

			mIPolicy.OnTicksCounted(liTicks);

			// After the count: the second game's first status may have come with it, and its inventory is the screen's.
			UWPlayerHostRules.RunPlayerTicks(liTicks, mIPolicy.Vitals, Status, mIPolicy.WornInventory);

			// After the ticks: a spell that ended or a light that went out asks for a pass too.
			RunStatusPass();

			mIPolicy.OnTicksRun(liTicks);

			fTickQuietness(pOClock, mIPolicy.Vitals);
		}

		/// <summary>The clock's running frames at the last frame, in PIT ticks (UWSessionClock.RunTicks).</summary>
		private long mlLastNoiseTicks;

		/// <summary>
		/// THE NOISE ON THE GAME'S CLOCK (cleanup phase 10, 2026-10-26; into the host in step E3c, both games' components
		/// had the same lines): the running frames' PIT ticks since the last frame, handed to UWPlayerVitals.TickQuietness.
		/// The frames' time alone - an easy step is a call of its own (UWPlayerVitals.ReportEasyMovementStep), not its 0x40
		/// ticks; held frames and conversations bring none. A new or loaded game starts its clock again: no time has passed.
		/// </summary>
		private void fTickQuietness(UWSessionClock pOClock, UWPlayerVitals pOVitals)
		{
			if (pOClock == null || pOVitals == null)
				return;

			long llNow = pOClock.RunTicks;
			int liTicks = llNow >= mlLastNoiseTicks ? (int)Math.Min(int.MaxValue, llNow - mlLastNoiseTicks) : 0;

			mlLastNoiseTicks = llNow;
			pOVitals.TickQuietness(liTicks);
		}

		private IUWPlayerHostPolicy mIPolicy;

		/// <summary>The game whose player this runs: its vitals, what is worn and its data.</summary>
		public void Use(IUWPlayerHostPolicy pIPolicy)
		{
			mIPolicy = pIPolicy;
		}

		/// <summary>What the last refresh made of the worn equipment and the active spells (UWArmourProtection.Compute):
		/// the session's player's status (UWSessionPlayer.Status).</summary>
		public UWArmourProtection.Status Status { get; } = new UWArmourProtection.Status();

		/// <summary>
		/// SOMETHING THE STATUS IS MADE OF CHANGED since the last refresh, and the next frame makes it anew (the first
		/// game: every inventory change, the quiet ones too, and a listener of StatusRefreshed that was not there yet;
		/// cleanup step 4.6 - every frame until then). The second game marks nothing: it makes the status anew after a
		/// tick, on the status pass, before a creature's blow and after wear or a repair. NOTHING IS MISSED THAT WAY: a
		/// change without a status pass (a container opened, closed or scrolled, a light burning down a point) cannot change
		/// the status - UWArmourProtection.Compute reads the worn slots and the active spells only, and a light is in a
		/// shoulder slot; the first game's mark on such a change only computes the same status once more.
		/// </summary>
		public bool IsStatusStale { get; private set; }

		/// <summary>A status pass of the original is due: at the frame's end, once however often it was asked.</summary>
		public bool IsStatusPassDue { get; private set; }

		/// <summary>The status was made anew: the session's player takes the light from it (step E3g), the game around the
		/// motion's abilities and the rest. A listener that could not deliver yet marks the status stale.</summary>
		public event Action<UWArmourProtection.Status> StatusRefreshed;

		public void MarkStatusStale()
		{
			IsStatusStale = true;
		}

		/// <summary>The original runs FixPlayerEquips now: a spell began or ended, the mushroom, sleep, a mantra, an
		/// inventory change that is no quiet one, a level change or a load.</summary>
		public void RequestStatusPass()
		{
			IsStatusPassDue = true;
		}

		/// <summary>The status anew from what is worn and cast, its stealth on the vitals (UWPlayerHostRules.ComputeStatus;
		/// nothing without vitals), then told.</summary>
		public void RefreshStatus()
		{
			IsStatusStale = false;

			if (mIPolicy != null)
				UWPlayerHostRules.ComputeStatus(mIPolicy.Vitals, mIPolicy.WornInventory, mIPolicy.Data, Status);

			StatusRefreshed?.Invoke(Status);
		}

		/// <summary>The status when it is stale - the frame's first look at it.</summary>
		public void RefreshStatusIfStale()
		{
			if (IsStatusStale)
				RefreshStatus();
		}

		/// <summary>
		/// THE ORIGINAL'S STATUS PASS, when one is due: the status anew, then the worn curses' summed dice through the
		/// damage pipeline (UWPlayerHostRules.StrikeWornCurse; per user's decision of 2026-10-12, the original's timing).
		/// ONE STRIKE PER FRAME: everything that asked since the last frame strikes once - a single drag can raise
		/// several inventory changes in one frame.
		///
		/// The worn curses strike TOGETHER with their summed dice (UWArmourProtection.Status.CurseDice): the original
		/// rolls each cursed item on its own, but backfire rolls before it looks at the hit points and leaves at least
		/// three, so the dice in the same order give the same hit points either way - only the flash would come twice.
		/// </summary>
		public void RunStatusPass()
		{
			if (!IsStatusPassDue)
				return;

			IsStatusPassDue = false;
			RefreshStatus();

			if (mIPolicy != null)
				UWPlayerHostRules.StrikeWornCurse(mIPolicy.Vitals, Status);
		}
	}

	/// <summary>
	/// WHAT THE PLAYER'S HOST TAKES FROM THE GAME (step E3c): the game's own objects, asked whenever the host needs them
	/// - the first game's inventory is its UWInventory's before the session has it, the second game's its screen's.
	/// </summary>
	public interface IUWPlayerHostPolicy
	{
		/// <summary>The player's vitals, null before the game made them.</summary>
		UWPlayerVitals Vitals { get; }

		/// <summary>What the player wears and carries, as the game's inventory holds it; null before it is there.</summary>
		UWInventoryModel WornInventory { get; }

		/// <summary>The game's data, for the armour's numbers.</summary>
		DataImport Data { get; }

		/// <summary>The frame's game time in PIT ticks (UWSessionClock.FrameTicks: none while held or in a conversation):
		/// the first game the frame's own, the second game's what it missed too (UWRunTicksReader).</summary>
		int TakeFrameTicks(UWSessionClock pOClock);

		/// <summary>Before the status's first look of the frame.</summary>
		void OnFrameStart();

		/// <summary>After the frame's game time went onto the vitals' clock, before the ticks are counted.</summary>
		void OnClockAdvanced(int piFrameTicks);

		/// <summary>After the player ticks that came due were counted, before they run.</summary>
		void OnTicksCounted(int piTicks);

		/// <summary>After the ticks ran and the status pass.</summary>
		void OnTicksRun(int piTicks);
	}
}
