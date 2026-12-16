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
    /// <summary>The commands of the bar, by icon (button_to_mode: icon 0 fight, 1 use, 2 get, 3 talk, 4 look; 5 the
    /// options, no command). Kept apart from the first game's UWCommandMode (phase B cluster 16).</summary>
    public enum CommandEnum
    {
        None = -1,
        Fight = 0,
        Use = 1,
        Get = 2,
        Talk = 3,
        Look = 4,
        Options = 5
    }

    /// <summary>The session's controller.</summary>
    public static readonly UWSessionControllerUw2 Current = new UWSessionControllerUw2();

    private UWSessionControllerUw2()
    {
        Runes = new UWRuneShelfModel(this);
    }

    private CommandEnum meCommand = CommandEnum.None;

    /// <summary>The command the bar has chosen; None is the default, a look (mous_in_3d). The fight command is
    /// player->drawn: choosing it asks for the armed theme, leaving it for a walking one (pick_fightmode and
    /// punt_fightmode, INTERACT.C:683, :713, :726; UW2 plan phase 5 part A). THE DRAWN WEAPON ITSELF IS THE SESSION
    /// PLAYER'S since cleanup plan 2 phase E step E5e (UWSessionPlayer.IsWeaponDrawn, the record's bit): choosing or
    /// leaving the fight command writes it there, and the creatures, the conversations and the music read it.</summary>
    public CommandEnum Command
    {
        get
        {
            return meCommand;
        }

        private set
        {
            bool lbWasDrawn = meCommand == CommandEnum.Fight;

            meCommand = value;
            UWSessionPlayer.Current?.DrawWeapon(value == CommandEnum.Fight);

            if (lbWasDrawn != (value == CommandEnum.Fight))
                UWAudioService.MusicUw2?.WeaponDrawn(!lbWasDrawn);
        }
    }

    public bool IsFightMode => meCommand == CommandEnum.Fight;

    /// <summary>A new session starts with no command - directly: the session's start picks its own theme
    /// (UWWorldViewUw2), no sheathing's - and with no character until its record is followed (FollowRecord), the shelf
    /// empty (the screen's fields until F-b2, fresh with each screen). The flag of the last cast stays (kept over a
    /// restore, as the screen's static was).</summary>
    public void BeginSession(IUWSessionViewUw2 pOView, DataImport pOData)
    {
        meCommand = CommandEnum.None;
        UWSessionPlayer.Current?.DrawWeapon(false);

        View = pOView;
        Data = pOData;
        mbConversationHeld = false;
        mbMapHeld = false;
        Player = null;
        HasCharacter = false;
        Inventory = null;
        WorkspaceRecords = null;
        FlaskGauge = new UWFlaskGauge();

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
        Inventory = null;
        WorkspaceRecords = null;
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

    /// <summary>
    /// THE INVENTORY INTO THE SESSION'S PLAYER.DAT before a save (step 3 part D): the object on the pointer into the
    /// pack's first free place first - the original keeps no held object in a save (UE docs/FORMATS.md "PLAYER.DAT": the
    /// flag is not in the file) -, then the places, the pack and what hangs off them, and the running weight
    /// (UWInventoryWorkspace.WriteInto). The runes and the shelf are in the record already. Null, or what failed.
    /// </summary>
    public string WriteInventoryInto(UWPlayerFile pOFile)
    {
        if (Inventory == null || pOFile == null || pOFile != Player)
            return null;

        if (Inventory.CursorItem != null && !Inventory.DropCursorItemInFirstFreeBackpackSlot())
            UnityEngine.Debug.LogWarning("[Session] The object on the pointer is not saved: the pack is full.");

        UWLevel lOLevel = UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevel : null;

        return UWInventoryWorkspace.WriteInto(pOFile, Inventory.GetSavegameEquipment(), Inventory.Backpack,
            lOLevel != null ? lOLevel.Masterlist : null, WorkspaceRecords,
            Data.CommonObjectProperties != null ? Inventory.GetCarriedTenthStones(Data.CommonObjectProperties) : UWPlayerRecordUw2.Weight(pOFile));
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

    /// <summary>TalkTo (phase 3 step 7): the thing pointed at answers, or the scroll says why not; the screen opens the
    /// conversation (IUWSessionViewUw2.OpenConversation) and the game holds for it.</summary>
    public void TalkTo(UWEntityInfo pOEntity)
    {
        DataImport lOData = Data;

        if (pOEntity == null || pOEntity.ObjectData == null)
        {
            UWGameScreenUw2.Say(UWText.Block(lOData, 1, UWTalkRulesUw2.NothingFirstString + UWTalkRulesUw2.NothingTalk + 1, string.Empty));

            return;
        }

        UWObject lOThing = pOEntity.ObjectData;

        if (UWTalkRulesUw2.IsWisp(lOThing))
            lOThing = UWTalkRulesUw2.WispSpeaker();

        // TimeStop: no one answers while time stands (uw2 conv/CONVERSE.C:114; duplication audit K16, 2026-11-26 - it passed
        // false, so Freeze Time never kept a talk off).
        UWTalkRulesUw2.AnswerEnum leAnswer = UWTalkRulesUw2.Answer(lOThing, lOData.Conversations, UWSessionPlayer.IsTimeFrozen,
            UWGameProfiles.Uw2.Conversation, out int liSlot);

        if (leAnswer == UWTalkRulesUw2.AnswerEnum.NotACreature || leAnswer == UWTalkRulesUw2.AnswerEnum.NoResponse)
        {
            UWGameScreenUw2.Say(UWText.Block(lOData, UWTalkRulesUw2.RefusalBlock, (leAnswer == UWTalkRulesUw2.AnswerEnum.NotACreature
                ? UWTalkRulesUw2.NotACreatureString : UWTalkRulesUw2.NoResponseString) + 1, string.Empty));

            return;
        }

        if (View != null && View.OpenConversation((UWNpc)lOThing, liSlot))
            HoldForConversation(true);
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

    /// <summary>The session's inventory (step 3), null without a character.</summary>
    public UWInventoryModel Inventory { get; private set; }

    /// <summary>The workspace's records as read: what a link not yet resolved into contents points into (an enchanted
    /// thing's spell).</summary>
    public List<UWObject> WorkspaceRecords { get; private set; }

    /// <summary>The flasks' shown levels and bubbles, both schemes; anew for each character, so a loaded one starts at its
    /// real level.</summary>
    public UWFlaskGauge FlaskGauge { get; private set; } = new UWFlaskGauge();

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

        // The inventory replaced within the same session gives its numbers back first (ArriveWithCarried).
        UWInventoryModel lOReplaced = Inventory != null && lOSession != null && lOSession.PlayerState.Inventory == Inventory ? Inventory : null;

        Inventory = null;
        FlaskGauge = new UWFlaskGauge();

        if (lOPlayer == null)
            return true;

        UWInventoryWorkspace lOWorkspace = UWInventoryWorkspace.Read(lOPlayer);

        lOWorkspace.AssignPictures(pOData.Textures);
        WorkspaceRecords = lOWorkspace.Records;

        UWInventoryModel lOInventory = new UWInventoryModel(() => UWScene.LevelLoader != null ? UWScene.LevelLoader.UWDataImporter : null,
            () => UWScene.LevelLoader != null ? UWScene.LevelLoader.CurrentLevel : null);

        Inventory = lOInventory;
        lOInventory.LoadFromSlots(UWPlayerRecordUw2.IsLeftHanded(lOPlayer), lOWorkspace.Equipment, lOWorkspace.Backpack,
            UWPlayerRecordUw2.Weight(lOPlayer));
        lOInventory.InventoryChanged += OnInventoryChanged;
        lOInventory.LearnRuneStone = fLearnRune;
        lOInventory.CarriedLightChanged += fSetCarriedLight;
        lOInventory.LightBurnedOut += pOLight => UWObjectMechanics.Extinguish(pOLight, pOData.Textures);

        // The second game's inventory to the session (phase E step E2a): a new model whenever the record is another.
        lOSession.PlayerState.TakeInventory(lOInventory);

        // RESTOREPLAYERINV (E8e, D46): the carried things take their numbers in the level, in the save's chain.
        if (UWScene.LevelLoader != null)
            UWScene.LevelLoader.ArriveWithCarried(lOWorkspace.Chain, lOReplaced);
        lOInventory.ApplyCarriedLight();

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

    /// <summary>The inventory's burning light reaches the view (as UWInventory's on the first game).</summary>
    private static void fSetCarriedLight(UWInventoryModel.CarriedLight pOLight)
    {
        if (UWScene.Lighting != null)
            UWScene.Lighting.SetCarriedLight(pOLight);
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
        if (meCommand == CommandEnum.Fight)
            Command = CommandEnum.None;
    }

    /// <summary>
    /// A command chosen at the bar (deal_with_icons; not the options icon, which the screen opens): the same again leaves
    /// it. Paralysed, asleep in the Void or swimming, fight is not chosen and NO command stays lit: the old one was
    /// unselected before the test sets the mode to none (deal_with_icons, uw2 ui/INTERACT.C:668-678; duplication audit
    /// U14, 2026-11-26 - ours returned and left the old command lit).
    /// </summary>
    public void Choose(CommandEnum peCommand)
    {
        if (peCommand == CommandEnum.Fight && (UWVitalsUw2.PlayerParalysed || UWVitalsUw2.PlayerAsleepInVoid
            || (UWScene.PlayerTerrain != null && UWScene.PlayerTerrain.IsSwimming)))
        {
            Command = CommandEnum.None;

            return;
        }

        Command = meCommand == peCommand ? CommandEnum.None : peCommand;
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
