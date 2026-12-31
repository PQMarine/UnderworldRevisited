#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>What the help's stats, mantras and map tabs show differently by game, one member per difference.</summary>
    public sealed class UWHelpFacts
    {
        public static readonly UWHelpFacts Uw1 = new UWHelpFacts(
            skillPointsInSkillList: false,
            skillPointsNoteId: "help.stats.skill_points_note",
            levelsStopAtExperienceCap: false,
            hasDragonSkinBoots: true,
            showsWorldMap: false,
            skillTabTitleId: "help.tab.mantras",
            showsTeachers: false,
            hasLizardWords: true);

        public static readonly UWHelpFacts Uw2 = new UWHelpFacts(
            skillPointsInSkillList: true,
            skillPointsNoteId: "help.stats.skill_points_note_uw2",
            levelsStopAtExperienceCap: true,
            hasDragonSkinBoots: false,
            showsWorldMap: true,
            skillTabTitleId: "help.tab.teachers",
            showsTeachers: true,
            hasLizardWords: false);

        private UWHelpFacts(bool skillPointsInSkillList, string skillPointsNoteId, bool levelsStopAtExperienceCap, bool hasDragonSkinBoots, bool showsWorldMap, string skillTabTitleId, bool showsTeachers, bool hasLizardWords)
        {
            SkillPointsInSkillList = skillPointsInSkillList;
            SkillPointsNoteId = skillPointsNoteId;
            LevelsStopAtExperienceCap = levelsStopAtExperienceCap;
            HasDragonSkinBoots = hasDragonSkinBoots;
            ShowsWorldMap = showsWorldMap;
            SkillTabTitleId = skillTabTitleId;
            ShowsTeachers = showsTeachers;
            HasLizardWords = hasLizardWords;
        }

        /// <summary>Whether the unspent skill points head the skill list (the second game's panel: uw2 ui/STATS.C sp_skill)
        /// or stand among the hidden values (the first game keeps them hidden).</summary>
        public bool SkillPointsInSkillList { get; }

        /// <summary>The note under the skill points: spent at a shrine in the first game, by a trainer in the second.</summary>
        public string SkillPointsNoteId { get; }

        /// <summary>Whether the levels stop when the experience passes the cap while it grows on (the second game's
        /// player_get_exp); the first game stops the experience itself.</summary>
        public bool LevelsStopAtExperienceCap { get; }

        /// <summary>Whether the dragon skin boots are the game's (0x2F is the second game's swamp boots, which nothing
        /// reads).</summary>
        public bool HasDragonSkinBoots { get; }

        /// <summary>Whether the map tab shows the map of the worlds (UWHelpMapUw2) instead of the Abyss's parchment.</summary>
        public bool ShowsWorldMap { get; }

        /// <summary>The title of the skills tab: the mantras, or the teachers.</summary>
        public string SkillTabTitleId { get; }

        /// <summary>Whether the skills tab lists the teachers (the second game has no shrines).</summary>
        public bool ShowsTeachers { get; }

        /// <summary>Whether the lizardmen's words Murgo mimed are the game's (UWLizardWords, the first game's only).</summary>
        public bool HasLizardWords { get; }
    }
}
