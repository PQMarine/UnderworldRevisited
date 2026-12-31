using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S CARRIED WANDS AND POTIONS: UWCarriedSpellRulesUw2 against the original's UseWand, checkSpell and
    /// useNSpellCharges (uw2 obj/OBJUSE.C:229, :353, :492) and UseFood's potions (USEITEMS.C:186).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckUw2CarriedSpells()
        {
            Check.Group("UW2 carried wands and potions: UseWand, checkSpell, useNSpellCharges");

            List<string> casts = new List<string>();
            bool Cast(int major, int effect)
            {
                casts.Add(major + "/" + effect);

                return true;
            }

            // A wand with two charges of spell 17 (link 17: major bits 0 -> -1, cast by number).
            UWObject spell = new UWObject(UWEnchantSpellRulesUw2.SpellObjectId) { Quality = 2, Quantity = 17, Flags = 0x4 };
            UWObject wand = new UWObject(UWCarriedSpellRulesUw2.FirstWand) { Quantity = 1 };
            wand.SetContents(new List<UWObject> { spell });

            Session.Random.Use(new ScriptedAreaRandom(9, 9, 9, 0));

            try
            {
                Session.CarriedSpellRulesUw2.ClearWait();

                const int Clock = 100000;
                List<string> results = new List<string>();

                results.Add(Session.CarriedSpellRulesUw2.UseWand(wand, Clock, Cast, out bool cracked1) + ":" + spell.Quality + (cracked1 ? "!" : ""));
                results.Add(Session.CarriedSpellRulesUw2.UseWand(wand, Clock + UWCarriedSpellRulesUw2.CastWait - 1, Cast, out bool cracked2) + ":" + spell.Quality + (cracked2 ? "!" : ""));
                results.Add(Session.CarriedSpellRulesUw2.UseWand(wand, Clock + UWCarriedSpellRulesUw2.CastWait, Cast, out bool cracked3) + ":" + spell.Quality + (cracked3 ? "!" : ""));

                // Quality 0: decode draws 9 (not missed), the spend past 0 draws 9 (kept); next decode 9, the spend 0 (deleted).
                results.Add(Session.CarriedSpellRulesUw2.UseWand(wand, Clock + (2 * UWCarriedSpellRulesUw2.CastWait), Cast, out bool cracked4) + ":" + spell.Quality + (cracked4 ? "!" : ""));
                results.Add(Session.CarriedSpellRulesUw2.UseWand(wand, Clock + (3 * UWCarriedSpellRulesUw2.CastWait), Cast, out bool cracked5) + (cracked5 ? "!" : "") + ":0x" + wand.ID.ToString("X2"));

                Check.Str("wand: two charges, the wait of 0x2FD, empty at 0, deleted 4 in 10 past it, then the crack (id + 4)",
                    string.Join(" ", results), "Cast:1 NotReady:1 Cast:0 Cast:0 Cast!:0x9C");
                Check.Str("wand: cast by number (major -1) with the link's low six bits", string.Join(" ", casts), "-1/17 -1/17 -1/17 -1/17");

                // A broken wand does nothing.
                casts.Clear();
                Check.Str("broken wand: nothing", Session.CarriedSpellRulesUw2.UseWand(wand, Clock + (9 * UWCarriedSpellRulesUw2.CastWait), Cast, out bool _) + " " + casts.Count,
                    "None 0");

                // A potion (red, 0xE5) with its spell in itself: a quantity bit, the enchanted flag, 512 + 17. UseFood clears the wait.
                casts.Clear();
                UWObject potion = new UWObject(0xE5) { HasQuantity = true, Quantity = 512 + 17, Flags = 0x4 | 0x8 };
                int at = Clock + (20 * UWCarriedSpellRulesUw2.CastWait);
                string first = Session.CarriedSpellRulesUw2.CheckSpell(potion, at, Cast).ToString();
                Session.CarriedSpellRulesUw2.ClearWait();
                Check.Str("potion: drunk on use, its spell in itself, and again at once after the wait is cleared",
                    UWFoodUw2.IsEatenOnUse(0xE5) + " " + first + " " + Session.CarriedSpellRulesUw2.CheckSpell(potion, at + 1, Cast) + " "
                    + string.Join(" ", casts), "True Cast Cast -1/17 -1/17");
            }
            finally
            {
                Session.Random.Use(null);
                Session.CarriedSpellRulesUw2.ClearWait();
            }

            CheckThingSpellWait();
        }

        /// <summary>
        /// THE WAIT ON THE SESSION'S CLOCK (UWThingSpellWait, both games): nextSpellTime = game_clock + 0x2FD (uw1
        /// obj/USEITEMS.C:1059-1063), the clock the scheduler's running time plus 0x40 for every easy step (PLAYMOVE.C:304) -
        /// twelve easy steps (0x300) end the wait at once -, and a new session starts without a wait (reset_times,
        /// UWEDIT.C:375).
        /// </summary>
        private void CheckThingSpellWait()
        {
            UWGameSession before = Session;

            try
            {
                UWGameSession session = new UWGameSession(UWGameProfiles.Uw2);
                Session = session;

                // Frame by frame: one advance counts 0x40 ticks at most (the game clock's cap).
                void Run(int ticks)
                {
                    for (int left = ticks; left > 0; left -= UWWorldScheduler.MaxTicksPerAdvance)
                        session.Schedule.Advance(System.Math.Min(left, UWWorldScheduler.MaxTicksPerAdvance), true);
                }

                Run(1000);
                Session.ThingSpellWait.Start();

                bool atOnce = Session.ThingSpellWait.IsWaiting;

                Run(UWThingSpellWait.Wait - 1);

                bool justBefore = Session.ThingSpellWait.IsWaiting;

                session.Schedule.Advance(1, true);

                bool atTheWait = Session.ThingSpellWait.IsWaiting;

                Session.ThingSpellWait.Start();

                for (int step = 0; step < 11; step++)
                    session.Schedule.AddEasyStep();

                bool elevenSteps = Session.ThingSpellWait.IsWaiting;

                session.Schedule.AddEasyStep();

                bool twelveSteps = Session.ThingSpellWait.IsWaiting;

                Session.ThingSpellWait.Start();
                Session = new UWGameSession(UWGameProfiles.Uw2);

                Check.Str("thing spell wait: after a cast, 0x2FD - 1 ticks on, 0x2FD; 11 and 12 easy steps; a new session",
                    atOnce + " " + justBefore + " " + atTheWait + " " + elevenSteps + " " + twelveSteps + " "
                    + Session.ThingSpellWait.IsWaiting, "True True False True False False");
            }
            finally
            {
                Session = before;
            }
        }
    }
}
