using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UWDataImport.UWData;
using UWDataImport;
using System.Collections.Generic;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// The HUD section "the options panel with save, restore, music, sound, detail and quit".
    /// The owner hands in the game data, the frame, the character and the inventory through _ui.
    ///
    /// THE STATE MACHINE IS UWOptionsMenuModel'S (engine-free): the screens,
    /// their pictures, the key highlight and what a choice does. This class draws the pictures,
    /// reads the mouse and the keys, has the save game's name typed (UWSaveNameEntry), holds time and input while the
    /// panel is up, writes the messages and carries out the choices (the save, load and quit flows
    /// of UWSessionSaves, shared with the modern game menu, UWSoundOptions, UWGraphicsDetail).
    /// </summary>
    public sealed class UWHudOptions
    {
        private UWInput Input => _ui.Scene.Input;

        private readonly UWGameUI _ui;

        internal UWHudOptions(UWGameUI ui)
        {
            _ui = ui;
            SaveName = new UWSaveNameEntry(ui.Scene, CloseOptionsMenu);
        }

        /// <summary>The save game's name typed on a slot of the save screen.</summary>
        internal UWSaveNameEntry SaveName { get; }

        // ------------------------------------------------- Options panel and loading save games

        /// <summary>
        /// The options panel that opens in the left button bar in the original.
        ///
        /// ALL DIMENSIONS COME FROM THE REFERENCE SCENE (Underworld.tscn, stored there at four times
        /// the size and divided by four here) and match the picture sizes
        /// in OPTBTNS.GR: the background is 35 by 108 and sits at 4/10, the seven buttons
        /// are each 31 by 14 and stand from 5/12 on at a spacing of fifteen.
        ///
        /// THE BUTTON THAT OPENS IT comes from LFTI.GR - picture 0 is the idle one, picture 1 the
        /// pressed one. It is 28 by 17 in size and sits at 8/10. The remaining five buttons
        /// of that bar (talk, pick up, look, fight, use) do not exist in our version -
        /// the verbs run via the mouse buttons. Only this one is needed.
        /// </summary>
        private const float OptionsButtonLeft = UWClassicLayout.Options.ButtonLeft;

        private const float OptionsButtonTop = UWClassicLayout.Options.ButtonTop;

        private const float OptionsPanelLeft = UWClassicLayout.Options.PanelLeft;

        private const float OptionsPanelTop = UWClassicLayout.Options.PanelTop;

        private const float OptionsEntryLeft = UWClassicLayout.Options.EntryLeft;

        private const float OptionsEntryTop = UWClassicLayout.Options.EntryTop;

        private const float OptionsEntryPitch = UWClassicLayout.Options.EntryPitch;

        private const int OptionsEntryCount = UWClassicLayout.Options.EntryCount;

        /// <summary>No picture at this slot (UWOptionsMenuModel.NoPicture).</summary>
        private const int OptNone = UWOptionsMenuModel.NoPicture;

        /// <summary>The screens, their pictures, the key highlight, what a choice does.</summary>
        private readonly UWOptionsMenuModel _model = new UWOptionsMenuModel();

        /// <summary>
        /// The save screen: heading, the four slots, cancel - the same layout as
        /// for loading, only with "Save Game" as heading (UWOptionsMenuModel.ShowSave).
        /// </summary>
        private void ShowSaveMenu()
        {
            _model.ShowSave();
            ApplyPage();
            ListSaveGames();
        }

        // ------------------------------------------------- The pictures

        private Image _optionsButtonImage;

        private Image _optionsPanelImage;

        private Image[] _optionsEntryImages;

        internal void Build()
        {
            _optionsButtonImage = UWUiKit.CreateFrameImage(_ui._gameFrame, "OptionsButton",
                OptionsButtonLeft, -OptionsButtonTop, 1f, 1f, Color.white);

            SetUiSprite(_optionsButtonImage, UWTexture.TextureTypes.LFTI, 0);

            _optionsPanelImage = UWUiKit.CreateFrameImage(_ui._gameFrame, "OptionsPanel",
                OptionsPanelLeft, -OptionsPanelTop, 1f, 1f, Color.white);

            _optionsPanelImage.enabled = false;

            _optionsEntryImages = new Image[OptionsEntryCount];

            for (int at = 0; at < OptionsEntryCount; at++)
            {
                _optionsEntryImages[at] = UWUiKit.CreateFrameImage(_ui._gameFrame, "OptionsEntry" + at,
                    OptionsEntryLeft, -(OptionsEntryTop + (at * OptionsEntryPitch)), 1f, 1f, Color.white);

                _optionsEntryImages[at].enabled = false;
            }
        }

        /// <summary>Which picture an interface Image currently shows. The options
        /// button and the menu entries are set every frame - without this cache every
        /// frame would create a new texture plus sprite.</summary>
        private readonly System.Collections.Generic.Dictionary<Image, long> _uiSpriteShown =
            new System.Collections.Generic.Dictionary<Image, long>();

        /// <summary>Sets a picture from one of the interface graphics files and adjusts the
        /// size to the picture - the same chain as for the container arrows.</summary>
        internal void SetUiSprite(Image image, UWTexture.TextureTypes type, int index)
        {
            if (image == null || _ui._uwData == null || _ui._uwData.GameData.Textures == null)
                return;

            // The language is part of the key: its words are written into the pictures (UWPictureWords), so a
            // switch of language hands out other pictures.
            long key = ((long)type << 40) | ((long)(UWText.LanguageVersion & 0xFF) << 32) | (uint)index;
            long shown;

            if (image.sprite != null && _uiSpriteShown.TryGetValue(image, out shown) && shown == key)
                return;

            // Shared (UWGrTextures): nothing to release.
            Sprite sprite = UWGrTextures.IconSprite(_ui._uwData.GameData.Textures, type, index, _ui.TextureFilterMode);

            if (sprite == null)
                return;

            _uiSpriteShown[image] = key;

            image.sprite = sprite;
            image.color = Color.white;
            UWIconPalette.Apply(image);
            ((RectTransform)image.transform).sizeDelta = new Vector2(sprite.texture.width, sprite.texture.height);
        }

        /// <summary>Draws the model's screen: the background and the seven slots, each at its grid
        /// place or the model's nudge; an empty slot (NoPicture) stays dark.</summary>
        private void ApplyPage()
        {
            if (_optionsPanelImage == null)
                return;

            int background = _model.Background;

            if (background == OptNone)
            {
                _optionsPanelImage.enabled = false;
                _ui.Commands.SetVisible(true);
            }
            else
            {
                SetUiSprite(_optionsPanelImage, UWTexture.TextureTypes.OPTBTNS, background);
                _optionsPanelImage.enabled = true;

                // The panel covers the whole icon column in the original (35 by 108 at 4/10), so the
                // command icons, which are built after the panel, are hidden.
                _ui.Commands.SetVisible(false);
            }

            for (int at = 0; at < OptionsEntryCount; at++)
            {
                (int DeltaX, int DeltaY) offset = _model.EntryOffset(at);

                PlaceOptionsEntry(at, offset.DeltaX, offset.DeltaY);

                int art = _model.EntryAt(at);

                if (art == OptNone)
                {
                    _optionsEntryImages[at].enabled = false;

                    continue;
                }

                // The picture with its highlight: a chosen save slot is drawn anew here, and while its name is
                // typed nothing else draws it.
                SetUiSprite(_optionsEntryImages[at], UWTexture.TextureTypes.OPTBTNS, _model.PictureOf(at));
                _optionsEntryImages[at].enabled = true;
            }
        }

        /// <summary>Moves a slot away from its grid position; every other screen uses the grid,
        /// so the slot goes back there as soon as another screen fills the entries.</summary>
        private void PlaceOptionsEntry(int entry, float deltaX, float deltaY)
        {
            ((RectTransform)_optionsEntryImages[entry].transform).anchoredPosition = new Vector2(
                OptionsEntryLeft + deltaX, -(OptionsEntryTop + (entry * OptionsEntryPitch) + deltaY));
        }

        /// <summary>The music and sound switches and the detail level the model draws its screens
        /// from.</summary>
        private UWOptionsMenuModel.Settings CurrentSettings()
        {
            return new UWOptionsMenuModel.Settings(_ui.Scene.SoundOptions.MusicEnabled, _ui.Scene.SoundOptions.SoundEnabled, (int)_ui.Scene.Graphics.CurrentLevel);
        }

        /// <summary>The restore screen (UWOptionsMenuModel.ShowRestore), with the games listed.</summary>
        private void ShowRestoreMenu()
        {
            _model.ShowRestore();
            ApplyPage();
            ListSaveGames();
        }

        /// <summary>Writes the four names into the scroll, with Roman numerals in front -
        /// that is also how the reference lists them.</summary>
        private void ListSaveGames()
        {
            string[] numerals = { "I", "II", "III", "IV" };

            _ui.Scene.Scroll.ResetMessages();

            // The heading is in no string block; the original writes it in green
            // (colour code 6, see GetLogColourTable) and indented by five places, and the
            // names below stay green.
            _ui.Scene.Scroll.AddMessage(SaveListHeading);

            for (int at = 1; at <= UWSavegameSlots.SlotCount; at++)
                _ui.Scene.Scroll.AddMessage(numerals[at - 1] + "- "
                    + _ui.Scene.Saves.SlotName(at));
        }

        /// <summary>The heading over the save names, with the scroll's colour code (msg.save.list_heading).</summary>
        private static string SaveListHeading => UWText.T("msg.save.list_heading");

        private void CloseOptionsMenu()
        {
            _model.Close();

            // The effects window of Very High is the setup bar's: it closes (and saves)
            // with the bar when the options go.
            ApplyPage();

            if (_ui._controlSchemeRef != null)
                _ui._controlSchemeRef.ReleaseUiModal("options");

            HoldTimeForOptions(false);
            SetUiSprite(_optionsButtonImage, UWTexture.TextureTypes.LFTI, 0);
        }

        /// <summary>
        /// As soon as the options panel opens, everything stops in the original - the same time
        /// lock as when paging on (UWMessageLog), a named hold on UWClockHolds so
        /// that a different pause is not overwritten. The text cursor
        /// blinks by unscaled time, the music keeps running in the audio thread.
        /// </summary>
        private void HoldTimeForOptions(bool hold)
        {
            if (hold == _optionsHoldTime)
                return;

            _optionsHoldTime = hold;

            if (hold)
                _ui.Scene.Holds.Hold(UWClockHolds.OptionsHold);
            else
                _ui.Scene.Holds.Release(UWClockHolds.OptionsHold);
        }

        private bool _optionsHoldTime;

        /// <summary>Whether the options panel is up.</summary>
        internal bool IsOpen => _model.IsOpen;

        /// <summary>F1, the original's first function key (the command column's sixth step, see
        /// UWControls.KeyOptions): opens the panel as the button does, and is silent partway through an action as the button
        /// is.</summary>
        internal void OpenByKey()
        {
            if (IsOpen || _optionsButtonImage == null || _ui._gameFrame == null || _ui.Scene.Controller.IsPartway)
                return;

            OpenOptions();
        }

        /// <summary>
        /// THE ORIGINAL'S CTRL SHORTCUTS: the key table sends Ctrl+S, R, M, F, D
        /// and Q to ovr130_7E8, which sets the top menu and has ovr130_6F2 choose its entry through
        /// ovr130_689 - s 6, r 5, m 4, f 3, d 2, q 0 from the bottom. They open the options and
        /// choose that entry as a click would, and the panel stays open on that entry's screen -
        /// the options loop ovr130_0 runs on. The flag 0x1A34 stays set meanwhile, so the music
        /// and sound screens then close the whole panel after their choice
        /// (UWOptionsMenuModel.OpenedByShortcut). The entry is one of UWOptionsMenuModel.Top*.
        /// </summary>
        internal void ChooseByShortcut(int topEntry)
        {
            if (IsOpen || _optionsButtonImage == null || _ui._gameFrame == null)
                return;

            if (_ui.Scene.Controller.RefusesMenu())
                return;

            OpenOptions();
            _model.MarkOpenedByShortcut();
            Choose(topEntry);
        }

        /// <summary>The scheme changes while the panel is up (UWControlScheme.Apply): the panel
        /// closes, and its holds on time and input go with it; the modern menu takes its place.</summary>
        internal void CloseForSchemeChange()
        {
            if (IsOpen)
                CloseOptionsMenu();
        }

        /// <summary>The scheme changes to the classic one while the modern menu is up: the panel
        /// opens in its place, so the player still stands in a menu and can close it.</summary>
        internal void OpenForSchemeChange()
        {
            if (!IsOpen && _optionsButtonImage != null && _ui._gameFrame != null)
                OpenOptions();
        }

        private void OpenOptions()
        {
            if (_ui._controlSchemeRef != null)
                _ui._controlSchemeRef.HoldUiModal("options");

            HoldTimeForOptions(true);
            _model.Open();
            ApplyPage();
        }

        /// <summary>
        /// Mouse in the options panel. Returns true as long as the panel is open - then nobody
        /// else may listen to the mouse.
        /// </summary>
        internal bool Update()
        {
            // While a save game name is being typed, the keyboard belongs to the input
            // and the mouse rests.
            if (SaveName.Update())
                return true;

            if (_optionsButtonImage == null || _ui._gameFrame == null)
                return false;

            // The setup bar's menus and dialogs over the open panel (the bar
            // shows itself in the options too): their clicks are theirs - the effects window of Very High
            // too, a window of the bar.
            if (_ui.Scene.Screens.MenuBarHasPanel)
                return _model.IsOpen;

            if (!Input.Pointer.HasMouse)
                return _model.IsOpen;

            Vector2 position = Input.Pointer.Position;

            // Either button, on the icon (deal_with_icons) and in the panel.
            bool clicked = Input.Mouse.LeftPressed || Input.Mouse.RightPressed;

            if (!_model.IsOpen)
            {
                // THE SIXTH STEP OF THE COMMAND COLUMN: the original has no area of its
                // own for the button - the column's handler opens the options at (y + 2) / 18 = 5,
                // rows 11 to 28 (UWClickRules.CommandIconAt).
                bool onButton = _ui.ClassicScreen.IsPointerInOriginalArea(position, UWClickRules.CommandIcons, out int _, out int columnY)
                    && UWClickRules.CommandIconAt(columnY) == UWCommandMode.Options;

                // NO HOVER in the original: the button shows its idle picture until
                // the panel opens over it.
                SetUiSprite(_optionsButtonImage, UWTexture.TextureTypes.LFTI, 0);

                if (!onButton || !clicked)
                    return false;

                // THE CLICK IS SILENT partway through an action: deal_with_icons returns
                // at once for any GameInputMode (uw1 INTERACT.C:773); "You cannot select options partway through an
                // action." is do_option_shortcut's (OPTIONS.C:466-476), the shortcuts' - ChooseByShortcut keeps it.
                if (_ui.Scene.Controller.IsPartway)
                    return true;

                OpenOptions();

                return true;
            }

            int hovered = -1;

            for (int at = 0; at < OptionsEntryCount; at++)
            {
                if (_model.EntryAt(at) == OptNone || !_optionsEntryImages[at].enabled)
                    continue;

                if (IsInRect(position, (RectTransform)_optionsEntryImages[at].transform))
                    hovered = at;
            }

            // THE KEYS, as in the original (options loop ovr130_0 and ovr130_6F2): Up and Down move the
            // highlight one entry - Space moves it down too -, Enter chooses it, Escape closes the
            // panel (ovr130_1BE). The highlight stops at the ends and does not step onto an entry
            // that cannot be chosen. NO MOUSE HOVER in the original: only
            // this highlight is ever lit - the pointer over an entry lights nothing, a click just
            // chooses the entry under it. The stepping is UWOptionsMenuModel's.
            _model.ResetKeyEntryIfPageChanged();

            bool chooseByKey = false;
            UnityEngine.InputSystem.Keyboard keyboard = Input.Keyboard;

            if (keyboard != null)
            {
                if (_ui.Scene.InputLayers.Takes(UWInputLayer.ClassicOptions))
                {
                    CloseOptionsMenu();

                    return true;
                }

            }

            // The help that has the keyboard (its notes typed, its manual read) and the setup bar's
            // keyboard navigation lie over the panel and take the arrows, Space and Enter - and Escape in
            // the input layers (one key, one taker).
            if (keyboard != null && !_ui.Scene.HelpBlocksGameKeys && !_ui.Scene.Screens.IsMenuBarKeyNavOn)
            {
                int step = keyboard.upArrowKey.wasPressedThisFrame ? -1
                    : keyboard.downArrowKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame ? 1
                    : 0;

                if (step != 0)
                    _model.StepKey(step);

                chooseByKey = (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                    && _model.KeyEntry >= 0;
            }

            // A CLICK MOVES THE HIGHLIGHT onto the entry it chooses, so the chosen save game stays lit
            // while its name is typed or it loads.
            bool chooseByClick = !chooseByKey && clicked && hovered >= 0 && _model.IsEntryClickable(hovered);

            if (chooseByClick)
                _model.HighlightByClick(hovered);

            // Only one is ever highlighted, and the heading never - it has no
            // second picture at all (UWOptionsMenuModel.PictureOf).
            for (int at = 0; at < OptionsEntryCount; at++)
            {
                if (_model.EntryAt(at) == OptNone)
                    continue;

                SetUiSprite(_optionsEntryImages[at], UWTexture.TextureTypes.OPTBTNS, _model.PictureOf(at));
            }

            if (chooseByKey && _model.IsEntryClickable(_model.KeyEntry))
                Choose(_model.KeyEntry);
            else if (chooseByClick)
                Choose(hovered);

            return true;
        }

        /// <summary>A click or Enter on an entry: the model changes the page and says what to carry
        /// out (UWOptionsMenuModel.Choose); the screen is drawn anew.</summary>
        private void Choose(int entry)
        {
            UWOptionsMenuModel.Outcome outcome = _model.Choose(entry, CurrentSettings());

            switch (outcome.Action)
            {
                case UWOptionsMenuModel.ActionEnum.AskSave:
                    // The Void and "partway" refuse here, not at the opener (check_save).
                    if (!_ui.Scene.Controller.RefusesToSave())
                        ShowSaveMenu();

                    return;

                case UWOptionsMenuModel.ActionEnum.ListSaves:
                    ApplyPage();
                    ListSaveGames();
                    return;

                case UWOptionsMenuModel.ActionEnum.BeginSaveName:
                    ApplyPage();
                    SaveName.Begin(outcome.Value);
                    return;

                case UWOptionsMenuModel.ActionEnum.Restore:
                    ApplyPage();
                    Restore(outcome.Value);
                    return;

                case UWOptionsMenuModel.ActionEnum.SetMusic:
                    _ui.Scene.SoundOptions.MusicEnabled = outcome.Value != 0;
                    break;

                case UWOptionsMenuModel.ActionEnum.SetSound:
                    _ui.Scene.SoundOptions.SoundEnabled = outcome.Value != 0;
                    break;

                case UWOptionsMenuModel.ActionEnum.SetDetail:
                case UWOptionsMenuModel.ActionEnum.SetDetailAndOpenEffects:
                    // The one path with the bar's Graphics menu (UWGraphicsDetail.Choose): the level, this
                    // detail screen drawn anew, and for VERY HIGH (only that
                    // entry gives SetDetailAndOpenEffects) the effects window - the setup bar's, the bar
                    // with it.
                    _ui.Scene.Graphics.Choose((UWGraphicsDetail.LevelEnum)outcome.Value, ShowDetailAnew, _ui.Scene.Screens.OpenEffectsWindow);
                    return;

                case UWOptionsMenuModel.ActionEnum.QuitToMainMenu:
                    QuitToMainMenu();
                    return;
            }

            if (outcome.ClosesPanel)
            {
                CloseOptionsMenu();
                return;
            }

            ApplyPage();
        }

        /// <summary>The detail screen drawn anew with the level now set (UWGraphicsDetail.Choose).</summary>
        private void ShowDetailAnew()
        {
            _model.ShowDetail((int)_ui.Scene.Graphics.CurrentLevel);
            ApplyPage();
        }

        /// <summary>A slot of the restore screen: the game loads, or nothing is there - message, and
        /// stay on the load screen, just as in the original.</summary>
        private void Restore(int slot)
        {
            _ui.Scene.Saves.Restore(slot);
        }

        /// <summary>
        /// "Quit Game" asks first, as in the original, and then goes BACK TO THE MAIN MENU instead of
        /// ending the program (UWSessionSaves.QuitToMainMenu). The panel is the same
        /// in both control schemes.
        /// </summary>
        private void QuitToMainMenu()
        {
            CloseOptionsMenu();
            _ui.Scene.Saves.QuitToMainMenu();
        }

        /// <summary>Is the mouse pointer over this area? The same test as for the
        /// rune shelf.</summary>
        internal static bool IsInRect(Vector2 screenPos, RectTransform rect)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, null);
        }
    }
}
