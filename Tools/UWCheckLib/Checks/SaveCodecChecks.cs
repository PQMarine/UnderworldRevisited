using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWSaveCodec, the game on disk. Every save game loads into a
    /// session and saves out of it unchanged - LEV.ARK (with the active-list repair the round trip
    /// expects), PLAYER.DAT, BGLOBALS.DAT and DESC byte for byte - through the whole slot write the
    /// game uses, into a scratch folder (the save games themselves are only read). Two sessions
    /// loaded from the same folder share no object. A new character saves, loads back and saves
    /// again identically, and the slot it was saved into becomes its save game.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSaveCodec(CheckContext context)
        {
            Check.Group("Save codec (UWSaveCodec: load -> save byte identity, a new character's save and reload)");

            UWGameData data = context.Data.GameData;
            string scratchRoot = Path.Combine(Path.GetTempPath(), "uwselfcheck-savecodec");

            try
            {
                if (Directory.Exists(scratchRoot))
                    Directory.Delete(scratchRoot, true);

                Directory.CreateDirectory(scratchRoot);

                CheckCodecWorldOnly(data, scratchRoot);

                int saves = 0;

                if (!string.IsNullOrEmpty(context.SavesPath) && Directory.Exists(context.SavesPath))
                {
                    List<string> folders = new List<string>(Directory.GetDirectories(context.SavesPath));

                    folders.Sort(StringComparer.Ordinal);

                    foreach (string save in folders)
                    {
                        if (!File.Exists(Path.Combine(save, "LEV.ARK")) || !File.Exists(Path.Combine(save, "PLAYER.DAT")))
                            continue;

                        saves++;
                        CheckCodecSlot(data, save, Path.Combine(scratchRoot, Path.GetFileName(save)));
                        CheckCodecFullState(context.Data, save, Path.Combine(scratchRoot, Path.GetFileName(save) + "-full"));
                    }
                }

                if (saves == 0)
                    Check.Pass("save codec: saves", "none given (--saves <folder> checks every SAVE* in it)");

                CheckCodecNewCharacter(data, scratchRoot);
            }
            finally
            {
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

        /// <summary>The data folder's world: loaded fresh and written over a copy of its LEV.ARK.</summary>
        private static void CheckCodecWorldOnly(UWGameData data, string scratchRoot)
        {
            UWGameSession session = UWSaveCodec.Load(data, null);
            string scratch = Path.Combine(scratchRoot, "DATA");

            Check.Bool("save codec: DATA loads a fresh world", !session.World.IsSavegame && session.World.Levels != null
                && session.World.Levels.Count == UWLevArkFile.Uw1.LevelCount, true);
            Check.Bool("save codec: a fresh world is not saved without a folder", session.SaveCodec.SaveWorld(), false);

            Directory.CreateDirectory(scratch);
            File.Copy(Path.Combine(data.DataPath, "LEV.ARK"), Path.Combine(scratch, "LEV.ARK"));

            Check.Bool("save codec: DATA LEV.ARK through SaveWorld", session.SaveCodec.SaveWorld(scratch), true);
            ExpectSameArk("save codec: DATA LEV.ARK", Path.Combine(scratch, "LEV.ARK"), Path.Combine(data.DataPath, "LEV.ARK"));
        }

        /// <summary>One save game through Load and the whole slot write into a scratch folder.</summary>
        private static void CheckCodecSlot(UWGameData data, string save, string scratch)
        {
            string name = Path.GetFileName(save);
            UWGameSession session = UWSaveCodec.Load(data, save);
            UWGameSession twin = UWSaveCodec.Load(data, save);
            List<string> shared = new List<string>();

            CollectShared(session, twin, "session", shared, 0);
            Check.Bool("save codec: " + name + " loaded twice shares no object (" + string.Join(", ", shared) + ")",
                shared.Count == 0, true);

            UWPlayerRecordUw1 player = session.PlayerState.Record.FileUw1;

            Check.Bool("save codec: " + name + " loads as a save game", session.World.IsSavegame && player != null, true);

            if (player == null)
                return;

            string descFile = Path.Combine(save, "DESC");
            byte[] desc = File.Exists(descFile) ? File.ReadAllBytes(descFile) : new byte[0];
            // Read as the game reads it (UWSavegameSlots.GetName): a byte per character, so a name
            // saved with umlauts (their Latin-1 bytes) is written back as it was;
            // ASCII would have made them question marks.
            System.Text.StringBuilder descriptionBuilder = new System.Text.StringBuilder();

            foreach (byte letter in desc)
                descriptionBuilder.Append((char)letter);

            string description = descriptionBuilder.ToString();

            // The position as the file holds it. Everything else stays as the record holds it, as loaded.
            string error = session.SaveCodec.Save(scratch, new UWSaveCodecUw1(new UWSavegameStore.Snapshot
            {
                LevelIndex = player.Level - 1,
                PositionX = player.PositionX,
                PositionY = player.PositionY,
                PositionZ = player.ZPosition,
                Heading = player.Heading,
                SoundEnabled = player.SoundOn,
                MusicEnabled = player.MusicOn
            }), description);

            Check.Bool("save codec: " + name + " saves into a scratch slot" + (error != null ? " (" + error + ")" : ""), error == null, true);

            if (error != null)
                return;

            // The saved slot becomes the loaded save, in both games.
            Check.Bool("save codec: " + name + " makes the scratch slot the loaded save game", session.World.SavegamePath == scratch, true);

            // Object 1 of the player's level is the character a second time, from the PLAYER.DAT
            // just written (as the original keeps them); saves of older builds of ours held a
            // stale copy there, so the expectation takes the player's record for it.
            ExpectSameArk("save codec: " + name + " LEV.ARK", Path.Combine(scratch, "LEV.ARK"), Path.Combine(save, "LEV.ARK"),
                player.Level - 1, UWPlayerRecordUw1.Load(save).LevelPlayerSlot());
            ExpectSameFile("save codec: " + name + " PLAYER.DAT",
                UWPlayerRecordUw1.Read(File.ReadAllBytes(Path.Combine(scratch, "PLAYER.DAT"))).ToPlain(),
                UWPlayerRecordUw1.Read(File.ReadAllBytes(Path.Combine(save, "PLAYER.DAT"))).ToPlain());

            if (File.Exists(Path.Combine(save, "BGLOBALS.DAT")))
                ExpectSameFile("save codec: " + name + " BGLOBALS.DAT",
                    File.ReadAllBytes(Path.Combine(scratch, "BGLOBALS.DAT")), File.ReadAllBytes(Path.Combine(save, "BGLOBALS.DAT")));

            if (desc.Length <= UWSavegameStore.MaxDescriptionLength)
                ExpectSameFile("save codec: " + name + " DESC", File.ReadAllBytes(Path.Combine(scratch, "DESC")), desc);
        }

        /// <summary>
        /// THE FIRST GAME'S SAVE WITH THE WHOLE STATE: a save game loaded,
        /// the session's objects seeded from it as the game seeds them (the vitals, the inventory, the quests, variables
        /// and story flags, the shelf, the swim counter, the sound options, the kin alarm), the very gather the game saves
        /// with (the running game's player and inventory) and the slot write - and the
        /// decrypted PLAYER.DAT is the loaded one byte for byte. Bytes the
        /// writer cannot give back as they were are listed by offset.
        /// </summary>
        private void CheckCodecFullState(DataImport data, string save, string scratch)
        {
            string name = Path.GetFileName(save);
            UWGameSession before = Session;
            UWGameSession session = UWSaveCodec.Load(data.GameData, save);
            UWPlayerRecordUw1 player = session.PlayerState.Record.FileUw1;

            if (player == null)
                return;

            try
            {
                Session = session;

                // THE FIRST GAME'S RECORD IN THE STORE: the bytes the save was read from, and nothing the second game's rules would read.
                UWPlayerStore store = session.PlayerState.Record;
                byte[] file = File.ReadAllBytes(Path.Combine(save, "PLAYER.DAT"));
                UWPlayerFile read = UWPlayerFile.Read(file, UWGame.Uw1);

                Check.Bool("player store: " + name + " holds the first game's record as the file has it, its workspace too",
                    store.File != null && store.File.Game == UWGame.Uw1 && read != null
                    && SameBytes(store.File.Record, read.Record, out _) && SameBytes(store.File.Workspace, read.Workspace, out _)
                    && store.File.CountWord == read.CountWord, true);
                Check.Bool("player store: " + name + " - no second-game record",
                    store.FileUw2 == null, true);

                int levelIndex = player.Level - 1;
                UWLevel level = levelIndex >= 0 && levelIndex < session.World.Levels.Count ? session.World.Levels[levelIndex] : null;
                UWPlayerVitals vitals = session.PlayerState.BeginFirstGame(data);
                UWInventoryModel inventory = session.PlayerState.MakeInventory(() => data, () => level);

                vitals.Initialise(UWPlayerVitals.StartValues.Default, player);

                UWInventoryWorkspace workspace = UWInventoryWorkspace.Read(player);

                inventory.LoadFromSlots(player.IsLeftHanded, workspace.Equipment, workspace.Backpack, player.Weight);

                session.PlayerState.RuneShelf.Load(player);

                // The alarm on a critter clock at 0: its age against the game clock comes back as the save's time.
                session.CritterAlarm.RestoreFrom(player, 0, 0);

                string error = session.SaveCodec.Save(scratch, new UWSaveCodecUw1(new UWSavegameStore.Snapshot
                {
                    LevelIndex = levelIndex,
                    PositionX = player.PositionX,
                    PositionY = player.PositionY,
                    PositionZ = player.ZPosition,
                    Heading = player.Heading,
                    SoundEnabled = player.SoundOn,
                    MusicEnabled = player.MusicOn
                }), "full state");

                Check.Bool("save codec: " + name + " saves with the whole state" + (error != null ? " (" + error + ")" : ""), error == null, true);

                if (error != null)
                    return;

                byte[] written = UWPlayerRecordUw1.Read(File.ReadAllBytes(Path.Combine(scratch, "PLAYER.DAT"))).ToPlain();
                byte[] loaded = UWPlayerRecordUw1.Read(File.ReadAllBytes(Path.Combine(save, "PLAYER.DAT"))).ToPlain();
                string off = ListDifferences(written, loaded);

                if (off == null)
                    Check.Pass("save codec: " + name + " PLAYER.DAT with the whole state", loaded.Length + " bytes identical");
                else
                    Check.Fail("save codec: " + name + " PLAYER.DAT with the whole state", off);

                // THE VITALS RUN ON THE RECORD: taking it up leaves every byte as the file has it, and a change either way is
                // the other's.
                byte[] recordFile = new byte[store.File.Record.Length];

                Array.Copy(loaded, recordFile, recordFile.Length);

                string vitalsOff = ListDifferences(store.File.Record, recordFile);
                bool hitPoints = store.File.Workspace[UWPlayerRecordUw1.WorkspaceHitPointsOffset] == loaded[0xDC];

                if (vitalsOff == null && hitPoints)
                    Check.Pass("player store: " + name + " - the vitals on the record leave it as the file has it", "0x" + recordFile.Length.ToString("X") + " bytes and the player object's hit points");
                else
                    Check.Fail("player store: " + name + " - the vitals on the record leave it as the file has it", (vitalsOff ?? "") + (hitPoints ? "" : " hit points 0xDC"));

                int hungerBefore = vitals.Needs.Hunger;

                vitals.ApplyConversationValues((hungerBefore + 7) & 0xFF, vitals.CurrentHP, vitals.CurrentMana, vitals.Poison);

                bool hungerWritten = store.File.Record[UWPlayerRecordUw1.HungerOffset] == vitals.Needs.Hunger;
                int poisonTo = (vitals.Poison + 3) & 0xF;

                store.File.Poison = poisonTo;

                Check.Bool("player store: " + name + " - the vitals' hunger is the record's, the record's poison the vitals'",
                    hungerWritten && vitals.Poison == poisonTo, true);

                // THE DRAWN WEAPON IS THE RECORD'S BIT: bit 1 of byte 0x5F, beside the poison, which stays.
                byte poisonByte = store.File.Record[UWPlayerRecordUw1.PoisonOffset];

                store.WriteWeaponDrawn(true);

                bool drawn = store.IsWeaponDrawn && store.File.Record[UWPlayerRecordUw1.PoisonOffset] == (poisonByte | 2)
                    && store.File.Poison == poisonTo;

                store.WriteWeaponDrawn(false);

                Check.Bool("player store: " + name + " - the drawn weapon is bit 1 of byte 0x5F, the poison kept",
                    drawn && !store.IsWeaponDrawn && store.File.Record[UWPlayerRecordUw1.PoisonOffset] == (poisonByte & ~2), true);

                // WHAT PLAY CHANGES ON THE CHARACTER IS THE LIVE RECORD'S: the rune bag, the incense counter, and
                // the load's limit read there.
                UWPlayerRecordUw1 live = store.FileUw1;
                int missing = -1;

                for (int rune = 0; rune < UWPlayerFile.RuneCount && missing < 0; rune++)
                {
                    if (!live.HasRune((UWRune)rune))
                        missing = rune;
                }

                bool learnt = missing < 0 || (live.TryLearnRuneStone(UWPlayerFile.FirstRuneObjectId + missing)
                    && store.File.HasRune(missing) && live.HasRune((UWRune)missing));
                int incense = live.IncenseCounter;

                live.IncenseCounter = (incense + 1) & 3;

                Check.Bool("player store: " + name + " - a rune learnt and the incense counted go into the record, the limit read there",
                    learnt && (store.File.Record[0x61] & 3) == ((incense + 1) & 3)
                    && live.MaxWeight == store.File.MaxWeight && live.MaxWeight == UWBinary.Read16OrZero(loaded, 0x4C), true);

                live.ClearRuneBag();
                Check.Bool("player store: " + name + " - Armageddon empties the record's bag",
                    store.File.Record[UWPlayerFile.RuneBagOffset] == 0 && store.File.Record[UWPlayerFile.RuneBagOffset + 1] == 0
                    && store.File.Record[UWPlayerFile.RuneBagOffset + 2] == 0 && !live.HasRune(UWRune.An), true);

                // THE WORLD STATE IS THE LIVE RECORD'S (D24 a): the quest flags, the variables and the story's
                // flags read the save's bytes and write into the record, the swim counter's place is 0xB9.
                byte[] record = store.File.Record;
                UWPlayerRecordUw1 loadedRecord = UWPlayerRecordUw1.Load(save);
                bool reads = Session.Story.MoonstoneLevel == (loaded[0x5E] & 0xF) && Session.Story.SilverTreeLevel == loaded[0x5E] >> 4
                    && Session.Story.OrbDestroyed == ((loaded[0x60] & 0x20) != 0) && Session.Story.OrbManaBackup == loaded[0xB0]
                    && Session.Story.GaramonBuried == ((loaded[0x62] & 8) != 0);

                for (int at = 0; at < UWPlayerRecordUw1.QuestCount; at++)
                    reads &= Session.Quests.Get(at) == loadedRecord.GetQuest(at);

                for (int at = 0; at < UWPlayerRecordUw1.VariableCount; at++)
                    reads &= Session.Variables.Get(at) == (loaded[0x70 + at] & UWPlayerRecordUw1.VariableMask);

                Check.Bool("player store: " + name + " - the quest flags, variables and story flags read the record", reads, true);

                Session.Quests.Set(5, 2);
                Session.Quests.Set(33, 7);
                Session.Quests.Set(UWPlayerRecordUw1.DreamQuestFlag, 0x123);
                Session.Variables.Set(10, 0x47);
                Session.Story.OrbDestroyed = !Session.Story.OrbDestroyed;
                Session.Story.MoonstoneLevel = 4;

                Check.Bool("player store: " + name + " - a quest flag, a variable and a story flag set go into the record",
                    (record[0x65] & 0x20) != 0 && Session.Quests.Get(5) == 1 && record[0x6A] == 7 && UWBinary.ReadU16(record, 0x6E) == 0x123
                    && record[0x7A] == 7 && Session.Variables.Get(10) == 7
                    && ((record[0x60] & 0x20) != 0) != ((loaded[0x60] & 0x20) != 0) && (record[0x5E] & 0xF) == 4
                    && Session.Quests.All.ContainsKey(5) && Session.Variables.All[10] == 7, true);

                Session.Quests.Set(5, 0);
                Check.Bool("player store: " + name + " - a quest flag cleared clears its bit; the swim counter's place is 0xB9",
                    (record[0x65] & 0x20) == 0 && Session.Quests.Get(5) == 0 && store.File.SwimCountAt == 0xB9, true);
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>Every offset where two files differ, as "0xOFF written/loaded" (null when equal), the lengths first if
        /// they differ.</summary>
        private static string ListDifferences(byte[] written, byte[] loaded)
        {
            List<string> off = new List<string>();

            if (written.Length != loaded.Length)
                off.Add("length " + written.Length + "/" + loaded.Length);

            for (int at = 0; at < Math.Min(written.Length, loaded.Length); at++)
            {
                if (written[at] != loaded[at])
                    off.Add(string.Format("0x{0:X3} {1:X2}/{2:X2}", at, written[at], loaded[at]));
            }

            return off.Count == 0 ? null : string.Join(", ", off);
        }

        /// <summary>A new character: saved (the slot becomes its save game), loaded back, saved again.</summary>
        private void CheckCodecNewCharacter(UWGameData data, string scratchRoot)
        {
            UWGameSession session = UWSaveCodec.Load(data, null);
            UWPlayerRecordUw1 newPlayer = UWPlayerRecordUw1.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Codec" });
            string first = Path.Combine(scratchRoot, "NEW1");
            string second = Path.Combine(scratchRoot, "NEW2");

            session.PlayerState.Record.Replace(newPlayer, true);
            Check.Bool("player store: a new character's record is the store's",
                ReferenceEquals(session.PlayerState.Record.File, newPlayer) && session.PlayerState.Record.IsNewCharacter && newPlayer.Name == "Codec", true);

            UWSavegameStore.Snapshot snapshot = new UWSavegameStore.Snapshot
            {
                LevelIndex = newPlayer.Level - 1,
                PositionX = newPlayer.PositionX,
                PositionY = newPlayer.PositionY,
                PositionZ = newPlayer.ZPosition,
                Heading = newPlayer.Heading,
                SoundEnabled = true,
                MusicEnabled = true
            };

            string error = session.SaveCodec.Save(first, new UWSaveCodecUw1(snapshot), "codec");

            Check.Bool("save codec: a new character saves" + (error != null ? " (" + error + ")" : ""), error == null, true);

            if (error != null)
                return;

            Check.Bool("save codec: the slot becomes the new character's save game", session.World.SavegamePath == first, true);

            UWGameSession loaded = UWSaveCodec.Load(data, first);

            Check.Str("save codec: the new character loads back", loaded.PlayerState.Record.File?.Name ?? "-", "Codec");

            error = loaded.SaveCodec.Save(second, new UWSaveCodecUw1(snapshot), "codec");
            Check.Bool("save codec: ... and saves again" + (error != null ? " (" + error + ")" : ""), error == null, true);

            if (error != null)
                return;

            foreach (string file in new[] { "LEV.ARK", "BGLOBALS.DAT", "DESC" })
                ExpectSameFile("save codec: a new character's " + file + " after save, load, save",
                    File.ReadAllBytes(Path.Combine(second, file)), File.ReadAllBytes(Path.Combine(first, file)));

            // The key DOS writes, the name's first letter xor 0xAA (UWPlayerFile.KeyFromName):
            // "Codec" gives 0x43 ^ 0xAA, both for the new game's first save and for a save of a loaded one.
            Check.Str("save codec: PLAYER.DAT keyed by the name as DOS does (first save, later save)",
                File.ReadAllBytes(Path.Combine(first, "PLAYER.DAT"))[0].ToString("X2") + " " + File.ReadAllBytes(Path.Combine(second, "PLAYER.DAT"))[0].ToString("X2"),
                "E9 E9");

            ExpectSameFile("save codec: a new character's PLAYER.DAT after save, load, save",
                UWPlayerRecordUw1.Read(File.ReadAllBytes(Path.Combine(second, "PLAYER.DAT"))).ToPlain(),
                UWPlayerRecordUw1.Read(File.ReadAllBytes(Path.Combine(first, "PLAYER.DAT"))).ToPlain());

            // A save into another slot makes that slot the loaded save.
            Check.Bool("save codec: uw1 a save into another slot makes it the loaded save", loaded.World.SavegamePath == second, true);

            ExpectSaveBackups("uw1", second, new[] { "PLAYER.DAT", "LEV.ARK", "BGLOBALS.DAT" }, step =>
            {
                UWSavegameStore.Snapshot moved = snapshot;

                moved.PositionX += 0x10 * step;

                return loaded.SaveCodec.Save(second, new UWSaveCodecUw1(moved), "codec");
            });
        }

        /// <summary>
        /// THE .BAK COPIES: slot holds one save and no .bak (it was empty before);
        /// save(1) saves into it again a step further on, so each of files gets a .bak of the first save's file; save(2)
        /// a step further still leaves the .bak as it was (once, before the first write). Both games make them,
        /// BGLOBALS.DAT too when saving into its own slot.
        /// </summary>
        public static void ExpectSaveBackups(string game, string slot, string[] files, Func<int, string> save)
        {
            List<string> early = new List<string>();
            Dictionary<string, byte[]> first = new Dictionary<string, byte[]>();

            foreach (string file in files)
            {
                if (File.Exists(Path.Combine(slot, file + ".bak")))
                    early.Add(file);

                first[file] = File.Exists(Path.Combine(slot, file)) ? File.ReadAllBytes(Path.Combine(slot, file)) : null;
            }

            Check.Str("save codec: " + game + " no .bak after a save into an empty slot", string.Join(", ", early), "");

            for (int step = 1; step <= 2; step++)
            {
                string error = save(step);

                Check.Bool("save codec: " + game + " saves into the same slot, step " + step + (error != null ? " (" + error + ")" : ""), error == null, true);

                if (error != null)
                    return;

                foreach (string file in files)
                {
                    string backup = Path.Combine(slot, file + ".bak");

                    ExpectSameFile("save codec: " + game + " " + file + ".bak holds the first save's file, step " + step,
                        File.Exists(backup) ? File.ReadAllBytes(backup) : null, first[file]);
                }
            }

            Check.Bool("save codec: " + game + " PLAYER.DAT itself moved on", first["PLAYER.DAT"] != null
                && !SameBytes(File.ReadAllBytes(Path.Combine(slot, "PLAYER.DAT")), first["PLAYER.DAT"], out int _), true);
        }

        /// <summary>A written LEV.ARK against the one it came from, with the active lists repaired
        /// as the round trip expects (see RepairActiveList) and, when given, object 1 of the
        /// player's level replaced by the player's record.</summary>
        private static void ExpectSameArk(string name, string written, string source,
            int playerLevel = -1, byte[] playerSlot = null)
        {
            byte[] expected = File.ReadAllBytes(source);
            int count = expected[0] | (expected[1] << 8);

            for (int level = 0; level < 9 && level < count; level++)
            {
                uint offset = BitConverter.ToUInt32(expected, 2 + (level * 4));

                if (offset != 0 && offset + UWLevArkFile.Uw1.BlockSize <= expected.Length)
                {
                    RepairActiveList(expected, (int)offset);
                    TidyLeakedCopies(expected, (int)offset);

                    if (level == playerLevel && playerSlot != null && playerSlot.Length == UWLevArkLayout.MobileRecordSize)
                        Array.Copy(playerSlot, 0, expected, (int)offset + UWLevArkLayout.PlayerSlotOffset, playerSlot.Length);
                }
            }

            ExpectSameFile(name, File.ReadAllBytes(written), expected);
        }

        private static void ExpectSameFile(string name, byte[] written, byte[] expected)
        {
            int first = -1;

            if (written != null && expected != null && SameBytes(written, expected, out first))
                Check.Pass(name, expected.Length + " bytes identical");
            else
                Check.Fail(name, written == null || expected == null ? "missing"
                    : DescribeDifference(written, expected, first));
        }
    }
}
