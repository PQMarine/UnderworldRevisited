using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S MAIN MENU, ITS OWN LINES. UWMainMenu keeps the shared machinery - the screen, the buttons' pictures,
    /// the cutscenes, the version line, the switch to
    /// the other game, the modes. This part is handed to the menu by the second game's front end (UWFrontEndUw2.ShowMenu,
    /// UWMainMenu.InitWithPart). Its rules are in UWMainMenu's class comment (MAINMENU.C real_start, parse_start_input,
    /// parse_start_mouse, do_journey): three or four buttons with one always lit, the save list and its reenter, the
    /// work-in-progress line with its "i", the captions in the game's own colours, its pointer and its theme.
    /// </summary>
    internal sealed class UWMainMenuUw2
    {
        private UWInput Input => _menu.Scene.Input;

        internal UWMainMenuUw2(UWMainMenu menu)
        {
            _menu = menu;
        }

        /// <summary>The menu this part belongs to.</summary>
        private readonly UWMainMenu _menu;

        /// <summary>The buttons the main menu shows: Journey Onward is left out, as the original does
        /// without a saved game.</summary>
        private const int ButtonsWithoutSave = 3;

        /// <summary>ASKED ONCE WHEN THE BUTTONS SHOW: ShownButtons is asked
        /// several times a frame, and each ask would look for the saves on disk - the save folder worked out anew and up to four
        /// slots' LEV.ARK checked, every frame while the second game's menu shows.</summary>
        internal int ShownButtons => !_saveWhenShown ? ButtonsWithoutSave : UWMainMenu.ButtonCount;

        private bool _saveWhenShown;

        /// <summary>Whether the save folder holds a save of the second game (MAINMENU.C get_save_descs): the main
        /// menu offers Journey Onward then, as the original with a saved game. Also the opening's question
        /// (UWSplashSequence: do_intro_scene).</summary>
        internal static bool AnySave(UWDataImport.Install.UWInstallation installation)
        {
            string root = installation.SavegameRoot;

            for (int slot = 1; slot <= UWSavegameSlots.SlotCount; slot++)
            {
                if (UWSavegameSlots.Exists(root, slot))
                    return true;
            }

            return false;
        }

        /// <summary>The second game's creation, made by the main menu when first asked.</summary>
        private UWCharacterCreationScreenUw2 _creation;

        /// <summary>The second game's lit button or description (parse_start_input's cur), the press it
        /// follows, the slots its list shows, the description drawn lit, and the save being re-entered.</summary>
        private int _lit;

        /// <summary>The buttons shown, counted once when they show (ShownButtons looks for saves on disk).</summary>
        private int _shown;

        /// <summary>A press of the pointer's button is held over the second game's buttons: the one under it is lit, and it
        /// chooses on the release (mousopt).</summary>
        private bool _buttonPress;

        private readonly List<int> _slots = new List<int>();

        private int _drawnLit = -1;

        private RawImage _reenter;

        /// <summary>The second game's menu says that it is not done.</summary>
        private RawImage _workInProgress;

        /// <summary>Where that line stands, under the buttons at the screen's foot.</summary>
        private const int WorkInProgressTop = 186;

        /// <summary>
        /// THE "i" BEHIND THAT LINE: a click shows
        /// what the alpha holds and lacks (menu.uw2_alpha_info) in a box over the menu; any click or Escape closes it.
        /// </summary>
        private RawImage _alphaInfoButton;

        private Image _alphaInfoBox;

        private Text _alphaInfoText;

        /// <summary>The gap between the line and its "i", in the original's pixels.</summary>
        private const int AlphaInfoGap = 6;

        /// <summary>The box's width and height in the original's pixels (it is unsqueezed against the 4:3 pixel).</summary>
        private const int AlphaInfoWidth = 236;

        private const int AlphaInfoHeight = 84;

        /// <summary>The box's text size in the frame's units, as the version line's.</summary>
        private const int AlphaInfoFontSize = 7;

        private float _reenterTime = -1f;

        private int _reenterSlot;

        /// <summary>How long "You reenter the Underworld . . ." stands before the session loads - the original
        /// shows it while it restores.</summary>
        public const float ReenterSeconds = 1.5f;
        /// <summary>The part's own pieces in the menu's frame (UWMainMenu.EnsureCanvas).</summary>
        internal void Build(RectTransform frame)
        {
            _reenter = UWUiKit.CreateRawImageAt(frame, "Reenter", 0, 0);
            _reenter.gameObject.SetActive(false);

            _workInProgress = UWUiKit.CreateRawImageAt(frame, "Work in progress", 0, WorkInProgressTop);
            _workInProgress.gameObject.SetActive(false);

            _alphaInfoButton = UWUiKit.CreateRawImageAt(frame, "Alpha info button", 0, WorkInProgressTop);
            _alphaInfoButton.gameObject.SetActive(false);

            _alphaInfoBox = UWUiKit.CreateImage(frame, "Alpha info", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Color(0.08f, 0.07f, 0.06f, 0.92f));
            _alphaInfoText = UWUiKit.CreateText(_alphaInfoBox.transform, "Alpha info text", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                TextAnchor.MiddleLeft, new Color(0.9f, 0.88f, 0.82f),
                new UWUiKit.TextStyle { KeepsItsFont = true, Wraps = true, Effect = UWUiKit.TextEffectEnum.None });
            _alphaInfoText.fontSize = AlphaInfoFontSize;
            _alphaInfoBox.gameObject.SetActive(false);
        }

        /// <summary>Whether a save is there, asked once as the buttons show (ShownButtons).</summary>
        internal void CountSaves()
        {
            _saveWhenShown = AnySave(_menu.Scene.Installation);
        }

        /// <summary>The buttons shown: the work-in-progress line, one button lit from the start (real_start's sel).</summary>
        internal void ShowButtons()
        {
            ShowWorkInProgress();
            _reenter.gameObject.SetActive(false);
            _reenterTime = -1f;
            _buttonPress = false;
            _shown = ShownButtons;
            _lit = _shown == UWMainMenu.ButtonCount ? UWClassicLayoutUw2.MainMenu.LitWithSaves : UWClassicLayoutUw2.MainMenu.LitWithoutSaves;
            LightButtons();
        }

        /// <summary>The second game's own pointer over its menu, save list and creation (UWMenuPointerUw2), in place of the
        /// provisional system arrow.</summary>
        internal void ApplyPointer()
        {
            _menu.Scene.Uw2.MenuPointer.Apply(_menu.Data);
        }

        /// <summary>The menu's theme asked for again (MAINMENU.C:147): after each choice and after any sequence over it.</summary>
        internal void RequestTheme()
        {
            _menu.Scene.Audio.MusicUw2?.RequestNow(UWMusicSelectorUw2.MenuTheme);
        }

        /// <summary>Whether its creation is up.</summary>
        internal bool IsCreationOpen => _creation != null && _creation.IsOpen;

        /// <summary>A button's caption over its picture, at left/top of the button.</summary>
        internal void SetCaption(int button, bool lit, string id, UWFont font, int left, int top)
        {
            // THE SECOND GAME'S CAPTIONS in its buttons' own colours (UWClassicLayoutUw2.MainMenu.Caption*; in the first
            // game's colours they would come out green): dark grey idle with a light edge, lavender lit with a dark red
            // edge, the edge one and two pixels left and one row below, as OPBTN.GR paints them.
            const int Palette = UWClassicLayoutUw2.MainMenu.Palette;
            Color32 ink = UWColourVision.Apply(UWScreenUi.GetColour(_menu.Data.GameData.Palettes, Palette,
                lit ? UWClassicLayoutUw2.MainMenu.CaptionLitColour : UWClassicLayoutUw2.MainMenu.CaptionColour));
            Color32 edgeColour = UWColourVision.Apply(UWScreenUi.GetColour(_menu.Data.GameData.Palettes, Palette,
                lit ? UWClassicLayoutUw2.MainMenu.CaptionLitEdge : UWClassicLayoutUw2.MainMenu.CaptionEdge));
            int[] edgeLeft = UWClassicLayoutUw2.MainMenu.CaptionEdgeLeft;

            // BROAD LETTERS: the painted captions are broad with the
            // edge as a thin rim, FONTBIG's strokes one pixel wide - the lit lavender would drown in its red edge. The first
            // copy is the edge left and below, the second the ink again one pixel right, under the caption: every stroke
            // two pixels wide, the edge showing only at its left and lower side.
            for (int shadowIndex = 0; shadowIndex < UWMainMenu.s_captionShadowOffsets.Length; shadowIndex++)
            {
                RawImage shadow = _menu.CaptionShadows[button, shadowIndex];
                bool edge = shadowIndex < edgeLeft.Length;

                UWScreenUi.SetText(shadow, font, UWText.T(id), edge ? edgeColour : ink, UWScreenUi.ScreenWidth, true);
                UWScreenUi.Place(shadow, edge ? left - edgeLeft[shadowIndex] : left + 1, edge ? top + 1 : top);
            }

            UWScreenUi.SetText(_menu.Captions[button], font, UWText.T(id), ink, UWScreenUi.ScreenWidth, true);
            UWScreenUi.Place(_menu.Captions[button], left, top);
        }

        private void ShowWorkInProgress()
        {
            UWFont font = _menu.Data.GameData.Fonts.Get(UWFonts.FontType.Big);
            string text = UWDataImport.UWData.UWText.T("menu.work_in_progress");
            const string InfoMark = "(i)";
            int width = BigWidth(font, text);
            int infoWidth = BigWidth(font, InfoMark);
            int left = (UWScreenUi.ScreenWidth - (width + AlphaInfoGap + infoWidth)) / 2;
            Color colour = UWColourVision.Apply(UWScreenUi.GetColour(_menu.Data.GameData.Palettes, UWClassicLayoutUw2.MainMenu.Palette,
                UWClassicLayoutUw2.MainMenu.ListLitColour));

            _workInProgress.gameObject.SetActive(true);
            UWScreenUi.Place(_workInProgress, left, WorkInProgressTop);
            UWScreenUi.SetText(_workInProgress, font, text, colour, width + 1, false);

            _alphaInfoButton.gameObject.SetActive(true);
            UWScreenUi.Place(_alphaInfoButton, left + width + AlphaInfoGap, WorkInProgressTop);
            UWScreenUi.SetText(_alphaInfoButton, font, InfoMark, colour, infoWidth + 1, false);

            ShowAlphaInfo(false);
        }

        /// <summary>The alpha's box shown or hidden; unsqueezed against the frame's 4:3 pixel like the version line.</summary>
        private void ShowAlphaInfo(bool show)
        {
            if (_alphaInfoBox == null)
                return;

            if (show)
            {
                float factor = UWClassicScreen.HorizontalPixelFactor;

                _alphaInfoBox.rectTransform.localScale = new Vector3(factor > 0f ? 1f / factor : 1f, 1f, 1f);
                _alphaInfoBox.rectTransform.sizeDelta = new Vector2(AlphaInfoWidth * (factor > 0f ? factor : 1f), AlphaInfoHeight);
                _alphaInfoText.rectTransform.sizeDelta = _alphaInfoBox.rectTransform.sizeDelta - new Vector2(16f, 10f);
                _alphaInfoText.text = UWDataImport.UWData.UWText.T("menu.uw2_alpha_info");
            }

            _alphaInfoBox.gameObject.SetActive(show);
        }

        /// <summary>The "i" and its box while the second game's buttons show (true: the click or key is taken).</summary>
        internal bool UpdateAlphaInfo()
        {
            if (_alphaInfoBox == null || _alphaInfoButton == null || !_alphaInfoButton.gameObject.activeSelf)
                return false;

            if (_alphaInfoBox.gameObject.activeSelf)
            {
                if (Input.Mouse.MouseLeftPressedFree || (Input.Pointer.RightPressed && !Input.Mouse.IsBlocked)
                    || (Input.HasKeyboard && Input.Keyboard.escapeKey.wasPressedThisFrame))
                    ShowAlphaInfo(false);

                return true;
            }

            if (!Input.Mouse.MouseLeftPressedFree
                || !RectTransformUtility.RectangleContainsScreenPoint(_alphaInfoButton.rectTransform, Input.Pointer.Position, null))
                return false;

            ShowAlphaInfo(true);

            return true;
        }

        /// <summary>The second game's Create Character (UW2 plan phase 3 step 5): its own creation screen,
        /// whose "Yes" starts the session.</summary>
        private void OpenCharacterCreation()
        {
            if (_creation == null)
            {
                _creation = _menu.GetComponent<UWCharacterCreationScreenUw2>();

                if (_creation == null)
                    _creation = _menu.Scene.Add<UWCharacterCreationScreenUw2>(_menu.gameObject);

                _creation.Init(_menu.Data);
            }

            _menu.MenuMode = UWMainMenu.Mode.CharacterCreation;
            _creation.Show();

            if (!_creation.IsOpen)
                _menu.ShowButtons();
        }

        /// <summary>The buttons: the pad, the keys and the pointer (Input), the light, and what was chosen.</summary>
        internal void UpdateButtons()
        {
            _menu.StepByPad(_menu.Buttons, _shown);

            // The switch line one entry after the buttons for the keys (UWMainMenu.SetSwitchKeyLit).
            bool hasSwitch = _menu.HasSwitch;
            int chosen = ReadChoice(_shown + (hasSwitch ? 1 : 0), ButtonAt, false, out bool _);

            LightButtons();
            _menu.SetSwitchKeyLit(hasSwitch && _lit == _shown);

            if (hasSwitch && chosen == _shown)
                _menu.ChooseSwitch();
            else if (chosen == UWMainMenu.CreateCharacterButton)
                OpenCharacterCreation();
            else if (chosen == UWMainMenu.JourneyOnwardButton)
                ShowSaveList();
            else if (chosen == UWMainMenu.IntroductionButton)
                _menu.PlayCutscenes(UWMainMenu.IntroductionCutscene, IntroductionSecondCutscene);
            else if (chosen == UWMainMenu.AcknowledgementsButton)
                _menu.PlayCutscenes(UWMainMenu.AcknowledgementsCutscene);
        }

        /// <summary>The second game's introduction is two cutscenes, 0 then 1 (MAINMENU.C:211-212, do_intro_scene).</summary>
        private const int IntroductionSecondCutscene = 1;

        private void LightButtons()
        {
            for (int at = 0; at < UWMainMenu.ButtonCount; at++)
                _menu.SetButton(at, at == _lit);
        }

        private int ButtonAt()
        {
            for (int at = 0; at < _shown; at++)
            {
                if (Input.Pointer.IsOver(_menu.Buttons[at]))
                    return at;
            }

            return -1;
        }

        private int SaveAt()
        {
            for (int at = 0; at < _slots.Count; at++)
            {
                if (Input.Pointer.IsOver(_menu.SaveLabels[at]))
                    return at;
            }

            return -1;
        }

        /// <summary>
        /// parse_start_input and parse_start_mouse over count entries: the light moved by the keys and kept
        /// inside them, a press followed (the entry under the pointer lit while held), and what was chosen -
        /// the entry let go on, or the lit one on Enter; -1 for none. back: Escape or Alt+X in the list.
        /// </summary>
        private int ReadChoice(int count, System.Func<int> underPointer, bool list, out bool back)
        {
            back = false;

            // The gamepad steps the pointer over the buttons (_menu.StepByPad): the light follows it, as the keys move it.
            // The mouse lights only while pressed, as the original's mousopt.
            if (Input.Pad.IsActive && !_buttonPress)
            {
                int underPad = underPointer();

                if (underPad >= 0)
                    _lit = underPad;
            }

            // The buttons through UWPointer: the system mouse's and the gamepad's (A clicks; Mouse.current is the system
            // mouse alone).
            if (Input.Pointer.HasMouse)
            {
                if (!_buttonPress && Input.Pointer.AnyPressed)
                    _buttonPress = true;

                if (_buttonPress)
                {
                    int under = underPointer();

                    if (under >= 0)
                        _lit = under;

                    if (Input.Pointer.AnyHeld)
                        return -1;

                    _buttonPress = false;

                    return under;
                }
            }

            // The keys, parse_start_input's (UWMainMenu.StepByKeys, shared with the first game's menu).
            return _menu.StepByKeys(ref _lit, count, list, out back) ? _lit : -1;
        }

        /// <summary>do_journey: the saves found, their descriptions in order, the first lit.</summary>
        private void ShowSaveList()
        {
            _menu.MenuMode = UWMainMenu.Mode.SaveList;
            _menu.ShowSwitch(false);
            _buttonPress = false;
            _lit = 0;
            _drawnLit = -1;

            for (int at = 0; at < UWMainMenu.ButtonCount; at++)
                _menu.Buttons[at].gameObject.SetActive(false);

            string root = _menu.Scene.Installation.SavegameRoot;

            _slots.Clear();

            for (int slot = 1; slot <= UWSavegameSlots.SlotCount; slot++)
            {
                if (UWSavegameSlots.Exists(root, slot))
                {
                    _menu.SaveNames[_slots.Count] = UWSavegameSlots.GetName(root, slot);
                    _slots.Add(slot);
                }
            }

            for (int at = 0; at < _menu.SaveLabels.Length; at++)
                _menu.SaveLabels[at].gameObject.SetActive(at < _slots.Count);

            DrawSaveLabels();
        }

        /// <summary>draw_start_buttons with text: each description cut to 0x13E columns, centred on x 0xA0 at
        /// y 100 - i * 0x16, the lit one in colour 7, the others in 0xCD.</summary>
        private void DrawSaveLabels()
        {
            if (_drawnLit == _lit)
                return;

            _drawnLit = _lit;

            UWFont font = _menu.Data.GameData.Fonts.Get(UWFonts.FontType.Big);
            Color32 lit = UWColourVision.Apply(UWScreenUi.GetColour(_menu.Data.GameData.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListLitColour));
            Color32 plain = UWColourVision.Apply(UWScreenUi.GetColour(_menu.Data.GameData.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListColour));

            for (int at = 0; at < _slots.Count; at++)
            {
                string name = _menu.SaveNames[at] ?? string.Empty;

                while (name.Length > 0 && BigWidth(font, name) > UWClassicLayoutUw2.MainMenu.ListWidth)
                    name = name.Substring(0, name.Length - 1);

                int width = BigWidth(font, name);

                UWScreenUi.Place(_menu.SaveLabels[at], UWClassicLayoutUw2.MainMenu.ListCentre - (width / 2),
                    UWScreenUi.ScreenHeight - 1 - (UWClassicLayoutUw2.MainMenu.ListTop - (at * UWClassicLayoutUw2.MainMenu.ListStep)));
                UWScreenUi.SetText(_menu.SaveLabels[at], font, name, at == _lit ? lit : plain, width + 1, false);
            }
        }

        private static int BigWidth(UWFont font, string text)
        {
            return font != null && !string.IsNullOrEmpty(text) ? font.MeasureText(text, 0, UWFontRenderer.CharacterSpacing) : 0;
        }

        /// <summary>The save list: back, the light, the one chosen and its reenter.</summary>
        internal void UpdateSaveList()
        {
            if (_reenterTime >= 0f)
            {
                if (Time.unscaledTime - _reenterTime < ReenterSeconds)
                    return;

                string root = _menu.Scene.Installation.SavegameRoot;

                _reenterTime = -1f;
                _menu.CloseForSession();
                _menu.Scene.GameStart.LoadSave(UWSavegameSlots.GetSlotPath(root, _reenterSlot));

                return;
            }

            _menu.StepByPad(_menu.SaveLabels, _slots.Count);

            int chosen = ReadChoice(_slots.Count, SaveAt, true, out bool back);

            if (back)
            {
                _menu.ShowButtons();

                return;
            }

            DrawSaveLabels();

            if (chosen < 0)
                return;

            // do_journey: the screen alone again and the message, then the restore.
            _reenterSlot = _slots[chosen];

            foreach (RawImage label in _menu.SaveLabels)
                label.gameObject.SetActive(false);

            UWFont font = _menu.Data.GameData.Fonts.Get(UWFonts.FontType.Big);
            string reenter = _menu.Data.GameData.Texts.Block(1, UWClassicLayoutUw2.MainMenu.ReenterString + 1, string.Empty);
            int width = BigWidth(font, reenter);

            _reenter.gameObject.SetActive(true);
            UWScreenUi.Place(_reenter, ((UWScreenUi.ScreenWidth - width) / 2) + UWClassicLayoutUw2.MainMenu.ReenterShift,
                UWScreenUi.ScreenHeight - 1 - UWClassicLayoutUw2.MainMenu.ReenterY);
            UWScreenUi.SetText(_reenter, font, reenter,
                UWColourVision.Apply(UWScreenUi.GetColour(_menu.Data.GameData.Palettes, UWClassicLayoutUw2.MainMenu.Palette, UWClassicLayoutUw2.MainMenu.ListLitColour)),
                width + 1, false);

            _reenterTime = Time.unscaledTime;
        }
    }
}
