using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHAT THE RUNNING GAME'S SCREENS DECIDE TOGETHER, one for both games (UWSceneObjects.Controller): the command mode and the
    /// fight, what counts as partway through an action, whether the options and a save are refused, the holds of a conversation
    /// and of the map, and the character's record followed for the screen that draws it. Made anew with every scene.
    ///
    /// The rules are the session's (UWSessionCommand, UWSessionPlayer); here is what needs the scene: the roaming view, the
    /// scroll, the holds on the input.
    /// </summary>
    public sealed class UWSessionController
    {
        private readonly UWSceneObjects _scene;

        public UWSessionController(UWSceneObjects scene)
        {
            _scene = scene;
        }

        private UWGameSession Session => _scene.Session;

        // ------------------------------------------------- The command mode and the fight

        /// <summary>The lit command (UWSessionCommand.Mode); Fight is the drawn weapon.</summary>
        public UWCommandMode Command => Session.Command.Mode;

        public bool IsFightMode => Session.Command.IsFight;

        /// <summary>The aiming pointer of a launcher at its hold: only a release after that shoots.</summary>
        public bool IsLauncherAiming => Session.Command.IsLauncherAiming;

        /// <summary>GameInputMode 1 to 3, where the active spells' icons rest (UWSessionCommand.HoldsInputMode).</summary>
        public bool HoldsInputMode => Session.Command.HoldsInputMode;

        /// <summary>
        /// PARTWAY THROUGH AN ACTION, GameInputMode is not 0: a thing on the pointer, a spell or a used thing waiting for its
        /// target, a missile's aim, a launcher at its aim, the roaming view. The command icons and their keys (deal_with_icons),
        /// the runes (mous_in_rune) and a cast (try_cast) do nothing then, the options and a save are refused with a message.
        /// </summary>
        public bool IsPartway => HoldsInputMode || IsLauncherAiming || _scene.IsRoaming;

        /// <summary>A command icon clicked or its key pressed (deal_with_icons): silent partway through an action. Options changes
        /// nothing here, the screens open their panel.</summary>
        public void Choose(UWCommandMode mode)
        {
            if (!IsPartway)
                Session.Command.Choose(mode);
        }

        /// <summary>The weapon hand's click and the modern scheme's fight key (toggle_fightmode): drawn unless the player swims,
        /// put away always.</summary>
        public void ToggleFight()
        {
            Session.Command.ToggleFight();
        }

        // ------------------------------------------------- What the options refuse

        /// <summary>do_option_shortcut: "You cannot select options partway through an action." True when it refused, the message is
        /// said. The Void does not lock the panel, only the save (RefusesToSave).</summary>
        public bool RefusesMenu()
        {
            return Refuses(IsPartway ? Session.Game.Facts.Save.PartwayMessage : NoMessage);
        }

        /// <summary>check_save, asked when a save is chosen: partway through an action, and in the first game on its level 9 with
        /// "Impossible, you are between worlds.", which wins when both hold. A restore never refuses (check_rest).</summary>
        public bool RefusesToSave()
        {
            UWSaveFacts facts = Session.Game.Facts.Save;

            return Refuses(facts.BetweenWorldsMessage >= 0 && Session.World.LevelIndex == Session.Rules.Levels.Void
                ? facts.BetweenWorldsMessage : IsPartway ? facts.PartwayMessage : NoMessage);
        }

        private const int NoMessage = -1;

        private bool Refuses(int message)
        {
            if (message == NoMessage)
                return false;

            _scene.Scroll.AddGeneralMessage(message);

            return true;
        }

        // ------------------------------------------------- The screen that draws the session

        /// <summary>The screen told of the changes; null without one (the first game's parts listen for themselves).</summary>
        private IUWSessionView _view;

        public void Show(IUWSessionView view)
        {
            _view = view;
        }

        /// <summary>The screen goes: nothing is told until the next one.</summary>
        public void EndView(IUWSessionView view)
        {
            if (_view != view)
                return;

            _view = null;
            StopListening();
        }

        // ------------------------------------------------- The conversation and the map, with their holds

        /// <summary>The input hold of the options panel, the map and a conversation (one name).</summary>
        public const string InputHold = "uw2 options";

        private bool _conversationHeld;

        private bool _mapHeld;

        /// <summary>The game and the input stand while a conversation runs (the screen keeps its panel's page meanwhile,
        /// IUWSessionView.ConversationHeld).</summary>
        public void HoldForConversation(bool held)
        {
            if (_conversationHeld == held)
                return;

            _conversationHeld = held;
            _view?.ConversationHeld(held);
            Hold(UWClockHolds.ConversationHold, held);
        }

        /// <summary>The map over everything: the game and its input stand while it lies open, as the screen changes in the
        /// original - held when it opens, let go when it is closed.</summary>
        public void FollowMap(bool open)
        {
            if (open == _mapHeld)
                return;

            _mapHeld = open;
            Hold(UWClockHolds.OptionsHold, open);
        }

        private void Hold(string clockHold, bool held)
        {
            if (held)
                _scene.Holds.Hold(clockHold);
            else
                _scene.Holds.Release(clockHold);

            UWControlScheme scheme = _scene.Scheme;

            if (scheme == null)
                return;

            if (held)
                scheme.HoldInput(InputHold);
            else
                scheme.ReleaseInput(InputHold);
        }

        // ------------------------------------------------- The character's record

        /// <summary>The record last followed, null before one.</summary>
        public UWPlayerRecordUw2 FollowedRecord { get; private set; }

        /// <summary>The inventory listened to: the session's once FollowRecord has seen its record.</summary>
        public UWInventoryModel ListenedInventory { get; private set; }

        private void StopListening()
        {
            if (ListenedInventory != null)
            {
                ListenedInventory.InventoryChanged -= OnInventoryChanged;
                ListenedInventory.RuneStoneLearned -= OnRuneStoneLearned;
            }

            ListenedInventory = null;
            FollowedRecord = null;
        }

        /// <summary>
        /// THE CHARACTER OF THE SESSION'S SAVE FOLLOWED when its record changes: the workspace read, the inventory built and
        /// handed to the session, the carried things given their numbers in the level (RESTOREPLAYERINV), the shelf read from the
        /// record. True when the character changed - the screen draws it anew then.
        /// </summary>
        public bool FollowRecord()
        {
            UWSessionPlayer player = Session.PlayerState;
            UWPlayerRecordUw2 record = player.Record.FileUw2;

            if (record == FollowedRecord)
                return false;

            // The inventory replaced within the same session gives its numbers back first (UWSessionInventoryUw2.Load).
            UWInventoryModel replaced = ListenedInventory != null && player.Inventory == ListenedInventory ? ListenedInventory : null;

            StopListening();
            FollowedRecord = record;

            if (record == null)
                return true;

            // THE INVENTORY IS THE SESSION'S: the game's start made it from this record
            // (UWSessionStart.StartSecondGame) - taken here; a record replaced within the session makes it anew.
            UWInventoryModel inventory = player.WorkspaceFile == record && player.Inventory != null
                ? player.Inventory : Session.InventoryUw2.Load(Session.World.Data, replaced);

            if (inventory == null)
                return true;

            ListenedInventory = inventory;
            inventory.InventoryChanged += OnInventoryChanged;
            inventory.RuneStoneLearned += OnRuneStoneLearned;

            // The load's change came before this listened.
            inventory.NotifyChanged();

            player.RuneShelf.Load(record);

            return true;
        }

        private void OnInventoryChanged()
        {
            _view?.InventoryChanged();
        }

        /// <summary>A runestone put on the rune bag was learned (add_rune: the stone is gone, the record's bit set).</summary>
        private void OnRuneStoneLearned()
        {
            _view?.RunesChanged();
        }
    }

    /// <summary>What the session controller tells the screen that draws it.</summary>
    public interface IUWSessionView
    {
        /// <summary>The bag, the shelf or the spells' icons changed.</summary>
        void RunesChanged();

        /// <summary>The inventory changed: the panel redraws.</summary>
        void InventoryChanged();

        /// <summary>A conversation begins (true) or ended (false): the panel shows the inventory meanwhile, the page before
        /// comes back afterwards (RightPanelSaved).</summary>
        void ConversationHeld(bool held);
    }
}
