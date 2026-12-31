#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S PART OF A SAVE, the original's save as Underworld Exhumed docs/FORMATS.md has it: LEV.ARK through UWArk -
    /// every level's block written back from the session by UWLevelWriter (the shared 0x7C08 bytes) with its animation
    /// overlays and timers inside it (Anim_Save zeroes what follows the count, MAP.C:169), each automap and each page's
    /// notes, kept or appended by put_arc's rules and compressed where that is shorter; PLAYER.DAT - the
    /// loaded save's, else one without a save (UWPlayerRecordUw2.NewWithoutSave) - with the position, facing and level
    /// written in and the sound and music switches (as save_player_data writes them); SCD.ARK, the schedules in play or
    /// copied from where the world came from. BGLOBALS.DAT, DESC, the .bak copies, adopting the slot and
    /// the combat log are the frame's (UWSaveCodec.Save).
    /// A failure names its file ('LEV.ARK not written: ...').
    /// </summary>
    public sealed class UWSaveCodecUw2 : IUWSaveCodecVariant
    {
        private readonly int _levelIndex;
        private readonly int _positionX;
        private readonly int _positionY;
        private readonly int _zPosition;
        private readonly int _heading;
        private readonly bool _sound;
        private readonly bool _music;

        /// <summary>The place as the motion gives it (the record takes the words as they are, UWPlayerRecordUw2.WritePosition;
        /// levelIndex counted from 0) and the sound and music switches.</summary>
        public UWSaveCodecUw2(int levelIndex, int positionX, int positionY, int zPosition, int heading, bool sound, bool music)
        {
            _levelIndex = levelIndex;
            _positionX = positionX;
            _positionY = positionY;
            _zPosition = zPosition;
            _heading = heading;
            _sound = sound;
            _music = music;
        }

        public string? Refusal(UWGameSession session)
        {
            return session.World.Ark == null || session.World.Levels == null ? "No world to save." : null;
        }

        /// <summary>Nothing: every file of the slot is written whole.</summary>
        public void PrepareSlot(UWGameSession session, string slotPath)
        {
        }

        public string? WriteGameFiles(UWGameSession session, string slotPath)
        {
            UWSessionWorld world = session.World;
            string? from = world.IsSavegame ? world.SavegamePath : session.Data?.DataPath;
            byte[] levArk;

            if (from == null || world.Ark == null || world.Levels == null)
                return "No world to save.";

            try
            {
                levArk = BuildLevArk(session, world.Ark, world.Levels);
                File.WriteAllBytes(Path.Combine(slotPath, "LEV.ARK"), levArk);
            }
            catch (System.Exception error)
            {
                return "LEV.ARK not written: " + error.Message;
            }

            try
            {
                UWPlayerRecordUw2 player = session.PlayerState.Record.FileUw2 ?? UWPlayerRecordUw2.NewWithoutSave();

                player.WritePosition(_positionX, _positionY, _zPosition, _heading, _levelIndex + 1);
                player.WriteSoundAndMusic(_sound, _music);
                File.WriteAllBytes(Path.Combine(slotPath, UWSaveCodec.PlayerFileName), player.ToBytes());
                session.PlayerState.Record.Replace(player);
            }
            catch (System.Exception error)
            {
                return "PLAYER.DAT not written: " + error.Message;
            }

            try
            {
                // The schedules in play (G6 part 1) as they stand; never touched, the file they came from.
                string schedule = Path.Combine(from, UWSaveCodec.ScheduleFileName);

                if (world.Schedules != null)
                    File.WriteAllBytes(Path.Combine(slotPath, UWSaveCodec.ScheduleFileName), world.Schedules.ToBytes());
                else if (File.Exists(schedule) && !string.Equals(Path.GetFullPath(from), Path.GetFullPath(slotPath), System.StringComparison.OrdinalIgnoreCase))
                    File.Copy(schedule, Path.Combine(slotPath, UWSaveCodec.ScheduleFileName), true);
            }
            catch (System.Exception error)
            {
                return "SCD.ARK not written: " + error.Message;
            }

            world.RawLevelData = levArk;

            return null;
        }

        /// <summary>The session's levels, automaps and note pages into its archive; the archive's bytes.</summary>
        private byte[] BuildLevArk(UWGameSession session, UWArk ark, List<UWLevel?> levels)
        {
            UWSessionWorld world = session.World;
            UWLevArkFile file = UWLevArkFile.Uw2;

            int automapFlags = TemplateFlags(ark, file.AutomapBlock(0), file.LevelCount);
            int noteFlags = TemplateFlags(ark, file.MapNoteBlock(0), file.MapNoteLevelCount);

            for (int levelIndex = 0; levelIndex < file.LevelCount; levelIndex++)
            {
                UWLevel? level = levels[levelIndex];

                if (level == null)
                    continue;

                byte[] block = session.LevelWriter.BuildBlock(level, ark.ReadBlock(file.MapBlock(levelIndex)), out Dictionary<UWObject, int> indices,
                    out _);

                WriteOverlaysAndTimers(block, level, indices, file);
                ark.WriteBlock(file.MapBlock(levelIndex), block);

                if (level.AutomapTiles != null)
                    ark.WriteBlock(file.AutomapBlock(levelIndex), (byte[])level.AutomapTiles.Clone(), automapFlags);
            }

            for (int page = 0; page < file.MapNoteLevelCount; page++)
            {
                List<UWLevel.MapNote>? notes = world.GetMapNotes(page);
                int block = file.MapNoteBlock(page);

                if ((notes != null && notes.Count > 0) || ark.StoredLength(block) > 0)
                    ark.WriteBlock(block, UWSaveCodec.BuildMapNoteBlock(notes) ?? new byte[0], noteFlags);
            }

            return ark.ToBytes();
        }

        /// <summary>The flags a block of a kind is written with when it is new: those of the first present
        /// block of the kind (the shipped file has automaps and notes of three levels), else compressed with
        /// room (UWArk's flags 1 and 4).</summary>
        private static int TemplateFlags(UWArk ark, int firstBlock, int count)
        {
            for (int block = firstBlock; block < firstBlock + count && block < ark.BlockCount; block++)
            {
                if (ark.IsPresent(block))
                    return ark.FlagsOf(block) & (UWArk.CompressFlag | UWArk.RoomFlag);
            }

            return UWArk.CompressFlag | UWArk.RoomFlag;
        }

        /// <summary>The overlays and the timers into the second game's level block (after the shared part):
        /// the overlays as UWAnimationOverlay serialises them with the writer's object numbers, the timers
        /// up to the count and zero after it (Anim_Save, Underworld Exhumed uw2 map/MAP.C:169).</summary>
        private static void WriteOverlaysAndTimers(byte[] block, UWLevel level, Dictionary<UWObject, int> indices, UWLevArkFile file)
        {
            if (level.Animations != null && level.Animations.IsLoaded)
            {
                byte[] overlays = level.Animations.Serialize(obj => indices.TryGetValue(obj, out int index) ? index : -1);

                System.Array.Copy(overlays, 0, block, file.OverlayOffset, System.Math.Min(overlays.Length, UWAnimationOverlay.BlockLength));
            }

            for (int at = 0; at < file.TimerCount; at++)
                UWBinary.Write16(block, file.TimerOffset + (2 * at), at < level.Timers.Count ? level.Timers[at] : 0);
        }
    }
}
