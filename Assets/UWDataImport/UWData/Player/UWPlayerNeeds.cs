#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The player's hunger, fatigue, drink and mushroom: what eating, drinking, sleeping and the five-minute block do to them
    /// (the original's USEITEMS.C, SKILLS.C and PLAYTIME.C). A part of UWPlayerVitals (Needs).
    /// </summary>
    public sealed class UWPlayerNeeds
    {
        private readonly UWPlayerVitals _vitals;

        private readonly UWGameSession _session;

        internal UWPlayerNeeds(UWPlayerVitals vitals, UWGameSession session)
        {
            _vitals = vitals;
            _session = session;
        }

        private UWPlayerFile Record => _vitals.Record;

        /// <summary>A failed sip or the waking after passing out: the view shakes for this many ticks
        /// on the large channel.</summary>
        public event Action<int>? UnsteadyShakeDue;

        // ------------------------------------------------- Hunger and fatigue

        /// <summary>A full belly. Zero is starving.</summary>
        public const int FullHunger = 0xFF;

        /// <summary>How fed the character is, 0 to 255 - HIGH means fed. Drops on the
        /// five-minute tick, see CountFiveMinutes.</summary>
        public int Hunger
        {
            get => Record.Hunger;
            internal set => Record.Hunger = value;
        }

        /// <summary>How tired the character is, 0 to 255 - HIGH means tired. Rises on the
        /// five-minute tick.</summary>
        public int Fatigue
        {
            get => Record.Fatigue;
            private set => Record.Fatigue = value;
        }

        /// <summary>Five-minute blocks since the last meal, 0 to 255 (PLAYER.DAT 0x3B) - see
        /// ChangeHunger.</summary>
        public int MealHealCounter
        {
            get => Record.MealHeal;
            private set => Record.MealHeal = value;
        }

        /// <summary>PLAYER.DAT 0x3C, counted like fatigue and read nowhere we know of.</summary>
        public int Counter3C
        {
            get => Record.Counter3C;
            private set => Record.Counter3C = value;
        }

        public void ClearFatigue()
        {
            Fatigue = 0;
        }

        public void ReduceFatigue(int amount)
        {
            Fatigue = Math.Max(0, Fatigue - amount);
        }

        /// <summary>
        /// Changes hunger, up or down. Fed is 255 - ChangeHunger_ovr143_1107.
        ///
        /// Beyond 255 nothing changes and false comes back (the eater answers "too full"). Below
        /// zero it stops at zero.
        ///
        /// A MEAL HEALS: whenever the change is positive, the player gets back an eighth of the
        /// five-minute blocks since the last meal, at most eight hit points, and the count starts
        /// again. Whoever eats after an hour gets one point, after five hours eight. Byte 0x3B holds the count.
        /// </summary>
        public bool ChangeHunger(int amount)
        {
            int hunger = Hunger + amount;

            if (hunger > FullHunger)
                return false;

            Hunger = Math.Max(0, hunger);

            if (amount > 0)
            {
                // The two numbers are the rule set's (vitals.meal.*).
                UWRulesVitals.MealRules rules = _session.Rules.Vitals.Meal;
                int heal = Math.Min(rules.MaxHeal, MealHealCounter / rules.BlocksPerPoint);

                MealHealCounter = 0;

                if (_vitals.CurrentHP > 0)
                    _vitals.Heal(heal);
            }

            return true;
        }

        /// <summary>The most a meal heals.</summary>
        internal const int MaxMealHeal = 8;

        /// <summary>A meal heals one point per this many five-minute blocks since the last.</summary>
        public const int MealHealBlocksPerPoint = 8;

        /// <summary>Dispel Hunger (xt_spells minor 13, uw2 combat/SPELLS2.C:790): hunger to hunger, the
        /// meal's count to 0.</summary>
        public void FeedTo(int hunger)
        {
            Hunger = Math.Clamp(hunger, 0, 0xFF);
            MealHealCounter = 0;

            _vitals.RaiseVitalsChanged();
        }

        /// <summary>
        /// The five-minute block's share (UWPlayerVitals.TickFiveMinutes): hunger drops by three to six, fatigue and the two
        /// counters beside it rise by one, the drink falls by one.
        /// </summary>
        internal void CountFiveMinutes()
        {
            // The numbers are the rule set's (vitals.hunger.*); the consts are their defaults.
            UWRulesVitals.HungerRules rules = _session.Rules.Vitals.Hunger;

            Hunger = Math.Max(0, Hunger - rules.PerBlockBase - _session.Random.Next(rules.PerBlockRoll));

            // THREE BYTES COUNT UP TOGETHER, each up to 255 (label 363): fatigue 0x3A, the meal
            // heal counter 0x3B and 0x3C.
            Fatigue = Math.Min(0xFF, Fatigue + 1);
            MealHealCounter = Math.Min(0xFF, MealHealCounter + 1);
            Counter3C = Math.Min(0xFF, Counter3C + 1);

            // INTOXICATION BELONGS HERE, not on the minute tick -
            // the original steps it down one in this block (label 31F).
            if (Intoxication > 0)
                Intoxication--;
        }

        /// <summary>What the five minutes take off the hunger: three plus 0 to 3.</summary>
        public const int HungerPerBlockBase = 3;

        public const int HungerPerBlockRoll = 4;

        // ------------------------------------------------- Drink

        /// <summary>How drunk the character is, 0 to 63. Drops by one in the five-minute block
        /// (CountFiveMinutes) and by 32 or 16 during
        /// sleep - see Drink and SleepIntoxicationRelief.</summary>
        public int Intoxication
        {
            get => Record.Drunk;
            private set => Record.Drunk = value;
        }

        /// <summary>Maximum intoxication - six bits in the save game.</summary>
        public const int MaxIntoxication = 0x3F;

        /// <summary>What a sip has caused - see Drink.</summary>
        public enum DrinkResult
        {
            Nothing,
            Refreshing,
            Unsteady,
            PassedOut
        }

        /// <summary>On a critical success the sip even does some good.</summary>
        internal const int DrinkHealAmount = 2;

        /// <summary>Base duration of the shaking after a failed sip.</summary>
        internal const int DrinkShakeBase = 0xA;

        /// <summary>
        /// Drinks something intoxicating and reports what came of it.
        ///
        /// The reference's sequence (food.DrinkLiquid): intoxication rises by the magnitude of
        /// the negative nutrition value - port eight; water (-1) is no drink, the caller leaves it
        /// out as the original does (USEITEMS.C, UWItemUse) -, and then STRENGTH is checked
        /// against the NEW intoxication. The drunker, the harder the check:
        ///
        ///   critical success  a message, plus two points of health
        ///   success           nothing
        ///   failure           the view shakes
        ///   critical failure  the character passes out - sleep with negative duration - and
        ///                     the view shakes afterwards
        ///
        /// The shake lasts intoxication / 6 after a failure, and 10 more after waking from passing out, on the large channel (see
        /// UWScreenShake).
        /// </summary>
        public DrinkResult Drink(int intoxication)
        {
            Intoxication = Math.Clamp(Intoxication + intoxication, 0, MaxIntoxication);

            int check = (int)_session.SkillCheck.Check(_vitals.Skills.Strength, Intoxication);

            if (check >= (int)UWSkillCheck.ResultEnum.CriticalSuccess)
            {
                _vitals.Heal(_session.Rules.Vitals.Drink.HealAmount);

                return DrinkResult.Refreshing;
            }

            if (check > 0)
                return DrinkResult.Nothing;

            // Passing out shakes only AFTER the sleep, with ten more (ShakeAfterPassingOut); a
            // plain failure shakes intoxication / 6 and no base (the eating routine, labels 12EA and
            // 12C0).
            if (check < 0)
                return DrinkResult.PassedOut;

            UnsteadyShakeDue?.Invoke(Intoxication / 6);

            return DrinkResult.Unsteady;
        }

        /// <summary>Lowers intoxication by the given amount, never below zero. Sleep passes
        /// SleepIntoxicationRelief or InterruptedSleepIntoxicationRelief.
        /// </summary>
        public void ReduceIntoxication(int amount)
        {
            Intoxication = Math.Max(0, Intoxication - amount);
        }

        /// <summary>The shaking after waking from a drink: 10 plus intoxication / 6.</summary>
        public void ShakeAfterPassingOut()
        {
            UnsteadyShakeDue?.Invoke(_session.Rules.Vitals.Drink.ShakeBase + (Intoxication / 6));
        }

        /// <summary>How much intoxication a night removes: 32 after a full night, 16 after an
        /// interrupted one, cleared when less is left (Sleep_ovr143_D1F, labels 102F and EB3).</summary>
        public const int SleepIntoxicationRelief = 0x20;

        public const int InterruptedSleepIntoxicationRelief = 0x10;

        // ------------------------------------------------- The mushroom

        /// <summary>
        /// How long the mushroom effect still lasts, 0 to 3. Drops by one on every tick (see
        /// TickHallucination).
        ///
        /// WHAT IS SEEN while it runs is UWHallucinationState - one of three effects, rolled once
        /// (the palette one is built, see UWPaletteCommon). The
        /// counter is stored in the save game. The mushroom raises it by one,
        /// the Hallucination spell of some potions and a scroll sets it to the maximum.
        /// </summary>
        public int Hallucination
        {
            get => Record.Shrooms;
            private set => Record.Shrooms = value;
        }

        /// <summary>Maximum value of the mushroom effect - two bits in the save game.</summary>
        public const int MaxHallucination = 3;

        /// <summary>The mushroom eaten (USEITEMS.C UseFood, which then runs FixPlayerEquips).</summary>
        public void AddHallucination()
        {
            Hallucination = Math.Min(MaxHallucination, Hallucination + 1);

            _vitals.RequestStatusPass();
        }

        /// <summary>Item spell 13/5 writes 3 into the two bits - see UWItemSpellRules (SPELLS.C
        /// do_spell, then FixPlayerEquips).</summary>
        public void StartHallucination()
        {
            Hallucination = MaxHallucination;

            _vitals.RequestStatusPass();
        }

        /// <summary>Sleeping clears the two bits - see UWSleepRules.</summary>
        public void EndHallucination()
        {
            Hallucination = 0;
        }

        /// <summary>The mushrooms' level as a spell sets it (uw2 special_spells 3 to 5, SPELLS.C:978): 0 to
        /// MaxHallucination.</summary>
        public void SetHallucination(int level)
        {
            Hallucination = Math.Clamp(level, 0, MaxHallucination);

            _vitals.RaiseVitalsChanged();
        }

        /// <summary>THE MUSHROOM WEARS OFF ON EVERY TICK, before any counter is looked at
        /// (PlayerUpdates_seg028_2985_13D label 1CD). True when it wore off, which counts as a change (duration_check).</summary>
        internal bool TickHallucination()
        {
            return Hallucination > 0 && --Hallucination == 0;
        }

        // ------------------------------------------------- Restoration

        /// <summary>UWPlayerVitals.Restore's share: the mushrooms and the drink gone, hunger 0xFF, the meal's count, fatigue
        /// and byte 0x3C at 0.</summary>
        internal void Restore()
        {
            Hallucination = 0;
            Intoxication = 0;
            Hunger = FullHunger;
            MealHealCounter = 0;
            Fatigue = 0;
            Counter3C = 0;
        }
    }
}
