#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Where the two games' ends part: the end cutscene, the menu's theme as it starts,
    /// the credits after the two end screens. The first game's EndGameFunctions_ovr143_1186 plays cutscene 1, WIN1.BYT and
    /// WIN2.BYT (no credits, the reference's credits are not the original's); the second game's player_won_game (uw2
    /// game/SKILLS.C, from cs_check) loads the menu's theme (show_cutscene(2)'s load_new_music), plays cutscene 2, BYT.ARK 8
    /// and 9, then the credits (10).
    /// </summary>
    public sealed class UWEndRows
    {
        /// <summary>The end's cutscene.</summary>
        public int EndCutscene { get; }

        /// <summary>The credits' cutscene after the end screens, -1 for none.</summary>
        public int CreditsCutscene { get; }

        /// <summary>The menu's theme starts with the end.</summary>
        public bool StartsMenuTheme { get; }

        /// <summary>The tick's victory check runs (UWGameSession.StepVictory: the end trap's mode, the talisman counter): the
        /// first game's; the second game ends by cs_check.</summary>
        public bool ChecksVictory { get; }

        public UWEndRows(int endCutscene, int creditsCutscene, bool startsMenuTheme, bool checksVictory)
        {
            EndCutscene = endCutscene;
            CreditsCutscene = creditsCutscene;
            StartsMenuTheme = startsMenuTheme;
            ChecksVictory = checksVictory;
        }

        /// <summary>The first game's: cutscene 1, no credits, no theme of its own, the tick's victory check.</summary>
        public static readonly UWEndRows Uw1 = new UWEndRows(UWObjectMechanics.EndgameCutscene, -1, false, true);

        /// <summary>The second game's: cutscene 2 (Escape does not end it, UWCutsceneRunnerUw2), the credits (10), the menu's
        /// theme; then real_death(0), no final death cutscene.</summary>
        public static readonly UWEndRows Uw2 = new UWEndRows(UWStoryRulesUw2.EndingCutscene, UWStoryRulesUw2.CreditsCutscene, true, false);
    }

    /// <summary>
    /// THE PORT OF THE END: the two end screens and the main menu. Without a port the end runs through at once and the game
    /// goes on.
    /// </summary>
    public interface IUWEndPort
    {
        /// <summary>The two end screens, each until a key or a click, then the action; at once where nothing can show
        /// them.</summary>
        void ShowEndScreens(Action then);

        /// <summary>The finished or lost game left for the main menu with a session of its own; false where there is no menu to
        /// go to.</summary>
        bool LeaveToMenu();
    }

    /// <summary>
    /// THE END ONCE, for both games (the first game's end trap, the second game's cs_check): the session marks the end
    /// (UWSessionFlow.IsEnding, once - a second call does nothing), the world stands and what it keeps sounding goes quiet
    /// (UWClockHolds.VictoryHold), the menu's theme if the game's row says so, the end's cutscene, the two end screens, the
    /// credits if the game has them, then the main menu. The end stays marked until the scene goes; without a menu the clock is
    /// let go and the end ends, so the game does not go on frozen.
    /// </summary>
    public sealed class UWEndFlow
    {
        private readonly UWGameSession _session;

        private readonly UWEndRows _rows;

        public UWEndFlow(UWGameSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _rows = session.Game.End;
        }

        /// <summary>Starts the end; false when it runs already.</summary>
        public bool Run()
        {
            if (!_session.Flow.BeginEnding())
                return false;

            UWLog.Info("[Session] The game is won: the ending.");
            _session.Program.ClockHolds.Hold(UWClockHolds.VictoryHold);

            if (_rows.StartsMenuTheme)
                _session.Presentation.StartMusicTheme(UWMusicSelectorUw2.MenuTheme);

            _session.Sequence.Play(_rows.EndCutscene, ShowScreens);

            return true;
        }

        private void ShowScreens()
        {
            if (_session.Ports.End != null)
                _session.Ports.End.ShowEndScreens(AfterScreens);
            else
                AfterScreens();
        }

        private void AfterScreens()
        {
            if (_rows.CreditsCutscene >= 0)
                _session.Sequence.Play(_rows.CreditsCutscene, Leave);
            else
                Leave();
        }

        private void Leave()
        {
            if (_session.Ports.End != null && _session.Ports.End.LeaveToMenu())
                return;

            _session.Program.ClockHolds.Release(UWClockHolds.VictoryHold);
            _session.Flow.EndEnding();
        }
    }

    public sealed partial class UWGameSession
    {
        /// <summary>The won game's end (UWEndFlow): false when it runs already.</summary>
        public bool PlayEnd()
        {
            return new UWEndFlow(this).Run();
        }
    }
}
