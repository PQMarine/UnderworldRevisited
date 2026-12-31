using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWPlayerTerrainRules. Pinned: one swim counter (0x60 on entering, 0 on leaving, a loaded one kept), the swim check
    /// as sink_sink_sink (nothing at or below 0x50, the rise capped at 0x8C), and the lava on the game's PIT ticks - the
    /// same rolls at any frame length, the first on the step onto the lava, none in the boots, a long pause dropped
    /// (Docs/DEVIATIONS.md, Rules: no rule hangs on the frame rate).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckTerrainRules()
        {
            Check.Group("Player terrain (UWPlayerTerrainRules - cleanup step 4.4)");

            CheckSwimCounter();
            CheckLavaRolls();
        }

        private void CheckSwimCounter()
        {
            UWPlayerTerrainRules rules = new UWPlayerTerrainRules(Session);

            rules.UpdateSwimming(true);
            ExpectInt("swim: entering the water sets 0x60 (water_set)", rules.SwimCounter, 0x60);

            rules.UpdateSwimming(false);
            ExpectInt("swim: leaving it sets 0", rules.SwimCounter, 0);

            rules.LoadSwimCounter(0x74);
            rules.UpdateSwimming(true);
            ExpectInt("swim: a counter loaded while swimming is kept (the sunken view)", rules.SwimCounter, 0x74);

            RecordingRandom random = new RecordingRandom();
            UWPlayerTerrainRules shallow = new UWPlayerTerrainRules(Session);

            shallow.LoadSwimCounter(0x50);
            Session.Random.Use(random);

            try
            {
                ExpectInt("swim: at 0x50 the tick's check does nothing", shallow.SwimCheck(0, 32), 0);
                ExpectInt("swim: ... and draws nothing", random.Ranges.Count, 0);
            }
            finally
            {
                Session.Random.Use(null);
            }

            Session.Random.Reseed(31);

            bool capped = true;
            bool damageInRange = true;
            bool drowned = false;

            for (int attempt = 0; attempt < 200; attempt++)
            {
                UWPlayerTerrainRules deep = new UWPlayerTerrainRules(Session);

                deep.LoadSwimCounter(0x8C);

                int damage = deep.SwimCheck(0, 32);

                capped &= deep.SwimCounter == 0x8C;
                damageInRange &= damage == 0 || (damage >= 2 && damage <= 2 + (2 * 4));
                drowned |= damage > 0;
            }

            ExpectBool("swim: at 0x8C a failed check no longer sinks the view", capped, true);
            ExpectBool("swim: above 0x78 the damage is two dice of 3 to 5 sides, or none", damageInRange, true);
            ExpectBool("swim: an unpractised, loaded swimmer drowns", drowned, true);
        }

        /// <summary>The lava's rolls over 10 s of game time in frames of frameTicks.</summary>
        private int LavaRolls(int frameTicks, bool boots)
        {
            UWPlayerTerrainRules rules = new UWPlayerTerrainRules(Session);
            RecordingRandom random = new RecordingRandom();

            Session.Random.Use(random);

            try
            {
                rules.TickLava(0, true, boots, 8, 0.2);

                for (int ticks = 0; ticks < 2560; ticks += frameTicks)
                    rules.TickLava(frameTicks, true, boots, 8, 0.2);
            }
            finally
            {
                Session.Random.Use(null);
            }

            return random.Ranges.Count;
        }

        private void CheckLavaRolls()
        {
            ExpectInt("lava: 1/32 s is 8 PIT ticks", UWPlayerTerrainRules.SecondsToTicks(1f / 32f), 8);
            ExpectInt("lava: 10 s at 144 frames (about 2 ticks a frame): the first roll and one every 8 ticks",
                LavaRolls(2, false), 1 + (2560 / 8));
            ExpectInt("lava: ... the same at 60 frames (4 ticks)", LavaRolls(4, false), 1 + (2560 / 8));
            ExpectInt("lava: ... and at an original frame of 16 ticks", LavaRolls(16, false), 1 + (2560 / 8));
            ExpectInt("lava: the dragon skin boots: no roll at all", LavaRolls(4, true), 0);

            UWPlayerTerrainRules rules = new UWPlayerTerrainRules(Session);
            RecordingRandom random = new RecordingRandom();

            Session.Random.Use(random);

            try
            {
                ExpectInt("lava: the step onto it rolls at once (a sure roll hits)", rules.TickLava(0, true, false, 8, 1.0), 1);
                rules.TickLava(1000, true, false, 8, 1.0);
                ExpectInt("lava: a pause of 1000 ticks rolls once, the backlog dropped", random.Ranges.Count, 2);

                rules.TickLava(4, false, false, 8, 1.0);
                rules.TickLava(4, true, false, 8, 1.0);
                ExpectInt("lava: off it and back, the first roll comes at once again", random.Ranges.Count, 3);
                ExpectInt("lava: never hits at chance 0", rules.TickLava(64, true, false, 8, 0.0), 0);
            }
            finally
            {
                Session.Random.Use(null);
            }

            // THE ROLL IN WHOLE NUMBERS: for every roll of the original's range and a spread of chances (the game's 1/5 as the
            // float it is, thirds, the ends, beyond them) the integer threshold hits exactly the rolls a comparison in doubles hits.
            double[] chances = { 0.0, 1e-9, 1f / 5f, 0.2, 1.0 / 3.0, 0.5, 6553.5 / 32768.0, 0.999, 1.0, 1.5, -0.1 };
            int wrong = 0;

            foreach (double chance in chances)
            {
                int threshold = UWPlayerTerrainRules.RollThreshold(chance);

                for (int roll = 0; roll < UWOriginalRandom.Range; roll++)
                    if ((roll / (double)UWOriginalRandom.Range < chance) != (roll < threshold))
                        wrong++;
            }

            ExpectInt("lava: the integer threshold hits the same rolls as rand() / 0x8000 < chance (every roll, "
                + chances.Length + " chances)", wrong, 0);
        }
    }
}
