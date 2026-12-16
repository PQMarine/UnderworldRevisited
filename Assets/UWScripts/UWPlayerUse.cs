using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// What a game gives the player's use controller (UWPlayerUse): its lines, its pack, its lock and trap rules where they
/// differ (cleanup plan 2 phase E2, E7c, 2026-12-10; D42 (a): the shared sequences once, the differing rules as the seat's
/// rows). The first game's is UWUseSeatUw1, the second game's UWUseSeatUw2.
/// </summary>
public interface IUWUseSeat
{
    /// <summary>A line to the game's scroll (the first game's message scroll, the second game's).</summary>
    void Say(string psLine);

    /// <summary>The pack the automatic key is searched in.</summary>
    UWInventoryModel Inventory { get; }

    /// <summary>The automatic key used on the door: the first game's unlock as UseKeyOn's state change, the second
    /// game's through its lock rule with the unlock triggers (UWLockUseUw2.UnlockDoorWithKey). True when it came
    /// unlocked.</summary>
    bool UnlockWithKey(UWObject pOKey, UWDoor pODoor);

    /// <summary>The line when no door is named: the first game's "msg.door.locked", the second game's
    /// "hud.uw2.door_locked".</summary>
    string LockedFallbackKey { get; }

    /// <summary>After the locked line: the second game's play_effect(0x2D) at the door (uw2 USEITEMS.C:894), the first
    /// game none (uw1 USEITEMS.C:966-973).</summary>
    void AfterLockedLine(UWDoor pODoor);

    /// <summary>UseObj's tail after the door's handler: the first game's a_use trigger in the door's chain
    /// (UWTriggerSystem.TryFireSwitch, the talking door), the second game's checkTrap with mode 4 and checkSpell.</summary>
    void AfterDoorUse(UWObject pODoor);

    /// <summary>player_grabbed: the core's UWTheftRules.ThingGrabbed for both games since E9a; the seat gives the lines'
    /// channel.</summary>
    void ReportGrabbed(UWObject pOItem);

    // ------------------------------------------------- Spill and dump, the light, repair (E7e)

    /// <summary>damage_object's checkTrap with mode 4 for a destroyed static thing, before remove_object: the first
    /// game's use triggers of the thing's chain in order (UWSpillRules.UseTriggers), the second game's CheckTrapUw2
    /// with the use mode at the thing's tile.</summary>
    void FireDestroyedUseTriggers(UWEntityInfo pOEntity);

    /// <summary>After DumpTheBag's drop_link_chain: the second game's player_did_bad(owner) (uw2 USEITEMS.C:816), the
    /// first game nothing (uw1 USEITEMS.C:1198).</summary>
    void AfterDump(int piOwner);

    /// <summary>After a light is lit: the second game's play_effect_here(0x20) (uw2 UseLight), the first game no
    /// sound (uw1 UseLight).</summary>
    void AfterLit();

    /// <summary>A yes/no question is up (wyorn).</summary>
    bool IsAsking { get; }

    /// <summary>The game's yes/no question on its scroll.</summary>
    void AskYesNo(string psQuestion, System.Action<bool> pOAnswered);

    /// <summary>Before the repair's attempt: the first game shows the anvil (runcutscene(0x104), uw1 event/WORLDEV.C
    /// repair_item) and goes on when it ended, the second game goes on at once (its repair_item has no picture).</summary>
    void ShowAnvil(System.Action pOThen);

    /// <summary>The repair's time: the first game adds the minutes to the game clock, the second game's pass_time
    /// with the schedules catching up.</summary>
    void PassMinutes(int piMinutes);

    // ------------------------------------------------- Disarm (E7f)

    /// <summary>The game's disarm of the trap on a thing with a skill (D42 (a): the rules differ): the first game's
    /// UWTrapDisarming.Disarm, the second game's RemoveTrap; both say their lines and set a fumbled trap off.</summary>
    void DisarmTrap(UWObject pOThing, int piSkill);
}

