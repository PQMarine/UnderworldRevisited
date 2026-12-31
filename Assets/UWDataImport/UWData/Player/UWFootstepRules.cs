#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FOOTSTEPS' FORMULA, engine-free: make_noise's gap of 0x40 plus 0x1770 divided by (1 plus
    /// momentum divided by 4) PIT ticks, at most 0xC8 - at full run 89 ticks, i.e. 0.35 s, at half
    /// 0.45 s, when sneaking 0.78 s - and the volume offset (momentum >> 5) - 0x10, the same in both
    /// games (UWPlayerNoiseRules, the caller). The momentum comes from the
    /// distance ACTUALLY travelled, not the target velocity - whoever turns on the spot makes no
    /// footsteps: UWSessionMovement.Momentum, from the motion core's place per step.
    /// </summary>
    public static class UWFootstepRules
    {
        /// <summary>The original's momentum at full run (motion_player, 0x3AC).</summary>
        public const int FullMomentum = 0x3AC;

        /// <summary>The longest pause between two steps, in PIT ticks.</summary>
        public const int MaxIntervalTicks = 0xC8;

        /// <summary>The PIT ticks until the next step at this momentum.</summary>
        public static int IntervalTicks(int momentum)
        {
            int ticks = 0x40 + (0x1770 / (1 + (momentum >> 2)));

            return ticks < MaxIntervalTicks ? ticks : MaxIntervalTicks;
        }

        /// <summary>The step's volume offset on the effect's own volume: (speed >> 5) - 0x10, the louder the faster - faint
        /// when slow, +13 at a full run (uw1 motion/PLAYMOVE.C:461, 470, sound/SOUND.C:608 play_effect_here).</summary>
        public static int NoteOffset(int momentum)
        {
            return (momentum >> 5) - 0x10;
        }
    }
}
