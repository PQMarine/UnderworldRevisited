using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// The game's one door to the sound: the effects, the music themes, the instruments.
/// Cleanup step 6.6 (2026-10-24): absorbs UWSoundEffects and UWMusic, which each held their own
/// reference to the game data and to UWAudioEngine (now UWAudioMixer). The effect numbers are
/// engine-free in UWSoundEffectId, the themes in UWMusicSelector.
///
/// THE MUSIC: which theme plays when is engine-free in UWMusicSelector since 2026-09-18 (P3 of
/// the engine separation); this class plays the pieces through UWAudioMixer, which picks the file
/// for the device (UWAudioMixCore.SelectPiece). Since cleanup plan 2 phase B step 6 (2026-11-28)
/// each game has its music director (IUWMusicDirector, made by its profile), Music is the running
/// game's; this class hands it the look at the game (UWMusicFrame) and asks no game itself.
///
/// DISTANCE as in the original (seg014_8AE): distance in eighths of a tile, full volume
/// up to 8, nothing from 48, linear in between. Stereo panning is dropped - the AdLib is
/// mono, and it was in 1992 too.
///
/// WHERE ONE HEARS FROM: the player object's place, the session's motion core (TryGetListenerPosition, the one place that
/// decides it), as the original measures from the player (seg014_8AE) and the rules see him (decision D21). Since
/// 2026-12-05 (hand test 337): until then Camera.main, the camera on the body 8 units beside the core, and in noclip,
/// where that camera is off, every sound played at full volume - all the creatures' steps of the level at once.
/// Never UWViewpoint.Current: that one follows a detached camera, and during Roaming Sight the sounds would then be
/// measured from the flying eye instead of from the figure (2026-10-24). Before a world (no core) Camera.main.
/// </summary>
public static class UWAudioService
{
    private static DataImport mOData;

    private static readonly UWMusicOutput msOOutput = new UWMusicOutput();

    /// <summary>Is the sound the second game's? Its effects play the UWnn recordings and follow their source (PlayEffectAt,
    /// FollowDigitalSource); the music asks its director (Music).</summary>
    public static bool IsUw2 => mOData != null && UWDataImport.Audio.UWSoundFolders.Of(mOData) != null && UWDataImport.Audio.UWSoundFolders.Of(mOData).Game == UWGame.Uw2;

    // ------------------------------------------------------------------
    // The music directors (phase B step 6)
    // ------------------------------------------------------------------

    /// <summary>Each game's director, made once by its profile on the one output, kept over scenes as the selectors
    /// were (static).</summary>
    private static readonly System.Collections.Generic.Dictionary<UWGame, IUWMusicDirector> msODirectors =
        new System.Collections.Generic.Dictionary<UWGame, IUWMusicDirector>();

    private static readonly MusicHost msOHost = new MusicHost();

    /// <summary>The running game's music director: the data's game, before any data the session's (the first game's
    /// until one is made current, UWGameSession.Current).</summary>
    public static IUWMusicDirector Music
    {
        get
        {
            IUWGameProfile lOGame = mOData != null && mOData.GameData != null ? mOData.GameData.Profile : UWGameSession.Current.Game;

            if (!msODirectors.TryGetValue(lOGame.Game, out IUWMusicDirector lIDirector))
            {
                lIDirector = lOGame.CreateMusicDirector(msOOutput, msOHost);
                msODirectors[lOGame.Game] = lIDirector;
            }

            return lIDirector;
        }
    }

    /// <summary>The first game's director while the first game's music runs, else null - for its own screens and rules,
    /// whose calls do nothing in the other game (as the service's game test did until phase B step 6).</summary>
    public static UWMusicDirectorUw1 MusicUw1 => Music as UWMusicDirectorUw1;

    /// <summary>The second game's director while its music runs, else null (as MusicUw1).</summary>
    public static UWMusicDirectorUw2 MusicUw2 => Music as UWMusicDirectorUw2;

    /// <summary>The first game's combat mode as the mixer saw it on the last frame (RefreshMusic).</summary>
    private static bool msbCombatMode;

