#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S SENTENCE NUMBERS, read off its STRINGS.PAK, our numbering one above
    /// the program's.
    /// </summary>
    public sealed class UWTextVariantUw2 : IUWTextVariant
    {
        // The sentences both games' windows say (the bag windows run on the second game).

        /// <summary>"You cannot barter a container. Instead, remove the contents you want to trade."</summary>
        private const int CannotBarterContainer = 202;

        /// <summary>"You can only put runes in the rune bag."</summary>
        private const int RunesOnly = 263;

        /// <summary>"That item does not fit."</summary>
        private const int DoesNotFit = 264;

        /// <summary>"There is no place to put that."</summary>
        private const int NoPlaceToPut = 275;

        /// <summary>"Please enter a save file description:" (uw2 game/GAMEWRAP.C:262, 0xB7).</summary>
        private const int SaveDescription = 184;

        /// <summary>"That is too heavy to take." (uw2 conv/BARTER.C:328, 0x10C).</summary>
        private const int TooHeavyToTake = 269;

        public int GeneralMessage(int firstGameId)
        {
            switch (firstGameId)
            {
                case UWStringIds.CannotBarterContainerMessage: return CannotBarterContainer;
                case UWStringIds.RunesOnlyMessage: return RunesOnly;
                case UWStringIds.DoesNotFitMessage: return DoesNotFit;
                case UWStringIds.NoPlaceToPutMessage: return NoPlaceToPut;
                case UWStringIds.SaveDescriptionMessage: return SaveDescription;
                case UWStringIds.TooHeavyToTakeMessage: return TooHeavyToTake;
                default: return -1;
            }
        }

        /// <summary>
        /// THE ANVIL: repair_item, get_rep_diff and do_repair are the first game's in uw2
        /// event/WORLDEV.C, the lines elsewhere in block 1: the estimate 0xE7, 0xE8, 0xE9 and the words from 0xEA, the
        /// outcomes from 0x9C (the first game's 0xD8, 0xD9, 0xDA, 0xDB and 0x8E).
        /// </summary>

        /// <summary>The anger lines: 0xF0 + attitude.</summary>

        /// <summary>The second game has no shrines.</summary>

        private IReadOnlyList<UWTextFragments.Use>? _uses;

        public IReadOnlyList<UWTextFragments.Use> FragmentUses => _uses ?? (_uses = UWTextFragments.Build(UWGame.Uw2, Facts));

        public UWStatusReport CreateStatusReport(UWGameSession session)
        {
            return new UWStatusReportUw2(session);
        }

        /// <summary>This game's UWTextFacts.</summary>
        public static readonly UWTextFacts Facts = new UWTextFacts(
            cannotRepairMessage: 0x9C + 1,
            repairEstimatePrefix: 0xE7 + 1,
            repairEstimateInfix: 0xE8 + 1,
            repairEstimateSuffix: 0xE9 + 1,
            firstRepairDifficultyWord: 0xEA + 1,
            theftMessageBase: 0xF0 + 1,
            levelUpMessage: UWPlayerVariantUw2.LevelUpMessage,
            firstTasteMessage: UWFoodUw2.FirstTasteMessage,
            shrineAdvancedGreatlyMessage: -1,
            shrineAdvancedMessage: -1,
            firstDirectionMessage: 0x28 + 1,
            creatureDetectedMessage: 0x3F + 1,
            noCreatureDetectedMessage: 0x42 + 1,
            creatureKindDetectedMessage: 0x145 + 1,
            hasTypewriterMarks: false);
    }
}