/// <summary>
/// THE PLAYER'S USE CONTROLLER (cleanup plan 2 phase E2, E7c, 2026-12-10; D42 (a)): the sequences both games share,
/// once, over the game's IUWUseSeat - as UWPlayerAttackHost (E5d) and UWPlayerSpellHost (E6c) are for the attack and the
/// spells. E7c: THE DOOR (UseRect's minor 0 in both originals, uw1 and uw2 obj/USEITEMS.C) with the modern
/// scheme's automatic key, the locked line, the toggle and UseObj's tail, and the theft row. E7e (2026-12-11): THE
/// CONTAINER IN THE WORLD (UseCont, DumpTheBag and remove_object's two container branches), THE LIGHT and THE REPAIR.
/// E7f: THE DISARM's one entry (the rule is the seat's). One per game for the run (Current); it reads everything at the
/// call. The use-on mode is UWPlayerUseOn (E7d); the reach is the core's UWPlayerReach (E7f).
/// THE CLASSIC SCHEME has no automatic key: a key is used by hand through the use mode (UWItemTargetUse in the first
/// game, UseThing in the second), which unlocks or locks the lock without opening the door (confirmed by user).
/// </summary>
public sealed class UWPlayerUse
{
    private static UWPlayerUse msFirst;

    private static UWPlayerUse msSecond;

    private readonly IUWUseSeat mISeat;

    private UWPlayerUse(IUWUseSeat pISeat)
    {
        mISeat = pISeat;
    }

    /// <summary>The running game's player as a user of things.</summary>
    public static UWPlayerUse Current
    {
        get
        {
            if (UWGameSession.Current != null && UWGameSession.Current.Game.Game == UWGame.Uw2)
                return msSecond ?? (msSecond = new UWPlayerUse(new UWUseSeatUw2()));

            return msFirst ?? (msFirst = new UWPlayerUse(new UWUseSeatUw1()));
        }
    }

    private static UWLevelLoader fLoader => UWScene.LevelLoader;

    private static DataImport fData => fLoader != null ? fLoader.UWDataImporter : null;

    /// <summary>
    /// THE AUTOMATIC KEY'S SEARCH, the same in both games (the first game's UWWorldUse.KeyAtHand and the second game's
    /// UWLockUseUw2.KeyAtHand until E7c): the key in the pack, in bags too, that fits a closed, locked door - null for none
    /// or for a door that is open or not locked. The door's use and the crosshair's key name (GitHub issue 30) ask it.
    /// </summary>
    public static UWObject KeyAtHand(UWDoor pODoor, UWInventoryModel pOInventory, UWLevelLoader pOLoader)
    {
        if (pODoor == null || !pODoor.IsClosed || !pODoor.IsLocked || pOInventory == null || pOLoader == null
            || pOLoader.CurrentLevel == null)
            return null;

        return UWObjectMechanics.FindMatchingKey(pOInventory.Backpack, pODoor.LockId, pOLoader.CurrentLevel.Masterlist);
    }

    /// <summary>
    /// USING A DOOR (UseRect's minor 0, the same in both originals): a closed door asks its lock (checkLock with key 0) -
    /// locked, "The &lt;name&gt; is locked." (the second game with the rattle), else it opens; an open one closes, whatever
    /// its lock (UWDoorRules.Use; the second game asked the lock of an open door too until E7c, which its UseRect does
    /// not). THE MODERN SCHEME'S AUTOMATIC KEY (UWWorldUse.KeyUsedAutomatically) comes first: a carried key that fits
    /// unlocks the closed door and names itself (GitHub issue 30), then the door opens. UseObj's tail runs after every
    /// outcome (the seat's AfterDoorUse). pODoor null: only the tail, as the first game's use did for a door object
    /// without its mover.
    /// </summary>
    public void UseDoor(UWDoor pODoor, UWObject pODoorObject)
    {
        if (pODoor != null)
            fUseDoor(pODoor);

        if (pODoorObject != null)
            mISeat.AfterDoorUse(pODoorObject);
    }

    private void fUseDoor(UWDoor pODoor)
    {
        DataImport lOData = fData;
        UWObject lOKey = UWWorldUse.KeyUsedAutomatically ? KeyAtHand(pODoor, mISeat.Inventory, fLoader) : null;

        switch (UWDoorRules.Use(pODoor.IsClosed, pODoor.IsSpiked, pODoor.IsLocked, true, lOKey != null))
        {
            case UWDoorRules.UseOutcome.Locked:
                fSayLocked(pODoor, lOData);

                return;

            case UWDoorRules.UseOutcome.UnlockAndOpen:
                if (!mISeat.UnlockWithKey(lOKey, pODoor))
                {
                    fSayLocked(pODoor, lOData);

                    return;
                }

                // THE KEY SAYS ITS NAME (GitHub issue 30, 2026-11-10, per user: "seeing that a key is used cannot hurt").
                if (lOData != null)
                    mISeat.Say(UWText.Sentence(lOData, "msg.door.unlocked_with", UWText.TheObject(lOData, lOKey.ID, UWGrammarCase.Dative)));

                break;
        }

        // The open trigger (an_open in the door's chain) is UWDoor.Toggle's, fired on opening.
        pODoor.Toggle(UWTrapRules.Setter.Player);
    }

