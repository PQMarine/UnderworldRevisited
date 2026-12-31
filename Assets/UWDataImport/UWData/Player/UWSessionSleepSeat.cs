#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE NIGHT'S SEAT OF THE SESSION (IUWSleepSeat): what UWSleepRules.Night asks of the game, answered by the session - the
    /// log, the second game's schedules, punt_void, the walking themes through the level's port, the dream as the session's
    /// sequence (UWSessionSequence).
    /// </summary>
    public sealed class UWSessionSleepSeat : IUWSleepSeat
    {
        private readonly UWGameSession _session;

        public UWSessionSleepSeat(UWGameSession session)
        {
            _session = session;
        }

        public void WakeFromVoid()
        {
            _session.PlayerState.Record.FileUw2?.Void.PuntVoid(_session.World.LevelWorld, out _);
        }

        public void Log(string line)
        {
            UWLog.Info(line);
        }

        public void RunSchedules()
        {
            _session.SchedulesUw2.RunAll();
        }

        public void WakingMusic()
        {
            _session.Ports.Level?.NightMusic();
        }

        /// <summary>The session's sequence plays the dream, shown or not.</summary>
        public bool CanShowDreams => true;

        /// <summary>The night's black ends and the dream takes its place (the original's full-screen cutscene covers the
        /// faded view).</summary>
        public void ShowDream(int cutscene)
        {
            _session.Black.EndNight();
            _session.Sequence.Play(cutscene, null);
        }
    }

    /// <summary>
    /// THE NIGHT FROM THE SESSION: UWSleepRules.Night over the session's world, vitals and seat.
    /// </summary>
    public sealed class UWSessionSleep
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.Sleep).</summary>
        public UWSessionSleep(UWGameSession session)
        {
            _session = session;
        }

        private Func<bool, bool, bool, bool>? _nightForChecks;

        /// <summary>A check's night in place of the session's (passed out, bedroll, bed); null gives the session's back.</summary>
        public void UseNightForChecks(Func<bool, bool, bool, bool>? night)
        {
            _nightForChecks = night;
        }

        /// <summary>player_sleep(-2), the faint after a meal or a drink: PASSED OUT, not gone to bed - the original asks nothing
        /// then, not the ground, not the enemies, and lets the surface do its work instead (UWSleepRules).</summary>
        public void PassOut()
        {
            Night(true, false, false);
        }

        /// <summary>player_sleep: on the ground, in the bedroll or in the bed (the second game's, which is a bedroll's night
        /// too). False when it is not possible at all; the scroll says why.</summary>
        public bool Night(bool passedOut, bool bedroll, bool bed)
        {
            if (_nightForChecks != null)
                return _nightForChecks(passedOut, bedroll, bed);

            if (_session.World.LevelWorld == null)
                return false;

            UWPlayerVitals? vitals = _session.PlayerState != null ? _session.PlayerState.Vitals : null;

            if (vitals == null)
                return false;

            // The second game's night refuses while one runs.
            if (_session.Game.Facts.Player.NightRefusesSleep && _session.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold))
                return false;

            return _session.SleepRules.Night(vitals, _session.World.LevelWorld.LevelIndex + 1, _session.World.LevelWorld,
                _session.World.SleepSeat, passedOut, bedroll, bed);
        }
    }
}
