using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SECOND GAME'S SESSION CONTROLLER (cleanup plan 2, phase F step F-b, D69): what the session decides, apart from the
/// classic screen that draws it (UWGameScreenUw2) - the bar's command first (F-b1), then the session's inventory and rune
/// shelf, the conversation and the map with their holds, save, load and quit. A plain class, ticked from the screen's
/// stage (no Update of its own, no change in the frame's order); one for the process, as the screen's statics it takes
/// over outlived the scene, begun anew with each session (BeginSession). The first game's controller is Interaction (a
/// MonoBehaviour); the written reason for leaving that mechanism is phase G's session object, which Interaction is to
/// follow.
/// </summary>
public sealed class UWSessionControllerUw2 : IUWRuneShelfStore
{
    /// <summary>The bar's icons in their order (button_to_mode: icon 0 fight, 1 use, 2 get, 3 talk, 4 look; 5 the options, no
    /// command). The command itself is the session's UWCommandMode since cleanup plan 2 G-f3e-4b (D175 (a)); this game
    /// kept its own CommandEnum, numbered by these icons, until then.</summary>
    public static readonly UWCommandMode[] Icons =
    {
        UWCommandMode.Fight, UWCommandMode.Use, UWCommandMode.Get, UWCommandMode.Talk, UWCommandMode.Look, UWCommandMode.Options
    };

    /// <summary>The icon of a command, -1 for none.</summary>
    public static int IconOf(UWCommandMode peCommand)
    {
        return System.Array.IndexOf(Icons, peCommand);
    }

    /// <summary>The session's controller.</summary>
    public static readonly UWSessionControllerUw2 Current = new UWSessionControllerUw2();

    private UWSessionControllerUw2()
    {
        Runes = new UWRuneShelfModel(this);
    }

    /// <summary>The session's command mode, null without a session.</summary>
    private static UWSessionCommand fCommand => UWGameSession.Current != null ? UWGameSession.Current.Command : null;

    /// <summary>The command the bar has chosen; None is the default, a look (mous_in_3d). The session's (UWSessionCommand,
    /// one for both games since cleanup plan 2 G-f3e-4b): the fight command is player->drawn, the record's bit since phase E
    /// step E5e. Choosing or leaving the fight command asks for the armed theme or a walking one here (pick_fightmode and
    /// punt_fightmode, INTERACT.C:683, :713, :726; UW2 plan phase 5 part A).</summary>
    public UWCommandMode Command => fCommand != null ? fCommand.Mode : UWCommandMode.None;

    /// <summary>The fight's theme follows a change of the drawn weapon.</summary>
    private static void fFollowFight(bool pbWasFight)
    {
        bool lbFight = fCommand != null && fCommand.IsFight;

        if (pbWasFight != lbFight)
            UWAudioService.MusicUw2?.WeaponDrawn(lbFight);
    }

    public bool IsFightMode => fCommand != null && fCommand.IsFight;

    /// <summary>A new session starts with no command - directly: the session's start picks its own theme
    /// (UWWorldViewUw2), no sheathing's - and with no character until its record is followed (FollowRecord), the shelf
    /// empty (the screen's fields until F-b2, fresh with each screen). The flag of the last cast stays (kept over a
    /// restore, as the screen's static was).</summary>
    public void BeginSession(IUWSessionViewUw2 pOView, DataImport pOData)
    {
        fCommand?.Reset();

        View = pOView;
        Data = pOData;
        mbConversationHeld = false;
        mbMapHeld = false;
        Player = null;
        HasCharacter = false;
        fStopListening();

        Runes.LoadRunes(null);
    }

    /// <summary>The screen that draws the session (F-b2): told when the runes or the inventory change.</summary>
    public IUWSessionViewUw2 View { get; private set; }

    /// <summary>The game's data the session runs on (the screen's).</summary>
    public DataImport Data { get; private set; }

    /// <summary>The screen goes: nothing draws until the next session's, and no character stands - its readers found none
    /// without the screen before F-b5 (UWGameScreenUw2.Current.Inventory), and find none now.</summary>
    public void EndView(IUWSessionViewUw2 pOView)
    {
        if (View != pOView)
            return;

        View = null;
        Player = null;
        HasCharacter = false;
        fStopListening();
    }

