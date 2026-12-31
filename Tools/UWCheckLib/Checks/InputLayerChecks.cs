using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE INPUT LAYERS, RECORDED. Per situation - each window, the help, the map, the conversation, the cutscene, the letter
    /// grid, the count prompt, the split box, the modern game menu, the setup bar, the layout editor, the debug panel, typing,
    /// the bags - who takes Escape, the pad's Start and the pad's B, whom a pad press belongs to besides, and what the keyboard
    /// does. The expected strings were written from each window's own test of the others, not from the table, which is pinned
    /// (Pins/input-layers.txt).
    /// Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const UWPadPress PadA = UWPadPress.Button | UWPadPress.Click;

        private const UWPadPress PadX = UWPadPress.Button | UWPadPress.Context;

        /// <summary>LB, RB, B, the d-pad...: a button, not the prompts' A or X.</summary>
        private const UWPadPress PadOther = UWPadPress.Button;

        /// <summary>RT or LT: a button, the second binding of PadClick or PadContext.</summary>
        private const UWPadPress PadTrigger = UWPadPress.Button | UWPadPress.Triggers;

        /// <summary>B by default: the PadBack act, its button on the pad, and B's place.</summary>
        private const UWBackKey PadB = UWBackKey.PadBack | UWBackKey.PadEast | UWBackKey.PadButton;

        /// <summary>PadBack bound to another button (say LB): B's place is not pressed.</summary>
        private const UWBackKey PadRebound = UWBackKey.PadBack | UWBackKey.PadButton;

        private static UWInputLayers LayersUp(params UWInputLayer[] up)
        {
            UWInputLayers layers = new UWInputLayers();

            foreach (UWInputLayer layer in up)
                layers.Join(layer, () => true);

            return layers;
        }

        /// <summary>One situation: the taker of Escape, Start and B with these layers up, "-" for none.</summary>
        private static void LayerCase(string name, string escape, string start, string padB, params UWInputLayer[] up)
        {
            // The typing lock silences the Menu act, which Escape and Start are too.
            UWBackKey menu = LayersUp(up).LocksKeys ? UWBackKey.None : UWBackKey.Menu;

            Check.Str(name + ": Escape", BackTaker(UWBackKey.Escape | menu, up), escape);
            Check.Str(name + ": Start", BackTaker(menu, up), start);
            Check.Str(name + ": pad B", BackTaker(PadB, up), padB);
        }

        private static string BackTaker(UWBackKey keys, params UWInputLayer[] up)
        {
            UWInputLayers layers = LayersUp(up);

            layers.Begin(keys, UWPadPress.None);

            foreach (UWInputLayerRow row in UWInputLayerTable.Rows)
            {
                if (layers.Takes(row.Layer))
                    return row.Layer.ToString();
            }

            return "-";
        }

        /// <summary>A pad press with these layers up: whether the pad's pointer clicks with it.</summary>
        private static void PadCase(string name, bool pointerClicks, UWPadPress presses, UWBackKey back, params UWInputLayer[] up)
        {
            UWInputLayers layers = LayersUp(up);

            layers.Begin(back, presses);
            Check.Bool("pad press, the pointer clicks: " + name, layers.PointerClicks, pointerClicks);
        }

        /// <summary>What the keyboard does as three letters: L locks the game's keys, H holds the letters, T types text (the letter
        /// grid); '-' for no.</summary>
        private static void KeysCase(string name, string expected, params UWInputLayer[] up)
        {
            UWInputLayers layers = LayersUp(up);

            Check.Str("keys: " + name, (layers.LocksKeys ? "L" : "-") + (layers.HoldsLetters ? "H" : "-") + (layers.TypesText ? "T" : "-"), expected);
        }

        private static void CheckInputLayers(CheckContext context)
        {
            Check.Group("Input layers (UWInputLayers)");

            // ------------------------------------------------- The table, pinned

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int rowNumber = 0;

            foreach (string line in UWInputLayerTable.Describe().Split('\n'))
            {
                if (line.Length > 0)
                    now[string.Format("{0:00}", rowNumber++)] = line;
            }

            ComparePins(context, "input-layers.txt", "input layers", now, key => "rows");
            Check.Int("every layer has a row", UWInputLayerTable.Rows.Count, System.Enum.GetValues(typeof(UWInputLayer)).Length);

            for (int at = 0; at < UWInputLayerTable.Rows.Count; at++)
            {
                UWInputLayerRow row = UWInputLayerTable.Rows[at];

                if ((int)row.Layer != at)
                    Check.Fail("the rows in the layers' order: " + row.Layer, "row " + at);

                if (row.Keys >= UWLayerKeys.Held && row.Keeps != UWBackKey.All)
                    Check.Fail("a layer that holds the keys keeps the back press: " + row.Layer, row.Keeps.ToString());
            }

            // ------------------------------------------------- Before the game

            LayerCase("main menu, its buttons", "-", "-", "-", UWInputLayer.ScreenMenu);
            LayerCase("main menu, the save list", "MainMenuSaves", "-", "MainMenuSaves", UWInputLayer.ScreenMenu, UWInputLayer.MainMenuSaves);
            LayerCase("main menu, the save list under the setup bar's keys", "SetupKeyNav", "-", "-",
                UWInputLayer.ScreenMenu, UWInputLayer.MainMenuSaves, UWInputLayer.SetupBar, UWInputLayer.SetupKeyNav);
            // The effects window is a window of the bar: SetupWindow is up with it.
            LayerCase("main menu, the setup bar's effects window", "SetupEffects", "SetupEffects", "SetupEffects",
                UWInputLayer.ScreenMenu, UWInputLayer.MainMenuSaves, UWInputLayer.SetupEffects, UWInputLayer.SetupWindow, UWInputLayer.SetupBar);
            LayerCase("first run, the folder path typed", "KitText", "-", "-",
                UWInputLayer.KitText, UWInputLayer.SetupWindow, UWInputLayer.SetupBar);
            LayerCase("creation, a choice", "CharacterCreation", "-", "CharacterCreation", UWInputLayer.CharacterCreation);
            LayerCase("creation, the name typed with the letter grid", "CharacterName", "-", "LetterGrid",
                UWInputLayer.CharacterCreation, UWInputLayer.CharacterName, UWInputLayer.LetterGrid);
            LayerCase("the intro, a cutscene", "Cutscene", "-", "Cutscene", UWInputLayer.Cutscene, UWInputLayer.ModernPlay);

            // ------------------------------------------------- The modern scheme

            LayerCase("modern, nothing open", "ModernPlay", "ModernPlay", "-", UWInputLayer.ModernPlay);
            LayerCase("modern, the bags open or a spell waiting", "ModernChain", "ModernChain", "ModernChain",
                UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the game menu", "ModernMenu", "ModernMenu", "ModernMenu", UWInputLayer.ModernMenu, UWInputLayer.ModernPlay);
            LayerCase("modern, the game menu over the bags", "ModernMenu", "ModernMenu", "ModernMenu",
                UWInputLayer.ModernMenu, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the big map", "ModernMap", "ModernMap", "ModernMap", UWInputLayer.ModernMap, UWInputLayer.ModernPlay);
            LayerCase("modern, the big map over the bags", "ModernMap", "ModernMap", "ModernMap",
                UWInputLayer.ModernMap, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, a map note typed with the letter grid", "MapNote", "-", "LetterGrid",
                UWInputLayer.ModernMap, UWInputLayer.MapNote, UWInputLayer.LetterGrid, UWInputLayer.ModernPlay);
            LayerCase("modern, the save name typed in the game menu (its field; the page leaves with it)", "KitText", "-", "-",
                UWInputLayer.ModernMenu, UWInputLayer.ModernSaveName, UWInputLayer.KitText, UWInputLayer.ModernPlay);
            LayerCase("modern, the save name's page, its field let go", "ModernSaveName", "-", "-",
                UWInputLayer.ModernMenu, UWInputLayer.ModernSaveName, UWInputLayer.ModernPlay);
            LayerCase("modern, the save name typed with the setup bar's keys on", "KitText", "-", "-",
                UWInputLayer.ModernMenu, UWInputLayer.ModernSaveName, UWInputLayer.KitText, UWInputLayer.SetupBar, UWInputLayer.SetupKeyNav);
            LayerCase("modern, the game menu with the setup bar's keys", "SetupKeyNav", "ModernMenu", "ModernMenu",
                UWInputLayer.ModernMenu, UWInputLayer.SetupBar, UWInputLayer.SetupKeyNav);
            LayerCase("modern, a setup window over the game menu", "ModernMenu", "ModernMenu", "ModernMenu",
                UWInputLayer.ModernMenu, UWInputLayer.SetupWindow, UWInputLayer.SetupBar);
            LayerCase("modern, the effects window over the game menu", "SetupEffects", "SetupEffects", "SetupEffects",
                UWInputLayer.ModernMenu, UWInputLayer.SetupEffects, UWInputLayer.SetupWindow, UWInputLayer.SetupBar);
            LayerCase("modern, the layout editor's question", "LayoutAsk", "ModernMenu", "ModernMenu",
                UWInputLayer.ModernMenu, UWInputLayer.LayoutAsk);
            LayerCase("modern, the bags' menu", "BagMenu", "-", "BagMenu", UWInputLayer.BagMenu, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the split box", "BagSplit", "-", "BagSplit", UWInputLayer.BagSplit, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the yes/no box", "ModernQuestion", "-", "-", UWInputLayer.ModernQuestion, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, a mantra with the letter grid", "Mantra", "-", "LetterGrid",
                UWInputLayer.Mantra, UWInputLayer.LetterGrid, UWInputLayer.ModernPlay);
            LayerCase("modern, the roaming view", "RoamingSight", "-", "-", UWInputLayer.RoamingSight, UWInputLayer.ModernPlay);
            LayerCase("modern, a conversation with the bags open", "-", "-", "-",
                UWInputLayer.Conversation, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, a conversation's typed answer with the letter grid", "ConversationAnswer", "-", "LetterGrid",
                UWInputLayer.Conversation, UWInputLayer.ConversationAnswer, UWInputLayer.LetterGrid, UWInputLayer.ModernPlay);
            LayerCase("modern, the help's notes typed in the panel", "KitText", "-", "-",
                UWInputLayer.KitText, UWInputLayer.Help, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the help's reading mode", "Help", "-", "-", UWInputLayer.Help, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the debug tools with a field typed (the field goes with the tab)", "DebugTools", "-", "-",
                UWInputLayer.DebugTools, UWInputLayer.KitText, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the debug tools, no field typed, the bags open", "DebugTools", "-", "ModernChain",
                UWInputLayer.DebugTools, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, the instrument", "Instrument", "-", "-", UWInputLayer.Instrument, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, a cutscene over the bags", "Cutscene", "-", "Cutscene",
                UWInputLayer.Cutscene, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("a cutscene with the debug tools open (the panel is drawn over it)", "DebugTools", "-", "Cutscene",
                UWInputLayer.Cutscene, UWInputLayer.DebugTools);

            // Any key pages a long text or hides a window picture: it does not also open the game menu or close the bags.
            LayerCase("modern, a long text waits, the bags open", "Paging", "Paging", "Paging",
                UWInputLayer.Paging, UWInputLayer.ModernChain, UWInputLayer.ModernPlay);
            LayerCase("modern, a window picture", "WindowPicture", "WindowPicture", "WindowPicture",
                UWInputLayer.WindowPicture, UWInputLayer.ModernPlay);

            // The Controls window's wait has the press: B or Start become the binding without closing the menu.
            LayerCase("modern, the Controls window waits over the game menu", "Rebind", "Rebind", "Rebind",
                UWInputLayer.Rebind, UWInputLayer.ModernMenu, UWInputLayer.SetupWindow, UWInputLayer.SetupBar, UWInputLayer.SetupKeyNav);

            // ------------------------------------------------- The classic scheme

            LayerCase("classic, nothing open", "-", "-", "-");
            LayerCase("classic, the options", "ClassicOptions", "-", "-", UWInputLayer.ClassicOptions);
            LayerCase("classic, the map", "ClassicMap", "-", "-", UWInputLayer.ClassicMap);
            LayerCase("classic, a note on the map", "MapNote", "-", "-", UWInputLayer.ClassicMap, UWInputLayer.MapNote);
            LayerCase("classic, the options with the setup bar's keys", "SetupKeyNav", "-", "-",
                UWInputLayer.ClassicOptions, UWInputLayer.SetupBar, UWInputLayer.SetupKeyNav);
            LayerCase("classic, the options under a setup window", "-", "-", "-",
                UWInputLayer.ClassicOptions, UWInputLayer.SetupWindow, UWInputLayer.SetupBar);
            LayerCase("classic, a save name typed with the letter grid", "ClassicSaveName", "-", "LetterGrid",
                UWInputLayer.ClassicOptions, UWInputLayer.ClassicSaveName, UWInputLayer.LetterGrid);
            LayerCase("classic, the effects window over the options with the bar's keys", "SetupEffects", "SetupEffects", "SetupEffects",
                UWInputLayer.ClassicOptions, UWInputLayer.SetupEffects, UWInputLayer.SetupWindow, UWInputLayer.SetupBar, UWInputLayer.SetupKeyNav);
            LayerCase("classic, the help's notes typed with the options open", "KitText", "-", "-",
                UWInputLayer.KitText, UWInputLayer.Help, UWInputLayer.ClassicOptions);
            LayerCase("classic, the help's reading mode with the options open", "Help", "-", "-", UWInputLayer.Help, UWInputLayer.ClassicOptions);
            LayerCase("classic, the Controls window waits over the options", "Rebind", "Rebind", "Rebind",
                UWInputLayer.Rebind, UWInputLayer.ClassicOptions, UWInputLayer.SetupWindow, UWInputLayer.SetupBar);
            LayerCase("classic, a long text waits", "Paging", "Paging", "Paging", UWInputLayer.Paging);
            LayerCase("classic, a map note with the letter grid", "MapNote", "-", "LetterGrid", UWInputLayer.MapNote, UWInputLayer.LetterGrid);
            LayerCase("classic, the count prompt", "CountPrompt", "-", "CountPrompt", UWInputLayer.CountPrompt);
            LayerCase("classic, the yes/no question", "YesNo", "-", "YesNo", UWInputLayer.YesNo);
            LayerCase("classic, a mantra with the letter grid", "Mantra", "-", "LetterGrid", UWInputLayer.Mantra, UWInputLayer.LetterGrid);
            LayerCase("classic, a conversation's typed answer", "ConversationAnswer", "-", "-",
                UWInputLayer.Conversation, UWInputLayer.ConversationAnswer);
            LayerCase("classic, the typed answer while the help's notes are typed", "KitText", "-", "-",
                UWInputLayer.Conversation, UWInputLayer.ConversationAnswer, UWInputLayer.KitText, UWInputLayer.Help);
            LayerCase("classic, the typed answer under the count prompt", "CountPrompt", "-", "CountPrompt",
                UWInputLayer.Conversation, UWInputLayer.ConversationAnswer, UWInputLayer.CountPrompt);
            LayerCase("classic, the instrument", "Instrument", "-", "-", UWInputLayer.Instrument);
            LayerCase("classic, the debug tools over the options", "DebugTools", "-", "-", UWInputLayer.DebugTools, UWInputLayer.ClassicOptions);

            // ------------------------------------------------- PadBack on another button

            // The prompts, the split box and the screens follow the binding; the letter grid keeps B by its place.
            Check.Str("rebound: the count prompt takes the new button", BackTaker(PadRebound, UWInputLayer.CountPrompt), "CountPrompt");
            Check.Str("rebound: the count prompt leaves B", BackTaker(UWBackKey.PadEast, UWInputLayer.CountPrompt), "-");
            Check.Str("rebound: the main menu's save list takes the new button",
                BackTaker(PadRebound, UWInputLayer.MainMenuSaves, UWInputLayer.ScreenMenu), "MainMenuSaves");
            Check.Str("rebound: the letter grid keeps B",
                BackTaker(UWBackKey.PadEast, UWInputLayer.LetterGrid, UWInputLayer.MapNote, UWInputLayer.ModernMap), "LetterGrid");
            Check.Str("rebound: the new button under the letter grid closes no map",
                BackTaker(PadRebound, UWInputLayer.LetterGrid, UWInputLayer.ModernMap), "-");
            Check.Str("rebound: the new button closes the effects window, not the game menu under it",
                BackTaker(PadRebound, UWInputLayer.SetupEffects, UWInputLayer.ModernMenu), "SetupEffects");
            Check.Str("rebound: B by its place alone leaves the game menu", BackTaker(UWBackKey.PadEast, UWInputLayer.ModernMenu), "-");
            Check.Str("rebound: the new button closes the bags", BackTaker(PadRebound, UWInputLayer.ModernChain, UWInputLayer.ModernPlay), "ModernChain");

            // ------------------------------------------------- The pad's press

            PadCase("nothing waits, A", true, PadA, UWBackKey.None);
            PadCase("nothing waits, X", true, PadX, UWBackKey.None);
            PadCase("the Controls window waits, X", false, PadX, UWBackKey.None, UWInputLayer.Rebind, UWInputLayer.SetupWindow);
            PadCase("the Controls window waits, A", false, PadA, UWBackKey.None, UWInputLayer.Rebind, UWInputLayer.SetupWindow);
            PadCase("the Controls window, X", true, PadX, UWBackKey.None, UWInputLayer.SetupWindow);
            PadCase("a window picture, A", false, PadA, UWBackKey.None, UWInputLayer.WindowPicture);
            PadCase("a window picture, RT", false, PadTrigger, UWBackKey.None, UWInputLayer.WindowPicture);
            PadCase("a long text, X", false, PadX, UWBackKey.None, UWInputLayer.Paging);
            PadCase("a long text, LB", false, PadOther, UWBackKey.None, UWInputLayer.Paging);
            PadCase("a conversation's [MORE], A", false, PadA, UWBackKey.None, UWInputLayer.ConversationMore, UWInputLayer.Conversation);
            PadCase("a conversation's end, A", false, PadA, UWBackKey.None, UWInputLayer.ConversationEnd, UWInputLayer.Conversation);
            PadCase("a conversation's answers, A", true, PadA, UWBackKey.None, UWInputLayer.Conversation);
            PadCase("the count prompt, A", false, PadA, UWBackKey.None, UWInputLayer.CountPrompt);
            PadCase("the count prompt, X", false, PadX, UWBackKey.None, UWInputLayer.CountPrompt);
            PadCase("the count prompt, RT", false, PadTrigger, UWBackKey.None, UWInputLayer.CountPrompt);
            PadCase("the count prompt, LB", true, PadOther, UWBackKey.None, UWInputLayer.CountPrompt);
            PadCase("the count prompt, B", false, PadOther, PadB, UWInputLayer.CountPrompt);
            PadCase("the yes/no question, A", false, PadA, UWBackKey.None, UWInputLayer.YesNo);
            PadCase("the yes/no question, X", true, PadX, UWBackKey.None, UWInputLayer.YesNo);
            PadCase("the yes/no question, B", false, PadOther, PadB, UWInputLayer.YesNo);
            PadCase("the modern box, A: the pointer's click on it", true, PadA, UWBackKey.None, UWInputLayer.ModernQuestion);
            PadCase("the split box, A", false, PadA, UWBackKey.None, UWInputLayer.BagSplit);
            PadCase("the split box, X", true, PadX, UWBackKey.None, UWInputLayer.BagSplit);
            PadCase("the split box, RT", true, PadTrigger, UWBackKey.None, UWInputLayer.BagSplit);
            PadCase("the split box, B", false, PadOther, PadB, UWInputLayer.BagSplit);

            // ------------------------------------------------- The keyboard

            KeysCase("nothing typed", "---");
            KeysCase("the character's name", "LHT", UWInputLayer.CharacterName);
            KeysCase("a map note", "LHT", UWInputLayer.MapNote);
            KeysCase("a save name in the classic options", "LHT", UWInputLayer.ClassicSaveName);
            KeysCase("a save name in the modern menu", "LHT", UWInputLayer.ModernSaveName);
            KeysCase("a conversation's answer", "LHT", UWInputLayer.ConversationAnswer);
            KeysCase("a mantra", "LHT", UWInputLayer.Mantra);
            KeysCase("a text field on the kit", "LH-", UWInputLayer.KitText);
            KeysCase("the instrument", "LH-", UWInputLayer.Instrument);
            KeysCase("the help", "LH-", UWInputLayer.Help);
            KeysCase("the count prompt", "LH-", UWInputLayer.CountPrompt);
            KeysCase("the yes/no question", "LH-", UWInputLayer.YesNo);
            KeysCase("the modern box", "LH-", UWInputLayer.ModernQuestion);
            KeysCase("the split box", "LH-", UWInputLayer.BagSplit);
            KeysCase("the bags' menu", "LH-", UWInputLayer.BagMenu);
            KeysCase("the debug tools", "L--", UWInputLayer.DebugTools);
            KeysCase("the debug tools and a map note", "LHT", UWInputLayer.DebugTools, UWInputLayer.MapNote);
            KeysCase("the windows that lock nothing", "---", UWInputLayer.ModernMenu, UWInputLayer.ModernMap, UWInputLayer.ClassicOptions,
                UWInputLayer.Conversation, UWInputLayer.Paging, UWInputLayer.WindowPicture, UWInputLayer.RoamingSight, UWInputLayer.LetterGrid);

            // ------------------------------------------------- One press, one taker

            bool bagsOpen = true;
            bool mapOpen = false;
            UWInputLayers live = new UWInputLayers();

            live.Join(UWInputLayer.ModernChain, () => bagsOpen);
            live.Join(UWInputLayer.ModernPlay, () => true);
            live.Join(UWInputLayer.MapNote, () => mapOpen);
            live.Join(UWInputLayer.MapNote, () => false);

            live.Begin(UWBackKey.Escape | UWBackKey.Menu, UWPadPress.None);
            bagsOpen = false;
            Check.Bool("the taker is the frame's: the bags that closed with the press still have it", live.Takes(UWInputLayer.ModernChain), true);
            Check.Bool("the press that closed the bags opens no menu", live.Takes(UWInputLayer.ModernPlay), false);
            Check.Bool("the press by its key: not by the pad", live.Takes(UWInputLayer.ModernChain, UWBackKey.PadBack), false);

            live.Begin(UWBackKey.None, UWPadPress.None);
            Check.Bool("the next frame without a press: nobody", live.Takes(UWInputLayer.ModernChain), false);
            Check.Bool("the keys are asked live: not locked", live.LocksKeys, false);
            mapOpen = true;
            Check.Bool("the keys are asked live: locked as the note begins", live.LocksKeys, true);
        }
    }
}
