#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S OWN NUMBERS OF THE SENTENCES THE SHARED RULES PRINT: the same sentence stands at another place of each
    /// game's block 1 (our numbering, one above the program's). A sentence only one game's own code prints keeps its
    /// constant there (the second game's lock lines with PickLockSecondGame).
    /// </summary>
    public interface IUWTextVariant
    {
        /// <summary>A general sentence's number in this game's block 1, given the first game's number: itself on the first
        /// game; on the second the sentence's own place there, -1 for one it does not know (nothing is said then, rather
        /// than another sentence). The sentences both games' windows say.</summary>
        int GeneralMessage(int firstGameId);

        /// <summary>The game's strings that are pieces of a frame (UWTextFragments), built from the numbers above.</summary>
        IReadOnlyList<UWTextFragments.Use> FragmentUses { get; }

        /// <summary>The compass's report in this game's lines, for a session (UWGameSession.StatusReport).</summary>
        UWStatusReport CreateStatusReport(UWGameSession session);
    }

    /// <summary>
    /// The text facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWTextVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWTextFacts
    {
        public UWTextFacts(int cannotRepairMessage, int repairEstimatePrefix, int repairEstimateInfix, int repairEstimateSuffix, int firstRepairDifficultyWord, int theftMessageBase, int levelUpMessage, int firstTasteMessage, int shrineAdvancedGreatlyMessage, int shrineAdvancedMessage, int firstDirectionMessage, int creatureDetectedMessage, int noCreatureDetectedMessage, int creatureKindDetectedMessage, bool hasTypewriterMarks)
        {
            CannotRepairMessage = cannotRepairMessage;
            RepairEstimatePrefix = repairEstimatePrefix;
            RepairEstimateInfix = repairEstimateInfix;
            RepairEstimateSuffix = repairEstimateSuffix;
            FirstRepairDifficultyWord = firstRepairDifficultyWord;
            TheftMessageBase = theftMessageBase;
            LevelUpMessage = levelUpMessage;
            FirstTasteMessage = firstTasteMessage;
            ShrineAdvancedGreatlyMessage = shrineAdvancedGreatlyMessage;
            ShrineAdvancedMessage = shrineAdvancedMessage;
            FirstDirectionMessage = firstDirectionMessage;
            CreatureDetectedMessage = creatureDetectedMessage;
            NoCreatureDetectedMessage = noCreatureDetectedMessage;
            CreatureKindDetectedMessage = creatureKindDetectedMessage;
            HasTypewriterMarks = hasTypewriterMarks;
        }

        /// <summary>The anvil's "cannot repair" line; the outcomes stand around it (UWRepairRules.ResultMessage).</summary>
        public int CannotRepairMessage { get; }

        /// <summary>The estimate's pieces: "You think it will be ", " to repair the ", the question mark's end
        /// (UWRepairRules.EstimateQuestion).</summary>
        public int RepairEstimatePrefix { get; }

        public int RepairEstimateInfix { get; }

        public int RepairEstimateSuffix { get; }

        /// <summary>The first of the estimate's five difficulty words, "trivial" to "very difficult".</summary>
        public int FirstRepairDifficultyWord { get; }

        /// <summary>The anger lines of a theft, one per attitude from here (UWItemMessages.Angered).</summary>
        public int TheftMessageBase { get; }

        /// <summary>The level-up line (the player variant's).</summary>
        public int LevelUpMessage { get; }

        /// <summary>The first of the five taste lines.</summary>
        public int FirstTasteMessage { get; }

        /// <summary>The shrine's "advanced greatly" and "advanced" pieces; -1 for a game without shrines.</summary>
        public int ShrineAdvancedGreatlyMessage { get; }

        public int ShrineAdvancedMessage { get; }

        /// <summary>"to the North", the first of the eight directions, clockwise.</summary>
        public int FirstDirectionMessage { get; }

        /// <summary>"You detect a creature ", then a few and many (UWMiscSpellRules.GetDetectionLine).</summary>
        public int CreatureDetectedMessage { get; }

        /// <summary>"You detect no monster activity."</summary>
        public int NoCreatureDetectedMessage { get; }

        /// <summary>"You detect " before a creature's kind; -1 for a game that names none.</summary>
        public int CreatureKindDetectedMessage { get; }

        /// <summary>The strings carry typewriter quotation marks and the marks ^ and _ (UWTextLayout.CleanText).</summary>
        public bool HasTypewriterMarks { get; }
    }
}
