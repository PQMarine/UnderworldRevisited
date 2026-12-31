using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE MUSIC DIRECTORS: each game's director turns the shared events into
    /// its selector's calls. Driven on a logging output and a host whose frame the
    /// check sets; the second game's run against its selector called directly, the first game's against the
    /// selector's own numbers.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>A host whose frame the check sets.</summary>
        private sealed class FixedMusicHost : IUWMusicFramePort
        {
            private readonly CheckContext _context;

            public FixedMusicHost(CheckContext context)
            {
                _context = context;
            }

            public IUWRandom Random => _context.Session.PresentationRandom;

            public UWMusicFrame Value;

            public UWMusicFrame Frame => Value;
        }

        private void CheckMusicDirector()
        {
            Check.Group("Music directors: the shared events as the audio service called the selectors");

            Check.Str("the profiles make their games' directors",
                UWGameProfiles.Uw1.CreateMusicDirector(new LoggingMusicOutput(), new FixedMusicHost(_context)).GetType().Name + " "
                + UWGameProfiles.Uw2.CreateMusicDirector(new LoggingMusicOutput(), new FixedMusicHost(_context)).GetType().Name,
                "UWMusicDirectorUw1 UWMusicDirectorUw2");

            // The first game: the requests as UWMusicSelector numbers them.
            LoggingMusicOutput output = new LoggingMusicOutput();
            FixedMusicHost host = new FixedMusicHost(_context) { Value = new UWMusicFrame { MusicEnabled = true, Level = 1 } };
            UWMusicDirectorUw1 uw1 = new UWMusicDirectorUw1(output, host);
            System.Text.StringBuilder seen = new System.Text.StringBuilder();

            uw1.MainMenuShown();
            seen.Append(uw1.NewTheme).Append(' ');
            uw1.LevelChanged(false);
            seen.Append(uw1.NewTheme).Append(' ');
            uw1.MainMenuHidden();
            seen.Append(IsLevelTheme(uw1.NewTheme)).Append(' ');
            uw1.Request(UWMusicSelector.FanfareTheme);
            seen.Append(uw1.NewTheme).Append(' ');
            uw1.WorldStarted();
            seen.Append(IsLevelTheme(uw1.NewTheme)).Append(' ');
            output.IsPlaying = true;
            uw1.WorldStarted();
            seen.Append(uw1.NewTheme);
            Check.Str("UW1: the menu's Introduction; a level change: nothing; the menu left, the world without a piece: a "
                + "level theme; a request; a piece playing at the world's start: it ends first", seen.ToString(), "1 1 True 9 True 0");

            // The second game: the director against its selector called directly, the old way, on the same steps.
            string director = Uw2MusicRun(true);
            string direct = Uw2MusicRun(false);

            Check.Str("UW2: the director plays as the selector called directly (" + direct + ")", director, direct);
        }

        private static bool IsLevelTheme(int theme)
        {
            return theme >= UWMusicSelector.FirstLevelTheme && theme <= UWMusicSelector.LastLevelTheme;
        }

        /// <summary>The menu, the session's first walking theme on level 9, the weapon drawn, a hurt, a level change in the world,
        /// the death theme, the music off and on again - what the output played and the themes after each step. The weapon put
        /// away picks a walking theme by chance: both runs on the same seed (the presentation's generator,
        /// the music being no rule).</summary>
        private string Uw2MusicRun(bool director)
        {
            IUWRandom randomBefore = Session.Random.Active;

            Session.Random.Reseed(1234);
            Session.PresentationRandom.Reseed(1234);

            try
            {
                return Uw2MusicSteps(director);
            }
            finally
            {
                Session.Random.Use(randomBefore);
            }
        }

        private string Uw2MusicSteps(bool director)
        {
            LoggingMusicOutput output = new LoggingMusicOutput();
            FixedMusicHost host = new FixedMusicHost(_context);
            UWMusicDirectorUw2 musicDirector = new UWMusicDirectorUw2(output, host);
            UWMusicSelectorUw2 selector = new UWMusicSelectorUw2(output, () => Session.PresentationRandom);
            System.Text.StringBuilder seen = new System.Text.StringBuilder();
            System.Func<int> current = () => director ? musicDirector.CurrentTheme : selector.CurrentTheme;

            void Frame(bool menu, bool drawn, int level, float now, bool music = true)
            {
                host.Value = new UWMusicFrame
                {
                    Now = now, MusicEnabled = music, HasScene = true, HasWorld = !menu, WeaponDrawn = drawn, MenuOpen = menu,
                    GameScreenUp = !menu, Level = level
                };
            }

            void Note(string step)
            {
                seen.Append(step).Append(':').Append(output.Take()).Append('/').Append(current()).Append(' ');
            }

            // The menu (MainMenuShown: RequestNow(1)).
            Frame(true, false, 1, 0f);
            if (director) musicDirector.MainMenuShown();
            else { selector.SetNewMusic(UWMusicSelectorUw2.MenuTheme); selector.ChangeMusicMaybe(false, false, 1, 0f); }
            Note("menu");

            // The game screen's first walking theme, level 9, then a tick.
            Frame(false, false, 9, 1f);
            if (director) { musicDirector.Walking(UWMusicSelectorUw2.PickFirst); musicDirector.Tick(); }
            else { selector.SetRandomWalkingMusic(UWMusicSelectorUw2.PickFirst, 9); selector.ChangeMusicMaybe(false, true, 9, 1f); }
            Note("walk");

            // The weapon drawn, a tick.
            Frame(false, true, 9, 2f);
            if (director) { musicDirector.FightChanged(UWFightChange.Drawn); musicDirector.Tick(); }
            else { selector.OnWeaponDrawn(); selector.ChangeMusicMaybe(true, true, 9, 2f); }
            Note("drawn");

            // Hurt to a tenth, a tick.
            Frame(false, true, 9, 3f);
            if (director) { musicDirector.PlayerDamaged(10, 100, false); musicDirector.Tick(); }
            else
            {
                selector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(10, 100));
                selector.MarkCombat(3f);
                selector.ChangeMusicMaybe(true, true, 9, 3f);
            }
            Note("hurt");

            // Sheathed, a level change within the world (10), long after the fight.
            Frame(false, false, 10, 30f);
            if (director) { musicDirector.FightChanged(UWFightChange.PutAway); musicDirector.LevelChanged(false); musicDirector.Tick(); }
            else
            {
                selector.OnWeaponPutAway(10);
                selector.SetRandomWalkingMusic(UWMusicSelectorUw2.PickKeep, 10);
                selector.ChangeMusicMaybe(false, true, 10, 30f);
            }
            Note("level");

            // The death theme at once.
            if (director) musicDirector.Load(UWMusicSelectorUw2.DeathTheme);
            else selector.LoadNewMusic(UWMusicSelectorUw2.DeathTheme);
            Note("death");

            // The music off for a tick, then on again: turn_music.
            Frame(false, false, 10, 31f, false);
            if (director) musicDirector.Tick();
            Frame(false, false, 10, 32f);
            if (director) musicDirector.Tick();
            else selector.TurnOn(10);
            Note("on");

            return seen.ToString().Trim();
        }
    }
}
