using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// THE SCENE'S SEATS AT A USE IN THE WORLD (cleanup plan 2 phase G step G-f3e-2, 2026-12-20; D164 to D166 (a)): what each
/// game's front end gives the session's use (UWSessionUse) - its scroll, the trap hosts, and what a use opens (the
/// mantra, the use-on mode, the night, a picture's look, the incense's vision) or still reaches in the scene (the door's
/// key and lock, the container's dump, the casting hosts). The dispatch is the core's for both games; the picture picks
/// the target and hands it over through Use, which seats the game's front end first. Until this step the first game's
/// UWWorldUse.UseTarget and the second game's UWWorldViewUw2.fUseAt carried the sequence.
/// </summary>
public abstract class UWUseScene : IUWUseScene
{
    public abstract void Say(int piGeneralString);

    public abstract void SayLine(string psLine);

    public void PlaySoundAt(int piEffect, UWObject pOThing)
    {
        UWEntityInfo lOEntity = fEntityOf(pOThing);

        if (lOEntity != null)
            UWAudioService.PlayEffectAt(piEffect, lOEntity.transform.position);
        else
            UWAudioService.PlayEffect(piEffect);
    }

    public IUWTrapHosts TrapHosts => UWTriggerSystem.Hosts;

    /// <summary>The door's picture by its record; the player's use controller opens, closes or refuses it (the tail is the
    /// core's, so the controller's own after-use is left out).</summary>
    public void UseDoor(UWObject pODoor)
    {
        foreach (UWDoor lODoor in UWDoor.All)
        {
            if (lODoor != null && lODoor.Data == pODoor)
            {
                UWPlayerUse.Current.UseDoor(lODoor);

                return;
            }
        }
    }

    public void UseContainer(UWObject pOBag)
    {
        UWEntityInfo lOEntity = fEntityOf(pOBag);

        if (lOEntity != null)
            UWPlayerUse.Current.UseContainer(lOEntity, true);
    }

    public abstract void Chant(string psMantra);

    public abstract void Camp(bool pbBedroll);

    public abstract void BeginUseOn(UWObject pOTool);

    public abstract void Sleep();

    public abstract void RectLook(UWObject pOPicture);

    public abstract void BurnIncense(UWObject pOIncense);

    public abstract bool TakeSilverTree(UWObject pOTree);

    public abstract void TouchRune(UWObject pORune);

    /// <summary>inanimate_spell on the player by the spell's class (UWPlayerCasting.ByClass), both games.</summary>
    public void CastOnPlayer(int piMajor, int piMinor)
    {
        UWPlayerCasting.ByClass(piMajor, piMinor);
    }

    public abstract void CheckSpell(UWObject pOThing);

    // ------------------------------------------------- The carried use (G-f3e-3a)

    /// <summary>Where the carried use at hand came from, for the use-on mode it may begin (the pack and the bags:
    /// Carried; the action bar: World or Crosshair). Set by UseCarried for the one use.</summary>
    protected static UWPlayerUseOn.FromEnum msFrom = UWPlayerUseOn.FromEnum.Carried;

    /// <summary>A piece used up leaves from wherever it lies (the modern bags and bar), not from the classic click's source
    /// slot. Set by UseCarried for the one use.</summary>
    protected static bool msAnywhere;

    /// <summary>The carried thing used through the session (UWSessionUse.UseCarried) with this seat in it, from peFrom;
    /// Refused without a session.</summary>
    protected UWUseOutcome fUseCarried(UWObject pOThing, UWPlayerUseOn.FromEnum peFrom, bool pbAnywhere)
    {
        UWSessionUse lOUse = fSeated();

        if (lOUse == null)
            return UWUseOutcome.Refused;

        msFrom = peFrom;
        msAnywhere = pbAnywhere;

        try
        {
            return lOUse.UseCarried(pOThing);
        }
        finally
        {
            msFrom = UWPlayerUseOn.FromEnum.Carried;
            msAnywhere = false;
        }
    }

    /// <summary>UseObj's tail after a bag the modern bags opened themselves (IUWModernInventory.ContainerOpened).</summary>
    protected void fCarriedTail(UWObject pOThing)
    {
        UWSessionUse lOUse = fSeated();

        if (lOUse != null)
            lOUse.CarriedTail(pOThing);
    }