    /// <summary>"The &lt;name&gt; is locked." (uw1 USEITEMS.C:966-973, uw2 :890-895) and the game's rattle.</summary>
    private void fSayLocked(UWDoor pODoor, DataImport pOData)
    {
        mISeat.Say(pODoor.Data != null && pOData != null
            ? UWItemMessages.IsLocked(pOData, pODoor.Data.ID) : UWText.T(mISeat.LockedFallbackKey));
        mISeat.AfterLockedLine(pODoor);
    }

    /// <summary>player_grabbed of the game (D42 (a): the rules differ, the seat's row).</summary>
    public void ReportGrabbed(UWObject pOItem)
    {
        mISeat.ReportGrabbed(pOItem);
    }

    private static UWGame fGame => UWGameSession.Current != null ? UWGameSession.Current.Game.Game : UWGame.Uw1;

    // ------------------------------------------------- Spill and dump (E7e)

    /// <summary>
    /// USING A CONTAINER IN THE WORLD (UseCont with how 0, the same in both originals: uw1 obj/USEITEMS.C:1216, uw2
    /// :579; until E7e the first game's UWWorldUse.SpillWorldContainer and the second game's UWWorldViewUw2.fDumpTheBag):
    /// a barrel, chest or bag puts its contents openly onto the floor instead of opening a panel (per user on the
    /// original, 2026-09-15). A locked one says "The &lt;name&gt; is locked." - also with nobody using it, the smashed
    /// chest with a second lock (SpillDestroyedContainer) - else it is emptied (DumpTheBag), the player told only when
    /// the player did the using. A used container fires no use trigger of its own here: UseObj's checkTrap comes after
    /// the handler, when the chain is already down (decision 25, per user on the original 2026-10-12; UWSpillRules).
    /// </summary>
    public void UseContainer(UWEntityInfo pOEntity, bool pbByPlayer)
    {
        UWObject lOBag = fBagOf(pOEntity);

        if (lOBag == null)
            return;

        if (UWSpillRules.FindLockedLock(lOBag.Contents) != null)
        {
            mISeat.Say(UWItemMessages.IsLocked(fData, lOBag.ID));

            return;
        }

        DumpTheBag(pOEntity, pbByPlayer);
    }

    /// <summary>
    /// DumpTheBag (uw1 obj/USEITEMS.C:1198, uw2 :816; no lock test, that is UseCont's): the whole chain goes down around
    /// the bag (drop_link_chain: 6 eighths each way, which can reach the next tile, and not onto the containers standing
    /// there - per user 2026-09-16; UWSpill, UWScatterRules), the lock and the triggers too in the first game, the locks
    /// freed first in the second (UWSpillRules.LocksFreedOnSpill). The second game then counts it as a bad deed with the
    /// owner of a container that can have one (the seat's AfterDump). With pbToPlayer the line: "The &lt;name&gt; is
    /// empty." when nothing came out (per user 2026-09-16: using an empty chest or barrel prints it in the original), and
    /// the second game's "You empty the &lt;name&gt;." when something did. Without pbToPlayer nothing is said: a bag
    /// burnt or struck to pieces.
    /// </summary>
    public void DumpTheBag(UWEntityInfo pOEntity, bool pbToPlayer)
    {
        UWObject lOBag = fBagOf(pOEntity);

        if (lOBag == null)
            return;

        UWLevelLoader lOLoader = fLoader;
        DataImport lOData = fData;
        UWGame leGame = fGame;
        int liOwner = lOData.CommonObjectProperties != null && lOData.CommonObjectProperties.TryGet(lOBag.ID, out UWCommonObjectProperties.Entry lOEntry)
            && lOEntry.CanHaveOwner ? lOBag.Owner : 0;
        int liDumped = UWSpill.Apply(lOLoader, lOBag, UWSpillRules.Partition(lOBag.Contents, UWSpillRules.LocksFreedOnSpill(leGame)),
            pOEntity.transform.position, lOLoader.WorldPositionToTile(pOEntity.transform.position), true);

        mISeat.AfterDump(liOwner);

        if (UWSpillRules.AnnouncesEmptied(leGame, liDumped, pbToPlayer))
            mISeat.Say(UWItemMessages.Emptied(lOData, lOBag.ID));
        else if (UWSpillRules.AnnouncesEmpty(liDumped, pbToPlayer))
            mISeat.Say(UWItemMessages.IsEmpty(lOData, lOBag.ID));
    }

