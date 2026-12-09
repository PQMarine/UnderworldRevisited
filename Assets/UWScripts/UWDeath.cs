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
/// </summary>
// After the frame's damage and the victory check: a death is handled in its frame (UWUpdateOrder,
// cleanup 4.7).
[DefaultExecutionOrder(UWUpdateOrder.Death)]
public class UWDeath : MonoBehaviour, IUWTickLoop
{
    private const int DeathCutscene = 0x102;

    private const int FinalDeathCutscene = 0x103;

    private const int TalismanQuestFlag = UWPlayerData.TalismanQuestFlag;

    /// <summary>Music theme after the resurrection (UW.EXE ChangeThemeMusic(4)).</summary>
    private const int ResurrectionTheme = 4;

    /// <summary>Is a death being handled right now?</summary>
    public static bool IsDying { get; private set; }

    private UWLevelLoader mOLoader;

    private UWCharacter mOCharacter;

    private void OnDestroy()
    {
        IsDying = false;
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Death);
    }

    /// <summary>The death's stage of the game tick (phase E step E4-11): the session's detection (E4-3) - a pending death
    /// where the world is there and no victory runs, due if the hit points are still at zero; the flow is this one's.</summary>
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

        UWDeathRules.Outcome leOutcome = UWDeathRules.Decide(UWQuestFlags.Get(TalismanQuestFlag), UWSilverTree.TreeLevel,
            mOLoader.CurrentLevelIndex, mOLoader.LevelCount);

        if (leOutcome == UWDeathRules.Outcome.Spared)
        {
            mOCharacter.Vitals.ApplyConversationValues(mOCharacter.Vitals.Hunger, UWDeathRules.SparedVitality,
                mOCharacter.Vitals.CurrentMana, mOCharacter.Vitals.Poison);
            return;
        }

        StartCoroutine(fDie(leOutcome == UWDeathRules.Outcome.Resurrect));
    }

    private IEnumerator fDie(bool pbResurrect)
    {
        IsDying = true;

        Interaction lOInteraction = UWScene.Interaction;
        UWInventory lOInventory = UWScene.Inventory;

        UWAudioService.MusicUw1?.Request(UWMusicSelector.DeathTheme);

        mOCharacter.Vitals.ChangeExperience(-UWDeathRules.ExperienceLoss(mOCharacter.Vitals.Experience), mOLoader.CurrentLevelIndex + 1);

        if (lOInteraction != null)
            lOInteraction.IsCombatModeActive = false;

        Vector3 lOPlace = mOCharacter.transform.position;
        UWTilePos lOTile = mOLoader.WorldPositionToTile(lOPlace);
        Vector3 lOFloor = new Vector3(lOPlace.x, mOLoader.GetFloorHeightAt(lOPlace), lOPlace.z);

        if (lOInventory != null && lOInventory.CursorItem != null)
            lOInventory.DropCursorItemInWorld(lOFloor, false);

        // put_at at the player's own spot (SKILLS.C): drop_around_place's Obj_AddEnd, the tail of
        // the tile's list (2026-10-18).
        mOLoader.SpawnObjectById(UWEndgameRules.RollBonesObjectId(), lOTile.X, lOTile.Y, 0, -1, lOFloor,
            UWWorldEdit.Arrival.PutDown);

        int liTreeLevel = UWSilverTree.TreeLevel;
        bool lbResurrect = pbResurrect;

        // The world stands still while the cutscene runs.
        UWGameClock.Hold(UWGameClock.DeathHold);

        UWIntroPlayer lOPlayer = UWScene.IntroPlayer;
        bool lbDone = false;

        if (lOPlayer != null)
        {
            lOPlayer.PlayCutscene(lbResurrect ? DeathCutscene : FinalDeathCutscene, () => lbDone = true);

            while (!lbDone)
                yield return null;
        }

        if (!lbResurrect || !fResurrectAtTree(liTreeLevel - 1))
        {
            fFinalDeath();
            yield break;
        }

        UWGameClock.Release(UWGameClock.DeathHold);
        IsDying = false;
    }

    /// <summary>To the tree and back on the feet. False if no tree is found on its level.</summary>
    private bool fResurrectAtTree(int piLevelIndex)
    {
        UWLevel lOLevel = mOLoader.UWDataImporter != null && piLevelIndex >= 0 && piLevelIndex < mOLoader.LevelCount
            ? mOLoader.UWDataImporter.Levels[piLevelIndex] : null;

        if (lOLevel == null || lOLevel.TileData == null)
            return false;

        for (int liAt = 0; liAt < lOLevel.TileData.Length; liAt++)
        {
            UWTile lOTile = lOLevel.TileData[liAt];

            if (lOTile == null || lOTile.ObjectsInTile == null)
                continue;

            foreach (UWObject lOObject in lOTile.ObjectsInTile)
            {
                if (lOObject == null || lOObject.ID != UWSilverTree.TreeObjectId)
                    continue;

                int liTileX = liAt % UWWorldScale.TilesPerAxis;
                int liTileY = liAt / UWWorldScale.TilesPerAxis;

                UWGameClock.Release(UWGameClock.DeathHold);
                mOLoader.TravelTo(piLevelIndex, liTileX, liTileY);

                fRestore();

                return true;
            }
        }

        return false;
    }

    /// <summary>Vitality, mana, poison and spells after the resurrection (Resurrection_ovr143_1521).
    /// </summary>
    private void fRestore()
    {
        // RNG * 3 / 0x8000: 0 to 2 (UWDeathRules, do_resurrect).
        int liHp = UWDeathRules.ResurrectionHitPoints(mOCharacter.Vitals.MaxHP);
        int liMana = UWDeathRules.ResurrectionMana(mOCharacter.Vitals.MaxMana);

        mOCharacter.Vitals.ApplyConversationValues(mOCharacter.Vitals.Hunger, liHp, liMana, 0);
        mOCharacter.Vitals.EndAllSpells();
        mOCharacter.Flasks.StartFlaskFill();

        UWAudioService.MusicUw1?.Request(ResurrectionTheme);
    }

    /// <summary>The game is over: the main menu with a session of its own (UWGameStart.LeaveToMainMenu, 2026-11-28; until then
    /// the world stayed frozen behind it).</summary>
    private void fFinalDeath()
    {
        if (UWScene.MainMenu != null)
        {
            UWGameStart.LeaveToMainMenu();
            return;
        }

        UWGameClock.Release(UWGameClock.DeathHold);
        IsDying = false;
    }
}