    public abstract void OpenContainer(UWObject pOBag);

    public abstract void OpenRuneBag(UWObject pORuneBag);

    /// <summary>UseLight: the player's use controller lights or puts out the lamp, the torch or the candle.</summary>
    public void ToggleLight(UWObject pOLight)
    {
        UWPlayerUse.Current.ToggleLight(pOLight);
    }

    public abstract void BeginUseOnCarried(UWObject pOTool);

    public abstract bool CheckCarriedSpell(UWObject pOThing);

    public abstract void OpenMap();

    public abstract bool ReadBook(UWObject pOBook);

    public abstract void ShowReading(UWObject pOBook, UWReadRulesUw2.Reading pORead);

    public abstract IUWItemUseHost CarriedHost(UWObject pOThing);

    public abstract void SleepInBedroll();

    public abstract void UseTool(UWObject pOTool);

    public abstract void PassOut();

    // ------------------------------------------------- Look and talk (G-f3e-4a)

    public abstract void SayLook(UWObject pOThing);

    public abstract void SayCarriedLook(UWObject pOThing);

    /// <summary>RemoveTrap with the Traps skill through the game's disarm seat (UWPlayerUse.DisarmTrap, both games).</summary>
    public void DisarmTrap(UWObject pOThing, int piSkill)
    {
        if (UWPlayerUse.Current != null)
            UWPlayerUse.Current.DisarmTrap(pOThing, piSkill);
    }

    public abstract bool OpenConversation(UWNpc pOPartner, int piSlot);

    /// <summary>A spell from a carried thing on the player (UWPlayerCasting.OnPlayer, both games).</summary>
    public bool CastFromThing(int piMajor, int piEffect)
    {
        return UWPlayerCasting.OnPlayer(piMajor, piEffect);
    }

    public abstract void ShowRunes();

    // ------------------------------------------------- Use-on (G-f3e-3b)

    /// <summary>The wait ended in the core: the classic pointer lets go (UWPlayerUseOn.OnEnded).</summary>
    public void UseOnEnded()
    {
        UWPlayerUseOn.Current.OnEnded();
    }

    public abstract IUWItemActionHost ActionHost { get; }

    /// <summary>repair_item through the anvil: the player's use controller asks, plays the anvil and tries (both games).</summary>
    public void Repair(UWObject pOThing)
    {
        UWPlayerUse.Current.Repair(pOThing);
    }

    /// <summary>UseRockHammerOn's pieces put down around the boulder's picture (UWToolUse.PlacePieces, both games).</summary>
    public void BreakRock(UWObject pOBoulder, UWToolRows pORows, System.Collections.Generic.List<UWToolRules.RockPiece> pOPieces)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWEntityInfo lOEntity = fEntityOf(pOBoulder);

        if (lOLoader != null && lOEntity != null)
            UWToolUse.PlacePieces(pOBoulder, lOEntity, pOPieces, pORows, lOLoader.UWDataImporter, lOLoader);
    }

    /// <summary>do_sfx(4, ...): the large channel of the screen's shake.</summary>
    public void Shake(int piRounds)
    {
        UWScreenShake lOShake = UWScreenShake.Ensure();

        if (lOShake != null)
            lOShake.Shake(UWScreenShake.LargeChannel, piRounds);
    }

    public void PlaySoundVolume(int piEffect, int piVolume)
    {
        UWAudioService.PlayEffect(piEffect, piVolume);
    }

    /// <summary>The thing's picture in the level, null without one.</summary>
    protected static UWEntityInfo fEntityOf(UWObject pOThing)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        return pOThing != null && lOLoader != null && lOLoader.TryGetEntity(pOThing, out UWEntityInfo lOEntity) ? lOEntity : null;
    }

    /// <summary>The session's use with this seat in it, null without a session.</summary>
    protected UWSessionUse fSeated()
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null)
            return null;

        lOSession.Use.UseScene(this);

        return lOSession.Use;
    }
}

/// <summary>The first game's seat: its scroll and look (Interaction), the mantra prompt, the use-on mode, the silver tree,
/// the incense's vision, the thing's spell through the trap host.</summary>
public sealed class UWUseSceneUw1 : UWUseScene
{
    private static readonly UWUseSceneUw1 msSeat = new UWUseSceneUw1();