    /// <summary>The look at the game the directors read (UWMusicFrame): both games' screens, no game asked.</summary>
    private sealed class MusicHost : IUWMusicHost
    {
        public UWMusicFrame Frame
        {
            get
            {
                UWLevelLoader lOLoader = UWScene.LevelLoader;
                UWGameUI lOUi = UWScene.GameUi;
                bool lbGameScreenUp = UWWorldViewUw2.Current != null;

                return new UWMusicFrame
                {
                    Now = Time.time,
                    MusicEnabled = UWSoundOptions.MusicEnabled,
                    HasLoader = lOLoader != null,
                    HasWorld = lOLoader != null && lOLoader.HasWorld,
                    WeaponDrawn = msbCombatMode || (lbGameScreenUp && UWSessionPlayer.Current != null && UWSessionPlayer.Current.IsWeaponDrawn),
                    MenuOpen = UWMainMenu.IsOpen,
                    ConversationOpen = UWConversationController.IsAnyOpen || UWConversationScreenUw2.IsOpen,
                    MapOpen = (lOUi != null && lOUi.Map != null && lOUi.Map.IsMapVisible) || UWMapScreenUw2.IsOpen,
                    OutsideWorld = UWGameClock.IsOutsideTheWorld,
                    CutscenePlaying = UWScene.IntroPlayer != null && UWScene.IntroPlayer.IsPlaying,
                    GameScreenUp = lbGameScreenUp,
                    // The world's level (the second game's walking themes' world); the first game's director does not ask
                    // (per-game ifs I2, 2026-12-17: a game test here until then).
                    Level = lOLoader != null ? lOLoader.CurrentLevelIndex + 1 : 1
                };
            }
        }
    }

    /// <summary>At the start of a scene: the sound engine (made once, it survives the scene),
    /// the theme logic and the effects get the game data. If a piece from the previous scene is
    /// still playing - the sound survives the restart (see UWAudioMixer.Ensure) -, it stays,
    /// theme included.</summary>
    public static void Init(DataImport pOData)
    {
        UWAudioMixer.Ensure(pOData);

        msOOutput.Data = pOData;
        mOData = pOData;

        Music.Reset();
    }

    // ------------------------------------------------------------------
    // Effects
    // ------------------------------------------------------------------

    /// <summary>The distance counts in eighths of a tile (see UWSoundAttenuation).</summary>
    private const float UnitsPerTile = 8f;

    /// <summary>
    /// THE SOUNDS THE GAME ASKS FOR, for the session trace (fewer hand tests T4, 2026-12-16): an effect with its number as
    /// asked ("e12", "e12+5" with an offset, "e12@90" at a place with the volume the distance gave), the water's rushing
    /// begun and ended ("water", "water off") and the music's pieces ("music 3", "music off"). What the game asks, not
    /// what the mixer took: whether the one digital channel was free depends on the real time a recording plays, and the
    /// trace runs at its own rate. Null outside the trace.
    /// </summary>
    internal static System.Action<string> Heard;

    /// <summary>
    /// THE TRACE'S PIECES END ON ITS CLOCK (2026-12-16): a piece counts as playing for as long as it plays on the device
    /// (UWAudioMixer.LastPieceSeconds, the piece run through to its end), counted on the trace's clock (UWMessageLog.Now,
    /// which the trace sets frame by frame) from its start, unless the game stops or changes it before. The sound thread
    /// ends a piece in real time, and the trace's frames run at their own rate: the director's next theme, which also takes
    /// a roll of the game's generator, came a second apart from run to run (UW2 'music 8' at 63 or 64 s, the open risk noted
    /// with T4). Tried and dropped the same day: a piece that never ends (the first game's director holds some themes while
    /// they play, and the death's theme never came) and a fixed eight seconds (the first piece ended at once, and its roll
    /// moved every line after it). Off outside the trace.
    /// </summary>
    internal static bool ScriptedPieceEnds;

    /// <summary>PlayEffectAt names its effect itself (with the volume), the PlayEffect it calls then names nothing.</summary>
    private static bool msbHeardNamed;

    private static void fHeard(string psWhat)
    {
        Heard?.Invoke(psWhat);
    }

