using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cleanup step 2.9 (2026-10-14): UWSaveCodec, the game on disk. Every save game loads into a
    /// session and saves out of it unchanged - LEV.ARK (with the active-list repair the round trip
    /// expects), PLAYER.DAT, BGLOBALS.DAT and DESC byte for byte - through the whole slot write the
    /// game uses, into a scratch folder (the save games themselves are only read). Two sessions
    /// loaded from the same folder share no object. A new character saves, loads back and saves
    /// again identically, and the slot it was saved into becomes its save game.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSaveCodec(CheckContext pOContext)
        {
            Check.Group("Save codec (UWSaveCodec: load -> save byte identity, a new character's save and reload)");

            UWGameData lOData = pOContext.Data.GameData;
            string lsScratchRoot = Path.Combine(Path.GetTempPath(), "uwselfcheck-savecodec");

            try
            {
                if (Directory.Exists(lsScratchRoot))
                    Directory.Delete(lsScratchRoot, true);

                Directory.CreateDirectory(lsScratchRoot);

                fCheckCodecWorldOnly(lOData, lsScratchRoot);

                int liSaves = 0;

                if (!string.IsNullOrEmpty(pOContext.SavesPath) && Directory.Exists(pOContext.SavesPath))
                {
                    List<string> lsFolders = new List<string>(Directory.GetDirectories(pOContext.SavesPath));

                    lsFolders.Sort(StringComparer.Ordinal);

                    foreach (string lsSave in lsFolders)
                    {
                        if (!File.Exists(Path.Combine(lsSave, "LEV.ARK")) || !File.Exists(Path.Combine(lsSave, "PLAYER.DAT")))
                            continue;

                        liSaves++;
                        fCheckCodecSlot(lOData, lsSave, Path.Combine(lsScratchRoot, Path.GetFileName(lsSave)));
                        fCheckCodecFullState(pOContext.Data, lsSave, Path.Combine(lsScratchRoot, Path.GetFileName(lsSave) + "-full"));
                    }
                }

                if (liSaves == 0)
                    Check.Pass("save codec: saves", "none given (--saves <folder> checks every SAVE* in it)");

                fCheckCodecNewCharacter(lOData, lsScratchRoot);
            }
            finally
            {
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

        /// <summary>The data folder's world: loaded fresh and written over a copy of its LEV.ARK.</summary>
        private static void fCheckCodecWorldOnly(UWGameData pOData, string psScratchRoot)
        {
            UWGameSession lOSession = UWSaveCodec.Load(pOData, null);
            string lsScratch = Path.Combine(psScratchRoot, "DATA");

            Check.Bool("save codec: DATA loads a fresh world", !lOSession.World.IsSavegame && lOSession.World.Levels != null
                && lOSession.World.Levels.Count == UWLevArkFile.Uw1.LevelCount, true);
            Check.Bool("save codec: a fresh world is not saved without a folder", UWSaveCodec.SaveWorld(lOSession), false);

            Directory.CreateDirectory(lsScratch);
            File.Copy(Path.Combine(pOData.DataPath, "LEV.ARK"), Path.Combine(lsScratch, "LEV.ARK"));

            Check.Bool("save codec: DATA LEV.ARK through SaveWorld", UWSaveCodec.SaveWorld(lOSession, lsScratch), true);
            fExpectSameArk("save codec: DATA LEV.ARK", Path.Combine(lsScratch, "LEV.ARK"), Path.Combine(pOData.DataPath, "LEV.ARK"));
        }

        /// <summary>One save game through Load and the whole slot write into a scratch folder.</summary>
        private static void fCheckCodecSlot(UWGameData pOData, string psSave, string psScratch)
        {
            string lsName = Path.GetFileName(psSave);
            UWGameSession lOSession = UWSaveCodec.Load(pOData, psSave);
            UWGameSession lOTwin = UWSaveCodec.Load(pOData, psSave);
            List<string> lsShared = new List<string>();

            fCollectShared(lOSession, lOTwin, "session", lsShared, 0);
            Check.Bool("save codec: " + lsName + " loaded twice shares no object (" + string.Join(", ", lsShared) + ")",
                lsShared.Count == 0, true);

            UWPlayerData lOPlayer = lOSession.Player;

            Check.Bool("save codec: " + lsName + " loads as a save game", lOSession.World.IsSavegame && lOPlayer != null && lOPlayer.IsLoaded, true);

            if (lOPlayer == null || !lOPlayer.IsLoaded)
                return;

            string lsDescFile = Path.Combine(psSave, "DESC");
            byte[] lyDesc = File.Exists(lsDescFile) ? File.ReadAllBytes(lsDescFile) : new byte[0];
            // Read as the game reads it (UWSavegameSlots.GetName): a byte per character, so a name
            // saved with umlauts (their Latin-1 bytes, translation wave 2) is written back as it was;
            // ASCII would have made them question marks.
            System.Text.StringBuilder lODescription = new System.Text.StringBuilder();

            foreach (byte lyByte in lyDesc)
                lODescription.Append((char)lyByte);

            string lsDescription = lODescription.ToString();

            // The position as the file holds it: the snapshot's z is the raw word at 0x58 (the
            // host writes the motion core's z there), while UWPlayerData.ZPosition is that word
            // shifted down by three. No save's moment: everything else stays as the record holds it, as loaded.
            string lsError = UWSaveCodec.Save(lOSession, psScratch, new UWSaveCodecUw1(new UWSavegameStore.Snapshot
            {
                LevelIndex = lOPlayer.DungeonLevel - 1,
                PositionX = lOPlayer.PositionX,
                PositionY = lOPlayer.PositionY,
                PositionZ = UWBinary.Read16OrZero(lOPlayer.PlainBytes, 0x58),
                Heading = lOPlayer.Heading
            }), lsDescription);

            Check.Bool("save codec: " + lsName + " saves into a scratch slot" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

            if (lsError != null)
                return;

            // One save codec C3 (D98 (a)): the saved slot becomes the loaded save, in both games (until then the first game
            // stayed on the loaded one).
            Check.Bool("save codec: " + lsName + " makes the scratch slot the loaded save game", lOSession.World.SavegamePath == psScratch, true);

            // Object 1 of the player's level is the character a second time, from the PLAYER.DAT
            // just written (as the original keeps them); saves of older builds of ours held a
            // stale copy there, so the expectation takes the player's record for it.
            fExpectSameArk("save codec: " + lsName + " LEV.ARK", Path.Combine(psScratch, "LEV.ARK"), Path.Combine(psSave, "LEV.ARK"),
                lOPlayer.DungeonLevel - 1, UWPlayerData.GetLevelPlayerSlot(psSave));
            fExpectSameFile("save codec: " + lsName + " PLAYER.DAT",
                UWPlayerData.Decrypt(File.ReadAllBytes(Path.Combine(psScratch, "PLAYER.DAT"))),
                UWPlayerData.Decrypt(File.ReadAllBytes(Path.Combine(psSave, "PLAYER.DAT"))));

            if (File.Exists(Path.Combine(psSave, "BGLOBALS.DAT")))
                fExpectSameFile("save codec: " + lsName + " BGLOBALS.DAT",
                    File.ReadAllBytes(Path.Combine(psScratch, "BGLOBALS.DAT")), File.ReadAllBytes(Path.Combine(psSave, "BGLOBALS.DAT")));

            if (lyDesc.Length <= UWSavegameStore.MaxDescriptionLength)
                fExpectSameFile("save codec: " + lsName + " DESC", File.ReadAllBytes(Path.Combine(psScratch, "DESC")), lyDesc);
        }

        /// <summary>
        /// THE FIRST GAME'S SAVE WITH THE WHOLE STATE (cleanup plan 2 phase E step E11a-0, 2026-12-05): a save game loaded,
        /// the session's objects seeded from it as the game seeds them (the vitals, the inventory, the quests, variables
        /// and story flags, the shelf, the swim counter, the sound options, the kin alarm), the very gather the game saves
        /// with (the save's moment into the session's record, UWSavedStateUw1.WriteMoment, since E11a-5; the gathered
        /// SavedState until then) and the slot write - and the decrypted PLAYER.DAT is the loaded one byte for byte.
        /// The net under E11a: until this step only a save without the state (the place alone) was pinned. Bytes the
        /// writer cannot give back as they were are listed by offset.
        /// </summary>
        private static void fCheckCodecFullState(DataImport pOData, string psSave, string psScratch)
        {
            string lsName = Path.GetFileName(psSave);
            UWGameSession lOBefore = UWGameSession.Current;
            UWGameSession lOSession = UWSaveCodec.Load(pOData.GameData, psSave);
            UWPlayerData lOPlayer = lOSession.Player;

            if (lOPlayer == null || !lOPlayer.IsLoaded)
                return;

            try
            {
                UWGameSession.MakeCurrent(lOSession);

                // THE FIRST GAME'S RECORD IN THE STORE (step E11a-1): the bytes the save was read from, the character the
                // session's, and nothing the second game's rules would read.
                UWPlayerStore lOStore = lOSession.PlayerState.Record;
                byte[] lyFile = File.ReadAllBytes(Path.Combine(psSave, "PLAYER.DAT"));
                UWPlayerFile lORead = UWPlayerFile.Read(lyFile, UWGame.Uw1);

                Check.Bool("player store: " + lsName + " holds the first game's record as the file has it, its workspace too",
                    lOStore.File != null && lOStore.File.Game == UWGame.Uw1 && lORead != null
                    && fSameBytes(lOStore.File.Record, lORead.Record, out _) && fSameBytes(lOStore.File.Workspace, lORead.Workspace, out _)
                    && lOStore.File.CountWord == lORead.CountWord, true);
                Check.Bool("player store: " + lsName + " - the character is the session's, no second-game record",
                    ReferenceEquals(lOStore.Character, lOPlayer) && lOStore.FileUw2 == null && UWPlayerStore.CurrentFileUw2 == null, true);

                lOSession.SeedFrom(lOPlayer);

                UWPlayerVitals lOVitals = new UWPlayerVitals(new FakeVitalsHost());

                lOVitals.Initialise(pOData, UWPlayerVitals.StartValues.Default, lOPlayer);

                int liLevel = lOPlayer.DungeonLevel - 1;
                UWLevel lOLevel = liLevel >= 0 && liLevel < lOSession.World.Levels.Count ? lOSession.World.Levels[liLevel] : null;
                UWInventoryModel lOInventory = new UWInventoryModel(() => pOData, () => lOLevel);

                lOInventory.LoadFromPlayerData(lOPlayer);

                UWRuneShelfModel lOShelf = new UWRuneShelfModel();

                lOShelf.Load(lOPlayer);

                // The alarm on a critter clock at 0: its age against the game clock comes back as the save's time.
                lOSession.CritterAlarm.RestoreFrom(lOPlayer, 0, 0);

                UWSavedStateUw1.Moment lOMoment = new UWSavedStateUw1.Moment
                {
                    Vitals = lOVitals,
                    Inventory = lOInventory,
                    Properties = pOData.CommonObjectProperties,
                    Scene = new UWSavedStateUw1.SceneParts
                    {
                        Shelf = lOShelf.Selected,
                        SwimCounter = lOPlayer.SwimCounter,
                        SoundEnabled = lOPlayer.SoundEnabled,
                        MusicEnabled = lOPlayer.MusicEnabled,
                        CritterClock = 0
                    }
                };

                string lsError = UWSaveCodec.Save(lOSession, psScratch, new UWSaveCodecUw1(new UWSavegameStore.Snapshot
                {
                    LevelIndex = liLevel,
                    PositionX = lOPlayer.PositionX,
                    PositionY = lOPlayer.PositionY,
                    PositionZ = UWBinary.Read16OrZero(lOPlayer.PlainBytes, 0x58),
                    Heading = lOPlayer.Heading,
                    Moment = lOMoment
                }), "full state");

                Check.Bool("save codec: " + lsName + " saves with the whole state" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

                if (lsError != null)
                    return;

                byte[] lyWritten = UWPlayerData.Decrypt(File.ReadAllBytes(Path.Combine(psScratch, "PLAYER.DAT")));
                byte[] lyLoaded = UWPlayerData.Decrypt(File.ReadAllBytes(Path.Combine(psSave, "PLAYER.DAT")));
                string lsOff = fListDifferences(lyWritten, lyLoaded);

                if (lsOff == null)
                    Check.Pass("save codec: " + lsName + " PLAYER.DAT with the whole state", lyLoaded.Length + " bytes identical");
                else
                    Check.Fail("save codec: " + lsName + " PLAYER.DAT with the whole state", lsOff);

                // ONE VITALS WRITER, ONE TAKE (step E11a-4, D25): the vitals the save gave, written into its record, leave every
                // byte as the file has it (the same places as the save's gather); the take finds nothing to take; a change
                // either way goes across.
                byte[] lyRecordFile = new byte[lOStore.File.Record.Length];

                Array.Copy(lyLoaded, lyRecordFile, lyRecordFile.Length);
                UWPlayerRecordVitals.Write(lOStore.File, lOVitals);

                string lsVitalsOff = fListDifferences(lOStore.File.Record, lyRecordFile);
                bool lbHitPoints = lOStore.File.Workspace[UWPlayerRecordUw1.WorkspaceHitPointsOffset] == lyLoaded[0xDC];

                if (lsVitalsOff == null && lbHitPoints)
                    Check.Pass("player store: " + lsName + " - the vitals written into the record leave it as the file has it", "0x" + lyRecordFile.Length.ToString("X") + " bytes and the player object's hit points");
                else
                    Check.Fail("player store: " + lsName + " - the vitals written into the record leave it as the file has it", (lsVitalsOff ?? "") + (lbHitPoints ? "" : " hit points 0xDC"));

                bool lbNothing = !UWPlayerRecordVitals.Take(lOStore.File, lOVitals, out _);
                int liHungerBefore = lOVitals.Hunger;

                lOVitals.ApplyConversationValues((liHungerBefore + 7) & 0xFF, lOVitals.CurrentHP, lOVitals.CurrentMana, lOVitals.Poison);
                UWPlayerRecordVitals.Write(lOStore.File, lOVitals);

                bool lbWritten = lOStore.File.Record[UWPlayerRecordUw1.HungerOffset] == lOVitals.Hunger;
                int liPoisonTo = (lOVitals.Poison + 3) & 0xF;

                UWPlayerRecordUw1.WritePoison(lOStore.File.Record, liPoisonTo);

                bool lbTaken = UWPlayerRecordVitals.Take(lOStore.File, lOVitals, out _) && lOVitals.Poison == liPoisonTo;

                Check.Bool("player store: " + lsName + " - the take finds nothing at first, a hunger written goes in, a poison written comes back",
                    lbNothing && lbWritten && lbTaken, true);

                // THE DRAWN WEAPON IS THE RECORD'S BIT (phase E step E5e): bit 1 of byte 0x5F, beside the poison, which stays.
                byte lyPoisonByte = lOStore.File.Record[UWPlayerRecordUw1.PoisonOffset];

                lOStore.WriteWeaponDrawn(true);

                bool lbDrawn = lOStore.IsWeaponDrawn && lOStore.File.Record[UWPlayerRecordUw1.PoisonOffset] == (lyPoisonByte | 2)
                    && UWPlayerRecordUw1.Poison(lOStore.File.Record) == liPoisonTo;

                lOStore.WriteWeaponDrawn(false);

                Check.Bool("player store: " + lsName + " - the drawn weapon is bit 1 of byte 0x5F, the poison kept",
                    lbDrawn && !lOStore.IsWeaponDrawn && lOStore.File.Record[UWPlayerRecordUw1.PoisonOffset] == (lyPoisonByte & ~2), true);

                // WHAT PLAY CHANGES ON THE CHARACTER IS THE LIVE RECORD'S (step E11a-2): the rune bag, the incense counter, and
                // the load's limit read there.
                UWPlayerData lOLive = lOStore.CharacterUw1;
                int liMissing = -1;

                for (int liRune = 0; liRune < UWPlayerRecord.RuneCount && liMissing < 0; liRune++)
                {
                    if (!lOLive.HasRune((UWPlayerData.Rune)liRune))
                        liMissing = liRune;
                }

                bool lbLearnt = liMissing < 0 || (lOLive.TryLearnRuneStone(UWPlayerData.FirstRuneObjectId + liMissing)
                    && UWPlayerRecord.HasRune(lOStore.File, liMissing) && lOLive.HasRune((UWPlayerData.Rune)liMissing));
                int liIncense = lOLive.IncenseCounter;

                lOLive.IncenseCounter = (liIncense + 1) & 3;

                Check.Bool("player store: " + lsName + " - a rune learnt and the incense counted go into the record, the limit read there",
                    lbLearnt && (lOStore.File.Record[0x61] & 3) == ((liIncense + 1) & 3)
                    && lOLive.MaxWeight == UWPlayerRecord.MaxWeight(lOStore.File) && lOLive.MaxWeight == UWBinary.Read16OrZero(lyLoaded, 0x4C), true);

                lOLive.ClearRunes();
                Check.Bool("player store: " + lsName + " - Armageddon empties the record's bag",
                    lOStore.File.Record[UWPlayerRecord.RuneBagOffset] == 0 && lOStore.File.Record[UWPlayerRecord.RuneBagOffset + 1] == 0
                    && lOStore.File.Record[UWPlayerRecord.RuneBagOffset + 2] == 0 && !lOLive.HasRune(UWPlayerData.Rune.An), true);

                // THE WORLD STATE IS THE LIVE RECORD'S (step E11a-3, D24 a): the quest flags, the variables and the story's
                // flags read the save's bytes and write into the record, the swim counter's place is 0xB9.
                byte[] lyRecord = lOStore.File.Record;
                bool lbReads = UWGameFlags.MoonstoneLevel == (lyLoaded[0x5E] & 0xF) && UWGameFlags.SilverTreeLevel == lyLoaded[0x5E] >> 4
                    && UWGameFlags.OrbDestroyed == ((lyLoaded[0x60] & 0x20) != 0) && UWGameFlags.OrbManaBackup == lyLoaded[0xB0]
                    && UWGameFlags.GaramonBuried == ((lyLoaded[0x62] & 8) != 0);

                for (int liAt = 0; liAt < UWPlayerData.QuestFlagCount; liAt++)
                    lbReads &= UWQuestFlags.Get(liAt) == lOPlayer.GetQuestFlag(liAt);

                for (int liAt = 0; liAt < UWPlayerData.GameVariableCount; liAt++)
                    lbReads &= UWGameVariables.Get(liAt) == (lyLoaded[0x70 + liAt] & UWGameVariables.ValueMask);

                Check.Bool("player store: " + lsName + " - the quest flags, variables and story flags read the record", lbReads, true);

                UWQuestFlags.Set(5, 2);
                UWQuestFlags.Set(33, 7);
                UWQuestFlags.Set(UWPlayerData.DreamQuestFlag, 0x123);
                UWGameVariables.Set(10, 0x47);
                UWGameFlags.OrbDestroyed = !UWGameFlags.OrbDestroyed;
                UWGameFlags.MoonstoneLevel = 4;

                Check.Bool("player store: " + lsName + " - a quest flag, a variable and a story flag set go into the record",
                    (lyRecord[0x65] & 0x20) != 0 && UWQuestFlags.Get(5) == 1 && lyRecord[0x6A] == 7 && UWBinary.ReadU16(lyRecord, 0x6E) == 0x123
                    && lyRecord[0x7A] == 7 && UWGameVariables.Get(10) == 7
                    && ((lyRecord[0x60] & 0x20) != 0) != ((lyLoaded[0x60] & 0x20) != 0) && (lyRecord[0x5E] & 0xF) == 4
                    && UWQuestFlags.All.ContainsKey(5) && UWGameVariables.All[10] == 7, true);

                UWQuestFlags.Set(5, 0);
                Check.Bool("player store: " + lsName + " - a quest flag cleared clears its bit; the swim counter's place is 0xB9",
                    (lyRecord[0x65] & 0x20) == 0 && UWQuestFlags.Get(5) == 0 && UWPlayerRecord.SwimCountOffset(lOStore.File) == 0xB9, true);
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>Every offset where two files differ, as "0xOFF written/loaded" (null when equal), the lengths first if
        /// they differ.</summary>
        private static string fListDifferences(byte[] pyWritten, byte[] pyLoaded)
        {
            List<string> lsOff = new List<string>();

            if (pyWritten.Length != pyLoaded.Length)
                lsOff.Add("length " + pyWritten.Length + "/" + pyLoaded.Length);

            for (int liAt = 0; liAt < Math.Min(pyWritten.Length, pyLoaded.Length); liAt++)
            {
                if (pyWritten[liAt] != pyLoaded[liAt])
                    lsOff.Add(string.Format("0x{0:X3} {1:X2}/{2:X2}", liAt, pyWritten[liAt], pyLoaded[liAt]));
            }

            return lsOff.Count == 0 ? null : string.Join(", ", lsOff);
        }

        /// <summary>A new character: saved (the slot becomes its save game), loaded back, saved again.</summary>
        private static void fCheckCodecNewCharacter(UWGameData pOData, string psScratchRoot)
        {
            UWGameSession lOSession = UWSaveCodec.Load(pOData, null);
            UWPlayerData lONew = UWPlayerData.FromPlain(UWPlayerData.BuildNewCharacter(new UWPlayerData.NewCharacter { Name = "Codec" }));
            string lsFirst = Path.Combine(psScratchRoot, "NEW1");
            string lsSecond = Path.Combine(psScratchRoot, "NEW2");

            lOSession.ReplacePlayer(lONew);
            Check.Bool("player store: a new character's record and character are the store's",
                lOSession.PlayerState.Record.File != null && lOSession.PlayerState.Record.File.Name == "Codec"
                && ReferenceEquals(lOSession.PlayerState.Record.Character, lONew)
                && lOSession.PlayerState.Record.ReadCharacter().Name == "Codec", true);

            UWSavegameStore.Snapshot lOSnapshot = new UWSavegameStore.Snapshot
            {
                LevelIndex = lONew.DungeonLevel - 1,
                PositionX = lONew.PositionX,
                PositionY = lONew.PositionY,
                PositionZ = UWBinary.Read16OrZero(lONew.PlainBytes, 0x58),
                Heading = lONew.Heading
            };

            string lsError = UWSaveCodec.Save(lOSession, lsFirst, new UWSaveCodecUw1(lOSnapshot), "codec");

            Check.Bool("save codec: a new character saves" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

            if (lsError != null)
                return;

            Check.Bool("save codec: the slot becomes the new character's save game", lOSession.World.SavegamePath == lsFirst, true);

            UWGameSession lOLoaded = UWSaveCodec.Load(pOData, lsFirst);

            Check.Str("save codec: the new character loads back", lOLoaded.Player != null ? lOLoaded.Player.Name : "-", "Codec");

            lsError = UWSaveCodec.Save(lOLoaded, lsSecond, new UWSaveCodecUw1(lOSnapshot), "codec");
            Check.Bool("save codec: ... and saves again" + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

            if (lsError != null)
                return;

            foreach (string lsFile in new[] { "LEV.ARK", "BGLOBALS.DAT", "DESC" })
                fExpectSameFile("save codec: a new character's " + lsFile + " after save, load, save",
                    File.ReadAllBytes(Path.Combine(lsSecond, lsFile)), File.ReadAllBytes(Path.Combine(lsFirst, lsFile)));

            // The key DOS writes, the name's first letter xor 0xAA (UWPlayerData.KeyFor, since 2026-10-29):
            // "Codec" gives 0x43 ^ 0xAA, both for the new game's first save and for a save of a loaded one.
            Check.Str("save codec: PLAYER.DAT keyed by the name as DOS does (first save, later save)",
                File.ReadAllBytes(Path.Combine(lsFirst, "PLAYER.DAT"))[0].ToString("X2") + " " + File.ReadAllBytes(Path.Combine(lsSecond, "PLAYER.DAT"))[0].ToString("X2"),
                "E9 E9");

            fExpectSameFile("save codec: a new character's PLAYER.DAT after save, load, save",
                UWPlayerData.Decrypt(File.ReadAllBytes(Path.Combine(lsSecond, "PLAYER.DAT"))),
                UWPlayerData.Decrypt(File.ReadAllBytes(Path.Combine(lsFirst, "PLAYER.DAT"))));

            // One save codec C3 (D98 (a)): a save into another slot makes that slot the loaded save (until then the first
            // game stayed on the loaded one).
            Check.Bool("save codec: uw1 a save into another slot makes it the loaded save", lOLoaded.World.SavegamePath == lsSecond, true);

            ExpectSaveBackups("uw1", lsSecond, new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT" }, piStep =>
            {
                UWSavegameStore.Snapshot lOMoved = lOSnapshot;

                lOMoved.PositionX += 0x10 * piStep;

                return UWSaveCodec.Save(lOLoaded, lsSecond, new UWSaveCodecUw1(lOMoved), "codec");
            });
        }

        /// <summary>
        /// THE .BAK COPIES (one save codec C3, D97 (b), 2026-12-15): psSlot holds one save and no .bak (it was empty before);
        /// pfSave(1) saves into it again a step further on, so each of psFiles gets a .bak of the first save's file; pfSave(2)
        /// a step further still leaves the .bak as it was (once, before the first write). Until C3 only the first game made
        /// them, never BGLOBALS.DAT when saving into its own slot.
        /// </summary>
        public static void ExpectSaveBackups(string psGame, string psSlot, string[] psFiles, Func<int, string> pfSave)
        {
            List<string> lsEarly = new List<string>();
            Dictionary<string, byte[]> lOFirst = new Dictionary<string, byte[]>();

            foreach (string lsFile in psFiles)
            {
                if (File.Exists(Path.Combine(psSlot, lsFile + ".bak")))
                    lsEarly.Add(lsFile);

                lOFirst[lsFile] = File.Exists(Path.Combine(psSlot, lsFile)) ? File.ReadAllBytes(Path.Combine(psSlot, lsFile)) : null;
            }

            Check.Str("save codec: " + psGame + " no .bak after a save into an empty slot", string.Join(", ", lsEarly), "");

            for (int liStep = 1; liStep <= 2; liStep++)
            {
                string lsError = pfSave(liStep);

                Check.Bool("save codec: " + psGame + " saves into the same slot, step " + liStep + (lsError != null ? " (" + lsError + ")" : ""), lsError == null, true);

                if (lsError != null)
                    return;

                foreach (string lsFile in psFiles)
                {
                    string lsBackup = Path.Combine(psSlot, lsFile + ".bak");

                    fExpectSameFile("save codec: " + psGame + " " + lsFile + ".bak holds the first save's file, step " + liStep,
                        File.Exists(lsBackup) ? File.ReadAllBytes(lsBackup) : null, lOFirst[lsFile]);
                }
            }

            Check.Bool("save codec: " + psGame + " PLAYER.DAT itself moved on", lOFirst["PLAYER.DAT"] != null
                && !fSameBytes(File.ReadAllBytes(Path.Combine(psSlot, "PLAYER.DAT")), lOFirst["PLAYER.DAT"], out int _), true);
        }

        /// <summary>A written LEV.ARK against the one it came from, with the active lists repaired
        /// as the round trip expects (see fRepairActiveList) and, when given, object 1 of the
        /// player's level replaced by the player's record.</summary>
        private static void fExpectSameArk(string psName, string psWritten, string psSource,
            int piPlayerLevel = -1, byte[] pyPlayerSlot = null)
        {
            byte[] lyExpected = File.ReadAllBytes(psSource);
            int liCount = lyExpected[0] | (lyExpected[1] << 8);

            for (int liLevel = 0; liLevel < 9 && liLevel < liCount; liLevel++)
            {
                uint luOffset = BitConverter.ToUInt32(lyExpected, 2 + (liLevel * 4));

                if (luOffset != 0 && luOffset + UWLevArkFile.Uw1.BlockSize <= lyExpected.Length)
                {
                    fRepairActiveList(lyExpected, (int)luOffset);
                    fTidyLeakedCopies(lyExpected, (int)luOffset);

                    if (liLevel == piPlayerLevel && pyPlayerSlot != null && pyPlayerSlot.Length == UWLevArkLayout.MobileRecordSize)
                        Array.Copy(pyPlayerSlot, 0, lyExpected, (int)luOffset + UWLevArkLayout.PlayerSlotOffset, pyPlayerSlot.Length);
                }
            }

            fExpectSameFile(psName, File.ReadAllBytes(psWritten), lyExpected);
        }

        private static void fExpectSameFile(string psName, byte[] pyWritten, byte[] pyExpected)
        {
            int liFirst = -1;

            if (pyWritten != null && pyExpected != null && fSameBytes(pyWritten, pyExpected, out liFirst))
                Check.Pass(psName, pyExpected.Length + " bytes identical");
            else
                Check.Fail(psName, pyWritten == null || pyExpected == null ? "missing"
                    : fDescribeDifference(pyWritten, pyExpected, liFirst));
        }
    }
}
