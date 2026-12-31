using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE SAVE'S LAYOUT: what SaveBytes does not reach. SaveBytes
        /// changes a field of things that are there, so no block changes its length, none appears or goes, and no object
        /// needs a number. This one pins both, written through the real paths (UWSaveCodec.SaveWorld, UWSaveCodecUw2) and read
        /// back each time:
        /// - THE FILE IN STEPS, each saved on top of the last: a first note on a page, first automaps, a page that grows
        ///   while another begins, a page emptied. Per step the file's hash, the ORDER OF ITS BLOCKS (by where they start),
        ///   the note and automap blocks one by one and one hash over the maps before them.
        /// - NEW OBJECTS IN THE ORDER OF PLAY, on two levels: a lying thing taken away, things put down on tiles in an order
        ///   that is not the tiles', one of them taken away again, a sack with two things in it and an animated thing
        ///   (UWWorldEdit.ReserveSlot, Place, Remove). Pinned are THE NUMBERS the new ones come out with and the blocks.
        /// A block that grew moves to the file's end, as the original's put_arc does, and a lying thing takes its number
        /// when it is made: the order lines and the numbers are where those two show, and nothing else may.
        /// Re-record with --only SaveLayout --record when a change is meant.
        /// </summary>
        private void CheckSaveLayout(CheckContext context)
        {
            Check.Group("Save layout (notes, automaps and new objects written back in steps, pinned)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string scratchRoot = Path.Combine(Path.GetTempPath(), "uwselfcheck-savelayout");
            UWGameSession before = Session;

            try
            {
                if (Directory.Exists(scratchRoot))
                    Directory.Delete(scratchRoot, true);

                Directory.CreateDirectory(scratchRoot);

                SaveLayoutSteps("uw1", context.Data.GameData, Path.Combine(scratchRoot, "uw1"), now, null);

                // The same steps from every save given with --saves, read back each time: files the original wrote
                // and files of ours, whose blocks lie in the order their game left them. Nothing of them is pinned.
                if (context.SavesPath != null && Directory.Exists(context.SavesPath))
                {
                    foreach (string save in Directory.GetDirectories(context.SavesPath, "SAVE?"))
                    {
                        if (File.Exists(Path.Combine(save, "LEV.ARK")))
                            SaveLayoutSteps("uw1", context.Data.GameData, Path.Combine(scratchRoot, "uw1-" + Path.GetFileName(save)),
                                null, save);
                    }
                }
                DataImport uw1 = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

                SaveLayoutObjects("uw1", uw1, Path.Combine(scratchRoot, "uw1-objects"), now, null);

                // The same scene on every save given with --saves, read back (not pinned): every thing put down has its
                // number at once and the writer leaves it alone.
                if (context.SavesPath != null && Directory.Exists(context.SavesPath))
                {
                    foreach (string save in Directory.GetDirectories(context.SavesPath, "SAVE?"))
                    {
                        if (File.Exists(Path.Combine(save, "LEV.ARK")))
                            SaveLayoutObjects("uw1", uw1, Path.Combine(scratchRoot, "uw1-objects-" + Path.GetFileName(save)), null, save);
                    }
                }

                if (context.Uw2DataPath != null)
                {
                    DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    SaveLayoutSteps("uw2", uw2.GameData, Path.Combine(scratchRoot, "uw2"), now, null);
                    SaveLayoutObjects("uw2", uw2, Path.Combine(scratchRoot, "uw2-objects"), now, null);
                }
                else
                {
                    Check.Pass("save layout: uw2", "no second game here: skipped");
                }

                ComparePins(context, "save-layout.txt", "save layout", now, key => key.Substring(0, key.IndexOf(' ', 4)).TrimEnd(':'));
            }
            finally
            {
                Session = before;

                try
                {
                    if (Directory.Exists(scratchRoot))
                        Directory.Delete(scratchRoot, true);
                }
                catch
                {
                }
            }
        }

        // ------------------------------------------------- The file in steps

        /// <summary>
        /// The steps, each loaded from what the last one wrote (the first from the game's data, or from the save
        /// from), changed, saved and recorded; the next load must show the notes and automaps the step left.
        /// now: where the pins go, null for a run that only reads back.
        /// </summary>
        private static void SaveLayoutSteps(string game, UWGameData data, string scratch, SortedDictionary<string, string> now,
            string from)
        {
            string[] steps = { "1 first note and automap", "2 first automaps", "3 pages grow and begin", "4 pages emptied" };
            int newPage = -1;
            int oldPage = -1;
            int thirdPage = -1;
            string expected = null;
            string used = null;

            string what = game + (from != null ? " " + Path.GetFileName(from) : string.Empty);

            SaveLayoutPrepare(data, scratch, from);

            for (int step = 0; step <= steps.Length; step++)
            {
                UWGameSession session = UWSaveCodec.Load(data, step == 0 && from == null ? null : scratch);
                UWSessionWorld world = session.World;

                if (expected != null)
                    SaveLayoutSame("save layout: " + what + " step " + steps[step - 1] + " read back, its notes and automaps",
                        SaveLayoutState(session), expected, " '", "notes", "automap ", "automaps");

                if (step == steps.Length)
                    break;

                bool edited = true;

                switch (step)
                {
                    case 0:
                        // The pages are chosen from the game's own file: one that has notes (the second game ships
                        // some), the first two that have none.
                        for (int page = 0; page < session.Game.LevArk.MapNoteLevelCount; page++)
                        {
                            List<UWLevel.MapNote> notes = world.GetMapNotes(page);

                            if (notes != null && notes.Count > 0 && oldPage < 0)
                                oldPage = page;
                            else if (notes != null && notes.Count == 0 && newPage < 0)
                                newPage = page;
                            else if (notes != null && notes.Count == 0 && thirdPage < 0)
                                thirdPage = page;
                        }

                        used = "pages " + (newPage + 1) + " and " + (thirdPage + 1) + " begin"
                            + (oldPage >= 0 ? ", page " + (oldPage + 1) + " has the game's own notes" : string.Empty);
                        edited = SaveLayoutNote(world, newPage, "Pin one", 40, 50);
                        SaveLayoutAutomap(world, ref used);
                        break;

                    case 1:
                        // A save that has walked every level has no first automap left: the step then writes the world
                        // as it is.
                        SaveLayoutAutomap(world, ref used);
                        SaveLayoutAutomap(world, ref used);
                        break;

                    case 2:
                        edited = SaveLayoutNote(world, newPage, "Pin two, a longer one", 100, 120)
                            && SaveLayoutNote(world, thirdPage, "Pin three", 10, 20)
                            && (oldPage < 0 || SaveLayoutNote(world, oldPage, "Pin four", 200, 90));
                        break;

                    case 3:
                        world.GetMapNotes(newPage).Clear();

                        if (oldPage >= 0)
                            world.GetMapNotes(oldPage).Clear();

                        break;
                }

                if (!edited)
                {
                    Check.Fail("save layout: " + what + " step " + steps[step], "no page to change");

                    return;
                }

                expected = SaveLayoutState(session);

                if (!SaveLayoutWrite(session, scratch, "save layout: " + what + " step " + steps[step]))
                    return;

                if (now != null)
                    SaveLayoutRecord(game, game + " layout " + steps[step], File.ReadAllBytes(Path.Combine(scratch, "LEV.ARK")), now);
            }

            Check.Pass("save layout: " + what + " steps", used);
        }

        /// <summary>The first game's writer wants the file it writes over to be there: the game's own, or the save's the
        /// steps start from (only its LEV.ARK - the steps ask for nothing else of a save).</summary>
        private static void SaveLayoutPrepare(UWGameData data, string scratch, string from)
        {
            Directory.CreateDirectory(scratch);

            if (data.Profile.Game != UWGame.Uw2)
                File.Copy(Path.Combine(from ?? data.DataPath, "LEV.ARK"), Path.Combine(scratch, "LEV.ARK"));
        }

        private static bool SaveLayoutWrite(UWGameSession session, string scratch, string label)
        {
            if (session.Game.Game == UWGame.Uw2)
            {
                string error = session.SaveCodec.Save(scratch, new UWSaveCodecUw2(0,
                    (UWGameProfileUw2.NewGameTileX << 8) + 0x80, (UWGameProfileUw2.NewGameTileY << 8) + 0x80, 0, 0, true, true), "save layout");

                if (error == null)
                    return true;

                Check.Fail(label + " through UWSaveCodecUw2", error);

                return false;
            }

            if (session.SaveCodec.SaveWorld(scratch))
                return true;

            Check.Fail(label + " through SaveWorld", "refused");

            return false;
        }

        private static bool SaveLayoutNote(UWSessionWorld world, int page, string text, int x, int y)
        {
            List<UWLevel.MapNote> notes = page >= 0 ? world.GetMapNotes(page) : null;

            if (notes == null)
                return false;

            notes.Add(new UWLevel.MapNote { Text = text, X = x, Y = y });

            return true;
        }

        /// <summary>A first automap for the first level that has none, with a few tiles marked; false when every level
        /// has one.</summary>
        private static bool SaveLayoutAutomap(UWSessionWorld world, ref string used)
        {
            for (int levelIndex = 0; levelIndex < world.Levels.Count; levelIndex++)
            {
                UWLevel level = world.Levels[levelIndex];

                if (level == null || level.AutomapTiles != null)
                    continue;

                level.EnsureAutomap();

                for (int mark = 0; mark < 8; mark++)
                    level.AutomapTiles[((mark * 521) + 77 + levelIndex) & 0xFFF] = (byte)(0x10 + mark);

                used += ", a first automap of level " + (levelIndex + 1);

                return true;
            }

            return false;
        }

        /// <summary>The notes of every page and a hash of every automap, as the session holds them.</summary>
        private static string SaveLayoutState(UWGameSession session)
        {
            StringBuilder text = new StringBuilder();
            UWSessionWorld world = session.World;

            for (int page = 0; page < session.Game.LevArk.MapNoteLevelCount; page++)
            {
                List<UWLevel.MapNote> notes = world.GetMapNotes(page);

                if (notes == null || notes.Count == 0)
                    continue;

                text.Append("page ").Append(page + 1).Append(':');

                foreach (UWLevel.MapNote note in notes)
                    text.Append(' ').Append(note.X).Append('/').Append(note.Y).Append(" '").Append(note.Text).Append('\'');

                text.Append("; ");
            }

            for (int level = 0; level < world.Levels.Count; level++)
            {
                if (world.Levels[level] != null && world.Levels[level].AutomapTiles != null)
                    text.Append("automap ").Append(level + 1).Append(' ')
                        .Append(SaveBytesHash(world.Levels[level].AutomapTiles).Substring(0, 8)).Append("; ");
            }

            return text.ToString();
        }

        /// <summary>
        /// What a written LEV.ARK looks like: its length and hash, its blocks in the order they lie in the file, one hash
        /// over the blocks before the automaps (the maps, the first game's animation lists, the textures) in the order of
        /// their numbers, and every automap and note block by itself (the second game's with flags, stored length and
        /// room).
        /// </summary>
        private static void SaveLayoutRecord(string game, string key, byte[] ark, SortedDictionary<string, string> now)
        {
            bool isUw2 = game == "uw2";
            UWArk archive = isUw2 ? UWArk.Read(ark, UWArk.LayoutEnum.Uw2) : null;
            int count = ark[0] | (ark[1] << 8);
            int firstOther = isUw2 ? UWLevArkFile.Uw2AutomapFirstBlock : UWLevArkFile.Uw1AutomapFirstBlock;
            uint[] starts = new uint[count];
            List<int> order = new List<int>();

            for (int block = 0; block < count; block++)
            {
                starts[block] = BitConverter.ToUInt32(ark, (isUw2 ? 6 : 2) + (4 * block));

                if (starts[block] != 0)
                    order.Add(block);
            }

            order.Sort((one, other) => starts[one] != starts[other] ? starts[one].CompareTo(starts[other]) : one.CompareTo(other));

            // The first game's file names only where a block starts: it ends where the next one starts.
            byte[][] blocks = new byte[count][];

            for (int at = 0; at < order.Count; at++)
            {
                int block = order[at];

                if (isUw2)
                {
                    blocks[block] = archive.ReadBlock(block);

                    continue;
                }

                long end = at + 1 < order.Count ? starts[order[at + 1]] : ark.Length;

                blocks[block] = new byte[end - starts[block]];
                Array.Copy(ark, starts[block], blocks[block], 0, blocks[block].Length);
            }

            using (MemoryStream maps = new MemoryStream())
            {
                for (int block = 0; block < count && block < firstOther; block++)
                {
                    if (blocks[block] != null)
                        maps.Write(blocks[block], 0, blocks[block].Length);
                }

                now[key + ": maps"] = maps.Length + " bytes " + SaveBytesHash(maps.ToArray());
            }

            for (int block = firstOther; block < count; block++)
            {
                if (blocks[block] == null)
                    continue;

                now[string.Format("{0}: block {1:000}", key, block)] = blocks[block].Length + " bytes " + SaveBytesHash(blocks[block])
                    + (isUw2 ? string.Format(", flags {0}, stored {1}, room {2}", archive.FlagsOf(block), archive.StoredLength(block), archive.RoomOf(block)) : string.Empty);
            }

            now[key + ": file"] = ark.Length + " bytes " + SaveBytesHash(ark);
            now[key + ": order"] = SaveLayoutRuns(order);
        }

        /// <summary>Two long texts that must be the same: passed with a count of two marks in them, failed with both in
        /// full.</summary>
        private static void SaveLayoutSame(string name, string actual, string expected, string mark, string marks,
            string other, string others)
        {
            if (actual != expected)
            {
                Check.Str(name, actual, expected);

                return;
            }

            Check.Pass(name, SaveLayoutCount(actual, mark) + " " + marks + ", " + SaveLayoutCount(actual, other) + " " + others);
        }

        private static int SaveLayoutCount(string text, string mark)
        {
            int count = 0;

            for (int at = text.IndexOf(mark, StringComparison.Ordinal); at >= 0; at = text.IndexOf(mark, at + 1, StringComparison.Ordinal))
                count++;

            return count;
        }

        /// <summary>A list of numbers with its rising runs drawn together: 0-26 36 27 29.</summary>
        private static string SaveLayoutRuns(List<int> numbers)
        {
            StringBuilder text = new StringBuilder();

            for (int at = 0; at < numbers.Count; at++)
            {
                int end = at;

                while (end + 1 < numbers.Count && numbers[end + 1] == numbers[end] + 1)
                    end++;

                if (text.Length > 0)
                    text.Append(' ');

                text.Append(numbers[at]);

                if (end > at)
                    text.Append('-').Append(numbers[end]);

                at = end;
            }

            return text.ToString();
        }

        // ------------------------------------------------- New objects in the order of play

        /// <summary>The new things of one level, by name, and the tiles that were touched.</summary>
        private sealed class SaveLayoutLevel
        {
            public int LevelIndex;

            public UWLevel Level;

            public int OldNumber;

            public readonly List<KeyValuePair<string, UWObject>> Made = new List<KeyValuePair<string, UWObject>>();

            public readonly Dictionary<UWObject, int> NumbersWhenMade = new Dictionary<UWObject, int>();

            public readonly List<int> Tiles = new List<int>();
        }

        /// <summary>
        /// The scene on two levels (SaveLayoutPlay), saved and read back, from the game's data or from the save from.
        /// Every thing put down has its number at once and the writer leaves it alone. now: where the pins go, null for a run
        /// that only reads back.
        /// </summary>
        private void SaveLayoutObjects(string game, DataImport data, string scratch,
            SortedDictionary<string, string> now, string from)
        {
            UWGameSession session = from == null ? data.Session : UWSaveCodec.Load(data.GameData, from);
            UWLevArkFile file = session.Game.LevArk;
            string what = game + (from != null ? " " + Path.GetFileName(from) : string.Empty);
            List<int> there = new List<int>();

            for (int level = 0; level < session.World.Levels.Count; level++)
            {
                if (session.World.Levels[level] != null && session.World.Levels[level].TileData != null)
                    there.Add(level);
            }

            if (there.Count < 2)
            {
                Check.Fail("save layout: " + what + " objects", "fewer than two levels");

                return;
            }

            // The first level there is and the fifth.
            List<SaveLayoutLevel> edited = new List<SaveLayoutLevel>();

            foreach (int level in new[] { there[0], there[Math.Min(4, there.Count - 1)] })
            {
                SaveLayoutLevel one = SaveLayoutPlay(what, data, session.World.Levels[level], level);

                if (one == null)
                    return;

                edited.Add(one);
            }

            // THE NUMBERS BEFORE SAVING: with the slots at creation every thing has its own from the moment it was put
            // down, and the writer must leave it alone.
            List<string> before = new List<string>();

            foreach (SaveLayoutLevel one in edited)
                before.Add(SaveLayoutNumbers(one));

            SaveLayoutPrepare(data.GameData, scratch, from);

            if (!SaveLayoutWrite(session, scratch, "save layout: " + what + " objects"))
                return;

            byte[] ark = File.ReadAllBytes(Path.Combine(scratch, "LEV.ARK"));
            UWGameSession again = UWSaveCodec.Load(data.GameData, scratch);

            if (now != null)
                SaveLayoutRecord(game, game + " objects", ark, now);

            for (int at = 0; at < edited.Count; at++)
            {
                SaveLayoutLevel one = edited[at];
                string key = string.Format("{0} objects level {1:00}", game, one.LevelIndex + 1);
                string numbers = SaveLayoutNumbers(one);

                Check.Bool("save layout: " + what + " level " + (one.LevelIndex + 1) + ", every thing put down had its number at once, a static slot",
                    one.Made.TrueForAll(made => made.Key.StartsWith("the first")
                        || UWLevArkLayout.IsStaticSlot(one.NumbersWhenMade[made.Value])), true);
                Check.Str("save layout: " + what + " level " + (one.LevelIndex + 1) + ", ... and the writer left the numbers as they were",
                    numbers, before[at]);

                if (now != null)
                {
                    now[key + ": numbers"] = numbers;
                    now[key + ": map block"] = SaveBytesHash(SaveLayoutBlock(game, ark, file.MapBlock(one.LevelIndex)));

                    if (file.AnimationBlock(one.LevelIndex) >= 0)
                        now[key + ": animation block"] = SaveBytesHash(SaveLayoutBlock(game, ark, file.AnimationBlock(one.LevelIndex)));
                }

                // READ BACK: the touched tiles hold the same things with the same numbers in the same order.
                SaveLayoutSame("save layout: " + what + " level " + (one.LevelIndex + 1) + " read back, the touched tiles' things and their numbers",
                    SaveLayoutTiles(again.World.Levels[one.LevelIndex], one.Tiles), SaveLayoutTiles(one.Level, one.Tiles),
                    "#", "things", ":", "tiles");
            }
        }

        /// <summary>The numbers line of one level: the one taken away and every thing made, by name.</summary>
        private static string SaveLayoutNumbers(SaveLayoutLevel one)
        {
            StringBuilder numbers = new StringBuilder("the one taken away was " + one.OldNumber);

            foreach (KeyValuePair<string, UWObject> made in one.Made)
                numbers.Append(", ").Append(made.Key).Append(' ').Append(one.Level.Masterlist.IndexOf(made.Value));

            return numbers.ToString();
        }

        /// <summary>One block of a written file; the first game's map and animation blocks have their fixed lengths.</summary>
        private static byte[] SaveLayoutBlock(string game, byte[] ark, int block)
        {
            if (game == "uw2")
                return UWArk.Read(ark, UWArk.LayoutEnum.Uw2).ReadBlock(block);

            uint start = BitConverter.ToUInt32(ark, 2 + (4 * block));
            byte[] blockBytes = new byte[block < UWLevArkFile.Uw1LevelCount ? UWLevArkFile.Uw1.BlockSize : UWAnimationOverlay.BlockLength];

            Array.Copy(ark, start, blockBytes, 0, blockBytes.Length);

            return blockBytes;
        }

        /// <summary>
        /// A little play on one level, through the world's own doors (ReserveSlot and Place as a thing put down takes
        /// them, Remove as a thing picked up does): the first lying thing goes; three weapons are put down on open tiles
        /// three quarters, one eighth and one half through the level (not the tiles' order); the first of them goes again;
        /// a fourth is put down a quarter through; a sack with two things in it joins the second one's tile; an animated
        /// thing is made at the head of the third one's tile.
        /// </summary>
        private SaveLayoutLevel SaveLayoutPlay(string game, DataImport data, UWLevel played, int level)
        {
            SaveLayoutLevel one = new SaveLayoutLevel { LevelIndex = level, Level = played };
            UWLevel playedLevel = one.Level;
            UWWorldEdit edit = new UWWorldEdit(new UWTileQueries(playedLevel, data, Session));
            List<int> open = new List<int>();
            UWObject old = null;

            for (int tileIndex = 0; tileIndex < playedLevel.TileData.Length; tileIndex++)
            {
                UWTile tile = playedLevel.TileData[tileIndex];

                if (tile == null)
                    continue;

                if (tile.TileType == UWTile.TileTypeEnum.open)
                    open.Add(tileIndex);

                if (old != null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject at in tile.ObjectsInTile)
                {
                    if (at != null && !(at is UWNpc) && at.ID > 0 && at.ID < UWObjectIds.FirstContainer)
                    {
                        old = at;
                        one.Tiles.Add(tileIndex);

                        break;
                    }
                }
            }

            string label = "save layout: " + game + " level " + (level + 1);

            if (old == null || open.Count < 16)
            {
                Check.Fail(label, "no lying thing or too few open tiles");

                return null;
            }

            one.OldNumber = playedLevel.Masterlist.IndexOf(old);

            int count = open.Count;
            int far = open[count * 3 / 4];
            int near = open[count / 8];
            int middle = open[count / 2];
            int quarter = open[count / 4];

            one.Tiles.AddRange(new[] { far, near, middle, quarter });

            bool gone = edit.Remove(old);
            UWObject first = SaveLayoutPut(edit, data, 1, far, UWWorldEdit.Arrival.PutDown);
            UWObject second = SaveLayoutPut(edit, data, 2, near, UWWorldEdit.Arrival.PutDown);
            UWObject third = SaveLayoutPut(edit, data, 3, middle, UWWorldEdit.Arrival.PutDown);

            gone &= first != null && edit.Remove(first);

            UWObject fourth = SaveLayoutPut(edit, data, 4, quarter, UWWorldEdit.Arrival.PutDown);
            UWObject sack = data.GameData.ObjectFactory.Create(UWObjectIds.FirstContainer);

            sack.HasQuantity = false;
            sack.Quantity = 0;
            sack.Contents.Add(data.GameData.ObjectFactory.Create(5));
            sack.Contents.Add(data.GameData.ObjectFactory.Create(6));

            bool sackPut = SaveLayoutPut(edit, playedLevel, sack, near, UWWorldEdit.Arrival.PutDown);
            UWObject animated = SaveLayoutPut(edit, data, UWObjectIds.SilverTree, middle, UWWorldEdit.Arrival.Created);

            if (!gone || second == null || third == null || fourth == null || !sackPut || animated == null)
            {
                Check.Fail(label, "a thing was not taken away or not placed");

                return null;
            }

            one.Made.Add(new KeyValuePair<string, UWObject>("second", second));
            one.Made.Add(new KeyValuePair<string, UWObject>("third", third));
            one.Made.Add(new KeyValuePair<string, UWObject>("fourth", fourth));
            one.Made.Add(new KeyValuePair<string, UWObject>("sack", sack));
            one.Made.Add(new KeyValuePair<string, UWObject>("in it", sack.Contents[0]));
            one.Made.Add(new KeyValuePair<string, UWObject>("and", sack.Contents[1]));
            one.Made.Add(new KeyValuePair<string, UWObject>("animated", animated));
            one.Made.Add(new KeyValuePair<string, UWObject>("the first, gone again,", first));

            foreach (KeyValuePair<string, UWObject> made in one.Made)
                one.NumbersWhenMade[made.Value] = playedLevel.Masterlist.IndexOf(made.Value);

            return one;
        }

        private static UWObject SaveLayoutPut(UWWorldEdit edit, DataImport data, int objectId, int tile, UWWorldEdit.Arrival arrival)
        {
            UWObject created = data.GameData.ObjectFactory.Create(objectId);

            return SaveLayoutPut(edit, edit.Level, created, tile, arrival) ? created : null;
        }

        private static bool SaveLayoutPut(UWWorldEdit edit, UWLevel level, UWObject obj, int tile, UWWorldEdit.Arrival arrival)
        {
            int tileX = tile % UWWorldScale.TilesPerAxis;
            int tileY = tile / UWWorldScale.TilesPerAxis;

            return edit.ReserveSlot(obj)
                && edit.Place(obj, tileX, tileY, 3, 4, level.TileData[tile].FloorHeight / 2, false, arrival) == UWWorldEdit.PlaceResult.Placed;
        }

        /// <summary>The things of some tiles in their lists' order, each with its id and its number, a container's
        /// contents behind it.</summary>
        private static string SaveLayoutTiles(UWLevel level, List<int> tiles)
        {
            StringBuilder text = new StringBuilder();

            foreach (int tile in tiles)
            {
                text.Append(tile % UWWorldScale.TilesPerAxis).Append('/').Append(tile / UWWorldScale.TilesPerAxis).Append(':');

                foreach (UWObject at in level.TileData[tile].ObjectsInTile)
                {
                    text.Append(' ').Append(at.ID).Append('#').Append(level.Masterlist.IndexOf(at));

                    if (at.ID != UWObjectIds.FirstContainer)
                        continue;

                    text.Append('(');

                    foreach (UWObject inside in at.Contents)
                        text.Append(' ').Append(inside.ID).Append('#').Append(level.Masterlist.IndexOf(inside));

                    text.Append(" )");
                }

                text.Append("; ");
            }

            return text.ToString();
        }
    }
}
