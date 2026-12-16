using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class SelfChecks
    {
        /// <summary>
        /// THE SAVE'S LAYOUT (cleanup plan 2, phase D2 step W13a, 2026-12-03): what SaveBytes does not reach. SaveBytes
        /// changes a field of things that are there, so no block changes its length, none appears or goes, and no object
        /// needs a number. This one pins both, written through the real paths (UWSaveCodec.SaveWorld, UWSaveCodecUw2) and read
        /// back each time:
        /// - THE FILE IN STEPS, each saved on top of the last: a first note on a page, first automaps, a page that grows
        ///   while another begins, a page emptied. Per step the file's hash, the ORDER OF ITS BLOCKS (by where they start),
        ///   the note and automap blocks one by one and one hash over the maps before them.
        /// - NEW OBJECTS IN THE ORDER OF PLAY, on two levels: a lying thing taken away, things put down on tiles in an order
        ///   that is not the tiles', one of them taken away again, a sack with two things in it and an animated thing
        ///   (UWWorldEdit.ReserveSlot, Place, Remove). Pinned are THE NUMBERS the new ones come out with and the blocks.
        /// First recorded BEFORE the first game's file went through UWArk (step W13b, decision D16: a block that grew moves
        /// to the file's end, as the original's put_arc does - of all entries only the first game's step 3 changed, its
        /// file and its order line) and before a lying thing takes its number when it is made (decision D15): the order
        /// lines and the numbers are where those two show, and nothing else may.
        /// Re-record with --only SaveLayout --record when a change is meant.
        /// </summary>
        private static void fCheckSaveLayout(CheckContext pOContext)
        {
            Check.Group("Save layout (notes, automaps and new objects written back in steps, pinned)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string lsScratchRoot = Path.Combine(Path.GetTempPath(), "uwselfcheck-savelayout");
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                if (Directory.Exists(lsScratchRoot))
                    Directory.Delete(lsScratchRoot, true);

                Directory.CreateDirectory(lsScratchRoot);

                fSaveLayoutSteps("uw1", pOContext.Data.GameData, Path.Combine(lsScratchRoot, "uw1"), lONow, null);

                // The same steps from every save given with --saves, read back each time: files the original wrote
                // and files of ours, whose blocks lie in the order their game left them. Nothing of them is pinned.
                if (pOContext.SavesPath != null && Directory.Exists(pOContext.SavesPath))
                {
                    foreach (string lsSave in Directory.GetDirectories(pOContext.SavesPath, "SAVE?"))
                    {
                        if (File.Exists(Path.Combine(lsSave, "LEV.ARK")))
                            fSaveLayoutSteps("uw1", pOContext.Data.GameData, Path.Combine(lsScratchRoot, "uw1-" + Path.GetFileName(lsSave)),
                                null, lsSave);
                    }
                }
                DataImport lOUw1 = new DataImport(pOContext.DataPath, null, null, UWGameProfiles.Uw1);

                fSaveLayoutObjects("uw1", lOUw1, Path.Combine(lsScratchRoot, "uw1-objects"), lONow, null);

                // The same scene on every save given with --saves, read back (not pinned): every thing put down has its
                // number at once and the writer leaves it alone.
                if (pOContext.SavesPath != null && Directory.Exists(pOContext.SavesPath))
                {
                    foreach (string lsSave in Directory.GetDirectories(pOContext.SavesPath, "SAVE?"))
                    {
                        if (File.Exists(Path.Combine(lsSave, "LEV.ARK")))
                            fSaveLayoutObjects("uw1", lOUw1, Path.Combine(lsScratchRoot, "uw1-objects-" + Path.GetFileName(lsSave)), null, lsSave);
                    }
                }

                if (pOContext.Uw2DataPath != null)
                {
                    DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                    fSaveLayoutSteps("uw2", lOUw2.GameData, Path.Combine(lsScratchRoot, "uw2"), lONow, null);
                    fSaveLayoutObjects("uw2", lOUw2, Path.Combine(lsScratchRoot, "uw2-objects"), lONow, null);
                }
                else
                {
                    Check.Pass("save layout: uw2", "no second game here: skipped");
                }

                fComparePins(pOContext, "save-layout.txt", "save layout", lONow, lsKey => lsKey.Substring(0, lsKey.IndexOf(' ', 4)).TrimEnd(':'));
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);

                try
                {
                    if (Directory.Exists(lsScratchRoot))
                        Directory.Delete(lsScratchRoot, true);
                }
                catch
                {
                }
            }
        }

        // ------------------------------------------------- The file in steps

        /// <summary>
        /// The steps, each loaded from what the last one wrote (the first from the game's data, or from the save
        /// psFrom), changed, saved and recorded; the next load must show the notes and automaps the step left.
        /// pONow: where the pins go, null for a run that only reads back.
        /// </summary>
        private static void fSaveLayoutSteps(string psGame, UWGameData pOData, string psScratch, SortedDictionary<string, string> pONow,
            string psFrom)
        {
            string[] lsSteps = { "1 first note and automap", "2 first automaps", "3 pages grow and begin", "4 pages emptied" };
            int liNewPage = -1;
            int liOldPage = -1;
            int liThirdPage = -1;
            string lsExpected = null;
            string lsUsed = null;

            string lsWhat = psGame + (psFrom != null ? " " + Path.GetFileName(psFrom) : string.Empty);

            fSaveLayoutPrepare(pOData, psScratch, psFrom);

            for (int liStep = 0; liStep <= lsSteps.Length; liStep++)
            {
                UWGameSession lOSession = UWSaveCodec.Load(pOData, liStep == 0 && psFrom == null ? null : psScratch);
                UWSessionWorld lOWorld = lOSession.World;

                if (lsExpected != null)
                    fSaveLayoutSame("save layout: " + lsWhat + " step " + lsSteps[liStep - 1] + " read back, its notes and automaps",
                        fSaveLayoutState(lOSession), lsExpected, " '", "notes", "automap ", "automaps");

                if (liStep == lsSteps.Length)
                    break;

                bool lbEdited = true;

                switch (liStep)
                {
                    case 0:
                        // The pages are chosen from the game's own file: one that has notes (the second game ships
                        // some), the first two that have none.
                        for (int liPage = 0; liPage < lOSession.Game.LevArk.MapNoteLevelCount; liPage++)
                        {
                            List<UWLevel.MapNote> lONotes = lOWorld.GetMapNotes(liPage);

                            if (lONotes != null && lONotes.Count > 0 && liOldPage < 0)
                                liOldPage = liPage;
                            else if (lONotes != null && lONotes.Count == 0 && liNewPage < 0)
                                liNewPage = liPage;
                            else if (lONotes != null && lONotes.Count == 0 && liThirdPage < 0)
                                liThirdPage = liPage;
                        }

                        lsUsed = "pages " + (liNewPage + 1) + " and " + (liThirdPage + 1) + " begin"
                            + (liOldPage >= 0 ? ", page " + (liOldPage + 1) + " has the game's own notes" : string.Empty);
                        lbEdited = fSaveLayoutNote(lOWorld, liNewPage, "Pin one", 40, 50);
                        fSaveLayoutAutomap(lOWorld, ref lsUsed);
                        break;

                    case 1:
                        // A save that has walked every level has no first automap left: the step then writes the world
                        // as it is.
                        fSaveLayoutAutomap(lOWorld, ref lsUsed);
                        fSaveLayoutAutomap(lOWorld, ref lsUsed);
                        break;

                    case 2:
                        lbEdited = fSaveLayoutNote(lOWorld, liNewPage, "Pin two, a longer one", 100, 120)
                            && fSaveLayoutNote(lOWorld, liThirdPage, "Pin three", 10, 20)
                            && (liOldPage < 0 || fSaveLayoutNote(lOWorld, liOldPage, "Pin four", 200, 90));
                        break;

                    case 3:
                        lOWorld.GetMapNotes(liNewPage).Clear();

                        if (liOldPage >= 0)
                            lOWorld.GetMapNotes(liOldPage).Clear();

                        break;
                }

                if (!lbEdited)
                {
                    Check.Fail("save layout: " + lsWhat + " step " + lsSteps[liStep], "no page to change");

                    return;
                }

                lsExpected = fSaveLayoutState(lOSession);

                if (!fSaveLayoutWrite(lOSession, psScratch, "save layout: " + lsWhat + " step " + lsSteps[liStep]))
                    return;

                if (pONow != null)
                    fSaveLayoutRecord(psGame, psGame + " layout " + lsSteps[liStep], File.ReadAllBytes(Path.Combine(psScratch, "LEV.ARK")), pONow);
            }

            Check.Pass("save layout: " + lsWhat + " steps", lsUsed);
        }

        /// <summary>The first game's writer wants the file it writes over to be there: the game's own, or the save's the
        /// steps start from (only its LEV.ARK - the steps ask for nothing else of a save).</summary>
        private static void fSaveLayoutPrepare(UWGameData pOData, string psScratch, string psFrom)
        {
            Directory.CreateDirectory(psScratch);

            if (pOData.Profile.Game != UWGame.Uw2)
                File.Copy(Path.Combine(psFrom ?? pOData.DataPath, "LEV.ARK"), Path.Combine(psScratch, "LEV.ARK"));
        }

        private static bool fSaveLayoutWrite(UWGameSession pOSession, string psScratch, string psLabel)
        {
            if (pOSession.Game.Game == UWGame.Uw2)
            {
                string lsError = UWSaveCodec.Save(pOSession, psScratch, new UWSaveCodecUw2(0,
                    (UWGameProfileUw2.NewGameTileX << 8) + 0x80, (UWGameProfileUw2.NewGameTileY << 8) + 0x80, 0, 0, true, true), "save layout");

                if (lsError == null)
                    return true;

                Check.Fail(psLabel + " through UWSaveCodecUw2", lsError);

                return false;
            }

            if (UWSaveCodec.SaveWorld(pOSession, psScratch))
                return true;

            Check.Fail(psLabel + " through SaveWorld", "refused");

            return false;
        }

        private static bool fSaveLayoutNote(UWSessionWorld pOWorld, int piPage, string psText, int piX, int piY)
        {
            List<UWLevel.MapNote> lONotes = piPage >= 0 ? pOWorld.GetMapNotes(piPage) : null;

            if (lONotes == null)
                return false;

            lONotes.Add(new UWLevel.MapNote { Text = psText, X = piX, Y = piY });

            return true;
        }

        /// <summary>A first automap for the first level that has none, with a few tiles marked; false when every level
        /// has one.</summary>
        private static bool fSaveLayoutAutomap(UWSessionWorld pOWorld, ref string psUsed)
        {
            for (int liLevel = 0; liLevel < pOWorld.Levels.Count; liLevel++)
            {
                UWLevel lOLevel = pOWorld.Levels[liLevel];

                if (lOLevel == null || lOLevel.AutomapTiles != null)
                    continue;

                lOLevel.EnsureAutomap();

                for (int liMark = 0; liMark < 8; liMark++)
                    lOLevel.AutomapTiles[((liMark * 521) + 77 + liLevel) & 0xFFF] = (byte)(0x10 + liMark);

                psUsed += ", a first automap of level " + (liLevel + 1);

                return true;
            }

            return false;
        }

        /// <summary>The notes of every page and a hash of every automap, as the session holds them.</summary>
        private static string fSaveLayoutState(UWGameSession pOSession)
        {
            StringBuilder lOText = new StringBuilder();
            UWSessionWorld lOWorld = pOSession.World;

            for (int liPage = 0; liPage < pOSession.Game.LevArk.MapNoteLevelCount; liPage++)
            {
                List<UWLevel.MapNote> lONotes = lOWorld.GetMapNotes(liPage);

                if (lONotes == null || lONotes.Count == 0)
                    continue;

                lOText.Append("page ").Append(liPage + 1).Append(':');

                foreach (UWLevel.MapNote lONote in lONotes)
                    lOText.Append(' ').Append(lONote.X).Append('/').Append(lONote.Y).Append(" '").Append(lONote.Text).Append('\'');

                lOText.Append("; ");
            }

            for (int liLevel = 0; liLevel < lOWorld.Levels.Count; liLevel++)
            {
                if (lOWorld.Levels[liLevel] != null && lOWorld.Levels[liLevel].AutomapTiles != null)
                    lOText.Append("automap ").Append(liLevel + 1).Append(' ')
                        .Append(fSaveBytesHash(lOWorld.Levels[liLevel].AutomapTiles).Substring(0, 8)).Append("; ");
            }

            return lOText.ToString();
        }

        /// <summary>
        /// What a written LEV.ARK looks like: its length and hash, its blocks in the order they lie in the file, one hash
        /// over the blocks before the automaps (the maps, the first game's animation lists, the textures) in the order of
        /// their numbers, and every automap and note block by itself (the second game's with flags, stored length and
        /// room).
        /// </summary>
        private static void fSaveLayoutRecord(string psGame, string psKey, byte[] pyArk, SortedDictionary<string, string> pONow)
        {
            bool lbUw2 = psGame == "uw2";
            UWArk lOArk = lbUw2 ? UWArk.Read(pyArk, UWArk.LayoutEnum.Uw2) : null;
            int liCount = pyArk[0] | (pyArk[1] << 8);
            int liFirstOther = lbUw2 ? UWLevArkFile.Uw2AutomapFirstBlock : UWLevArkFile.Uw1AutomapFirstBlock;
            uint[] luStarts = new uint[liCount];
            List<int> lOOrder = new List<int>();

            for (int liBlock = 0; liBlock < liCount; liBlock++)
            {
                luStarts[liBlock] = BitConverter.ToUInt32(pyArk, (lbUw2 ? 6 : 2) + (4 * liBlock));

                if (luStarts[liBlock] != 0)
                    lOOrder.Add(liBlock);
            }

            lOOrder.Sort((piOne, piOther) => luStarts[piOne] != luStarts[piOther] ? luStarts[piOne].CompareTo(luStarts[piOther]) : piOne.CompareTo(piOther));

            // The first game's file names only where a block starts: it ends where the next one starts.
            byte[][] lyBlocks = new byte[liCount][];

            for (int liAt = 0; liAt < lOOrder.Count; liAt++)
            {
                int liBlock = lOOrder[liAt];

                if (lbUw2)
                {
                    lyBlocks[liBlock] = lOArk.ReadBlock(liBlock);

                    continue;
                }

                long liEnd = liAt + 1 < lOOrder.Count ? luStarts[lOOrder[liAt + 1]] : pyArk.Length;

                lyBlocks[liBlock] = new byte[liEnd - luStarts[liBlock]];
                Array.Copy(pyArk, luStarts[liBlock], lyBlocks[liBlock], 0, lyBlocks[liBlock].Length);
            }

            using (MemoryStream lOMaps = new MemoryStream())
            {
                for (int liBlock = 0; liBlock < liCount && liBlock < liFirstOther; liBlock++)
                {
                    if (lyBlocks[liBlock] != null)
                        lOMaps.Write(lyBlocks[liBlock], 0, lyBlocks[liBlock].Length);
                }

                pONow[psKey + ": maps"] = lOMaps.Length + " bytes " + fSaveBytesHash(lOMaps.ToArray());
            }

            for (int liBlock = liFirstOther; liBlock < liCount; liBlock++)
            {
                if (lyBlocks[liBlock] == null)
                    continue;

                pONow[string.Format("{0}: block {1:000}", psKey, liBlock)] = lyBlocks[liBlock].Length + " bytes " + fSaveBytesHash(lyBlocks[liBlock])
                    + (lbUw2 ? string.Format(", flags {0}, stored {1}, room {2}", lOArk.FlagsOf(liBlock), lOArk.StoredLength(liBlock), lOArk.RoomOf(liBlock)) : string.Empty);
            }

            pONow[psKey + ": file"] = pyArk.Length + " bytes " + fSaveBytesHash(pyArk);
            pONow[psKey + ": order"] = fSaveLayoutRuns(lOOrder);
        }

        /// <summary>Two long texts that must be the same: passed with a count of two marks in them, failed with both in
        /// full.</summary>
        private static void fSaveLayoutSame(string psName, string psActual, string psExpected, string psMark, string psMarks,
            string psOther, string psOthers)
        {
            if (psActual != psExpected)
            {
                Check.Str(psName, psActual, psExpected);

                return;
            }

            Check.Pass(psName, fSaveLayoutCount(psActual, psMark) + " " + psMarks + ", " + fSaveLayoutCount(psActual, psOther) + " " + psOthers);
        }

        private static int fSaveLayoutCount(string psText, string psMark)
        {
            int liCount = 0;

            for (int liAt = psText.IndexOf(psMark, StringComparison.Ordinal); liAt >= 0; liAt = psText.IndexOf(psMark, liAt + 1, StringComparison.Ordinal))
                liCount++;

            return liCount;
        }

        /// <summary>A list of numbers with its rising runs drawn together: 0-26 36 27 29.</summary>
        private static string fSaveLayoutRuns(List<int> pONumbers)
        {
            StringBuilder lOText = new StringBuilder();

            for (int liAt = 0; liAt < pONumbers.Count; liAt++)
            {
                int liEnd = liAt;

                while (liEnd + 1 < pONumbers.Count && pONumbers[liEnd + 1] == pONumbers[liEnd] + 1)
                    liEnd++;

                if (lOText.Length > 0)
                    lOText.Append(' ');

                lOText.Append(pONumbers[liAt]);

                if (liEnd > liAt)
                    lOText.Append('-').Append(pONumbers[liEnd]);

                liAt = liEnd;
            }

            return lOText.ToString();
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
        /// The scene on two levels (fSaveLayoutPlay), saved and read back, from the game's data or from the save psFrom.
        /// Every thing put down has its number at once and the writer leaves it alone (slots at creation, cleanup plan 2
        /// phase D2 step W13c). pONow: where the pins go, null for a run that only reads back.
        /// </summary>
        private static void fSaveLayoutObjects(string psGame, DataImport pOData, string psScratch,
            SortedDictionary<string, string> pONow, string psFrom)
        {
            UWGameSession lOSession = psFrom == null ? pOData.Session : UWSaveCodec.Load(pOData.GameData, psFrom);
            UWLevArkFile lOFile = lOSession.Game.LevArk;
            string lsWhat = psGame + (psFrom != null ? " " + Path.GetFileName(psFrom) : string.Empty);
            List<int> lOThere = new List<int>();

            for (int liLevel = 0; liLevel < lOSession.World.Levels.Count; liLevel++)
            {
                if (lOSession.World.Levels[liLevel] != null && lOSession.World.Levels[liLevel].TileData != null)
                    lOThere.Add(liLevel);
            }

            if (lOThere.Count < 2)
            {
                Check.Fail("save layout: " + lsWhat + " objects", "fewer than two levels");

                return;
            }

            // The first level there is and the fifth.
            List<SaveLayoutLevel> lOEdited = new List<SaveLayoutLevel>();

            foreach (int liLevel in new[] { lOThere[0], lOThere[Math.Min(4, lOThere.Count - 1)] })
            {
                SaveLayoutLevel lOOne = fSaveLayoutPlay(lsWhat, pOData, lOSession.World.Levels[liLevel], liLevel);

                if (lOOne == null)
                    return;

                lOEdited.Add(lOOne);
            }

            // THE NUMBERS BEFORE SAVING: with the slots at creation every thing has its own from the moment it was put
            // down, and the writer must leave it alone.
            List<string> lOBefore = new List<string>();

            foreach (SaveLayoutLevel lOOne in lOEdited)
                lOBefore.Add(fSaveLayoutNumbers(lOOne));

            fSaveLayoutPrepare(pOData.GameData, psScratch, psFrom);

            if (!fSaveLayoutWrite(lOSession, psScratch, "save layout: " + lsWhat + " objects"))
                return;

            byte[] lyArk = File.ReadAllBytes(Path.Combine(psScratch, "LEV.ARK"));
            UWGameSession lOAgain = UWSaveCodec.Load(pOData.GameData, psScratch);

            if (pONow != null)
                fSaveLayoutRecord(psGame, psGame + " objects", lyArk, pONow);

            for (int liAt = 0; liAt < lOEdited.Count; liAt++)
            {
                SaveLayoutLevel lOOne = lOEdited[liAt];
                string lsKey = string.Format("{0} objects level {1:00}", psGame, lOOne.LevelIndex + 1);
                string lsNumbers = fSaveLayoutNumbers(lOOne);

                Check.Bool("save layout: " + lsWhat + " level " + (lOOne.LevelIndex + 1) + ", every thing put down had its number at once, a static slot",
                    lOOne.Made.TrueForAll(lOMade => lOMade.Key.StartsWith("the first")
                        || UWLevArkLayout.IsStaticSlot(lOOne.NumbersWhenMade[lOMade.Value])), true);
                Check.Str("save layout: " + lsWhat + " level " + (lOOne.LevelIndex + 1) + ", ... and the writer left the numbers as they were",
                    lsNumbers, lOBefore[liAt]);

                if (pONow != null)
                {
                    pONow[lsKey + ": numbers"] = lsNumbers;
                    pONow[lsKey + ": map block"] = fSaveBytesHash(fSaveLayoutBlock(psGame, lyArk, lOFile.MapBlock(lOOne.LevelIndex)));

                    if (lOFile.AnimationBlock(lOOne.LevelIndex) >= 0)
                        pONow[lsKey + ": animation block"] = fSaveBytesHash(fSaveLayoutBlock(psGame, lyArk, lOFile.AnimationBlock(lOOne.LevelIndex)));
                }

                // READ BACK: the touched tiles hold the same things with the same numbers in the same order.
                fSaveLayoutSame("save layout: " + lsWhat + " level " + (lOOne.LevelIndex + 1) + " read back, the touched tiles' things and their numbers",
                    fSaveLayoutTiles(lOAgain.World.Levels[lOOne.LevelIndex], lOOne.Tiles), fSaveLayoutTiles(lOOne.Level, lOOne.Tiles),
                    "#", "things", ":", "tiles");
            }
        }

        /// <summary>The numbers line of one level: the one taken away and every thing made, by name.</summary>
        private static string fSaveLayoutNumbers(SaveLayoutLevel pOOne)
        {
            StringBuilder lONumbers = new StringBuilder("the one taken away was " + pOOne.OldNumber);

            foreach (KeyValuePair<string, UWObject> lOMade in pOOne.Made)
                lONumbers.Append(", ").Append(lOMade.Key).Append(' ').Append(pOOne.Level.Masterlist.IndexOf(lOMade.Value));

            return lONumbers.ToString();
        }

        /// <summary>One block of a written file; the first game's map and animation blocks have their fixed lengths.</summary>
        private static byte[] fSaveLayoutBlock(string psGame, byte[] pyArk, int piBlock)
        {
            if (psGame == "uw2")
                return UWArk.Read(pyArk, UWArk.LayoutEnum.Uw2).ReadBlock(piBlock);

            uint luStart = BitConverter.ToUInt32(pyArk, 2 + (4 * piBlock));
            byte[] lyBlock = new byte[piBlock < UWLevArkFile.Uw1LevelCount ? UWLevArkFile.Uw1.BlockSize : UWAnimationOverlay.BlockLength];

            Array.Copy(pyArk, luStart, lyBlock, 0, lyBlock.Length);

            return lyBlock;
        }

        /// <summary>
        /// A little play on one level, through the world's own doors (ReserveSlot and Place as a thing put down takes
        /// them, Remove as a thing picked up does): the first lying thing goes; three weapons are put down on open tiles
        /// three quarters, one eighth and one half through the level (not the tiles' order); the first of them goes again;
        /// a fourth is put down a quarter through; a sack with two things in it joins the second one's tile; an animated
        /// thing is made at the head of the third one's tile.
        /// </summary>
        private static SaveLayoutLevel fSaveLayoutPlay(string psGame, DataImport pOData, UWLevel pOPlayed, int piLevel)
        {
            SaveLayoutLevel lOOne = new SaveLayoutLevel { LevelIndex = piLevel, Level = pOPlayed };
            UWLevel lOLevel = lOOne.Level;
            UWWorldEdit lOEdit = new UWWorldEdit(new UWTileQueries(lOLevel, pOData));
            List<int> lOOpen = new List<int>();
            UWObject lOOld = null;

            for (int liTile = 0; liTile < lOLevel.TileData.Length; liTile++)
            {
                UWTile lOTile = lOLevel.TileData[liTile];

                if (lOTile == null)
                    continue;

                if (lOTile.TileType == UWTile.TileTypeEnum.open)
                    lOOpen.Add(liTile);

                if (lOOld != null || lOTile.ObjectsInTile == null)
                    continue;

                foreach (UWObject lOAt in lOTile.ObjectsInTile)
                {
                    if (lOAt != null && !(lOAt is UWNpc) && lOAt.ID > 0 && lOAt.ID < UWObjectIds.FirstContainer)
                    {
                        lOOld = lOAt;
                        lOOne.Tiles.Add(liTile);

                        break;
                    }
                }
            }

            string lsLabel = "save layout: " + psGame + " level " + (piLevel + 1);

            if (lOOld == null || lOOpen.Count < 16)
            {
                Check.Fail(lsLabel, "no lying thing or too few open tiles");

                return null;
            }

            lOOne.OldNumber = lOLevel.Masterlist.IndexOf(lOOld);

            int liCount = lOOpen.Count;
            int liFar = lOOpen[liCount * 3 / 4];
            int liNear = lOOpen[liCount / 8];
            int liMiddle = lOOpen[liCount / 2];
            int liQuarter = lOOpen[liCount / 4];

            lOOne.Tiles.AddRange(new[] { liFar, liNear, liMiddle, liQuarter });

            bool lbGone = lOEdit.Remove(lOOld);
            UWObject lOFirst = fSaveLayoutPut(lOEdit, pOData, 1, liFar, UWWorldEdit.Arrival.PutDown);
            UWObject lOSecond = fSaveLayoutPut(lOEdit, pOData, 2, liNear, UWWorldEdit.Arrival.PutDown);
            UWObject lOThird = fSaveLayoutPut(lOEdit, pOData, 3, liMiddle, UWWorldEdit.Arrival.PutDown);

            lbGone &= lOFirst != null && lOEdit.Remove(lOFirst);

            UWObject lOFourth = fSaveLayoutPut(lOEdit, pOData, 4, liQuarter, UWWorldEdit.Arrival.PutDown);
            UWObject lOSack = UWObjectFactory.Create(UWObjectIds.FirstContainer, pOData.CommonObjectProperties);

            lOSack.HasQuantity = false;
            lOSack.Quantity = 0;
            lOSack.EnsureContentsLoaded(lOLevel.Masterlist);
            lOSack.Contents.Add(UWObjectFactory.Create(5, pOData.CommonObjectProperties));
            lOSack.Contents.Add(UWObjectFactory.Create(6, pOData.CommonObjectProperties));

            bool lbSack = fSaveLayoutPut(lOEdit, lOLevel, lOSack, liNear, UWWorldEdit.Arrival.PutDown);
            UWObject lOAnimated = fSaveLayoutPut(lOEdit, pOData, UWObjectIds.SilverTree, liMiddle, UWWorldEdit.Arrival.Created);

            if (!lbGone || lOSecond == null || lOThird == null || lOFourth == null || !lbSack || lOAnimated == null)
            {
                Check.Fail(lsLabel, "a thing was not taken away or not placed");

                return null;
            }

            lOOne.Made.Add(new KeyValuePair<string, UWObject>("second", lOSecond));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("third", lOThird));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("fourth", lOFourth));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("sack", lOSack));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("in it", lOSack.Contents[0]));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("and", lOSack.Contents[1]));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("animated", lOAnimated));
            lOOne.Made.Add(new KeyValuePair<string, UWObject>("the first, gone again,", lOFirst));

            foreach (KeyValuePair<string, UWObject> lOMade in lOOne.Made)
                lOOne.NumbersWhenMade[lOMade.Value] = lOLevel.Masterlist.IndexOf(lOMade.Value);

            return lOOne;
        }

        private static UWObject fSaveLayoutPut(UWWorldEdit pOEdit, DataImport pOData, int piObjectId, int piTile, UWWorldEdit.Arrival peArrival)
        {
            UWObject lOObject = UWObjectFactory.Create(piObjectId, pOData.CommonObjectProperties);

            return fSaveLayoutPut(pOEdit, pOEdit.Level, lOObject, piTile, peArrival) ? lOObject : null;
        }

        private static bool fSaveLayoutPut(UWWorldEdit pOEdit, UWLevel pOLevel, UWObject pOObject, int piTile, UWWorldEdit.Arrival peArrival)
        {
            int liTileX = piTile % UWWorldScale.TilesPerAxis;
            int liTileY = piTile / UWWorldScale.TilesPerAxis;

            return pOEdit.ReserveSlot(pOObject)
                && pOEdit.Place(pOObject, liTileX, liTileY, 3, 4, pOLevel.TileData[piTile].FloorHeight / 2, false, peArrival) == UWWorldEdit.PlaceResult.Placed;
        }

        /// <summary>The things of some tiles in their lists' order, each with its id and its number, a container's
        /// contents behind it.</summary>
        private static string fSaveLayoutTiles(UWLevel pOLevel, List<int> pOTiles)
        {
            StringBuilder lOText = new StringBuilder();

            foreach (int liTile in pOTiles)
            {
                lOText.Append(liTile % UWWorldScale.TilesPerAxis).Append('/').Append(liTile / UWWorldScale.TilesPerAxis).Append(':');

                foreach (UWObject lOAt in pOLevel.TileData[liTile].ObjectsInTile)
                {
                    lOText.Append(' ').Append(lOAt.ID).Append('#').Append(pOLevel.Masterlist.IndexOf(lOAt));

                    if (lOAt.ID != UWObjectIds.FirstContainer)
                        continue;

                    lOAt.EnsureContentsLoaded(pOLevel.Masterlist);
                    lOText.Append('(');

                    foreach (UWObject lOInside in lOAt.Contents)
                        lOText.Append(' ').Append(lOInside.ID).Append('#').Append(pOLevel.Masterlist.IndexOf(lOInside));

                    lOText.Append(" )");
                }

                lOText.Append("; ");
            }

            return lOText.ToString();
        }
    }
}
