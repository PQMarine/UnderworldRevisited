using System;
using System.Diagnostics;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What a check group may ask for: the data folder, the loaded data (loaded once, by the
    /// "Load" group or on first use), a fresh world after a group has changed one, a level by
    /// index.
    /// </summary>
    public sealed class CheckContext
    {
        public string DataPath { get; }

        /// <summary>A folder of save games (SAVE1 ...) for the round-trip check, or null.</summary>
        public string SavesPath;

        /// <summary>--record: the pin checks write their files instead of comparing.</summary>
        public bool Record;

        /// <summary>--sweep n: the motion sweep runs n starts a level and prints its report (0: the
        /// short regular sweep, no report).</summary>
        public int SweepRuns;

        /// <summary>The game.gog the data folder was extracted from, or null (a DATA folder given
        /// directly) - for a check that needs a file the extraction lacks.</summary>
        public string ImagePath;

        /// <summary>The second game's DATA folder, extracted from the same image into the tools' cache
        /// (UW2 plan phase 0 step 6), or null: no image, or one without the second game.</summary>
        public string Uw2DataPath;

        /// <summary>--uw2-saves: a folder of the second game's save games, or null.</summary>
        public string Uw2SavesPath;

        private UWGameSession _session;

        /// <summary>
        /// THE SESSION THE CHECKS RUN ON: the loaded game's, or the one a check put in its place for a while. Never null: without
        /// data, or after null, it is an empty session of the first game.
        /// </summary>
        public UWGameSession Session
        {
            get { return _session ?? (_session = new UWGameSession(UWGameProfiles.Uw1)); }
            set { _session = value; }
        }

        private DataImport _data;
        private bool _loadTried;
        private string _loadError;

        public CheckContext(string dataPath)
        {
            DataPath = dataPath;
        }

        /// <summary>--root: the project root the checks of the source tree and the pins use,
        /// instead of the folder with Assets above the working directory.</summary>
        public static string RootOverride;

        /// <summary>The project root (the folder with Assets, Tools and Docs), or null when there
        /// is no source tree here - a published build.</summary>
        public static string ProjectRoot
        {
            get { return RootOverride ?? UWRuleIndexScan.FindProjectRoot(); }
        }

        /// <summary>The data, or null when the folder could not be loaded (or no folder was given).</summary>
        public DataImport Data
        {
            get
            {
                if (!_loadTried)
                    TryLoad(out _);

                return _data;
            }
        }

        public bool HasData
        {
            get { return Data != null; }
        }

        /// <summary>Why the load failed, for the "Load" group's report.</summary>
        public string LoadError
        {
            get { return _loadError; }
        }

        /// <summary>Loads once; later calls return the first result.</summary>
        public bool TryLoad(out long milliseconds)
        {
            milliseconds = 0;

            if (_loadTried)
                return _data != null;

            _loadTried = true;

            if (string.IsNullOrEmpty(DataPath))
            {
                _loadError = "no data folder";

                return false;
            }

            try
            {
                Stopwatch watch = Stopwatch.StartNew();

                _data = new DataImport(DataPath, null, null, UWGameProfiles.Uw1);
                watch.Stop();

                Session = _data.Session;
                milliseconds = watch.ElapsedMilliseconds;

                return true;
            }
            catch (Exception exception)
            {
                _loadError = exception.Message;

                return false;
            }
        }

        /// <summary>
        /// Reloads the game state (LEV.ARK, PLAYER.DAT, BGLOBALS.DAT) in place, as starting a
        /// new game does. The runner calls it after every group that declares MutatesData, so a
        /// creature placed by one group is not counted by the next. Textures, strings and tables
        /// stay as loaded.
        /// </summary>
        public void FreshData()
        {
            if (_data != null)
            {
                _data.LoadGame(null);
                Session = _data.Session;
            }
        }

        /// <summary>The level with that 0-based index, or null when the data or the level is missing.</summary>
        public UWLevel Level(int index)
        {
            DataImport data = Data;

            return data != null && data.Session.World.Levels != null && data.Session.World.Levels.Count > index && index >= 0
                ? data.Session.World.Levels[index]
                : null;
        }
    }
}
