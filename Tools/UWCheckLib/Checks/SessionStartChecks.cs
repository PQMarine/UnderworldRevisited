using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GAME'S START AND SAVE ON THE SESSION (cleanup plan 2, phase G step G-f4a, 2026-12-20): the level build
    /// (UWLevelBuild), the start (UWSessionStart) and the save (UWSessionSave) run without a scene, both games. A new
    /// character starts on its record's level and spot with the record's heading, the first game's vitals and inventory
    /// made, the second game's inventory made from the record; saved into a scratch slot and loaded back, it starts on the
    /// same spot. Armageddon is the record's bit in both games: set, saved, loaded, and the next build is empty. Every save
    /// given with --saves / --uw2-saves starts on its record's spot with its carried things and saves back to the same spot.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSessionStart(CheckContext pOContext)
        {
            Check.Group("Session start (G-f4a: the level build, the game's start and the save on the session, both games)");

            UWGameSession lOBefore = UWGameSession.Current;
            string lsScratch = Path.Combine(Path.GetTempPath(), "UWSelfCheck-SessionStart");

            try
            {
                if (Directory.Exists(lsScratch))
                    Directory.Delete(lsScratch, true);

                Directory.CreateDirectory(lsScratch);

                if (pOContext.Data != null && pOContext.Data.Levels != null)
                {
                    fCheckStartNewUw1(pOContext.DataPath, lsScratch);
                    fCheckStartSaves(pOContext.DataPath, pOContext.SavesPath, UWGameProfiles.Uw1, Path.Combine(lsScratch, "uw1-saves"));
                }
                else
                    Check.Pass("session start: the first game", "no data here: skipped");

                if (pOContext.Uw2DataPath != null)
                {
                    fCheckStartNewUw2(pOContext.Uw2DataPath, lsScratch);
                    fCheckStartSaves(pOContext.Uw2DataPath, pOContext.Uw2SavesPath, UWGameProfiles.Uw2, Path.Combine(lsScratch, "uw2-saves"));
                }
                else
                    Check.Pass("session start: the second game", "no second game here: skipped");
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);

                try
                {
                    if (Directory.Exists(lsScratch))
                        Directory.Delete(lsScratch, true);
                }
                catch
                {
                }
            }
        }

        /// <summary>The first game's new character: started, its Armageddon set, saved, loaded, started again.</summary>
        private static void fCheckStartNewUw1(string psData, string psScratch)
        {
            DataImport lOData = new DataImport(psData, null, null, UWGameProfiles.Uw1);
            UWGameSession lOSession = lOData.Session;
            UWPlayerData lONew = UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter { Name = "Start" }));

            UWGameSession.MakeCurrent(lOSession);
            lOSession.ReplacePlayer(lONew);

            bool lbPlaced = UWSessionStart.StartFirstGame(lOSession, lOData, true, 0, null);
            UWPlayerMotion lOMotion = lOSession.PlayerState.Motion;

            Check.Bool("session start: uw1 a new character is placed from its record", lbPlaced, true);
            Check.Str("session start: uw1 a new character's level, built, world",
                lOSession.World.LevelIndex + " " + lOSession.World.IsLevelBuilt + " " + lOSession.World.HasWorld, "0 True True");
            Check.Str("session start: uw1 a new character's spot and heading",
                fSpot(lOMotion), fSpot(lONew.PositionX, lONew.PositionY, lONew.Heading));
            Check.Bool("session start: uw1 the vitals and the inventory are the session player's",
                lOSession.PlayerState.Vitals != null && lOSession.PlayerState.Inventory != null, true);
            Check.Bool("session start: uw1 the inventory's hand is the record's",
                lOSession.PlayerState.Inventory != null && lOSession.PlayerState.Inventory.IsLeftHanded == lONew.IsLeftHanded, true);
            Check.Bool("session start: uw1 Armageddon not struck", UWPlayerRecord.IsArmageddon(lOSession.PlayerState.Record.File), false);

            // Armageddon is the record's (the loader's flag until G-f4a, which no save carried).
            UWPlayerRecord.SetArmageddon(lOSession.PlayerState.Record.File);

            string lsSlot = Path.Combine(psScratch, "UW1-NEW");
            string lsError = UWSessionSave.Write(lOSession, lsSlot, "start", true, false);

            Check.Bool("session start: uw1 the session saves" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

            if (lsError != null)
                return;

            DataImport lOLoaded = new DataImport(psData, lsSlot, null, UWGameProfiles.Uw1);
            UWGameSession lOAgain = lOLoaded.Session;

            UWGameSession.MakeCurrent(lOAgain);

            Check.Str("session start: uw1 the save keeps the sound switches (sound on, music off)",
                lOAgain.Player != null ? lOAgain.Player.SoundEnabled + " " + lOAgain.Player.MusicEnabled : "-", "True False");
            Check.Bool("session start: uw1 the save keeps Armageddon", UWPlayerRecord.IsArmageddon(lOAgain.PlayerState.Record.File), true);

            bool lbFromSave = UWSessionStart.StartFirstGame(lOAgain, lOLoaded, false, 0, null);

            Check.Bool("session start: uw1 the saved game starts from its record", lbFromSave, true);
            Check.Str("session start: uw1 the saved game's level, spot and heading",
                lOAgain.World.LevelIndex + " " + fSpot(lOAgain.PlayerState.Motion), "0 " + fSpot(lOMotion));
            Check.Int("session start: uw1 after Armageddon the level built is empty (tiles with things)",
                fTilesWithThings(lOAgain.World.CurrentLevel), 0);
        }

        /// <summary>The second game's new character: started with its inventory, its Armageddon set, saved, loaded, started.</summary>
        private static void fCheckStartNewUw2(string psData, string psScratch)
        {
            DataImport lOData = new DataImport(psData, null, null, UWGameProfiles.Uw2);
            UWGameSession lOSession = lOData.Session;

            UWGameSession.MakeCurrent(lOSession);
            UWSaveCodec.StartNewCharacterUw2(lOSession, new UWPlayerData.NewCharacter { Name = "Start" });

            bool lbStarted = UWSessionStart.StartSecondGame(lOSession, lOData, null, out bool lbFromRecord);
            UWPlayerMotion lOMotion = lOSession.PlayerState.Motion;

            Check.Bool("session start: uw2 a new character starts", lbStarted, true);
            Check.Str("session start: uw2 a new character's level, built",
                lOSession.World.LevelIndex + " " + lOSession.World.IsLevelBuilt, (UWGameProfileUw2.NewGameLevel - 1) + " True");
            Check.Str("session start: uw2 a new character's tile",
                lOMotion != null ? ((lOMotion.Params.X >> 8) & 0x3F) + "/" + ((lOMotion.Params.Y >> 8) & 0x3F) : "-",
                UWGameProfileUw2.NewGameTileX + "/" + UWGameProfileUw2.NewGameTileY);
            Check.Bool("session start: uw2 the inventory is made from the record (the session controller's until G-f4a)",
                lOSession.PlayerState.Inventory != null && lOSession.PlayerState.WorkspaceFile == lOSession.PlayerState.Record.FileUw2
                && lOSession.PlayerState.Workspace != null, true);

            UWPlayerRecord.SetArmageddon(lOSession.PlayerState.Record.File);

            string lsSlot = Path.Combine(psScratch, "UW2-NEW");
            string lsError = UWSessionSave.Write(lOSession, lsSlot, "start", false, true);

            Check.Bool("session start: uw2 the session saves" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

            if (lsError != null)
                return;

            DataImport lOLoaded = new DataImport(psData, lsSlot, null, UWGameProfiles.Uw2);
            UWGameSession lOAgain = lOLoaded.Session;

            UWGameSession.MakeCurrent(lOAgain);
            Check.Bool("session start: uw2 the save keeps Armageddon", UWPlayerRecord.IsArmageddon(lOAgain.PlayerState.Record.File), true);

            bool lbAgain = UWSessionStart.StartSecondGame(lOAgain, lOLoaded, null, out bool lbAgainFromSave);

            Check.Str("session start: uw2 the saved game starts from its record", lbAgain + " " + lbAgainFromSave, "True True");
            Check.Str("session start: uw2 the saved game's level, spot and heading",
                lOAgain.World.LevelIndex + " " + fSpot(lOAgain.PlayerState.Motion), lOSession.World.LevelIndex + " " + fSpot(lOMotion));
            Check.Int("session start: uw2 after Armageddon the level built is empty (tiles with things)",
                fTilesWithThings(lOAgain.World.CurrentLevel), 0);
        }

        /// <summary>Every save given: started on its record's level and spot with its carried things, saved into a scratch
        /// slot, and that slot's record on the same level and spot.</summary>
        private static void fCheckStartSaves(string psData, string psSaves, IUWGameProfile pOProfile, string psScratch)
        {
            bool lbUw2 = pOProfile.Game == UWGame.Uw2;
            string lsGame = lbUw2 ? "uw2" : "uw1";

            if (string.IsNullOrEmpty(psSaves) || !Directory.Exists(psSaves))
            {
                Check.Pass("session start: " + lsGame + " saves", "none given (--saves / --uw2-saves start every SAVE* in it)");

                return;
            }

            List<string> lsFolders = new List<string>(Directory.GetDirectories(psSaves, "SAVE?"));

            lsFolders.Sort(StringComparer.Ordinal);
            Directory.CreateDirectory(psScratch);

            foreach (string lsSave in lsFolders)
            {
                if (!File.Exists(Path.Combine(lsSave, "LEV.ARK")) || !File.Exists(Path.Combine(lsSave, "PLAYER.DAT")))
                    continue;

                string lsName = lsGame + " " + Path.GetFileName(lsSave);

                // A copy: the start and the save write the session's world, never the given folder.
                string lsCopy = Path.Combine(psScratch, Path.GetFileName(lsSave));

                fCopyFolder(lsSave, lsCopy);

                DataImport lOData = new DataImport(psData, lsCopy, null, pOProfile);
                UWGameSession lOSession = lOData.Session;

                UWGameSession.MakeCurrent(lOSession);

                fRecordSpot(lOSession, lbUw2, out int liLevel, out string lsSpot, out int liCarried);

                bool lbStarted = lbUw2
                    ? UWSessionStart.StartSecondGame(lOSession, lOData, null, out bool _)
                    : UWSessionStart.StartFirstGame(lOSession, lOData, false, 0, null);

                Check.Str("session start: " + lsName + " starts on its record's level and spot",
                    lbStarted + " " + lOSession.World.LevelIndex + " " + fSpot(lOSession.PlayerState.Motion), "True " + liLevel + " " + lsSpot);
                Check.Int("session start: " + lsName + " carries its record's things", fCarriedCount(lOSession.PlayerState.Inventory), liCarried);

                string lsSlot = lsCopy + "-saved";
                string lsError = UWSessionSave.Write(lOSession, lsSlot, "start", true, true);

                Check.Bool("session start: " + lsName + " saves" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

                if (lsError != null)
                    continue;

                DataImport lOSaved = new DataImport(psData, lsSlot, null, pOProfile);

                UWGameSession.MakeCurrent(lOSaved.Session);
                fRecordSpot(lOSaved.Session, lbUw2, out int liSavedLevel, out string lsSavedSpot, out int liSavedCarried);
                Check.Str("session start: " + lsName + " saved back on the same level and spot, with as many things",
                    liSavedLevel + " " + lsSavedSpot + " " + liSavedCarried, liLevel + " " + lsSpot + " " + liCarried);
            }
        }

        /// <summary>The record's level (zero-based), spot and heading, and how many things it carries at the top.</summary>
        private static void fRecordSpot(UWGameSession pOSession, bool pbUw2, out int piLevel, out string psSpot, out int piCarried)
        {
            if (pbUw2)
            {
                UWPlayerFile lOFile = pOSession.PlayerState.Record.FileUw2;
                UWInventoryWorkspace lOWorkspace = UWInventoryWorkspace.Read(lOFile);

                piLevel = UWPlayerRecordUw2.Level(lOFile) - 1;
                psSpot = fSpot(UWPlayerRecordUw2.PositionX(lOFile), UWPlayerRecordUw2.PositionY(lOFile), UWPlayerRecordUw2.Heading(lOFile));
                piCarried = fCount(lOWorkspace.Equipment) + fCount(lOWorkspace.Backpack);

                return;
            }

            UWPlayerData lOPlayer = pOSession.Player;

            piLevel = lOPlayer.DungeonLevel - 1;
            psSpot = fSpot(lOPlayer.PositionX, lOPlayer.PositionY, lOPlayer.Heading);
            piCarried = fCount(lOPlayer.Equipment) + fCount(lOPlayer.Backpack);
        }

        /// <summary>Tile and fine position on both axes and the heading, as a save writes them (the first game's 14 bits).</summary>
        private static string fSpot(int piX, int piY, int piHeading)
        {
            return string.Format("{0:X4}/{1:X4} {2:X4}", piX & 0x3FFF, piY & 0x3FFF, piHeading & 0xFFFF);
        }

        private static string fSpot(UWPlayerMotion pOMotion)
        {
            return pOMotion != null ? fSpot(pOMotion.Params.X, pOMotion.Params.Y, pOMotion.CameraYaw) : "no motion";
        }

        private static int fCarriedCount(UWInventoryModel pOInventory)
        {
            return pOInventory != null ? fCount(pOInventory.EquipSlots) + fCount(pOInventory.Backpack) + (pOInventory.CursorItem != null ? 1 : 0) : -1;
        }

        private static int fCount(UWObject[] pOObjects)
        {
            int liCount = 0;

            foreach (UWObject lOObject in pOObjects)
            {
                if (lOObject != null)
                    liCount++;
            }

            return liCount;
        }

        private static int fTilesWithThings(UWLevel pOLevel)
        {
            if (pOLevel == null || pOLevel.TileData == null)
                return -1;

            int liCount = 0;

            foreach (UWTile lOTile in pOLevel.TileData)
            {
                if (lOTile != null && lOTile.ObjectsInTile != null && lOTile.ObjectsInTile.Count > 0)
                    liCount++;
            }

            return liCount;
        }

        private static void fCopyFolder(string psFrom, string psTo)
        {
            Directory.CreateDirectory(psTo);

            foreach (string lsFile in Directory.GetFiles(psFrom))
                File.Copy(lsFile, Path.Combine(psTo, Path.GetFileName(lsFile)), true);
        }
    }
}
