using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHAT BOTH GAMES' CHARACTER CREATIONS DO ALIKE: one controller over a per-game view. The two
    /// screens (UWCharacterCreationScreen, UWCharacterCreationScreenUw2) run the same model (UWCharacterGeneration: both
    /// games share CHRGEN.DAT and the rules of gen_char) with the same input: pickopt's keys, mousopt's press,
    /// the gamepad's stepping, Escape (gen_char's choice -1), the name's typing, showing and hiding with the clock's hold.
    /// That is here; each game keeps what differs: the book's drawing and layout, how an answer is lit, where the
    /// pointer finds an answer, the name box, and the end (the first game rebuilds the scene at once, the second shows
    /// "awakens . . ." first). Two rules of the name stay per game, as each CHARGEN.C has them: the first game's Escape
    /// ends the name as Enter does and the name is trimmed, the second game's pickopt reads no Escape and takes no leading
    /// space (EscapeEndsName, TakesLeadingSpace).
    ///
    /// One game runs at a time, so the open and typing flags are one pair for both (UWOpenScreens).
    /// </summary>
    public abstract class UWCharacterCreationScreenBase : UWSceneBehaviour
    {
        public bool IsOpen { get; private set; }

        protected DataImport Data { get; private set; }

        protected UWCharacterGeneration Generation { get; private set; }

        protected Canvas ScreenCanvas { get; private set; }

        protected RectTransform Frame { get; private set; }

        protected UWFont Font { get; private set; }

        protected Color32 TextColour { get; private set; }

        protected FilterMode Filter { get; private set; } = FilterMode.Point;

        /// <summary>The lit answer, -1 for none.</summary>
        protected int Selected { get; private set; } = -1;

        /// <summary>What has been typed of the name.</summary>
        protected string Typed { get; private set; } = string.Empty;

        private bool _press;

        private UWCharacterGeneration.Stage _litStage;

        private bool _nameAboveGrid;

        private UWTextEntry _nameEntry;

        private UWControlScheme _controls;

        private readonly UWPadEntryStepper _padStepper = new UWPadEntryStepper();

        private readonly List<Rect> _padRects = new List<Rect>();

        private string _steppedStage;

        // ------------------------------------------------- What each game gives

        /// <summary>The palette and index of the book's text colour.</summary>
        protected abstract int TextPalette { get; }

        protected abstract int TextColourIndex { get; }

        /// <summary>The canvas's name in the scene.</summary>
        protected abstract string CanvasName { get; }

        /// <summary>The warning when CHRGEN.DAT or SKILLS.DAT is missing.</summary>
        protected abstract string MissingDataWarning { get; }

        /// <summary>The book and its fixed parts on Frame (the canvas is made; it is hidden afterwards).</summary>
        protected abstract void BuildScreen();

        /// <summary>After the model's Begin, before the first drawing (the first game reads the start square).</summary>
        protected virtual void OnOpening()
        {
        }

        /// <summary>Before any input each frame; true when the frame is the view's (the second game's "awakens").</summary>
        protected virtual bool UpdateView()
        {
            return false;
        }

        /// <summary>The left page and the question with its answers, drawn anew for the model's stage; the answers
        /// unlit. The name box is the view's at the name's stage (PlaceNameBox).</summary>
        protected abstract void Draw();

        /// <summary>The answers on the right page.</summary>
        protected abstract int AnswerCount { get; }

        /// <summary>An answer's picture, for the gamepad's stepping and the pointer.</summary>
        protected abstract RawImage AnswerImage(int answer);

        /// <summary>The answers in a row: the arrows move by one or by a row.</summary>
        protected abstract int Columns { get; }

        /// <summary>The lit answer moves: the old one back to plain (-1 for none), the new one lit.</summary>
        protected abstract void ShowLight(int old, int current);

        /// <summary>The answer under the pointer, -1 for none: by default the answer whose picture is under it.</summary>
        protected virtual int AnswerUnderPointer()
        {
            for (int at = 0; at < AnswerCount; at++)
            {
                if (Input.Pointer.IsOver(AnswerImage(at)))
                    return at;
            }

            return -1;
        }

        /// <summary>"Yes" to keeping the character: the game starts (at once or after a last picture).</summary>
        protected abstract void Finish();

        /// <summary>The name box and its prompt, at the original's row or above the letter grid (NameAboveGrid).</summary>
        protected abstract void PlaceNameBox();

        /// <summary>The typed name drawn (Typed).</summary>
        protected abstract void ShowTyped();

        /// <summary>The first game's Escape ends the name as Enter does (uw1 CHARGEN.C:637-641); the second game's pickopt
        /// reads none.</summary>
        protected abstract bool EscapeEndsName { get; }

        /// <summary>A space as the name's first character: the first game takes it and trims the name at the end, the
        /// second game's pickopt refuses it.</summary>
        protected abstract bool TakesLeadingSpace { get; }

        // ------------------------------------------------- Showing

        protected override void Entered()
        {
            JoinInput(UWInputLayer.CharacterName, () => Scene.Screens.IsTypingName);
            JoinInput(UWInputLayer.CharacterCreation, () => Scene.Screens.IsCreationOpen);
        }

        public void Init(DataImport data)
        {
            // The screens outlive the scene (UWOpenScreens) - freshly loaded, nothing is open.
            Scene.Screens.IsCreationOpen = false;
            Scene.Screens.IsTypingName = false;

            Data = data;
            Generation = new UWCharacterGeneration(data.GameData.Texts, data.GameData.MiscDataFiles, Scene.Session);
            TextColour = UWScreenUi.GetColour(data.GameData.Palettes, TextPalette, TextColourIndex);

            if (Scene.Tuning != null)
                Filter = Scene.Tuning.TextureFilterMode;
        }

        public void Show()
        {
            if (Data == null || Generation == null || !Generation.IsLoaded)
            {
                Debug.LogWarning(MissingDataWarning);
                return;
            }

            EnsureCanvas();

            // The start of the LAST new game is long done by now. The flag is static and survives the scene restart on
            // purpose (UWGameStart.ShowsMainMenu), but left standing it would make the main menu believe that this creation, too,
            // had started a game when Escape closed it.
            Scene.GameStart.CreationOpened();

            // The bonus points dealt by hand when chosen (the first game's deviation).
            Generation.ManualAttributes = Settings.ManualAttributes;
            Generation.Begin();
            OnOpening();

            ScreenCanvas.gameObject.SetActive(true);
            IsOpen = true;
            Scene.Screens.IsCreationOpen = true;
            Selected = -1;

            SetModal(true);
            Scene.Holds.Hold(UWClockHolds.CharacterCreationHold);

            Refresh();
        }

        public void Hide()
        {
            EndTyping();

            IsOpen = false;
            Scene.Screens.IsCreationOpen = false;

            if (ScreenCanvas != null)
                ScreenCanvas.gameObject.SetActive(false);

            // The main menu takes over the lock and the time again right away, if it is still there.
            SetModal(false);
            Scene.Holds.Release(UWClockHolds.CharacterCreationHold);
        }

        // ------------------------------------------------- Input

        private void Update()
        {
            if (!IsOpen || UpdateView())
                return;

            if (Generation.CurrentStage == UWCharacterGeneration.Stage.Name)
            {
                UpdateTyping();
                return;
            }

            if (Scene.Screens.IsTypingName)
                EndTyping();

            Keyboard keys = Input.Keyboard;

            // B as Escape (UWInputLayers), Alt+X too.
            if (Scene.InputLayers.Takes(UWInputLayer.CharacterCreation) || (keys != null && keys.altKey.isPressed && keys.xKey.wasPressedThisFrame))
            {
                Back();
                return;
            }

            StepByPad();

            if (FollowPress())
                return;

            // PICKOPT'S KEYS (uw1 game/CHARGEN.C:419-519, the second game's the same): the arrows move the light by one or
            // by a row, Home and Page Up to the first answer, End and Page Down to the last, Enter chooses the lit one.
            int count = AnswerCount;

            if (keys == null || count == 0)
                return;

            int selected = Selected;

            if (keys.downArrowKey.wasPressedThisFrame)
                selected = Move(Columns);
            else if (keys.upArrowKey.wasPressedThisFrame)
                selected = Move(-Columns);
            else if (keys.rightArrowKey.wasPressedThisFrame)
                selected = Move(1);
            else if (keys.leftArrowKey.wasPressedThisFrame)
                selected = Move(-1);
            else if (keys.homeKey.wasPressedThisFrame || keys.pageUpKey.wasPressedThisFrame)
                selected = 0;
            else if (keys.endKey.wasPressedThisFrame || keys.pageDownKey.wasPressedThisFrame)
                selected = count - 1;
            else if (UWTextEntry.EnterPressed && Selected >= 0)
            {
                Choose(Selected);
                return;
            }

            Light(selected);
        }

        private int Move(int step)
        {
            int selected = Selected + step;

            return selected < 0 ? 0 : selected >= AnswerCount ? AnswerCount - 1 : selected;
        }

        /// <summary>selopt: the answer lit, the one lit before back to plain.</summary>
        protected void Light(int answer)
        {
            if (answer < 0 || answer >= AnswerCount || answer == Selected)
                return;

            int old = Selected;

            Selected = answer;
            ShowLight(old, answer);
        }

        /// <summary>
        /// MOUSOPT (uw1 CHARGEN.C:376-413): any button's press lights the answer under the pointer while it is held - the
        /// last one lit stays lit off the answers - and letting go over an answer chooses it. True while a press is followed.
        /// The system mouse's buttons and the gamepad's (A) through UWPointer.
        /// </summary>
        private bool FollowPress()
        {
            if (!Input.Pointer.HasMouse)
                return false;

            if (!_press && Input.Pointer.AnyPressed)
                _press = true;

            if (!_press)
                return false;

            int answer = AnswerUnderPointer();

            if (answer >= 0)
                Light(answer);

            if (Input.Pointer.AnyHeld)
                return true;

            _press = false;

            if (answer >= 0)
                Choose(answer);

            return true;
        }

        /// <summary>
        /// THE GAMEPAD (UWPadEntryStepper, as in the other menus): the d-pad and the
        /// walk stick put the pointer onto the answers and A chooses. A new question snaps onto its first answer - not the
        /// manual dealing of the points, whose plus and minus are pressed again and again: its answers change with every
        /// point, the pointer stays where it is. While the pad drives the pointer the lit answer follows it.
        /// </summary>
        private void StepByPad()
        {
            _padRects.Clear();

            for (int at = 0; at < AnswerCount; at++)
            {
                Rect rect = UWScreenUi.ScreenRectOf(AnswerImage(at));

                if (rect.width > 0f)
                    _padRects.Add(rect);
            }

            string stage = Generation.CurrentStage == UWCharacterGeneration.Stage.Attributes
                ? Generation.CurrentStage.ToString()
                : Generation.CurrentStage + "|" + string.Join("|", Generation.Choices);

            if (stage != _steppedStage)
            {
                _steppedStage = stage;
                _padStepper.Opened(Input);
                return;
            }

            _padStepper.Update(Input, _padRects);

            if (Input.Pad.IsActive && !_press)
                Light(AnswerUnderPointer());
        }

        /// <summary>Escape (gen_char's choice -1, CHARGEN.C:573-578): from the first question back to the main menu, from
        /// any other the creation starts again.</summary>
        private void Back()
        {
            if (Generation.CurrentStage == UWCharacterGeneration.Stage.Sex)
            {
                Hide();
                return;
            }

            Generation.Begin();
            Refresh();
        }

        private void Choose(int choice)
        {
            UWCharacterGeneration.Stage before = Generation.CurrentStage;

            Generation.Choose(choice);

            if (before == UWCharacterGeneration.Stage.Confirm && Generation.CurrentStage == UWCharacterGeneration.Stage.Done)
            {
                Finish();
                return;
            }

            Refresh();
        }

        // ------------------------------------------------- The name

        /// <summary>Whether the name box stands above the letter grid (placed so by PlaceNameBox).</summary>
        protected bool NameAboveGrid => _nameAboveGrid;

        private void UpdateTyping()
        {
            if (!Scene.Screens.IsTypingName)
            {
                Scene.Screens.IsTypingName = true;
                Typed = string.Empty;
                NameEntry().Begin();
                ShowTyped();
            }

            // The letter grid shown or gone: the box moves above it or back.
            if (Input.Letters.IsShown != _nameAboveGrid)
            {
                _nameAboveGrid = Input.Letters.IsShown;
                PlaceNameBox();
                ShowTyped();
            }

            // Escape: the first game's ends the name as Enter does, without a name typed it stays here (the original
            // would go on with the old name, ours has none); the second game's press is the name's and goes nowhere.
            bool escape = Scene.InputLayers.Takes(UWInputLayer.CharacterName);

            if ((escape && EscapeEndsName) || UWTextEntry.EnterPressed)
            {
                string name = TakesLeadingSpace ? Typed.Trim() : Typed;

                if (name.Length == 0)
                    return;

                EndTyping();
                Generation.SetName(name);
                Refresh();
                return;
            }

            if (UWTextEntry.BackspacePressed && Typed.Length > 0)
            {
                Typed = Typed.Substring(0, Typed.Length - 1);
                ShowTyped();
            }

            // Where no text events arrive (Linux), the keys themselves (UWTypedKeys).
            NameEntry().ReadKeys();
        }

        /// <summary>The name's typing (UWTextEntry): printable ASCII and the language's letters a save keeps (the German
        /// umlauts and sharp s as their Latin-1 byte in PLAYER.DAT; the letter grid offers them).</summary>
        private UWTextEntry NameEntry()
        {
            if (_nameEntry == null)
                _nameEntry = new UWTextEntry(Input, OnTyped, UWTextEntry.IsTypeableAndStorable);

            return _nameEntry;
        }

        /// <summary>A typed character (pickopt): up to 29 while the pen stays inside the box, the prompt's and the typed
        /// text's width as the original pen moves (UWCharacterGeneration.AcceptsNameCharacter).</summary>
        private void OnTyped(char letter)
        {
            if (!Scene.Screens.IsTypingName || (!TakesLeadingSpace && Typed.Length == 0 && char.IsWhiteSpace(letter)))
                return;

            if (!UWCharacterGeneration.AcceptsNameCharacter(Typed.Length, Width(Generation.QuestionText + Typed)))
                return;

            Typed += letter;
            ShowTyped();
        }

        private void EndTyping()
        {
            Scene.Screens.IsTypingName = false;

            if (_nameEntry != null)
                _nameEntry.End();
        }

        // ------------------------------------------------- Drawing

        /// <summary>Everything anew after each answer (gen_char's loop): the view draws, then the first answer is lit -
        /// pickopt's selopt(opt, 0) - except in the manual dealing of the points, which keeps its light from point to
        /// point.</summary>
        protected void Refresh()
        {
            UWCharacterGeneration.Stage stage = Generation.CurrentStage;
            bool keepLight = stage == UWCharacterGeneration.Stage.Attributes && _litStage == stage;
            int kept = Selected;

            _litStage = stage;
            _press = false;
            Selected = -1;

            if (stage == UWCharacterGeneration.Stage.Name)
                _nameAboveGrid = Input.Letters.IsShown;

            Draw();

            if (AnswerCount > 0)
                Light(keepLight && kept >= 0 ? Mathf.Min(kept, AnswerCount - 1) : 0);
        }

        /// <summary>A text's width in the creation's font.</summary>
        protected int Width(string text)
        {
            return Font != null && !string.IsNullOrEmpty(text) ? Font.MeasureText(text, 0, UWFontRenderer.CharacterSpacing) : 0;
        }

        private void SetModal(bool modal)
        {
            if (_controls == null)
                _controls = GetComponentInParent<UWControlScheme>();

            if (_controls == null)
                _controls = Scene.ControlScheme;

            if (_controls != null)
                _controls.SetUiModal("character creation", modal);

            if (modal)
                Input.Pointer.IsShown = true;
        }

        private void EnsureCanvas()
        {
            if (ScreenCanvas != null)
                return;

            Font = Data.GameData.Fonts.Get(UWFonts.FontType.CharacterGeneration);
            ScreenCanvas = UWScreenUi.CreateCanvas(transform, CanvasName, UWUiSorting.CharacterCreation, out RectTransform frame);
            Frame = frame;

            BuildScreen();
            ScreenCanvas.gameObject.SetActive(false);
        }
    }
}
