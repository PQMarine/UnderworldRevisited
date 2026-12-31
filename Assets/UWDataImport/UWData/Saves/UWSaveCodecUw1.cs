#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S PART OF A SAVE: a loaded save or a newly created character; the slot prepared from the loaded save
    /// (or from DATA's LEV.ARK and the creation's PLAYER.DAT); PLAYER.DAT from the record,
    /// then LEV.ARK through UWSaveCodec.SaveWorld with object 1 of the player's level taken from the record just
    /// written. The frame (UWSaveCodec.Save) makes the .bak copies, writes BGLOBALS.DAT and adopts the
    /// saved slot.
    /// </summary>
    public sealed class UWSaveCodecUw1 : IUWSaveCodecVariant
    {
        /// <summary>The files a slot is prepared with.</summary>
        private static readonly string[] s_baseFiles = { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT" };

        private readonly UWSavegameStore.Snapshot _snapshot;

        /// <summary>snapshot: the place and the sound switches (UWSavegameStore.Snapshot).</summary>
        public UWSaveCodecUw1(UWSavegameStore.Snapshot snapshot)
        {
            _snapshot = snapshot;
        }

        public string? Refusal(UWGameSession session)
        {
            if (!session.World.IsSavegame && !session.PlayerState.Record.IsNewCharacter)
                return "Saving only works from a loaded savegame or with a newly created character.";

            return null;
        }

        /// <summary>INTO AN EMPTY SLOT the loaded savegame is copied first and then overwritten - the same base as when
        /// saving into its own slot. A NEWLY CREATED CHARACTER has no savegame: then LEV.ARK from the data folder and the
        /// PLAYER.DAT from character creation are the base. BACKUPS: the first write into a slot creates .bak copies.</summary>
        public void PrepareSlot(UWGameSession session, string slotPath)
        {
            string? source = session.World.SavegamePath;

            if (string.IsNullOrEmpty(source))
                PrepareNewGame(session, slotPath);
            else
                CopyBase(source, slotPath);
        }

        public string? WriteGameFiles(UWGameSession session, string slotPath)
        {
            UWSavegameStore.Snapshot snapshot = _snapshot;
            UWPlayerRecordUw1? record = session.PlayerState.Record.FileUw1;
            if (record == null)
                return "No record of the first game to save.";

            string? error = WriteFromRecord(session, record, slotPath, snapshot);

            if (error != null)
                return error;

            // Object 1 of the level is the character itself, a second time - from the record, which holds the PLAYER.DAT just
            // written, which is how the original keeps the two identical.
            if (!session.SaveCodec.SaveWorld(slotPath, record.LevelPlayerSlot(), snapshot.LevelIndex))
                return "Character saved, but not the map.";

            return null;
        }

        /// <summary>
        /// THE FIRST GAME'S PLAYER.DAT FROM ITS RECORD: the sound switches, the kin alarm, the place, the inventory and the
        /// player object into the session's record, and the file written from it - as the original writes its
        /// player record from memory.
        /// </summary>
        private string? WriteFromRecord(UWGameSession session, UWPlayerRecordUw1 record, string slotPath, UWSavegameStore.Snapshot snapshot)
        {
            UWSessionPlayer player = session.PlayerState;

            record.WriteSoundAndMusic(snapshot.SoundEnabled, snapshot.MusicEnabled);

            // Without a running game (a tool's or a check's save) the record's alarm and inventory go as they stand.
            if (player.Vitals != null)
                session.CritterAlarm.WriteInto(record, session.CritterClock.Clock);

            record.EnsurePlayerObject();
            record.WritePosition(snapshot.PositionX, snapshot.PositionY, snapshot.PositionZ, snapshot.Heading, snapshot.LevelIndex + 1);

            UWInventoryModel? inventory = player.Inventory;
            string? error = inventory != null
                ? UWInventoryWorkspace.WriteInto(record, inventory.GetSavegameEquipment(), inventory.Backpack,
                    Math.Max(0, inventory.GetCarriedTenthStones()))
                : null;

            if (error != null)
                return error;

            record.KeyFromName();

            try
            {
                File.WriteAllBytes(Path.Combine(slotPath, UWSaveCodec.PlayerFileName), record.ToBytes());
            }
            catch (Exception exception)
            {
                return "PLAYER.DAT not written: " + exception.Message;
            }

            return null;
        }

        /// <summary>
        /// The first state of a new character: LEV.ARK from the data folder (the levels are written
        /// over it right afterwards) and the PLAYER.DAT from the record the creation made. Whatever was in the slot the frame has backed up (UWSaveCodec.Save).
        /// </summary>
        private void PrepareNewGame(UWGameSession session, string target)
        {
            UWGameData data = session.Data ?? throw new InvalidOperationException("a session without data has no game to save");
            UWPlayerFile player = session.PlayerState.Record.File ?? throw new InvalidOperationException("a new game without a character");

            File.Copy(Path.Combine(data.DataPath, "LEV.ARK"), Path.Combine(target, "LEV.ARK"), true);

            File.WriteAllBytes(Path.Combine(target, UWSaveCodec.PlayerFileName), player.ToBytes());
        }

        /// <summary>Brings the base into the target slot if it is not itself the loaded one. An
        /// existing state there is replaced - it gets overwritten anyway. Since C3 the loaded one is the last
        /// saved slot.</summary>
        private static void CopyBase(string source, string target)
        {
            if (string.Equals(Path.GetFullPath(source).TrimEnd('\\', '/'),
                Path.GetFullPath(target).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                return;

            foreach (string file in s_baseFiles)
            {
                string from = Path.Combine(source, file);

                if (!File.Exists(from))
                    continue;

                // Backed up before by the frame (UWSaveCodec.Save).
                File.Copy(from, Path.Combine(target, file), true);
            }
        }
    }
}