    /// <summary>Without a position, with an offset to the entry's velocity.</summary>
    public static void PlayEffect(int piEffect, int piVelocityOffset = 0)
    {
        if (Heard != null && !msbHeardNamed)
            fHeard("e" + piEffect + (piVelocityOffset > 0 ? "+" : string.Empty) + (piVelocityOffset != 0 ? piVelocityOffset.ToString() : string.Empty));

        piEffect = fRemapUw2(piEffect);

        UWAudioMixer lOMixer = UWAudioMixer.Instance;

        if (lOMixer == null || mOData == null || UWDataImport.Audio.UWSoundFolders.Of(mOData) == null)
            return;

        // THE SECOND GAME'S RECORDINGS FROM EFFECT 100 (found 2026-11-15, per user in the original: the effect trap on
        // level 72 laughs): play_effect takes an effect above 0x63 without a SOUNDS.DAT entry, at full volume in the
        // middle, and digi_fx_play plays SOUND/UWnn.VOC (nn = effect - 100) with the priority 0x7D00 (uw2
        // sound/SOUND.C). Ours dropped every such effect at the table's end.
        if (piEffect >= UWSoundsDat.FirstUwVocEffect && fPlayUwVoc(lOMixer, piEffect))
            return;

        if (piEffect < 0 || piEffect >= UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects.Count)
            return;

        if (!fPlayDigital(lOMixer, piEffect, piVelocityOffset))
            lOMixer.PlayEffect(UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects[piEffect], piVelocityOffset);
    }

    /// <summary>play_effect's two aliases (uw2 SOUND.C:1095; UW2 plan phase 5 part B): the game's sound variant's
    /// (IUWSoundVariant.PlayedEffect, phase B step 5, 2026-11-28; until then a game test here on the sound data).</summary>
    private static int fRemapUw2(int piEffect)
    {
        if (mOData == null || mOData.GameData == null)
            return piEffect;

        return mOData.GameData.Profile.Sound.PlayedEffect(piEffect);
    }

    /// <summary>digi_fx_play's priority for the UWnn recordings.</summary>
    private const int UwVocPriority = 0x7D00;

    /// <summary>A UWnn.VOC recording at full volume (the second game only; GetEffectVoc gives nothing for the first).</summary>
    private static bool fPlayUwVoc(UWAudioMixer pOMixer, int piEffect)
    {
        UWDataImport.Audio.UWVoc lOVoc = UWDataImport.Audio.UWSoundFolders.Of(mOData).GetEffectVoc(piEffect);

        if (lOVoc == null || !lOVoc.IsLoaded)
            return false;

        pOMixer.PlayDigitalEffect(lOVoc.Samples, lOVoc.SampleRate, 1f, UwVocPriority);

        return true;
    }

    /// <summary>The volume at which the original's channel plays a recording to the full.</summary>
    private const int FullVolume = 0x7F;

    /// <summary>
    /// play_effect tries the one digital channel first (uw2 sound/SOUND.C:1117): an effect whose SOUNDS.DAT entry
    /// has the flag plays its SPnn.VOC there, when its priority (the entry's plus the volume) is at least the
    /// playing one's. False falls back to the note on the AdLib, as the original does. The first game has no flag.
    /// </summary>
    private static bool fPlayDigital(UWAudioMixer pOMixer, int piEffect, int piVelocityOffset)
    {
        UWSoundsDat lOTable = UWDataImport.Audio.UWSoundFolders.Of(mOData).SoundsDat;

        if (lOTable == null || piEffect >= lOTable.Effects.Count || lOTable.Effects[piEffect].Digital == 0)
            return false;

        UWDataImport.Audio.UWVoc lOVoc = UWDataImport.Audio.UWSoundFolders.Of(mOData).GetEffectVoc(piEffect);

        if (lOVoc == null || !lOVoc.IsLoaded)
            return false;

        int liVolume = Mathf.Clamp(lOTable.Effects[piEffect].Volume + piVelocityOffset, 0, FullVolume);

        return pOMixer.PlayDigitalEffect(lOVoc.Samples, lOVoc.SampleRate, liVolume / (float)FullVolume, lOTable.Effects[piEffect].Priority + liVolume);
    }

