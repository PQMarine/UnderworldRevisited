using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// The road to the end of Ultima Underworld 1: bury Garamon, throw the eight talismans into
/// the volcano, get pulled into the Ethereal Void (per user, 2026-09-13: "build the three
/// steps"). Plus the gravestones with picture and inscription.
///
/// SOURCES: the burial exists only in UW.EXE (UW1_asm.asm, UseBones_seg040_719) - the
/// reference reads the two bits but never sets them. Talismans and void follow the
/// reference (motion.ObjectHitsFloorTile, etherealvoid.LaunchPlayerIntoTheVoid/MoveCameraToVoid),
/// gravestones follow gravestone.cs.
/// </summary>
public static class UWEndgame
{
    /// <summary>a_gravestone.</summary>
    public const int GravestoneObjectId = UWEndgameRules.GravestoneObjectId;

    /// <summary>Bones are objects 0xC2 to 0xC6 (UW.EXE seg040_352B_919).</summary>
    public const int FirstBonesObjectId = UWEndgameRules.FirstBonesObjectId;

    public const int LastBonesObjectId = UWEndgameRules.LastBonesObjectId;

    /// <summary>Garamon's bones carry this owner value (level 8, tile 2/15).</summary>
    public const int GaramonBonesOwner = UWEndgameRules.GaramonBonesOwner;

    /// <summary>Garamon's grave: level 5, tile 54/54, "The empty grave of Garamon".</summary>
    public const int GaramonGrave = UWEndgameRules.GaramonGrave;

    /// <summary>After the burial: "The grave of Garamon" (UW.EXE sets the link to 0x222).
    /// </summary>
    public const int GaramonBuriedGrave = UWEndgameRules.GaramonBuriedGrave;

    // The burial's tile, Garamon's conversation and the bones' lines (UW.EXE 0x84, 0x86, 0x103, one higher in our export)
    // are UWEndgameRules' since G-b2.

    /// <summary>The flame sprite a destroyed talisman turns into (reference 0x1C2).</summary>
    private const int TalismanFlameObjectId = 0x1C2;

    /// <summary>Destination in the void: level 9 (zero-based), tile 27/23 (UWEndgameRules.VoidTileX
    /// and VoidTileY). The volcano centre where the moongate appears, the gate's link and the
    /// flight's steps live in UWEndgameSequence and UWMoongateFlight since 2026-10-17. The rule
    /// set's levels.void since cleanup phase 10 (UWLevelIds.Void by default).</summary>
    public static int VoidLevelIndex => UWRules.Current.Levels.Void;

    /// <summary>
    /// Does no spell work here? UW.EXE CastSpells_seg038_3307_78 aborts when the tile carries
    /// the no-magic bit or the level is the void (DungeonLevel 9) - for runes, wands and
    /// spell traps alike (the reference's spellcasting.CastSpell does the same).
    /// In the original neither Time Freeze nor Gate Travel works on level 9 (per user, 2026-09-14).
    /// </summary>
    public static bool IsMagicBlockedAt(UWLevelLoader pOLoader, Vector3 pOWorldPosition)
    {
        if (pOLoader == null || pOLoader.CurrentLevel == null)
            return false;

        return UWEndgameRules.IsMagicBlocked(pOLoader.CurrentLevel, pOLoader.CurrentLevelIndex,
            pOLoader.WorldPositionToTile(pOWorldPosition));
    }

    /// <summary>The three flag bits live in UWGameFlags (seeded by UWLevelLoader, saved by
    /// UWSavegameWriter); these forward for the old callers.</summary>
    public static bool TalismansDestroyable
    {
        get { return UWGameFlags.TalismansDestroyable; }
        set { UWGameFlags.TalismansDestroyable = value; }
    }

    /// <summary>Player data 0x62 bit 3: Garamon is buried.</summary>
    public static bool GaramonBuried
    {
        get { return UWGameFlags.GaramonBuried; }
        set { UWGameFlags.GaramonBuried = value; }
    }

    /// <summary>Player data 0x60 bit 7: the Cup of Wonder has appeared (see
    /// UWInstrumentPlayer).</summary>
    public static bool CupOfWonderFound
    {
        get { return UWGameFlags.CupOfWonderFound; }
        set { UWGameFlags.CupOfWonderFound = value; }
    }

    // ------------------------------------------------- Gravestones

