namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FOOTSTEPS' FORMULA (cleanup step 4.7, 2026-10-18, engine-free out of
	/// UWPlayerMovement.fUpdateFootsteps): make_noise's gap of 0x40 plus 0x1770 divided by (1 plus
	/// momentum divided by 4) PIT ticks, at most 0xC8 - at full run 89 ticks, i.e. 0.35 s, at half
	/// 0.45 s, when sneaking 0.78 s - and the volume offset (momentum >> 5) - 0x10, the same in both
	/// games (UWPlayerNoiseRules, the caller since phase E2 step E9d). The momentum comes from the
	/// distance ACTUALLY travelled, not the target velocity - whoever turns on the spot makes no
	/// footsteps (per user, 2026-09-11): UWSessionMovement.Momentum, from the motion core's place per
	/// step since E9d (from the picture's transform over Unity's time until then).
	/// </summary>
	public static class UWFootstepRules
	{
		/// <summary>The original's momentum at full run (motion_player, 0x3AC).</summary>
		public const int FullMomentum = 0x3AC;

		/// <summary>The longest pause between two steps, in PIT ticks.</summary>
		public const int MaxIntervalTicks = 0xC8;

		/// <summary>The PIT ticks until the next step at this momentum.</summary>
		public static int IntervalTicks(int piMomentum)
		{
			int liTicks = 0x40 + (0x1770 / (1 + (piMomentum >> 2)));

			return liTicks < MaxIntervalTicks ? liTicks : MaxIntervalTicks;
		}

		/// <summary>The step's volume offset on the effect's own volume: (speed >> 5) - 0x10, the louder the faster - faint
		/// when slow, +13 at a full run (uw1 motion/PLAYMOVE.C:461, 470, sound/SOUND.C:608 play_effect_here; cleanup plan 2,
		/// K19, 2026-11-28 per user "Ja, nachbauen" - until then 0xF + (speed >> 5), every step 31 louder; the second game's
		/// UWPlayerNoiseRules, then UWPlayerNoiseRulesUw2, had it right).</summary>
		public static int NoteOffset(int piMomentum)
		{
			return (piMomentum >> 5) - 0x10;
		}
	}
}
