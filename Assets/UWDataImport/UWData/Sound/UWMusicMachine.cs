#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MUSIC'S CHANGE MACHINE, BOTH GAMES': change_music_maybe of
    /// uw1 and uw2 sound/SOUND.C, the same routine in both. Every frame: a
    /// theme the game holds plays to its end; ten seconds after the last combat a combat theme gives way to the armed theme
    /// (the weapon drawn) or a walking one; a request starts at once, but one combat theme replaces another at most every
    /// eight seconds (a refused one counts as a change); with no request and the piece over, the game's own rule picks
    /// what follows (OnPieceOver).
    ///
    /// THE GAME'S PART is the subclass's: which themes are held, which are combat, the armed theme, how a walking theme is
    /// picked, and what follows a piece. The time is the host's, in seconds (GAME_TIME counts 1/256 s: 0xA00 and 0x800
    /// are ten and eight).
    /// </summary>
    public abstract class UWMusicMachine
    {
        /// <summary>0xA00 ticks after the last combat a combat theme gives way.</summary>
        public const float CombatTimeout = 10f;

        /// <summary>0x800 ticks between two combat themes.</summary>
        public const float CombatChangeMinimum = 8f;

        protected readonly IUWMusicOutputPort _output;

        protected UWMusicMachine(IUWMusicOutputPort output)
        {
            _output = output;
        }

        /// <summary>curmusic: the theme loaded.</summary>
        public int CurrentTheme { get; protected set; }

        /// <summary>newmusic: the theme wanted next, 0 for none.</summary>
        public int NewTheme { get; protected set; }

        /// <summary>lastcombattime: the last combat.</summary>
        protected float _lastCombat = -1000f;

        /// <summary>theme_changed: when a combat theme last began.</summary>
        protected float _themeChanged;

        /// <summary>A theme that plays to its end whatever is asked (the first game's victory and fleeing, the second
        /// game's victory).</summary>
        protected abstract bool HoldsWhilePlaying(int theme);

        protected abstract bool IsCombatTheme(int theme);

        /// <summary>MUSIC_ARMED.</summary>
        protected abstract int ArmedThemeId { get; }

        /// <summary>A walking theme asked for next (the first game's three level themes, the second game's world's).</summary>
        protected abstract void PickWalking(int level);

        /// <summary>The piece is over and nothing new is asked: the game's rule for what follows, loaded.</summary>
        protected abstract void OnPieceOver(bool drawn, bool gameScreen, int level, float now);

        /// <summary>load_new_music with start: the theme from its beginning, the request cleared.</summary>
        protected void Load(int theme)
        {
            CurrentTheme = theme;
            NewTheme = 0;

            if (theme <= 0)
                _output.Stop();
            else
                _output.Play(theme);
        }

        /// <summary>change_music_maybe: see the class.</summary>
        /// <param name="drawn">player->drawn.</param>
        /// <param name="gameScreen">scrmode 1, the 3D view.</param>
        protected void ChangeMusicMaybe(bool drawn, bool gameScreen, int level, float now)
        {
            if (!_output.IsReady)
                return;

            if (HoldsWhilePlaying(CurrentTheme) && _output.IsPlaying)
                return;

            if (IsCombatTheme(CurrentTheme) && now > _lastCombat + CombatTimeout)
            {
                if (drawn)
                    NewTheme = ArmedThemeId;
                else
                    PickWalking(level);
            }

            if (NewTheme != 0 && NewTheme != CurrentTheme)
            {
                if (IsCombatTheme(CurrentTheme) && IsCombatTheme(NewTheme))
                {
                    if (now > _themeChanged + CombatChangeMinimum)
                    {
                        Load(NewTheme);
                        _themeChanged = now;
                    }
                    else
                        NewTheme = CurrentTheme;
                }
                else
                    Load(NewTheme);

                // After a load the request is 0; only a refused combat change leaves one here.
                if (IsCombatTheme(NewTheme))
                    _themeChanged = now;
            }
            else if (!_output.IsPlaying)
                OnPieceOver(drawn, gameScreen, level, now);
        }
    }
}
