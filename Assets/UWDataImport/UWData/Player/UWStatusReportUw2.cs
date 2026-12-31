#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE COMPASS'S REPORT IN THE SECOND GAME (print_info, uw2 ui/GAMESCR.C:64): the hunger and the fatigue, the world
    /// when the player has learnt its name, the time of day. Its own lines in its block 1, and no day count as the
    /// first game's (UWStatusReportUw1); the strings below are the game's, ours count one higher.
    /// </summary>
    public sealed class UWStatusReportUw2 : UWStatusReport
    {
        /// <summary>The second game's report of one session (UWTextVariantUw2.CreateStatusReport).</summary>
        public UWStatusReportUw2(UWGameSession session) : base(session)
        {
        }

        private const int CurrentlyString = 0x44;

        private const int GuessString = 0x48;

        private const int InWorldString = 0x49;

        private const int FirstDaypartString = 0x54;

        private const int FullStopString = 0x60;

        private const int AndString = 0x74;

        private const int FirstHungerString = 0x75;

        private const int LeastFatigueString = 0x83;

        private const int AsleepString = 0x128;

        private const int HungerPerStep = 0x1E;

        private const int FatiguePerStep = 0x17;

        private const int MostFatigueSteps = 5;

        /// <summary>Two hours of game_clock, twelve of them to the day.</summary>
        private const int ClockPerDaypart = 0x1C2000;

        private const int Dayparts = 12;

        private const int LevelsPerWorld = 8;

        /// <summary>quest_bytes[3]: a bit for each world after the first whose name the player knows.</summary>
        private const int KnownWorldsByte = 3;

        /// <summary>The hunger's word: its string in our numbering.</summary>
        public static int HungerWord(int hunger)
        {
            return FirstHungerString + (hunger / HungerPerStep) + 1;
        }

        /// <summary>The fatigue's word: its string in our numbering.</summary>
        public static int FatigueWord(int fatigue)
        {
            return LeastFatigueString - System.Math.Min(MostFatigueSteps, fatigue / FatiguePerStep) + 1;
        }

        /// <summary>The time of day's word: its string in our numbering.</summary>
        public static int DaypartWord(int clock)
        {
            return FirstDaypartString + (int)((uint)clock / ClockPerDaypart % Dayparts) + 1;
        }

        /// <summary>The world's name as the report calls it, in our numbering: an unknown world is "an alternate
        /// dimension", Britannia is always known. -1 when the player knows no world's name yet: no line then.</summary>
        public static int WorldWord(int knownWorlds, int levelNumber)
        {
            if (knownWorlds == 0)
                return -1;

            int world = (levelNumber - 1) / LevelsPerWorld;
            int name = (((knownWorlds << 1) + 1) & (1 << world)) != 0 ? world + 2 : 1;

            return InWorldString + name + 1;
        }

        /// <summary>The first line: "You are currently hungry and rested."</summary>
        public override string ConditionLine()
        {
            UWPlayerRecordUw2? file = Session.PlayerState.Record.FileUw2;

            if (file == null)
                return string.Empty;

            int hunger = file.Hunger;
            int fatigue = file.Fatigue;
            int awake = file.IsInVoid ? AsleepString + 1 : FatigueWord(fatigue);

            return Texts.General(CurrentlyString + 1) + Texts.General(HungerWord(hunger)) + Texts.General(AndString + 1) + Texts.General(awake)
                + Texts.General(FullStopString + 1);
        }

        /// <summary>The report's lines, in order. The scroll is not wiped: a blank line first and one last, a second
        /// one last when the world's line is missing, so it always takes five lines, all the box has, and what stood
        /// there scrolls away.</summary>
        public override IReadOnlyList<string> Lines(int dungeonLevel)
        {
            UWPlayerRecordUw2? file = Session.PlayerState.Record.FileUw2;

            if (file == null)
                return new string[0];

            List<string> lines = new List<string> { BlankLine, ConditionLine() };
            int world = WorldWord(file.Record[UWPlayerRecordUw2.QuestBytesOffset + KnownWorldsByte], dungeonLevel);

            if (world >= 0)
                lines.Add(Texts.General(InWorldString + 1) + Texts.General(world) + Texts.General(FullStopString + 1));

            lines.Add(Texts.General(GuessString + 1) + Texts.General(DaypartWord(file.GameClock)) + Texts.General(FullStopString + 1));
            lines.Add(BlankLine);

            if (world < 0)
                lines.Add(BlankLine);

            return lines;
        }

        private const int VitalityString = 0x66;

        private const int ManaString = 0x67;

        /// <summary>"You are " and " poisoned.", the degrees from "barely".</summary>
        private const int YouAreString = 0x68;

        private const int PoisonedString = 0x69;

        private const int FirstPoisonDegreeString = 0x61;

        /// <summary>uw2 combat/RUNES.C:156 game_sprint(stab + 0x97).</summary>
        private const int FirstStabilityString = 0x97;

        public override IReadOnlyList<string> FlaskLines(UWClickRules.FlaskPart flask)
        {
            UWPlayerRecordUw2? file = Session.PlayerState.Record.FileUw2;
            List<string> lines = new List<string>();

            if (file == null)
                return lines;

            bool vitality = flask == UWClickRules.FlaskPart.Vitality;

            if (vitality && file.IsPoisoned)
                lines.Add(PoisonLine(file.Poison, YouAreString + 1, FirstPoisonDegreeString + 1, PoisonedString + 1));

            lines.Add(UWText.F("hud.uw2.flask_value", Texts.General((vitality ? VitalityString : ManaString) + 1).TrimEnd(),
                vitality ? file.Vitality : file.Mana, vitality ? file.MaxVitality : file.MaxMana));

            return lines;
        }

        public override string ActiveSpellLine(int slot)
        {
            UWPlayerRecordUw2? file = Session.PlayerState.Record.FileUw2;
            UWPlayerVitals? vitals = Session.PlayerState.Vitals;

            if (file == null || vitals == null || slot < 0 || slot >= vitals.Spells.ActiveSpells.Count)
                return string.Empty;

            return SpellLine(file.ActiveSpellPicture(slot), vitals.Spells.ActiveSpells[slot].Stability, FirstStabilityString + 1);
        }
    }
}
