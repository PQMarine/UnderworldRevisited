#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>The inputs of a back press.</summary>
    [Flags]
    public enum UWBackKey
    {
        None = 0,

        /// <summary>The Escape key itself (not rebindable; the text entries, the windows, the cutscene).</summary>
        Escape = 1,

        /// <summary>The Menu act - Escape and the pad's Start by default, silent while typing (the modern scheme's map, chain
        /// and game menu).</summary>
        Menu = 2,

        /// <summary>The PadBack act - the pad's B by default.</summary>
        PadBack = 4,

        /// <summary>The pad's B read by its place: the letter grid, whose keys are the pad's by place (its hint line names
        /// them so).</summary>
        PadEast = 8,

        /// <summary>The PadBack binding's button read on the pad itself (the screens before the game, the prompts and the split
        /// box) - a rebind reaches it, and it works where the player's actions are off or not there.</summary>
        PadButton = 16,

        /// <summary>Every back key: what "any key" takes, and what a window keeps from those under it.</summary>
        All = Escape | Menu | PadBack | PadEast | PadButton
    }

    /// <summary>What a layer does to the keyboard while it is up.</summary>
    public enum UWLayerKeys
    {
        /// <summary>Nothing: the game's keys go on.</summary>
        Free,

        /// <summary>The game's keys are silent, the letters are nobody's text (the debug tools' tab).</summary>
        Locked,

        /// <summary>The layer holds the keys as typing does: the help, the instrument, a count, a question, the bags' menu.
        /// </summary>
        Held,

        /// <summary>Text is typed: the gamepad's letter grid comes up for it.</summary>
        Text
    }

    /// <summary>
    /// WHAT CAN HAVE THE INPUT, TOPMOST FIRST. A press goes down this list and is the first's that is up and takes it. What
    /// each one takes is its row (UWInputLayerTable).
    /// </summary>
    public enum UWInputLayer
    {
        /// <summary>The Controls window waits for a key or a button. It reads the press itself; the layer keeps it from
        /// everything below, also in the frame the wait ended.</summary>
        Rebind,

        /// <summary>The debug panel's tools tab. The panel is drawn over everything.</summary>
        DebugTools,

        /// <summary>A sequence plays, or one ended in this very frame.</summary>
        Cutscene,

        /// <summary>The setup bar's Remastered effects window, over the game menu and the classic options.</summary>
        SetupEffects,

        /// <summary>The pad's letter grid: its B deletes.</summary>
        LetterGrid,

        /// <summary>A text field of the windows on the kit, or the help's notes.</summary>
        KitText,

        /// <summary>The setup bar's keyboard navigation.</summary>
        SetupKeyNav,

        /// <summary>The help has the keyboard: the manual is read, or its notes are typed (KitText then takes Escape).</summary>
        Help,

        /// <summary>The character's name.</summary>
        CharacterName,

        /// <summary>The character creation's other stages.</summary>
        CharacterCreation,

        /// <summary>A note on the map.</summary>
        MapNote,

        /// <summary>A save game's name in the classic options.</summary>
        ClassicSaveName,

        /// <summary>The instrument is played.</summary>
        Instrument,

        /// <summary>"Move how many?", on the scroll or in the modern trade.</summary>
        CountPrompt,

        /// <summary>A mantra is typed.</summary>
        Mantra,

        /// <summary>The modern scheme's box with a yes/no question.</summary>
        ModernQuestion,

        /// <summary>A yes/no question on the scroll.</summary>
        YesNo,

        /// <summary>The modern bags' menu.</summary>
        BagMenu,

        /// <summary>The modern bags' split box.</summary>
        BagSplit,

        /// <summary>A save game's name in the modern game menu. Its kit field takes Escape first; the page has it when the
        /// field was let go.</summary>
        ModernSaveName,

        /// <summary>A conversation's typed answer: any other typing goes before it.</summary>
        ConversationAnswer,

        /// <summary>The layout editor's save question.</summary>
        LayoutAsk,

        /// <summary>The view roams (Roaming Sight, a trap's view).</summary>
        RoamingSight,

        /// <summary>A long text waits for its next page: any press pages. The paging reads the press itself.</summary>
        Paging,

        /// <summary>A picture lies over the view: any press hides it. The world's input reads the press itself.</summary>
        WindowPicture,

        /// <summary>A conversation's "[MORE]" waits for any press.</summary>
        ConversationMore,

        /// <summary>A finished conversation's last line waits for any press before it fades.</summary>
        ConversationEnd,

        /// <summary>A conversation is open: the game menu and the windows' chain wait.</summary>
        Conversation,

        /// <summary>The map in the classic scheme: Escape goes back to the game (ui/AUTOMAP.C, _input_addkey(KEY_ESC, 1, 2, newscr):
        /// uw1 line 103, uw2 line 87).</summary>
        ClassicMap,

        /// <summary>The big map in the modern scheme.</summary>
        ModernMap,

        /// <summary>The modern game menu is open, its layout editor included.</summary>
        ModernMenu,

        /// <summary>A window of the setup bar is open: the classic options and the main menu under it wait.</summary>
        SetupWindow,

        /// <summary>The classic options.</summary>
        ClassicOptions,

        /// <summary>The setup bar has the input, the mouse on it included: the main menu under it waits.</summary>
        SetupBar,

        /// <summary>The main menu's list of save games.</summary>
        MainMenuSaves,

        /// <summary>The main menu or the character creation is on the screen.</summary>
        ScreenMenu,

        /// <summary>The modern scheme has something to close: a waiting spell, the bags' use mode, the bags, the panels.
        /// </summary>
        ModernChain,

        /// <summary>The modern scheme in play, always at the bottom: Escape and Start open the game menu.</summary>
        ModernPlay
    }

    /// <summary>What one layer takes while it is up.</summary>
    public sealed class UWInputLayerRow
    {
        internal UWInputLayerRow(UWInputLayer layer, UWBackKey takes, UWBackKey keeps, UWLayerKeys keys, UWPadPress padPresses)
        {
            Layer = layer;
            Takes = takes;
            Keeps = keeps;
            Keys = keys;
            PadPresses = padPresses;
        }

        public UWInputLayer Layer { get; }

        /// <summary>The back keys it acts on.</summary>
        public UWBackKey Takes { get; }

        /// <summary>The back keys that go no further down, taken or not.</summary>
        public UWBackKey Keeps { get; }

        public UWLayerKeys Keys { get; }

        /// <summary>The pad's presses it takes, besides its back key: the pad's pointer clicks with none of them.</summary>
        public UWPadPress PadPresses { get; }
    }

    /// <summary>
    /// WHAT EACH LAYER TAKES, in the order of UWInputLayer. A window that holds the keys keeps every back key from those under
    /// it; one that lies beside (the debug tools, the setup bar's navigation, the layout editor's question) leaves the keys it
    /// does not take to them.
    /// </summary>
    public static class UWInputLayerTable
    {
        private const UWBackKey EscapeOrButton = UWBackKey.Escape | UWBackKey.PadButton;

        private const UWBackKey MenuOrBack = UWBackKey.Menu | UWBackKey.PadBack;

        private static readonly UWInputLayerRow[] s_rows =
        {
            // Any button, the frame that ended the wait included: the pointer would click on the row with the button just bound,
            // X leaving it empty again and A waiting anew.
            Window(UWInputLayer.Rebind, UWBackKey.All, UWLayerKeys.Free, UWPadPress.Button),
            Beside(UWInputLayer.DebugTools, UWBackKey.Escape, UWLayerKeys.Locked),

            // The pad's back button ends it as Escape does, so the second game's credits can be left with the gamepad.
            Window(UWInputLayer.Cutscene, EscapeOrButton),
            Beside(UWInputLayer.SetupEffects, EscapeOrButton | MenuOrBack),

            // The grid's own B by its place; the back button, wherever it is bound, closes nothing under the grid.
            new UWInputLayerRow(UWInputLayer.LetterGrid, UWBackKey.PadEast, UWBackKey.PadBack | UWBackKey.PadButton, UWLayerKeys.Free, UWPadPress.None),

            Window(UWInputLayer.KitText, UWBackKey.Escape, UWLayerKeys.Held),
            Beside(UWInputLayer.SetupKeyNav, UWBackKey.Escape),
            Window(UWInputLayer.Help, UWBackKey.Escape, UWLayerKeys.Held),
            Window(UWInputLayer.CharacterName, UWBackKey.Escape, UWLayerKeys.Text),
            Window(UWInputLayer.CharacterCreation, EscapeOrButton),
            Window(UWInputLayer.MapNote, UWBackKey.Escape, UWLayerKeys.Text),
            Window(UWInputLayer.ClassicSaveName, UWBackKey.Escape, UWLayerKeys.Text),
            Window(UWInputLayer.Instrument, UWBackKey.Escape, UWLayerKeys.Held),

            // A takes the count, X all, RT and LT one and all as the mouse's buttons there: the pointer would click with the
            // same RT once the prompt was over and put the count straight back.
            Window(UWInputLayer.CountPrompt, EscapeOrButton, UWLayerKeys.Held, UWPadPress.Click | UWPadPress.Context | UWPadPress.Triggers),
            Window(UWInputLayer.Mantra, UWBackKey.Escape, UWLayerKeys.Text),

            // The modern box is clicked with the pointer, the pad's too.
            Window(UWInputLayer.ModernQuestion, UWBackKey.Escape, UWLayerKeys.Held),
            Window(UWInputLayer.YesNo, EscapeOrButton, UWLayerKeys.Held, UWPadPress.Click),
            Window(UWInputLayer.BagMenu, UWBackKey.Escape | UWBackKey.PadBack, UWLayerKeys.Held),
            Window(UWInputLayer.BagSplit, EscapeOrButton, UWLayerKeys.Held, UWPadPress.Click),
            Window(UWInputLayer.ModernSaveName, UWBackKey.Escape, UWLayerKeys.Text),
            Window(UWInputLayer.ConversationAnswer, UWBackKey.Escape, UWLayerKeys.Text),
            Beside(UWInputLayer.LayoutAsk, UWBackKey.Escape),
            Window(UWInputLayer.RoamingSight, UWBackKey.Escape),
            Window(UWInputLayer.Paging, UWBackKey.All, UWLayerKeys.Free, UWPadPress.Button),
            Window(UWInputLayer.WindowPicture, UWBackKey.All, UWLayerKeys.Free, UWPadPress.Button),

            // The end waits after every Update: without its row the pointer would have clicked with the press already.
            Window(UWInputLayer.ConversationMore, UWBackKey.None, UWLayerKeys.Free, UWPadPress.Button),
            Window(UWInputLayer.ConversationEnd, UWBackKey.None, UWLayerKeys.Free, UWPadPress.Button),
            Window(UWInputLayer.Conversation, UWBackKey.None),
            Window(UWInputLayer.ClassicMap, UWBackKey.Escape),
            Window(UWInputLayer.ModernMap, MenuOrBack),
            Window(UWInputLayer.ModernMenu, MenuOrBack),
            Window(UWInputLayer.SetupWindow, UWBackKey.None),
            Beside(UWInputLayer.ClassicOptions, UWBackKey.Escape),
            Window(UWInputLayer.SetupBar, UWBackKey.None),
            Window(UWInputLayer.MainMenuSaves, EscapeOrButton),
            Window(UWInputLayer.ScreenMenu, UWBackKey.None),
            Beside(UWInputLayer.ModernChain, MenuOrBack),
            Beside(UWInputLayer.ModernPlay, UWBackKey.Menu)
        };

        public static IReadOnlyList<UWInputLayerRow> Rows => s_rows;

        /// <summary>A layer that keeps every back key from those under it.</summary>
        private static UWInputLayerRow Window(UWInputLayer layer, UWBackKey takes, UWLayerKeys keys = UWLayerKeys.Free,
            UWPadPress padPresses = UWPadPress.None)
        {
            return new UWInputLayerRow(layer, takes, UWBackKey.All, keys, padPresses);
        }

        /// <summary>A layer that leaves the back keys it does not take to those under it.</summary>
        private static UWInputLayerRow Beside(UWInputLayer layer, UWBackKey takes, UWLayerKeys keys = UWLayerKeys.Free)
        {
            return new UWInputLayerRow(layer, takes, takes, keys, UWPadPress.None);
        }

        /// <summary>The table as text, a row a line: the record the self-check pins.</summary>
        public static string Describe()
        {
            StringBuilder text = new StringBuilder();

            foreach (UWInputLayerRow row in s_rows)
            {
                text.Append(row.Layer).Append(" | takes ").Append(row.Takes).Append(" | keeps ").Append(row.Keeps)
                    .Append(" | keys ").Append(row.Keys).Append(" | pad ").Append(row.PadPresses).Append('\n');
            }

            return text.ToString();
        }
    }

    /// <summary>
    /// THE ONE LIST OF WHAT CAN HAVE THE INPUT, for both games. Every window joins its layer once and is asked whether it is up
    /// whenever that matters. NOT PUSHED AND POPPED: a pop forgotten when a game is loaded, or when the player's body with its
    /// interface is switched off, would leave the input shut.
    ///
    /// ONE PRESS, ONE TAKER: Escape, Start or the pad's B goes down the list and is the first's that is up and takes it; who has
    /// it is fixed as the frame begins (Begin), before any window has acted on the press. So a window that closes in the frame
    /// hands the press to nobody.
    /// </summary>
    public sealed class UWInputLayers
    {
        private readonly List<Func<bool>>[] _answers = new List<Func<bool>>[UWInputLayerTable.Rows.Count];

        private UWInputLayer? _taker;

        private UWBackKey _taken;

        private UWInputLayer? _padTaker;

        /// <summary>A window joins its layer: isUp is asked from now on. Several may join one layer (each game's map).</summary>
        public void Join(UWInputLayer layer, Func<bool> isUp)
        {
            (_answers[(int)layer] ??= new List<Func<bool>>()).Add(isUp);
        }

        /// <summary>Whether the layer is up now.</summary>
        public bool IsUp(UWInputLayer layer)
        {
            List<Func<bool>>? answers = _answers[(int)layer];

            if (answers == null)
                return false;

            foreach (Func<bool> isUp in answers)
            {
                if (isUp())
                    return true;
            }

            return false;
        }

        // ------------------------------------------------- The frame's press

        /// <summary>The frame begins: whose its back press and its pad press are.</summary>
        public void Begin(UWBackKey pressed, UWPadPress padPresses)
        {
            _taker = null;
            _taken = UWBackKey.None;
            _padTaker = null;

            if (pressed != UWBackKey.None)
                FindTaker(pressed);

            if (padPresses != UWPadPress.None)
                _padTaker = PadTaker(padPresses);
        }

        /// <summary>Whether this frame's back press is the layer's.</summary>
        public bool Takes(UWInputLayer layer)
        {
            return _taker == layer;
        }

        /// <summary>Whether this frame's back press is the layer's and came by one of keys (a window that reads the keyboard and
        /// the pad in different places).</summary>
        public bool Takes(UWInputLayer layer, UWBackKey keys)
        {
            return _taker == layer && (_taken & keys) != 0;
        }

        /// <summary>Whether the pad's pointer may click with this frame's press: no layer has it.</summary>
        public bool PointerClicks => _padTaker == null;

        private void FindTaker(UWBackKey pressed)
        {
            foreach (UWInputLayerRow row in UWInputLayerTable.Rows)
            {
                if ((pressed & (row.Takes | row.Keeps)) == 0 || !IsUp(row.Layer))
                    continue;

                if ((pressed & row.Takes) != 0)
                {
                    _taker = row.Layer;
                    _taken = pressed & row.Takes;

                    return;
                }

                pressed &= ~row.Keeps;

                if (pressed == UWBackKey.None)
                    return;
            }
        }

        /// <summary>The topmost layer that takes one of the pad's presses, or has them as its back press; null for none.</summary>
        private UWInputLayer? PadTaker(UWPadPress presses)
        {
            foreach (UWInputLayerRow row in UWInputLayerTable.Rows)
            {
                if (row.PadPresses != UWPadPress.None && ((presses & row.PadPresses) != 0 || Takes(row.Layer, UWBackKey.PadButton))
                    && IsUp(row.Layer))
                    return row.Layer;
            }

            return null;
        }

        // ------------------------------------------------- The keyboard

        /// <summary>The game's keys are silent: something types or holds the keys, or the debug tools' tab is open.</summary>
        public bool LocksKeys => IsAnyUp(UWLayerKeys.Locked);

        /// <summary>The letters belong to a text or to a window that holds the keys as typing does.</summary>
        public bool HoldsLetters => IsAnyUp(UWLayerKeys.Held);

        /// <summary>Any press pages a long text on or hides the picture over the view: it does nothing else.</summary>
        public bool IsAnyPressTaken => IsUp(UWInputLayer.Paging) || IsUp(UWInputLayer.WindowPicture);

        /// <summary>Text is typed: the gamepad's letter grid comes up for it.</summary>
        public bool TypesText => IsAnyUp(UWLayerKeys.Text);

        private bool IsAnyUp(UWLayerKeys least)
        {
            foreach (UWInputLayerRow row in UWInputLayerTable.Rows)
            {
                if (row.Keys >= least && IsUp(row.Layer))
                    return true;
            }

            return false;
        }
    }
}
