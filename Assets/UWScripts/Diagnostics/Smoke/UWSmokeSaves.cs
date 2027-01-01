using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// SAVES: written, loaded and compared, the quick slot, a save made twice, one refused, and what may not be saved partway.
    /// </summary>
    internal sealed class UWSmokeSaves : UWSmokeStep
    {
        public UWSmokeSaves(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>THE FIRST GAME REFUSES A SAVE WITHOUT ITS CHARACTER (UWGameStart.LoadSave): a scratch folder with the levels
        /// alone, and one whose PLAYER.DAT is cut off. The running game stays as it is.</summary>
        internal void RefusedSaves()
        {
            if (IsUw2)
                return;

            string folder = Path.Combine(Root, "BROKEN");
            string from = Scene.GameStart.SavePath;

            Directory.CreateDirectory(folder);
            File.Copy(Path.Combine(Run.Source, "LEV.ARK"), Path.Combine(folder, "LEV.ARK"), true);

            bool withoutLoaded = Scene.GameStart.LoadSave(folder);

            File.WriteAllBytes(Path.Combine(folder, "PLAYER.DAT"), new byte[10]);

            bool cutLoaded = !withoutLoaded && Scene.GameStart.LoadSave(folder);

            if (!withoutLoaded && !cutLoaded && Scene.GameStart.SavePath == from)
                Ok("refused saves", "one without a PLAYER.DAT and one with ten bytes of it, the game runs on");
            else
                Fail("refused saves", withoutLoaded ? "a save without a PLAYER.DAT was loaded" : cutLoaded ? "a cut off PLAYER.DAT was loaded"
                    : "the start request changed");
        }

        /// <summary>
        /// WHAT ONLY THE SAVE'S CAPTURE WRITES (a check: nothing but a creature's fine place beside a wall): the current
        /// level's objects as LEV.ARK writes them (the eight bytes, a creature's record bytes) and the tiles' lists, before
        /// and after the world's capture that the save runs first (the core's UWWorldCapture.CaptureLevel). The save that
        /// follows captures again and finds it done.
        /// </summary>
        private void CaptureMeasure()
        {
            UWLevel level = Scene.Level;

            if (level == null || level.Masterlist == null || level.TileData == null)
            {
                Skip("capture measure", "no level");
                return;
            }

            Dictionary<UWObject, int> index = new Dictionary<UWObject, int>();

            for (int at = 0; at < level.Masterlist.Count; at++)
            {
                if (level.Masterlist[at] != null && !index.ContainsKey(level.Masterlist[at]))
                    index[level.Masterlist[at]] = at;
            }

            string[] before = ObjectImages(level, index, out string[] listsBefore);

            Scene.Session.WorldCapture.CaptureLevel(Scene.Session.World.Queries);

            string[] after = ObjectImages(level, index, out string[] listsAfter);
            Dictionary<string, int> kindCounts = new Dictionary<string, int>();
            int changed = 0;

            for (int at = 0; at < before.Length; at++)
            {
                if (before[at] == after[at])
                    continue;

                UWObject obj = level.Masterlist[at];
                string kind = CaptureKind(obj, before[at], after[at]);

                changed++;
                kindCounts[kind] = (kindCounts.TryGetValue(kind, out int had) ? had : 0) + 1;
            }

            int lists = 0;

            for (int tile = 0; tile < listsBefore.Length; tile++)
            {
                if (listsBefore[tile] != listsAfter[tile])
                    lists++;
            }

            string kinds = kindCounts.Count == 0 ? "none" : string.Join(", ", kindCounts.OrderBy(p => p.Key).Select(p => p.Key + " " + p.Value));
            string text = "the save's capture on level " + (Scene.LevelIndex + 1) + " changed " + changed
                + " of " + before.Length + " objects (" + kinds + ") and " + lists + " tile list(s); " + Scene.Session.World.Actors.Count
                + " creature actor(s) in the core's list";

            // A CHECK SINCE E12a: everything is written through the moment it changes; only a creature's fine place beside
            // a wall is the save's own.
            if (lists == 0 && kindCounts.Keys.All(kind => kind == "creature fine place"))
                Ok("capture measure", text);
            else
                Fail("capture measure", text + "; a writer no longer writes through");
        }

        /// <summary>Every master-list object as the writer sees it: its eight bytes, a creature's record bytes, its tile; and
        /// every tile's list by master-list index.</summary>
        private static string[] ObjectImages(UWLevel level, Dictionary<UWObject, int> index, out string[] lists)
        {
            string[] images = new string[level.Masterlist.Count];
            byte[] record = new byte[UWObjectRecordCodec.RecordSize];

            for (int at = 0; at < images.Length; at++)
            {
                UWObject obj = level.Masterlist[at];

                if (obj == null)
                {
                    images[at] = "-";
                    continue;
                }

                UWObjectRecordCodec.Write(record, 0, obj);

                // The fine place (word 1's bits 10-15) apart: the one thing only a save may write (the wall clearance).
                record[3] &= 0x03;

                string image = BitConverter.ToString(record) + "|" + obj.TileX + "/" + obj.TileY + "|";

                if (obj is UWNpc npc)
                    image += BitConverter.ToString(npc.RawNpcBytes);

                image += "|" + obj.XPos + "/" + obj.YPos;

                images[at] = image;
            }

            lists = new string[level.TileData.Length];

            for (int tileIndex = 0; tileIndex < lists.Length; tileIndex++)
            {
                UWTile tile = level.TileData[tileIndex];

                lists[tileIndex] = tile == null || tile.ObjectsInTile == null ? ""
                    : string.Join(",", tile.ObjectsInTile.Select(o => o != null && index.TryGetValue(o, out int objectIndex) ? objectIndex : -1));
            }

            return images;
        }

        private static string CaptureKind(UWObject obj, string before, string after)
        {
            if (obj is UWNpc)
            {
                string[] was = before.Split('|');
                string[] now = after.Split('|');
                List<string> parts = new List<string>();

                if (was[0] != now[0])
                    parts.Add("bytes");

                if (was[1] != now[1])
                    parts.Add("tile");

                if (was[2] != now[2])
                    parts.Add("record");

                if (was[3] != now[3])
                    parts.Add("fine place");

                return "creature " + string.Join("+", parts);
            }

            if (obj.ID >= UWObjectIds.FirstClosedDoor && obj.ID <= UWObjectIds.LastOpenDoor)
                return "door";

            if (obj.ID == UWObjectMechanics.LockObjectId)
                return "lock";

            return "other 0x" + obj.ID.ToString("X3");
        }

        /// <summary>
        /// PARTWAY THROUGH AN ACTION (UWSessionController.IsPartway): with a thing on the pointer a command icon lights nothing
        /// and says nothing, the options and a save are refused with a line each; with the pointer empty again the icon lights and
        /// nothing is refused.
        /// </summary>
        internal void Partway()
        {
            const string Step = "partway through an action";

            UWSessionController controller = Scene.Controller;
            UWInventoryModel model = Scene.Session.PlayerState.Inventory;

            if (model == null || model.CursorItem != null || controller.IsPartway || controller.Command != UWCommandMode.None)
            {
                Skip(Step, "no inventory, something on the pointer or a command lit");

                return;
            }

            string message = Scene.Session.Texts.General(Scene.Session.Game.Facts.Save.PartwayMessage);

            model.PickUpToCursor(new UWObject((ushort)UWObjectMechanics.LockpickObjectId));
            Scene.Scroll.ResetMessages();
            controller.Choose(UWCommandMode.Look);

            bool silent = controller.Command == UWCommandMode.None && Scene.Scroll.Lines.Count == 0;
            bool menu = controller.RefusesMenu() && Scene.Scroll.Lines.Any(line => line.Contains(message));

            Scene.Scroll.ResetMessages();

            bool save = controller.RefusesToSave() && Scene.Scroll.Lines.Any(line => line.Contains(message));

            model.ReleaseCursorItem();
            Scene.Scroll.ResetMessages();
            controller.Choose(UWCommandMode.Look);

            bool lit = controller.Command == UWCommandMode.Look;

            controller.Choose(UWCommandMode.Look);

            bool free = !controller.RefusesMenu() && !controller.RefusesToSave() && controller.Command == UWCommandMode.None;

            if (silent && menu && save && lit && free)
                Ok(Step, "the icon silent, the options and the save refused with \"" + message + "\", all free again afterwards");
            else
                Fail(Step, "icon silent " + silent + ", options refused " + menu + ", save refused " + save + ", icon afterwards " + lit
                    + ", free afterwards " + free);
        }

        /// <summary>
        /// THE QUICK SAVE AND LOAD, through UWSessionSaves as the keys run it, into the run's scratch root
        /// (UWRunScript.SavegameRoot for this step only): the quick load with the slot empty loads nothing, the quick
        /// save writes SAVE5 under the quick name and leaves the four slots as they were, the quick load brings the world back
        /// from SAVE5 at the place saved.
        /// </summary>
        internal IEnumerator QuickSlot()
        {
            const string Step = "quick save and load";
            int quick = UWSavegameSlots.QuickSlot;
            string quickFolder = Path.Combine(Root, "SAVE" + quick);
            int level = Scene.LevelIndex;
            UWTilePos tile = PlayerTile();

            if (Directory.Exists(quickFolder))
                Directory.Delete(quickFolder, true);

            string four = FourSlots();
            string loadedBefore = Scene.GameStart.SavePath;
            bool taken;

            Scene.Program.Script.SavegameRoot = Root;

            try
            {
                taken = Scene.Saves.QuickLoad();
            }
            finally
            {
                Scene.Program.Script.SavegameRoot = null;
            }

            yield return Stay(0.3f, "nothing is loaded");

            if (!taken || Scene.GameStart.SavePath != loadedBefore || !WorldReady())
            {
                Fail(Step, "the quick load of an empty slot " + (!taken ? "was not taken" : "loaded or left no world"));
                yield break;
            }

            Scene.Program.Script.SavegameRoot = Root;

            try
            {
                taken = Scene.Saves.QuickSave();
            }
            finally
            {
                Scene.Program.Script.SavegameRoot = null;
            }

            string name = UWSavegameSlots.GetName(Root, quick);

            if (!taken || !UWSavegameSlots.Exists(Root, quick))
            {
                Fail(Step, "the quick save wrote nothing into " + quickFolder);
                yield break;
            }

            if (name != Scene.Saves.QuickName)
                Fail(Step, "the quick slot is named \"" + name + "\", not \"" + Scene.Saves.QuickName + "\"");

            if (FourSlots() != four)
                Fail(Step, "the four slots changed with the quick save: " + four + " -> " + FourSlots());

            Scene.Program.Script.SavegameRoot = Root;

            try
            {
                taken = Scene.Saves.QuickLoad();
            }
            finally
            {
                Scene.Program.Script.SavegameRoot = null;
            }

            if (!taken)
            {
                Fail(Step, "the quick load of SAVE" + quick + " was not taken");
                yield break;
            }

            yield return AwaitWorld("quick load");

            if (!WorldReady())
                yield break;

            string restored = Scene.Session.Game.Facts.Save.RestoredLine(Scene.Session.Texts);

            if (!Scene.Scroll.Lines.Any(line => line.Contains(restored)))
                Fail(Step, "the scroll does not say \"" + restored + "\"");

            int loadedLevel = Scene.LevelIndex;
            UWTilePos loaded = PlayerTile();
            string from = Scene.GameStart.SavePath != null ? Path.GetFileName(Scene.GameStart.SavePath.TrimEnd('\\', '/')) : "(none)";

            if (from == "SAVE" + quick && loadedLevel == level && Math.Abs(loaded.X - tile.X) <= 1 && Math.Abs(loaded.Y - tile.Y) <= 1)
                Ok(Step, "empty slot loaded nothing, saved as \"" + name + "\" (the four slots untouched), loaded from " + from
                    + " at level " + (loadedLevel + 1) + ", tile " + loaded.X + "/" + loaded.Y);
            else
                Fail(Step, "saved at level " + (level + 1) + " " + tile.X + "/" + tile.Y + ", loaded from " + from + " at level "
                    + (loadedLevel + 1) + " " + loaded.X + "/" + loaded.Y);
        }

        /// <summary>The scratch root's four slots as one line: each slot's PLAYER.DAT time, or "-" for none.</summary>
        private string FourSlots()
        {
            StringBuilder line = new StringBuilder();

            for (int slot = 1; slot <= UWSavegameSlots.SlotCount; slot++)
            {
                string file = Path.Combine(Root, "SAVE" + slot, "PLAYER.DAT");

                line.Append(slot == 1 ? "" : " ").Append(File.Exists(file) ? File.GetLastWriteTimeUtc(file).Ticks.ToString() : "-");
            }

            return line.ToString();
        }

        internal IEnumerator SaveAndLoad()
        {
            string slot = Path.Combine(Root, "SAVE2");
            int level = Scene.LevelIndex;
            UWTilePos tile = PlayerTile();

            Directory.CreateDirectory(slot);

            CaptureMeasure();

            UWQuestLogRecord questLog = Scene.Session.QuestLog.Export();
            string savedLog = MarkQuestLog();
            string error = UWSavegameWriter.SaveTo(Scene, slot, "smoke");

            if (error != null)
            {
                Fail("save", error);
                yield break;
            }

            Ok("save", "into the scratch slot at level " + (level + 1) + ", tile " + tile.X + "/" + tile.Y);
            CheckAnotherSlot(slot);

            // THE SAVED GAME TIME'S ROUND TRIP: what the save holds comes back, and from there the loaded game's clock moves it
            // on.
            long savedAt = SavedGameTime();
            UWPlayerMovement savedBody = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;
            int savedYaw = savedBody != null && savedBody.UsesMotionCore ? savedBody.Motion.CameraYaw : -1;

            yield return Load(slot, 2, "load the save");

            if (!WorldReady())
                yield break;

            Plan.Walk.HeadingAfterLoad("heading after loading the save", savedYaw);
            CheckQuestLog(savedLog);

            long loadedTime = SavedGameTime();
            long sinceLoad = Scene.Session.Clock.Now;
            string roundTrip = "saved at " + savedAt + ", " + (loadedTime - savedAt) + " further on after the load, and the loaded game's clock has run "
                + sinceLoad;

            // The second game's vitals can be made a frame after the clock was first fed; they take that frame's time with
            // their first (UWRunTicksReader). Told, no check.
            if (IsUw2 && Scene.Session.PlayerState.PolicyUw2 != null)
                roundTrip += "; of it the vitals took " + Scene.Session.PlayerState.PolicyUw2.FrameTimeCaughtUp + " from frames before their first";

            if (savedAt >= 0 && loadedTime - savedAt == sinceLoad)
                Ok("saved time after the load", roundTrip);
            else
                Fail("saved time after the load", roundTrip);

            int loadedLevel = Scene.LevelIndex;
            UWTilePos loaded = PlayerTile();

            if (loadedLevel == level && Math.Abs(loaded.X - tile.X) <= 1 && Math.Abs(loaded.Y - tile.Y) <= 1)
                Ok("save and load", "back at level " + (loadedLevel + 1) + ", tile " + loaded.X + "/" + loaded.Y);
            else
                Fail("save and load", "saved at level " + (level + 1) + " " + tile.X + "/" + tile.Y + ", loaded at level "
                    + (loadedLevel + 1) + " " + loaded.X + "/" + loaded.Y);

            Plan.Things.CheckWear("wear after save and load");

            yield return SaveTwice(slot, level, tile);

            Scene.Session.QuestLog.Import(questLog);
        }

        /// <summary>The quest log filled with one of all it keeps, as a game whose lines were kept from its start; what it then
        /// holds.</summary>
        private string MarkQuestLog()
        {
            UWQuestLog log = Scene.Session.QuestLog;
            string task = IsUw2 ? "quest.mokpo" : "quest.tombs";

            log.Import(new UWQuestLogRecord(null, null, null, null, true));
            log.SeenLines.Saw(0xE02, 57, 2, "Shak");
            log.Notes.Note(UWQuestNotes.KindEnum.Event, 1);
            log.Marks.SetTicked(task, true);
            log.Marks.SetNote(task, "North done,\ns\u00fcd \"open\"");

            // What the save and the pack tell by themselves is noted now, as it is after the load.
            log.NoteSaved();
            log.NoteCarried();

            return QuestLogText();
        }

        private string QuestLogText()
        {
            UWQuestLogRecord record = Scene.Session.QuestLog.Export();

            return string.Join("|", record.SeenLines) + " / " + string.Join("|", record.Notes) + " / " + string.Join("|", record.Ticks) + " / "
                + string.Join("|", record.Texts) + " / " + (record.IsFromStart ? "from the start" : "older");
        }

        /// <summary>THE QUEST LOG'S ROUND TRIP through the save's UWR.json.</summary>
        private void CheckQuestLog(string saved)
        {
            Scene.Session.QuestLog.NoteCarried();

            string loaded = QuestLogText();

            if (loaded == saved)
                Ok("quest log after the load", loaded.Replace("\n", " "));
            else
                Fail("quest log after the load", "saved [" + saved + "], loaded [" + loaded + "]");
        }

        /// <summary>A save without our file, as the original writes it: the log has no marks and counts as an older game's.</summary>
        private void CheckQuestLogWithoutFile()
        {
            UWQuestLogRecord record = Scene.Session.QuestLog.Export();

            if (record.IsFromStart || record.Ticks.Length > 0 || record.Texts.Length > 0)
                Fail("quest log without its file", QuestLogText());
            else
                Ok("quest log without its file", "no marks, an older game's");
        }

        /// <summary>The files a save replaces in its slot and backs up once (UWSaveCodec, D97 (b)).</summary>
        private string[] ReplacedFiles()
        {
            return IsUw2 ? new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT", "SCD.ARK" } : new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT" };
        }

        /// <summary>
        /// A SAVE INTO ANOTHER SLOT: the game loaded from SAVE1 saved into the empty SAVE2 - the slot becomes the loaded save
        /// and, empty before, gets no .bak copy.
        /// </summary>
        private void CheckAnotherSlot(string slot)
        {
            string loaded = Scene.Session.World.SavegamePath;
            bool adopted = loaded != null && string.Equals(Path.GetFullPath(loaded).TrimEnd('\\', '/'),
                Path.GetFullPath(slot).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            string[] backups = Directory.GetFiles(slot, "*.bak");
            string text = "the loaded save is now " + (loaded != null ? Path.GetFileName(loaded) : "none") + ", .bak copies in the slot: "
                + backups.Length;

            if (adopted && backups.Length == 0)
                Ok("another slot", text);
            else
                Fail("another slot", text);
        }

        /// <summary>
        /// TWICE INTO THE SAME SLOT: the first save's files kept aside, a level further on saved into SAVE2 again - each
        /// replaced file gets a .bak holding the first save's, the player's file itself moves on; a third save leaves the .bak
        /// as they are. SAVE2 then loads on the second level, without our UWR.json (CheckQuestLogWithoutFile), and the first save's copy brings the game back to where the
        /// following steps expect it.
        /// </summary>
        private IEnumerator SaveTwice(string slot, int level, UWTilePos tile)
        {
            string first = Path.Combine(Root, "FIRST");

            if (Directory.Exists(first))
                Directory.Delete(first, true);

            UWTestRunTools.CopySaveFolder(slot, first);

            int levels = IsUw2 ? UWLevArkFile.Uw2LevelCount : UWLevArkFile.Uw1.LevelCount;
            int next = level + 1 < levels && (IsUw2 || level + 1 < 8) ? level + 1 : level - 1;

            // THE SECOND SAVE ON LEVEL 5: the second game wakes there after a death, so the step waits for the arrival (not a
            // fixed two seconds) and says on a failure what the slot's PLAYER.DAT holds, the deaths since the travel and the hit
            // points.
            int deathsBefore = Run.DeathsLogged;
            UWPlayerVitals vitals = VitalsOfPlayer();
            int hitPointsBefore = vitals != null ? vitals.CurrentHP : -1;

            Scene.Holds.ReleaseAll();
            Travel(next, 32, 32);

            yield return Arrived(next);

            vitals = VitalsOfPlayer();

            string facts = (Run.DeathsLogged - deathsBefore) + " death(s) since the travel, hit points " + hitPointsBefore + " before it and "
                + (vitals != null ? vitals.CurrentHP : -1) + " at the save";
            int there = Scene.LevelIndex;
            List<string> wrong = new List<string>();

            for (int save = 2; save <= 3; save++)
            {
                string error = UWSavegameWriter.SaveTo(Scene, slot, "smoke " + save);

                if (error != null)
                {
                    wrong.Add("save " + save + ": " + error);
                    break;
                }

                foreach (string file in ReplacedFiles())
                {
                    string backup = Path.Combine(slot, file + ".bak");
                    string kept = Path.Combine(first, file);

                    if (!File.Exists(backup))
                        wrong.Add("save " + save + ": no " + file + ".bak");
                    else if (!File.Exists(kept) || !File.ReadAllBytes(backup).SequenceEqual(File.ReadAllBytes(kept)))
                        wrong.Add("save " + save + ": " + file + ".bak is not the first save's");
                }
            }

            if (File.ReadAllBytes(Path.Combine(slot, "PLAYER.DAT")).SequenceEqual(File.ReadAllBytes(Path.Combine(first, "PLAYER.DAT"))))
                wrong.Add("PLAYER.DAT did not move on");

            string text = ReplacedFiles().Length + " files each with a .bak of the first save after the second and the third save,"
                + " saved on level " + (there + 1);

            if (wrong.Count == 0)
                Ok("save twice", text);
            else
                Fail("save twice", string.Join("; ", wrong));

            File.Delete(Path.Combine(slot, UWHelpNotes.FileName));

            yield return Load(slot, 2, "load the second save");

            if (!WorldReady())
                yield break;

            CheckQuestLogWithoutFile();

            int loaded = Scene.LevelIndex;

            if (loaded == there)
                Ok("load the second save", "on level " + (loaded + 1) + " as saved");
            else
                Fail("load the second save", "saved on level " + (there + 1) + ", loaded on " + (loaded + 1) + "; the slot's PLAYER.DAT says level "
                    + SavedLevel(slot) + "; " + facts);

            yield return Load(first, 3, "back to the first save");

            if (!WorldReady())
                yield break;

            UWTilePos back = PlayerTile();

            if (Scene.LevelIndex == level && Math.Abs(back.X - tile.X) <= 1 && Math.Abs(back.Y - tile.Y) <= 1)
                Ok("back to the first save", "level " + (level + 1) + ", tile " + back.X + "/" + back.Y);
            else
                Fail("back to the first save", "wanted level " + (level + 1) + " " + tile.X + "/" + tile.Y + ", is on level "
                    + (Scene.LevelIndex + 1) + " " + back.X + "/" + back.Y);
        }

        /// <summary>The dungeon level a slot's PLAYER.DAT holds, as the save wrote it (-1 unread).</summary>
        private int SavedLevel(string slot)
        {
            try
            {
                if (!IsUw2)
                    return UWPlayerRecordUw1.Load(slot).Level;

                UWPlayerRecordUw2 file = UWPlayerRecordUw2.Read(File.ReadAllBytes(Path.Combine(slot, "PLAYER.DAT")));

                return file != null ? file.Level : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }
    }
}
