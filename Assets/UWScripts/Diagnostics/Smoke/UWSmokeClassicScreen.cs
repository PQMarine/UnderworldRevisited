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

        /// <summary>The map opened and closed (the second game's only when the map is carried).</summary>
        internal IEnumerator Map()
        {
            if (IsUw2)
            {
                UWGameScreenUw2 screen = Uw2.Screen;

                if (screen == null || !screen.CarriesMap)
                {
                    Skip("map", "no map carried");
                    yield break;
                }

                bool opened = screen.OpenBigMap();

                yield return Until("the map open", () => Uw2.IsMapOpen, 2f);
                yield return Shot("map");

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
                else if (ClockFree("map"))
                    Ok("map", "opened (the world held) and closed");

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
            else if (ClockFree("map"))
                Ok("map", "opened (the world held) and closed");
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
    }
}