    /// <summary>
    /// A SMASHED OR BURNT CHEST OR BARREL (damage_object's checkTrap with mode 4, then remove_object's branch; uw1 and
    /// uw2 combat/DAMAGE.C; until E7e the first game's SpillWorldContainer with pbFromDamage and the second game's
    /// UWWorldViewUw2.SpillDestroyedContainer): its use triggers fire while the chain is whole; the second game's chest
    /// with word 0 bit 13 then only breaks (UWSpillRules.DestroyedChestOnlyBreaks); else it loses ONE lock
    /// (remove_lock(obj, 0), the lock freed, not spilled) and is used by no one (UseCont(0, obj, 0)) - a second lock
    /// still locked says "The ... is locked." and keeps the contents, else they spill without a line (2026-10-12; the
    /// second game per user 2026-11-21, SAVE2 on level 3: the chest at 60/45 broke and nothing came out).
    /// </summary>
    public void SpillDestroyedContainer(UWEntityInfo pOEntity)
    {
        UWObject lOBag = fBagOf(pOEntity);

        if (lOBag == null)
            return;

        mISeat.FireDestroyedUseTriggers(pOEntity);

        if (UWSpillRules.DestroyedChestOnlyBreaks(fGame, lOBag.DoorDirection))
            return;

        UWSpillRules.TakeFirstLock(lOBag.Contents);
        UseContainer(pOEntity, false);
    }

    /// <summary>
    /// A BAG DESTROYED BY FIRE OR A STRIKE that the fate did not spare (remove_object's container branch after
    /// Obj_Elem_Fate(10), UWObjectDamageRules.DestroyedBagIsSpared): its use triggers fire first (damage_object's
    /// checkTrap with mode 4), then it is dumped without a lock test and without a line (DumpTheBag(obj, 0)). Until E7e
    /// the second game's burnt bag fired no trigger; damage_object is the same in both originals.
    /// </summary>
    public void SpillDestroyedBag(UWEntityInfo pOEntity)
    {
        if (fBagOf(pOEntity) == null)
            return;

        mISeat.FireDestroyedUseTriggers(pOEntity);
        DumpTheBag(pOEntity, false);
    }

    /// <summary>The use triggers of a destroyed thing that is not used when destroyed (damage_object's checkTrap with
    /// mode 4; the nightstand, whose chain is then freed).</summary>
    public void FireDestroyedUseTriggers(UWEntityInfo pOEntity)
    {
        if (pOEntity != null && pOEntity.ObjectData != null)
            mISeat.FireDestroyedUseTriggers(pOEntity);
    }

    /// <summary>The entity's object with its chain loaded; null without a thing, a level or the game data.</summary>
    private static UWObject fBagOf(UWEntityInfo pOEntity)
    {
        UWLevelLoader lOLoader = fLoader;
        UWObject lOBag = pOEntity != null ? pOEntity.ObjectData : null;

        if (lOBag == null || lOLoader == null || lOLoader.CurrentLevel == null || lOLoader.UWDataImporter == null)
            return null;

        lOBag.EnsureContentsLoaded(lOLoader.CurrentLevel.Masterlist);

        return lOBag;
    }

    // ------------------------------------------------- The light (E7e)

    /// <summary>
    /// A CARRIED LIGHT IS LIT OR PUT OUT (UseLight of both originals; the rule is UWItemUse.ToggleLight): the lines go
    /// to the game's scroll, and the game's sound follows the lighting (the seat's AfterLit). The first game's use row
    /// comes here through its host (IUWItemUseHost.ToggleLight), the second game's carried use directly.
    /// </summary>
    public bool ToggleLight(UWObject pOItem)
    {
        DataImport lOData = fData;

        return UWItemUse.ToggleLight(pOItem, lOData, mISeat.Inventory, piString => mISeat.Say(UWText.General(lOData, piString)),
            mISeat.AfterLit);
    }

    // ------------------------------------------------- Repair (E7e)