    /// <summary>The session's use, seated for the first game.</summary>
    public static UWSessionUse Use => msSeat.fSeated();

    /// <summary>A carried thing used (the classic page, the bags, the action bar; UWCarriedItemUse), from peFrom;
    /// pbAnywhere: from the modern scheme, a piece used up leaves from wherever it lies.</summary>
    public static UWUseOutcome UseCarried(UWObject pOThing, UWPlayerUseOn.FromEnum peFrom, bool pbAnywhere)
    {
        return msSeat.fUseCarried(pOThing, peFrom, pbAnywhere);
    }

    /// <summary>UseObj's tail after a bag the modern bags opened (UWModernSessionUw1.ContainerOpened).</summary>
    public static void CarriedTail(UWObject pOThing)
    {
        msSeat.fCarriedTail(pOThing);
    }

    public override void Say(int piGeneralString)
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AddGeneralMessage(piGeneralString);
    }

    public override void SayLine(string psLine)
    {
        if (UWScene.Interaction != null)
            UWScene.Interaction.AddMessage(psLine);
    }

    /// <summary>The mantra answered (UWSessionUse.AskMantra): the shrine's chant with the first game's lines and world.</summary>
    public override void Chant(string psMantra)
    {
        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction != null)
            UWShrine.Chant(psMantra, lOInteraction.Character, lOInteraction, lOInteraction.GameData);
    }

    /// <summary>player_key_sleep's night (UWSessionUse.Camp): the item drag's sleep, with the first game's presentation.</summary>
    public override void Camp(bool pbBedroll)
    {
        UWScene.ItemDrag?.CampIn(pbBedroll);
    }

    /// <summary>The anvil and the pole lying on the floor enter use mode as if clicked in the pack: the icon on the
    /// pointer, "Use ... on what?" (UWPlayerUseOn.Begin; the modern scheme's bag windows open for the click).</summary>
    public override void BeginUseOn(UWObject pOTool)
    {
        if (UWScene.Interaction == null || UWScene.Interaction.Inventory == null)
            return;

        UWPlayerUseOn.Current.Begin(pOTool, UWPlayerUseOn.FromEnum.World);
    }

    /// <summary>The first game's dispatch never reaches the bed (IUWUseVariant.BedSleeps): its beds are pictures.</summary>
    public override void Sleep()
    {
    }

    /// <summary>The gravestone shows its inscription and picture as looking does; a wall inscription shows its wording
    /// (per user 2026-08-28); the bridge is the core's (UWSessionLook.RectLook).</summary>
    public override void RectLook(UWObject pOPicture)
    {
        Interaction lOInteraction = UWScene.Interaction;
        UWEntityInfo lOEntity = fEntityOf(pOPicture);

        if (lOInteraction == null || lOEntity == null)
            return;

        if (pOPicture.ID == UWEndgameRules.GravestoneObjectId && lOInteraction.Look.TryShowGravestone(lOEntity))
            return;

        if (lOEntity.ShowDescriptionVerbatim)
            lOInteraction.Log.AddLine(lOEntity.Description);
    }

    /// <summary>Burning incense on the floor: the vision plays and the block becomes debris where it lies (UWItemUse.
    /// BurnIncense) - the record keeps its place, its picture is put down anew, and its place in the tile's list too
    /// (UseUnique's SET_ITEM; UWWorldEdit.Arrival.InPlace, 2026-10-18).</summary>
    public override void BurnIncense(UWObject pOIncense)
    {
        UWItemDrag lOHost = UWScene.ItemDrag;
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (pOIncense == null || lOHost == null || lOLoader == null)
            return;

        int liTileX = pOIncense.TileX;
        int liTileY = pOIncense.TileY;
        int liListIndex = lOLoader.WorldEdit != null ? lOLoader.WorldEdit.ListIndexOf(pOIncense) : -1;

        UWItemUse.BurnIncense(pOIncense, lOLoader.UWDataImporter, null, lOHost.UseHostForWorldThing());

        if (lOLoader.RemoveObjectFromWorld(pOIncense))
            lOLoader.PlaceRestingObject(pOIncense, liTileX, liTileY, UWWorldEdit.Arrival.InPlace, liListIndex);
    }

    /// <summary>Reaching for the silver tree takes it back as a seed (UWSilverTree).</summary>
    public override bool TakeSilverTree(UWObject pOTree)
    {
        Interaction lOInteraction = UWScene.Interaction;

        return lOInteraction != null && UWSilverTree.TryTakeTree(UWScene.LevelLoader, pOTree, lOInteraction.Inventory, lOInteraction);
    }

    /// <summary>The first game's dispatch never reaches a rune (IUWUseVariant.IsRune): it has none.</summary>
    public override void TouchRune(UWObject pORune)
    {
    }

    /// <summary>A thing carrying a charged spell casts it with itself as the caster and spends a charge (UseObj's
    /// checkSpell with how 0; UWItemSpellRules.TryCastFromWorldObject) - the sceptre on level 5 at 59/54 and the ruby on
    /// level 6 at 14/3.</summary>
    public override void CheckSpell(UWObject pOThing)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (pOThing == null || lOLoader == null || lOLoader.CurrentLevel == null)
            return;

        if (UWItemSpellRules.TryCastFromWorldObject(pOThing, lOLoader.CurrentLevel.Masterlist, true, out int liMajor, out int liMinor))
            UWTriggerSystem.CastSpellFromThing(pOThing, liMajor, liMinor);
    }

    /// <summary>UseCont: the bag opens in the panel's rows (UWInventory.TryOpenContainer).</summary>
    public override void OpenContainer(UWObject pOBag)
    {
        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction != null && lOInteraction.Inventory != null)
            lOInteraction.Inventory.TryOpenContainer(pOBag);
    }

    /// <summary>The rune bag shows its runes: the classic panel flips to the rune shelf (per user, 2026-09-03), the modern
    /// scheme opens its rune panel (UWModernBags.OpenRunes).</summary>
    public override void OpenRuneBag(UWObject pORuneBag)
    {
        if (!UWControlScheme.IsModern)
        {
            UWGameUI lOGameUi = UWScene.GameUi;

            if (lOGameUi != null && lOGameUi.Panel != null)
                lOGameUi.Panel.ToggleRunePanel();
        }
        else
            UWModernBags.OpenRunes(pORuneBag);
    }

    /// <summary>UseThing: "Use ... on what?" on the classic pointer or in the modern bags (UWPlayerUseOn.Begin; the action
    /// bar's carried tool opens the bags for its click). The pole's status pass is the core's (UWSessionUse.BeginUseOn).</summary>
    public override void BeginUseOnCarried(UWObject pOTool)
    {
        UWPlayerUseOn.Current.Begin(pOTool, msFrom == UWPlayerUseOn.FromEnum.Carried ? UWPlayerUseOn.FromEnum.Carried
            : UWPlayerUseOn.FromEnum.World);
    }

    /// <summary>checkSpell with how 1: the thing's spell cast as a wand's (UWItemDrag.CastCarriedSpell).</summary>
    public override bool CheckCarriedSpell(UWObject pOThing)
    {
        UWItemDrag lODrag = UWScene.ItemDrag;

        return lODrag != null && lODrag.CastCarriedSpell(pOThing);
    }

    /// <summary>The overview map of the current level, full screen, with no message (per user, 2026-09-03).</summary>
    public override void OpenMap()
    {
        UWItemDrag lODrag = UWScene.ItemDrag;

        if (lODrag != null)
            lODrag.OpenMap();
    }

    /// <summary>UseBook: the scroll or book is read, or plays its cutscene (Interaction.TryReadBook).</summary>
    public override bool ReadBook(UWObject pOBook)
    {
        Interaction lOInteraction = UWScene.Interaction;

        return lOInteraction != null && lOInteraction.TryReadBook(pOBook, false);
    }

    /// <summary>The first game reads through ReadBook.</summary>
    public override void ShowReading(UWObject pOBook, UWReadRulesUw2.Reading pORead)
    {
    }

    /// <summary>UWItemUse's host for the bodies: a piece used from the modern scheme leaves from wherever it lies, else
    /// from the classic click's source slot (UWItemDrag.UseHost).</summary>
    public override IUWItemUseHost CarriedHost(UWObject pOThing)
    {
        UWItemDrag lODrag = UWScene.ItemDrag;

        return lODrag != null ? lODrag.UseHost(pOThing, msAnywhere) : null;
    }

    /// <summary>The first game's bedroll sleeps through UWItemUse's host.</summary>
    public override void SleepInBedroll()
    {
    }

    /// <summary>The first game's tools work through UWItemUse's host.</summary>
    public override void UseTool(UWObject pOTool)
    {
    }

    /// <summary>The look's lines through Interaction's look (UWLookService.SayLook).</summary>
    public override void SayLook(UWObject pOThing)
    {
        UWEntityInfo lOEntity = fEntityOf(pOThing);

        if (UWScene.Interaction != null && lOEntity != null)
            UWScene.Interaction.Look.SayLook(lOEntity);
    }

    /// <summary>A book or scroll is read with its look line (the message box takes it into a conversation's scroll, U8);
    /// anything else is described with its Lore roll (Interaction.AddItemLookMessages).</summary>
    public override void SayCarriedLook(UWObject pOThing)
    {
        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction == null || lOInteraction.TryReadBook(pOThing, true))
            return;

        try
        {
            lOInteraction.AddItemLookMessages(pOThing);
        }
        catch
        {
            // A missing string block entry is not an error, simply no message.
        }
    }

    /// <summary>newscr(4): the conversation screen with its holds (UWConversationController.Begin).</summary>
    public override bool OpenConversation(UWNpc pOPartner, int piSlot)
    {
        Interaction lOInteraction = UWScene.Interaction;

        return lOInteraction != null && lOInteraction.ConversationScreen != null && lOInteraction.GameData != null
            && lOInteraction.ConversationScreen.Begin(lOInteraction.GameData, pOPartner, piSlot);
    }

    /// <summary>The first game's food passes out through UWItemUse's host.</summary>
    public override void PassOut()
    {
    }

    /// <summary>The first game's spells show their runes through the casting itself.</summary>
    public override void ShowRunes()
    {
    }

    /// <summary>The first game's item applications through Interaction (UWItemActionHostUw1).</summary>
    public override IUWItemActionHost ActionHost => new UWItemActionHostUw1(UWScene.Interaction);
}

