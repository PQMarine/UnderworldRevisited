#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>THE FIRST GAME'S OWN QUESTIONS for its quest log (UWQuestTableUw1), over the game as it stands
    /// (UWQuestFacts). Static: they keep nothing, the look at the moment is handed in.</summary>
    public static class UWQuestFactsUw1
    {
        internal static int Quest(this UWQuestFacts facts, int flag) => facts.Session.Quests.Get(flag);

        internal static UWStoryFlags Story(this UWQuestFacts facts) => facts.Session.Story;

        /// <summary>Arial hangs in her cell no more: the traps behind its door take her picture away after her cutscene. False
        /// while no levels are read.</summary>
        internal static bool IsArialFree(this UWQuestFacts facts)
        {
            return facts.IsNowhere(item => facts.Session.Data?.Terrain.IsChainedPrincess(item) == true);
        }

        internal static bool IsInVoid(this UWQuestFacts facts) => facts.Session.World.LevelIndex == facts.Session.Rules.Levels.Void;

        internal static bool HasRune(this UWQuestFacts facts, UWRune rune)
        {
            return facts.Session.PlayerState.Record.FileUw1?.HasRune(rune) == true;
        }

        /// <summary>How many Talismans have still to burn; none after the journey, when the game sets its counter to
        /// UWEndgameRules.TalismansAfterVictory.</summary>
        internal static int TalismansLeft(this UWQuestFacts facts)
        {
            int left = facts.Quest(UWEndgameRules.TalismanQuestFlag);

            return left == UWEndgameRules.TalismansAfterVictory ? 0 : left;
        }

        /// <summary>This Talisman has burned: noted, or all have.</summary>
        internal static bool HasBurned(this UWQuestFacts facts, IReadOnlyList<int> objectIds)
        {
            return facts.IsNoted(UWQuestNotes.KindEnum.Destroyed, objectIds) || facts.TalismansLeft() == 0;
        }

        /// <summary>A Talisman burned before the notes began: which one is not known.</summary>
        internal static bool HasBurnedUnnoted(this UWQuestFacts facts)
        {
            return UWPlayerRecordUw1.TalismanCount - facts.TalismansLeft()
                > facts.Session.QuestLog.Notes.Count(UWQuestNotes.KindEnum.Destroyed);
        }

        /// <summary>The picture before the volcano's chamber is gone and its wall open: the Key of Infinity was used.</summary>
        internal static bool IsVolcanoOpen(this UWQuestFacts facts)
        {
            List<UWLevel?>? levels = facts.Session.World.Levels;
            int volcano = facts.Session.Rules.Levels.Volcano;
            UWTile? wall = levels != null && volcano >= 0 && volcano < levels.Count
                ? levels[volcano]?.GetTile(UWQuestPlaces.VolcanoWallX, UWQuestPlaces.VolcanoWallY) : null;

            return wall != null && wall.TileType != UWTile.TileTypeEnum.solid;
        }
    }
}
