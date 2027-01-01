using System;
using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The hotkeys in one table (UWHotkeys). The table itself is pinned
    /// (Pins/hotkeys.txt, one line per group and row: scheme, modifiers, gates, handler); the routing is
    /// held against cases written from the if-chains the table replaced, with
    /// a fake host whose handlers change its state as the game's do, so the live gates between rows count.
    /// Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>One routing case: the site routed with the host as set up; the handlers it ran, in
        /// order, as one string ("-" for none).</summary>
        private static void HotkeyCase(string name, UWHotkeySite site, FakeHotkeyPort host, string expected)
        {
            UWHotkeys.Route(site, host);

            Check.Str(name, host.Ran.Count == 0 ? "-" : string.Join(", ", host.Ran), expected);
        }

        private static FakeHotkeyPort ClassicHost(UWHotkeyMods mods, params UWAct[] acts)
        {
            FakeHotkeyPort host = new FakeHotkeyPort { Modern = false, HeldMods = mods, Holding = UWHotkeyGate.CanCamp | UWHotkeyGate.CanTrack };

            foreach (UWAct act in acts)
                host.PressedActs.Add(act);

            return host;
        }

        private static FakeHotkeyPort ModernHost(UWHotkeyMods mods, params UWAct[] acts)
        {
            FakeHotkeyPort host = ClassicHost(mods, acts);

            host.Modern = true;
            host.Holding |= UWHotkeyGate.ModernHud;

            return host;
        }

        private static FakeHotkeyPort With(FakeHotkeyPort host, UWHotkeyGate gates)
        {
            host.Holding |= gates;

            return host;
        }

        /// <summary>This frame's back press is the layer's; closables links of the chain to close.</summary>
        private static FakeHotkeyPort BackTo(FakeHotkeyPort host, int closables, UWInputLayer layer)
        {
            host.BackTakers.Add(layer);
            host.Closables = closables;

            return host;
        }

        /// <summary>The acts on a game's F1 to F6, in the keys' order.</summary>
        private static string CommandKeyOrder(IUWGameProfile game, bool modernScheme)
        {
            SortedDictionary<int, string> order = new SortedDictionary<int, string>();

            foreach (UWAct act in new[] { UWAct.KeyOptions, UWAct.KeyTalk, UWAct.KeyGet, UWAct.KeyLook, UWAct.KeyFight, UWAct.KeyUse })
                order[game.CommandKeys.KeyOf(act, modernScheme)] = act.ToString();

            return string.Join(" ", order.Values);
        }

        private static void CheckHotkeys(CheckContext context)
        {
            Check.Group("Hotkeys (UWHotkeys - cleanup step 7.5)");

            // ------------------------------------------------- The table, pinned

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string[] lines = UWHotkeys.Describe().Split('\n');
            int groupNumber = -1;
            int rowNumber = 0;

            foreach (string line in lines)
            {
                if (line.Length == 0)
                    continue;

                if (line.StartsWith("["))
                {
                    groupNumber++;
                    rowNumber = 0;
                    now[string.Format("{0:00}.00", groupNumber)] = line;
                }
                else
                    now[string.Format("{0:00}.{1:00}", groupNumber, ++rowNumber)] = line.Trim();
            }

            Check.Int("groups", groupNumber + 1, UWHotkeys.Groups.Length);
            ComparePins(context, "hotkeys.txt", "hotkey table", now, key => "group " + key.Substring(0, 2));

            foreach (UWHotkeyRow row in UWHotkeys.Rows)
            {
                if (row.Group < 0 || row.Group >= UWHotkeys.Groups.Length)
                    Check.Fail("every row in a group: " + row.Keys, "group " + row.Group);
            }

            // ------------------------------------------------- The command keys of each game

            Check.Str("the first game's F1 to F6 (uw1 game/PLAYER.C:247-252)", CommandKeyOrder(UWGameProfiles.Uw1, false),
                "KeyOptions KeyTalk KeyGet KeyLook KeyFight KeyUse");
            Check.Str("the second game's F1 to F6 (uw2 game/PLAYER.C:241-246)", CommandKeyOrder(UWGameProfiles.Uw2, false),
                "KeyFight KeyUse KeyGet KeyTalk KeyLook KeyOptions");
            Check.Str("the modern scheme: F1 is the game menu's in both games, the panel's key no command",
                UWGameProfiles.Uw1.CommandKeys.KeyOf(UWAct.KeyOptions, true) + " " + UWGameProfiles.Uw2.CommandKeys.KeyOf(UWAct.KeyOptions, true) + " "
                + UWGameProfiles.Uw2.CommandKeys.KeyOf(UWAct.KeyPanel, false), "1 1 0");

            // ------------------------------------------------- UWGameUI, the classic scheme

            UWHotkeyMods none = UWHotkeyMods.None;
            UWHotkeyMods ctrl = UWHotkeyMods.Ctrl;
            UWHotkeyMods rightCtrl = UWHotkeyMods.Ctrl | UWHotkeyMods.RightCtrl;

            HotkeyCase("classic F2: talk", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyTalk), "ModeTalk");
            HotkeyCase("classic Shift+F2: not the original's", UWHotkeySite.GameUi, ClassicHost(UWHotkeyMods.Shift, UWAct.KeyTalk), "-");
            HotkeyCase("classic Alt+F2: nothing", UWHotkeySite.GameUi, ClassicHost(UWHotkeyMods.Alt, UWAct.KeyTalk), "-");
            HotkeyCase("classic Ctrl+F2: nothing", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.KeyTalk), "-");
            HotkeyCase("classic F3 to F8", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyGet), "ModeGet");
            HotkeyCase("classic F4", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyLook), "ModeLook");
            HotkeyCase("classic F5", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyFight), "ModeFight");
            HotkeyCase("classic F6", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyUse), "ModeUse");
            HotkeyCase("classic F7: the panel turns", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyPanel), "TurnPanel");
            HotkeyCase("classic F8: the shelf casts", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyCast), "CastShelf");
            HotkeyCase("classic F9: tracks", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyTrack), "Track");
            HotkeyCase("classic F10: camps", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyCamp), "Camp");

            FakeHotkeyPort noCamp = ClassicHost(none, UWAct.KeyCamp);

            noCamp.Holding &= ~UWHotkeyGate.CanCamp;
            HotkeyCase("classic F10 where camping cannot be: nothing", UWHotkeySite.GameUi, noCamp, "-");
            noCamp = ClassicHost(none, UWAct.KeyTrack);
            noCamp.Holding &= ~UWHotkeyGate.CanTrack;
            HotkeyCase("classic F9 where tracking cannot be: nothing", UWHotkeySite.GameUi, noCamp, "-");
            HotkeyCase("classic F2 and F3 together: the first of the chain", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyTalk, UWAct.KeyGet), "ModeTalk");
            HotkeyCase("classic F1: the options", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyOptions), "OpenOptions");
            HotkeyCase("classic F1 and F2: the options only", UWHotkeySite.GameUi, ClassicHost(none, UWAct.KeyOptions, UWAct.KeyTalk), "OpenOptions");
            HotkeyCase("classic options up, F2: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyTalk), UWHotkeyGate.OptionsOpen), "-");
            HotkeyCase("classic options up, F1: the options again", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyOptions), UWHotkeyGate.OptionsOpen), "OpenOptions");
            HotkeyCase("classic options up, M: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleMap), UWHotkeyGate.OptionsOpen), "-");
            HotkeyCase("classic, a long text waits, F1: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyOptions), UWHotkeyGate.AnyPressTaken), "-");
            HotkeyCase("a long text waits, F: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.ToggleFont), UWHotkeyGate.AnyPressTaken), "-");
            HotkeyCase("classic roaming, F7: the panel turns", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyPanel), UWHotkeyGate.Roaming), "TurnPanel");
            HotkeyCase("classic roaming, F2: refused", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyTalk), UWHotkeyGate.Roaming), "-");
            HotkeyCase("classic roaming, F9: refused (deliberate deviation)", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyTrack), UWHotkeyGate.Roaming), "-");
            HotkeyCase("classic conversation, F2: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyTalk), UWHotkeyGate.Conversation), "-");
            HotkeyCase("classic conversation, M: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleMap), UWHotkeyGate.Conversation), "-");
            HotkeyCase("classic conversation, F: the font", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.ToggleFont), UWHotkeyGate.Conversation), "ToggleFont");
            HotkeyCase("classic M: the map", UWHotkeySite.GameUi, ClassicHost(none, UWAct.ToggleMap), "ToggleMap");
            HotkeyCase("classic M and F2 together: the map opened, F2 refused over it", UWHotkeySite.GameUi,
                ClassicHost(none, UWAct.ToggleMap, UWAct.KeyTalk), "ToggleMap");
            HotkeyCase("classic map up, M: closed", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleMap), UWHotkeyGate.MapVisible), "ToggleMap");
            HotkeyCase("classic map up, F2: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.KeyTalk), UWHotkeyGate.MapVisible), "-");
            HotkeyCase("classic M taken by the pad's pointer: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleMap), UWHotkeyGate.PadPointerTakes), "-");
            HotkeyCase("classic map up, M taken by the pad's pointer: closed", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleMap), UWHotkeyGate.PadPointerTakes | UWHotkeyGate.MapVisible), "ToggleMap");
            HotkeyCase("classic Ctrl+M: the music, not the map", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.ToggleMap, UWAct.OptMusic), "ShortcutMusic");
            HotkeyCase("classic Ctrl+S: save", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.OptSave), "ShortcutSave");
            HotkeyCase("classic Ctrl+R: restore", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.OptRestore), "ShortcutRestore");
            HotkeyCase("classic Ctrl+D: detail", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.OptDetail), "ShortcutDetail");
            HotkeyCase("classic Ctrl+Q: quit", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.OptQuit), "ShortcutQuit");
            HotkeyCase("classic Ctrl+F: the sound, not the font", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.ToggleFont, UWAct.OptSound), "ShortcutSound");
            HotkeyCase("classic Ctrl+S and Ctrl+R: save first", UWHotkeySite.GameUi, ClassicHost(ctrl, UWAct.OptSave, UWAct.OptRestore), "ShortcutSave");
            HotkeyCase("classic Ctrl+Shift+S: nothing", UWHotkeySite.GameUi, ClassicHost(ctrl | UWHotkeyMods.Shift, UWAct.OptSave), "-");
            HotkeyCase("classic right Ctrl+S: save as well", UWHotkeySite.GameUi, ClassicHost(rightCtrl, UWAct.OptSave), "ShortcutSave");
            HotkeyCase("classic Ctrl+S with the options up: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(ctrl, UWAct.OptSave), UWHotkeyGate.OptionsOpen), "-");
            HotkeyCase("classic Ctrl+S while roaming: the shortcut, which says why not", UWHotkeySite.GameUi,
                With(ClassicHost(ctrl, UWAct.OptSave), UWHotkeyGate.Roaming), "ShortcutSave");
            HotkeyCase("classic Ctrl+S over the map: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(ctrl, UWAct.OptSave), UWHotkeyGate.MapVisible), "-");
            HotkeyCase("F: the font", UWHotkeySite.Scheme, ClassicHost(none, UWAct.ToggleFont), "ToggleFont");
            HotkeyCase("Shift+F: the font as well", UWHotkeySite.Scheme, ClassicHost(UWHotkeyMods.Shift, UWAct.ToggleFont), "ToggleFont");
            HotkeyCase("F and F2: the talk on the game's site", UWHotkeySite.GameUi, ClassicHost(none, UWAct.ToggleFont, UWAct.KeyTalk), "ModeTalk");
            HotkeyCase("F and F2: the font on the scheme's site (both games)", UWHotkeySite.Scheme, ClassicHost(none, UWAct.ToggleFont, UWAct.KeyTalk), "ToggleFont");
            HotkeyCase("Ctrl+F on the scheme's site: not the font", UWHotkeySite.Scheme, ClassicHost(ctrl, UWAct.ToggleFont), "-");
            HotkeyCase("typing, the font: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.ToggleFont), UWHotkeyGate.Typing), "-");
            HotkeyCase("typing: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleFont, UWAct.KeyTalk), UWHotkeyGate.Typing), "-");
            HotkeyCase("a screen menu, the font: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.ToggleFont), UWHotkeyGate.ScreenMenu), "-");
            HotkeyCase("a screen menu: nothing", UWHotkeySite.GameUi,
                With(ClassicHost(none, UWAct.ToggleFont, UWAct.KeyOptions), UWHotkeyGate.ScreenMenu), "-");
            HotkeyCase("a sequence, or the frame it ended: nothing", UWHotkeySite.Scheme,
                With(ModernHost(none, UWAct.ToggleFont), UWHotkeyGate.Cutscene), "-");

            // ------------------------------------------------- The quick save and load (group 16)

            HotkeyCase("classic quick save", UWHotkeySite.Scheme, ClassicHost(none, UWAct.QuickSave), "QuickSave");
            HotkeyCase("modern quick save", UWHotkeySite.Scheme, ModernHost(none, UWAct.QuickSave), "QuickSave");
            HotkeyCase("quick save with a modifier held: still the quick save", UWHotkeySite.Scheme,
                ClassicHost(ctrl, UWAct.QuickSave), "QuickSave");
            HotkeyCase("quick load in the game", UWHotkeySite.Scheme, ModernHost(none, UWAct.QuickLoad), "QuickLoad");
            HotkeyCase("quick save and load together: the save only", UWHotkeySite.Scheme,
                ClassicHost(none, UWAct.QuickSave, UWAct.QuickLoad), "QuickSave");
            HotkeyCase("the world held (a window, a menu, a conversation), quick save: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.QuickSave), UWHotkeyGate.WorldHeld), "-");
            HotkeyCase("the world held, quick load: nothing", UWHotkeySite.Scheme,
                With(ModernHost(none, UWAct.QuickLoad), UWHotkeyGate.WorldHeld), "-");
            HotkeyCase("the view roams, quick save: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.QuickSave), UWHotkeyGate.Roaming), "-");
            HotkeyCase("the view roams, quick load: loads", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.QuickLoad), UWHotkeyGate.Roaming), "QuickLoad");
            HotkeyCase("the main menu, quick save: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.QuickSave), UWHotkeyGate.ScreenMenu | UWHotkeyGate.WorldHeld), "-");
            HotkeyCase("the main menu, quick load: the menu's load", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.QuickLoad), UWHotkeyGate.ScreenMenu | UWHotkeyGate.WorldHeld), "QuickLoadFromMenu");
            HotkeyCase("typing, quick load: nothing", UWHotkeySite.Scheme,
                With(ClassicHost(none, UWAct.QuickLoad), UWHotkeyGate.Typing), "-");
            HotkeyCase("a sequence, quick save: nothing", UWHotkeySite.Scheme,
                With(ModernHost(none, UWAct.QuickSave), UWHotkeyGate.Cutscene), "-");
            HotkeyCase("the Controls window waits for a key, quick save: nothing", UWHotkeySite.Scheme,
                With(ModernHost(none, UWAct.QuickSave), UWHotkeyGate.Rebinding), "-");

            // ------------------------------------------------- The game's screen, the modern scheme

            HotkeyCase("modern F9: tracks", UWHotkeySite.GameUi, ModernHost(none, UWAct.KeyTrack), "Track");
            HotkeyCase("modern F10: camps", UWHotkeySite.GameUi, ModernHost(none, UWAct.KeyCamp), "Camp");
            HotkeyCase("modern F2: not routed", UWHotkeySite.GameUi, ModernHost(none, UWAct.KeyTalk), "-");
            HotkeyCase("modern F7: not routed", UWHotkeySite.GameUi, ModernHost(none, UWAct.KeyPanel), "-");
            HotkeyCase("modern F1: the menu", UWHotkeySite.GameUi, ModernHost(none, UWAct.KeyOptions), "ToggleModernMenu");
            HotkeyCase("modern F: the font", UWHotkeySite.Scheme, ModernHost(none, UWAct.ToggleFont), "ToggleFont");
            HotkeyCase("modern M: the map", UWHotkeySite.GameUi, ModernHost(none, UWAct.ToggleMap), "ToggleMap");
            HotkeyCase("modern M taken by the pad's pointer: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.ToggleMap), UWHotkeyGate.PadPointerTakes), "-");
            HotkeyCase("modern menu open, F9: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.KeyTrack), UWHotkeyGate.MenuOpen), "-");
            HotkeyCase("modern menu open, M: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.ToggleMap), UWHotkeyGate.MenuOpen), "-");
            HotkeyCase("modern menu open, right Ctrl+S: nothing", UWHotkeySite.GameUi,
                With(ModernHost(rightCtrl, UWAct.OptSave), UWHotkeyGate.MenuOpen), "-");
            HotkeyCase("modern, a long text waits, M: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.ToggleMap), UWHotkeyGate.AnyPressTaken), "-");
            HotkeyCase("modern Shift+F1: not the menu's", UWHotkeySite.GameUi, ModernHost(UWHotkeyMods.Shift, UWAct.KeyOptions), "-");
            HotkeyCase("modern menu open, F1: closed", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.KeyOptions), UWHotkeyGate.MenuOpen), "ToggleModernMenu");
            HotkeyCase("modern Shift+F9: nothing", UWHotkeySite.GameUi, ModernHost(UWHotkeyMods.Shift, UWAct.KeyTrack), "-");
            HotkeyCase("modern left Ctrl+F9 (Ctrl sinks): tracks", UWHotkeySite.GameUi, ModernHost(ctrl, UWAct.KeyTrack), "Track");
            HotkeyCase("modern left Ctrl+S: nothing", UWHotkeySite.GameUi, ModernHost(ctrl, UWAct.OptSave), "-");
            HotkeyCase("modern right Ctrl+S: the save page", UWHotkeySite.GameUi, ModernHost(rightCtrl, UWAct.OptSave), "ModernMenuSave");
            HotkeyCase("modern right Ctrl+R: the load page", UWHotkeySite.GameUi, ModernHost(rightCtrl, UWAct.OptRestore), "ModernMenuLoad");
            HotkeyCase("modern right Ctrl+M: the main page", UWHotkeySite.GameUi, ModernHost(rightCtrl, UWAct.OptMusic), "ModernMenuMain");
            HotkeyCase("modern right Ctrl+F: the main page", UWHotkeySite.GameUi, ModernHost(rightCtrl, UWAct.OptSound), "ModernMenuMain");
            HotkeyCase("modern right Ctrl+D: the main page", UWHotkeySite.GameUi, ModernHost(rightCtrl, UWAct.OptDetail), "ModernMenuMain");
            HotkeyCase("modern right Ctrl+Q: the main page", UWHotkeySite.GameUi, ModernHost(rightCtrl, UWAct.OptQuit), "ModernMenuMain");
            HotkeyCase("modern right Ctrl+F9: nothing (the right Ctrl ends the routing)", UWHotkeySite.GameUi,
                ModernHost(rightCtrl, UWAct.KeyTrack), "-");
            HotkeyCase("modern right Ctrl+Shift+S: nothing", UWHotkeySite.GameUi,
                ModernHost(rightCtrl | UWHotkeyMods.Shift, UWAct.OptSave), "-");

            // The back press: whose it is, the input layers say (UWInputLayers, its own group); here the
            // routing of the press it gives.
            HotkeyCase("modern back, the chain's: closed, the menu waits", UWHotkeySite.GameUi,
                BackTo(ModernHost(none), 1, UWInputLayer.ModernChain), "CloseChain");
            HotkeyCase("modern back, the menu's: the menu", UWHotkeySite.GameUi, BackTo(ModernHost(none), 0, UWInputLayer.ModernPlay), "ToggleModernMenu");
            HotkeyCase("modern back, the chain's with nothing left to close: the menu does not take it", UWHotkeySite.GameUi,
                BackTo(ModernHost(none), 0, UWInputLayer.ModernChain), "-");
            HotkeyCase("modern back, menu open: the menu", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none), UWHotkeyGate.MenuOpen), 1, UWInputLayer.ModernMenu), "ToggleModernMenu");
            HotkeyCase("modern back and F1 together: the chain first", UWHotkeySite.GameUi,
                BackTo(ModernHost(none, UWAct.KeyOptions), 1, UWInputLayer.ModernChain), "CloseChain");
            HotkeyCase("modern back in the frame Escape ended the roaming view: nothing", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none), UWHotkeyGate.RoamingEndedByEscape), 0, UWInputLayer.ModernPlay), "-");
            HotkeyCase("modern back in a conversation: nothing", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none), UWHotkeyGate.Conversation), 0, UWInputLayer.ModernPlay), "-");
            HotkeyCase("modern Alt+back: nothing", UWHotkeySite.GameUi, BackTo(ModernHost(UWHotkeyMods.Alt), 0, UWInputLayer.ModernPlay), "-");

            HotkeyCase("modern map up, M: closed", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.ToggleMap), UWHotkeyGate.MapVisible), "HideMap");
            HotkeyCase("modern map up, back: closed", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none), UWHotkeyGate.MapVisible), 0, UWInputLayer.ModernMap), "HideMap");
            HotkeyCase("modern map up, M and back: closed once", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none, UWAct.ToggleMap), UWHotkeyGate.MapVisible), 0, UWInputLayer.ModernMap), "HideMap");
            HotkeyCase("modern map up, the back press not the map's (the letter grid's B): nothing", UWHotkeySite.GameUi,
                With(ModernHost(none), UWHotkeyGate.MapVisible), "-");
            HotkeyCase("modern map up, Ctrl+Escape: nothing", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(ctrl), UWHotkeyGate.MapVisible), 0, UWInputLayer.ModernMap), "-");
            HotkeyCase("modern map up, F9: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.KeyTrack), UWHotkeyGate.MapVisible), "-");
            HotkeyCase("modern map up, F and back: closed on the game's site", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none, UWAct.ToggleFont), UWHotkeyGate.MapVisible), 0, UWInputLayer.ModernMap), "HideMap");
            HotkeyCase("modern map up, F: the font on the scheme's site", UWHotkeySite.Scheme,
                With(ModernHost(none, UWAct.ToggleFont), UWHotkeyGate.MapVisible), "ToggleFont");
            HotkeyCase("modern conversation, F: the font", UWHotkeySite.Scheme,
                With(ModernHost(none, UWAct.ToggleFont, UWAct.KeyTrack), UWHotkeyGate.Conversation), "ToggleFont");
            HotkeyCase("modern roaming, F1 and M: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.KeyOptions, UWAct.ToggleMap), UWHotkeyGate.Roaming), "-");
            HotkeyCase("modern roaming, right Ctrl+S: nothing", UWHotkeySite.GameUi,
                With(ModernHost(rightCtrl, UWAct.OptSave), UWHotkeyGate.Roaming), "-");
            HotkeyCase("modern roaming, F9: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.KeyTrack), UWHotkeyGate.Roaming), "-");

            FakeHotkeyPort noHud = ModernHost(none, UWAct.KeyTrack, UWAct.ToggleFont);

            noHud.Holding &= ~UWHotkeyGate.ModernHud;
            HotkeyCase("modern without its HUD: nothing on the game's site", UWHotkeySite.GameUi, noHud, "-");
            HotkeyCase("modern without its HUD: the font on the scheme's site", UWHotkeySite.Scheme, ModernHost(none, UWAct.ToggleFont), "ToggleFont");

            // ------------------------------------------------- The other sites

            FakeHotkeyPort scheme = ClassicHost(none, UWAct.ToggleScheme);

            HotkeyCase("F2 from the keyboard without Shift: no switch", UWHotkeySite.Scheme, scheme, "-");
            HotkeyCase("Shift+F2: the scheme switches", UWHotkeySite.Scheme, ClassicHost(UWHotkeyMods.Shift, UWAct.ToggleScheme), "SwitchScheme");
            scheme = ModernHost(none, UWAct.ToggleScheme);
            scheme.FromPad.Add(UWAct.ToggleScheme);
            HotkeyCase("the scheme's binding from the pad: switches without Shift", UWHotkeySite.Scheme, scheme, "SwitchScheme");
            HotkeyCase("Shift+F2 typing: the router switches (the lock silences the act)", UWHotkeySite.Scheme,
                With(ClassicHost(UWHotkeyMods.Shift, UWAct.ToggleScheme), UWHotkeyGate.Typing), "SwitchScheme");

            HotkeyCase("Tab: the help", UWHotkeySite.Help, ClassicHost(none, UWAct.ToggleHelp), "ToggleHelp");
            HotkeyCase("Alt+Tab: nothing", UWHotkeySite.Help, ClassicHost(UWHotkeyMods.Alt, UWAct.ToggleHelp), "-");
            HotkeyCase("Shift+Tab: nothing", UWHotkeySite.Help, ClassicHost(UWHotkeyMods.Shift, UWAct.ToggleHelp), "-");
            HotkeyCase("Ctrl+Tab: the help", UWHotkeySite.Help, ClassicHost(ctrl, UWAct.ToggleHelp), "ToggleHelp");
            HotkeyCase("Tab while typing: nothing", UWHotkeySite.Help, With(ClassicHost(none, UWAct.ToggleHelp), UWHotkeyGate.KeysLocked), "-");
            HotkeyCase("Tab where the modern panel holds the help: nothing", UWHotkeySite.Help,
                With(ModernHost(none, UWAct.ToggleHelp), UWHotkeyGate.PanelHoldsHelp), "-");
            HotkeyCase("Tab in Classic Wide (modern, no panel): the help", UWHotkeySite.Help, ModernHost(none, UWAct.ToggleHelp), "ToggleHelp");
            HotkeyCase("Tab under a setup panel: nothing", UWHotkeySite.Help, With(ClassicHost(none, UWAct.ToggleHelp), UWHotkeyGate.SetupPanel), "-");
            HotkeyCase("Tab under a cutscene: nothing", UWHotkeySite.Help, With(ClassicHost(none, UWAct.ToggleHelp), UWHotkeyGate.HelpCovered), "-");
            HotkeyCase("Tab while the help has the keys: nothing", UWHotkeySite.Help, With(ClassicHost(none, UWAct.ToggleHelp), UWHotkeyGate.HelpKeys), "-");

            HotkeyCase("modern Tab: the panel's Help tab", UWHotkeySite.ModernPanel, ModernHost(none, UWAct.ToggleHelp), "TogglePanelHelp");
            HotkeyCase("classic Tab: not the panel's", UWHotkeySite.ModernPanel, ClassicHost(none, UWAct.ToggleHelp), "-");
            HotkeyCase("modern Tab, menu open: nothing", UWHotkeySite.ModernPanel, With(ModernHost(none, UWAct.ToggleHelp), UWHotkeyGate.MenuOpen), "-");
            HotkeyCase("modern Tab over the map: nothing", UWHotkeySite.ModernPanel, With(ModernHost(none, UWAct.ToggleHelp), UWHotkeyGate.MapVisible), "-");
            HotkeyCase("modern Alt+Tab: nothing", UWHotkeySite.ModernPanel, ModernHost(UWHotkeyMods.Alt, UWAct.ToggleHelp), "-");

            HotkeyCase("N: noclip", UWHotkeySite.DebugKeys, ClassicHost(none, UWAct.ToggleSpectator), "ToggleNoclip");
            HotkeyCase("N in a screen menu: nothing", UWHotkeySite.DebugKeys, With(ClassicHost(none, UWAct.ToggleSpectator), UWHotkeyGate.ScreenMenu), "-");
            // The debug keys switched off (the Controls window, off by default): silent.
            HotkeyCase("N with the debug keys off: nothing", UWHotkeySite.DebugKeys, With(ClassicHost(none, UWAct.ToggleSpectator), UWHotkeyGate.DebugKeysOff), "-");
            HotkeyCase("Shift+F1 with the debug keys off: nothing", UWHotkeySite.DebugOverlay, With(ClassicHost(none, UWAct.ToggleOverlay), UWHotkeyGate.DebugKeysOff), "-");
            HotkeyCase("Page Down outside noclip: nothing", UWHotkeySite.DebugKeys, ClassicHost(none, UWAct.NextLevel), "-");
            HotkeyCase("Page Down in noclip: the next level", UWHotkeySite.DebugKeys, With(ClassicHost(none, UWAct.NextLevel), UWHotkeyGate.Noclip), "NextLevel");
            HotkeyCase("Page Down and Up in noclip: the next only", UWHotkeySite.DebugKeys,
                With(ClassicHost(none, UWAct.NextLevel, UWAct.PrevLevel), UWHotkeyGate.Noclip), "NextLevel");
            HotkeyCase("Page Up in noclip: the previous level", UWHotkeySite.DebugKeys, With(ClassicHost(none, UWAct.PrevLevel), UWHotkeyGate.Noclip), "PreviousLevel");
            HotkeyCase("F11 without the lighting: nothing", UWHotkeySite.DebugKeys, ClassicHost(none, UWAct.ToggleBrightness), "-");
            HotkeyCase("F11: the brightness", UWHotkeySite.DebugKeys, With(ClassicHost(none, UWAct.ToggleBrightness), UWHotkeyGate.Lighting), "ToggleBrightness");
            HotkeyCase("F11 in a screen menu: nothing", UWHotkeySite.DebugKeys,
                With(ClassicHost(none, UWAct.ToggleBrightness), UWHotkeyGate.Lighting | UWHotkeyGate.ScreenMenu), "-");
            HotkeyCase("Shift+F12: the shader globals", UWHotkeySite.DebugKeys, ClassicHost(none, UWAct.DumpShaderGlobals), "DumpShaderGlobals");
            HotkeyCase("Shift+F11: the forced cast", UWHotkeySite.DebugKeys, ClassicHost(none, UWAct.ForceCast), "ForceCast");
            HotkeyCase("Shift+F11 in a screen menu: nothing", UWHotkeySite.DebugKeys, With(ClassicHost(none, UWAct.ForceCast), UWHotkeyGate.ScreenMenu), "-");

            // Wave 2b: F11's plain binding fires with Shift+F11 too - only the forced cast then.
            HotkeyCase("Shift+F11 (F11's binding pressed with it): the forced cast only", UWHotkeySite.DebugKeys,
                With(ClassicHost(UWHotkeyMods.Shift, UWAct.ToggleBrightness, UWAct.ForceCast), UWHotkeyGate.Lighting), "ForceCast");
            HotkeyCase("F11 with Ctrl: the brightness", UWHotkeySite.DebugKeys,
                With(ClassicHost(ctrl, UWAct.ToggleBrightness), UWHotkeyGate.Lighting), "ToggleBrightness");
            HotkeyCase("N, F11, Shift+F12 at once: in the old order", UWHotkeySite.DebugKeys,
                With(ClassicHost(none, UWAct.DumpShaderGlobals, UWAct.ToggleBrightness, UWAct.ToggleSpectator), UWHotkeyGate.Lighting),
                "ToggleNoclip, ToggleBrightness, DumpShaderGlobals");

            HotkeyCase("Shift+F1: the debug panel", UWHotkeySite.DebugOverlay, ClassicHost(none, UWAct.ToggleOverlay), "ToggleOverlay");

            FakeHotkeyPort tools = ClassicHost(UWHotkeyMods.Shift);

            tools.RawF7 = true;
            HotkeyCase("Shift+F7: the jump", UWHotkeySite.DebugTools, tools, "ToggleDebugJump");
            tools = ClassicHost(none);
            tools.RawF7 = true;
            HotkeyCase("F7 alone: not the tools'", UWHotkeySite.DebugTools, tools, "-");
            tools = ClassicHost(UWHotkeyMods.Shift);
            tools.RawF7 = true;
            tools.RawF10 = true;
            HotkeyCase("Shift+F7 and Shift+F10: both", UWHotkeySite.DebugTools, tools, "ToggleDebugJump, ToggleDebugSearch");
            tools = With(ClassicHost(UWHotkeyMods.Shift), UWHotkeyGate.OtherTyping);
            tools.RawF10 = true;
            HotkeyCase("Shift+F10 while typing elsewhere: nothing", UWHotkeySite.DebugTools, tools, "-");

            // ------------------------------------------------- The wait for a key

            // The Controls window waits for a key or a button, or the wait ended this frame: the press is
            // the wait's, no site routes it (F1 closed the modern game menu with the window).
            UWHotkeyGate wait = UWHotkeyGate.Rebinding;

            HotkeyCase("the wait, modern menu open, F1: nothing", UWHotkeySite.GameUi,
                With(ModernHost(none, UWAct.KeyOptions), UWHotkeyGate.MenuOpen | wait), "-");
            HotkeyCase("the wait, modern back to the menu: nothing", UWHotkeySite.GameUi,
                BackTo(With(ModernHost(none), UWHotkeyGate.MenuOpen | wait), 0, UWInputLayer.ModernMenu), "-");
            HotkeyCase("the wait, classic F2: nothing", UWHotkeySite.GameUi, With(ClassicHost(none, UWAct.KeyTalk), wait), "-");
            HotkeyCase("the wait, F: nothing", UWHotkeySite.Scheme, With(ClassicHost(none, UWAct.ToggleFont), wait), "-");
            HotkeyCase("the wait, Shift+F2: nothing", UWHotkeySite.Scheme, With(ClassicHost(UWHotkeyMods.Shift, UWAct.ToggleScheme), wait), "-");
            HotkeyCase("the wait, Tab: nothing", UWHotkeySite.Help, With(ClassicHost(none, UWAct.ToggleHelp), wait), "-");
            HotkeyCase("the wait, N: nothing", UWHotkeySite.DebugKeys,
                With(ClassicHost(none, UWAct.ToggleSpectator), wait), "-");
            HotkeyCase("the wait, Shift+F1: nothing", UWHotkeySite.DebugOverlay, With(ClassicHost(none, UWAct.ToggleOverlay), wait), "-");
            tools = With(ClassicHost(UWHotkeyMods.Shift), wait);
            tools.RawF7 = true;
            HotkeyCase("the wait, Shift+F7: nothing", UWHotkeySite.DebugTools, tools, "-");

            // ------------------------------------------------- The shortcut modifier

            // While the scheme's shortcut modifier is held, the other acts on the shortcuts' keys are
            // silent (UWControls switches them off): the modern right Ctrl, the classic Ctrl; the modern
            // left Ctrl is no modifier (it sinks).
            Check.Str("the shortcut modifier, both schemes", UWHotkeys.DescribeShortcutModifier(),
                "classic: Ctrl silences the other acts on the keys of OptSave, OptRestore, OptMusic, OptSound, OptDetail, OptQuit\n"
                + "modern: RightCtrl silences the other acts on the keys of OptSave, OptRestore, OptMusic, OptSound, OptDetail, OptQuit\n");
            Check.Bool("modern: the right Ctrl is the modifier", UWHotkeys.IsShortcutModifierHeld(true, rightCtrl), true);
            Check.Bool("modern: the left Ctrl is not (it sinks)", UWHotkeys.IsShortcutModifierHeld(true, ctrl), false);
            Check.Bool("modern: the right Ctrl with Shift is held as well", UWHotkeys.IsShortcutModifierHeld(true, rightCtrl | UWHotkeyMods.Shift), true);
            Check.Bool("classic: the left Ctrl is the modifier", UWHotkeys.IsShortcutModifierHeld(false, ctrl), true);
            Check.Bool("classic: the right Ctrl too", UWHotkeys.IsShortcutModifierHeld(false, rightCtrl), true);
            Check.Bool("classic: no Ctrl, no modifier", UWHotkeys.IsShortcutModifierHeld(false, UWHotkeyMods.Shift | UWHotkeyMods.Alt), false);

            foreach (UWHotkeyGroup group in UWHotkeys.Groups)
            {
                if ((group.Refuses & UWHotkeyGate.Rebinding) == 0)
                    Check.Fail("every group refuses the wait for a key: " + group.Name, group.Refuses.ToString());
            }
        }
    }
}