    /// <summary>At a position in the world, with distance attenuation relative to the player. In the second game a
    /// recording on the digital channel keeps its volume to the player's place while it plays, from this point or from
    /// pOFollow while that lives (FollowDigitalSource).</summary>
    public static void PlayEffectAt(int piEffect, Vector3 pOWorldPosition, int piVolumeDelta = 0, Transform pOFollow = null)
    {
        int liAsked = piEffect;

        piEffect = fRemapUw2(piEffect);

        if (mOData == null || UWDataImport.Audio.UWSoundFolders.Of(mOData) == null || piEffect < 0 || piEffect >= UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects.Count)
            return;

        Vector3 lOListener;

        if (!TryGetListenerPosition(out lOListener))
        {
            PlayEffect(piEffect, piVolumeDelta);
            return;
        }

        float lfDx = (pOWorldPosition.x - lOListener.x) / UWWorldScale.TileSize * UnitsPerTile;
        float lfDz = (pOWorldPosition.z - lOListener.z) / UWWorldScale.TileSize * UnitsPerTile;
        int liDistance = Mathf.FloorToInt(Mathf.Sqrt((lfDx * lfDx) + (lfDz * lfDz)));

        // The attenuation is the original's (UWSoundAttenuation, P3 of the engine separation).
        int liBase = UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects[piEffect].Velocity;
        int liVolume = UWSoundAttenuation.GetVolume(liDistance, liBase, piVolumeDelta);

        if (liVolume < 0)
            return;

        UWAudioMixer lOMixer = UWAudioMixer.Instance;
        int liTokenBefore = lOMixer != null ? lOMixer.DigitalToken : 0;

        if (Heard != null)
            fHeard("e" + liAsked + "@" + liVolume);

        msbHeardNamed = true;

        try
        {
            PlayEffect(piEffect, liVolume - liBase);
        }
        finally
        {
            msbHeardNamed = false;
        }

        // update_digi_playback (uw2 sound/SOUND.C:612): digi_src type 1 (play_effect's point) or 2 (the missile
        // play_effect_on_mobile_src follows) - the first game re-reads nothing.
        if (IsUw2 && lOMixer != null && lOMixer.DigitalToken != liTokenBefore)
        {
            msiFollowToken = lOMixer.DigitalToken;
            msiFollowEffect = piEffect;
            msiFollowDelta = piVolumeDelta;
            msOFollowPoint = pOWorldPosition;
            msOFollowTransform = pOFollow;
        }
    }

    private static int msiFollowToken = -1;

    private static int msiFollowEffect;

    private static int msiFollowDelta;

    private static Vector3 msOFollowPoint;

    private static Transform msOFollowTransform;

    /// <summary>
    /// THE DIGITAL SOUND FOLLOWS THE PLAYER'S PLACE (sound audit point 4, built 2026-11-18): the second game re-reads
    /// the digital channel's volume every pass of its loop (update_digi_playback with sound_move) - from the point the
    /// sound came from, or from the missile that launched it - so walking away from a creaking door makes it fainter
    /// while it plays. Called by the mixer every frame; nothing once another recording has the channel. Stereo, which
    /// sound_move works out as well, stays out (UWSoundAttenuation).
    /// </summary>
    public static void FollowDigitalSource()
    {
        UWAudioMixer lOMixer = UWAudioMixer.Instance;

        if (lOMixer == null || msiFollowToken < 0 || mOData == null || UWDataImport.Audio.UWSoundFolders.Of(mOData) == null || !IsUw2)
            return;

        if (msiFollowToken != lOMixer.DigitalToken)
        {
            msiFollowToken = -1;
            msOFollowTransform = null;

            return;
        }

        if (msOFollowTransform != null)
            msOFollowPoint = msOFollowTransform.position;

        UWSoundsDat lOTable = UWDataImport.Audio.UWSoundFolders.Of(mOData).SoundsDat;
        Vector3 lOListener;

        if (lOTable == null || msiFollowEffect >= lOTable.Effects.Count || msiFollowEffect >= UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects.Count
            || !TryGetListenerPosition(out lOListener))
            return;

        float lfDx = (msOFollowPoint.x - lOListener.x) / UWWorldScale.TileSize * UnitsPerTile;
        float lfDz = (msOFollowPoint.z - lOListener.z) / UWWorldScale.TileSize * UnitsPerTile;
        int liDistance = Mathf.FloorToInt(Mathf.Sqrt((lfDx * lfDx) + (lfDz * lfDz)));
        int liBase = UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects[msiFollowEffect].Velocity;
        int liVolume = UWSoundAttenuation.GetVolume(liDistance, liBase, msiFollowDelta);

        // Out of reach the card plays on at nothing (sound_move gives 0), as the original's.
        int liDigital = liVolume < 0 ? 0 : Mathf.Clamp(lOTable.Effects[msiFollowEffect].Volume + (liVolume - liBase), 0, FullVolume);

        if (!lOMixer.SetDigitalVolume(msiFollowToken, liDigital / (float)FullVolume))
            msiFollowToken = -1;
    }

