using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWShakeRounds, the screen shake's rounds as PLAYMOVE.C runs them - the counter
    /// tested before its decrement, the byte wrapping in the last round (a strong jolt), the
    /// combat shake by 8 at most 3, the tremor by 10 at most 8, an idle channel at 1. In the original a trap's
    /// arrow doing 3 (level 0) shakes the view.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckShakeRounds()
        {
            Check.Group("Screen shake rounds (UWShakeRounds - PLAYMOVE.C set_effect)");

            UWShakeRounds rounds = new UWShakeRounds();

            ExpectInt("shake: nothing running, no round", rounds.Round(), 0);

            // Level 0: set_effect(0x20, 0) - the jolt alone.
            rounds.Start(UWShakeRounds.CombatChannel, 0);
            ExpectInt("shake: level 0 is one jolt at 1 + 3", rounds.Round(), 4);
            ExpectInt("shake: ... and then nothing", rounds.Round(), 0);

            // Level 1: five quiet rounds (counter 4 to 0 after the decrement, by 8 = 0), then the jolt.
            rounds.Start(UWShakeRounds.CombatChannel, 5);
            string roundsText = "";

            for (int at = 0; at < 8; at++)
                roundsText += rounds.Round() + " ";

            Check.Str("shake: level 1 is five weak rounds and the jolt", roundsText.Trim(), "1 1 1 1 1 4 0 0");

            // Level 3: counter 15 - 14..8 give 1, 7..0 give 0, then the jolt.
            rounds.Start(UWShakeRounds.CombatChannel, 15);
            int first = rounds.Round();
            int count = 1;

            while (rounds.AnyRunning && count < 100)
            {
                rounds.Round();
                count++;
            }

            ExpectInt("shake: level 3 starts at 1 + 14 / 8", first, 2);
            ExpectInt("shake: ... and lasts 16 rounds, the last the jolt", count, 16);

            // The tremor (0x28, the Tremor spell): 39 / 10 = 3 plus the idle combat channel's 1.
            rounds.Start(UWShakeRounds.TremorChannel, 0x28);
            ExpectInt("shake: a tremor of 0x28 starts at 3 + 1", rounds.Round(), 4);

            // Both: the combat shake adds its phase to the tremor's amp.
            rounds.Start(UWShakeRounds.CombatChannel, 15);
            ExpectInt("shake: tremor 38 / 10 and combat 14 / 8 add up", rounds.Round(), 3 + 1);

            // The tremor's own last round: 255 / 10 capped at 8, plus the idle 1.
            UWShakeRounds tremor = new UWShakeRounds();

            tremor.Start(UWShakeRounds.TremorChannel, 1);
            ExpectInt("shake: tremor counter 1 - first round 0 / 10 + 1", tremor.Round(), 1);
            ExpectInt("shake: ... its last round the jolt, 8 + 1", tremor.Round(), 9);
            ExpectInt("shake: ... then nothing", tremor.Round(), 0);
        }
    }
}
