using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GAME'S START AND SAVE ON THE SESSION: the level build
    /// (UWLevelBuild), the start (UWSessionStart) and the save (UWSessionSave) run without a scene, both games. A new
    /// character starts on its record's level and spot with the record's heading, the first game's vitals and inventory
    /// made, the second game's inventory made from the record; saved into a scratch slot and loaded back, it starts on the
    /// same spot. Armageddon is the record's bit in both games: set, saved, loaded, and the next build is empty. Every save
    /// given with --saves / --uw2-saves starts on its record's spot with its carried things and saves back to the same spot.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionStart(CheckContext context)
        {
            Check.Group("Session start (G-f4a: the level build, the game's start and the save on the session, both games)");

            UWGameSession before = Session;
            string scratch = Path.Combine(Path.GetTempPath(), "UWSelfCheck-SessionStart");

            try
            {
                if (Directory.Exists(scratch))
                    Directory.Delete(scratch, true);

                Directory.CreateDirectory(scratch);

                if (context.Data != null && context.Data.Session.World.Levels != null)
                {
                    CheckStartNewUw1(context.DataPath, scratch);
                    CheckStartSaves(context.DataPath, context.SavesPath, UWGameProfiles.Uw1, Path.Combine(scratch, "uw1-saves"));
                }
                else
                    Check.Pass("session start: the first game", "no data here: skipped");

                if (context.Uw2DataPath != null)
                {
                    CheckStartNewUw2(context.Uw2DataPath, scratch);
                    CheckStartSaves(context.Uw2DataPath, context.Uw2SavesPath, UWGameProfiles.Uw2, Path.Combine(scratch, "uw2-saves"));
                }
                else
                    Check.Pass("session start: the second game", "no second game here: skipped");
            }
            finally
            {
                Session = before;

                try
                {
                    if (Directory.Exists(scratch))
                        Directory.Delete(scratch, true);
                }
                catch
                {
                }
            }
        }

        /// <summary>The first game's new character: started, its Armageddon set, saved, loaded, started again.</summary>
        private void CheckStartNewUw1(string data, string scratch)
        {
            DataImport dataImport = new DataImport(data, null, null, UWGameProfiles.Uw1);
            UWGameSession session = dataImport.Session;
            UWPlayerRecordUw1 newCharacter = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Start" });

            Session = session;
            session.PlayerState.Record.Replace(newCharacter, true);

            bool placed = session.Start.StartFirstGame(dataImport);
            UWPlayerMotion motion = session.PlayerState.Motion;

            Check.Bool("session start: uw1 a new character starts", placed, true);
            Check.Str("session start: uw1 a new character's level, built, world",
                session.World.LevelIndex + " " + session.World.IsLevelBuilt + " " + session.World.HasWorld, "0 True True");
            Check.Str("session start: uw1 a new character's spot and heading",
                FormatSpot(motion), FormatSpot(newCharacter.PositionX, newCharacter.PositionY, newCharacter.Heading));
            Check.Bool("session start: uw1 the vitals and the inventory are the session player's",
                session.PlayerState.Vitals != null && session.PlayerState.Inventory != null, true);
            Check.Bool("session start: uw1 the inventory's hand is the record's",
                session.PlayerState.Inventory != null && session.PlayerState.Inventory.IsLeftHanded == newCharacter.IsLeftHanded, true);
            Check.Bool("session start: uw1 Armageddon not struck", session.PlayerState.Record.File.IsArmageddon, false);

            CheckBuildNext(session, dataImport, "uw1", 0);

            // Armageddon is the record's bit.
            session.PlayerState.Record.File.SetArmageddon();

            string slot = Path.Combine(scratch, "UW1-NEW");
            string error = session.Save.Write(slot, "start", true, false);

            Check.Bool("session start: uw1 the session saves" + (error != null ? " (" + error + ")" : ""), error == null, true);

            if (error != null)
                return;

            DataImport loaded = new DataImport(data, slot, null, UWGameProfiles.Uw1);
            UWGameSession again = loaded.Session;

            Session = again;

            Check.Str("session start: uw1 the save keeps the sound switches (sound on, music off)",
                again.PlayerState.Record.File.SoundOn + " " + again.PlayerState.Record.File.MusicOn, "True False");
            Check.Bool("session start: uw1 the save keeps Armageddon", again.PlayerState.Record.File.IsArmageddon, true);

            bool fromSave = again.Start.StartFirstGame(loaded);

            Check.Bool("session start: uw1 the saved game starts", fromSave, true);
            Check.Str("session start: uw1 the saved game's level, spot and heading",
                again.World.LevelIndex + " " + FormatSpot(again.PlayerState.Motion), "0 " + FormatSpot(motion));
            Check.Int("session start: uw1 after Armageddon the level built is empty (tiles with things)",
                TilesWithThings(again.World.CurrentLevel), 0);

            CheckUnreadableSave(data, slot, UWGameProfiles.Uw1, "uw1", Session.Rules.Story.Start.TileX + "/" + Session.Rules.Story.Start.TileY);
        }

        /// <summary>A save whose PLAYER.DAT names no level, and the first game's without a PLAYER.DAT: the game starts all the
        /// same, on the new game's level and square, with an inventory. The second game's player is made from his record
        /// alone, so there is none without it.</summary>
        private void CheckUnreadableSave(string data, string slot, IUWGameProfile profile, string game, string newGameTile)
        {
            foreach (bool hasRecord in new[] { true, false })
            {
                if (!hasRecord && profile.Game == UWGame.Uw2)
                    continue;

                if (!hasRecord)
                    File.Delete(Path.Combine(slot, "PLAYER.DAT"));

                DataImport loaded = new DataImport(data, slot, null, profile);
                UWGameSession session = loaded.Session;

                Session = session;

                if (hasRecord)
                    session.PlayerState.Record.File.WritePosition(0x0480, 0x0580, 0, 0x4000, 99);

                bool started = profile.Save.Start(session, loaded);
                UWPlayerMotion motion = session.PlayerState.Motion;

                Check.Str("session start: " + game + (hasRecord ? " a save of a level there is not" : " a save without a PLAYER.DAT")
                    + " starts on the new game's level and square",
                    started + " " + session.World.LevelIndex + " " + (motion != null
                        ? ((motion.Params.X >> 8) & 0x3F) + "/" + ((motion.Params.Y >> 8) & 0x3F) : "-"), "True 0 " + newGameTile);
                Check.Bool("session start: " + game + (hasRecord ? " that save's inventory is there" : " an empty inventory is there"),
                    session.PlayerState.Inventory != null, true);
            }
        }

        /// <summary>The debug keys' look around (UWLevelBuild.BuildNext) from the level in play: the one before and back, the
        /// one after and back, over places without a level and around the end; the player stays where he is.</summary>
        private static void CheckBuildNext(UWGameSession session, DataImport data, string game, int from)
        {
            List<UWLevel> levels = session.World.Levels;
            string spot = FormatSpot(session.PlayerState.Motion);
            int before = from;
            int after = from;

            do
                before = (before + levels.Count - 1) % levels.Count;
            while (levels[before] == null);

            do
                after = (after + 1) % levels.Count;
            while (levels[after] == null);

            List<int> seen = new List<int>();

            foreach (int direction in new[] { -1, 1, 1, -1 })
            {
                session.LevelBuild.BuildNext(data, direction);
                seen.Add(session.World.LevelIndex);
            }

            Check.Str("session start: " + game + " the level before and after the one in play, and back", string.Join(" ", seen),
                before + " " + from + " " + after + " " + from);
            Check.Str("session start: " + game + " looking around leaves the player where he is",
                FormatSpot(session.PlayerState.Motion), spot);
        }

        /// <summary>The second game's new character: started with its inventory, its Armageddon set, saved, loaded, started.</summary>
        private void CheckStartNewUw2(string data, string scratch)
        {
            DataImport dataImport = new DataImport(data, null, null, UWGameProfiles.Uw2);
            UWGameSession session = dataImport.Session;

            Session = session;
            session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Start" });

            bool started = session.Start.StartSecondGame(dataImport);
            UWPlayerMotion motion = session.PlayerState.Motion;

            Check.Bool("session start: uw2 a new character starts", started, true);
            Check.Str("session start: uw2 a new character's level, built",
                session.World.LevelIndex + " " + session.World.IsLevelBuilt, (UWGameProfileUw2.NewGameLevel - 1) + " True");
            Check.Str("session start: uw2 a new character's tile",
                motion != null ? ((motion.Params.X >> 8) & 0x3F) + "/" + ((motion.Params.Y >> 8) & 0x3F) : "-",
                UWGameProfileUw2.NewGameTileX + "/" + UWGameProfileUw2.NewGameTileY);
            Check.Bool("session start: uw2 the inventory is made from the record (the session controller's until G-f4a)",
                session.PlayerState.Inventory != null && session.PlayerState.WorkspaceFile == session.PlayerState.Record.FileUw2
                && session.PlayerState.Workspace != null, true);

            List<UWLevel> levels = session.World.Levels;
            int own = session.World.LevelIndex;
            int beforeGap = own;

            while (levels[beforeGap] == null || levels[(beforeGap + 1) % levels.Count] != null)
                beforeGap = (beforeGap + 1) % levels.Count;

            session.LevelBuild.Build(dataImport, beforeGap);
            CheckBuildNext(session, dataImport, "uw2", beforeGap);
            session.LevelBuild.Build(dataImport, own);

            session.PlayerState.Record.File.SetArmageddon();

            string slot = Path.Combine(scratch, "UW2-NEW");
            string error = session.Save.Write(slot, "start", false, true);

            Check.Bool("session start: uw2 the session saves" + (error != null ? " (" + error + ")" : ""), error == null, true);

            if (error != null)
                return;

            DataImport loaded = new DataImport(data, slot, null, UWGameProfiles.Uw2);
            UWGameSession again = loaded.Session;

            Session = again;
            Check.Bool("session start: uw2 the save keeps Armageddon", again.PlayerState.Record.File.IsArmageddon, true);

            bool startedAgain = again.Start.StartSecondGame(loaded);

            Check.Bool("session start: uw2 the saved game starts", startedAgain, true);
            Check.Str("session start: uw2 the saved game's level, spot and heading",
                again.World.LevelIndex + " " + FormatSpot(again.PlayerState.Motion), session.World.LevelIndex + " " + FormatSpot(motion));
            Check.Int("session start: uw2 after Armageddon the level built is empty (tiles with things)",
                TilesWithThings(again.World.CurrentLevel), 0);

            CheckUnreadableSave(data, slot, UWGameProfiles.Uw2, "uw2", UWGameProfileUw2.NewGameTileX + "/" + UWGameProfileUw2.NewGameTileY);
        }

        /// <summary>Every save given: started on its record's level and spot with its carried things, saved into a scratch
        /// slot, and that slot's record on the same level and spot.</summary>
        private void CheckStartSaves(string data, string saves, IUWGameProfile profile, string scratch)
        {
            bool isUw2 = profile.Game == UWGame.Uw2;
            string game = isUw2 ? "uw2" : "uw1";

            if (string.IsNullOrEmpty(saves) || !Directory.Exists(saves))
            {
                Check.Pass("session start: " + game + " saves", "none given (--saves / --uw2-saves start every SAVE* in it)");

                return;
            }

            List<string> folders = new List<string>(Directory.GetDirectories(saves, "SAVE?"));

            folders.Sort(StringComparer.Ordinal);
            Directory.CreateDirectory(scratch);

            foreach (string save in folders)
            {
                if (!File.Exists(Path.Combine(save, "LEV.ARK")) || !File.Exists(Path.Combine(save, "PLAYER.DAT")))
                    continue;

                string name = game + " " + Path.GetFileName(save);

                // A copy: the start and the save write the session's world, never the given folder.
                string copy = Path.Combine(scratch, Path.GetFileName(save));

                CopyFolder(save, copy);

                DataImport dataImport = new DataImport(data, copy, null, profile);
                UWGameSession session = dataImport.Session;

                Session = session;

                RecordSpot(session, out int level, out string spot, out int carried);

                bool started = profile.Save.Start(session, dataImport);

                Check.Str("session start: " + name + " starts on its record's level and spot",
                    started + " " + session.World.LevelIndex + " " + FormatSpot(session.PlayerState.Motion), "True " + level + " " + spot);
                Check.Int("session start: " + name + " carries its record's things", CarriedCount(session.PlayerState.Inventory), carried);

                string slot = copy + "-saved";
                string error = session.Save.Write(slot, "start", true, true);

                Check.Bool("session start: " + name + " saves" + (error != null ? " (" + error + ")" : ""), error == null, true);

                if (error != null)
                    continue;

                DataImport saved = new DataImport(data, slot, null, profile);

                Session = saved.Session;
                RecordSpot(saved.Session, out int savedLevel, out string savedSpot, out int savedCarried);
                Check.Str("session start: " + name + " saved back on the same level and spot, with as many things",
                    savedLevel + " " + savedSpot + " " + savedCarried, level + " " + spot + " " + carried);
            }
        }

        /// <summary>The record's level (zero-based), spot and heading, and how many things it carries at the top.</summary>
        private static void RecordSpot(UWGameSession session, out int level, out string spot, out int carried)
        {
            UWPlayerFile file = session.PlayerState.Record.File;
            UWInventoryWorkspace workspace = UWInventoryWorkspace.Read(file);

            level = file.Level - 1;
            spot = FormatSpot(file.PositionX, file.PositionY, file.Heading);
            carried = Count(workspace.Equipment) + Count(workspace.Backpack);
        }

        /// <summary>Tile and fine position on both axes and the heading, as a save writes them (the first game's 14 bits).</summary>
        private static string FormatSpot(int x, int y, int heading)
        {
            return string.Format("{0:X4}/{1:X4} {2:X4}", x & 0x3FFF, y & 0x3FFF, heading & 0xFFFF);
        }

        private static string FormatSpot(UWPlayerMotion motion)
        {
            return motion != null ? FormatSpot(motion.Params.X, motion.Params.Y, motion.CameraYaw) : "no motion";
        }

        private static int CarriedCount(UWInventoryModel inventory)
        {
            return inventory != null ? Count(inventory.EquipSlots) + Count(inventory.Backpack) + (inventory.CursorItem != null ? 1 : 0) : -1;
        }

        private static int Count(UWObject[] objects)
        {
            int count = 0;

            foreach (UWObject obj in objects)
            {
                if (obj != null)
                    count++;
            }

            return count;
        }

        private static int TilesWithThings(UWLevel level)
        {
            if (level == null || level.TileData == null)
                return -1;

            int count = 0;

            foreach (UWTile tile in level.TileData)
            {
                if (tile != null && tile.ObjectsInTile != null && tile.ObjectsInTile.Count > 0)
                    count++;
            }

            return count;
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);

            foreach (string file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        }
    }
}
