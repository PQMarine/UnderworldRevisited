using System.IO;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// What the help window keeps with a save game: a readable file
    /// of our own in the save folder, SAVEn/UWR.json, which the original never reads. It holds the
    /// player's free notes (the help's third tab) and the modern action bar
    /// (UWModernActionBar) and the modern bags' open containers with their numbers (UWModernBags) -
    /// each piece as its path in the inventory (UWInventoryPaths) and its object number, taken at
    /// saving.
    ///
    /// ROBUST AGAINST A SAVE IT HAS NOT SEEN (saved over with the original,
    /// anything may have changed): the file keeps a stamp of the PLAYER.DAT written with it. When the
    /// save's PLAYER.DAT is another one (IsStale), or an entry's piece is not the one recorded, the
    /// entry is looked for by its object number among the carried things and kept only when exactly
    /// one fits (UWInventoryPaths.ResolveChecked); anything unreadable is dropped. The notes stay.
    /// Known limit: saving over the slot in the original leaves our file at its old
    /// state.
    ///
    /// Loaded with a save game (UWSceneStart), written after every successful save
    /// (UWSavegameWriter); a new character starts with empty notes.
    ///
    /// THE RUNNING GAME'S (UWRunningGame.Notes).
    ///
    /// THE MODS: the editor's packages applied when the save was made (UWMods.SaveRecord,
    /// UWModSaveRecord) - SavedMods, null for a file that keeps no record (made before, or none).
    /// </summary>
    public sealed class UWHelpNotes
    {
        public const string FileName = "UWR.json";

        private readonly UWMods _mods;

        public UWHelpNotes(UWMods mods)
        {
            _mods = mods;
        }

        /// <summary>The notes as the player wrote them.</summary>
        public string Notes { get; set; } = string.Empty;

        /// <summary>The action bar as the save game holds it - one path per slot, empty for an empty
        /// slot (UWModernUi.CaptureForSave, resolved after loading).</summary>
        public string[] ActionBarPaths { get; set; } = new string[0];

        /// <summary>The open bags as the save game holds them, in the order they opened, and their
        /// number badges.</summary>
        public string[] OpenBagPaths { get; set; } = new string[0];

        public int[] OpenBagNumbers { get; set; } = new int[0];

        /// <summary>The object number of each entry, -1 where none was recorded (older files).</summary>
        public int[] ActionBarIds { get; set; } = new int[0];

        public int[] OpenBagIds { get; set; } = new int[0];

        /// <summary>The save game's PLAYER.DAT is not the one this file was written with - the
        /// original (or something else) saved over the slot since.</summary>
        public bool IsStale { get; private set; }

        /// <summary>The editor's packages the save was made with (UWModSaveRecord's lines), null where its file keeps no
        /// record - a save made before 0.19.0, or by the DOS game.</summary>
        public string[] SavedMods { get; private set; }

        private const string PlayerFile = "PLAYER.DAT";

        /// <summary>Counts the loads and clears, so the action bar knows when to read the paths again.</summary>
        public int LoadCount { get; private set; }

        [System.Serializable]
        private class Data
        {
            public string Notes = string.Empty;

            public string[] ActionBar = new string[0];

            public string[] OpenBags = new string[0];

            public int[] OpenBagNumbers = new int[0];

            public int[] ActionBarIds = new int[0];

            public int[] OpenBagIds = new int[0];

            /// <summary>Length and FNV-1a hash of the PLAYER.DAT written with this file.</summary>
            public string SaveStamp = string.Empty;

            /// <summary>What the character has learned of the mantras and the hidden spells (UWKnowledge.Export,
            /// GitHub issue 19). Kept whatever the stamp says, as the notes.</summary>
            public string[] Knowledge = new string[0];

            /// <summary>What the quest log keeps (UWQuestLogRecord, GitHub issue 35), whatever the stamp says: the lines shown, the
            /// notes, the entries ticked off and the player's notes to them.</summary>
            public string[] SeenLines = new string[0];

            public string[] QuestNotes = new string[0];

            public string[] QuestTicks = new string[0];

            public string[] QuestTexts = new string[0];

            /// <summary>The lines were kept from the character's first step on (UWQuestLog.IsFromStart).</summary>
            public bool QuestsFromStart;

            /// <summary>Whether Mods was written (an empty list and none at all read alike otherwise).</summary>
            public bool ModsRecorded;

            /// <summary>The editor's packages applied when saving (UWModSaveRecord).</summary>
            public string[] Mods = new string[0];

            /// <summary>The second game's sleeper's feet in the Void plus one, 0 for none (UWGameSession.SleeperFeetZPos, the
            /// bridge's fix).</summary>
            public int SleeperFeet;
        }

        /// <summary>The empty state - also what a broken file leaves.</summary>
        private void Reset(UWDataImport.UWData.UWGameSession session)
        {
            Notes = string.Empty;
            ActionBarPaths = new string[0];
            OpenBagPaths = new string[0];
            OpenBagNumbers = new int[0];
            ActionBarIds = new int[0];
            OpenBagIds = new int[0];
            IsStale = false;
            SavedMods = null;
            session.Knowledge = new UWDataImport.UWData.UWKnowledge();
            session.QuestLog.Clear();
            session.SleeperFeetZPos = -1;
        }

        /// <summary>A fingerprint of a save folder's PLAYER.DAT, empty when it cannot be read.</summary>
        private static string Stamp(string folder)
        {
            try
            {
                byte[] data = File.ReadAllBytes(Path.Combine(folder, PlayerFile));
                ulong hash = 14695981039346656037UL;

                foreach (byte dataByte in data)
                {
                    hash ^= dataByte;
                    hash *= 1099511628211UL;
                }

                return data.Length + ":" + hash.ToString("X16");
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>Reads the file of a save folder; a folder without one gives empty notes. The knowledge, the quest log and
        /// the sleeper's feet go into session, the session made for this save (before it begins).</summary>
        public void LoadFrom(string folder, UWDataImport.UWData.UWGameSession session)
        {
            Reset(session);
            LoadCount++;
            Read(folder, session);
            session.QuestLog.NoteSaved();
        }

        private void Read(string folder, UWDataImport.UWData.UWGameSession session)
        {
            if (string.IsNullOrEmpty(folder))
                return;

            string path = Path.Combine(folder, FileName);

            if (!File.Exists(path))
                return;

            try
            {
                Data data = JsonUtility.FromJson<Data>(File.ReadAllText(path));

                if (data == null)
                    return;

                Notes = data.Notes ?? string.Empty;
                ActionBarPaths = data.ActionBar ?? new string[0];
                OpenBagPaths = data.OpenBags ?? new string[0];
                OpenBagNumbers = data.OpenBagNumbers ?? new int[0];
                ActionBarIds = data.ActionBarIds ?? new int[0];
                OpenBagIds = data.OpenBagIds ?? new int[0];
                session.Knowledge = UWDataImport.UWData.UWKnowledge.Import(data.Knowledge);
                session.QuestLog.Import(new UWDataImport.UWData.UWQuestLogRecord(data.SeenLines, data.QuestNotes, data.QuestTicks, data.QuestTexts,
                    data.QuestsFromStart));
                SavedMods = data.ModsRecorded ? data.Mods ?? new string[0] : null;
                session.SleeperFeetZPos = data.SleeperFeet - 1;
                IsStale = string.IsNullOrEmpty(data.SaveStamp) || data.SaveStamp != Stamp(folder);

                if (IsStale)
                    Debug.Log("[Help] " + path + " is older than the save game: its action bar and open bags are checked piece by piece.");
            }
            catch (System.Exception error)
            {
                // A broken file: the notes it may have held are lost, the game goes on without them.
                Reset(session);
                Debug.LogWarning("[Help] " + path + " could not be read: " + error.Message);
            }
        }

        public void SaveTo(string folder, UWDataImport.UWData.UWGameSession session)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return;

            UWDataImport.UWData.UWQuestLogRecord questLog = session.QuestLog.Export();

            try
            {
                File.WriteAllText(Path.Combine(folder, FileName), JsonUtility.ToJson(new Data
                {
                    Notes = Notes ?? string.Empty,
                    ActionBar = ActionBarPaths ?? new string[0],
                    OpenBags = OpenBagPaths ?? new string[0],
                    OpenBagNumbers = OpenBagNumbers ?? new int[0],
                    ActionBarIds = ActionBarIds ?? new int[0],
                    OpenBagIds = OpenBagIds ?? new int[0],
                    SaveStamp = Stamp(folder),
                    Knowledge = session.Knowledge.Export(),
                    SeenLines = questLog.SeenLines,
                    QuestNotes = questLog.Notes,
                    QuestTicks = questLog.Ticks,
                    QuestTexts = questLog.Texts,
                    QuestsFromStart = questLog.IsFromStart,
                    ModsRecorded = true,
                    Mods = _mods.SaveRecord(session.Game),
                    SleeperFeet = session.SleeperFeetZPos + 1
                }, true));

                // What is written is what the save holds now.
                IsStale = false;
            }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Help] notes could not be saved: " + error.Message);
            }
        }

        /// <summary>Empty notes, for a new character: session's knowledge and sleeper's feet as well.</summary>
        public void Clear(UWDataImport.UWData.UWGameSession session)
        {
            Reset(session);
            LoadCount++;
        }

        /// <summary>The recorded object number of entry at of an array, -1 if there is none.</summary>
        public static int IdAt(int[] ids, int at)
        {
            return ids != null && at >= 0 && at < ids.Length ? ids[at] : -1;
        }
    }
}
