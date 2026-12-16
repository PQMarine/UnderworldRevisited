using System.Collections;
using UnityEngine;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// What happens when the player's vitality reaches zero - after UW.EXE
/// DeathAndResurrection_ovr143_1610 and Resurrection_ovr143_1521 (built with the silver tree,
/// per user, 2026-09-14). Until then nothing happened at all at zero vitality.
///
///   Talisman counter (quest 36) is 0     vitality 4, no death (UW.EXE checks PLAYER.DAT 0x6D).
///   Always                               death music, experience minus 1/8, the object in
///                                        hand is dropped, bones (0xC2 + 0..4) where the player
///                                        died.
///   Silver tree planted, not on level 9  cutscene 0x102 (skulls and tree), then to the tree's
///                                        level and onto the tree; vitality = max - 2 - (0..2)
///                                        (max if max <= 8), mana = max - (2 + max/8) (max if
///                                        max <= 8), poison and running spells end.
///   Otherwise                            final death: cutscene 0x103, then the main menu
///                                        (DeathEndGame(1); reference: ReturnToMainMenu).
///
/// Not rebuilt: the palette effect before the cutscene (stub114_48). The death cutscenes are in
/// normal colours in the original, not red (per user, 2026-09-14), and play inside the viewport.
///
/// AN EVENT, NOT A POLL (cleanup step 4.3, 2026-10-17): the vitals raise Died when the hit points
/// cross to zero; this marks the death pending and handles it on its next frame, once the world
/// is there and no victory runs - as the poll waited for them. The decision and the numbers are
/// UWDeathRules' (engine-free). SINCE PHASE E STEP E4-3 (2026-12-06) the detection is the session's
/// (UWGameSession.StepDeathDetection, UWDeathWatch); this loop runs the flow when it says a death is due.
///
/// A SEAT SINCE CLEANUP PLAN 2 STEP E10c (2026-12-12): the flow is the core's UWDeathFlow with the first game's rows
/// (UWDeathVariantUw1: the gates, the loss, the bones, the tree's place); this is what it asks of the scene
/// (IUWDeathSeat) - the music, the fight and the cursor, the bones put down, the clock, the cutscene waited for frame by
/// frame as the coroutine did, the move, the flasks and theme 4, the menu.
/// </summary>
// After the frame's damage and the victory check: a death is handled in its frame (UWUpdateOrder,
// cleanup 4.7).
[DefaultExecutionOrder(UWUpdateOrder.Death)]
public class UWDeath : MonoBehaviour, IUWTickLoop, IUWDeathSeat
{
    /// <summary>Music theme after the resurrection (UW.EXE ChangeThemeMusic(4)).</summary>
    private const int ResurrectionTheme = 4;

    /// <summary>The session a death of this seat ran in (UWSessionFlow, E10b): a flow cut off with the scene takes its mark
    /// back there.</summary>
    private UWGameSession mODyingIn;

    private UWLevelLoader mOLoader;

    private UWCharacter mOCharacter;

