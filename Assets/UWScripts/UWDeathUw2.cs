using System.Collections;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

/// <summary>
/// WHEN THE SECOND GAME'S PLAYER DIES (UW2 plan phase 4; player_is_dead, the decision and the numbers are
/// UWDeathRulesUw2's). The vitals raise Died as they cross zero, as for UWDeath. Pending from the first game's
/// list: jail, the Ethereal Void, and the pits' fighters standing down. The death theme 7 (phase 5 part B); the final
/// death plays cutscene 0x103 in the view's window (phase 5 part D) and leaves for the main menu. SINCE PHASE E STEP E4-3
/// (2026-12-06) the detection is the session's (UWGameSession.StepDeathDetection, UWDeathWatch); this loop runs the flow.
/// A SEAT SINCE CLEANUP PLAN 2 STEP E10c (2026-12-12): the flow is the core's UWDeathFlow with the second game's rows
/// (UWDeathVariantUw2: jail, the Void, the pits, the loss, the gem's place); this is what it asks of the scene
/// (IUWDeathSeat) - the jail whole (D56 reworks it), the Void's wake, the theme, the fight and the cursor, the clock, the
/// final cutscene or a pause in its stead, the black, the move, do_gem's stain, automap, theme and line, the menu.
/// </summary>
public sealed class UWDeathUw2 : MonoBehaviour, IUWTickLoop, IUWDeathSeat
{
    /// <summary>In the final death cutscene's stead without a cutscene player, in seconds.</summary>
    private const float FinalPause = 1.5f;

    /// <summary>The session a death of this seat ran in (UWSessionFlow, E10b): a flow cut off with the scene takes its mark
    /// back there.</summary>
    private UWGameSession mODyingIn;

    /// <summary>The session player's vitals, the ones the session's detection listens to (the flow's).</summary>
    private UWPlayerVitals mOVitals;