    // ------------------------------------------------- Save, restore and quit (F-b4)

    /// <summary>The slot last saved or restored (last_sr_file_num), lit when the file page opens - kept over the scene's
    /// start a restore makes, as the original keeps it over RestoreGame.</summary>
    public int LastSlot { get; set; } = 1;

    /// <summary>A line the next session's screen says when it starts: "Restore Game Complete." after a restore.</summary>
    private string msAfterStart;

    /// <summary>The line for the new session's start, once.</summary>
    public string TakeLineAfterStart()
    {
        string lsLine = msAfterStart;

        msAfterStart = null;

        return lsLine;
    }

    /// <summary>The player's save folder (UWSettings.SavegameRoot).</summary>
    public static string SavegameRoot => UnderworldRevisited.UWSettings.Instance != null ? UnderworldRevisited.UWSettings.Instance.SavegameRoot : null;

    public string SaveSlotName(int piSlot)
    {
        return UWSavegameSlots.GetName(SavegameRoot, piSlot);
    }

    public bool HasSave(int piSlot)
    {
        return UWSavegameSlots.Exists(SavegameRoot, piSlot);
    }

    /// <summary>SaveGame into the slot: an empty description becomes " ", one too long is cut to the panel's; null when
    /// it went well, else what failed (logged).</summary>
    public string WriteSave(int piSlot, string psName)
    {
        // The options' file page lights the last slot of its four; the quick slot is none of them (UWQuickSlot).
        if (piSlot <= UWSavegameSlots.SlotCount)
            LastSlot = piSlot;

        string lsDescription = string.IsNullOrEmpty(psName) ? " " : psName;

        if (lsDescription.Length > UWClassicLayoutUw2.Options.DescriptionLength)
            lsDescription = lsDescription.Substring(0, UWClassicLayoutUw2.Options.DescriptionLength);

        return UWSavegameWriter.Save(piSlot, lsDescription);
    }

    /// <summary>RestoreGame from the slot: false for an empty one; else the session starts again from it
    /// (UWGameStart.LoadSave, Journey Onward's path), whose screen then says "Restore Game Complete." - pFBefore runs
    /// first (the panel closes).</summary>
    public bool Restore(int piSlot, System.Action pFBefore)
    {
        string lsRoot = SavegameRoot;

        if (!UWSavegameSlots.Exists(lsRoot, piSlot))
            return false;

        if (piSlot <= UWSavegameSlots.SlotCount)
            LastSlot = piSlot;
        msAfterStart = UWText.Block(Data, 1, UWClassicLayoutUw2.Options.FirstOutcomeString + UWGameScreenUw2.OutcomeRestored + 1, string.Empty);
        pFBefore?.Invoke();
        UWGameStart.LoadSave(UWSavegameSlots.GetSlotPath(lsRoot, piSlot));

        return true;
    }

    /// <summary>Quit: back to the main menu.</summary>
    public void Quit()
    {
        UWGameStart.LeaveToMainMenu();
    }

    // ------------------------------------------------- The conversation and the map, with their holds (F-b3)

    /// <summary>The input hold of the options panel, the map and a conversation (one name, as before F-b3).</summary>
    public const string InputHold = "uw2 options";

    private bool mbConversationHeld;

    private bool mbMapHeld;