    private void OnDestroy()
    {
        if (mODyingIn != null && mODyingIn.Flow.IsDying)
            mODyingIn.Flow.EndDeath();

        mODyingIn = null;
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Death);
    }

    /// <summary>The death's stage of the game tick (phase E step E4-11): the session's detection (E4-3) - a pending death
    /// where the world is there and no victory runs, due if the hit points are still at zero; the flow is the core's.</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        if (mOLoader == null)
            mOLoader = GetComponent<UWLevelLoader>();

        if (mOCharacter == null)
            mOCharacter = UWScene.Character;

        return true;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbDue)
    {
        if (!pbDue)
            return;

        UWGameSession lOSession = UWGameSession.Current;
        UWLevelLoader lOLoader = mOLoader;

        mODyingIn = lOSession;

        new UWDeathFlow(lOSession, lOSession.Game.Death, this, new UWDeathFacts
        {
            Level = lOLoader.CurrentLevelIndex + 1,
            LevelCount = lOLoader.LevelCount,
            CurrentLevel = lOLoader.CurrentLevel,
            LevelAt = piIndex => lOLoader.UWDataImporter != null ? lOLoader.UWDataImporter.Levels[piIndex] : null,
            Vitals = mOCharacter.Vitals
        }).Run();
    }

    // ------------------------------------------------- IUWDeathSeat

    void IUWDeathSeat.PutInJail(UWDeathFacts pOFacts)
    {
        Debug.LogError("[UWDeath] The first game has no jail.");
    }

    void IUWDeathSeat.WakeFromVoid()
    {
        Debug.LogError("[UWDeath] The first game has no Void to wake from.");
    }

    void IUWDeathSeat.DeathMusic()
    {
        UWAudioService.MusicUw1?.Request(UWMusicSelector.DeathTheme);
    }

    void IUWDeathSeat.EndFight()
    {
        Interaction lOInteraction = UWScene.Interaction;

        if (lOInteraction != null)
            lOInteraction.IsCombatModeActive = false;
    }

    void IUWDeathSeat.DropCursorThing()
    {
        UWInventory lOInventory = UWScene.Inventory;

        if (lOInventory != null && lOInventory.CursorItem != null)
            lOInventory.DropCursorItemInWorld(fFloorUnderThePlayer(), false);
    }

    /// <summary>put_at at the player's own spot (SKILLS.C): drop_around_place's Obj_AddEnd, the tail of the tile's list
    /// (2026-10-18).</summary>
    /// <summary>player_is_dead's bones (uw1 SKILLS.C:852-859): put_at the player's place, then the player object's height,
    /// owner 0x3F and the player's fine place (E10f D59; ours kept the spawn's fine place and owner 0 until then).</summary>
    void IUWDeathSeat.LeaveBones(int piObjectId)
    {
        Vector3 lOFloor = fFloorUnderThePlayer();
        UWTilePos lOTile = mOLoader.WorldPositionToTile(mOCharacter.transform.position);
        UWObject lOBones = null;

        if (!mOLoader.SpawnObjectById(piObjectId, lOTile.X, lOTile.Y, 0, -1, lOFloor, UWWorldEdit.Arrival.PutDown, o => lOBones = o)
            || lOBones == null)
            return;

        UWPlayerMotion lOMotion = UWGameSession.Current.PlayerState.Motion;

        lOBones.Owner = (ushort)UWEndgameRules.BonesOwner;

        if (lOMotion != null)
        {
            lOBones.ZPos = lOMotion.FeetZPos;
            lOBones.XPos = (ushort)((lOMotion.Params.X & 0xFF) >> 5);
            lOBones.YPos = (ushort)((lOMotion.Params.Y & 0xFF) >> 5);
        }

        mOLoader.RedrawObject(lOBones);
    }

    private Vector3 fFloorUnderThePlayer()
    {
        Vector3 lOPlace = mOCharacter.transform.position;

        return new Vector3(lOPlace.x, mOLoader.GetFloorHeightAt(lOPlace), lOPlace.z);
    }

    /// <summary>The world stands still while the cutscene runs.</summary>
    void IUWDeathSeat.HoldClock()
    {
        UWGameClock.Hold(UWGameClock.DeathHold);
    }

    void IUWDeathSeat.ReleaseClock()
    {
        UWGameClock.Release(UWGameClock.DeathHold);
    }

    /// <summary>Waited for frame by frame on this seat, the flow goes on in the frame after its end (as fDie's coroutine
    /// did until E10c); without a cutscene player at once.</summary>
    void IUWDeathSeat.PlayCutscene(int piCutscene, System.Action pfThen)
    {
        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;

        if (lOPlayer == null)
        {
            pfThen();

            return;
        }

        StartCoroutine(fWaitForCutscene(lOPlayer, piCutscene, pfThen));
    }

    private IEnumerator fWaitForCutscene(UWIntroPlayer pOPlayer, int piCutscene, System.Action pfThen)
    {
        bool lbDone = false;

        pOPlayer.PlayCutscene(piCutscene, () => lbDone = true);

        while (!lbDone)
            yield return null;

        pfThen();
    }

    bool IUWDeathSeat.Black(System.Action pfAtBlack)
    {
        return UWViewBlack.Current != null && UWViewBlack.Current.Blink(pfAtBlack, null);
    }

    void IUWDeathSeat.Travel(UWTravelTarget pOPlace)
    {
        mOLoader.Travel(pOPlace);
    }

    /// <summary>The rest of Resurrection_ovr143_1521: the flasks fill again, theme 4.</summary>
    void IUWDeathSeat.AfterReturn(UWTravelTarget pOPlace)
    {
        mOCharacter.Flasks.StartFlaskFill();

        UWAudioService.MusicUw1?.Request(ResurrectionTheme);
    }

    /// <summary>The game is over: the main menu with a session of its own (UWGameStart.LeaveToMainMenu, 2026-11-28; until then
    /// the world stayed frozen behind it).</summary>
    bool IUWDeathSeat.LeaveToMenu()
    {
        if (UWScene.MainMenu == null)
            return false;

        UWGameStart.LeaveToMainMenu();

        return true;
    }
}
