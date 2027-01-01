#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>THE SECOND GAME'S OWN QUESTIONS for its quest log (UWQuestTableUw2), over the game as it stands
    /// (UWQuestFacts): its quest numbers stand in its own record. Static: they keep nothing, the look at the moment is
    /// handed in.</summary>
    public static class UWQuestFactsUw2
    {
        /// <summary>quests[n]: 0 to 127 single bits, 128 on whole bytes (UWPlayerRecordUw2.GetQuest); 0 without a player.</summary>
        internal static int QuestNumber(this UWQuestFacts facts, int quest)
        {
            return facts.Session.PlayerState.Record.FileUw2?.GetQuest(quest) ?? 0;
        }

        internal static bool IsSet(this UWQuestFacts facts, int quest) => facts.QuestNumber(quest) != 0;

        internal static bool HasBit(this UWQuestFacts facts, int questByte, int bit) => (facts.QuestNumber(questByte) & bit) != 0;

        /// <summary>The story of the castle, from 0 to UWScheduleRulesUw2.CastleClockEnd.</summary>
        internal static int CastleClock(this UWQuestFacts facts)
        {
            return facts.Session.PlayerState.Record.FileUw2?.XClock(UWScheduleRulesUw2.CastleClock) ?? 0;
        }
    }
}
