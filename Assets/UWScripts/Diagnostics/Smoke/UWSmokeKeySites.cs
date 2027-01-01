using System.Collections;
using System.Collections.Generic;
using UnderworldRevisited.ModernUi;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE KEYS OF BOTH SCHEMES, pressed on the run's own keyboard.
    /// </summary>
    internal sealed class UWSmokeKeySites : UWSmokeStep
    {
        public UWSmokeKeySites(UWSmokeRun run) : base(run)
        {
        }

        private bool IsOptionsUp => IsUw2 ? Uw2.IsOptionsOpen : Scene.GameUi.Options.IsOpen;

        private bool IsBigMapUp => IsUw2 ? Uw2.IsMapOpen : Scene.GameUi.Map.IsMapVisible;

        /// <summary>The options' key of the classic scheme: the last of the second game's six, the first of the first game's.</summary>
        private UnityEngine.InputSystem.Key OptionsKey => IsUw2 ? UnityEngine.InputSystem.Key.F6 : UnityEngine.InputSystem.Key.F1;

        private bool IsMapCarried => IsUw2 ? Uw2.Screen.CarriesMap : Scene.GameUi.IsCarryingMap;

        /// <summary>
        /// THE HOTKEYS OF THE CLASSIC SCHEME (UWHotkeys, one table for both games) with real keys: the options by their key and by a
        /// Ctrl shortcut, no map over them; no shortcut with Alt held too and none on O; the map by M only with one carried; a
        /// key that pages a long text on does nothing else; F7 turns the panel while the view roams, the options' key opens nothing.
        /// </summary>
        internal IEnumerator ClassicKeys()
        {
            const string Step = "classic keys";
            const UnityEngine.InputSystem.Key Escape = UnityEngine.InputSystem.Key.Escape;
            const UnityEngine.InputSystem.Key Ctrl = UnityEngine.InputSystem.Key.LeftCtrl;
            List<string> problems = new List<string>();
            List<string> done = new List<string>();
            Vector2? pointerBefore = Scene.Input.Script.PointerAt;

            // The desktop's mouse stands anywhere: over the setup bar, folded out above the options, it would have the input.
            Scene.Input.Script.PointerAt = MiddleOfScreen;

            yield return Keyboard.Press(OptionsKey);

            if (!IsOptionsUp)
                problems.Add(OptionsKey + " opened no options");

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);

            if (IsBigMapUp)
                problems.Add("M opened the map over the options");

            yield return Keyboard.Press(Escape);

            if (IsOptionsUp)
                problems.Add("Escape left the options up");

            yield return Keyboard.Chord(UnityEngine.InputSystem.Key.Q, Ctrl, UnityEngine.InputSystem.Key.LeftAlt);

            if (IsOptionsUp)
                problems.Add("Ctrl+Alt+Q opened the options");

            yield return Keyboard.Chord(UnityEngine.InputSystem.Key.O, Ctrl);

            if (IsOptionsUp)
                problems.Add("Ctrl+O opened the options");

            yield return Keyboard.Chord(UnityEngine.InputSystem.Key.D, Ctrl);

            if (!IsOptionsUp)
                problems.Add("Ctrl+D opened no options");

            yield return Keyboard.Press(Escape);

            if (IsOptionsUp)
                problems.Add("Escape left the detail page up");

            done.Add("the options");
            yield return CommandKeys(problems, done);
            yield return EscapeUnderSetupBar(problems, done);

            yield return MapByKey(problems, done);

            Plan.Paging.ShowPaged(UWSmokePaging.PagedText);
            yield return null;
            yield return null;

            if (!Plan.Paging.PageWaiting())
            {
                problems.Add("the long text did not wait");
            }
            else
            {
                yield return Keyboard.Press(OptionsKey);

                if (IsOptionsUp)
                    problems.Add(OptionsKey + " opened the options while a long text waited");

                int[] pages = { 1 };
                bool[] untaken = { false };

                yield return Plan.Paging.PressPages(Plan.Paging.PageWaiting, pages, untaken);
                done.Add("a long text");
            }

            yield return BeginRoaming();

            if (!Scene.IsRoaming)
            {
                problems.Add("no roaming view");
            }
            else
            {
                UWPanelTurn turn = IsUw2 ? Uw2.Screen.Hud.Panel.Turn : Scene.GameUi.Panel.Turn;
                UWPanelTurn.SideEnum side = turn.Side;

                yield return Keyboard.Press(OptionsKey);

                if (IsOptionsUp)
                    problems.Add(OptionsKey + " opened the options while the view roamed");

                yield return Keyboard.Press(UnityEngine.InputSystem.Key.F7);
                yield return WaitForPanel(() => turn.IsTurning);

                if (turn.Side == side)
                    problems.Add("F7 did not turn the panel while the view roamed");

                yield return Keyboard.Press(UnityEngine.InputSystem.Key.F7);
                yield return WaitForPanel(() => turn.IsTurning);
                done.Add("the roaming view");
            }

            yield return EndRoaming();

            Scene.Input.Script.PointerAt = pointerBefore;

            if (problems.Count > 0)
                Fail(Step, string.Join("; ", problems));
            else if (ClockFree(Step))
                Ok(Step, string.Join(", ", done));
        }

        /// <summary>
        /// THE COMMANDS' KEYS, F1 to F6, each game's in its icons' order (UWCommandKeys): each lights its command, the same key
        /// again takes it back; the options' opens the panel (ClassicKeys), and in the second game closes it too.
        /// </summary>
        private IEnumerator CommandKeys(List<string> problems, List<string> done)
        {
            UWCommandMode[] modes = IsUw2
                ? new[] { UWCommandMode.Fight, UWCommandMode.Use, UWCommandMode.Get, UWCommandMode.Talk, UWCommandMode.Look }
                : new[] { UWCommandMode.Talk, UWCommandMode.Get, UWCommandMode.Look, UWCommandMode.Fight, UWCommandMode.Use };
            UnityEngine.InputSystem.Key first = IsUw2 ? UnityEngine.InputSystem.Key.F1 : UnityEngine.InputSystem.Key.F2;

            if (Scene.Controller.Command != UWCommandMode.None)
                problems.Add("the command " + Scene.Controller.Command + " was lit before the first key");

            for (int mode = 0; mode < modes.Length; mode++)
            {
                UnityEngine.InputSystem.Key key = first + mode;

                yield return Keyboard.Press(key);

                if (Scene.Controller.Command != modes[mode])
                    problems.Add(key + " lit " + Scene.Controller.Command + ", not " + modes[mode]);

                yield return Keyboard.Press(key);

                if (Scene.Controller.Command != UWCommandMode.None)
                    problems.Add(key + " again left " + Scene.Controller.Command);
            }

            if (IsUw2)
            {
                yield return Keyboard.Press(OptionsKey);

                bool opened = IsOptionsUp;

                yield return Keyboard.Press(OptionsKey);

                if (!opened || IsOptionsUp)
                    problems.Add(OptionsKey + " twice: the options " + (opened ? "opened" : "stayed shut") + ", then "
                        + (IsOptionsUp ? "stayed up" : "were shut"));

                if (IsOptionsUp)
                    yield return Keyboard.Press(UnityEngine.InputSystem.Key.Escape);
            }

            done.Add("the commands");
        }

        /// <summary>Escape in the options with the pointer on the setup bar above them.</summary>
        private IEnumerator EscapeUnderSetupBar(List<string> problems, List<string> done)
        {
            yield return Keyboard.Press(OptionsKey);

            Scene.Input.Script.PointerAt = new Vector2(Screen.width / 2f, Screen.height - 2f);
            yield return null;
            yield return null;

            bool onBar = Scene.Screens.MenuBarTakesInput;

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.Escape);

            if (!onBar)
                problems.Add("the pointer was not on the setup bar over the options");
            else if (IsOptionsUp)
                problems.Add("Escape with the pointer on the setup bar left the options up");
            else
                done.Add("Escape with the pointer on the setup bar");

            Scene.Input.Script.PointerAt = MiddleOfScreen;
            yield return null;
            yield return null;

            if (IsOptionsUp)
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.Escape);
        }

        /// <summary>
        /// THE HOTKEYS OF THE MODERN SCHEME, as ClassicKeys: F1 opens and closes the game menu, Shift+F1 is not its key; under the
        /// open menu neither M nor a shortcut acts; while the view roams none of them does or says anything; F9 tracks with the
        /// left Ctrl held.
        /// </summary>
        internal IEnumerator ModernKeys()
        {
            const string Step = "modern keys";
            List<string> problems = new List<string>();
            List<string> done = new List<string>();
            Vector2? pointerBefore = Scene.Input.Script.PointerAt;

            Scene.Input.Script.PointerAt = MiddleOfScreen;

            // Twice: with the debug keys on it is the debug panel's, which is shut again.
            for (int time = 0; time < 2; time++)
            {
                yield return Keyboard.Chord(UnityEngine.InputSystem.Key.F1, UnityEngine.InputSystem.Key.LeftShift);

                if (Modern.IsMenuOpen)
                {
                    problems.Add("Shift+F1 opened the game menu");
                    Modern.Menu.CloseMenu();
                }
            }

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.F1);

            if (!Modern.IsMenuOpen)
                problems.Add("F1 opened no game menu");

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);

            if (IsBigMapUp)
                problems.Add("M opened the map over the game menu");

            yield return Keyboard.Chord(UnityEngine.InputSystem.Key.S, UnityEngine.InputSystem.Key.RightCtrl);

            if (Modern.IsMenuOpen && Modern.Menu.Page != UWModernGameMenu.PageEnum.Main)
                problems.Add("right Ctrl+S changed the open menu's page");

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.F1);

            if (Modern.IsMenuOpen)
            {
                problems.Add("F1 left the game menu open");
                Modern.Menu.CloseMenu();
            }

            yield return Keyboard.Chord(UnityEngine.InputSystem.Key.S, UnityEngine.InputSystem.Key.RightCtrl);

            if (Modern.Menu.Page != UWModernGameMenu.PageEnum.Save)
                problems.Add("right Ctrl+S opened no save page");

            Modern.Menu.CloseMenu();
            yield return null;
            done.Add("the game menu");

            yield return MapByKey(problems, done);

            long before = SaidCount();

            yield return Keyboard.Chord(UnityEngine.InputSystem.Key.F9, UnityEngine.InputSystem.Key.LeftCtrl);
            yield return null;

            if (SaidCount() == before)
                problems.Add("F9 with the left Ctrl held said nothing");

            yield return BeginRoaming();

            if (!Scene.IsRoaming)
            {
                problems.Add("no roaming view");
            }
            else
            {
                before = SaidCount();

                yield return Keyboard.Press(UnityEngine.InputSystem.Key.F1);
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);
                yield return Keyboard.Chord(UnityEngine.InputSystem.Key.S, UnityEngine.InputSystem.Key.RightCtrl);

                if (Modern.IsMenuOpen || IsBigMapUp || SaidCount() != before)
                    problems.Add("the keys acted while the view roamed: game menu " + Modern.IsMenuOpen + ", map " + IsBigMapUp + ", lines "
                        + (SaidCount() - before));

                done.Add("the roaming view");
            }

            yield return EndRoaming();

            Scene.Input.Script.PointerAt = pointerBefore;

            if (problems.Count > 0)
                Fail(Step, string.Join("; ", problems));
            else if (ClockFree(Step))
                Ok(Step, string.Join(", ", done));
        }

        /// <summary>M opens the map only with one carried, and closes it, as Escape does.</summary>
        private IEnumerator MapByKey(List<string> problems, List<string> done)
        {
            bool carried = IsMapCarried;

            yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);

            if (IsBigMapUp != carried)
                problems.Add("M with a map carried " + carried + ": the map up " + IsBigMapUp);

            if (IsBigMapUp)
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);

            if (IsBigMapUp)
                problems.Add("M left the map up");

            if (carried)
            {
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.M);
                yield return Keyboard.Press(UnityEngine.InputSystem.Key.Escape);

                if (IsBigMapUp)
                    problems.Add("Escape left the map up");
            }

            done.Add(carried ? "the map" : "no map carried, none opened");
        }

        /// <summary>Roaming Sight's effect put into the active spells; the view leaves within a few frames.</summary>
        private IEnumerator BeginRoaming()
        {
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;

            if (vitals == null || !vitals.Spells.TryAddActiveSpell(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor, 3))
                yield break;

            float until = Time.realtimeSinceStartup + 3f;

            while (!Scene.IsRoaming && Time.realtimeSinceStartup < until)
                yield return null;
        }

        private IEnumerator EndRoaming()
        {
            Scene.Session.PlayerState.Vitals?.Spells.EndSpellEffect(UWMiscSpellRules.MajorClass, UWMiscSpellRules.RoamingSightEffectMinor);

            float until = Time.realtimeSinceStartup + 3f;

            while (Scene.IsRoaming && Time.realtimeSinceStartup < until)
                yield return null;

            yield return null;
        }
    }
}