    /// <summary>
    /// THE ANVIL ON A CARRIED THING (UseAnvilOn and repair_item, the same in both originals but for the picture and the
    /// clock: uw1 event/WORLDEV.C:666, uw2 :1047; until E7e Interaction.TryRepairItem and UWToolUseUw2.fAnvil).
    ///
    /// THE ESTIMATE is a pure calculation, not a check: durability minus skill plus fifteen, and from that one of five
    /// words from "trivial" to "very difficult" (UWRepairRules.TryGetQuestion). It reveals nothing the player could not
    /// work out themselves and uses nothing up. WHAT CANNOT BE REPAIRED (a durability from 0x80, negative as a signed
    /// number) says "You cannot repair that.". The question works like every yes/no question of the game; nothing while
    /// one is up.
    ///
    /// THE ATTEMPT after a yes: the first game shows the anvil first (the seat's ShowAnvil); then do_repair's rolls
    /// (UWRepairRules.Attempt, brought to the original on 2026-10-15), the noise 0xF, the time passed, the line, and a
    /// destroyed thing leaves the pack as a whole.
    /// </summary>
    public void Repair(UWObject pOItem)
    {
        DataImport lOData = fData;
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

        if (pOItem == null || lOData == null || lOVitals == null || mISeat.IsAsking)
            return;

        UWGame leGame = lOData.GameData.Profile.Game;
        int liSkill = lOVitals.GetSkill(UWPlayerData.Skill.Repair);

        if (!UWRepairRules.TryGetQuestion(pOItem, lOData, liSkill, leGame, out string lsQuestion))
        {
            mISeat.Say(UWText.General(lOData, UWRepairRules.CannotRepairMessageOf(leGame)));

            return;
        }

        mISeat.AskYesNo(lsQuestion, pbYes =>
        {
            if (pbYes)
                mISeat.ShowAnvil(() => fRepair(pOItem, liSkill));
        });
    }

    /// <summary>repair_item after the yes, with the skill of the question (the original hands it in).</summary>
    private void fRepair(UWObject pOItem, int piSkill)
    {
        DataImport lOData = fData;
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;
        UWInventoryModel lOInventory = mISeat.Inventory;

        if (lOData == null || lOVitals == null)
            return;

        UWRepairRules.Result lOResult = UWRepairRules.Attempt(pOItem, lOData, piSkill, lOData.GameData.Profile.Game);

        // Repairing is loud (playerdat->noise = 0xF).
        lOVitals.MakeNoise(UWRepairRules.RepairNoise);

        // A REPAIR TAKES TIME - see UWRepairRules.Attempt for the minutes.
        mISeat.PassMinutes(lOResult.Minutes);

        if (!string.IsNullOrEmpty(lOResult.Message))
            mISeat.Say(lOResult.Message);

        // A destroyed item leaves the inventory as a whole, via RemoveItem, which also finds it inside closed
        // containers. TryConsumeOne counted enchanted armour down instead of removing it: its quantity bit is set and the
        // field holds a special link of 512 or more (the leather cap in SAVE4: 719), so the item stayed on the paper
        // doll (per user, 2026-09-17). TryConsumeOne ignores such values now as well.
        if (lOResult.Destroyed && lOInventory != null)
            lOInventory.RemoveItem(pOItem);

        if (lOInventory != null)
            lOInventory.NotifyChanged();
    }

    // ------------------------------------------------- Disarm (E7f)

    /// <summary>
    /// THE PLAYER DISARMS THE TRAP ON A THING (the yes to "You found a trap! Do you wish to try to disarm it?" of both
    /// games' looks) with the Traps skill; the rule and its lines are the game's (the seat's DisarmTrap). Until E7f the
    /// first game's Interaction.DisarmTrap and the second game's call in UWWorldViewUw2.
    /// </summary>
    public void DisarmTrap(UWObject pOThing)
    {
        UWPlayerVitals lOVitals = UWSessionPlayer.CurrentVitals;

        DisarmTrap(pOThing, lOVitals != null ? lOVitals.GetSkill(UWPlayerData.Skill.Traps) : 0);
    }

    /// <summary>The disarm with a given skill: the Remove Trap spell's fixed 45 (obj_spells of both games; the spell's
    /// own detection is the caller's, it differs by game).</summary>
    public void DisarmTrap(UWObject pOThing, int piSkill)
    {
        if (pOThing != null)
            mISeat.DisarmTrap(pOThing, piSkill);
    }
}