    /// <summary>Where the sounds are heard from - see the class comment: the session's player's feet, else the main
    /// camera. False with neither: the sound then plays at full volume.</summary>
    public static bool TryGetListenerPosition(out Vector3 pOPosition)
    {
        UWPlayerMotion lOMotion = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Motion : null;

        if (lOMotion != null)
        {
            pOPosition = UWPlayerMovement.FeetPointOf(lOMotion);

            return true;
        }

        Camera lOCamera = Camera.main;

        pOPosition = lOCamera != null ? lOCamera.transform.position : Vector3.zero;

        return lOCamera != null;
    }

    /// <summary>
    /// THE RUSHING OF THE WATER: while the player is in water, the original keeps effect 0
    /// going and ends it when he leaves - SurfaceFootsteps_seg034_2F89_713 plays it in place
    /// of the footsteps while PLAYER.DAT byte 0xB8 bit 0 is set, keeps the handle in
    /// dseg_5c99_77E and gives it back after 0x1800 counts, which starts it afresh. That is
    /// what one hears as a continuous rushing (per user in the original, 2026-09-21).
    ///
    /// Called every frame from UWPlayerTerrain: it starts the sound, starts it again when the
    /// program has ended, and cuts it off on leaving the water.
    /// </summary>
    public static void UpdateWaterLoop(bool pbInWater)
    {
        UWAudioMixer lOMixer = UWAudioMixer.Instance;

        if (lOMixer == null)
            return;

        // NOT BEHIND THE MAIN MENU (per user 2026-11-28, both games: in the water, then to the main menu, and the rushing
        // went on - the world stands behind the menu with the player still in the water). The original leaves the game
        // loop there, so nothing restarts the sound. The stop comes before the data test: the second game leaves for its
        // menu by loading the scene again, where the service has no game data yet.
        if (!pbInWater || UWGameClock.IsOutsideTheWorld)
        {
            StopWaterLoop();

            return;
        }

        if (mOData == null || UWDataImport.Audio.UWSoundFolders.Of(mOData) == null || UWSoundEffectId.Water >= UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects.Count)
            return;

        if (!msbWaterHeard)
        {
            fHeard("water");
            msbWaterHeard = true;
        }

        if (miWaterVoice >= 0 && lOMixer.IsHeldEffectPlaying(miWaterVoice))
            return;

        miWaterVoice = lOMixer.StartHeldEffect(UWDataImport.Audio.UWSoundFolders.Of(mOData).Effects[UWSoundEffectId.Water], 0);
    }

    /// <summary>Ends the water's rushing at once (UpdateWaterLoop; the second game's Leave, which loads the scene again,
    /// per user 2026-11-28: the rushing went on in its main menu).</summary>
    public static void StopWaterLoop()
    {
        UWAudioMixer lOMixer = UWAudioMixer.Instance;

        if (miWaterVoice >= 0 && lOMixer != null)
            lOMixer.StopHeldEffect(miWaterVoice);

        miWaterVoice = -1;

        if (msbWaterHeard)
        {
            fHeard("water off");
            msbWaterHeard = false;
        }
    }

    /// <summary>The rushing was named to Heard as begun, not yet as ended.</summary>
    private static bool msbWaterHeard;

    /// <summary>The voice of the water rushing, or -1 - see UpdateWaterLoop.</summary>
    private static int miWaterVoice = -1;

