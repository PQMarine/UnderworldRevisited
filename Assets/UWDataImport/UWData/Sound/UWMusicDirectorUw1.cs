#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S MUSIC DIRECTOR: the events onto UWMusicSelector. Its own entries (LetPieceEnd, PickLevelTheme, ResumeAfterInterruption) are the first game's
    /// screens' (the map, the conversation, the combat mode's end).
    /// </summary>
    public sealed class UWMusicDirectorUw1 : IUWMusicDirector
    {
        private readonly IUWMusicOutputPort _output;

        private readonly IUWMusicFramePort _host;

        private readonly UWMusicSelector _selector;

        public UWMusicDirectorUw1(IUWMusicOutputPort output, IUWMusicFramePort host)
        {
            _output = output;
            _host = host;
            _selector = new UWMusicSelector(output, () => host.Random);
        }

        public int CurrentTheme => _selector.CurrentTheme;

        public int NewTheme => _selector.NewTheme;

        public void Reset()
        {
            _selector.Reset();
        }

        /// <summary>UWMusicSelector.ChangeTheme: not during the fanfare.</summary>
        public void Request(int theme)
        {
            _selector.ChangeTheme(theme);
        }

        public void Load(int theme)
        {
            Request(theme);
        }

        public void MarkCombat()
        {
            _selector.MarkCombat(_host.Frame.Now);
        }

        /// <summary>During a conversation, where the weapon hand works too, the conversation's theme stays (its loop runs
        /// loop_music_maybe alone, uw1 conv/CONVERSE.C); its end picks by the weapon (ResumeAfterInterruption).</summary>
        public void FightChanged(UWFightChange change)
        {
            if (_host.Frame.ConversationOpen)
                return;

            switch (change)
            {
                case UWFightChange.Drawn:
                    _selector.OnWeaponDrawn();
                    break;
                case UWFightChange.Sheathed:
                    _selector.OnWeaponSheathed();
                    break;
                case UWFightChange.PutAway:
                    // The level theme whatever plays (seg014_1DC5_15C5).
                    _selector.PickLevelTheme();
                    break;
            }
        }

        /// <summary>UWMusicSelector.OnPlayerDamaged: the undecided or the losing combat theme, the winning one when his own
        /// missile hit him.</summary>
        public void PlayerDamaged(int currentHealth, int maxHealth, bool byPlayer)
        {
            _selector.OnPlayerDamaged(currentHealth, maxHealth, _host.Frame.Now, byPlayer);
        }

        /// <summary>A world begins: the level theme starts right away - unless a piece from the
        /// previous scene still plays: that one plays to its end, then a level theme follows (GitHub issue 34: the menu's
        /// request stayed and the piece looped).</summary>
        public void WorldStarted()
        {
            if (_output.IsPlaying)
                _selector.LetPieceEnd();
            else
                _selector.PickLevelTheme();
        }

        /// <summary>Nothing: the first game's level themes run on over a level change.</summary>
        public void LevelChanged(bool fightDrawn)
        {
        }

        /// <summary>The menu plays "Introduction" (the reference: main.cs, LoadXMI(IntroTheme)).</summary>
        public void MainMenuShown()
        {
            _selector.ChangeTheme(UWMusicSelector.IntroTheme);
        }

        public void MainMenuHidden()
        {
            _selector.PickLevelTheme();
        }

        /// <summary>
        /// Without a world nothing starts by itself until a theme has been asked for: otherwise the selector would take the
        /// silence for a piece that had ended and play a level theme for a moment until the main menu asks for its own.
        /// The piece's end counts on the 3D view only (scrmode 1): not the map, not a
        /// conversation, not outside the world.
        /// </summary>
        public void Tick()
        {
            UWMusicFrame frame = _host.Frame;

            if (frame.HasScene && !frame.HasWorld && _selector.CurrentTheme == 0 && _selector.NewTheme == 0)
                return;

            _selector.OnGameView = frame.HasWorld && !frame.ConversationOpen && !frame.MapOpen && !frame.OutsideWorld;
            _selector.Refresh(frame.WeaponDrawn, frame.Now);
        }

        // ------------------------------------------------- The first game's own

        /// <summary>The piece playing ends, then a level theme (UWMusicSelector.LetPieceEnd).</summary>
        public void LetPieceEnd()
        {
            _selector.LetPieceEnd();
        }

        /// <summary>One of the three level themes, at random.</summary>
        public void PickLevelTheme()
        {
            _selector.PickLevelTheme();
        }

        /// <summary>After the map, a conversation or the weapon put away: Armed with a drawn weapon, otherwise a level
        /// theme.</summary>
        public void ResumeAfterInterruption(bool weaponDrawn)
        {
            _selector.ResumeAfterInterruption(weaponDrawn);
        }
    }
}