    private void OnDestroy()
    {
        if (mODyingIn != null && mODyingIn.Flow.IsDying)
            mODyingIn.Flow.EndDeath();

        mODyingIn = null;
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.DeathUw2);
    }

    /// <summary>The death's stage of the game tick (phase E step E4-11): the session's detection (E4-3) - a pending death
    /// outside a conversation, due if the hit points are still at zero; the flow is this one's.</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        mOVitals = UWSessionPlayer.CurrentVitals;

        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbDue)
    {
        if (pbDue)
            fDie();
    }

    private void fDie()
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWGameSession lOSession = UWGameSession.Current;

        if (lOLoader == null || lOSession == null)
            return;

        Debug.Log("[Session] The player dies on level " + (lOLoader.CurrentLevelIndex + 1) + ".");

        mODyingIn = lOSession;

        mOFacts = new UWDeathFacts
        {
            Level = lOLoader.CurrentLevelIndex + 1,
            LevelCount = lOLoader.LevelCount,
            CurrentLevel = lOLoader.CurrentLevel,
            LevelAt = piIndex => lOLoader.UWDataImporter != null ? lOLoader.UWDataImporter.Levels[piIndex] : null,
            FileUw2 = lOSession.PlayerState.Record.FileUw2,
            Vitals = mOVitals
        };
        new UWDeathFlow(lOSession, lOSession.Game.Death, this, mOFacts).Run();
    }

    /// <summary>The death's facts while its flow runs (the waking stain's place is the return's, E10f D59).</summary>
    private UWDeathFacts mOFacts;

    // ------------------------------------------------- IUWDeathSeat

    void IUWDeathSeat.PutInJail(UWDeathFacts pOFacts)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;

        fPutInJail(lOLoader, UWGameSession.Current, pOFacts.Level);
    }

    /// <summary>punt_void.</summary>
    void IUWDeathSeat.WakeFromVoid()
    {
        UWSleepUw2.WakeFromVoid();
    }

    /// <summary>The death theme at once (load_new_music(MUSIC_DEATH), SKILLS.C:843; UW2 plan phase 5 part B).</summary>
    void IUWDeathSeat.DeathMusic()
    {
        UWAudioService.MusicUw2?.Load(UWMusicSelectorUw2.DeathTheme);
    }

    void IUWDeathSeat.EndFight()
    {
        UWAttackUw2 lOAttack = GetComponent<UWAttackUw2>();

        if (lOAttack != null)
            lOAttack.ClearFight();
    }

    void IUWDeathSeat.DropCursorThing()
    {
        if (UWWorldViewUw2.Current != null)
            UWWorldViewUw2.Current.DropCursorItem();
    }

    void IUWDeathSeat.LeaveBones(int piObjectId)
    {
        Debug.LogError("[UWDeathUw2] The second game leaves no bones.");
    }

    void IUWDeathSeat.HoldClock()
    {
        UWGameClock.Hold(UWGameClock.DeathHold);
    }

    void IUWDeathSeat.ReleaseClock()
    {
        UWGameClock.Release(UWGameClock.DeathHold);
    }

    /// <summary>The cutscene in the view's window (the final death's CS403, the skulls; UW2 plan phase 5 part D); without a
    /// cutscene player, or one that plays nothing, the world holds a moment in its stead.</summary>
    void IUWDeathSeat.PlayCutscene(int piCutscene, System.Action pfThen)
    {
        StartCoroutine(fWaitForCutscene(piCutscene, pfThen));
    }

    private IEnumerator fWaitForCutscene(int piCutscene, System.Action pfThen)
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;
        bool lbDone = false;

        if (lOPlayer != null)
            lOPlayer.PlayCutscene(piCutscene, () => lbDone = true);

        if (lOPlayer != null && lOPlayer.IsPlaying)
        {
            while (!lbDone && lOPlayer.IsPlaying)
                yield return null;
        }
        else
            yield return new WaitForSecondsRealtime(FinalPause);

        pfThen();
    }

    /// <summary>player_is_dead's fadeout3d(5) on the view's black.</summary>
    bool IUWDeathSeat.Black(System.Action pfAtBlack)
    {
        return UWViewBlack.Current != null && UWViewBlack.Current.Blink(pfAtBlack, null);
    }

    void IUWDeathSeat.Travel(UWTravelTarget pOPlace)
    {
        UWScene.LevelLoader.Travel(pOPlace);
    }

    /// <summary>The rest of do_gem: a blood stain on the place if it is open, the automap on, set_new_music(10)
    /// (SKILLS.C:696, after the level's walking choice), the line.</summary>
    void IUWDeathSeat.AfterReturn(UWTravelTarget pOPlace)
    {
        UWLevelLoader lOLoader = UWScene.LevelLoader;
        UWGameSession lOSession = UWGameSession.Current;
        int liX = pOPlace.TileX;
        int liY = pOPlace.TileY;
        UWLevel lOLevel = lOLoader.CurrentLevel;
        UWTile lOTile = lOLevel != null ? lOLevel.GetTile(liX, liY) : null;

        // do_gem's stain (uw2 SKILLS.C:697-709): in an open square, then the square's floor height and do_gem's fine place
        // (E10f D59; the square's centre until then).
        if (lOTile != null && lOTile.TileType == UWTile.TileTypeEnum.open)
        {
            Vector3 lOAt = new Vector3(UWUnits.TileCentreToWorldAxis(liX), 0f, UWUnits.TileCentreToWorldAxis(liY));
            UWObject lOStain = null;

            lOAt.y = lOLoader.GetFloorHeightAt(lOAt);

            if (lOLoader.SpawnObjectById(UWDeathRulesUw2.WakingStain, liX, liY, 0, -1, lOAt, UWWorldEdit.Arrival.PutDown, o => lOStain = o)
                && lOStain != null && mOFacts != null)
            {
                lOStain.ZPos = lOTile.FloorHeight / 2;   // tile->height << 3: ours keeps the height times 16
                lOStain.XPos = (ushort)mOFacts.StainFineX;
                lOStain.YPos = (ushort)mOFacts.StainFineY;
                lOLoader.RedrawObject(lOStain);
            }
        }

        UWAutomapStateUw2.TurnOn(lOSession.PlayerState.Record.FileUw2);

        UWAudioService.MusicUw2?.Request(UWMusicSelectorUw2.FollowTheme);
        UWGameScreenUw2.ClearScroll();
        UWGameScreenUw2.Say(UWText.Block(lOLoader.UWDataImporter, 1, UWDeathRulesUw2.RegainString + 1, string.Empty));
    }

    /// <summary>real_death(1) (UWEDIT.C:417): the menu.</summary>
    bool IUWDeathSeat.LeaveToMenu()
    {
        UWGameStart.LeaveToMainMenu();

        return true;
    }

    /// <summary>
    /// put_player_in_jail (uw2 event/WORLDEV.C:2283): the hit points set to the strength, a ninth of the experience gone,
    /// up to forty minutes passed (the schedules catch up), the cell at 0x2A/0x26, the guards calmed (attitude 2, goal 1)
    /// and quest 112, the level's creatures moved on as by a night, Lord British outside the cell, the cell's trigger,
    /// the fight left, theme 10. Not here: the door hack at the cell, which finds no door in the
    /// shipped level.
    /// </summary>
    private void fPutInJail(UWLevelLoader pOLoader, UWGameSession pOSession, int piLevel)
    {
        UWPlayerFile lOFile = pOSession.PlayerState.Record.FileUw2;
        UWWorld lOWorld = UWWorld.Of(pOLoader);

        Debug.Log("[Session] Killed by the castle's people: the player wakes in jail.");

        mOVitals.ApplyConversationValues(mOVitals.Hunger, mOVitals.Strength, mOVitals.CurrentMana, mOVitals.Poison);
        mOVitals.ChangeExperience(-UWDeathRulesUw2.ExperienceLoss(mOVitals.Experience), piLevel);
        // At once: pass_time reads the record next (the day clock), and the record is what comes back on the next tick.
        if (UWVitalsUw2.Current != null)
            UWVitalsUw2.Current.WriteToRecord();

        // FixBagArea (E10f D60): the classic panel's open bag closes, the backpack's rows come back. The modern scheme's bag
        // windows are a convenience and stay as they are.
        if (UWGameScreenUw2.IsClassicActive && UWSessionControllerUw2.Current.Inventory != null)
            UWSessionControllerUw2.Current.Inventory.CloseAllContainers();

        UWDeathRulesUw2.PassTime(lOFile, UWDeathRulesUw2.JailSeconds(UWPlayerRecordUw2.GameClock(lOFile), UWRandom.Next(UWOriginalRandom.Range)));

        // The vitals keep the clock and write it back on every tick: they take the new one.
        mOVitals.TakeClock(UWPlayerRecordUw2.GameClock(lOFile));
        UWScheduleHostUw2.RunAll();

        // No cursor drop: put_player_in_jail keeps what the pointer holds (no punt_mouse_obj; ours dropped it until E10f D56).
        UWLevel lOLevel = pOLoader.CurrentLevel;
        UWObjectClassProperties lOProperties = pOLoader.UWDataImporter != null ? pOLoader.UWDataImporter.ObjectClassProperties : null;

        UWDeathRulesUw2.CalmTheGuards(lOLevel, lOProperties, lOFile);

        if (lOWorld != null)
            lOWorld.LetTimePassForCreatures();

        UWNpc lOBritish = UWDeathRulesUw2.FindBritish(lOLevel);

        if (lOBritish != null && lOWorld != null)
        {
            bool lbFlier = lOProperties != null && lOProperties.TryGetCritter(lOBritish.ID, out UWObjectClassProperties.Critter lORow) && lORow.IsFlier;

            UWConversationRulesUw2.TeleportCritter(lOWorld, lOBritish, UWDeathRulesUw2.BritishTileX, UWDeathRulesUw2.BritishTileY, lbFlier);
            UWDeathRulesUw2.SendBritishHome(lOBritish);
        }

        IUWScheduleHost lOHost = UWScheduleHostUw2.ForTraps(pOLoader);

        if (lOHost != null && lOHost.Traps != null)
            UWTrapRulesUw2.FireTriggerAt(UWDeathRulesUw2.JailTriggerX, UWDeathRulesUw2.JailTriggerY, lOHost.Traps);

        UWAttackUw2 lOAttack = GetComponent<UWAttackUw2>();

        if (lOAttack != null)
            lOAttack.ClearFight();

        // put_player_in_jail's set_new_music(10) (WORLDEV.C:2291; UW2 plan phase 5 part B).
        UWAudioService.MusicUw2?.Request(UWMusicSelectorUw2.FollowTheme);

        // gruesome_door_hack(0x2A, 0x26) (E10f D61): the cell's square holds no door in the game's data, a mod's would open.
        if (UWLevelHacksUw2.GruesomeDoorHack(lOWorld, UWDeathRulesUw2.JailTileX, UWDeathRulesUw2.JailTileY))
            Debug.Log("[Session] A door on the cell's square: it opens.");

        // The move last, with its fade (E10f D56): do_teleport to the cell, then new_player_pos with NewPlyFade 3 after the
        // guards, the trigger and punt_fightmode (WORLDEV.C:2296-2314). Ours moved first, at once, until then.
        pOLoader.Travel(UWTravelTarget.Faded(UWDeathRulesUw2.JailLevel, UWDeathRulesUw2.JailTileX, UWDeathRulesUw2.JailTileY));
    }
}
