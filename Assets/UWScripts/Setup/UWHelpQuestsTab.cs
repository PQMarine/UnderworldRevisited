using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UWDataImport.UWData;
using UnityEngine;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE HELP'S QUESTS TAB (GitHub issue 35): the quest log of the game (UWQuestLog) - each task with the game's own lines
    /// that told of it, who said them and on which level, and the things a task is about once a line has named them. The tasks
    /// still open come first, then the done and those that can no longer be done; a click on a title shows its lines.
    /// Below an entry's lines the player may write a note to it, and tick it off where the save does not tell its end
    /// (UWQuestMarks); while typing the game's keys stay silent, as in the notes (UWHelpNotesTab).
    /// Offered only while the log is switched on (UWUserSettings.QuestLog) and the game's table holds entries.
    /// </summary>
    public sealed class UWHelpQuestsTab : UWHelpTab
    {
        /// <summary>How long the entries drawn stand before the log is asked again, in real seconds: the game goes on beside the
        /// open help, and a death or a thing taken changes a task.</summary>
        private const float RefreshSeconds = 1f;

        /// <summary>The notes' name for the keyboard, before the entry's id.</summary>
        private const string NoteControl = "UWHelpQuestNote.";

        /// <summary>The entries drawn, made anew when a line was seen, another game runs, the texts changed or their time is
        /// over.</summary>
        private List<UWQuestLog.Entry> _entries;

        /// <summary>The deaths after which the game cannot be won, by their texts.</summary>
        private List<string> _deadEnds;

        private float _madeAt;

        /// <summary>The entries whose lines are shown, by their text id. All are folded at the program's start.</summary>
        private readonly HashSet<string> _unfolded = new HashSet<string>();

        private UWSeenLines _seen;

        private int _seenCount;

        /// <summary>An entry was ticked or given back: the entries are made anew.</summary>
        private bool _isStale;

        private bool _typing;

        /// <summary>What the list is laid out with, for where an entry's switch and note stand.</summary>
        private UWHelpKitFlow _flow;

        private UWGameTexts _texts;

        private UWGameTextPack _pack;

        public override UWHelpTabId Id => UWHelpTabId.Quests;

        public override string TitleId => "help.tab.quests";

        public override bool IsOffered => Scene.Settings.QuestLog && Scene.Session.QuestLog.HasTable;

        public override bool CapturesKeys => _typing;

        /// <summary>Where the last entry with its lines shown has its switch and its note on the screen; no size for a switch
        /// that is not offered, none for both while no entry is unfolded.</summary>
        internal Rect TickPlace { get; private set; }

        internal Rect NotePlace { get; private set; }

        protected override void OnDrawKit(UWHelpKitFlow flow)
        {
            _flow = flow;
            base.OnDrawKit(flow);
            _typing = flow.Kit.AreaHasKeys;
        }

        /// <summary>The tab left the screen: no more typing (the kit's area lets go in the window).</summary>
        public override void OnHidden()
        {
            _typing = false;
        }

        protected override void OnFlow(IUWHelpFlow flow)
        {
            Refresh();
            TickPlace = Rect.zero;
            NotePlace = Rect.zero;

            flow.Line(UWText.T("help.quests.title"), UWHelpLookEnum.Heading);
            flow.Line(UWText.T("help.quests.intro"), UWHelpLookEnum.Dim);

            if (_deadEnds.Count > 0)
                DrawDeadEnds(flow);

            flow.Space(EntrySpacing);
            DrawGroup(flow, UWQuestStateEnum.Open, null);
            DrawGroup(flow, UWQuestStateEnum.Done, "help.quests.done");
            DrawGroup(flow, UWQuestStateEnum.Lost, "help.quests.lost");
        }

        /// <summary>That the game can no longer be won, and by whose death: above everything else, also while no entry tells of
        /// it.</summary>
        private void DrawDeadEnds(IUWHelpFlow flow)
        {
            List<string> lines = new List<string>();

            foreach (string textId in _deadEnds)
                lines.Add(UWText.T(textId));

            lines.Add(UWText.T("help.quests.dead.load"));
            flow.Space(EntrySpacing);
            flow.Warning(UWText.T("help.quests.dead"), lines);
        }

        /// <summary>The entries of one state under their heading; nothing without any.</summary>
        private void DrawGroup(IUWHelpFlow flow, UWQuestStateEnum state, string headingId)
        {
            bool isFirst = true;

            foreach (UWQuestLog.Entry entry in _entries)
            {
                if (entry.State != state)
                    continue;

                if (isFirst && headingId != null)
                {
                    flow.Space(EntrySpacing * 2f);
                    flow.Line(UWText.T(headingId), UWHelpLookEnum.SubHeading);
                }

                isFirst = false;
                flow.Space(EntrySpacing * 0.5f);
                DrawEntry(flow, entry);
            }
        }

        private void DrawEntry(IUWHelpFlow flow, UWQuestLog.Entry entry)
        {
            bool isUnfolded = _unfolded.Contains(entry.Quest.Id);
            string mark = Scene.Session.QuestLog.Marks.HasNote(entry.Quest.Id) ? UWText.T("help.quests.note.mark") : null;

            if (flow.TitleRow(UWText.T(entry.Quest.Id), mark, isUnfolded, entry.State != UWQuestStateEnum.Open))
                SetUnfolded(entry.Quest.Id, !isUnfolded);

            if (!isUnfolded)
                return;

            foreach (UWQuestLog.Quote quote in entry.Quotes)
            {
                flow.Space(EntrySpacing * 0.5f);
                flow.Line(quote.Text, UWHelpLookEnum.Text);
                flow.Line(quote.SourceText(), UWHelpLookEnum.Dim);
            }

            if (entry.Quotes.Count == 0)
            {
                flow.Space(EntrySpacing * 0.5f);
                flow.Line(UWText.T("help.quests.untold"), UWHelpLookEnum.Dim);
            }

            if (entry.Parts.Count > 0)
            {
                flow.Space(EntrySpacing);
                flow.Line(UWText.T("help.quests.named"), UWHelpLookEnum.Dim);

                foreach (UWQuestLog.NamedThing part in entry.Parts)
                    flow.Line(part.Label(), UWHelpLookEnum.Text);
            }

            DrawMarks(flow, entry);
            flow.Space(EntrySpacing);
        }

        /// <summary>The player's own part of an entry: ticked off or not, and their note.</summary>
        private void DrawMarks(IUWHelpFlow flow, UWQuestLog.Entry entry)
        {
            UWQuestMarks marks = Scene.Session.QuestLog.Marks;
            string id = entry.Quest.Id;

            flow.Space(EntrySpacing);
            TickPlace = Rect.zero;

            if (entry.CanTick)
            {
                bool isTicked = marks.IsTicked(id);
                bool nowTicked = flow.Tick(UWText.T("help.quests.tick"), isTicked);

                TickPlace = _flow.LastInput;

                if (nowTicked != isTicked)
                {
                    marks.SetTicked(id, nowTicked);
                    _isStale = true;
                }
            }

            flow.Line(UWText.T("help.quests.note"), UWHelpLookEnum.Dim);
            marks.SetNote(id, flow.TextArea(NoteControl + id, marks.NoteOf(id), out bool closes));
            NotePlace = _flow.LastInput;

            if (closes)
                _context.Window.CloseByPlayer();
        }

        /// <summary>Shows or hides the lines of an entry, as a click on its title does.</summary>
        internal void SetUnfolded(string questId, bool isUnfolded)
        {
            if (isUnfolded)
                _unfolded.Add(questId);
            else
                _unfolded.Remove(questId);
        }

        private void Refresh()
        {
            UWSeenLines seen = Scene.Session.QuestLog.SeenLines;
            UWGameTexts texts = Data().GameData.Texts;
            UWGameTextPack pack = Data().GameData.GameText;

            if (_entries != null && !_isStale && _seen == seen && _seenCount == seen.Lines.Count && _texts == texts && _pack == pack
                && Time.unscaledTime - _madeAt < RefreshSeconds)
                return;

            _isStale = false;
            _seen = seen;
            _seenCount = seen.Lines.Count;
            _texts = texts;
            _pack = pack;
            _madeAt = Time.unscaledTime;
            _entries = Scene.Session.QuestLog.Entries(texts);
            _deadEnds = Scene.Session.QuestLog.DeadEnds();
        }
    }
}
