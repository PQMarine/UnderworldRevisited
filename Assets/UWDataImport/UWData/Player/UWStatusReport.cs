#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT THE SCREEN SAYS OF THE PLAYER'S STATE: the compass's report (print_info), a flask's value and an active spell's
    /// name with how long it has left. Each game has its own lines at its own numbers (UWStatusReportUw1,
    /// UWStatusReportUw2); the session holds its game's (UWGameSession.StatusReport).
    /// </summary>
    public abstract class UWStatusReport
    {
        protected UWStatusReport(UWGameSession session)
        {
            Session = session;
        }

        /// <summary>The effects' names by the icon's number in block 6 (uw2 combat/RUNES.C:148, 0x180; [6:402] is "Light",
        /// whose icon is 17).</summary>
        private const int EffectNamesBlock = 6;

        private const int FirstEffectName = 385;

        /// <summary>Stability up to two is nearly done, up to ten unstable, above it stable (combat/RUNES.C of both
        /// games).</summary>
        private const int NearlyDoneUpTo = 2;

        private const int UnstableUpTo = 10;

        /// <summary>An empty line of the scroll: a space, the log drops an empty message.</summary>
        protected const string BlankLine = " ";

        protected UWGameSession Session { get; }

        protected UWGameTexts Texts => Session.Texts;

        /// <summary>The line on hunger and fatigue - the help window shows it too.</summary>
        public abstract string ConditionLine();

        /// <summary>The whole report, in order, for the dungeon level the player is on (counted from 1).</summary>
        public abstract IReadOnlyList<string> Lines(int dungeonLevel);

        /// <summary>A flask's lines: the value, now and most; before the vitality's how poisoned the character is. None
        /// without a character.</summary>
        public abstract IReadOnlyList<string> FlaskLines(UWClickRules.FlaskPart flask);

        /// <summary>An active spell's name and how long it has left ("Light is stable"); empty for no spell there.</summary>
        public abstract string ActiveSpellLine(int slot);

        /// <summary>"You are ", the degree, " poisoned."</summary>
        protected string PoisonLine(int poison, int youAre, int firstDegree, int poisoned)
        {
            return Texts.General(youAre) + Texts.General(firstDegree + UWClickRules.PoisonDegree(poison)) + Texts.General(poisoned);
        }

        /// <summary>firstWord: the message " is nearly done", then " is unstable" and " is stable".</summary>
        protected string SpellLine(int icon, int stability, int firstWord)
        {
            string name = Texts.Block(EffectNamesBlock, FirstEffectName + icon).Trim();

            if (name.Length == 0)
                return string.Empty;

            return name + Texts.General(firstWord + (stability <= NearlyDoneUpTo ? 0 : stability <= UnstableUpTo ? 1 : 2));
        }
    }
}
