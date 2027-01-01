using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE CLASSIC SCREEN'S PARTS: the panel's pages, the compass, tracking, a yes/no question that holds the clock, a look, the
    /// map, the options and the help window.
    /// </summary>
    internal sealed class UWSmokeClassicScreen : UWSmokeStep
    {
        public UWSmokeClassicScreen(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>The panel's pages as the chain and the rune bag turn them: the statistics, the inventory, the runes, the
        /// inventory, each at rest (the first game's turn, the second game's slide).</summary>
        internal IEnumerator Panel()
        {
            UWPanelTurn.SideEnum[] wanted = { UWPanelTurn.SideEnum.Stats, UWPanelTurn.SideEnum.Inventory,
                UWPanelTurn.SideEnum.Runes, UWPanelTurn.SideEnum.Inventory };
            UWHudPanel panel = IsUw2 || Scene.GameUi == null ? null : Scene.GameUi.Panel;
            UWGameScreenUw2 screen = IsUw2 ? Uw2.Screen : null;
            UWPanelTurn turn = IsUw2 ? (screen != null ? screen.Hud.Panel.Turn : null) : (panel != null ? panel.Turn : null);

            if (turn == null)
            {
                Fail("panel", "no classic panel");
                yield break;
            }

            StringBuilder shown = new StringBuilder();

            for (int at = 0; at < wanted.Length; at++)
            {
                UWPanelTurn.SideEnum side = wanted[at];

                if (IsUw2)
                    screen.Hud.Panel.SlideTo(side);
                else if (side == UWPanelTurn.SideEnum.Runes || turn.Side == UWPanelTurn.SideEnum.Runes)
                    panel.ToggleRunePanel();
                else
                    panel.TogglePanelSide();

                yield return WaitForPanel(() => turn.IsTurning);

                shown.Append(at > 0 ? ", " : "").Append(turn.Side);

                if (!turn.IsAtRestOn(side))
                {
                    Fail("panel", "wanted " + side + " at rest, is " + turn.Side + (turn.IsTurning ? " still turning" : ""));
                    yield break;
                }
            }

            if (ClockFree("panel"))
                Ok("panel", shown + ", each at rest");

            yield return Shot("classic");
        }

        /// <summary>Two turns to the right, then the compass shows its goal (adjust_compass, both games).</summary>
        internal IEnumerator Compass()
        {
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;

            if (movement == null)
            {
                Fail("compass", "no player movement");
                yield break;
            }

            for (int turn = 0; turn < 2; turn++)
            {
                yield return Until("a turn taken", () => movement.TryEasyMovement(UWEasyMovement.CommandTurnRight), 2f);
                yield return Frames();
            }

            UWGameScreenUw2 screen = IsUw2 ? Uw2.Screen : null;
            UWHudCompass compass = !IsUw2 && Scene.GameUi != null ? Scene.GameUi.Compass : null;
            Func<int> shownStep = () => screen != null ? screen.Hud.Compass.Shown : compass != null ? compass.ShownStep : -1;
            Func<int> goalStep = () => screen != null ? screen.Hud.Compass.Goal : compass != null ? compass.CurrentStep : -2;

            // Sixteen steps at most, a sixteenth of a turn each a quarter second.
            yield return Until("the compass at its goal", () => shownStep() == goalStep(), 6f);

            int shown = shownStep();
            int goal = goalStep();

            if (shown >= 0 && shown == goal)
                Ok("compass", "shows step " + shown + ", its goal");
            else
                Fail("compass", "shows " + shown + ", goal " + goal);
        }

        /// <summary>F9 looks for creatures and says what it found, one line at least (player_use_skill, both games).</summary>
        internal IEnumerator Track()
        {
            long before = SaidCount();

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.F9);
            yield return null;

            long said = SaidCount() - before;
            IReadOnlyList<string> lines = Scene.Scroll.Lines;

            if (said < 1 || lines.Count == 0)
                Fail("track", "F9 said nothing");
            else
                Ok("track", said + " line(s), the last: " + lines[lines.Count - 1]);
        }

        /// <summary>A yes/no question holds the clock (wyorn, the session's question) and lets it go after the
        /// answer.</summary>
        internal IEnumerator YesNoHold()
        {
            bool? answer = null;

            if (!Scene.Session.Prompt.Ask("Smoke run?", b => answer = b))
            {
                Fail("yes/no", "the question was refused");
                yield break;
            }

            for (int frame = 0; frame < 3; frame++)
                yield return null;

            bool held = Scene.Holds.IsHeldBy(UWClockHolds.QuestionHold);
            bool inputHeld = Scene.Scheme != null && Scene.Scheme.IsInputHeld;

            Scene.Prompts.AnswerYesNo(false, false);

            for (int frame = 0; frame < 4; frame++)
                yield return null;

            if (!held || !inputHeld)
                Fail("yes/no", "the question did not hold the " + (!held ? "clock" : "input"));
            else if (answer != false)
                Fail("yes/no", "the answer no did not arrive (" + (answer.HasValue ? answer.Value.ToString() : "none") + ")");
            else if (ClockFree("yes/no"))
                Ok("yes/no", "held the clock and the input, answered no, let go");
        }

        /// <summary>A look at the nearest thing says something (a trap's question, if any, answered no).</summary>
        internal IEnumerator Look()
        {
            UWEntityInfo thing = NearestPickable();

            if (thing == null)
            {
                Skip("look", "nothing to look at on this level");
                yield break;
            }

            string name = thing.ObjectData != null ? "id 0x" + thing.ObjectData.ID.ToString("X") : "?";
            long before = Scene.Scroll.SaidCount;

            UWLookService.Of(Scene.Session).LookAtTarget(thing, null);

            yield return Until("something said or asked", () => Scene.Scroll.SaidCount > before || Scene.Prompts.IsAskingYesNo, 2f);

            if (Scene.Prompts.IsAskingYesNo)
            {
                Scene.Prompts.AnswerYesNo(false, false);

                yield return Until("something said", () => Scene.Scroll.SaidCount > before, 2f);
            }

            long after = Scene.Scroll.SaidCount;

            if (after <= before)
                Fail("look", name + ": nothing was said");
            else if (ClockFree("look"))
                Ok("look", name + ", " + (after - before) + " line(s) said");
        }

        /// <summary>A step that may walk the player elsewhere, and back to the tile it began on (the first game's count step
        /// walks to its stack: the steps after it would then stand elsewhere, and the door step would take door 54/40 beside a
        /// creature).</summary>
        internal IEnumerator BackToTileAfter(IEnumerator step)
        {
            UWPlayerMotion motion = Scene.Session.PlayerState.Motion;
            int fromX = motion != null ? motion.Params.X >> 8 : -1;
            int fromY = motion != null ? motion.Params.Y >> 8 : -1;

            yield return step;

            if (motion == null || Scene.Level == null
                || ((motion.Params.X >> 8) == fromX && (motion.Params.Y >> 8) == fromY))
                yield break;

            Scene.Session.World.LevelWorld?.Travel(UWTravelTarget.NowTo(0, fromX, fromY));
            yield return Settled();
        }

        /// <summary>The map opened, F on it, and closed (the second game's screen itself where the save carries no map).</summary>
        internal IEnumerator Map()
        {
            string font = null;

            if (IsUw2)
            {
                UWGameScreenUw2 screen = Uw2.Screen;

                if (screen == null)
                {
                    Fail("map", "no game screen");
                    yield break;
                }

                bool opened = !screen.CarriesMap || screen.OpenBigMap();

                if (!screen.CarriesMap)
                    screen.OpenMapScreen();

                yield return Until("the map open", () => Uw2.IsMapOpen, 2f);
                yield return Shot("map");
                yield return FontOverMap(said => font = said);

                bool shown = Uw2.IsMapOpen;
                bool heldUw2 = Scene.Holds.IsHeld;
                UWMapScreenUw2 map = screen.GetComponent<UWMapScreenUw2>();

                if (map != null)
                    map.Close();

                yield return Until("the map closed", () => !Uw2.IsMapOpen && !Scene.Holds.IsHeld, 2f);

                if (!opened || !shown)
                    Fail("map", "did not open");
                else if (!heldUw2)
                    Fail("map", "the world ran on while the map lay open (the original's map screen runs no physics)");
                else if (Uw2.IsMapOpen)
                    Fail("map", "did not close");
                else if (font != null)
                    Fail("map", font);
                else if (ClockFree("map"))
                    Ok("map", "opened (the world held), F switched the font, closed");

                yield break;
            }

            UWHudMap hudMap = Scene.GameUi != null ? Scene.GameUi.Map : null;

            if (hudMap == null)
            {
                Fail("map", "no classic map");
                yield break;
            }

            bool firstShown = hudMap.ShowMap(Scene.LevelIndex);

            yield return Until("the map open", () => hudMap.IsMapVisible, 2f);
            yield return Shot("map");
            yield return FontOverMap(said => font = said);

            bool visible = hudMap.IsMapVisible;
            bool held = Scene.Holds.IsHeldBy(UWClockHolds.MapHold);

            hudMap.HideMap();

            yield return Until("the map closed", () => !hudMap.IsMapVisible && !Scene.Holds.IsHeld, 2f);

            if (!firstShown || !visible)
                Fail("map", "did not open");
            else if (!held)
                Fail("map", "the world ran on while the map lay open (the original's map screen runs no physics)");
            else if (hudMap.IsMapVisible)
                Fail("map", "did not close");
            else if (font != null)
                Fail("map", font);
            else if (ClockFree("map"))
                Ok("map", "opened (the world held), F switched the font, closed");
        }

        /// <summary>The classic options opened and closed.</summary>
        internal IEnumerator Options()
        {
            bool open;

            if (IsUw2)
            {
                UWGameScreenUw2 screen = Uw2.Screen;

                screen.Hud.Options.Open();
                yield return Until("the options open", () => Uw2.IsOptionsOpen, 2f);
                open = Uw2.IsOptionsOpen;
                screen.Hud.Options.Close();
            }
            else
            {
                UWHudOptions options = Scene.GameUi.Options;

                options.OpenByKey();
                yield return Until("the options open", () => options.IsOpen, 2f);
                open = options.IsOpen;
                options.CloseForSchemeChange();
            }

            yield return Until("the options closed", () => !(IsUw2 ? Uw2.IsOptionsOpen : Scene.GameUi.Options.IsOpen) && !Scene.Holds.IsHeld, 2f);

            bool stillOpen = IsUw2 ? Uw2.IsOptionsOpen : Scene.GameUi.Options.IsOpen;

            if (!open)
                Fail("options", "did not open");
            else if (stillOpen)
                Fail("options", "did not close");
            else if (ClockFree("options"))
                Ok("options", "opened and closed");
        }

        /// <summary>The help window slid open and closed.</summary>
        internal IEnumerator Help()
        {
            UWHelpWindow help = Scene.GameUi != null ? Scene.GameUi.GetComponent<UWHelpWindow>() : null;

            if (help == null)
            {
                Fail("help", "no help window");
                yield break;
            }

            help.SetOpenFromPanel(true);
            yield return Until("the help open", () => UWHelpLayout.IsOpen, 2f);

            bool open = UWHelpLayout.IsOpen;

            help.SetOpenFromPanel(false);
            yield return Until("the help closed", () => !UWHelpLayout.IsOpen && !Scene.Holds.IsHeld, 2f);

            if (!open)
                Fail("help", "did not open");
            else if (UWHelpLayout.IsOpen)
                Fail("help", "did not close");
            else if (ClockFree("help"))
                Ok("help", "opened and closed");
        }

        /// <summary>
        /// THE QUEST LOG (GitHub issue 35): no tab while the log is off; switched on, the help offers it and shows it full,
        /// every line of the game's table seen, with a done task and a thing had or burned (the first game: Garamon's ghost
        /// dead), folded and with every line shown, then ticks a task off and writes a note to it (QuestMarks) and
        /// shows an older save's (QuestsOfOlderSave). The talk before has left its lines. The setting, the lines seen and the game's state are put back.
        /// </summary>
        internal IEnumerator QuestLog()
        {
            UWHelpWindow help = Scene.Help;
            UWHelpQuestsTab tab = new UWHelpQuestsTab { Window = help };
            UWQuestLogRecord before = Scene.Session.QuestLog.Export();
            int linesBefore = Scene.Session.QuestLog.SeenLines.Lines.Count;
            List<string> wrongMarks = new List<string>();
            string deadEnds = string.Empty;
            bool wasOn = Scene.Settings.QuestLog;

            Scene.Settings.QuestLog = false;

            bool offeredWhileOff = tab.IsOffered;
            int entries = 0;
            int all = Scene.Session.Game.QuestTable.Quests.Count;
            string pace = string.Empty;

            Scene.Settings.QuestLog = true;

            bool offered = tab.IsOffered;

            if (offered)
            {
                Scene.Session.QuestLog.Clear();
                SeeEveryQuestLine(Scene.Session.QuestLog.SeenLines);
                // The first game's burned book; the second game has a gem by its note.
                Scene.Session.QuestLog.Notes.Note(IsUw2 ? UWQuestNotes.KindEnum.Held : UWQuestNotes.KindEnum.Destroyed, IsUw2 ? 282 : 310);

                UWStoryFlags story = Scene.Session.Story;
                bool wasBuried = story.GaramonBuried;
                bool wasDestroyable = story.TalismansDestroyable;

                story.GaramonBuried = true;
                story.TalismansDestroyable = false;
                deadEnds = string.Join(" ", Scene.Session.QuestLog.DeadEnds());

                List<UWQuestLog.Entry> shown = Scene.Session.QuestLog.Entries(Scene.Data.GameData.Texts);

                entries = shown.Count;
                help.SetOpenFromPanel(true);
                yield return Until("the help open", () => UWHelpLayout.IsOpen, 2f);
                help.ShowTab(UWHelpTabId.Quests);
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot("questlog-folded");

                // The list's end: the done and the lost tasks, then the task with its things shown, wherever it stands.
                for (int shot = 0; shot < 2; shot++)
                {
                    help.Quests.SetUnfolded(IsUw2 ? "quest.gems" : "quest.talismans", shot == 1);
                    yield return new WaitForSecondsRealtime(0.2f);
                    help.Quests.Scroll = new Vector2(0f, help.Quests.KitContentHeight);
                    yield return new WaitForSecondsRealtime(0.2f);

                    if (shot == 1)
                        yield return BringIntoView(help);

                    yield return Shot(shot == 0 ? "questlog-end" : "questlog-things");
                }

                help.Quests.Scroll = Vector2.zero;

                foreach (UWQuestLog.Entry entry in shown)
                    help.Quests.SetUnfolded(entry.Quest.Id, true);

                yield return new WaitForSecondsRealtime(0.5f);

                int from = Time.frameCount;
                float since = Time.realtimeSinceStartup;

                yield return new WaitForSecondsRealtime(1f);
                pace = " at " + ((Time.realtimeSinceStartup - since) * 1000f / (Time.frameCount - from)).ToString("0.0") + " ms a frame";
                yield return Shot("questlog");

                foreach (UWQuestLog.Entry entry in shown)
                    help.Quests.SetUnfolded(entry.Quest.Id, false);

                // Without the closing lines every task without a trace in the save can be ticked off.
                Scene.Session.QuestLog.Clear();
                SeeEveryQuestLine(Scene.Session.QuestLog.SeenLines, false);
                help.ShowTab(UWHelpTabId.Stats);
                help.ShowTab(UWHelpTabId.Quests);
                yield return QuestMarks(help, IsUw2 ? "quest.mokpo" : "quest.tombs", wrongMarks);
                yield return QuestsOfOlderSave(help, wrongMarks);
                help.ShowTab(UWHelpTabId.Stats);
                help.SetOpenFromPanel(false);
                yield return Until("the help closed", () => !UWHelpLayout.IsOpen && !Scene.Holds.IsHeld, 2f);
                Scene.Session.QuestLog.Import(before);
                story.GaramonBuried = wasBuried;
                story.TalismansDestroyable = wasDestroyable;
            }

            Scene.Settings.QuestLog = wasOn;

            if (offeredWhileOff)
                Fail("quest log", "offered while it is off");
            else if (!offered)
                Fail("quest log", "not offered");
            else if (entries != all)
                Fail("quest log", entries + " entries with every line seen, the table has " + all);
            else if (!IsUw2 && !deadEnds.Contains("help.quests.dead.garamon"))
                Fail("quest log", "Garamon's ghost dead and nothing said, only [" + deadEnds + "]");
            else if (wrongMarks.Count > 0)
                Fail("quest log", string.Join("; ", wrongMarks));
            else if (linesBefore == 0)
                Fail("quest log", "the talk left no line seen");
            else if (ClockFree("quest log"))
                Ok("quest log", "full with " + entries + " entries" + pace + ", " + linesBefore + " line(s) seen so far");
        }

        /// <summary>A game begun before the log, one task done by its own flag: the task is listed without a line and, unfolded,
        /// drawn with its note's field and without a switch. The flag is put back.</summary>
        private IEnumerator QuestsOfOlderSave(UWHelpWindow help, List<string> wrong)
        {
            UWPlayerRecordUw2 second = Scene.Session.PlayerState.Record.FileUw2;
            string id = IsUw2 ? "quest.lady" : "quest.rodrick";
            int flag = IsUw2 ? UWQuestTableUw2.DaggerGivenQuest : UWSpecialDeaths.RodricQuestFlag;
            int was = IsUw2 ? second.GetQuest(flag) : Scene.Session.Quests.Get(flag);

            void Set(int value)
            {
                if (IsUw2)
                    second.SetQuest(flag, value);
                else
                    Scene.Session.Quests.Set(flag, value);
            }

            Scene.Session.QuestLog.Import(new UWQuestLogRecord(null, null, null, null));
            Set(1);

            UWQuestLog.Entry entry = Scene.Session.QuestLog.Entries(Scene.Data.GameData.Texts).Find(one => one.Quest.Id == id);

            if (entry == null || entry.State != UWQuestStateEnum.Done || entry.Quotes.Count > 0)
                wrong.Add("an older save's " + id + " is " + (entry == null ? "not listed" : entry.State + " with " + entry.Quotes.Count + " line(s)"));

            // The marks' last step closed the help.
            help.SetOpenFromPanel(true);
            yield return Until("the help open again", () => UWHelpLayout.IsOpen, 2f);
            help.ShowTab(UWHelpTabId.Stats);
            help.ShowTab(UWHelpTabId.Quests);
            help.Quests.Scroll = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.3f);

            bool isFolded = help.Quests.NotePlace.height <= 0f;

            help.Quests.SetUnfolded(id, true);
            yield return new WaitForSecondsRealtime(0.3f);

            if (!UWHelpLayout.IsOpen || !isFolded || help.Quests.NotePlace.height <= 0f || help.Quests.TickPlace.height > 0f)
                wrong.Add("an older save's " + id + " is not drawn: help " + (UWHelpLayout.IsOpen ? "open" : "closed") + ", " + (isFolded ? "" : "not ")
                    + "folded before, its note " + help.Quests.NotePlace.height.ToString("0") + " and its switch "
                    + help.Quests.TickPlace.height.ToString("0") + " high");

            yield return Shot("questlog-older");
            help.Quests.SetUnfolded(id, false);
            Set(was);
        }

        /// <summary>A task ticked off and given back by clicks, and a note typed to it: the keys are the note's until Escape, and
        /// Tab in it closes the help.</summary>
        private IEnumerator QuestMarks(UWHelpWindow help, string questId, List<string> wrong)
        {
            UWQuestMarks marks = Scene.Session.QuestLog.Marks;
            UWQuestLog log = Scene.Session.QuestLog;

            bool IsDone() => log.Entries(Scene.Data.GameData.Texts).Find(entry => entry.Quest.Id == questId).State == UWQuestStateEnum.Done;

            help.Quests.SetUnfolded(questId, true);
            yield return BringIntoView(help);
            yield return ClickAt(help.Quests.TickPlace);

            if (!marks.IsTicked(questId) || !IsDone())
                wrong.Add("a click on its switch did not tick the task off");

            yield return BringIntoView(help);
            yield return Shot("questlog-ticked");
            yield return ClickAt(help.Quests.TickPlace);

            if (marks.IsTicked(questId) || IsDone())
                wrong.Add("a second click did not give the task back");

            // The note listens to the keyboard that is current when it is clicked (UWTextEntry.Begin).
            Keyboard.Device();
            yield return BringIntoView(help, true);
            yield return ClickAt(help.Quests.NotePlace);

            if (!help.IsTyping || !Scene.Input.IsTextEntryActive)
                wrong.Add("a click on the note did not give it the keys");

            yield return Keyboard.Type("North done,");

            // Enough lines that the note grows below the list's view.
            for (int line = 0; line < 4; line++)
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.Enter);

            yield return Keyboard.Type("s\u00fcd open");
            yield return Frames();

            if (marks.NoteOf(questId) != "North done,\n\n\n\ns\u00fcd open")
                wrong.Add("the note holds \"" + marks.NoteOf(questId).Replace("\n", "|") + "\"");

            if (help.Quests.NotePlace.yMin < 0f)
                wrong.Add("the list did not follow the note's cursor, its foot at " + help.Quests.NotePlace.yMin.ToString("0"));

            yield return Shot("questlog-note");
            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Escape);
            yield return Frames();

            if (help.IsTyping || !UWHelpLayout.IsOpen)
                wrong.Add(help.IsTyping ? "Escape left the keys with the note" : "Escape in the note closed the help");

            yield return BringIntoView(help);
            yield return ClickAt(help.Quests.NotePlace);
            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Tab);
            yield return Frames();

            if (UWHelpLayout.IsOpen || help.IsTyping || marks.NoteOf(questId).Contains("\t"))
                wrong.Add("Tab in the note did not close the help");

            help.Quests.SetUnfolded(questId, false);
        }

        private IEnumerator ClickAt(Rect place)
        {
            // Near its left end: the switch takes the click on its box and text.
            Vector2 at = new Vector2(place.xMin + 8f, place.center.y);

            yield return Click(false, at, at);
            yield return Frames();
        }

        /// <summary>Scrolls the list until the unfolded entry's note stands on the screen; atFoot: at the list's foot.</summary>
        private IEnumerator BringIntoView(UWHelpWindow help, bool atFoot = false)
        {
            const float Foot = 24f;

            yield return new WaitForSecondsRealtime(0.2f);

            float below = Foot - help.Quests.NotePlace.yMin;
            float above = help.Quests.NotePlace.yMax - (Screen.height * 0.6f);

            if (atFoot || below > 0f || above > 0f)
                help.Quests.Scroll += new Vector2(0f, (atFoot || below > 0f ? below : -above) / UWGuiTheme.Scale);

            yield return new WaitForSecondsRealtime(0.2f);
        }

        /// <summary>A player who has seen every line of the game's quest table, or only those that open the tasks.</summary>
        private void SeeEveryQuestLine(UWSeenLines seen, bool withAdditions = true)
        {
            foreach (UWQuest quest in Scene.Session.Game.QuestTable.Quests)
            {
                foreach (UWQuest.Line line in quest.Lines)
                    seen.Saw(line.Block, line.Index, 1, "Shak");

                if (!withAdditions)
                    continue;

                foreach (UWQuest.Line line in quest.Additions)
                    seen.Saw(line.Block, line.Index, 1, "Shak");

                foreach (UWQuest.Part part in quest.Parts)
                    foreach (UWQuest.Line line in part.Lines)
                        seen.Saw(line.Block, line.Index, 1, "Shak");
            }
        }
    }
}