    /// <summary>TalkTo: the session's (UWSessionTalk, both games since cleanup plan 2 G-f3e-4a; phase 3 step 7 had it here) -
    /// the wisp, the refusals and their lines, the slot; the conversation opens through the seat (OpenConversation).</summary>
    public void TalkTo(UWEntityInfo pOEntity)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession != null && UWUseSceneUw2.Use != null)
            lOSession.Talk.TalkTo(pOEntity != null ? pOEntity.ObjectData : null);
    }

    /// <summary>newscr(4): the screen opens the conversation (IUWSessionViewUw2.OpenConversation) and the game holds for
    /// it. False when the screen did not open it.</summary>
    public bool OpenConversation(UWNpc pOPartner, int piSlot)
    {
        if (View == null || !View.OpenConversation(pOPartner, piSlot))
            return false;

        HoldForConversation(true);

        return true;
    }

    /// <summary>The game and the input stand while a conversation runs (the screen keeps its panel's page meanwhile,
    /// IUWSessionViewUw2.ConversationHeld).</summary>
    public void HoldForConversation(bool pbHeld)
    {
        if (mbConversationHeld == pbHeld)
            return;

        mbConversationHeld = pbHeld;
        View?.ConversationHeld(pbHeld);

        if (pbHeld)
        {
            UWGameClock.Hold(UWGameClock.ConversationHold);

            if (UWControlScheme.Shared != null)
                UWControlScheme.Shared.HoldInput(InputHold);
        }
        else
        {
            UWGameClock.Release(UWGameClock.ConversationHold);

            if (UWControlScheme.Shared != null)
                UWControlScheme.Shared.ReleaseInput(InputHold);
        }
    }

    /// <summary>The map over everything (phase 3 step 6): the game and its input stand while it lies open, as the screen
    /// changes in the original - held when it opens, let go when it is closed.</summary>
    public void FollowMap(bool pbOpen)
    {
        if (pbOpen == mbMapHeld)
            return;

        mbMapHeld = pbOpen;

        if (pbOpen)
        {
            UWGameClock.Hold(UWGameClock.OptionsHold);

            if (UWControlScheme.Shared != null)
                UWControlScheme.Shared.HoldInput(InputHold);
        }
        else
        {
            UWGameClock.Release(UWGameClock.OptionsHold);

            if (UWControlScheme.Shared != null)
                UWControlScheme.Shared.ReleaseInput(InputHold);
        }
    }

    // ------------------------------------------------- The character, the inventory and the shelf (F-b2)

    /// <summary>The record the character is read from (the session's PLAYER.DAT), null without one.</summary>
    public UWPlayerFile Player { get; private set; }

    /// <summary>A character was followed (the record stood when last looked at).</summary>
    public bool HasCharacter { get; private set; }

    /// <summary>The session's inventory (step 3), null without a screen or a character. THE SESSION PLAYER'S ITSELF, read
    /// when asked (2026-12-21, the smoke run's one-frame flake): this side kept its own reference until then, taken in the
    /// game screen's update (FollowRecord), so in the frame of a load the session's new inventory and this side's old one
    /// (or none) could stand apart.</summary>
    public UWInventoryModel Inventory => View != null && UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Inventory : null;

    /// <summary>The workspace's records as read: what a link not yet resolved into contents points into (an enchanted
    /// thing's spell). The session player's workspace, as the inventory.</summary>
    public List<UWObject> WorkspaceRecords => Inventory != null && UWSessionPlayer.Current.Workspace != null
        ? UWSessionPlayer.Current.Workspace.Records : null;

    /// <summary>The inventory this side listens to (the panel's redraw, the status pass, the runestone): the session's
    /// once FollowRecord has seen its record.</summary>
    public UWInventoryModel ListenedInventory { get; private set; }

    private void fStopListening()
    {
        if (ListenedInventory != null)
        {
            ListenedInventory.InventoryChanged -= OnInventoryChanged;
            ListenedInventory.LearnRuneStone = null;
        }

        ListenedInventory = null;
    }

    /// <summary>The flasks' shown levels and bubbles, both schemes: the session's (UWSessionPlayer.Flasks, cleanup plan 2
    /// G-f4c-2), anew with each session, so a loaded character starts at its real level.</summary>
    public UWFlaskGauge FlaskGauge => UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Flasks : msNoGauge;

    private static readonly UWFlaskGauge msNoGauge = new UWFlaskGauge();

    /// <summary>
    /// The character of the session's save followed when its record changes (a session loaded, saved): the workspace read,
    /// the inventory built and handed to the session (phase E step E2a), the carried things given their numbers in the
    /// level (RESTOREPLAYERINV, E8e), the shelf read from the record. True when the character changed - the screen draws
    /// it anew then (what the screen's fUpdateCharacter did before F-b2).
    /// </summary>
    public bool FollowRecord()
    {
        DataImport pOData = Data;

        UWGameSession lOSession = UWGameSession.Current;
        UWPlayerFile lOPlayer = lOSession != null ? lOSession.PlayerState.Record.FileUw2 : null;

        if (lOPlayer == Player && HasCharacter == (lOPlayer != null))
            return false;

        Player = lOPlayer;
        HasCharacter = lOPlayer != null;

        // The inventory replaced within the same session gives its numbers back first (UWSessionInventoryUw2.Load).
        UWInventoryModel lOReplaced = ListenedInventory != null && lOSession != null && lOSession.PlayerState.Inventory == ListenedInventory
            ? ListenedInventory : null;

        fStopListening();

        if (lOPlayer == null)
            return true;

        // THE INVENTORY IS THE SESSION'S (cleanup plan 2 G-f4a, 2026-12-20): the game's start made it from this record
        // (UWSessionStart.StartSecondGame) - taken here; a record replaced within the session makes it anew. The workspace,
        // the model, its load, the carried things' numbers (RESTOREPLAYERINV, E8e) and the carried light were made here until
        // then. This side listens: the panel and the status pass on a change, the rune bag's runestone.
        UWSessionPlayer lOSessionPlayer = lOSession.PlayerState;
        UWInventoryModel lOInventory = lOSessionPlayer.WorkspaceFile == lOPlayer && lOSessionPlayer.Inventory != null
            ? lOSessionPlayer.Inventory : UWSessionInventoryUw2.Load(lOSession, pOData, lOReplaced);

        if (lOInventory == null)
            return true;

        ListenedInventory = lOInventory;
        lOInventory.InventoryChanged += OnInventoryChanged;
        lOInventory.LearnRuneStone = fLearnRune;

        // The load's change came before this listened (the panel, the status pass).
        lOInventory.NotifyChanged();

        // The record's shelf: its first nrunes places (the original's places past the count are always RUNE_NONE).
        int liCount = UWPlayerRecordUw2.ShelfCount(lOPlayer);
        List<int> lORunes = new List<int>(liCount);

        for (int liAt = 0; liAt < liCount && liAt < UWRuneShelfModel.Capacity; liAt++)
            lORunes.Add(UWPlayerRecordUw2.ShelfRune(lOPlayer, liAt));

        Runes.LoadRunes(lORunes);

        return true;
    }

    /// <summary>An inventory change: the panel redraws, and every change but opening, closing and scrolling a
    /// container is a status pass of the original (as UWCharacter.fOnInventoryChangedForStatusPass) - armour, light,
    /// motion and stealth at once, a worn curse strikes (G0 of the 2026-11-06 sweep: up to a tick late, no curse). Also
    /// what changes a carried thing in place (Mending's quality, part D2; per user 2026-11-12 the armour's picture stayed
    /// until the next change).</summary>
    public void OnInventoryChanged()
    {
        View?.InventoryChanged();

        if (Inventory != null && !Inventory.IsQuietChange)
            UWSessionPlayer.Current?.Host?.RequestStatusPass();
    }

    /// <summary>A rune into the bag (add_rune: the runestone is gone, its bit set) - the model's hook for a runestone put
    /// on the rune bag.</summary>
    private bool fLearnRune(int piObjectId)
    {
        int liRune = piObjectId - UWClassicLayoutUw2.Runes.FirstRunestone;

        if (Player == null || liRune < 0 || liRune >= UWPlayerRecordUw2.RuneCount)
            return false;

        UWPlayerRecord.SetRune(Player, liRune);
        View?.RunesChanged();

        return true;
    }

    /// <summary>THE SHELF (F-c2): the first game's model, with this controller as its store - the cast flag is the session
    /// controller's (set by every try, kept over a restore, as the original's static byte), and every change goes into the
    /// record (player->shelf with RUNE_NONE past the runes, nrunes) and onto the screen.</summary>
    public UWRuneShelfModel Runes { get; }

    /// <summary>A rune after a cast starts a new shelf (try_cast's flag): set by every try, kept over a restore.</summary>
    private bool mbCastSinceRune;

    bool IUWRuneShelfStore.CastSinceLastRune
    {
        get => mbCastSinceRune;
        set => mbCastSinceRune = value;
    }

    void IUWRuneShelfStore.ShelfChanged(IReadOnlyList<int> pORunes)
    {
        if (Player != null)
        {
            int[] liShelf = { UWPlayerRecordUw2.NoRune, UWPlayerRecordUw2.NoRune, UWPlayerRecordUw2.NoRune };

            for (int liAt = 0; liAt < pORunes.Count && liAt < liShelf.Length; liAt++)
                liShelf[liAt] = pORunes[liAt];

            UWPlayerRecordUw2.WriteShelf(Player, liShelf, pORunes.Count);
        }

        View?.RunesChanged();
    }

    /// <summary>The rune at a place of the shelf, RUNE_NONE for an empty one.</summary>
    public int ShelfRune(int piPlace) => Runes.RuneInSlot(piPlace);

    /// <summary>mous_in_rune's left button: the rune onto the shelf - the first after a cast empties it, a fourth pushes
    /// the oldest off.</summary>
    public void AddRune(int piRune)
    {
        Runes.Add(piRune);
    }

    /// <summary>try_cast: the shelf's three places, packed, through the game's rule (UWSpellCasting.CastRunes).</summary>
    public void CastShelf()
    {
        CastRunes(Runes.RuneInSlot(0), Runes.RuneInSlot(1), Runes.RuneInSlot(2), true);
    }

    /// <summary>Through the player's one way to cast (UWPlayerCasting, cleanup plan 2 E6d): its guards (the player there,
    /// not paralysed, no other input mode) before the shelf's flag, the record and the runes' icons after the cast.</summary>
    public void CastRunes(int piFirst, int piSecond, int piThird, bool pbFromShelf)
    {
        if (!UWPlayerCasting.CanCastRunes)
            return;

        if (pbFromShelf)
            Runes.NoteCast();

        UWPlayerCasting.Runes(piFirst, piSecond, piThird);
    }

    /// <summary>clear_shelf (Armageddon): the shelf empty, in the record and on the screen.</summary>
    public void ClearShelf()
    {
        Runes.Clear();
    }

    /// <summary>The runes in the hollow now, in order, as a copy (the help's spell list marks the spell lying there).</summary>
    public IReadOnlyList<int> ShelfSelected => new List<int>(Runes.Selected);

    /// <summary>The help's spell list lays a spell's runes into the hollow, replacing what lay there; a laid spell counts as
    /// a whole one (UWRuneShelfModel.Put, per user 2026-11-26).</summary>
    public void PutOnShelf(IReadOnlyList<int> pORunes)
    {
        Runes.Put(pORunes);
    }

    /// <summary>The weapon is put away - a rule's (IUWPlayerAvatar.LeaveCombatMode: the golem's stand-down) or
    /// punt_fightmode (water_set, G2): the fight command ends.</summary>
    public void LeaveFight()
    {
        if (!IsFightMode)
            return;

        fCommand.LeaveFight();
        fFollowFight(true);
    }

    /// <summary>
    /// A command chosen at the bar (deal_with_icons; not the options icon, which the screen opens): the session's
    /// (UWSessionCommand.Choose, G-f3e-4b) - the same again leaves it. Paralysed, asleep in the Void or swimming, fight is
    /// not chosen and NO command stays lit: the old one was unselected before the test sets the mode to none
    /// (deal_with_icons, uw2 ui/INTERACT.C:668-678; duplication audit U14, 2026-11-26).
    /// </summary>
    public void Choose(UWCommandMode peCommand)
    {
        if (fCommand == null)
            return;

        bool lbWasFight = IsFightMode;

        fCommand.Choose(peCommand);
        fFollowFight(lbWasFight);
    }
}


/// <summary>What the session controller tells the screen that draws it (F-b2).</summary>
public interface IUWSessionViewUw2
{
    /// <summary>The bag, the shelf or the spells' icons changed.</summary>
    void RunesChanged();

    /// <summary>The inventory changed: the panel redraws.</summary>
    void InventoryChanged();

    /// <summary>A conversation's window opens with the partner (F-b3); false when it did not.</summary>
    bool OpenConversation(UWNpc pONpc, int piSlot);

    /// <summary>A conversation begins (true) or ended (false): the panel shows the inventory meanwhile, the page before
    /// comes back afterwards (RightPanelSaved).</summary>
    void ConversationHeld(bool pbHeld);
}
