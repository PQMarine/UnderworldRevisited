#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S SCHEDULES ON THE SESSION: the book in play, read from SCD.ARK the first time it is asked for, the
    /// host the rules run over (UWSessionScheduleHost), and the moments the original brings the schedules up to date - after
    /// a conversation (free_converse), a level change (ChangeLevel), passing time (pass_time) and on the day clock's step
    /// (duration_check's hour). The rules are UWScheduleRulesUw2's.
    /// </summary>
    public sealed class UWSessionSchedulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.SchedulesUw2).</summary>
        public UWSessionSchedulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The session's schedules, read the first time from SCD.ARK beside the loaded save (else the data's,
        /// a new game's); null without data, outside the second game or without the file.</summary>
        public UWScheduleBookUw2? Book()
        {
            UWSessionWorld world = _session.World;

            if (_session.Data == null || !_session.Game.Facts.Critter.KeepsSchedules)
                return null;

            if (world.Schedules != null)
                return world.Schedules;

            string dataPath = _session.Data.DataPath;
            string path = Path.Combine(world.IsSavegame ? world.SavegamePath : dataPath, UWSaveCodec.ScheduleFileName);

            if (!File.Exists(path))
                path = Path.Combine(dataPath, UWSaveCodec.ScheduleFileName);

            if (!File.Exists(path))
                return null;

            world.Schedules = UWScheduleBookUw2.Read(UWArk.Read(path, UWArk.LayoutEnum.Uw2));

            return world.Schedules;
        }

        /// <summary>A host for the castle hacks (36, 37) fired from a trap; null outside the second game's session.</summary>
        public UWSessionScheduleHost? Host()
        {
            return CanRun ? new UWSessionScheduleHost(_session, null) : null;
        }

        /// <summary>Sched_SetAllClocks(1): every schedule up to date for the current level. talkingTo: the partner of the
        /// conversation that just ended, whom a kill row spares.</summary>
        public void RunAll(UWObject? talkingTo = null)
        {
            UWScheduleBookUw2? book = Book();

            if (book == null || !CanRun)
                return;

            int error = _session.ScheduleRulesUw2.SetAllClocks(book, new UWSessionScheduleHost(_session, talkingTo));

            if (error != 0)
                UWLog.Info("[Session] The schedules stopped with " + error + ".");
        }

        /// <summary>duration_check's hour: block 0 after X clock 0 stepped on.</summary>
        public void StepDay()
        {
            UWScheduleBookUw2? book = Book();

            if (book != null && CanRun)
                _session.ScheduleRulesUw2.StepDay(book, new UWSessionScheduleHost(_session, null));
        }

        private bool CanRun => _session.Game.Facts.Critter.KeepsSchedules && _session.World.CurrentLevel != null
            && _session.World.LevelWorld != null && _session.PlayerState.Record.FileUw2 != null;
    }
}