    /// <summary>The grave number of a gravestone - it is stored as a special value (from 512) in
    /// the link field -, or minus one.</summary>
    public static int GetGraveNumber(UWObject pOObject)
    {
        return UWEndgameRules.GetGraveNumber(pOObject);
    }

    /// <summary>The picture in CS401.N01 for a grave number: GRAVE.DAT holds one byte per number,
    /// picture plus one; zero means no picture.</summary>
    public static int GetGraveFrame(DataImport pOData, int piGrave)
    {
        return UWEndgameRules.GetGraveFrame(pOData, piGrave);
    }

    /// <summary>The inscription: string block 8 at grave number plus one (grave 33 "The empty grave
    /// of Garamon", 34 "The grave of Garamon", 66 Korianous - checked with the removed tool UWGaramonDump).
    /// </summary>
    public static string GetGraveText(DataImport pOData, int piGrave)
    {
        return UWEndgameRules.GetGraveText(pOData, piGrave);
    }

    // ------------------------------------------------- Burial

    public static bool IsBones(int piObjectId)
    {
        return UWEndgameRules.IsBones(piObjectId);
    }

    // The bones on a grave and the burial's trigger are the core's since G-b2 (UWEndgameRules.ApplyBones and
    // FireBurialTrigger, through UWItemTargetUse's host).

    // ------------------------------------------------- Talismans in the volcano

    /// <summary>
    /// Does a talisman fall into the lava on level 8 near the centre? Following the reference's
    /// motion.ObjectHitsFloorTile:
    ///   before the burial    set the dream bit, the talisman stays where it lies
    ///   afterwards           count down, the talisman perishes in flames; the last one
    ///                        only brings the counter to 0 with the rending sound, and
    ///                        CheckVictory starts the journey (since 2026-10-18)
    /// Returns true if the talisman is destroyed - then it vanishes like a
    /// sinking item. Called at the moment of impact (UWMotionHost.TalismanBurns).
    /// </summary>
    public static bool TryDestroyTalismanInLava(UWLevelLoader pOLoader, UWObject pOObject,
        int piTileX, int piTileZ, Vector3 pOLanding)
    {
        if (pOLoader == null || pOObject == null)
            return false;

        // The outcome, the line and the victory check are the core's (UWEndgameRules.TalismanInLava, G-b2): the player
        // alive by the world's player's vitals; the flame stays a picture here.
        UWEndgameRules.TalismanOutcome leOutcome = UWEndgameRules.TalismanInLava(UWGameSession.Current.World.LevelWorld, pOObject, piTileX, piTileZ,
            out int liRemaining);

        switch (leOutcome)
        {
            case UWEndgameRules.TalismanOutcome.Last:
                return true;

            case UWEndgameRules.TalismanOutcome.Flame:
                fFlame(pOLoader, pOLanding, liRemaining);
                return true;

            default:
                return false;
        }
    }


    /// <summary>How long an explosion stays.</summary>
    private const float TalismanFlameSeconds = 1.5f;

    /// <summary>
    /// The talisman turns into an explosion (0x1C2), plus explosion groups - the more talismans
    /// are already destroyed, the more (UW.EXE ObjectHitsFloorTileDestroyTalismans_seg029_C6F):
    /// for si from 8 downwards, as long as the remaining count is at most si, one group. Each
    /// group lies on a random neighbouring tile (-1 to +1) and rises 4 to 11
    /// height steps above the previous one; SpawnMultipleAnimoCopies_seg044_794 places two to four
    /// explosions there (id plus 1 or 2) with some scatter.
    ///
    /// IN UW.EXE THIS DOES NO DAMAGE: DamageObjectsInTile is only called by the flame wind
    /// (FlameWind_seg038_3307_6FB), not by this path. The explosions look the same, though.
    /// </summary>
    private static void fFlame(UWLevelLoader pOLoader, Vector3 pOLanding, int piRemaining)
    {
        pOLoader.SpawnEffectAt(TalismanFlameObjectId, pOLanding, TalismanFlameSeconds);

        float lfTile = UWWorldScale.TileSize;
        float lfStep = UWWorldScale.ZPosStep;
        float lfHeight = 0f;

        for (int liCounter = 8; piRemaining <= liCounter; liCounter--)
        {
            lfHeight += (4 + UWPresentationRandom.Next(0, 8)) * lfStep;

            Vector3 lOBurst = pOLanding + new Vector3(UWPresentationRandom.Next(-1, 2) * lfTile, lfHeight, UWPresentationRandom.Next(-1, 2) * lfTile);
            int liCopies = 2 + UWPresentationRandom.Next(0, 3);

            for (int liCopy = 0; liCopy < liCopies; liCopy++)
            {
                Vector3 lOScatter = new Vector3(UWPresentationRandom.Next(-2, 3) * lfTile / 8f, UWPresentationRandom.Next(-8, 7) * lfStep,
                    UWPresentationRandom.Next(-2, 3) * lfTile / 8f);

                pOLoader.SpawnEffectAt(TalismanFlameObjectId + 1 + UWPresentationRandom.Next(0, 2), lOBurst + lOScatter, TalismanFlameSeconds);
            }
        }
    }