/// <summary>The second game's seat: its scroll (UWGameScreenUw2.Say over its block 1), its look (UWAttackUw2), the tools'
/// use-on (UWToolUseUw2), the night (UWSleepUw2), the runes and the thing's spell on the player (UWPlayerCasting).</summary>
public sealed class UWUseSceneUw2 : UWUseScene
{
    private static readonly UWUseSceneUw2 msSeat = new UWUseSceneUw2();

    /// <summary>The session's use, seated for the second game.</summary>
    public static UWSessionUse Use => msSeat.fSeated();

    /// <summary>A carried thing used (the classic page, the bags, the action bar; UWGameScreenUw2), from peFrom.</summary>
    public static UWUseOutcome UseCarried(UWObject pOThing, UWPlayerUseOn.FromEnum peFrom)
    {
        return msSeat.fUseCarried(pOThing, peFrom, true);
    }

    /// <summary>UseObj's tail after a bag the modern bags opened (UWGameScreenUw2.ModernContainerOpened).</summary>
    public static void CarriedTail(UWObject pOThing)
    {
        msSeat.fCarriedTail(pOThing);
    }

    /// <summary>UseFood for a thing dropped on the head (UWGameScreenUw2's ItemFitsSlot): the meal, its spell and traps
    /// (UWCarriedUseUw2.Eat); NotFood without a session.</summary>
    public static UWEating.OutcomeEnum Eat(UWObject pOFood)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null || msSeat.fSeated() == null)
            return UWEating.OutcomeEnum.NotFood;

        return UWCarriedUseUw2.Eat(lOSession, msSeat, pOFood);
    }

    public override void Say(int piGeneralString)
    {
        DataImport lOData = UWGameSession.Current != null ? UWGameSession.Current.World.Data : null;

        if (lOData != null)
            UWGameScreenUw2.Say(UWText.Block(lOData, 1, piGeneralString, string.Empty));
    }

    public override void SayLine(string psLine)
    {
        UWGameScreenUw2.Say(psLine);
    }

    /// <summary>The second game's dispatch never reaches a shrine (IUWUseVariant.Furniture): it has none.</summary>
    public override void Chant(string psMantra)
    {
    }

    /// <summary>player_key_sleep's night (UWSessionUse.Camp): in the bedroll or on the ground (UWSleepUw2).</summary>
    public override void Camp(bool pbBedroll)
    {
        if (UWSleepUw2.Current == null)
            return;

        if (pbBedroll)
            UWSleepUw2.Current.InBedroll();
        else
            UWSleepUw2.Current.OnTheGround();
    }

    /// <summary>UseUtil in the world: the anvil and the pole ask for their target (UWToolUseUw2.UseInWorld).</summary>
    public override void BeginUseOn(UWObject pOTool)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (lOLoader != null && UWSessionControllerUw2.Current != null)
            UWToolUseUw2.UseInWorld(pOTool, lOLoader.UWDataImporter, UWSessionControllerUw2.Current.Inventory);
    }

    /// <summary>UseRect: the bed puts the player to sleep.</summary>
    public override void Sleep()
    {
        if (UWSleepUw2.Current != null)
            UWSleepUw2.Current.InBed();
    }

    /// <summary>RectLook with look -1: the bridge, the gravestone and the plaque speak through the look (USEITEMS.C:913).</summary>
    public override void RectLook(UWObject pOPicture)
    {
        SayLook(pOPicture);
    }

    /// <summary>The second game's dispatch never reaches burning incense (IUWUseVariant.Unique).</summary>
    public override void BurnIncense(UWObject pOIncense)
    {
    }

    /// <summary>The second game has no silver tree (IUWUseVariant.IsSilverTree).</summary>
    public override bool TakeSilverTree(UWObject pOTree)
    {
        return false;
    }

    /// <summary>UseRune: the flam rune burns and explodes, the tym rune holds the player; it is gone either way.</summary>
    public override void TouchRune(UWObject pORune)
    {
        UWPlayerSpellHost lOHost = UWPlayerCasting.Host;

        if (lOHost != null)
            UWRuneRulesUw2.Touch(pORune, null, lOHost);
    }

    /// <summary>UseObj's checkSpell for a thing used in the world (how 0, UWCarriedSpellRulesUw2.CheckSpellInWorld): the
    /// thing itself casting on the player, without the wait between casts.</summary>
    public override void CheckSpell(UWObject pOThing)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        if (UWGameScreenUw2.Current != null && lOLoader != null && lOLoader.CurrentLevel != null)
            UWCarriedSpellRulesUw2.CheckSpellInWorld(pOThing, lOLoader.CurrentLevel.Masterlist, UWPlayerCasting.OnPlayer);
    }
    /// <summary>UseCont: the bag opens in the pack's rows.</summary>
    public override void OpenContainer(UWObject pOBag)
    {
        if (UWSessionControllerUw2.Current != null && UWSessionControllerUw2.Current.Inventory != null)
            UWSessionControllerUw2.Current.Inventory.TryOpenContainer(pOBag);
    }

    /// <summary>The rune bag (class 0xF) slides the panel to the runes (OpenTheBag); the modern scheme opens the rune
    /// panel on its Runes tab (UWGameScreenUw2.OpenRuneBag).</summary>
    public override void OpenRuneBag(UWObject pORuneBag)
    {
        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.OpenRuneBag(pORuneBag);
    }

    /// <summary>UseKey: a key or the lockpick asks for its lock (UWPlayerUseOn.Begin); UseUtil's and UseMagic's tools
    /// and UseUnique's key gems ask for their target (UWToolUseUw2).</summary>
    public override void BeginUseOnCarried(UWObject pOTool)
    {
        if (UWToolRulesUw2.IsKeyOrLockpick(pOTool))
            UWPlayerUseOn.Current.Begin(pOTool, msFrom);
        else
            UseTool(pOTool);
    }

    /// <summary>checkSpell with how 1 (UWCarriedSpellRulesUw2.CheckSpell): the spell in a ring or a jewel, with the wait
    /// between casts; the refusal's line or the runes after it.</summary>
    public override bool CheckCarriedSpell(UWObject pOThing)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession == null)
            return false;

        UWCarriedSpellRulesUw2.CastEnum leCast = UWCarriedSpellRulesUw2.CheckSpell(pOThing, null, UWCarriedUseUw2.CastClock, CastFromThing);

        UWCarriedUseUw2.AfterCast(lOSession, this, leCast);

        return leCast == UWCarriedSpellRulesUw2.CastEnum.Cast;
    }

    public override void OpenMap()
    {
        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.OpenMap();
    }

    /// <summary>The second game reads through ShowReading.</summary>
    public override bool ReadBook(UWObject pOBook)
    {
        return false;
    }

    public override void ShowReading(UWObject pOBook, UWReadRulesUw2.Reading pORead)
    {
        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.ShowReading(pOBook, pORead);
    }

    /// <summary>The second game's bodies are the core's (UWCarriedUseUw2).</summary>
    public override IUWItemUseHost CarriedHost(UWObject pOThing)
    {
        return null;
    }

    public override void SleepInBedroll()
    {
        if (UWSleepUw2.Current != null)
            UWSleepUw2.Current.InBedroll();
    }

    /// <summary>UseMagic, UseUtil and UseUnique from the pack: leeches, the instruments, the fishing pole, the bottle, the
    /// horn, and the tools that ask for their target (UWToolUseUw2.Use).</summary>
    public override void UseTool(UWObject pOTool)
    {
        UWGameSession lOSession = UWGameSession.Current;

        if (lOSession != null && UWGameScreenUw2.Current != null && UWSessionControllerUw2.Current != null)
            UWToolUseUw2.Use(pOTool, lOSession.World.Data, UWSessionControllerUw2.Current.Inventory, UWGameScreenUw2.Current.gameObject, msFrom);
    }

    public override void PassOut()
    {
        if (UWSleepUw2.Current != null)
            UWSleepUw2.Current.PassOut();
    }

    /// <summary>The look's lines through the shared look (UWLookService.SayLook).</summary>
    public override void SayLook(UWObject pOThing)
    {
        UWEntityInfo lOEntity = fEntityOf(pOThing);

        if (lOEntity != null && UWAttackUw2.Current != null && UWAttackUw2.Current.Look != null)
            UWAttackUw2.Current.Look.SayLook(lOEntity);
    }

    /// <summary>The sentences, then SpecialLook's BookLook: a carried book or scroll is read with its look (the inventory's
    /// look has detail).</summary>
    public override void SayCarriedLook(UWObject pOThing)
    {
        if (UWAttackUw2.Current != null && UWAttackUw2.Current.Look != null)
            UWAttackUw2.Current.Look.AddItemLookMessages(pOThing);

        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.ShowReading(pOThing, UWReadRulesUw2.Look(pOThing));
    }

    /// <summary>The screen opens the conversation and the game holds for it (UWSessionControllerUw2.OpenConversation).</summary>
    public override bool OpenConversation(UWNpc pOPartner, int piSlot)
    {
        return UWSessionControllerUw2.Current != null && UWSessionControllerUw2.Current.OpenConversation(pOPartner, piSlot);
    }

    public override void ShowRunes()
    {
        if (UWGameScreenUw2.Current != null)
            UWGameScreenUw2.Current.ShowRunes();
    }

    /// <summary>The second game's second halves need no item application host (UWUseOn.ActOnUw2).</summary>
    public override IUWItemActionHost ActionHost => null;
}

