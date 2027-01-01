using UnderworldRevisited.ModernUi;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE KEYS OF THE GAME'S SCREEN, one for both games: the gates and handlers of the rows of UWHotkeys' site GameUi. Routed
    /// once a frame from the screen's own place in the frame (UWGameUI.UpdateInterface, UWGameScreenUw2's loop); what only the
    /// screen knows or can do is behind IUWKeyedScreen.
    ///
    ///   - Our own keys, both schemes: F switches all fonts between original and modern (see
    ///     UWTextLabel), M opens the map. Both come from the Player map, so they can be
    ///     changed in the menu bar (UWKeyBindings). Not while typing anywhere - map note, save game name,
    ///     mantra, input line - there the letters belong to the text. In the main menu and in creation
    ///     the keys stay completely silent, and while a sequence plays - or the key
    ///     that ended it is still down in this frame (UWIntroPlayer.HoldsKeys). Ctrl+F and
    ///     Ctrl+M are the original's option shortcuts (sound and music, with Ctrl+S, R, D and Q; in the
    ///     original it is Ctrl, Alt does nothing) - not ours.
    ///   - THE MODERN SCHEME has no classic frame: the options, the map and the command icons live on it,
    ///     and opened there they would be invisible and hold the game. There F1, Escape and
    ///     the Ctrl shortcuts open the modern game menu (UWModernGameMenu); F9 and F10 stay. THE RIGHT
    ///     CTRL ONLY: the left one sinks in the modern scheme - held while walking
    ///     back it would open the save page with S, with R the restore page.
    ///   - THE ORIGINAL'S CTRL SHORTCUTS (see UWHudOptions.ChooseByShortcut): Ctrl+S
    ///     save, Ctrl+R restore, Ctrl+M music, Ctrl+F sound, Ctrl+D detail, Ctrl+Q quit. Normal play only,
    ///     as the original registers them; not while the view roams. Partway through an action the
    ///     options refuse to open (UWSessionController.RefusesMenu); on level 9 they open, only the Save entry
    ///     refuses (RefusesToSave).
    ///   - THE ORIGINAL'S FUNCTION KEYS (see UWControls.KeyOptions): F1 to F6 the options
    ///     and the command modes as a click on their icon, in the game's own order (UWCommandKeys), F7 turns the panel, F8 casts, F9 tracks
    ///     (UWMiscSpellRules.Track), F10 makes camp. Not with Shift (our own keys) nor
    ///     Alt (Alt+F4) nor Ctrl; not in a conversation - the original registers them for its normal mode
    ///     only -, not over the map and not while the options panel is up. WHILE THE VIEW ROAMS only F7
    ///     turns the panel - in the original too, as does the chain (F1 to F6 and
    ///     F8 are refused there). F9 and F10 are refused as a DELIBERATE DEVIATION:
    ///     the original still tracks and makes camp, and sleeping leaves the spell gone from
    ///     the bar but the view stuck.
    /// </summary>
    internal sealed class UWGameKeys : UWHotkeyPort
    {
        private readonly UWSceneObjects _scene;

        private readonly IUWKeyedScreen _screen;

        private UWModernUi Modern => _scene.Modern;

        public UWGameKeys(UWSceneObjects scene, IUWKeyedScreen screen)
            : base(scene)
        {
            _scene = scene;
            _screen = screen;
        }

        protected override UWControls Controls => _scene.PlayerControls;

        /// <summary>This frame's keys of the site.</summary>
        public void Route()
        {
            if (Controls != null)
                UWHotkeys.Route(UWHotkeySite.GameUi, this);
        }

        /// <summary>
        /// THE MODERN SCHEME'S BACK PRESS: Escape and Start (Menu), and the gamepad's B, which does what
        /// Escape does while something is open - not while the letter grid, the bags' menu or the split
        /// box have it. Escape first lets a waiting spell go (UWPendingSpell.AfterModernCast), then closes the
        /// bags (UWModernBags), the character panel (UWModernPanel; a pinned one only leaves its Help tab)
        /// and the rune panel (UWModernRunePanel); the menu comes after. The order is UWModernUi's closable
        /// chain; whose press it is, the map's, the chain's or the menu's, the input
        /// layers say (UWInputLayers).
        /// </summary>
        public override bool Fired(UWHotkeyRow row)
        {
            if (row.Trigger != UWHotkeyTrigger.Back)
                return base.Fired(row);

            return _scene.InputLayers.Takes(row.BackLayer);
        }

        public override bool Gate(UWHotkeyGate gate, UWHotkeyRow row)
        {
            switch (gate)
            {
                case UWHotkeyGate.Typing: return _scene.InputLayers.HoldsLetters;

                // The map is a gate of its own (UWSceneObjects.IsScreenMenuOpen counts the second game's).
                case UWHotkeyGate.ScreenMenu: return _scene.Screens.IsBeforeGame;
                case UWHotkeyGate.Cutscene: return _scene.IntroPlayer != null && _scene.IntroPlayer.HoldsKeys;
                case UWHotkeyGate.AnyPressTaken: return _scene.InputLayers.IsAnyPressTaken;
                case UWHotkeyGate.ModernHud: return Modern.Hud != null;
                case UWHotkeyGate.Conversation: return _scene.Screens.IsConversationOpen;
                case UWHotkeyGate.Roaming: return _scene.IsRoaming;
                case UWHotkeyGate.RoamingEndedByEscape: return _scene.RoamingEndedByEscape;
                case UWHotkeyGate.MapVisible: return _screen.IsMapOpen;
                case UWHotkeyGate.MenuOpen: return Modern.Hud != null && Modern.Hud.IsOpen;
                case UWHotkeyGate.OptionsOpen: return _screen.IsOptionsOpen;
                case UWHotkeyGate.CanCamp: return _scene.Session.Use.CanCamp;
                case UWHotkeyGate.CanTrack: return _scene.Session.Casting.CanTrack;

                // The gamepad's pointer takes the d-pad as its wheel - except to close the map again.
                case UWHotkeyGate.PadPointerTakes: return row != null && Input.PadPointerTakes(Input.Action(Controls, row.Act));

                default: return false;
            }
        }

        public override bool Run(UWHotkeyHandler handler)
        {
            UWModernHud hud = Modern.Hud;
            UWSessionController controller = _scene.Controller;

            switch (handler)
            {
                case UWHotkeyHandler.None:
                    return true;

                // The big map open in the modern scheme: M or Escape close it (writing a note, the keys
                // are the note's); the gamepad's B closes it too (UWGamepad).
                case UWHotkeyHandler.HideMap:
                    _screen.CloseMap();
                    return true;

                case UWHotkeyHandler.ModernMenuSave:
                    hud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Save);
                    return true;

                case UWHotkeyHandler.ModernMenuLoad:
                    hud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Load);
                    return true;

                case UWHotkeyHandler.ModernMenuMain:
                    hud.Menu.OpenMenu(UWModernGameMenu.PageEnum.Main);
                    return true;

                // Something of the chain was closed; the menu waits for the next press.
                case UWHotkeyHandler.CloseChain:
                    return Modern.CloseNext();

                case UWHotkeyHandler.ToggleModernMenu:
                    hud.Menu.ToggleMenu();
                    return true;

                case UWHotkeyHandler.Track:
                    _scene.Session.Casting.Track();
                    return true;

                case UWHotkeyHandler.Camp:
                    _scene.Session.Use.Camp();
                    return true;

                case UWHotkeyHandler.ToggleMap:
                    _screen.ToggleMap();
                    return true;

                // "Partway" and "between worlds" are refused by the options themselves.
                case UWHotkeyHandler.ShortcutSave:
                    _screen.ChooseOption(UWAct.OptSave);
                    return true;

                case UWHotkeyHandler.ShortcutRestore:
                    _screen.ChooseOption(UWAct.OptRestore);
                    return true;

                case UWHotkeyHandler.ShortcutMusic:
                    _screen.ChooseOption(UWAct.OptMusic);
                    return true;

                case UWHotkeyHandler.ShortcutSound:
                    _screen.ChooseOption(UWAct.OptSound);
                    return true;

                case UWHotkeyHandler.ShortcutDetail:
                    _screen.ChooseOption(UWAct.OptDetail);
                    return true;

                case UWHotkeyHandler.ShortcutQuit:
                    _screen.ChooseOption(UWAct.OptQuit);
                    return true;

                case UWHotkeyHandler.TurnPanel:
                    _screen.TurnPanel();
                    return true;

                case UWHotkeyHandler.OpenOptions:
                    _screen.OpenOptions();
                    return true;

                case UWHotkeyHandler.ModeTalk:
                    controller.Choose(UWCommandMode.Talk);
                    return true;

                case UWHotkeyHandler.ModeGet:
                    controller.Choose(UWCommandMode.Get);
                    return true;

                case UWHotkeyHandler.ModeLook:
                    controller.Choose(UWCommandMode.Look);
                    return true;

                case UWHotkeyHandler.ModeFight:
                    controller.Choose(UWCommandMode.Fight);
                    return true;

                case UWHotkeyHandler.ModeUse:
                    controller.Choose(UWCommandMode.Use);
                    return true;

                case UWHotkeyHandler.CastShelf:
                    _scene.Session.Casting.CastShelf();
                    return true;

                default:
                    Debug.LogError("UWGameKeys: no handler " + handler);
                    return false;
            }
        }
    }
}