    /// <summary>The view the journey into the void takes over, new for each launch (UWGameSession.StepVictoryAndAct through
    /// the world's seat, cleanup plan 2 G-f3d-1; the loader launched through LaunchIntoVoid until then).</summary>
    public static UWEndgameSequence.IHost NewLaunchCamera()
    {
        return new LaunchHost();
    }

    /// <summary>The wait per step of the journey (the setting UWSettings.MoongateStepSeconds; 0: one step per frame).
    /// The sequence (messages, gate, the camera's 64 steps into the moongate, the journey to the void) is
    /// UWEndgameSequence on the session's scheduler since 2026-10-17 (cleanup step 3.4); until then this was a coroutine
    /// on the level loader, waiting with WaitForSeconds per step and guarded by a static flag.</summary>
    public static float MoongateStepSeconds
    {
        get
        {
            UnderworldRevisited.UWSettings lOSettings = UnderworldRevisited.UWSettings.Instance;

            return lOSettings != null ? lOSettings.MoongateStepSeconds : UWMoongateFlight.DefaultStepSeconds;
        }
    }

    /// <summary>What the launch asks of the scene: the main camera through the remote view, with
    /// this flight's claim on it. The message scroll, the gate and the journey go to the world
    /// (UWWorld: its presentation looks the scroll up at every message, SpawnNewObject, Travel)
    /// since cleanup step 3.6 (2026-10-17).</summary>
    private sealed class LaunchHost : UWEndgameSequence.IHost
    {
        private UWRemoteCamera mORemote;

        private int miClaim = -1;

        public bool TryGetCamera(out UWVector3 pOPosition, out float pfYaw)
        {
            Camera lOCamera = Camera.main;

            pOPosition = new UWVector3(0f, 0f, 0f);
            pfYaw = 0f;

            if (lOCamera == null)
                return false;

            Vector3 lOAt = lOCamera.transform.position;

            pOPosition = new UWVector3(lOAt.x, lOAt.y, lOAt.z);
            pfYaw = lOCamera.transform.eulerAngles.y;

            return true;
        }

        public void BeginCamera(UWMoongateFlight.Pose pOPose)
        {
            mORemote = UWRemoteCamera.Ensure();

            if (mORemote != null)
                miClaim = mORemote.Begin(UWRemoteCamera.TrapPriority, fToVector(pOPose.Position), pOPose.Yaw, 0f, false, null);
        }

        public void SetCameraPose(UWMoongateFlight.Pose pOPose)
        {
            if (miClaim >= 0 && mORemote != null)
                mORemote.SetPose(miClaim, fToVector(pOPose.Position), pOPose.Yaw, 0f, pOPose.Roll);
        }

        public void EndCamera()
        {
            if (miClaim >= 0 && mORemote != null)
                mORemote.End(miClaim);

            miClaim = -1;
        }

        /// <summary>The flight's fadeout3d through the first game's view black (E10f D57).</summary>
        public bool Black(System.Action pOAtBlack)
        {
            return UWGameSession.Current.Black.Blink(pOAtBlack, null);
        }

        private static Vector3 fToVector(UWVector3 pOPosition)
        {
            return new Vector3(pOPosition.X, pOPosition.Y, pOPosition.Z);
        }
    }

    // The end itself (EndGameFunctions_ovr143_1186: cutscene 1, WIN1.BYT, WIN2.BYT with the stats, DeathEndGame(0), the
    // main menu; the world standing meanwhile) is UWEndFlow with the first game's rows since cleanup plan 2 step E10e
    // (UWEndSeat.PlayEnd); PlayVictory was here until then.
}