/// <summary>What the first game's item applications ask of the scene (IUWItemActionHost, G-b2; UWItemTargetUse's until
/// G-f3e-3b): Interaction's scroll, the trap hosts' set-off and trigger chain, its conversation.</summary>
public sealed class UWItemActionHostUw1 : IUWItemActionHost
{
    private readonly Interaction mOInteraction;

    public UWItemActionHostUw1(Interaction pOInteraction)
    {
        mOInteraction = pOInteraction;
    }

    public void Say(int piGeneralString)
    {
        if (mOInteraction != null)
            mOInteraction.AddGeneralMessage(piGeneralString);
    }

    public bool SetOff(UWTriggerKind peKind, UWObject pOThing)
    {
        return mOInteraction != null
            && UWTriggerSystem.SetOff(peKind, pOThing, UWTrapRules.Setter.Player);
    }

    public bool FireTrigger(UWObject pOTrigger)
    {
        return mOInteraction != null && mOInteraction.LevelLoader != null
            && UWTriggerSystem.FireTraps(pOTrigger, null);
    }

    public void TalkTo(UWNpc pOPartner, int piConversation)
    {
        if (mOInteraction != null && !mOInteraction.TryTalkToNpcData(pOPartner))
            mOInteraction.BeginConversation(piConversation);
    }
}
