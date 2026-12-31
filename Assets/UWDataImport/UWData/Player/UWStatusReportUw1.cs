#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The four lines that appear in the original on a click on the compass:
    ///
    ///     You are currently well fed and wide awake.
    ///     You are on the fifth level of the Abyss.
    ///     It is the eleventh day of your imprisonment.
    ///     You guess that it is currently night.
    ///
    /// The structure is in the reference
    /// (uimanager_compass.StatusMessageUW1), including all numbers in string block 1:
    ///
    ///    65  "You are currently "        104 " and "
    ///    66  "You are on the "            67 " level of the Abyss."
    ///    68  "It is the "                 69 " day of your imprisonment."
    ///    70  the replacement line when more than a hundred days have passed
    ///    71  "You guess that it is currently "
    ///    72..83   the twelve parts of the day, "night" to "night"
    ///   105..113  nine levels of hunger, from "starving" to "satiated"
    ///   114..119  six levels of fatigue, from "fatigued" to "wide awake"
    ///   412..     the ordinals, "first" upwards
    ///
    /// ALL NUMBERS ARE ONE ABOVE THOSE OF THE REFERENCE - that is the usual project +1
    /// by which our parsed string blocks are shifted against the game's numbering.
    /// The values here are read off a printout of the block, not derived.
    ///
    /// The ordinals serve twice: for the level with 411 + level (the level counts from
    /// one, so 416 for the fifth, "fifth") and for the day with 412 + elapsed days
    /// (so after ten days 422, "eleventh").
    /// </summary>
    public sealed class UWStatusReportUw1 : UWStatusReport
    {
        /// <summary>The first game's report of one session (UWTextVariantUw1.CreateStatusReport).</summary>
        public UWStatusReportUw1(UWGameSession session) : base(session)
        {
        }

        private const int YouAreCurrently = 65;
        private const int YouAreOnThe = 66;
        private const int LevelOfTheAbyss = 67;
        private const int ItIsThe = 68;
        private const int DayOfYourImprisonment = 69;
        private const int UncountableDays = 70;
        private const int YouGuessItIs = 71;
        private const int FirstDaypart = 72;
        private const int And = 104;
        private const int FirstHunger = 105;

        /// <summary>The fatigue texts count BACKWARDS: 119 is "wide awake", 114 is
        /// "fatigued".</summary>
        private const int LeastFatigue = 119;

        /// <summary>"first". The level uses it as 411 + level, the day as 412 + days.
        /// </summary>
        private const int FirstOrdinal = 412;

        /// <summary>After this many days the original stops counting.</summary>
        private const int UncountableAfterDays = 100;

        /// <summary>How finely the two bars break down into text levels - values of the reference.
        /// </summary>
        private const int HungerPerStep = 30;

        private const int FatiguePerStep = 23;

        private const int MostFatigueSteps = 5;

        /// <summary>Line one: hunger and fatigue.</summary>
        public override string ConditionLine()
        {
            UWPlayerVitals? vitals = Session.PlayerState.Vitals;

            return vitals != null ? GetConditionLine(vitals.Needs.Hunger, vitals.Needs.Fatigue) : string.Empty;
        }

        /// <summary>The four lines, in order, after a blank one (print_info, ui/INTERACT.C:109, prints a line feed first and
        /// does not wipe the scroll): five lines, all the box has, so what stood there scrolls away.</summary>
        public override IReadOnlyList<string> Lines(int dungeonLevel)
        {
            int clock = Session.PlayerState.Vitals?.ClockValue ?? 0;

            return new[] { BlankLine, ConditionLine(), GetLevelLine(dungeonLevel), GetDayLine(clock), GetTimeLine(clock) };
        }

        /// <summary>The condition line for a hunger and a fatigue.</summary>
        public string GetConditionLine(int hunger, int fatigue)
        {
            int fatigueSteps = System.Math.Min(MostFatigueSteps, fatigue / FatiguePerStep);

            return Texts.General(YouAreCurrently)
                + Texts.General(FirstHunger + (hunger / HungerPerStep))
                + Texts.General(And)
                + Texts.General(LeastFatigue - fatigueSteps)
                + ".";
        }

        /// <summary>Line two: which level one is on.</summary>
        public string GetLevelLine(int dungeonLevel)
        {
            return Texts.General(YouAreOnThe)
                + Texts.General(FirstOrdinal - 1 + dungeonLevel)
                + Texts.General(LevelOfTheAbyss);
        }

        /// <summary>Line three: which day of the imprisonment it is.</summary>
        public string GetDayLine(int clockValue)
        {
            int days = UWGameClock.GetDays(clockValue);

            if (days > UncountableAfterDays)
                return Texts.General(UncountableDays);

            return Texts.General(ItIsThe)
                + Texts.General(FirstOrdinal + days)
                + Texts.General(DayOfYourImprisonment);
        }

        /// <summary>Line four: the estimated time of day, with the full stop the original puts
        /// after the daypart (print_info, ui/INTERACT.C:130: string 0x53 as the third part).</summary>
        public string GetTimeLine(int clockValue)
        {
            return Texts.General(YouGuessItIs)
                + Texts.General(FirstDaypart + UWGameClock.GetDaypart(clockValue))
                + ".";
        }

        private const int VitalityMessage = 90;

        private const int ManaMessage = 91;

        /// <summary>"You are " and " poisoned.", the degrees from "barely".</summary>
        private const int YouAreMessage = 92;

        private const int PoisonedMessage = 93;

        private const int FirstPoisonDegreeMessage = 85;

        private const int FirstStabilityMessage = 138;

        /// <summary>Between number and maximum there is simply this word. No string entry exists for it - the reference
        /// hard-codes it the same way.</summary>
        private static string OutOfText => UWText.T("msg.flask.out_of");

        public override IReadOnlyList<string> FlaskLines(UWClickRules.FlaskPart flask)
        {
            UWPlayerVitals? vitals = Session.PlayerState.Vitals;
            List<string> lines = new List<string>();

            if (vitals == null)
                return lines;

            bool vitality = flask == UWClickRules.FlaskPart.Vitality;

            if (vitality && vitals.Poison > 0)
                lines.Add(PoisonLine(vitals.Poison, YouAreMessage, FirstPoisonDegreeMessage, PoisonedMessage));

            // The entry ends with a space.
            string start = Texts.General(vitality ? VitalityMessage : ManaMessage);

            if (start.Length > 0)
                lines.Add(start + (vitality ? vitals.CurrentHP : vitals.CurrentMana) + OutOfText + (vitality ? vitals.MaxHP : vitals.MaxMana));

            return lines;
        }

        public override string ActiveSpellLine(int slot)
        {
            UWPlayerVitals? vitals = Session.PlayerState.Vitals;

            if (vitals == null || slot < 0 || slot >= vitals.Spells.ActiveSpells.Count)
                return string.Empty;

            UWActiveSpellEffect spell = vitals.Spells.ActiveSpells[slot];

            return SpellLine(UWRunicMagic.GetIconIndex(spell.MajorClass, spell.MinorClass), spell.Stability, FirstStabilityMessage);
        }
    }
}
