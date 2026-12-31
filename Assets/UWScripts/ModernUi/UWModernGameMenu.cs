using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S GAME MENU (Escape, F1, the Ctrl shortcuts - routed by
    /// UWGameUI) does what the original's options do, through the same work:
    /// the save, load and quit flows of UWSessionSaves (one flow for both
    /// menus), UWSoundOptions, UWGraphicsDetail. It refuses where they refuse
    /// (UWHudOptions.RefusesToOpen) and stops time as they do.
    ///
    /// A plain class the
    /// HUD owns and drives - the pad's stepping first in the HUD's Update (StepByPad), the pages in the
    /// HUD's LateUpdate - so it keeps its place among the HUD's parts and its holds' timing. It reads the scene's UI,
    /// interaction and control scheme through the HUD, which finds them in its Start.
    ///
    /// ON THE KIT: the pages are drawn by UWKitRows in the HUD's
    /// LateUpdate (see "The menu on the kit" below), on a canvas of their own under the setup bar's
    /// (UWUiSorting).
    /// </summary>
    public class UWModernGameMenu
    {
        public enum PageEnum
        {
            Closed,
            Main,
            Save,
            SaveName,
            Load,
            Detail,

            /// <summary>The layout editor (UWModernLayoutEditor) - no page of this menu is drawn.</summary>
            Layout
        }

        public PageEnum Page => _page;

        /// <summary>Whether a save game name is being typed - the game's keys stay silent then
        /// (UWInputLayers.HoldsLetters).</summary>
        public bool IsTypingName => _page == PageEnum.SaveName;

        public bool IsOpen => _page != PageEnum.Closed;

        /// <summary>A page of the menu is drawn (not the layout editor) - the menu bar of the setup
        /// shows itself over it then (UWSetupMenu).</summary>
        public bool ShowsMenuPage => _page != PageEnum.Closed && _page != PageEnum.Layout;

        private const string MenuModalHold = "modern menu";

        private const string MenuClockHold = "modern menu";

        /// <summary>The HUD that owns the menu; the scene's parts below are its (found in its Start).</summary>
        private readonly UWModernHud _hud;

        private UWModernUi Modern => _hud.Scene.Modern;

        private UWInput Input => _hud.Scene.Input;

        /// <summary>The scheme the menu holds the world on: the HUD's, else the shared one (the one scheme there is).</summary>
        private UWControlScheme Scheme => _hud.Scheme != null ? _hud.Scheme : _hud.Scene.Scheme;

        private PageEnum _page = PageEnum.Closed;

        private int _saveSlot;

        private string _saveName = string.Empty;

        private bool _focusName;

        /// <summary>The slots' names as the save or load page read them when it opened, null while neither is open.</summary>
        private string[] _slotNames;

        public UWModernGameMenu(UWModernHud hud)
        {
            _hud = hud;
        }

        /// <summary>Escape and F1: open the menu, or close it - from a sub page back to the main one.</summary>
        public void ToggleMenu()
        {
            // From the layout editor only through its save question (UWModernLayoutEditor.RequestLeave).
            if (_page == PageEnum.Layout && Modern.LayoutEditor != null)
            {
                Modern.LayoutEditor.RequestLeave(() => _page = PageEnum.Main);
                return;
            }

            if (_page == PageEnum.Closed)
                OpenMenu(PageEnum.Main);
            else if (_page == PageEnum.Main)
                CloseMenu();
            else
                _page = PageEnum.Main;
        }

        /// <summary>Opens the menu on a page - refused as the original's options refuse (partway
        /// through an action, between worlds).</summary>
        public void OpenMenu(PageEnum page)
        {
            if (page == PageEnum.Closed)
            {
                CloseMenu();
                return;
            }

            if (Modern.Session == null)
                return;

            if (_page == PageEnum.Closed)
            {
                if (_hud.Scene.Controller.RefusesMenu())
                    return;

                if (Scheme != null)
                    Scheme.HoldUiModal(MenuModalHold);

                _hud.Scene.Holds.Hold(MenuClockHold);
            }

            _page = page;
        }

        public void CloseMenu()
        {
            if (_kit != null)
                _kit.KeyNav.Reset();

            _page = PageEnum.Closed;
            ReleaseHolds();
        }

        /// <summary>The kit's name field lets go with the HUD (its OnDestroy).</summary>
        public void Dispose()
        {
            if (_kit != null)
                _kit.Dispose();
        }

        public void ReleaseHolds()
        {
            if (Scheme != null)
                Scheme.ReleaseUiModal(MenuModalHold);

            _hud.Scene.Holds.Release(MenuClockHold);
        }

        /// <summary>The name trimmed - the modern menu's rule (the classic panel saves it as typed);
        /// the menu closes between the write and the report.</summary>
        private void Save()
        {
            string error = _hud.Scene.Saves.Write(_saveSlot, _saveName.Trim());

            CloseMenu();
            _hud.Scene.Saves.Report(error);
        }

        /// <summary>An empty slot says so and leaves the menu up; a full one closes the menu and
        /// loads.</summary>
        private void Load(int slot)
        {
            if (!_hud.Scene.Saves.Has(slot))
            {
                _hud.Scene.Saves.ReportNoSave();

                return;
            }

            CloseMenu();
            _hud.Scene.Saves.Restore(slot);
        }

        private void QuitToMainMenu()
        {
            CloseMenu();
            _hud.Scene.Saves.QuitToMainMenu();
        }

        // ------------------------------------------------- The gamepad in the menu

        /// <summary>The gamepad steps through the buttons (UWPadEntryStepper), as in the context menu.</summary>
        private readonly UWPadEntryStepper _menuStepper = new UWPadEntryStepper();

        /// <summary>The page the arrow keys' entries were counted on (the kit's UWKitKeyNav).</summary>
        private PageEnum _keyNavPage = PageEnum.Closed;

        /// <summary>The buttons' screen rectangles of the last drawn frame, and those being drawn.</summary>
        private readonly List<Rect> _entryRects = new List<Rect>();

        private readonly List<Rect> _entryRectsDrawing = new List<Rect>();

        /// <summary>The menu's area and scale while it draws, for the buttons' screen places.</summary>
        private Vector2 _areaAt;

        private float _menuScale = 1f;

        private PageEnum _steppedPage = PageEnum.Closed;

        /// <summary>Once a frame while the menu is up: a new page (or the menu opened) snaps the pointer
        /// onto its first button when the pad was used last.</summary>
        public void StepByPad()
        {
            if (!IsOpen || _page == PageEnum.Layout || _hud.Scene.Screens.MenuBarHasPanel)
            {
                _steppedPage = PageEnum.Closed;
                return;
            }

            if (_steppedPage != _page)
            {
                _steppedPage = _page;
                _menuStepper.Opened(Input);
                return;
            }

            _menuStepper.Update(Input, _entryRects);
        }

        /// <summary>The detail levels' names (text ids), by LevelEnum. VeryHigh reads Custom, as in the Graphics window.</summary>
        private static readonly string[] s_detailIds = { "menu.detail.low", "menu.detail.medium", "menu.detail.high", "menu.detail.custom" };

        // ================================================= The menu on the kit
        //
        // THE MENU ON THE KIT: every page drawn by UWKitRows in the game menu's
        // look (UWRowLookEnum.GameMenu, the modern font) on a canvas of its own (UWUiSorting.ModernGameMenu)
        // in the HUD's LateUpdate - the panel, its area and the pages laid out with these measures: a title 40 high,
        // a button 6 below the last and 38 high over the area's width, the
        // presets 4 below and 30 high set in by 28, Quit at the area's foot, the save name's line as tall as
        // its wrapped text and the field 36 high. The buttons are the arrow keys' entries
        // (UWKitKeyNav), their screen rectangles the pad's steps (UWPadEntryStepper); the save name types
        // into the kit's field (UWTextEntry, UWTypedKeys: on Linux too), 30 characters, Enter saves and
        // Escape goes back wherever the keyboard is.

        /// <summary>The menu's drawer on the kit, made on its first frame.</summary>
        private UWKitRows _kit;

        /// <summary>The save name's field on the kit.</summary>
        private const string NameField = "UWModernSaveName";

        /// <summary>The menu's area: the panel (380 by 560, 90 from the top) less 24 left and right and 18
        /// above and below; the least it is wide, see FitArea.</summary>
        private const float AreaWidth = 380f - PanelSides;

        private const float PanelSides = 48f;

        /// <summary>Left and right of a text inside the menu's buttons.</summary>
        private const float ButtonPadding = 12f;

        /// <summary>A preset button's indent (KitPreset).</summary>
        private const float PresetIndent = 28f;

        /// <summary>The area as wide as its longest text needs this frame.</summary>
        private float _areaWidth = AreaWidth;

        private static readonly string[] s_titleIds = { "menu.title", "menu.save_game", "menu.restore_game", "menu.detail.title" };

        private static readonly string[] s_buttonIds =
        {
            "menu.resume", "menu.save_game", "menu.restore_game", "menu.combat_log", "menu.edit_layout", "menu.quit", "menu.back", "menu.save", "menu.cancel"
        };

        private static readonly string[] s_presetIds =
        {
            "menu.preset.classic_modular", "menu.preset.modern", "menu.preset.customize"
        };

        /// <summary>The Classic row's two buttons (KitClassic), as wide as the wider of their texts.</summary>
        private static readonly string[] s_classicWidthIds = { "menu.preset.wide", "menu.preset.4by3" };

        /// <summary>Between the Classic row's text and its buttons, and between the buttons.</summary>
        private const float ClassicGap = 6f;

        private float Widest(string[] ids, in UWKitRows.HelpLook look, float room)
        {
            float widest = 0f;

            foreach (string id in ids)
                widest = Mathf.Max(widest, _kit.HelpTextWidth(UWText.T(id), look) + room);

            return widest;
        }

        /// <summary>
        /// THE MENU GROWS WITH ITS TEXT (a translation can run out of
        /// the box): its area as wide as the longest title or button needs, at the least AreaWidth, at the
        /// most the screen's width. The texts are the language's and never wrap, so the panel only widens; the
        /// save names keep what is left of it.
        /// </summary>
        private void FitArea()
        {
            UWKitRows.HelpLook title = KitLook(UWGuiTheme.GameMenuTitleSize, UWGuiTheme.Accent, TextAnchor.MiddleCenter, true);
            UWKitRows.HelpLook button = KitLook(UWGuiTheme.GameMenuButtonSize, UWGuiTheme.Text, TextAnchor.MiddleCenter);
            float room = 2f * ButtonPadding;
            float needed = Mathf.Max(Widest(s_titleIds, title, 0f), Widest(s_buttonIds, button, room));

            needed = Mathf.Max(needed, Widest(s_presetIds, button, room + PresetIndent));
            needed = Mathf.Max(needed, PresetIndent + _kit.HelpTextWidth(UWText.T("menu.preset.classic"), button) + ButtonPadding
                + (2f * (Widest(s_classicWidthIds, button, room) + ClassicGap)));
            needed = Mathf.Max(needed, Widest(s_detailIds, button, room));
            _areaWidth = Mathf.Clamp(needed, AreaWidth, Mathf.Max(AreaWidth, _kit.Width - PanelSides - 16f));
        }

        private const float AreaHeight = 560f - 36f;

        /// <summary>Where the next piece of the page stands below the area's top.</summary>
        private float _kitY;

        private static UWKitRows.HelpLook KitLook(int size, Color colour, TextAnchor anchor, bool bold = false, bool wraps = false)
        {
            return new UWKitRows.HelpLook { Size = size, Colour = colour, Anchor = anchor, Bold = bold, Wraps = wraps };
        }

        /// <summary>
        /// Once a frame after the HUD's parts: the open page on the kit, or the kit's canvas dark - while
        /// the menu is closed, on the layout editor's page, and while a window of the setup bar is open
        /// over it (the bar works in the in-game menu, so nobody has to go to the main
        /// menu; while one of its windows is open this menu neither draws nor takes clicks).
        /// </summary>
        public void LateUpdate()
        {
            bool shown = _page != PageEnum.Closed && _page != PageEnum.Layout && !_hud.Scene.Screens.MenuBarHasPanel;

            if (_kit == null)
            {
                if (!shown)
                    return;

                _kit = new UWKitRows(_hud.Scene, _hud.transform, UWUiSorting.ModernGameMenu, UWPointerLayer.ModernMenu, UWRowLookEnum.GameMenu);
            }

            if (!shown)
            {
                // A name being typed has the keyboard again once the menu shows again (IMGUI's field kept
                // its focus while it was not drawn).
                if (_page == PageEnum.SaveName && _kit.FieldHasKeys(NameField))
                    _focusName = true;

                _kit.Begin(false, false, false, false);
                return;
            }

            // THE ARROW KEYS (a fallback for a mouse that cannot click): the first
            // arrow puts the focus on a button, Enter or Space presses it; the bar's own navigation
            // has the keys while it is on, the name field while it has the keyboard, the debug tools' tab as
            // well. A new page starts at its first button.
            _kit.Begin(true, !_hud.Scene.Screens.MenuBarKeyNavActive, true, _hud.Scene.IsDebugToolsOpen);

            if (_page != _keyNavPage)
            {
                _keyNavPage = _page;

                if (_kit.KeyNav.IsActive)
                    _kit.KeyNav.Activate();
            }

            float scale = UWGuiTheme.Scale;
            FitArea();

            float panelWidth = _areaWidth + PanelSides;
            Rect panel = new Rect((_kit.Width - panelWidth) * 0.5f, 90f, panelWidth, 560f);

            // The menu's ground in the theme in force (Plain: the overlay's fill).
            _kit.Ground(panel, UWWindowGroundEnum.Overlay);

            _areaAt = new Vector2(panel.x + 24f, panel.y + 18f);
            _menuScale = scale;
            _kitY = 0f;
            _entryRectsDrawing.Clear();

            // The slots are read again when the save or load page is opened anew (a save closes the menu).
            if (_page != PageEnum.Save && _page != PageEnum.Load && _page != PageEnum.SaveName)
                _slotNames = null;

            switch (_page)
            {
                case PageEnum.Main: KitMain(); break;
                case PageEnum.Save: KitSlots(true); break;
                case PageEnum.SaveName: KitSaveName(); break;
                case PageEnum.Load: KitSlots(false); break;
                case PageEnum.Detail: KitDetail(); break;
            }

            _kit.End();

            _entryRects.Clear();
            _entryRects.AddRange(_entryRectsDrawing);
        }

        /// <summary>The next piece of the page: space below the last, height high, over the area's width
        /// less indent on its left (GUILayout's Space, the piece's Height, a Space before it in a row).</summary>
        private Rect KitNext(float space, float height, float indent = 0f)
        {
            _kitY += space;

            Rect rect = new Rect(_areaAt.x + indent, _areaAt.y + _kitY, _areaWidth - indent, height);

            _kitY += height;

            return rect;
        }

        private void KitTitle(string text)
        {
            _kit.HelpText(KitNext(0f, 40f), text, KitLook(UWGuiTheme.GameMenuTitleSize, UWGuiTheme.Accent, TextAnchor.MiddleCenter, true));
        }

        /// <summary>A button at rect, an entry of the arrow keys and the pad's steps (KitRecord).</summary>
        private bool KitButton(Rect rect, string text, Texture2D picture = null, bool current = false)
        {
            bool pressed = _kit.MenuButton(rect, text, picture,
                KitLook(UWGuiTheme.GameMenuButtonSize, current ? UWGuiTheme.Accent : UWGuiTheme.Text, TextAnchor.MiddleCenter),
                UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Accent);

            KitRecord(rect);

            return pressed;
        }

        /// <summary>A button 6 below the last, 38 high.</summary>
        private bool KitButton(string text, Texture2D picture = null)
        {
            return KitButton(KitNext(6f, 38f), text, picture);
        }

        /// <summary>The button just drawn as a screen rectangle (pixels, bottom-left origin), for the pad.</summary>
        private void KitRecord(Rect rect)
        {
            _entryRectsDrawing.Add(new Rect(rect.x * _menuScale, Screen.height - (rect.yMax * _menuScale),
                rect.width * _menuScale, rect.height * _menuScale));
        }

        /// <summary>One preset under "Edit layout": 4 below the last, set in by 28, 30 high,
        /// the one in force in gold. A press chooses it; true for the press.</summary>
        private bool KitPreset(string text, UWModernLayout.PresetEnum preset, UWModernLayout.PresetEnum current)
        {
            bool pressed = KitButton(KitNext(4f, 30f, PresetIndent), text, null, preset == current);

            if (pressed && preset != current)
                Modern.Layout.ChoosePreset(preset);

            return pressed;
        }

        /// <summary>
        /// THE CLASSIC PRESET'S ROW: the preset's name as a line, gold while it is in force, and "Wide" and "4:3" - each
        /// chooses the preset with its frame widened to the screen or at 4:3 in the middle
        /// (UWUserSettings.ClassicWide4By3); the one in force in gold.
        /// </summary>
        private void KitClassic(UWModernLayout.PresetEnum current)
        {
            Rect row = KitNext(4f, 30f, PresetIndent);
            UWKitRows.HelpLook button = KitLook(UWGuiTheme.GameMenuButtonSize, UWGuiTheme.Text, TextAnchor.MiddleCenter);
            float buttonWidth = Widest(s_classicWidthIds, button, 2f * ButtonPadding);
            bool classic = current == UWModernLayout.PresetEnum.Classic;
            bool is4By3 = _hud.Scene.Settings.ClassicWide4By3;

            _kit.HelpText(new Rect(row.x + ButtonPadding, row.y, row.width - (2f * (buttonWidth + ClassicGap)), row.height),
                UWText.T("menu.preset.classic"),
                KitLook(UWGuiTheme.GameMenuButtonSize, classic ? UWGuiTheme.Accent : UWGuiTheme.Text, TextAnchor.MiddleLeft));

            Rect wide = new Rect(row.xMax - (2f * buttonWidth) - ClassicGap, row.y, buttonWidth, row.height);
            Rect button4By3 = new Rect(row.xMax - buttonWidth, row.y, buttonWidth, row.height);

            if (KitButton(wide, UWText.T("menu.preset.wide"), null, classic && !is4By3))
                ChooseClassic(false);

            if (KitButton(button4By3, UWText.T("menu.preset.4by3"), null, classic && is4By3))
                ChooseClassic(true);
        }

        private void ChooseClassic(bool is4By3)
        {
            if (_hud.Scene.Settings.ClassicWide4By3 != is4By3)
            {
                _hud.Scene.Settings.ClassicWide4By3 = is4By3;
                _hud.Scene.Settings.Save();
            }

            if (Modern.Layout.Preset != UWModernLayout.PresetEnum.Classic)
                Modern.Layout.ChoosePreset(UWModernLayout.PresetEnum.Classic);
        }

        private void KitMain()
        {
            KitTitle(UWText.T("menu.title"));

            if (KitButton(UWText.T("menu.resume")))
                CloseMenu();

            // Refused in the Void (the original's check_save, UWSessionController.RefusesToSave); restoring
            // is always allowed there (check_rest).
            if (KitButton(UWText.T("menu.save_game")) && (Modern.Session == null || !_hud.Scene.Controller.RefusesToSave()))
                _page = PageEnum.Save;

            if (KitButton(UWText.T("menu.restore_game")))
                _page = PageEnum.Load;

            // THE COMBAT LOG'S WINDOW while the log is switched on: the menu closes over it. This button is the window's only
            // way in.
            if (Modern.CombatLog != null && Modern.OffersCombatLog && KitButton(UWText.T("menu.combat_log")))
            {
                CloseMenu();

                if (!Modern.CombatLog.IsOpen)
                    Modern.CombatLog.Toggle();
            }

            // Music, sound and the detail level are not in this menu: the setup
            // bar at the top offers them in full while the menu is open (UWSetupMenu). The right button's
            // toggle or hold is in the Interface window.

            // The mouse look's speed is not in this menu: the Controls dialog of
            // the setup bar has it as a slider, reachable while the menu is open.

            // THE INTERFACE PRESETS under "Edit layout" as a heading: Classic,
            // Classic+, Modern and Customize, the last opening the layout editor (UWModernLayoutEditor;
            // the UI size lives in its strip) on the own layout, which the other
            // presets leave alone.
            _kit.HelpText(KitNext(10f, 24f), UWText.T("menu.edit_layout"),
                KitLook(UWGuiTheme.GameMenuButtonSize, UWGuiTheme.Accent, TextAnchor.MiddleLeft));

            UWModernLayout.PresetEnum preset = Modern.Layout.Preset;

            KitClassic(preset);
            KitPreset(UWText.T("menu.preset.classic_modular"), UWModernLayout.PresetEnum.ClassicPlus, preset);
            KitPreset(UWText.T("menu.preset.modern"), UWModernLayout.PresetEnum.Modern, preset);

            if (KitPreset(UWText.T("menu.preset.customize"), UWModernLayout.PresetEnum.Custom, preset))
                _page = PageEnum.Layout;

            // The minimap's north up / turning left is not in this menu: the layout
            // editor's inspector has it on the minimap ("North").

            // Quit at the very bottom of the panel, set apart from the settings.
            if (KitButton(new Rect(_areaAt.x, _areaAt.y + AreaHeight - 38f, _areaWidth, 38f), UWText.T("menu.quit")))
                QuitToMainMenu();
        }

        private void KitSlots(bool save)
        {
            KitTitle(save ? UWText.T("menu.save_game") : UWText.T("menu.restore_game"));

            // THE SLOTS ARE READ ONCE AS THE PAGE OPENS (GitHub issue 49): this page is made anew every frame, and asking every
            // slot's name every frame works out the save folder from the installation each time, Steam's libraries on every
            // drive included. A sleeping hard disk would freeze the game for seconds.
            if (_slotNames == null)
            {
                _slotNames = new string[UWSavegameSlots.SlotCount + 1];

                for (int slot = 1; slot <= UWSavegameSlots.SlotCount; slot++)
                    _slotNames[slot] = _hud.Scene.Saves.SlotName(slot);
            }

            for (int slot = 1; slot <= UWSavegameSlots.SlotCount; slot++)
            {
                string name = _slotNames[slot];

                if (!KitButton(slot + ": " + name))
                    continue;

                if (save)
                {
                    _saveSlot = slot;
                    _saveName = _hud.Scene.Saves.Has(slot) ? name : string.Empty;
                    _focusName = true;
                    _page = PageEnum.SaveName;
                }
                else
                {
                    Load(slot);
                }
            }

            _kitY += 12f;

            if (KitButton(UWText.T("menu.back")))
                _page = PageEnum.Main;
        }

        /// <summary>The save name: its title and line, the field (30 characters, the keyboard at once),
        /// Save and Cancel. Enter saves and Escape goes back to the slots wherever the keyboard is, as the
        /// IMGUI form read them from every key event of the page; the letter grid's Done and Cancel press
        /// those keys (UWOsKeys).</summary>
        private void KitSaveName()
        {
            KitTitle(UWText.F("menu.save_slot_title", _saveSlot));

            string line = UWText.T("menu.save_name");
            UWKitRows.HelpLook lineLook = KitLook(UWGuiTheme.GameMenuTextSize, UWGuiTheme.Text, TextAnchor.MiddleLeft, false, true);

            _kit.HelpText(KitNext(0f, _kit.HelpTextHeight(line, lineLook, _areaWidth)), line, lineLook);

            if (_focusName)
            {
                _kit.FocusField(NameField, _saveName ?? string.Empty, 30);
                _focusName = false;
            }

            _saveName = _kit.TextField(KitNext(0f, 36f), NameField, _saveName ?? string.Empty, 30);

            if (UWTextEntry.EnterPressed)
            {
                Save();
                return;
            }

            // Escape lets go of the field and leaves the page in one press; the page has it alone once the field was let go.
            if (_kit.EscapeIn(NameField) || _hud.Scene.InputLayers.Takes(UWInputLayer.ModernSaveName))
            {
                _page = PageEnum.Save;
                return;
            }

            if (KitButton(UWText.T("menu.save")))
                Save();

            if (KitButton(UWText.T("menu.cancel")))
                _page = PageEnum.Save;
        }

        /// <summary>
        /// The Detail page: Low, Medium and High as buttons, the one in force marked. CUSTOM (VeryHigh, the
        /// viewer's own values) as in the Graphics window: a line
        /// in a button's place, no button - lit and marked while it is in force, dim otherwise; no entry of
        /// the arrow keys or the pad's steps. It is set where its values are, under "Remastered effects..."
        /// in the setup bar's Graphics window.
        /// </summary>
        private void KitDetail()
        {
            KitTitle(UWText.T("menu.detail.title"));

            foreach (UWGraphicsDetail.LevelEnum level in new[]
            {
                UWGraphicsDetail.LevelEnum.Low, UWGraphicsDetail.LevelEnum.Medium,
                UWGraphicsDetail.LevelEnum.High
            })
            {
                string mark = level == _hud.Scene.Graphics.CurrentLevel ? "> " : string.Empty;

                if (KitButton(mark + UWText.T(s_detailIds[(int)level])))
                    _hud.Scene.Graphics.SetLevel(level);
            }

            bool custom = _hud.Scene.Graphics.CurrentLevel == UWGraphicsDetail.LevelEnum.VeryHigh;

            _kit.HelpText(KitNext(6f, 38f), (custom ? "> " : string.Empty) + UWText.T(s_detailIds[(int)UWGraphicsDetail.LevelEnum.VeryHigh]),
                KitLook(UWGuiTheme.GameMenuButtonSize, custom ? UWGuiTheme.Accent : UWGuiTheme.DimText, TextAnchor.MiddleCenter));

            _kitY += 12f;

            if (KitButton(UWText.T("menu.back")))
                _page = PageEnum.Main;
        }
    }
}
