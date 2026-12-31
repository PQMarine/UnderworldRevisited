using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's MANTRAS tab: the mantras the manual names with the skills they draw from, and
    /// below them either those the character has LEARNED in the game with where from, the pieces of INSAHN
    /// in the order seen and how many are still to find (UWKnowledge, GitHub issue 19) - or,
    /// with the Gameplay window's "Show every mantra and spell", folded away all the others (one skill
    /// each, the two quest mantras).</summary>
    public sealed class UWHelpMantrasTab : UWHelpTab
    {
        private bool _showMoreMantras;

        public override UWHelpTabId Id => UWHelpTabId.Mantras;

        public override string TitleId => Game.SkillTabTitleId;

        /// <summary>The game's help: the second game has no shrines, the tab shows its teachers instead (DrawTeachers).</summary>
        private UWHelpFacts Game => Scene.Session.Game.Facts.Help;

        /// <summary>The list in either form (IUWHelpFlow).</summary>
        protected override void OnFlow(IUWHelpFlow flow)
        {
            DataImport data = Data();

            if (Game.ShowsTeachers)
            {
                DrawTeachers(flow, data);

                return;
            }

            flow.Line(UWText.T("help.mantras.title"), UWHelpLookEnum.Heading);
            flow.Line(UWText.T("help.mantras.intro"), UWHelpLookEnum.Dim);

            flow.Space(10f);

            foreach (KeyValuePair<int, string> manualMantra in UWHelpContent.ManualMantras)
            {
                flow.Line("<b>" + Scene.Session.ShrineRules.GetMantra(manualMantra.Key) + "</b>", UWHelpLookEnum.Text);
                flow.Line(UWText.F("help.mantras.group", UWText.T(manualMantra.Value), GroupSkills(manualMantra.Key, data)), UWHelpLookEnum.Dim);
                flow.Space(EntrySpacing);
            }

            flow.Space(16f);

            if (!Scene.Settings.KnowledgeShowAll)
            {
                DrawLearned(flow, data);
                DrawLizardWords(flow, false);

                return;
            }

            DrawLizardWords(flow, true);
            flow.Space(10f);

            if (flow.Fold(_showMoreMantras ? UWText.T("help.mantras.hide_more")
                    : UWText.T("help.mantras.show_more")))
                _showMoreMantras = !_showMoreMantras;

            if (!_showMoreMantras)
                return;

            flow.Space(10f);
            flow.Line(UWText.T("help.mantras.single"), UWHelpLookEnum.SubHeading);

            for (int mantra = 0; mantra < UWShrineRules.FirstSpecialMantra; mantra++)
                flow.Line(string.Format("<b>{0}</b>   <color=#{1}>{2}</color>",
                    Scene.Session.ShrineRules.GetMantra(mantra), UWGuiTheme.AccentHex, Scene.Session.ShrineRules.GetSkillName(mantra)), UWHelpLookEnum.Text);

            flow.Space(10f);
            flow.Line(UWText.T("help.mantras.quests"), UWHelpLookEnum.SubHeading);

            flow.Line("<b>" + Scene.Session.ShrineRules.GetMantra(UWShrineRules.CupOfWonderMantra) + "</b>", UWHelpLookEnum.Text);
            flow.Line(UWText.T(UWHelpContent.CupOfWonderNote), UWHelpLookEnum.Dim);
            flow.Space(EntrySpacing);
            flow.Line("<b>" + Scene.Session.ShrineRules.GetMantra(UWShrineRules.KeyOfTruthMantra) + "</b>", UWHelpLookEnum.Text);
            flow.Line(UWText.T(UWHelpContent.KeyOfTruthNote), UWHelpLookEnum.Dim);
        }

        /// <summary>The mantras the character has learned beyond the manual's, how many are still to find, and
        /// the pieces of INSAHN seen so far - only the letters, in the order seen (the order is the
        /// player's to find).</summary>
        private void DrawLearned(IUWHelpFlow flow, DataImport data)
        {
            UWKnowledge known = Scene.Session.Knowledge;
            int learned = 0;
            int hidden = 0;

            flow.Line(UWText.T("help.knowledge.learned"), UWHelpLookEnum.SubHeading);

            for (int mantra = 0; mantra < UWShrineRules.FirstSpecialMantra; mantra++)
            {
                hidden++;

                if (!known.KnowsMantra(mantra, out UWKnowledge.Entry entry))
                    continue;

                learned++;
                flow.Line(string.Format("<b>{0}</b>   <color=#{1}>{2}</color>",
                    Scene.Session.ShrineRules.GetMantra(mantra), UWGuiTheme.AccentHex, Scene.Session.ShrineRules.GetSkillName(mantra)), UWHelpLookEnum.Text);
                flow.Line(UWHelpKnowledge.SourceText(entry), UWHelpLookEnum.Dim);
                flow.Space(EntrySpacing);
            }

            hidden += 2;

            if (known.KnowsMantra(UWShrineRules.CupOfWonderMantra, out UWKnowledge.Entry cup))
            {
                learned++;
                flow.Line("<b>" + Scene.Session.ShrineRules.GetMantra(UWShrineRules.CupOfWonderMantra) + "</b>", UWHelpLookEnum.Text);
                // Vaguer than the manual's note in the learned list.
                flow.Line(UWText.T("help.knowledge.insahn"), UWHelpLookEnum.Dim);
                flow.Line(UWHelpKnowledge.SourceText(cup), UWHelpLookEnum.Dim);
                flow.Space(EntrySpacing);
            }
            else if (known.Pieces().Count > 0)
            {
                flow.Line("<b>" + string.Join("  ", known.Pieces()) + "</b>", UWHelpLookEnum.Text);
                flow.Line(UWText.T("help.mantras.pieces"), UWHelpLookEnum.Dim);
                flow.Space(EntrySpacing);
            }

            // FANLO: until it is prayed at a shrine it stands without its name - the book's
            // title as the entry and a hint - and does not count as learned yet (as INSAHN's pieces); prayed, it
            // has its name and says what it does.
            bool fanloClue = false;

            if (known.KnowsMantra(UWShrineRules.KeyOfTruthMantra, out UWKnowledge.Entry key))
            {
                if (known.ChantedFanlo)
                {
                    learned++;
                    flow.Line("<b>" + Scene.Session.ShrineRules.GetMantra(UWShrineRules.KeyOfTruthMantra) + "</b>", UWHelpLookEnum.Text);
                    flow.Line(UWText.T(UWHelpContent.KeyOfTruthNote), UWHelpLookEnum.Dim);
                }
                else
                {
                    fanloClue = true;

                    if (data != null)
                        flow.Line("<i>" + data.GameData.GetBookText(UWKnowledgeSources.FanloBook) + "</i>", UWHelpLookEnum.Text);

                    flow.Line(UWText.T("help.knowledge.fanlo"), UWHelpLookEnum.Dim);
                }

                flow.Line(UWHelpKnowledge.SourceText(key), UWHelpLookEnum.Dim);
                flow.Space(EntrySpacing);
            }

            if (learned == 0 && !fanloClue && known.Pieces().Count == 0)
                flow.Line(UWText.T("help.knowledge.none_yet"), UWHelpLookEnum.Dim);

            if (learned < hidden)
                flow.Line(UWText.F("help.knowledge.to_find", hidden - learned), UWHelpLookEnum.Dim);
        }

        /// <summary>
        /// THE SECOND GAME'S TEACHERS (the Mantras tab means nothing there, its skills are trained by
        /// people): every conversation that can advance a skill for a skill point (UWTrainersUw2, read from the scripts),
        /// shown once met - its name as the conversation showed it, the world and level it was held on - or every one with
        /// "Show every mantra and spell". Above them the skill points to spend. What a teacher wants first is the script's
        /// own and not listed.
        /// </summary>
        private void DrawTeachers(IUWHelpFlow flow, DataImport data)
        {
            flow.Line(UWText.T("help.teachers.title"), UWHelpLookEnum.Heading);
            flow.Line(UWText.T("help.teachers.intro"), UWHelpLookEnum.Dim);

            UWPlayerRecordUw2 file = Scene.Session.PlayerState.Record.FileUw2;

            flow.Space(10f);
            flow.Line(UWText.F("help.teachers.points", file.SkillPoints), UWHelpLookEnum.Text);
            flow.Space(16f);

            Dictionary<int, List<int>> trainers = data.GameData.TrainersUw2.All;
            UWKnowledge known = Scene.Session.Knowledge;
            bool showAll = Scene.Settings.KnowledgeShowAll;
            List<KeyValuePair<int, UWKnowledge.Met>> met = new List<KeyValuePair<int, UWKnowledge.Met>>();
            List<int> unmet = new List<int>();

            foreach (int slot in trainers.Keys)
            {
                if (known.HasMetTeacher(slot, out UWKnowledge.Met where))
                    met.Add(new KeyValuePair<int, UWKnowledge.Met>(slot, where));
                else
                    unmet.Add(slot);
            }

            // By the place they were met, the first world's first.
            met.Sort((a, b) => a.Value.Level != b.Value.Level ? a.Value.Level.CompareTo(b.Value.Level) : a.Key.CompareTo(b.Key));
            unmet.Sort();

            foreach (KeyValuePair<int, UWKnowledge.Met> entry in met)
                DrawTeacher(flow, trainers[entry.Key], string.IsNullOrEmpty(entry.Value.Who) ? UWText.T("help.teachers.unknown") : entry.Value.Who,
                    UWText.F("help.teachers.met", Place(entry.Value.Level)));

            if (showAll)
            {
                foreach (int slot in unmet)
                {
                    string name = data.GameData.TrainersUw2.NameOf(slot, Scene.Session);

                    DrawTeacher(flow, trainers[slot], name.Length > 0 ? name : UWText.T("help.teachers.unknown"), UWText.T("help.teachers.not_met"));
                }

                return;
            }

            if (met.Count == 0)
                flow.Line(UWText.T("help.knowledge.none_yet"), UWHelpLookEnum.Dim);

            if (unmet.Count > 0)
                flow.Line(UWText.F("help.teachers.to_find", unmet.Count), UWHelpLookEnum.Dim);
        }

        private void DrawTeacher(IUWHelpFlow flow, List<int> skills, string name, string where)
        {
            List<string> names = new List<string>();

            foreach (int skill in skills)
                names.Add(Scene.Session.Texts.SkillName(skill).Trim());

            flow.Line("<b>" + UWText.Capitalised(name) + "</b>", UWHelpLookEnum.Text);
            flow.Line(string.Format("<color=#{0}>{1}</color>", UWGuiTheme.AccentHex, string.Join(", ", names)), UWHelpLookEnum.Text);
            flow.Line(where, UWHelpLookEnum.Dim);
            flow.Space(EntrySpacing);
        }

        /// <summary>The world and its level a dungeon level (1-based) names: eight levels to a world (LEVELS_PER_WORLD).</summary>
        private static string Place(int level)
        {
            if (level < 1)
                return UWText.T("help.teachers.unknown_place");

            int world = (level - 1) / LevelsPerWorld;

            return world < WorldCount
                ? UWText.F("help.teachers.place", UWText.T(s_worldIds[world]), ((level - 1) % LevelsPerWorld) + 1)
                : UWText.F("help.teachers.level", level);
        }

        /// <summary>Eight levels to a world (LEVELS_PER_WORLD), nine worlds with names (help.world.0 to 8).</summary>
        private const int LevelsPerWorld = 8;

        private static readonly string[] s_worldIds = { "help.world.0", "help.world.1", "help.world.2", "help.world.3", "help.world.4",
            "help.world.5", "help.world.6", "help.world.7", "help.world.8" };

        private static int WorldCount => s_worldIds.Length;

        /// <summary>
        /// THE LIZARD WORDS (GitHub issue 20): those Murgo has mimed with their meanings, or every one with
        /// "Show every mantra and spell" - the first game's only (UWLizardWords). The words are what the setting
        /// "Lizard words" shows in the lizardmen's conversations.
        /// </summary>
        private void DrawLizardWords(IUWHelpFlow flow, bool all)
        {
            if (!Game.HasLizardWords)
                return;

            // Only with Learned: Off plays as the original, All shows every meaning in the
            // conversations anyway.
            if (Scene.Program.LizardWords != UWLizardWordsEnum.Learned)
                return;

            UWKnowledge knowledge = Scene.Session.Knowledge;
            bool any = false;

            flow.Space(16f);
            flow.Line(UWText.T("help.lizard.title"), UWHelpLookEnum.SubHeading);

            foreach (UWLizardWords.Word word in UWLizardWords.Words)
            {
                bool known = knowledge.HasFlag(word.Flag);

                if (!all && !known)
                    continue;

                any = true;
                flow.Line(string.Format("<b>{0}</b>   <color=#{1}>{2}</color>", word.Text, UWGuiTheme.AccentHex, UWText.T(word.TextId)),
                    UWHelpLookEnum.Text);
            }

            if (!any)
                flow.Line(UWText.T("help.lizard.none_yet"), UWHelpLookEnum.Dim);
            else if (!all)
                flow.Line(UWText.T("help.lizard.learned_from"), UWHelpLookEnum.Dim);
        }

        /// <summary>"Attack, Defense, ..." - the skills a group mantra draws from.</summary>
        private string GroupSkills(int mantra, DataImport data)
        {
            if (!UWShrineRules.TryGetGroup(mantra, out int first, out int count, out int _))
                return string.Empty;

            List<string> names = new List<string>();

            for (int skill = first; skill < first + count; skill++)
                names.Add(Scene.Session.ShrineRules.GetSkillName(skill).Trim());

            return string.Join(", ", names);
        }
    }
}
