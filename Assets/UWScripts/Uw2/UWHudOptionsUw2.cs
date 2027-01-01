using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S OPTIONS PANEL on the classic screen (UW1's is UWHudOptions), from the bar's options icon or the
    /// Ctrl shortcuts, over the right panel while the game stands: save and restore through the file page with the
    /// descriptions in the scroll, music and sound, the detail level, quit. The pages, the lit button and what a button does
    /// are the model's (UWOptionsPanelUw2); this draws it - the group's picture, the sound page's title, the message row and
    /// the lit button, cut from OPTBTNS.GR and kept once made -, reads its presses and keys and carries out the choices.
    /// </summary>
    internal sealed class UWHudOptionsUw2
    {
        private UWInput Input => _screen.Scene.Input;

        internal UWHudOptionsUw2(UWGameScreenUw2 screen)
        {
            _screen = screen;
            SaveName = new UWSaveNameEntry(screen.Scene, Close);
        }

        private readonly UWGameScreenUw2 _screen;

        private UWSceneObjects Scene => _screen.Scene;

        private RectTransform _optionsGroup;

        private Image _optionsBase;

        private Image _optionsTitle;

        private Image _optionsMessage;

        private Image _optionsLit;

        /// <summary>OPTBTNS.GR's pictures by index, opaque, and the parts of them shown, by picture, row and width.</summary>
        private readonly Dictionary<int, Texture2D> _optionsPictures = new Dictionary<int, Texture2D>();

        private readonly Dictionary<int, Sprite> _optionsSprites = new Dictionary<int, Sprite>();

        /// <summary>The panel's images over the right panel, hidden until it opens: the group's picture, the
        /// sound page's title over button 1, the message row over button 0 and the lit button.</summary>
        internal void Build()
        {
            _optionsGroup = UWHudKitUw2.CreateGroup(_screen.ClassicScreen.Frame, "Options", UWClassicLayoutUw2.Options.Left, UWClassicLayoutUw2.Options.Top,
                UWClassicLayoutUw2.Options.Width, UWClassicLayoutUw2.Options.Height);
            _optionsBase = UWHudKitUw2.ImageIn(_optionsGroup, "Group", 0f, 0f, 1f, 1f, null);
            _optionsTitle = UWHudKitUw2.ImageIn(_optionsGroup, "SoundTitle", 0f, 0f, 1f, 1f, null);
            _optionsMessage = UWHudKitUw2.ImageIn(_optionsGroup, "Message", 0f, 0f, 1f, 1f, null);
            _optionsLit = UWHudKitUw2.ImageIn(_optionsGroup, "Lit", 0f, 0f, 1f, 1f, null);
            _optionsGroup.gameObject.SetActive(false);
        }

        /// <summary>Rows top to top + height - 1 of an OPTBTNS.GR picture, its first width columns.</summary>
        private Sprite OptionsSprite(int picture, int top, int width, int height)
        {
            int key = (picture << 20) | (top << 10) | width;

            if (_optionsSprites.TryGetValue(key, out Sprite sprite))
                return sprite;

            if (!_optionsPictures.TryGetValue(picture, out Texture2D optionsPicture))
            {
                optionsPicture = _screen.Pictures.Picture(UWTexture.TextureTypes.OPTBTNS, picture, false);
                _optionsPictures[picture] = optionsPicture;
            }

            sprite = optionsPicture != null && top + height <= optionsPicture.height && width <= optionsPicture.width
                ? UWHudKitUw2.PartSprite(optionsPicture, 0, top, width, height) : null;
            _optionsSprites[key] = sprite;

            return sprite;
        }

        /// <summary>Button b's first row in the group's picture and below the panel's top.</summary>
        private static int ButtonTop(int button)
        {
            return UWClassicLayoutUw2.Options.ButtonOffset + (button * UWClassicLayoutUw2.Options.ButtonStep);
        }

        /// <summary>The panel as the model has it: the group's unlit picture (install_buttongroup), on the sound
        /// page OPTBTNS.GR 14's title over button 1 (load_buttongroup_images), the message row over button 0
        /// (load_message) and the lit button from the group's lit picture (draw_button).</summary>
        private void Show()
        {
            int group = (int)_options.Group;
            int messagePicture = UWClassicLayoutUw2.Options.MessagePictures[group];
            int lit = _options.Highlight;

            UWHudKitUw2.Place(_optionsBase, OptionsSprite(UWClassicLayoutUw2.Options.FirstUnlitPicture + group, 0,
                UWClassicLayoutUw2.Options.Width, UWClassicLayoutUw2.Options.Height), 0f, 0f);
            UWHudKitUw2.Place(_optionsTitle, _options.Group == UWOptionsPanelUw2.GroupEnum.MusicSound && _options.SoundPage
                ? OptionsSprite(UWClassicLayoutUw2.Options.SoundTitlePicture, UWClassicLayoutUw2.Options.SoundTitleRow,
                    UWClassicLayoutUw2.Options.ButtonWidth, UWClassicLayoutUw2.Options.ButtonHeight) : null,
                0f, ButtonTop(UWClassicLayoutUw2.Options.SoundTitleButton));
            UWHudKitUw2.Place(_optionsMessage, _options.MessageRow != UWOptionsPanelUw2.None && messagePicture >= 0
                ? OptionsSprite(messagePicture, _options.MessageRow * UWClassicLayoutUw2.Options.MessageStep,
                    UWClassicLayoutUw2.Options.ButtonWidth, UWClassicLayoutUw2.Options.ButtonHeight) : null,
                0f, ButtonTop(0));
            UWHudKitUw2.Place(_optionsLit, lit != UWOptionsPanelUw2.None
                ? OptionsSprite(UWClassicLayoutUw2.Options.FirstLitPicture + group, ButtonTop(lit),
                    UWClassicLayoutUw2.Options.ButtonWidth, UWClassicLayoutUw2.Options.ButtonHeight) : null,
                0f, ButtonTop(lit));
        }

        /// <summary>The options panel's state (UWOptionsPanelUw2): its group, the lit button, the message.</summary>
        private readonly UWOptionsPanelUw2 _options = new UWOptionsPanelUw2();

        /// <summary>Whether the panel is up: the session's buttons and doors wait (UWWorldViewUw2).</summary>
        internal bool IsOpen { get; private set; }

        /// <summary>The save game's name typed on a slot of the file page.</summary>
        internal UWSaveNameEntry SaveName { get; }

        /// <summary>A press on the panel followed until its buttons come up (better_mouse_release): the button
        /// lit before it and the one under the pointer.</summary>
        private bool _press;

        private int _pressOld;

        private int _pressAt;

        /// <summary>The input hold's name while the panel is up (the clock's is UWClockHolds.OptionsHold).</summary>
        private const string InputHold = UWSessionController.InputHold;

        /// <summary>The options panel's modal hold, as the first game's panel holds "options" (UWHudOptions): the pointer stays
        /// free over it in the modern scheme too, so a switch from Classic to Modern on the setup bar's Game page does not let
        /// the mouse look take the pointer and leave the page unclosable.</summary>
        private const string ModalHold = "uw2 options panel";

        /// <summary>
        /// THE PANEL OPENS (busywaiting_new_options): the bar shows OPTBTNS.GR 2 without its lit icon, the
        /// game stands (UWClockHolds.OptionsHold, as the first game's panel) and the session's input waits (a hold
        /// on the controls that leaves our pointer captured). The caller opens a group in the model; the
        /// groups' pages show the game's settings now (the detail, music and sound).
        /// </summary>
        private void Begin()
        {
            _options.DetailLevel = (int)Scene.Graphics.CurrentLevel;
            _options.MusicOn = Scene.SoundOptions.MusicEnabled;
            _options.SoundOn = Scene.SoundOptions.SoundEnabled;
            _options.LastSlot = Scene.Saves.LastSlot;

            if (IsOpen)
                return;

            IsOpen = true;
            _press = false;
            _optionsGroup.gameObject.SetActive(true);

            _screen.Hud.Commands.ShowOptionsOpen();

            Scene.Holds.Hold(UWClockHolds.OptionsHold);

            if (Scene.Scheme != null)
            {
                Scene.Scheme.HoldInput(InputHold);
                Scene.Scheme.HoldUiModal(ModalHold);
            }
        }

        /// <summary>The panel closes: the bar plain again with the chosen command lit (new_IconSelect), the
        /// game and its input free.</summary>
        internal void Close()
        {
            SaveName.End();

            if (!IsOpen)
                return;

            IsOpen = false;
            _press = false;
            _optionsGroup.gameObject.SetActive(false);

            _screen.Hud.Commands.ShowOptionsClosed();

            Scene.Holds.Release(UWClockHolds.OptionsHold);

            if (Scene.Scheme != null)
            {
                Scene.Scheme.ReleaseInput(InputHold);
                Scene.Scheme.ReleaseUiModal(ModalHold);
            }
        }

        /// <summary>
        /// THE CTRL SHORTCUTS (do_option_shortcut): Ctrl+S and Ctrl+R open the file page for saving or
        /// restoring with the saves listed, Ctrl+M and Ctrl+F the music's or the sound's page, Ctrl+D the
        /// detail, Ctrl+Q the quit page. Partway through an action they say so (UWSessionController.RefusesMenu). The original
        /// knows Ctrl+O as well, for the game page, but binds no key to it (game/PLAYER.C:235-240).
        /// </summary>
        internal void ChooseByShortcut(UWAct option)
        {
            if (Scene.Controller.RefusesMenu())
                return;

            Begin();

            switch (option)
            {
                case UWAct.OptSave:
                case UWAct.OptRestore:
                    _options.OpenFile(option == UWAct.OptRestore);
                    ListSaves();
                    break;
                case UWAct.OptMusic:
                case UWAct.OptSound:
                    _options.OpenMusicSound(option == UWAct.OptSound);
                    break;
                default:
                    _options.Open(option == UWAct.OptDetail ? UWOptionsPanelUw2.GroupEnum.Detail : UWOptionsPanelUw2.GroupEnum.Quit);
                    break;
            }

            Show();
        }

        /// <summary>
        /// THE PANEL'S INPUT (busywaiting_new_options' loop): a press follows the pointer, lighting the button
        /// under it or the one lit before, and presses the button it comes up on; Up and Left light the
        /// previous button, Space, Right and Down the next, Enter presses the lit one, Escape closes and
        /// clears the scroll, Alt+X says yes on the quit page, the options' key (F6) returns from the game page. A setup window
        /// over the game (the effects window Very High opens) has the input meanwhile; the bar above the panel only the clicks on it.
        /// </summary>
        internal void Update()
        {
            if (Scene.Screens.MenuBarHasPanel || Scene.Screens.IsEffectsWindowOpen)
                return;

            if (SaveName.Update())
                return;

            if (Input.Pointer.HasMouse && !_press && !Input.Mouse.IsBlocked && Input.Mouse.AnyPressed)
            {
                _press = true;
                _pressOld = _options.Highlight;
            }

            if (_press)
            {
                FollowPress();

                return;
            }

            UnityEngine.InputSystem.Keyboard keys = Input.Keyboard;

            if (Scene.InputLayers.Takes(UWInputLayer.ClassicOptions))
            {
                Scene.Scroll.ResetMessages();
                Close();

                return;
            }

            // The setup bar's keyboard navigation takes the arrows, Space and Enter, as over the first game's panel.
            if (keys == null || Scene.Screens.IsMenuBarKeyNavOn)
                return;

            if (keys.upArrowKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame)
                _options.Move(-1);
            else if (keys.spaceKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame)
                _options.Move(1);
            else if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame)
                PressOption(_options.Highlight);
            else if (keys.altKey.isPressed && keys.xKey.wasPressedThisFrame && _options.Group == UWOptionsPanelUw2.GroupEnum.Quit)
                PressOption(2);
            else if (Input.Pressed(UWAct.KeyOptions) && _options.Group == UWOptionsPanelUw2.GroupEnum.Game)
                PressOption(6);
            else
                return;

            if (IsOpen)
                Show();
        }

        /// <summary>The held press (better_mouse_release): the button under the pointer lit while it is one,
        /// else the one lit before; when every button is up, the last button under it pressed.</summary>
        private void FollowPress()
        {
            int button = UWOptionsPanelUw2.None;

            if (_screen.ClassicScreen.TryGetOriginalPoint(Input.Pointer.Position, out float column, out float row))
            {
                int x = Mathf.FloorToInt(column) - UWClassicLayoutUw2.Options.AreaLeft;
                int y = (int)UWUiFit.FrameHeight - 1 - Mathf.FloorToInt(row) - UWClassicLayoutUw2.Options.AreaBottomY;

                button = UWOptionsPanelUw2.ButtonAt(x, y);
            }

            if (button != UWOptionsPanelUw2.None && _options.IsButton(button))
                _options.Light(button);
            else if (_pressOld != UWOptionsPanelUw2.None)
                _options.Light(_pressOld);

            _pressAt = button;

            bool held = Input.Pointer.HasMouse && (Input.Mouse.IsDown(false) || Input.Mouse.IsDown(true) || Input.Pointer.MiddleHeld);

            if (!held)
            {
                _press = false;

                if (_pressAt != UWOptionsPanelUw2.None)
                    PressOption(_pressAt);
            }

            if (IsOpen)
                Show();
        }

        /// <summary>
        /// A BUTTON PRESSED (deal_with_button) and what it asks of the game: the saves listed in the scroll
        /// (ShowSaveRest), a save's description typed (SaveGame), a save restored, music or sound on or off
        /// (UWSoundOptions), the detail level (UWGraphicsDetail.Choose, the effects window for Very High as
        /// the first game's panel opens it), the session left for the main menu (quit, yes: the port leaves to
        /// the menu as the first game's Quit does, not to DOS).
        /// </summary>
        private void PressOption(int button)
        {
            UWOptionsPanelUw2.Outcome outcome = _options.Press(button);

            switch (outcome.Action)
            {
                case UWOptionsPanelUw2.ActionEnum.Close:
                    Scene.Scroll.ResetMessages();
                    Close();
                    break;
                case UWOptionsPanelUw2.ActionEnum.ListSaves:
                    ListSaves();
                    break;
                case UWOptionsPanelUw2.ActionEnum.Save:
                    Scene.Saves.ChooseSlot(outcome.Value);
                    BeginSaveName(outcome.Value);
                    break;
                case UWOptionsPanelUw2.ActionEnum.Restore:
                    // An empty slot says so and the panel closes; a save starts the session again from it.
                    Close();
                    Scene.Saves.Restore(outcome.Value);
                    break;
                case UWOptionsPanelUw2.ActionEnum.SetMusic:
                    Scene.SoundOptions.MusicEnabled = outcome.Value != 0;
                    break;
                case UWOptionsPanelUw2.ActionEnum.SetSound:
                    Scene.SoundOptions.SoundEnabled = outcome.Value != 0;
                    break;
                case UWOptionsPanelUw2.ActionEnum.SetDetail:
                    Scene.Graphics.Choose((UWGraphicsDetail.LevelEnum)outcome.Value, null, Scene.Screens.OpenEffectsWindow);
                    break;
                case UWOptionsPanelUw2.ActionEnum.Quit:
                    Close();
                    Scene.Saves.QuitToMainMenu();
                    break;
            }
        }

        private static readonly string[] s_slotTexts = { "hud.uw2.save_slot_1", "hud.uw2.save_slot_2", "hud.uw2.save_slot_3", "hud.uw2.save_slot_4" };

        /// <summary>The saves' descriptions in the scroll (ShowSaveRest): the heading, then "I- " to "IV- " with
        /// each slot's DESC or "&lt;not used yet&gt;".</summary>
        private void ListSaves()
        {
            Scene.Scroll.ResetMessages();
            Scene.Scroll.AddMessage(Scene.Session.Texts.Block(1, UWClassicLayoutUw2.Options.DescriptionsString + 1, string.Empty));

            for (int slot = 1; slot <= s_slotTexts.Length; slot++)
                Scene.Scroll.AddMessage(UWText.F(s_slotTexts[slot - 1], Scene.Saves.SlotName(slot)));
        }

        /// <summary>The options icon: the panel on its game page.</summary>
        internal void Open()
        {
            Begin();
            _options.Open(UWOptionsPanelUw2.GroupEnum.Game);
            Show();
        }

        /// <summary>A slot's name typed (SaveGame): the text cursor starts lit.</summary>
        internal void BeginSaveName(int slot)
        {
            _screen.Hud.MessageLog.StartCursor();
            SaveName.Begin(slot);
        }
    }
}
