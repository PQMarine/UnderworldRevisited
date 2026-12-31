#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S MUSIC DIRECTOR: the events onto UWMusicSelectorUw2, and the
    /// per-frame logic. Its own entries (RequestNow,
    /// Walking, Load) are the second game's screens' and rules'.
    /// </summary>
    public sealed class UWMusicDirectorUw2 : IUWMusicDirector
    {
        private readonly IUWMusicFramePort _host;

        private readonly UWMusicSelectorUw2 _selector;

        /// <summary>The music was off on the last frame (turn_music: switched on again, it starts anew).</summary>
        private bool _musicOff;

        public UWMusicDirectorUw2(IUWMusicOutputPort output, IUWMusicFramePort host)
        {
            _host = host;
            _selector = new UWMusicSelectorUw2(output, () => host.Random);
        }

        public int CurrentTheme => _selector.CurrentTheme;

        public int NewTheme => _selector.NewTheme;

        /// <summary>Nothing: the second game's selector is not reset at a scene's start (not
        /// compared with the original).</summary>
        public void Reset()
        {
        }

        /// <summary>set_new_music: a theme asked for, taken by the next change_music_maybe.</summary>
        public void Request(int theme)
        {
            _selector.SetNewMusic(theme);
        }

        public void MarkCombat()
        {
            _selector.MarkCombat(_host.Frame.Now);
        }

        public void FightChanged(UWFightChange change)
        {
            switch (change)
            {
                case UWFightChange.Drawn:
                    _selector.OnWeaponDrawn();
                    break;
                case UWFightChange.Sheathed:
                    _selector.OnWeaponSheathed(_host.Frame.Level);
                    break;
                case UWFightChange.PutAway:
                    _selector.OnWeaponPutAway(_host.Frame.Level);
                    break;
            }
        }

        /// <summary>damage_critter with the player hit by someone (AI.C:1522; UW2 plan phase 5 part B): the danger theme
        /// below a quarter of the hit points, else the combat theme, and the combat timer. Who hit him does not
        /// matter.</summary>
        public void PlayerDamaged(int currentHealth, int maxHealth, bool byPlayer)
        {
            _selector.SetNewMusic(UWMusicSelectorUw2.PlayerDamagedTheme(currentHealth, maxHealth));
            _selector.MarkCombat(_host.Frame.Now);
        }

        /// <summary>The level's load, the weapon sheathed: the world's walking theme, kept within a world (GAMEWRAP.C:457,
        /// set_random_walking_music(-2); UW2 plan phase 5 part A).</summary>
        public void LevelChanged(bool fightDrawn)
        {
            if (!fightDrawn)
                Walking(UWMusicSelectorUw2.PickKeep);
        }

        /// <summary>The menu's theme 1, followed by 10 while the menu waits (MAINMENU.C:147, :297).</summary>
        public void MainMenuShown()
        {
            RequestNow(UWMusicSelectorUw2.MenuTheme);
        }

        /// <summary>Nothing: the game screen brings the first walking theme (UWWorldViewUw2).</summary>
        public void MainMenuHidden()
        {
        }

        /// <summary>
        /// EVERY FRAME (UW2 plan phase 5 part A): with the music off nothing changes (music_on), switched on it starts again
        /// (turn_music). The screens that loop on their own - the menu and the creation (MAINMENU.C:297, CHARGEN.C:467), a
        /// conversation (CONVERSE.C:335), the map (AUTOMAP.C:818) - let a piece over start again, loop_music_maybe; the
        /// session keeps the right theme, change_music_maybe (INTERACT.C:115, from the main loop).
        /// </summary>
        public void Tick()
        {
            UWMusicFrame frame = _host.Frame;

            if (!frame.MusicEnabled)
            {
                _musicOff = true;
                return;
            }

            if (_musicOff)
            {
                _musicOff = false;

                if (_selector.CurrentTheme != 0 || frame.GameScreenUp)
                {
                    _selector.TurnOn(frame.Level);
                    return;
                }
            }

            // A cutscene keeps the music with change_music_maybe (anm_sound, CUTS.C), off the game screen.
            if (frame.CutscenePlaying)
            {
                _selector.ChangeMusicMaybe(false, false, frame.Level, frame.Now);

                return;
            }

            if (frame.MenuOpen || frame.ConversationOpen || frame.MapOpen || !frame.GameScreenUp)
                _selector.LoopMusicMaybe();
            else
                _selector.ChangeMusicMaybe(frame.WeaponDrawn, true, frame.Level, frame.Now);
        }

        // ------------------------------------------------- The second game's own

        /// <summary>set_new_music then change_music_maybe at once, as the screens ask (the menu's theme, MAINMENU.C:147;
        /// the armed theme on leaving the map, AUTOMAP.C:233).</summary>
        public void RequestNow(int theme)
        {
            _selector.SetNewMusic(theme);
            ChangeNow();
        }

        /// <summary>set_random_walking_music (UWMusicSelectorUw2.PickFirst, PickRandom, PickKeep); now runs
        /// change_music_maybe at once, as on entering a conversation, the map or sleep (CONVERSE.C:172, AUTOMAP.C:102,
        /// SKILLS.C:452).</summary>
        public void Walking(int pick, bool now = false)
        {
            _selector.SetRandomWalkingMusic(pick, _host.Frame.Level);

            if (now)
                ChangeNow();
        }

        /// <summary>load_new_music: a theme at once, past the victory theme (the death theme, SKILLS.C:843).</summary>
        public void Load(int theme)
        {
            if (_host.Frame.MusicEnabled)
                _selector.LoadNewMusic(theme);
        }

        private void ChangeNow()
        {
            UWMusicFrame frame = _host.Frame;

            if (frame.MusicEnabled)
                _selector.ChangeMusicMaybe(frame.WeaponDrawn, !frame.MenuOpen && !frame.ConversationOpen && !frame.MapOpen,
                    frame.Level, frame.Now);
        }
    }
}
