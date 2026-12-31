#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHICH MUSIC PLAYS WHEN IN THE SECOND GAME: uw2 sound/SOUND.C's set_new_music,
    /// set_random_walking_music, load_new_music, loop_music_maybe and change_music_maybe, engine-free. UWAudioService
    /// holds it beside the first game's UWMusicSelector, whose rules differ in more than the numbers.
    ///
    /// THE THEMES (include/sound.h:45-54), the number in octal naming SOUND\UWAnn.XMI (UWRnn on the MT-32):
    ///    1  the main menu            2  the foe nearly dead    3  combat         4  the player badly hurt
    ///    5  the weapon drawn         6  victory                7  death          8-15  walking, by world
    ///   0x18 (UWA30) the intro, left to repeat; 1, 6 and 7 are followed by 10 (loop_music_maybe).
    ///
    /// THE WORLDS: (level - 1) / 8, nine of them, each with three walking themes (walking_music); a new world always
    /// starts with its first. A request (SetNewMusic) is dropped while the victory theme plays. ChangeMusicMaybe runs
    /// in the session, LoopMusicMaybe in the screens that loop on their own (the menu, the creation, a conversation, the
    /// map). The time is the host's, in seconds (GAME_TIME counts 1/256 s: 0xA00 and 0x800 are ten and eight).
    /// </summary>
    public sealed class UWMusicSelectorUw2 : UWMusicMachine
    {
        public const int MenuTheme = 1;

        public const int FoeHurtTheme = 2;

        public const int CombatTheme = 3;

        public const int DangerTheme = 4;

        public const int ArmedTheme = 5;

        public const int VictoryTheme = 6;

        public const int DeathTheme = 7;

        public const int FirstWalkingTheme = 8;

        public const int LastWalkingTheme = 15;

        public const int IntroTheme = 0x18;

        /// <summary>What follows the menu, victory and death themes when they end (loop_music_maybe); also the theme of
        /// the gem, the jail and the waking from a dream (SKILLS.C:696, :717, WORLDEV.C:2291).</summary>
        public const int FollowTheme = 10;

        /// <summary>set_random_walking_music's picks: the world's first theme, a random one, the one chosen unless the
        /// world changed.</summary>
        public const int PickFirst = 0;

        public const int PickRandom = -1;

        public const int PickKeep = -2;

        /// <summary>walking_music (SOUND.C:175), by world and pick.</summary>
        private static readonly int[,] s_walkingMusic =
        {
            { 0x0A, 0x0C, 0x0E }, { 0x09, 0x0A, 0x0F }, { 0x0B, 0x0D, 0x0A },
            { 0x0C, 0x0D, 0x09 }, { 0x08, 0x0B, 0x0E }, { 0x0D, 0x08, 0x0F },
            { 0x0E, 0x09, 0x08 }, { 0x0F, 0x0B, 0x0A }, { 0x08, 0x0C, 0x09 }
        };

        public const int WorldCount = 9;

        /// <summary>music_world: the world the walking theme was last chosen for, 0xFF at the start.</summary>
        public int MusicWorld { get; private set; } = 0xFF;

        private readonly System.Func<IUWRandom> _random;

        /// <param name="random">The presentation's generator, asked at each pick: the machine outlives a session.</param>
        public UWMusicSelectorUw2(IUWMusicOutputPort output, System.Func<IUWRandom> random) : base(output)
        {
            _random = random;
        }

        /// <summary>The walking theme of a world and pick.</summary>
        public static int WalkingTheme(int world, int pick)
        {
            return s_walkingMusic[world, pick];
        }

        /// <summary>The world of a level, (level - 1) / 8, kept inside the table.</summary>
        public static int WorldOf(int level)
        {
            int world = (level - 1) / 8;

            return world < 0 ? 0 : world >= WorldCount ? WorldCount - 1 : world;
        }

        public static bool IsWalking(int theme)
        {
            return theme >= FirstWalkingTheme && theme <= LastWalkingTheme;
        }

        public static bool IsCombat(int theme)
        {
            return theme >= FoeHurtTheme && theme <= DangerTheme;
        }

        /// <summary>The quarter of the hit points: hp * 64 / (most + 1) under it (AI.C:1515, :1523).</summary>
        public const int HurtRatio = 0x10;

        /// <summary>The theme of a damage to the player by someone (damage_critter, AI.C:1522): the danger theme below a
        /// quarter of the hit points (playerdat->avghit, the most), else the combat theme.</summary>
        public static int PlayerDamagedTheme(int currentHealth, int maxHealth)
        {
            return (currentHealth << 6) / (maxHealth + 1) < HurtRatio ? DangerTheme : CombatTheme;
        }

        /// <summary>The output playing nothing counts as a piece over (music_over without a sequence).</summary>
        private bool MusicOver => !_output.IsPlaying;

        /// <summary>set_new_music: a theme asked for next, unless the victory theme is playing.</summary>
        public void SetNewMusic(int theme)
        {
            if (CurrentTheme != VictoryTheme)
                NewTheme = theme;
        }

        /// <summary>set_random_walking_music: the walking theme of the player's world - PickFirst, PickRandom or
        /// PickKeep (nothing unless the world changed); a new world always takes its first. Not held back by the victory
        /// theme (it writes newmusic itself).</summary>
        public void SetRandomWalkingMusic(int pick, int level)
        {
            int world = WorldOf(level);

            if (world != MusicWorld)
            {
                MusicWorld = world;
                pick = PickFirst;
            }
            else if (pick == PickKeep)
                return;

            // From the presentation's generator, as the first game's level theme (UWMusicSelector.PickLevelTheme).
            if (pick == PickRandom)
                pick = _random().Next(3);

            NewTheme = s_walkingMusic[world, pick];
        }

        /// <summary>load_new_music with start: the theme (0: the current one) from its beginning; the request is
        /// cleared.</summary>
        public void LoadNewMusic(int theme)
        {
            if (!_output.IsReady)
                return;

            Load(theme == 0 ? CurrentTheme : theme);
        }

        /// <summary>The last combat (lastcombattime, AI.C:1125, :1520, :1527).</summary>
        public void MarkCombat(float now)
        {
            _lastCombat = now;
        }

        /// <summary>loop_music_maybe: a piece over starts again, the menu, victory and death themes give way to
        /// FollowTheme.</summary>
        public void LoopMusicMaybe()
        {
            // Nothing loaded yet (before the menu's theme): nothing to start again.
            if (!_output.IsReady || !MusicOver || CurrentTheme == 0)
                return;

            int theme = CurrentTheme;

            if (theme == MenuTheme || theme == VictoryTheme || theme == DeathTheme)
                theme = FollowTheme;

            LoadNewMusic(theme);
        }

        /// <summary>
        /// change_music_maybe (SOUND.C:1581): the victory theme plays to its end; ten seconds after the last combat a
        /// combat theme gives way to the armed theme (the weapon drawn) or a walking one; a request starts at once, but
        /// one combat theme replaces another at most every eight seconds (a refused one counts as a change, as there);
        /// a piece over without a request: on the game screen a walking theme is picked unless it was a combat theme or
        /// the intro, the armed theme follows a drawn weapon unless it was combat, and a walking or combat theme or the
        /// intro repeats.
        /// </summary>
        /// <param name="drawn">player->drawn.</param>
        /// <param name="gameScreen">scrmode 1, the session's own screen.</param>
        public new void ChangeMusicMaybe(bool drawn, bool gameScreen, int level, float now)
        {
            base.ChangeMusicMaybe(drawn, gameScreen, level, now);
        }

        /// <summary>The victory theme plays to its end (SOUND.C:1581).</summary>
        protected override bool HoldsWhilePlaying(int theme)
        {
            return theme == VictoryTheme;
        }

        protected override bool IsCombatTheme(int theme)
        {
            return IsCombat(theme);
        }

        protected override int ArmedThemeId => ArmedTheme;

        protected override void PickWalking(int level)
        {
            SetRandomWalkingMusic(PickRandom, level);
        }

        /// <summary>A piece over without a request: on the game screen a walking theme is picked unless it was a combat
        /// theme or the intro, the armed theme follows a drawn weapon unless it was combat, and a walking or combat theme or
        /// the intro repeats.</summary>
        protected override void OnPieceOver(bool drawn, bool gameScreen, int level, float now)
        {
            bool kept = IsWalking(CurrentTheme) || IsCombat(CurrentTheme) || CurrentTheme == IntroTheme;

            if ((!kept || IsWalking(CurrentTheme)) && gameScreen)
                SetRandomWalkingMusic(PickRandom, level);

            if (drawn && !IsCombat(CurrentTheme))
                NewTheme = ArmedTheme;
            else if (kept && NewTheme == 0)
                NewTheme = CurrentTheme;

            LoadNewMusic(NewTheme);
            _themeChanged = IsCombat(NewTheme) ? now : 0f;
        }

        /// <summary>The weapon drawn (pick_fightmode, the fight button; INTERACT.C:683, :713): the armed theme unless
        /// a combat theme plays.</summary>
        public void OnWeaponDrawn()
        {
            if (!IsCombat(CurrentTheme))
                SetNewMusic(ArmedTheme);
        }

        /// <summary>The weapon sheathed by the fight icon (deal_with_icons, INTERACT.C:688): a walking theme by chance only
        /// while the armed one plays - combat music goes on.</summary>
        public void OnWeaponSheathed(int level)
        {
            if (CurrentTheme == ArmedTheme)
                SetRandomWalkingMusic(PickRandom, level);
        }

        /// <summary>The weapon put away (punt_fightmode, INTERACT.C:726): a walking theme by chance, whatever plays.</summary>
        public void OnWeaponPutAway(int level)
        {
            SetRandomWalkingMusic(PickRandom, level);
        }

        /// <summary>Turned on (turn_music, SOUND.C:1014): with nothing loaded, a random walking theme.</summary>
        public void TurnOn(int level)
        {
            if (CurrentTheme != 0)
            {
                LoadNewMusic(CurrentTheme);
                return;
            }

            SetRandomWalkingMusic(PickRandom, level);
            LoadNewMusic(NewTheme);
        }
    }
}
