using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWVoidRules. Pinned: EtherealVoidSpecialEffects_seg008_150's
    /// one-in-32 roll, the drain by the hit points, the quake's eleven in twelve and the compass, in
    /// UW.EXE's order of draws; and the ticks at 32 a second on the game's PIT ticks at any frame
    /// length.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckVoidRules()
        {
            Check.Group("The Void (UWVoidRules - cleanup step 4.5)");

            UWVoidRules fastRules = new UWVoidRules();
            UWVoidRules slowRules = new UWVoidRules();
            int fast = 0;
            int slow = 0;

            for (int frame = 0; frame < 128; frame++)
                fast += fastRules.Advance(2, 32f);

            for (int frame = 0; frame < 16; frame++)
                slow += slowRules.Advance(16, 32f);

            ExpectBool("void: a second of game time is 32 ticks, at 144 frames as at 16",
                fast == 32 && slow == 32, true);
            ExpectInt("void: a rate of zero runs none", new UWVoidRules().Advance(256, 0f), 0);

            ExpectVoidTick("void: an effect above 100 hit points drains 0 to 5, quakes 15 + 0..29, turns the compass",
                150, new[] { 0, 4, 5, 7, 9 }, true, 4, 22, 9, "32768 6 12 30 16");
            ExpectVoidTick("void: above 20 a one-in-four roll, then 0 to 2", 30, new[] { 0, 0, 2, 1, 3, 5 }, true, 2, 18, 5,
                "32768 32768 3 12 30 16");
            ExpectVoidTick("void: at 1 hit point no drain, one in twelve no quake", 1, new[] { 0, 0, 4 }, true, 0, 0, 4,
                "32768 12 16");
            ExpectVoidTick("void: 31 of 32 ticks bring nothing", 150, new[] { 1 }, false, 0, 0, 0, "32768");
        }

        private void ExpectVoidTick(string name, int hitPoints, int[] draws, bool effect, int drain,
            int quake, int compass, string ranges)
        {
            RecordingRandom random = new RecordingRandom(draws);

            Session.Random.Use(random);

            try
            {
                bool hasEffect = UWVoidRules.Tick(Session.Random, hitPoints, out UWVoidRules.Effect tickEffect);

                ExpectBool(name, hasEffect == effect && tickEffect.Drain == drain && tickEffect.QuakeTicks == quake
                    && tickEffect.CompassStep == compass, true);
                Check.Str(name + " (the draws)", string.Join(" ", random.Ranges), ranges);
            }
            finally
            {
                Session.Random.Use(null);
            }
        }
    }
}