    // ------------------------------------------------------------------
    // Music
    // ------------------------------------------------------------------

    /// <summary>The theme playing (the running game's director).</summary>
    public static int CurrentTheme => Music.CurrentTheme;

    public static int NewTheme => Music.NewTheme;

    /// <summary>Is a piece currently playing?</summary>
    public static bool IsMusicPlaying => msOOutput.IsPlaying;

    /// <summary>Every frame, from UWAudioMixer.Update: the director reconciles the request with what is playing
    /// (reference: RefreshMusic; the second game's change_music_maybe). pbWeaponDrawn is the first game's combat mode.</summary>
    public static void RefreshMusic(bool pbWeaponDrawn)
    {
        msbCombatMode = pbWeaponDrawn;
        Music.Tick();
    }

    /// <summary>The music device was switched while a piece played (UWAudioMixer): that theme
    /// starts again on the new one.</summary>
    public static void ReplayMusic()
    {
        int liTheme = CurrentTheme;

        if (msOOutput.IsReady && liTheme > 0)
            msOOutput.Play(liTheme);
    }

    /// <summary>The music switched off (UWSoundOptions).</summary>
    public static void StopMusic()
    {
        msOOutput.Stop();
    }

    /// <summary>The pieces: the theme number in octal as the file number, played through the
    /// mixer, which takes the version for the device.</summary>
    private sealed class UWMusicOutput : IUWMusicOutput
    {
        public DataImport Data;

        public bool IsReady => UWAudioMixer.Instance != null && UWAudioMixer.Instance.IsReady && Data != null;

        public bool IsPlaying => ScriptedPieceEnds
            ? mbStarted && UWMessageLog.Now - mfStartedAt < mdSeconds
            : UWAudioMixer.Instance != null && UWAudioMixer.Instance.IsMusicPlaying;

        /// <summary>The trace's piece (ScriptedPieceEnds): started and not stopped since, when, and for how long.</summary>
        private bool mbStarted;

        private float mfStartedAt;

        private double mdSeconds;

        public void Play(int piTheme)
        {
            UWAudioMixer lOMixer = UWAudioMixer.Instance;

            fHeard("music " + piTheme);
            mbStarted = false;

            if (lOMixer == null)
                return;

            // The second game's pieces in the log, one line a piece (its test list compares them with the original).
            if (Data != null && UWDataImport.Audio.UWSoundFolders.Of(Data) != null && UWDataImport.Audio.UWSoundFolders.Of(Data).Game == UWGame.Uw2)
                Debug.Log("[Music] Theme " + piTheme + " (" + UWSoundsDat.MusicName(UWGame.Uw2, piTheme, false) + ").");

            lOMixer.PlayPiece(UWDataImport.Audio.UWSoundFolders.Of(Data), UWMusicSelector.GetFileNumber(piTheme));
            mbStarted = true;
            mfStartedAt = UWMessageLog.Now;
            mdSeconds = lOMixer.LastPieceSeconds;
        }

        public void Stop()
        {
            fHeard("music off");
            mbStarted = false;

            if (UWAudioMixer.Instance != null)
                UWAudioMixer.Instance.StopMusic();
        }
    }

    // ------------------------------------------------------------------
    // Instruments (UWInstrumentPlayer)
    // ------------------------------------------------------------------

    /// <summary>See UWAudioMixCore.BeginInstrument.</summary>
    public static void BeginInstrument(int piProgram)
    {
        if (UWAudioMixer.Instance != null)
            UWAudioMixer.Instance.BeginInstrument(piProgram);
    }

    public static void PlayInstrumentNote(int piNote)
    {
        if (UWAudioMixer.Instance != null)
            UWAudioMixer.Instance.PlayInstrumentNote(piNote);
    }

    public static void StopInstrumentNote(int piNote)
    {
        if (UWAudioMixer.Instance != null)
            UWAudioMixer.Instance.StopInstrumentNote(piNote);
    }

    /// <summary>See UWAudioMixCore.EndInstrument.</summary>
    public static void EndInstrument()
    {
        if (UWAudioMixer.Instance != null)
            UWAudioMixer.Instance.EndInstrument();
    }
}
