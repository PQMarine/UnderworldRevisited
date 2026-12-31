#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHO HAS THE INPUT NOW: the input
    /// contexts, one bit each, as a set - the world always at the bottom, and over it what the game is
    /// in. What each context does to the input is UWInputContexts' (one table instead of a
    /// hand-written lock list and blocking tests in UWControlScheme):
    ///
    ///   - World: the game in play; the bottom of every set.
    ///   - Conversation: a conversation runs - it halts the world but not the inventory, which the
    ///     trade needs (UWControlScheme.IsConversationOpen). Split from UiModal for that difference.
    ///   - UiModal: a modal hold of the interface (a menu, a window picture, a cutscene's hold), the
    ///     detached view (the remote camera) or an input hold (asleep) - world and inventory stop.
    ///   - TextEntry: text is typed somewhere, or something holds the keys as typing does (the
    ///     typing lock, UWInputLayers.LocksKeys) - the keyboard's actions fall silent.
    ///   - ScreenMenu: the main menu or the character creation (UWSceneObjects.IsScreenMenuOpen) - the
    ///     game's keys stay silent.
    ///   - Cutscene: a sequence plays, or one ended in this very frame (UWIntroPlayer.HoldsKeys).
    ///   - PadPointer: the pad's pointer has its buttons - the pad's
    ///     presses bound to its click and right button (PadClick, PadContext) are its own, the actions
    ///     they also trigger leave them alone (PadPointerTakes).
    ///     Beside the stack rather than in it: it says who has the pad's pointer buttons, not who is on
    ///     top, so it is not in Order.
    /// </summary>
    [System.Flags]
    public enum UWInputContext
    {
        None = 0,
        World = 1,
        Conversation = 2,
        UiModal = 4,
        TextEntry = 8,
        ScreenMenu = 16,
        Cutscene = 32,
        PadPointer = 64
    }

    /// <summary>
    /// What each input context does: which actions fall silent, what blocks the
    /// world and the inventory, which context lies on top, and the typing lock's three answers.
    /// </summary>
    public static class UWInputContexts
    {
        /// <summary>The contexts from the top down: the first one a set holds is its top.</summary>
        public static readonly UWInputContext[] Order =
        {
            UWInputContext.Cutscene, UWInputContext.ScreenMenu, UWInputContext.TextEntry, UWInputContext.UiModal,
            UWInputContext.Conversation, UWInputContext.World
        };

        /// <summary>The context on top of a set (World for an empty one).</summary>
        public static UWInputContext Top(UWInputContext set)
        {
            foreach (UWInputContext context in Order)
            {
                if ((set & context) != 0)
                    return context;
            }

            return UWInputContext.World;
        }

        /// <summary>The world's input pauses - look, movement, use (UWControlScheme.IsWorldInputBlocked):
        /// a modal hold or a conversation.</summary>
        public static bool BlocksWorld(UWInputContext set)
        {
            return (set & (UWInputContext.UiModal | UWInputContext.Conversation)) != 0;
        }

        /// <summary>The inventory's input pauses (UWControlScheme.IsInventoryInputBlocked): like the
        /// world, but not during a conversation, which trades.</summary>
        public static bool BlocksInventory(UWInputContext set)
        {
            return (set & UWInputContext.UiModal) != 0;
        }

        /// <summary>
        /// THE TYPING LOCK'S ACTIONS of the Player and Noclip maps: everything tied to the keyboard (during
        /// text input, for example while chanting a mantra, the special keys B, N, F and whatever else
        /// comes along are switched off); WalkSlow (Left Shift) and EasyModifier (Left Alt) as well (issue 4).
        /// Mouse, clicks and the gamepad's own actions remain, and Tab (ToggleHelp),
        /// whose two readers (UWHelpWindow, UWModernPanel) ask the lock themselves. The whole Debug map
        /// falls silent besides (SilencedWhileTyping).
        /// </summary>
        public static readonly UWAct[] TypingSilenced =
        {
            UWAct.Move, UWAct.ToggleScheme, UWAct.ToggleInventory, UWAct.HoverHeight, UWAct.Turn, UWAct.Strafe, UWAct.Jump,
            UWAct.LookDown, UWAct.LookReset, UWAct.LookUp, UWAct.ToggleMap, UWAct.ToggleFont, UWAct.KeyOptions, UWAct.KeyTalk,
            UWAct.KeyGet, UWAct.KeyLook, UWAct.KeyFight, UWAct.KeyUse, UWAct.KeyPanel, UWAct.KeyCast, UWAct.KeyTrack,
            UWAct.KeyCamp, UWAct.OptSave, UWAct.OptRestore, UWAct.OptMusic, UWAct.OptSound, UWAct.OptDetail, UWAct.OptQuit,
            UWAct.EasyForward, UWAct.EasyWalkForward, UWAct.EasyBack, UWAct.EasyTurnLeft, UWAct.EasyTurnRight,
            UWAct.ModernUse, UWAct.ModernReady, UWAct.WalkSlow, UWAct.EasyModifier, UWAct.ModernHover, UWAct.Menu,
            UWAct.ModernBags, UWAct.ModernLook, UWAct.ModernRunes, UWAct.ModernTurn, UWAct.ModernCast, UWAct.ModernHideUi, UWAct.ModernSlot1, UWAct.ModernSlot2, UWAct.ModernSlot3,
            UWAct.ModernSlot4, UWAct.ModernSlot5, UWAct.ModernSlot6, UWAct.ModernSlot7, UWAct.ModernSlot8,
            UWAct.ModernSlot9, UWAct.ModernSlot10, UWAct.QuickSave, UWAct.QuickLoad,
            UWAct.NoclipMove, UWAct.NoclipUp, UWAct.NoclipDown, UWAct.NoclipSprint
        };

        /// <summary>Whether an action falls silent while the TextEntry context holds: the list above,
        /// and the whole Debug map.</summary>
        public static bool SilencedWhileTyping(UWAct act)
        {
            if (act >= UWActionTable.FirstDebug)
                return true;

            return System.Array.IndexOf(TypingSilenced, act) >= 0;
        }

        /// <summary>Whether an action is silent in a set of contexts.</summary>
        public static bool Silences(UWInputContext set, UWAct act)
        {
            return (set & UWInputContext.TextEntry) != 0 && SilencedWhileTyping(act);
        }

        /// <summary>
        /// THE PAD'S POINTER TAKES A PRESS: in the
        /// PadPointer context a gamepad press (fromPad) of a control bound to the pointer's click or
        /// right button (pointerButton: PadClick, PadContext - A, RT, X, LT by default) is the
        /// pointer's; the action it triggers as well (the modern use, look, strike, cast...) leaves it.
        /// </summary>
        public static bool PadPointerTakes(UWInputContext set, bool fromPad, bool pointerButton)
        {
            return (set & UWInputContext.PadPointer) != 0 && fromPad && pointerButton;
        }
    }
}
