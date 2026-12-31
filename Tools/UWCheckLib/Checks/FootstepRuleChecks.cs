using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWFootstepRules, the footsteps' formula. Pinned: the interval 0x40 + 0x1770 / (1 + momentum / 4) PIT ticks capped
    /// at 0xC8 (89 ticks at a full run, 114 at half, the cap when sneaking), the note offset
    /// (momentum >> 5) - 0x10, and the first game's make_noise in the core
    /// (UWPlayerNoiseRules with its rows: a step at any speed, no strokes, no ice sounds). The momentum
    /// from the core's place is TerrainStepChecks'.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckFootstepRules()
        {
            Check.Group("Footsteps (UWFootstepRules - cleanup step 4.7)");

            ExpectInt("footsteps: a full run steps every 89 ticks (0.35 s)", UWFootstepRules.IntervalTicks(UWFootstepRules.FullMomentum), 89);
            ExpectInt("footsteps: half the momentum every 114 (0.45 s)", UWFootstepRules.IntervalTicks(UWFootstepRules.FullMomentum / 2), 114);
            ExpectInt("footsteps: sneaking waits the most, 0xC8 (0.78 s)", UWFootstepRules.IntervalTicks(0x60), UWFootstepRules.MaxIntervalTicks);
            ExpectInt("footsteps: ... and standing too", UWFootstepRules.IntervalTicks(0), UWFootstepRules.MaxIntervalTicks);

            ExpectInt("footsteps: the volume offset at a full run is 0x3AC / 32 - 0x10", UWFootstepRules.NoteOffset(UWFootstepRules.FullMomentum), 29 - 0x10);
            ExpectInt("footsteps: ... standing -0x10", UWFootstepRules.NoteOffset(0), -0x10);

            // The first game's make_noise (uw1 motion/PLAYMOVE.C:430): standing silent, a step at speed 1 (PN.speed != 0),
            // none inside its gap, the other foot after it, the same floor sounds on ice, nothing in the air, no strokes in
            // 30 calls of swimming, an easy step at once.
            UWTerrainFacts first = UWGameProfiles.Uw1.Facts.Terrain;
            UWPlayerNoiseRules noiseRules = new UWPlayerNoiseRules();
            string noise = noiseRules.Call(first, false, false, false, 0, 0, 1000, false, out _) + " "
                + noiseRules.Call(first, false, false, false, 0, 1, 1000, false, out int volume) + "/" + volume + " "
                + noiseRules.Call(first, false, false, false, 0, 1, 1100, false, out _) + " "
                + noiseRules.Call(first, false, false, false, 2, 0x100, 1300, false, out _) + " "
                + noiseRules.Call(first, false, true, false, 0, 0x100, 2000, false, out _) + " "
                + noiseRules.Call(first, false, false, true, 0, 0x100, 2000, false, out _);
            int strokes = 0;

            for (int call = 1; call <= 30; call++)
            {
                if (noiseRules.Call(first, true, false, false, 0, 0x100, 3000, false, out _) >= 0)
                    strokes++;
            }

            string easy = noiseRules.Call(first, false, false, false, 0, 0, 3001, true, out int easyVolume) + "/" + easyVolume;

            Check.Str("uw1 make_noise: standing, a step at speed 1, inside the gap, the other foot on ice, in the air, airborne; strokes; an easy step",
                noise + "; " + strokes + "; " + easy, "-1 1/-16 -1 2 -1 -1; 0; 1/-16");
        }
    }
}
