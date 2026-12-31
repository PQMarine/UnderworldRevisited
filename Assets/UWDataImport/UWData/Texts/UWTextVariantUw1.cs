#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S SENTENCE NUMBERS: the constants of the rules that print them, which
    /// stay where they are - the first game's numbers are the shared code's own.
    /// </summary>
    public sealed class UWTextVariantUw1 : IUWTextVariant
    {
        public int GeneralMessage(int firstGameId)
        {
            return firstGameId;
        }

        /// <summary>The shrine's pieces 29 and 30 of block 1.</summary>

        private IReadOnlyList<UWTextFragments.Use>? _uses;

        public IReadOnlyList<UWTextFragments.Use> FragmentUses => _uses ?? (_uses = UWTextFragments.Build(UWGame.Uw1, Facts));

        public UWStatusReport CreateStatusReport(UWGameSession session)
        {
            return new UWStatusReportUw1(session);
        }

        /// <summary>This game's UWTextFacts.</summary>
        public static readonly UWTextFacts Facts = new UWTextFacts(
            cannotRepairMessage: UWRepairRules.CannotRepairMessage,
            repairEstimatePrefix: UWRepairRules.RepairEstimatePrefix,
            repairEstimateInfix: UWRepairRules.RepairEstimateInfix,
            repairEstimateSuffix: UWRepairRules.RepairEstimateSuffix,
            firstRepairDifficultyWord: UWRepairRules.FirstRepairDifficultyWord,
            theftMessageBase: UWCritterRules.TheftMessageBase,
            levelUpMessage: UWPlayerVariantUw1.LevelUpMessage,
            firstTasteMessage: UWItemMessages.FirstTasteMessage,
            shrineAdvancedGreatlyMessage: 29,
            shrineAdvancedMessage: 30,
            firstDirectionMessage: UWStringIds.FirstDirectionMessage,
            creatureDetectedMessage: 0x3B + 1,
            noCreatureDetectedMessage: 0x3E + 1,
            creatureKindDetectedMessage: -1,
            hasTypewriterMarks: true);
    }
}
