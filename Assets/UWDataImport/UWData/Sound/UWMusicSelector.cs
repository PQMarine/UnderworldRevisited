#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>The player of the pieces, as the theme logic sees it. The Unity side is
    /// UWAudioService over UWAudioMixer.</summary>
    public interface IUWMusicOutputPort
    {
        bool IsReady { get; }

        bool IsPlaying { get; }

        /// <summary>Plays the theme's piece from the start; a theme without a piece stops
        /// the music.</summary>
        void Play(int theme);

        void Stop();
    }

    /// <summary>
    /// Which music plays when - the theme logic of the original (reference: xmimusic.cs,
    /// uw1 branch, from the disassembly). Engine-free; UWAudioService passes the time in.
    ///
    /// THE THEMES, number as in the game, file "AW" plus number in octal (8 becomes AW10):
    ///
    ///    1  Introduction   main menu
    ///  2-4  Dark Abyss, Descent, Wanderer   the levels, chosen at random
    ///  5-7  Battlefield, Combat, Injured    combat: player winning, even, player losing
    ///    8  Armed          weapon drawn
    ///    9  Victory        fanfare after a victory
    ///   10  Death
    ///   11  Fleeing
    ///   13  Maps &amp; Legends   map, conversation, sleep
    ///
    /// A theme is REQUESTED (ChangeTheme, PickLevelTheme), it is LOADED in Refresh, which
    /// runs every frame: a combat theme holds for ten seconds after the last blow, between
    /// two combat themes there are at least eight, the fanfare is not interrupted. When a
    /// piece ends, see Refresh: a requested theme plays again, otherwise a random level theme,
    /// with the weapon drawn always Armed.
    /// </summary>
    public sealed class UWMusicSelector : UWMusicMachine
    {
        public const int IntroTheme = 1;

        /// <summary>What follows the Introduction when it ends while still asked for - the main menu, character
        /// creation (loop_music_maybe, Underworld Exhumed uw1 sound/SOUND.C: "theme 1 is followed by theme 4").</summary>
        public const int IntroFollowTheme = 4;

        public const int FirstLevelTheme = 2;

        public const int LastLevelTheme = 4;

        public const int FirstCombatTheme = 5;

        public const int LastCombatTheme = 7;

        public const int ArmedTheme = 8;

        public const int FanfareTheme = 9;

        public const int DeathTheme = 0xA;

        public const int FleeingTheme = 0xB;

        public const int MapsAndLegendsTheme = 0xD;

        /// <summary>Combat themes: 5 the player is winning, 6 undecided, 7 the player is losing.</summary>
        public const int WinningCombatTheme = 5;

        public const int EvenCombatTheme = 6;

        public const int LosingCombatTheme = 7;

        // The ten seconds after the last blow and the eight between two combat themes, the theme loaded and the one
        // asked for, and both times are UWMusicMachine's.

        private readonly System.Func<IUWRandom> _random;

        /// <param name="random">The presentation's generator, asked at each pick: the machine outlives a session.</param>
        public UWMusicSelector(IUWMusicOutputPort output, System.Func<IUWRandom> random) : base(output)
        {
            _random = random;
        }

        /// <summary>At the start of a scene. If a piece from the previous one is still playing - the sound
        /// survives the restart -, it stays, theme included.</summary>
        public void Reset()
        {
            if (!_output.IsPlaying)
            {
                CurrentTheme = 0;
                NewTheme = 0;
            }

            _lastCombat = -1000f;
            _themeChanged = 0f;
        }

        /// <summary>Request a theme (ChangeThemeMusic_seg014_15BA: it only stores the number). A
        /// request during the fanfare waits - Refresh leaves the fanfare alone while it plays and
        /// takes the request when it has ended.</summary>
        public void ChangeTheme(int theme)
        {
            NewTheme = theme;
        }

        /// <summary>
        /// THE PIECE PLAYING ENDS, THEN A LEVEL THEME (GitHub issue 34): the request is cleared, so Refresh lets the piece
        /// play to its end and then picks a level theme. A request left standing for the Introduction would loop it
        /// for ever, because a request equal to the piece just ended plays it again.
        /// </summary>
        public void LetPieceEnd()
        {
            NewTheme = 0;
        }

        /// <summary>One of the three level themes, at random - FROM THE PRESENTATION'S GENERATOR (UWGameSession.PresentationRandom):
        /// the original draws it from its one rand(), but when the music picks depends on the playback (a piece's end) and
        /// on the screens, so the rules' sequence would depend on the sound. The game's dice are the rules' alone, and a
        /// run without pictures and sound draws as the game does.</summary>
        public void PickLevelTheme()
        {
            NewTheme = FirstLevelTheme + _random().Next(3);
        }

        /// <summary>After map, conversation or weapon put away: Armed with a drawn weapon, otherwise
        /// a level theme.</summary>
        public void ResumeAfterInterruption(bool weaponDrawn)
        {
            if (weaponDrawn)
                ChangeTheme(ArmedTheme);
            else
                PickLevelTheme();
        }

        /// <summary>
        /// THE WEAPON IS DRAWN (SetInteractionMode_seg024_24DC_13D5 and DrawWeapon_seg024_1531): Armed only
        /// when the piece playing is no combat theme (GetMusicFileNo outside 5..7), as in the original, where
        /// combat music that runs after an attack goes on when the player draws.
        /// </summary>
        public void OnWeaponDrawn()
        {
            if (!IsCombat(CurrentTheme))
                ChangeTheme(ArmedTheme);
        }

        /// <summary>Combat mode left by the player (SetInteractionMode, label 14E8): a level theme
        /// only while Armed is the piece playing - combat music goes on. PutAwayWeapon_seg024_15C0
        /// (the weapon taken away, e.g. on starting to swim) picks one in any case, see
        /// PickLevelTheme.</summary>
        public void OnWeaponSheathed()
        {
            if (CurrentTheme == ArmedTheme)
                PickLevelTheme();
        }

        /// <summary>A blow has been struck - the combat theme keeps playing.</summary>
        public void MarkCombat(float now)
        {
            _lastCombat = now;
        }

        /// <summary>The player was hit: if still doing well, the undecided combat theme,
        /// otherwise the losing one (reference: damage.cs) - or, when his own missile hit him, the
        /// winning one (PlayerHurtTheme).</summary>
        public void OnPlayerDamaged(int currentHealth, int maxHealth, float now, bool byPlayer)
        {
            ChangeTheme(PlayerHurtTheme(currentHealth, maxHealth, byPlayer));
            MarkCombat(now);
        }

        /// <summary>
        /// THE THEME OF A DAMAGE TO THE PLAYER, damage_critter (UnderworldExhumed critter/AI.C:
        /// 1500-1515) with the player as the one damaged: the ratio of his hit points, hp * 64 /
        /// (playerdat->avghit + 1) - playerdat is Creature[63], his own row (game/PLAYER.C:152) -
        /// against 0x10. Hurt by a creature (who above 1): MUSIC_DANGER below, else MUSIC_COMBAT. Hurt
        /// by HIMSELF (who 1, his own missile, byPlayer): the branch for a creature the player
        /// hits, MUSIC_FOE_HURT below, else MUSIC_COMBAT (as in the original, where his
        /// own frozen arrow starts the combat music).
        /// </summary>
        public static int PlayerHurtTheme(int currentHealth, int maxHealth, bool byPlayer)
        {
            int ratio = (currentHealth << 6) / (maxHealth + 1);

            if (ratio >= 0x10)
                return EvenCombatTheme;

            return byPlayer ? WinningCombatTheme : LosingCombatTheme;
        }

        // A CREATURE'S SIDE OF THE COMBAT MUSIC is the brain's (ICritterHost.
        // PlayMusic, UWCritterBrain): theme 5 or 6 by hp * 64 / (vitality + 1) against 16 for every
        // damage the player deals (the brain's DamageNPC, cited there); theme 6 at a swing's frame 0
        // against the player. The brain's theme is not overwritten here (deviation 53).

        /// <summary>music_repeats (uw1 sound/SOUND.C:91): whether a theme may start again by itself when it ends.</summary>
        private static readonly bool[] s_repeats =
        {
            false, false, true, true, true, true, true, true, true, false, false, false, true, true
        };

        private static bool Repeats(int theme)
        {
            return theme < 0 || theme >= s_repeats.Length || s_repeats[theme];
        }

        /// <summary>The 3D view is up (the original's scrmode 1): not the map, not a conversation, a world there. The host
        /// sets it before Refresh; true by default.</summary>
        public bool OnGameView { get; set; } = true;

        private static bool IsLevel(int theme)
        {
            return theme >= FirstLevelTheme && theme <= LastLevelTheme;
        }

        private static bool IsCombat(int theme)
        {
            return theme >= FirstCombatTheme && theme <= LastCombatTheme;
        }

        /// <summary>Every frame: change_music_maybe (UWMusicMachine), on the 3D view while OnGameView (reference: RefreshMusic;
        /// the machine both games share).</summary>
        /// <param name="now">The time in seconds - the host's clock.</param>
        public void Refresh(bool weaponDrawn, float now)
        {
            ChangeMusicMaybe(weaponDrawn, OnGameView, 0, now);
        }

        /// <summary>The fanfare and Fleeing play to their end (uw1 SOUND.C change_music_maybe: MUSIC_VICTORY or 0x0B).</summary>
        protected override bool HoldsWhilePlaying(int theme)
        {
            return theme == FanfareTheme || theme == FleeingTheme;
        }

        protected override bool IsCombatTheme(int theme)
        {
            return IsCombat(theme);
        }

        protected override int ArmedThemeId => ArmedTheme;

        protected override void PickWalking(int level)
        {
            PickLevelTheme();
        }

        /// <summary>
        /// A PIECE HAS ENDED with nothing new asked (RefreshMusic_seg014_160D from label 1746): nothing requested - a random level theme;
        /// a request that equals the piece just ended stays and plays again. With the weapon drawn it is Armed either way.
        /// The change timer is cleared. ON THE 3D VIEW
        /// (scrmode 1) a walking theme or one that does not repeat (music_repeats) picks a new walking theme even over a
        /// request (uw1 sound/SOUND.C:977-981), so a request for
        /// the walking theme that had just ended does not play it again. The Introduction asked for again is followed by its
        /// follow theme (loop_music_maybe).
        /// </summary>
        protected override void OnPieceOver(bool drawn, bool gameScreen, int level, float now)
        {
            if (NewTheme == 0 || (gameScreen && (IsLevel(CurrentTheme) || !Repeats(CurrentTheme))))
                PickLevelTheme();
            else if (NewTheme == IntroTheme && CurrentTheme == IntroTheme)
                NewTheme = IntroFollowTheme;

            if (drawn)
                NewTheme = ArmedTheme;

            Load(NewTheme);
            _themeChanged = 0f;
        }

        /// <summary>The file name part of a theme: "AW" plus the number in octal (8 becomes 10).</summary>
        public static string GetFileNumber(int theme)
        {
            return ((char)('0' + (theme >> 3))).ToString() + (char)('0' + (theme & 7));
        }
    }
}
