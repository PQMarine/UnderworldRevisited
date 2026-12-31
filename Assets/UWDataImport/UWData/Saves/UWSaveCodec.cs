#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A GAME ON DISK: Load reads a save game folder - or, without one,
    /// the untouched world of the data folder - into a new UWGameSession; SaveWorld writes the
    /// session's levels, automaps, animation lists and map notes back into LEV.ARK; Save writes a
    /// whole slot (PLAYER.DAT, LEV.ARK, BGLOBALS.DAT, DESC).
    ///
    /// Built from the codecs UWPlayerFile for PLAYER.DAT, UWLevArkCodec /
    /// UWLevArkLayout / UWLevelWriter for LEV.ARK and UWConversationGlobals for BGLOBALS.DAT.
    /// Every load and save goes through here: UWSessionSave and the games' IUWSaveVariant, DataImport.LoadGame.
    /// </summary>
    public sealed class UWSaveCodec
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.SaveCodec).</summary>
        public UWSaveCodec(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- Loading

        /// <summary>
        /// Everything that belongs to one game: world (LEV.ARK with automaps and map notes),
        /// character (PLAYER.DAT) and conversation memory (BGLOBALS.DAT), in a new session. Null or
        /// an invalid folder (one without LEV.ARK) means the data folder, i.e. a fresh world.
        /// previous: the session the new one replaces, whose combat log writes its last lines; null for none. program: the
        /// program run the new one is played in; null takes the previous one's (UWGameSession.Program).
        /// </summary>
        public static UWGameSession Load(UWGameData data, string? savegamePath, UWGameSession? previous = null,
            UWProgramRun? program = null)
        {
            UWGameSession session = ReadSession(data, savegamePath, program ?? previous?.Program);

            // A RESTORED OR NEW GAME STARTS WITH THE WEAPON PUT AWAY: the record's drawn bit is saved as it
            // stood (the original saves player->drawn too), and reset_game's punt_fightmode clears it before play.
            session.PlayerState.PutWeaponAwayOnLoad();

            // The combat log's session begins: the save's history, the markers, the working file.
            session.CombatLog.StartSession(previous, session.World.IsSavegame ? session.World.SavegamePath : null,
                session.SaveCodec.SavedClock());

            return session;
        }

        /// <summary>The record's game clock, for the combat log's markers.</summary>
        private long SavedClock()
        {
            return _session.PlayerState?.Record.File?.GameClock ?? 0;
        }

        private static UWGameSession ReadSession(UWGameData data, string? savegamePath, UWProgramRun? program)
        {
            UWGameSession session = new UWGameSession(data, program);
            UWSessionWorld world = session.World;

            world.SavegamePath = null;

            if (!string.IsNullOrEmpty(savegamePath) && Directory.Exists(savegamePath)
                && File.Exists(Path.Combine(savegamePath, "LEV.ARK")))
                world.SavegamePath = savegamePath;

            string folder = world.IsSavegame ? world.SavegamePath ?? data.DataPath : data.DataPath;

            session.ConversationMemory = new UWConversationGlobals(data.DataPath, world.IsSavegame ? world.SavegamePath : null);

            // The levels and the character, each game's way (IUWSaveVariant.Load).
            data.Profile.Save.Load(session, data, folder);

            return session;
        }

        /// <summary>
        /// LEV.ARK INTO THE SESSION, both games' through UWArk, its blocks decoded as they are asked for. The kinds of blocks by the
        /// game's numbers (UWLevArkFile; the reasons for 27 and for ninety-nine note blocks stand there).
        /// THE FIRST GAME: nine levels, each from its map block and its texture block, with its animation list and its
        /// automap from blocks of their own. dataLevels: the game's own DATA\LEV.ARK for a save, whose dying
        /// creation-trap templates are repaired from it first, in the file's bytes (UWTemplateRepair).
        /// THE SECOND GAME: each of the 80 levels with a map block becomes a UWLevel (with its texture block, its
        /// overlays and timers inside the map block); the shipped file has 42 (Underworld Exhumed docs/FORMATS.md
        /// "LEV.ARK"). Its automaps of levels 74 and 79, which have no map block, stay in the archive only.
        /// A level without a map block stays null. Automaps and notes by the same numbers in both games; the notes are
        /// the first game's records, kept for every page.
        /// RawLevelData keeps the file as read.
        /// </summary>
        internal void LoadLevels(string levelFullPath, UWTextures textures, UWLevArkFile file, bool isUw2, string? dataLevels)
        {
            UWSessionWorld world = _session.World;
            byte[] raw = File.ReadAllBytes(levelFullPath);

            if (dataLevels != null && File.Exists(dataLevels))
            {
                List<string> repaired = UWTemplateRepair.Repair(raw, File.ReadAllBytes(dataLevels), file);

                if (repaired.Count > 0)
                    UWLog.Info("[Savegame] dying creation-trap templates restored from the game's data (a save made before 2026-10-11): "
                        + string.Join(", ", repaired));
            }

            UWArk ark = UWArk.Read(raw, isUw2 ? UWArk.LayoutEnum.Uw2 : UWArk.LayoutEnum.Uw1);
            List<UWLevel?> levels = new List<UWLevel?>();

            world.RawLevelData = raw;
            world.Ark = ark;

            for (int levelIndex = 0; levelIndex < file.LevelCount; levelIndex++)
            {
                byte[] block = ArkBlock(ark, file.MapBlock(levelIndex));

                if (block.Length < file.BlockSize)
                {
                    levels.Add(null);

                    continue;
                }

                byte[] textureBlock = ArkBlock(ark, file.TextureMapBlock(levelIndex));
                byte[] automap = ArkBlock(ark, file.AutomapBlock(levelIndex));
                UWLevel level;

                if (isUw2)
                {
                    level = new UWLevel(levelIndex + 1, block, textureBlock, textures, file);
                }
                else
                {
                    level = new UWLevel(levelIndex + 1, block, textureBlock, textures);

                    // The animation list (UWAnimationOverlay), a block of its own.
                    level.LoadAnimations(ArkBlock(ark, file.AnimationBlock(levelIndex)));

                    // The first game takes the 0x1000 bytes an automap block starts with.
                    if (automap.Length > 0x1000)
                        System.Array.Resize(ref automap, 0x1000);
                }

                level.LoadAutomap(automap);
                levels.Add(level);
            }

            world.Levels = levels;

            for (int level = 0; level < file.MapNoteLevelCount; level++)
                world.SetMapNotes(level, UWLevel.ParseMapNoteBlock(ArkBlock(ark, file.MapNoteBlock(level))));
        }

        public const string PlayerFileName = "PLAYER.DAT";

        /// <summary>The second game's schedules, copied with a save (its rules come in phase 4).</summary>
        public const string ScheduleFileName = "SCD.ARK";

        /// <summary>A block of the archive, empty when it is beyond its blocks or absent.</summary>
        private static byte[] ArkBlock(UWArk ark, int block)
        {
            return block >= 0 && block < ark.BlockCount ? ark.ReadBlock(block) : new byte[0];
        }

        // ------------------------------------------------- LEV.ARK

        /// <summary>
        /// Writes map notes, automaps AND the levels themselves (tiles and objects, see
        /// UWLevelWriter) back into LEV.ARK.
        ///
        /// THROUGH THE ARCHIVE (UWArk): every block the model knows is written into it, the others stay as read, and the file
        /// is written whole. A block of the same length stays where it lay; a NEW block and one whose LENGTH
        /// CHANGED (a page of notes with a line more or less) go to the file's end, as the original's put_arc
        /// puts them (Underworld Exhumed uw1 sys/ARC.C:89). A save without changes gives the
        /// file back byte for byte.
        ///
        /// No backup here: a slot's .bak copies are UWSaveCodec.Save's. A page of notes without lines gets the start zero - that is how the file marks a block that does not exist (UWArk.RemoveBlock).
        /// </summary>
        /// <param name="targetFolder">Selects the save game that is written to - empty means the
        /// loaded one. Saving from the options panel (see UWSavegameWriter) selects the folder
        /// and writes location and map into it.</param>
        /// <param name="playerSlot">The player object for object 1 of level playerLevel
        /// (see UWPlayerRecordUw1.LevelPlayerSlot). Without it, object 1 stays as it was - for
        /// a new character that would be the junk data from DATA\LEV.ARK.</param>
        public bool SaveWorld(string? targetFolder = null, byte[]? playerSlot = null, int playerLevel = -1)
        {
            UWSessionWorld world = _session.World;

            if (world.Ark == null || world.Ark.Layout != UWArk.LayoutEnum.Uw1)
                return false;

            // Without a save game only into an explicitly named folder - that is the case of
            // a newly created character whose world still comes from the data folder.
            if (!world.IsSavegame && string.IsNullOrEmpty(targetFolder))
                return false;

            string? folder = string.IsNullOrEmpty(targetFolder) ? world.SavegamePath : targetFolder;
            string path = Path.Combine(folder, "LEV.ARK");

            if (!File.Exists(path))
                return false;

            UWArk ark = world.Ark;
            List<UWLevel?>? levels = world.Levels;
            UWLevArkFile file = _session.Game.LevArk;
            Dictionary<UWObject, int>[] indices = new Dictionary<UWObject, int>[file.LevelCount];

            _session.Diagnostics.WriterWarnings.Clear();

            // IN THE ORDER OF THE BLOCKS' NUMBERS: the maps, the animation lists, the automaps, the notes. The order
            // decides only where blocks go that are new or changed their length - those lie at the file's end in the
            // order they were written (UWArk.WriteBlock, put_arc's rule).
            for (int block = 0; block < ark.BlockCount; block++)
            {
                // THE LEVELS THEMSELVES - tiles and objects, i.e. the state of the world (see UWLevelWriter). The basis is the block
                // as it last stood in the file; only what the model knows is overwritten.
                int mapLevel = file.MapLevelOf(block);

                if (levels != null && mapLevel >= 0 && mapLevel < levels.Count
                    && ark.StoredLength(block) >= file.BlockSize)
                {
                    byte[] original = ark.ReadBlock(block);

                    if (original.Length != file.BlockSize)
                        Array.Resize(ref original, file.BlockSize);

                    byte[] map = _session.LevelWriter.BuildBlock(levels[mapLevel], original, out Dictionary<UWObject, int> levelIndices, out _);

                    indices[mapLevel] = levelIndices;

                    // Object 1 of the level, the player character (UWPlayerRecordUw1.LevelPlayerSlot).
                    if (mapLevel == playerLevel && playerSlot != null && playerSlot.Length == UWLevArkLayout.MobileRecordSize)
                        Array.Copy(playerSlot, 0, map, UWLevArkLayout.PlayerSlotOffset, playerSlot.Length);

                    ark.WriteBlock(block, map);

                    continue;
                }

                // THE ANIMATION LIST follows its level: the entries with the numbers the writer just
                // gave the objects (copied unchanged, an object planted here would stand still in the original).
                int animationLevel = file.AnimationLevelOf(block);

                UWAnimationOverlay? animations = animationLevel >= 0 && levels != null && animationLevel < levels.Count
                    ? levels[animationLevel]?.Animations : null;

                if (animations != null && animations.IsLoaded)
                {
                    Dictionary<UWObject, int> map = indices[animationLevel];

                    ark.WriteBlock(block, animations.Serialize(
                        obj => map != null && map.TryGetValue(obj, out int index) ? index : -1));

                    continue;
                }

                // THE NOTES OF A PAGE. A page without lines has no block (BuildMapNoteBlock); one whose length
                // changed goes to the file's end.
                int noteLevel = file.MapNoteLevelOf(block);

                if (noteLevel >= 0)
                {
                    byte[]? notes = BuildMapNoteBlock(world.GetMapNotes(noteLevel));

                    if (notes != null)
                        ark.WriteBlock(block, notes);
                    else if (ark.IsPresent(block))
                        ark.RemoveBlock(block);

                    continue;
                }

                // The automap comes from the level itself - that is where walking records which
                // tiles were entered.
                int automapLevel = file.AutomapLevelOf(block);

                byte[]? automap = automapLevel >= 0 && levels != null && automapLevel < levels.Count
                    ? levels[automapLevel]?.AutomapTiles : null;

                if (automap != null)
                    ark.WriteBlock(block, (byte[])automap.Clone());

                // Every other block stays as the archive read it.
            }

            byte[] arkBytes = ark.ToBytes();

            File.WriteAllBytes(path, arkBytes);

            // Our own state follows the file.
            world.RawLevelData = arkBytes;

            return true;
        }

        /// <summary>
        /// A note block: 54 bytes per line, 50 of them text. Without lines the block does not exist.
        ///
        /// DEVIATION FROM THE ORIGINAL, deliberate: there the LAST line of a level cannot be
        /// deleted at all - it is back as soon as the map is reopened, without any
        /// save (seen on levels 46 and 99 and on the note pages beyond level 9; the real levels 1 to 9 delete it).
        /// Here it disappears together with its block.
        /// </summary>
        public static byte[]? BuildMapNoteBlock(List<UWLevel.MapNote>? notes)
        {
            if (notes == null || notes.Count == 0)
                return null;

            const int RecordSize = 54;
            const int TextSize = 50;

            byte[] block = new byte[notes.Count * RecordSize];

            for (int note = 0; note < notes.Count; note++)
            {
                int at = note * RecordSize;

                string text = notes[note].Text ?? string.Empty;

                // A note read from the file with its text unchanged goes back byte for byte, the
                // original's leftovers after the text's zero included (UWLevel.MapNote.TextField):
                // without them a save the original wrote would come back 16 bytes off.
                if (FieldHolds(notes[note].TextField, text, TextSize))
                    Array.Copy(notes[note].TextField, 0, block, at, TextSize);
                else
                    for (int charIndex = 0; charIndex < text.Length && charIndex < TextSize - 1; charIndex++)
                        block[at + charIndex] = (byte)text[charIndex];

                block[at + 0x32] = (byte)(notes[note].X & 0xFF);
                block[at + 0x33] = (byte)((notes[note].X >> 8) & 0xFF);
                block[at + 0x34] = (byte)(notes[note].Y & 0xFF);
                block[at + 0x35] = (byte)((notes[note].Y >> 8) & 0xFF);
            }

            return block;
        }

        /// <summary>Whether the raw field still spells the text, up to its zero.</summary>
        private static bool FieldHolds(byte[] field, string text, int textSize)
        {
            if (field == null || field.Length != textSize || text.Length >= textSize)
                return false;

            for (int charIndex = 0; charIndex < text.Length; charIndex++)
                if (field[charIndex] != (byte)text[charIndex])
                    return false;

            return field[text.Length] == 0;
        }

        // ------------------------------------------------- A whole slot

        /// <summary>The files a save replaces in its slot, backed up once before (D97 (b)): both games' PLAYER.DAT, LEV.ARK and
        /// BGLOBALS.DAT, the second game's SCD.ARK (a first game's slot has none).</summary>
        private static readonly string[] s_replacedFiles = { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT", "SCD.ARK" };

        /// <summary>
        /// ONE SAVE FOR BOTH GAMES: a slot written from the session, the game's
        /// part through its codec variant (UWSaveCodecUw1, UWSaveCodecUw2). Returns null on success, otherwise an error
        /// message. THE FRAME: the session, the variant's refusal, the slot's folder; the slot prepared; the game's
        /// files (PLAYER.DAT, LEV.ARK and what else the game keeps); BGLOBALS.DAT from the conversation memory; DESC; the
        /// slot adopted as the loaded save; the combat log beside the new PLAYER.DAT. One rule for both games:
        /// - BACKUPS: every file a save replaces gets a .bak of the one there, once, before the first write into
        ///   the slot. An empty slot gets none.
        /// - BGLOBALS.DAT only from a loaded memory. Both games ship BABGLOBS.DAT, so the memory is loaded in every intact
        ///   install.
        /// - ADOPTING: the saved slot becomes the loaded save, after a save into another slot too.
        /// </summary>
        public string? Save(string slotPath, IUWSaveCodecVariant variant, string description)
        {
            if (_session.Data == null)
                return "No level loaded.";

            string? refusal = variant.Refusal(_session);

            if (refusal != null)
                return refusal;

            if (string.IsNullOrEmpty(slotPath))
                return "No savegame folder found.";

            try
            {
                Directory.CreateDirectory(slotPath);

                foreach (string file in s_replacedFiles)
                {
                    string path = Path.Combine(slotPath, file);

                    if (File.Exists(path) && !File.Exists(path + ".bak"))
                        File.Copy(path, path + ".bak");
                }

                variant.PrepareSlot(_session, slotPath);
            }
            catch (Exception exception)
            {
                return "Could not prepare the slot: " + exception.Message;
            }

            string? error = variant.WriteGameFiles(_session, slotPath);

            if (error != null)
                return error;

            if (_session.ConversationMemory != null && _session.ConversationMemory.IsLoaded)
            {
                try
                {
                    File.WriteAllBytes(Path.Combine(slotPath, "BGLOBALS.DAT"), _session.ConversationMemory.Serialize());
                }
                catch (Exception exception)
                {
                    return "Conversation memory not written: " + exception.Message;
                }
            }

            try
            {
                File.WriteAllBytes(Path.Combine(slotPath, "DESC"), UWSavegameStore.EncodeDescription(description));
            }
            catch (Exception exception)
            {
                return "Name not written: " + exception.Message;
            }

            _session.World.AdoptSavegame(slotPath);

            _session.CombatLog.WriteForSave(slotPath, SavedClock());

            return null;
        }
    }

    /// <summary>
    /// A GAME'S PART OF A SAVE: what UWSaveCodec.Save leaves to the game. Each
    /// save makes its own (the place and the moment it was asked with).
    /// </summary>
    public interface IUWSaveCodecVariant
    {
        /// <summary>Why this session cannot be saved, or null.</summary>
        string? Refusal(UWGameSession session);

        /// <summary>The slot's base before the game's files are written (the folder exists); throws on failure.</summary>
        void PrepareSlot(UWGameSession session, string slotPath);

        /// <summary>PLAYER.DAT, LEV.ARK and the game's other files. Returns null, or what failed.</summary>
        string? WriteGameFiles(UWGameSession session, string slotPath);
    }
}
