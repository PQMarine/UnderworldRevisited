using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S WORLD IN A SESSION: UWSaveCodec loads the data folder's LEV.ARK - and each DOS save's
    /// (--uw2-saves) - into a session of the second profile, and each level is held to the block it came from, read apart
    /// from UWLevel: the tiles' textures against UWLevelBlock's indices and UWTextureMapUw2's numbers (walls and floors
    /// straight into the 64 entries, the ceiling entry 15), the objects in the tiles against a walk of the block's own
    /// chains, the free and active lists, the overlays and timers inside the block. The shipped file's 42 levels and its
    /// automaps and notes of levels 1, 74 and 79 (14, 51 and 30 notes) are Underworld Exhumed's measurements (docs/FORMATS.md
    /// "LEV.ARK"); where a new game starts is UWGameProfileUw2's (MAINMENU.C, player_setup).
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// EVERY CONVERSATION OF THE SECOND GAME RUNS (phase 3 step 7): each slot of CNV.ARK through
        /// UWConversationSession without a partner, the first answer each time, a limit of 200 answers:
        /// no machine error, and no built-in the game binds missing.
        /// </summary>
        private static void CheckUw2Conversations(CheckContext context)
        {
            Check.Group("The second game's conversations run");

            string dataPath = context.Uw2DataPath;

            if (dataPath == null)
            {
                Check.Pass("uw2 conversations", "no second game here: skipped");

                return;
            }

            DataImport data = new DataImport(dataPath, null, null, UWGameProfiles.Uw2);
            SortedSet<string> missing = new SortedSet<string>();
            SortedSet<string> errors = new SortedSet<string>();
            SortedSet<string> unbuilt = new SortedSet<string>();
            int run = 0;

            for (int slot = 1; slot < data.GameData.Conversations.SlotCount; slot++)
            {
                UWConversations.Conversation conversation = data.GameData.Conversations.GetConversation(slot);

                if (conversation == null || conversation.Code == null || conversation.Code.Length == 0)
                    continue;

                CollectCalled(conversation, unbuilt);

                UWConversationSession session = new UWConversationSession(data, null, slot, data.Session);

                run++;
                session.Advance();

                for (int answers = 0; answers < 200 && !session.IsFinished; answers++)
                {
                    if (session.IsAskingText)
                        session.SupplyText("yes");
                    else if (session.Choices.Count > 0)
                        session.Choose(1);
                    else
                        break;
                }

                if (session.Error != null)
                    errors.Add(slot + ": " + session.Error);

                foreach (string name in session.MissingFunctions)
                    missing.Add(name);

                session.Abort();
            }

            Check.Int("conversations: the slots with code", run, 102);
            Check.Str("conversations: built-ins missing on the first answers", string.Join(" ", missing), string.Empty);
            Check.Str("conversations: any built-in a CALLI reaches and nobody has", string.Join(" ", unbuilt), string.Empty);
            Check.Str("conversations: errors", string.Join(" | ", errors), string.Empty);
        }

        /// <summary>The machine's own built-ins, and what Converse imports but never binds (an unbound import
        /// does nothing, as CallUnknown answers it).</summary>
        private static readonly HashSet<string> s_machineFunctions = new HashSet<string>
        {
            "babl_menu", "babl_fmenu", "print", "babl_ask", "random", "say", "get_quest", "set_quest",
            "gronk_trigger", "add_event", "do_input_wait"
        };

        private static void CollectCalled(UWConversations.Conversation conversation, SortedSet<string> unbuilt)
        {
            Dictionary<int, string> names = new Dictionary<int, string>();

            foreach (UWConversations.Import import in conversation.Imports)
            {
                if (import.IsFunction)
                    names[import.IdOrAddress] = import.Name;
            }

            ushort[] code = conversation.Code;

            for (int at = 0; at < code.Length; at++)
            {
                int word = code[at];

                if (word > (int)UWConversationDisassembler.Opcode.OPNEG
                    || !UWConversationDisassembler.HasImmediateOperand((UWConversationDisassembler.Opcode)word) || at + 1 >= code.Length)
                    continue;

                int operand = code[++at];

                if (word == (int)UWConversationDisassembler.Opcode.CALLI && names.TryGetValue(operand, out string name)
                    && !s_machineFunctions.Contains(name) && !UWGameProfiles.Uw2.ConversationFunctions.Contains(name))
                    unbuilt.Add(name);
            }
        }

        /// <summary>TalkTo's refusals and the record's quests (uw2 conv/CONVERSE.C, conv/BABLHACK.C), worked by
        /// hand.</summary>
        private void CheckUw2TalkRules()
        {
            Check.Group("The second game's talk rules and quests");

            IUWConversationVariant variant = UWGameProfiles.Uw2.Conversation;

            Check.Str("talk: a thing", Talk(new UWObject(0x20), UWGameProfiles.Uw2), "NotACreature 0");
            Check.Str("talk: friendly", Talk(Talker(5, 2, 0, 0, false), UWGameProfiles.Uw2), "Talks 5");
            Check.Str("talk: whoami 0, the class's slot", Talk(Talker(0, 2, 0, 0, false), UWGameProfiles.Uw2), "Talks " + (0x100 + 5));
            Check.Str("talk: hostile", Talk(Talker(5, 0, 0, 0, false), UWGameProfiles.Uw2), "NoResponse 0");
            Check.Str("talk: hostile on goal 10", Talk(Talker(5, 0, 10, 0, false), UWGameProfiles.Uw2), "Talks 5");
            Check.Str("talk: fighting the player", Talk(Talker(5, 2, 5, 1, false), UWGameProfiles.Uw2), "NoResponse 0");
            Check.Str("talk: fighting another", Talk(Talker(5, 2, 5, 2, false), UWGameProfiles.Uw2), "Talks 5");
            Check.Str("talk: an ally fighting the player", Talk(Talker(5, 2, 5, 1, true), UWGameProfiles.Uw2), "Talks 5");
            Check.Str("talk: goal 15", Talk(Talker(5, 2, 15, 0, false), UWGameProfiles.Uw2), "NoResponse 0");
            Check.Str("talk: whoami 0xFF", Talk(Talker(0xFF, 2, 0, 0, false), UWGameProfiles.Uw2), "NoResponse 0");
            Check.Str("talk: whoami 0x8C hostile", Talk(Talker(0x8C, 0, 0, 0, false), UWGameProfiles.Uw2), "Talks 140");

            Check.Str("demand: the scores alone decide, an ally too", variant.DemandGivesIn(5, 5, true) + " " + variant.DemandGivesIn(6, 5, false), "False True");
            Check.Str("demand: giving in stops at attitude 1", variant.GivingInLowersAttitude(2) + " " + variant.GivingInLowersAttitude(1), "True False");

            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();

            file.SetQuest(6, 1);
            Check.Int("quest: a bit", file.GetQuest(6), 1);
            Check.Int("quest: in the second long, its bit 2", file.Record[UWPlayerRecordUw2.QuestsOffset + 4], 4);
            file.SetQuest(6, 0);
            Check.Int("quest: cleared", file.GetQuest(6), 0);
            file.SetQuest(133, 40);
            Check.Int("quest: a byte", file.GetQuest(133), 40);
            Check.Int("quest: the byte's place", file.Record[UWPlayerRecordUw2.QuestBytesOffset + 5], 40);
            file.Record[UWPlayerRecordUw2.QuestBytesF6Offset] = 8;
            Check.Int("quest: above 143 reads bF6", file.GetQuest(500), 8);

            file.SetNumbered(3, 0x1FF);
            Check.Int("variable: keeps a byte", file.GetNumbered(3), 0xFF);
            file.SetNumbered(0x100 + 7, 5);
            Check.Int("variable: a quest bit", file.GetQuest(7), 1);
            file.SetNumbered(0x190, 6);
            Check.Int("variable: an X clock", file.XClock(0), 6);
            Check.Int("variable: reads the X clock", file.GetNumbered(0x190), 6);

            file.SetXClock(0, 8);
            Check.Int("x_clock: clock 0 moves the game clock two steps", file.GameClock, 2 * UWPlayerRecordUw2.DayStepClock);

            CheckXClockReachesVitals();

            file.Record[UWPlayerRecordUw2.BodyByteOffset] = (3 << 2) | 2;
            Check.Int("head: female body 3", file.BodyPortrait, 8);
            Check.Str("name", file.Name, UWPlayerRecordUw2.NoSaveName);
        }

        /// <summary>
        /// x_clock 0 IN A CONVERSATION HANDS THE VITALS THE MOVED CLOCK AT ONCE: the session's player's vitals keep the clock
        /// and write it back, so the built-in gives them the record's; another x clock leaves the vitals' clock alone, and a
        /// session without vitals is no trouble.
        /// </summary>
        private void CheckXClockReachesVitals()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw2);
            UWPlayerVitals vitals = new UWPlayerVitals(null, Session);
            UWConversationFunctionTable.Entry entry;

            session.Start.NewCharacter(new UWNewCharacter(Session.Rules) { Name = "Selfcheck" });

            if (!UWGameProfiles.Uw2.ConversationFunctions.TryGet("x_clock", out entry))
            {
                Check.Bool("x_clock: bound in the second game", false, true);

                return;
            }

            UWConversationSession talk = new UWConversationSession(null, null, 1, session);
            int start = session.PlayerState.Record.FileUw2.GameClock;

            entry.Function(talk, new UWConversationFunctionTable.Call("x_clock", 0, new List<int> { 0, session.PlayerState.Record.FileUw2.XClock(0) + 1 }, null, null));
            Check.Str("x_clock: without vitals the record's clock moves a step, nothing else",
                (session.PlayerState.Record.FileUw2.GameClock - start) + "", UWPlayerRecordUw2.DayStepClock + "");

            session.PlayerState.TakeVitals(vitals, new UWArmourProtection.Status());
            vitals.Initialise(UWPlayerVitals.StartValues.Default, session.PlayerState.Record.FileUw2);

            entry.Function(talk, new UWConversationFunctionTable.Call("x_clock", 0, new List<int> { 0, session.PlayerState.Record.FileUw2.XClock(0) + 2 }, null, null));
            Check.Str("x_clock: clock 0 - the vitals' clock moves with the record's",
                (vitals.ClockValue - start) + " " + (session.PlayerState.Record.FileUw2.GameClock - start), (3 * UWPlayerRecordUw2.DayStepClock) + " " + (3 * UWPlayerRecordUw2.DayStepClock));

            entry.Function(talk, new UWConversationFunctionTable.Call("x_clock", 0, new List<int> { 5, 7 }, null, null));
            Check.Str("x_clock: another clock - the vitals' clock stays",
                (vitals.ClockValue - start) + " " + session.PlayerState.Record.FileUw2.XClock(5), (3 * UWPlayerRecordUw2.DayStepClock) + " 7");
        }

        private static UWNpc Talker(int who, int attitude, int goal, int target, bool ally)
        {
            return new UWNpc(0x45) { WhoAmI = (byte)who, Attitude = (byte)attitude, Goal = (byte)goal, GTarg = (byte)target, IsAlly = ally };
        }

        private static string Talk(UWObject obj, IUWGameProfile game)
        {
            UWTalkRules.AnswerEnum answer = new UWTalkRules(game).Answer(obj, null, false, out int slot);

            return answer + " " + slot;
        }

        private static void CheckUw2MapScraps(CheckContext context)
        {
            Check.Group("The second game's map scraps");

            string dataPath = context.Uw2DataPath;

            if (dataPath == null)
            {
                Check.Pass("uw2 map scraps", "no second game here: skipped");

                return;
            }

            UWGameData data = new UWGameData(dataPath, null, UWGameProfiles.Uw2);
            UWSessionWorld world = UWSaveCodec.Load(data, null).World;
            UWLevArkFile file = UWLevArkFile.Uw2;

            string scraps = string.Empty;

            foreach (UWLevel level in world.Levels.FindAll(l => l != null))
            {
                foreach (UWObject obj in level.Masterlist)
                {
                    if (obj != null && obj.ID == UWReadRulesUw2.BitOfAMap)
                        scraps += level.LevelNumber + ":" + obj.Quality + ":" + obj.Owner + ":" + obj.Quantity + (obj.HasQuantity ? " " : "! ");
                }
            }

            // Eight in the shipped file: the whole of level 25's, seven of level 51's, a section each.
            Check.Str("scraps: level, quality, level covered, link", scraps.Trim(),
                "25:8:25:767 49:3:51:520 49:3:51:528 49:3:51:516 49:3:51:513 49:3:51:576 49:3:51:514 49:3:51:544");

            int[] pages = { UWReadRulesUw2.ScrapFirstLevel + 3, UWReadRulesUw2.ScrapFirstLevel + 8 };
            int[] notes = { 51, 30 };

            for (int at = 0; at < pages.Length; at++)
            {
                byte[] map = world.Ark.ReadBlock(file.AutomapBlock(pages[at] - 1));
                System.Collections.Generic.List<UWLevel.MapNote> into = new System.Collections.Generic.List<UWLevel.MapNote>();

                UWAutomapStateUw2.CopyScrap(map, world.GetMapNotes(pages[at] - 1), 0xFF, 1, new byte[map.Length], into);
                Check.Str("scraps: page " + pages[at] + ", every section brings its map and all its notes", map.Length + " " + into.Count, "4096 " + notes[at]);
            }
        }

        private void CheckUw2World(CheckContext context)
        {
            Check.Group("The second game's world in a session (UW2 plan, phase 2 step 2)");

            string dataPath = context.Uw2DataPath;

            if (dataPath == null)
            {
                Check.Pass("uw2 world", "no second game here: skipped");

                return;
            }

            UWGameData data = new UWGameData(dataPath, null, UWGameProfiles.Uw2);
            UWGameSession session = UWSaveCodec.Load(data, null);
            UWSessionWorld world = session.World;

            Check.Str("world: the data folder's levels (80 places, 42 with a map block), the archive kept, no character yet",
                world.Levels.Count + " " + world.Levels.FindAll(l => l != null).Count + " " + (world.Ark != null) + " " + (session.PlayerState.Record.File == null),
                "80 42 True True");

            Check.Str("world: the data folder's levels, each held to its block (problems)", Uw2LevelProblems(world), string.Empty);

            int levelOne = 0;
            int all = 0;

            foreach (UWLevel level in world.Levels.FindAll(l => l != null))
            {
                foreach (UWTile tile in level.TileData)
                {
                    all += tile.ObjectsInTile.Count;
                    levelOne += level.LevelNumber == 1 ? tile.ObjectsInTile.Count : 0;
                }
            }

            Check.Str("world: the objects lying in the tiles, level 1 and all levels (as the chains walked above give them)", levelOne + " " + all, "507 8162");

            List<string> automapLevels = new List<string>();
            List<string> notedLevels = new List<string>();

            for (int levelIndex = 0; levelIndex < UWLevArkFile.Uw2LevelCount; levelIndex++)
            {
                UWLevel level = world.Levels[levelIndex];

                if (level != null && level.AutomapTiles != null)
                    automapLevels.Add((levelIndex + 1).ToString());

                if (world.GetMapNotes(levelIndex).Count > 0)
                    notedLevels.Add((levelIndex + 1) + ":" + world.GetMapNotes(levelIndex).Count);
            }

            Check.Str("world: the shipped automaps on built levels and the notes (level:count; UE: notes 14, 51, 30 on levels 1, 74, 79)",
                string.Join(" ", automapLevels) + " / " + string.Join(" ", notedLevels), "1 / 1:14 74:51 79:30");
            Check.Str("world: the automaps of levels 74 and 79, which have no map block, kept in the archive (blocks 233, 238)",
                world.Ark.ReadBlock(UWLevArkFile.Uw2.AutomapBlock(73)).Length + " " + world.Ark.ReadBlock(UWLevArkFile.Uw2.AutomapBlock(78)).Length
                + " " + (world.Levels[73] == null) + " " + (world.Levels[78] == null), "4096 4096 True True");

            UWLevel first = world.Levels[UWGameProfileUw2.NewGameLevel - 1];
            UWTile start = first.GetTile(UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY);

            int startIndex = UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis);
            UWLevelBlock startBlock = UWLevelBlock.Read(world.Ark.ReadBlock(0), UWLevArkFile.Uw2);

            Check.Str("world: a new game's start, level 1 tile 0x13/0x30 - open (type 1), its floor height as the block has it",
                (int)start.TileType + " " + (start.FloorHeight >> 4), "1 " + startBlock.FloorHeight(startIndex));

            CheckUw2WalkRules(data, world);
            CheckUw2Teleports(world);

            CheckUw2SaveRoundTrip(data, null, "DATA");

            if (context.Uw2SavesPath == null)
                return;

            foreach (string save in Directory.GetDirectories(context.Uw2SavesPath, "SAVE?"))
            {
                if (!File.Exists(Path.Combine(save, "LEV.ARK")))
                    continue;

                UWSessionWorld saved = UWSaveCodec.Load(data, save).World;
                int automaps = 0;
                int notes = 0;

                for (int levelIndex = 0; levelIndex < UWLevArkFile.Uw2LevelCount; levelIndex++)
                {
                    automaps += saved.Levels[levelIndex] != null && saved.Levels[levelIndex].AutomapTiles != null ? 1 : 0;
                    notes += saved.GetMapNotes(levelIndex).Count;
                }

                Check.Str("world: " + Path.GetFileName(save) + "'s levels, each held to its block (problems)", Uw2LevelProblems(saved), string.Empty);
                CheckUw2SaveRoundTrip(data, save, Path.GetFileName(save));
                CheckUw2Character(data, save);
                Check.Pass("world: " + Path.GetFileName(save) + "'s levels with a map block, automaps, notes",
                    saved.Levels.FindAll(l => l != null).Count + " " + automaps + " " + notes);
            }
        }

        /// <summary>
        /// WHAT THE SESSION SHOWS (phase 2 step 3): the level light (DL.DAT: level 1's byte 14 is a minimum
        /// of 4 where the tile's light bit is clear, none where it is set - load_dl, change_GrSq), the
        /// unlit levels 65 to 72 but 68 (process_grid), the door pictures after the 64 textures, and every
        /// creature of level 1 with a picture in its stored sequence from the front, found in its pages.
        /// </summary>
        private void CheckUw2WalkRules(UWGameData data, UWSessionWorld world)
        {
            UWDarknessUw2 dark = new UWDarknessUw2(File.ReadAllBytes(Path.Combine(data.DataPath, UWDarknessUw2.FileName)));

            Check.Str("session: level 1's light (bit clear, bit set), and level 2's (its byte, its two tiles)",
                dark.TileMinimum(0, false) + " " + dark.TileMinimum(0, true) + " / " + dark.Raw(1) + ": "
                + dark.TileMinimum(1, false) + " " + dark.TileMinimum(1, true),
                "4 -1 / " + dark.Raw(1) + ": " + ExpectedTileMinimum(dark.Raw(1), false) + " " + ExpectedTileMinimum(dark.Raw(1), true));
            Check.Str("session: the unlit levels among 64, 65, 68, 72, 73",
                UWDarknessUw2.IsUnlitLevel(64) + " " + UWDarknessUw2.IsUnlitLevel(65) + " " + UWDarknessUw2.IsUnlitLevel(68) + " "
                + UWDarknessUw2.IsUnlitLevel(72) + " " + UWDarknessUw2.IsUnlitLevel(73), "False True False True False");

            UWLevel first = world.Levels[0];
            UWTextureMapUw2 map = first.TextureMapUw2;
            bool doors = first.TextureInfos.Length == UWLevel.Uw2TextureInfoCount;

            for (int door = 0; doors && door < UWTextureMapUw2.DoorCount; door++)
                doors &= first.TextureInfos[UWTextureMapUw2.TextureCount + door] == map.Doors[door];

            Check.Bool("session: level 1's table holds its 64 textures and then its six door pictures", doors, true);

            // The translucent colours (the session's third test: pink shadows). The game's own tables
            // answer; the first game's give another answer for the same colour.
            bool uw1Before = _context.Data != null && _context.Data.GameData.TransparencyTables.TryGetFadeTable(0xFD, out _);
            UWGameSession kept = Session;
            Session = new UWGameSession(data, 1);
            bool shadow = data.TransparencyTables.TryGetFadeTable(0xFD, out UWTransparencyTables.FadeTable shadowTable);
            bool below = data.TransparencyTables.TryGetFadeTable(0xF8, out _);
            bool above = data.TransparencyTables.TryGetFadeTable(0xFE, out _);
            UWGame game = data.Profile.Game;
            bool lava = UWPaletteRotation.IsLavaIndex(game, 20) || UWPaletteRotation.IsWaterIndex(game, 50);

            // cycle_colors: 3 to 10 go up (3 shows 7 after one step, 8 shows 10), 0xE0 to 0xEF go down (0xE0 shows 0xE1, 0xE3
            // shows 0xE0), the first game's 20 and 50 stay, 0xF0 stays.
            string cycle = UWPaletteRotation.GetSourceIndex(game, 3, 1).ToString("X") + " " + UWPaletteRotation.GetSourceIndex(game, 8, 1).ToString("X") + " "
                + UWPaletteRotation.GetSourceIndex(game, 0xE0, 1).ToString("X") + " " + UWPaletteRotation.GetSourceIndex(game, 0xE3, 1).ToString("X") + " "
                + UWPaletteRotation.GetSourceIndex(game, 20, 1) + " " + UWPaletteRotation.GetSourceIndex(game, 50, 1) + " " + UWPaletteRotation.GetSourceIndex(game, 0xF0, 1).ToString("X");
            Session = kept;

            Check.Str("uw2 colour cycling: 3..7 and 8..10 up, 0xE0..0xEF down in fours, the first game's banks and 0xF0 still",
                cycle, "7 A E1 E0 20 50 F0");

            // make_noise (footsteps and strokes): the gap at a slow and a fast walk, the feet in turn on floor and on
            // slippery ice, a stroke on the 15th call only, nothing in the air.
            UWTerrainFacts second = UWGameProfiles.Uw2.Facts.Terrain;
            UWPlayerNoiseRules noise = new UWPlayerNoiseRules();
            string noiseText = UWPlayerNoiseRules.Gap(0x30) + " " + UWPlayerNoiseRules.Gap(0x400) + " "
                + noise.Call(second, false, false, false, 0, 0x100, 1000, false, out int volume) + "/" + volume + " "
                + noise.Call(second, false, false, false, 0, 0x100, 1000, false, out _) + " "
                + noise.Call(second, false, false, false, 0, 0x100, 2000, false, out _) + " "
                + noise.Call(second, false, false, false, 2, 0x100, 3000, false, out _).ToString("X") + " "
                + noise.Call(second, false, true, false, 0, 0x100, 9000, false, out _);
            int strokes = 0;
            int firstStroke = -1;

            // Into the water just after a footstep (its gap still running): the first stroke on the third call anyway.
            noise.Call(second, false, false, false, 0, 0x100, 19990, false, out _);

            for (int call = 1; call <= 30; call++)
            {
                if (noise.Call(second, true, false, false, 0, 0x100, 20000, false, out _) == UWPlayerNoiseRules.StrokeSound)
                {
                    strokes++;

                    if (firstStroke < 0)
                        firstStroke = call;
                }
            }

            Check.Str("uw2 footsteps: gaps 200 and 87, step 1 at -8, none inside the gap, step 2, slippery 1D, none in the air; in the water the first stroke on call 3, 2 strokes in 30 calls",
                noiseText + " " + firstStroke + " " + strokes, "200 87 1/-8 -1 2 1D -1 3 2");

            // The automap byte: a door over lava written by each game's order - the first game's
            // terrain low and kind high (0x61 on an open tile), the second game's the other way (0x91).
            first.EnsureAutomap();
            first.AutomapTiles[UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis)] = 0;
            first.MarkTileVisited(UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY, UWLevel.MapDisplayDoor | UWLevel.MapDisplayLava);
            int written = first.AutomapTiles[UWGameProfileUw2.NewGameTileX + (UWGameProfileUw2.NewGameTileY * UWWorldScale.TilesPerAxis)];

            Check.Str("session: the automap byte of a door over lava on an open tile, UW2's order (and UW1's Compose), ice as UW2's terrain 3",
                written.ToString("X2") + " " + UWAutomapCode.Compose(1, UWAutomapCode.KindDoor, 2, UWGame.Uw1).ToString("X2") + " "
                + UWAutomapCode.Compose(1, 0, 3, UWGame.Uw2).ToString("X2") + " " + UWAutomapCode.Terrain(written, UWGame.Uw2) + "/" + UWAutomapCode.Kind(written, UWGame.Uw2),
                "91 61 C1 2/1");

            Check.Str("session: XFER.DAT's five tables; 0xFD is table 4 (the shadow), 0xF8 and 0xFE none; no first-game lava or water; the first game's 0xFD none",
                data.TransparencyTables.IsLoaded + " " + shadow + " " + (int)shadowTable + " " + below + " " + above + " " + lava + " " + uw1Before,
                "True True 4 False False False False");

            UWCritterArtUw2 art = data.CritterArtUw2;
            int creatures = 0;
            int shown = 0;
            List<string> missing = new List<string>();

            foreach (UWTile tile in first.TileData)
            {
                foreach (UWObject obj in tile.ObjectsInTile)
                {
                    if (!(obj is UWNpc npc) || !UWObjectIds.IsCreature(obj.ID))
                        continue;

                    creatures++;

                    int type = obj.ID - UWObjectIds.FirstCreature;
                    int picture = art.PictureFor(type, UWCritterArtUw2.SequenceOf(npc), UWCritterAnimations.FrontView, UWCritterArtUw2.FrameOf(npc));

                    if (picture == UWCritterArtUw2.NoPicture)
                        continue;

                    if (art.GetFrame(art.MapOf(type), picture) != null)
                        shown++;
                    else if (missing.Count < 5)
                        missing.Add(obj.ID.ToString("X") + ":" + picture);
                }
            }

            Check.Str("session: level 1's creatures, those with a front picture in their stored sequence, pictures not in their pages",
                creatures + " " + shown + " " + string.Join(" ", missing), creatures + " " + creatures + " ");
        }

        /// <summary>
        /// THE TELEPORTS: every move trigger in a tile whose trap is a teleport, decoded as
        /// UseTrap does (UWTeleportUw2) - how many, how many to another level, to the same, falling,
        /// with a heading, stopping the map - and every target held to the world: a level that exists, a
        /// tile on the map that is not solid (find_good_x_and_y starts there).
        /// </summary>
        private static void CheckUw2Teleports(UWSessionWorld world)
        {
            int all = 0;
            int other = 0;
            int same = 0;
            int falls = 0;
            int headings = 0;
            int mapOff = 0;
            List<string> bad = new List<string>();

            foreach (UWLevel level in world.Levels.FindAll(l => l != null))
            {
                foreach (UWTile tile in level.TileData)
                {
                    foreach (UWObject trigger in tile.ObjectsInTile)
                    {
                        if (trigger.ID != UWObjectMechanics.MoveTriggerId)
                            continue;

                        int link = trigger.Quantity;
                        UWObject trap = link > 0 && link < level.Masterlist.Count ? level.Masterlist[link] : null;

                        if (trap == null || trap.ID != UWTeleportUw2.TrapId)
                            continue;

                        UWTravelTarget target = UWTeleportUw2.Decode(trap);
                        int targetLevel = UWTeleportUw2.LevelOf(target, level.LevelNumber);
                        UWLevel to = targetLevel >= 1 && targetLevel <= world.Levels.Count ? world.Levels[targetLevel - 1] : null;
                        UWTile at = to != null ? to.GetTile(target.TileX, target.TileY) : null;

                        all++;
                        other += targetLevel != level.LevelNumber ? 1 : 0;
                        same += targetLevel == level.LevelNumber ? 1 : 0;
                        falls += target.Falls ? 1 : 0;
                        headings += target.HasHeading ? 1 : 0;
                        mapOff += target.AutomapOff ? 1 : 0;

                        if ((at == null || at.TileType == UWTile.TileTypeEnum.solid) && bad.Count < 6)
                            bad.Add(level.LevelNumber + ":" + tile.X + "/" + tile.Z + "->" + targetLevel + ":" + target.TileX + "/" + target.TileY);
                    }
                }
            }

            Check.Str("teleports: move triggers to a teleport, to another level, the same, falling, with a heading, stopping the map",
                all + " " + other + " " + same + " " + falls + " " + headings + " " + mapOff, "298 190 108 109 140 37");

            // One target lies in rock as shipped: find_good_x_and_y takes the player to a free tile beside it.
            Check.Str("teleports: targets on a missing level or a solid tile (level:from->level:to; the shipped one in rock)",
                string.Join(" ", bad), "25:53/41->25:55/41");
            Check.Str("teleports: a trap's decoding (east heading, falling: fine x 3, heading 2; level 0 is the current)",
                Describe(UWTeleportUw2.Decode(new UWObject(UWTeleportUw2.TrapId) { XPos = 3, Heading = 2, ZPos = 0, Quality = 5, Owner = 6 }))
                + " " + UWTeleportUw2.LevelOf(UWTeleportUw2.Decode(new UWObject(UWTeleportUw2.TrapId) { ZPos = 0 }), 7),
                "0 5/6 True True 4000 False 7");
        }

        private static string Describe(UWTravelTarget target)
        {
            return target.Level + " " + target.TileX + "/" + target.TileY + " " + target.Falls + " " + target.HasHeading + " "
                + target.Heading.ToString("X4") + " " + target.AutomapOff;
        }

        /// <summary>
        /// THE CHARACTER ON THE SCREEN: a DOS save's record and workspace as the session's screen reads them (UWPlayerRecordUw2)
        /// - name, class, body, sex and hand, the attributes, vitality and mana with their maxima, the level, the weight left in
        /// stones, poison, and the objects of the nineteen Inventory[] slots by id (the session's paperdoll, belt and
        /// backpack). Pinned per save as read; a save written anew changes them.
        /// </summary>
        private static void CheckUw2Character(UWGameData data, string save)
        {
            string player = Path.Combine(save, UWSaveCodec.PlayerFileName);

            if (!File.Exists(player))
                return;

            UWPlayerRecordUw2 file = UWPlayerRecordUw2.Read(File.ReadAllBytes(player));
            List<string> slots = new List<string>();

            for (int slot = 0; slot < UWPlayerFile.UsedSlotCount; slot++)
            {
                int id = file.SlotItemId(slot);

                slots.Add(id < 0 ? "-" : id.ToString("X") + (file.StackCount(slot) > 1 ? "x" + file.StackCount(slot) : string.Empty));
            }

            string got = string.Format("{0} c{1} b{2} {3} {4} | {5} {6} {7} | {8}/{9} {10}/{11} L{12} W{13} {14} | {15}",
                file.Name, file.CharacterClass, file.Body,
                file.IsFemale ? "f" : "m", file.IsLeftHanded ? "left" : "right",
                file.Strength, file.Dexterity, file.Intelligence,
                file.Vitality, file.MaxVitality, file.Mana,
                file.MaxMana, file.CharacterLevel, file.WeightLeft / 10,
                file.IsPoisoned ? "poisoned" : "well", string.Join(" ", slots));

            Check.Str("character: " + Path.GetFileName(save) + " - name, class, body, sex, hand | str dex int | vitality, mana, level, weight left | slots",
                got, ExpectedCharacter(Path.GetFileName(save)) ?? got);

            // Step 3 part A: the workspace as objects (UWInventoryWorkspace) gives the same ids in the
            // same places, and the second game's places take each worn piece only where it is worn
            // (IUWInventoryVariant over OBJECTS.DAT's armour categories).
            UWInventoryWorkspace workspace = UWInventoryWorkspace.Read(file);
            int withoutPicture = 0;

            workspace.AssignPictures(data.Textures);

            for (int record = 1; record < workspace.Records.Count; record++)
            {
                if (workspace.Records[record].ID <= UWObjectAppearance.LastPicturedObjectId && workspace.Records[record].Texture == null)
                    withoutPicture++;
            }

            // Every carried object can be drawn once it is put down.
            Check.Str("inventory: " + Path.GetFileName(save) + " - carried objects without a picture after AssignPictures (of all)",
                withoutPicture + " of " + (workspace.Records.Count - 1), "0 of " + (workspace.Records.Count - 1));
            List<string> objects = new List<string>();
            UWObjectClassProperties classes = data.ObjectClassProperties;
            IUWInventoryVariant variant = UWGameProfiles.Uw2.Inventory;
            UWArmorItemMap.BodySlot[] armour = { UWArmorItemMap.BodySlot.Helmet, UWArmorItemMap.BodySlot.Chest, UWArmorItemMap.BodySlot.Gloves,
                UWArmorItemMap.BodySlot.Legs, UWArmorItemMap.BodySlot.Boots, UWArmorItemMap.BodySlot.RightRing, UWArmorItemMap.BodySlot.LeftRing };
            int wrongFits = 0;

            for (int slot = 0; slot < UWInventoryWorkspace.EquipmentSlotCount + UWInventoryWorkspace.BackpackSlotCount; slot++)
            {
                UWObject item = slot < UWInventoryWorkspace.EquipmentSlotCount ? workspace.Equipment[slot]
                    : workspace.Backpack[slot - UWInventoryWorkspace.EquipmentSlotCount];

                objects.Add(item == null ? "-" : item.ID.ToString("X"));

                if (item == null || slot >= UWInventoryWorkspace.EquipmentSlotCount)
                    continue;

                UWArmorItemMap.BodySlot ownSlot = UWInventoryModel.FromSavegameSlot(slot);

                foreach (UWArmorItemMap.BodySlot bodySlot in armour)
                {
                    bool fits = variant.FitsBodySlot(item, bodySlot, UWArmorItemMap.BodySlot.LeftHandSlot, classes);
                    bool own = bodySlot == ownSlot || (System.Array.IndexOf(armour, ownSlot) >= 5 && System.Array.IndexOf(armour, bodySlot) >= 5);

                    if (fits != (own && System.Array.IndexOf(armour, ownSlot) >= 0))
                        wrongFits++;
                }
            }

            // Step 3 part D: the workspace written back from its objects (UWInventoryWorkspace.WriteInto)
            // and read again holds the same objects in the same places, as many records, every container
            // with as many things inside; the player object's link points at record 1.
            UWPlayerRecordUw2 copy = UWPlayerRecordUw2.Read(File.ReadAllBytes(player));
            UWInventoryWorkspace before = UWInventoryWorkspace.Read(copy);
            string writeError = UWInventoryWorkspace.WriteInto(copy, before.Equipment, before.Backpack, copy.Weight);
            UWPlayerRecordUw2 againFile = UWPlayerRecordUw2.Read(copy.ToBytes());
            UWInventoryWorkspace after = UWInventoryWorkspace.Read(againFile);

            Check.Str("inventory: " + Path.GetFileName(save) + " - written back and read again: error, records before and after, places and contents alike, the link to record 1",
                (writeError ?? "none") + " " + (before.Records.Count - 1) + " " + (after.Records.Count - 1) + " "
                + (PlacesOf(before) == PlacesOf(after)) + " " + (againFile.InventoryHead == 1),
                "none " + (before.Records.Count - 1) + " " + (before.Records.Count - 1) + " True True");

            string runes = RunesOf(file);

            // Both DOS saves: every rune, Vas Ort Ylem on the shelf, no spell active.
            Check.Str("runes: " + Path.GetFileName(save) + " - the bag's runes | the shelf (count) | the active spells' words",
                runes, ExpectedCharacter(Path.GetFileName(save)) != null
                    ? "0 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16 17 18 19 20 21 22 23 | 21 14 23 (3) | " : runes);

            string pinned = ExpectedCharacter(Path.GetFileName(save));
            string gotObjects = string.Join(" ", objects) + " | " + wrongFits;

            Check.Str("inventory: " + Path.GetFileName(save) + " - the workspace's objects by place, worn pieces fitting elsewhere or not where worn",
                gotObjects, pinned != null ? IdsOnly(pinned.Substring(pinned.LastIndexOf('|') + 2)) + " | 0" : gotObjects);
        }

        /// <summary>The runes a DOS save's record holds: the bag's runes by number, the
        /// shelf's three and their count, the active spells' words.</summary>
        private static string RunesOf(UWPlayerRecordUw2 file)
        {
            List<string> runes = new List<string>();
            List<string> spells = new List<string>();

            for (int rune = 0; rune < UWPlayerFile.RuneCount; rune++)
            {
                if (file.HasRune(rune))
                    runes.Add(rune.ToString());
            }

            for (int at = 0; at < file.ActiveSpellCount && at < 3; at++)
                spells.Add(file.ActiveSpellWord(at).ToString("X"));

            return string.Join(" ", runes) + " | " + file.ShelfRune(0) + " " + file.ShelfRune(1) + " "
                + file.ShelfRune(2) + " (" + file.ShelfCount + ") | " + string.Join(" ", spells);
        }

        /// <summary>Every place's object id with the ids inside it, depth first, for a comparison.</summary>
        private static string PlacesOf(UWInventoryWorkspace workspace)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();

            foreach (UWObject item in workspace.Equipment)
                AppendTree(text, item);

            foreach (UWObject item in workspace.Backpack)
                AppendTree(text, item);

            return text.ToString();
        }

        private static void AppendTree(System.Text.StringBuilder text, UWObject item)
        {
            if (item == null)
            {
                text.Append("- ");

                return;
            }

            // A count only where the field is one: a container's holds the link to its first thing, which
            // the writer renumbers.
            text.Append(item.ID.ToString("X")).Append('/').Append(item.HasQuantity ? item.Quantity : -1).Append('/')
                .Append(item.Quality).Append(' ');

            if (item.Contents.Count == 0)
                return;

            text.Append("( ");

            foreach (UWObject inner in item.Contents)
                AppendTree(text, inner);

            text.Append(") ");
        }

        /// <summary>A pin's slots without their counts.</summary>
        private static string IdsOnly(string slots)
        {
            List<string> ids = new List<string>();

            foreach (string slot in slots.Split(' '))
                ids.Add(slot.Split('x')[0]);

            return string.Join(" ", ids);
        }

        /// <summary>The pins of CheckUw2Character by save, null for a save not pinned.</summary>
        private static string ExpectedCharacter(string save)
        {
            switch (save.ToUpperInvariant())
            {
                case "SAVE1":
                    return "Henrietta c3 b3 f right | 25 21 14 | 99/105 12/36 L15 W19 well | 2D 20 27 24 2A 9B 99 D 3B 38 39 8C 82 8F 13A 80 9A B5 -";
                case "SAVE2":
                    return "Henrietta c3 b3 f right | 25 21 14 | 105/105 21/21 L15 W26 well | 2D 20 27 24 2A 9B 99 D 3B 38 39 8C 82 8F 13A 80 - - -";
                default:
                    return null;
            }
        }

        /// <summary>
        /// THE SESSION'S SAVE: a world loaded (from DATA or a DOS save) and saved unchanged into a
        /// scratch folder with the position its PLAYER.DAT holds - every level block, overlays and timers
        /// included, must decode as it did, every automap and every page's notes too, PLAYER.DAT must come
        /// back byte for byte (a DOS save's) or as a walker named Avatar on the start tile (DATA's), and the
        /// saved folder must load again with the same levels.
        /// </summary>
        private static void CheckUw2SaveRoundTrip(UWGameData data, string save, string label)
        {
            string scratch = Path.Combine(Path.GetTempPath(), "UWCheckUw2Save_" + System.Guid.NewGuid().ToString("N"));

            try
            {
                UWGameSession session = UWSaveCodec.Load(data, save);
                UWPlayerRecordUw2 player = session.PlayerState.Record.FileUw2;
                byte[] playerBefore = player != null ? player.ToBytes() : null;
                int x = player != null ? player.PositionX : (UWGameProfileUw2.NewGameTileX << 8) + 0x80;
                int y = player != null ? player.PositionY : (UWGameProfileUw2.NewGameTileY << 8) + 0x80;
                int z = player != null ? player.ZPosition : 0;
                int heading = player != null ? player.Heading : 0;
                int level = player != null ? player.Level - 1 : 0;
                UWArk before = UWArk.Read(session.World.RawLevelData, UWArk.LayoutEnum.Uw2);

                bool sound = player == null || player.SoundOn;
                bool music = player == null || player.MusicOn;
                string error = session.SaveCodec.Save(scratch, new UWSaveCodecUw2(level, x, y, z, heading, sound, music), "round trip");
                UWArk after = UWArk.Read(Path.Combine(scratch, "LEV.ARK"), UWArk.LayoutEnum.Uw2);
                List<string> changed = new List<string>();

                for (int block = 0; block < before.BlockCount && changed.Count < 6; block++)
                {
                    if (!SameBytes(before.ReadBlock(block), after.ReadBlock(block)))
                        changed.Add(block.ToString());
                }

                byte[] playerAfter = File.ReadAllBytes(Path.Combine(scratch, UWSaveCodec.PlayerFileName));
                UWPlayerRecordUw2 written = UWPlayerRecordUw2.Read(playerAfter);
                string playerResult = playerBefore != null
                    ? (SameBytes(playerBefore, playerAfter) ? "same" : "changed")
                    : written.Name + " " + written.KeyFitsName + " " + (written.PositionX >> 8) + "/" + (written.PositionY >> 8)
                        + " " + written.Level;

                UWGameSession again = UWSaveCodec.Load(data, scratch);

                Check.Str("save: " + label + " saved unchanged - error, blocks that decode otherwise, PLAYER.DAT, levels loaded again, problems",
                    (error ?? "none") + " | " + string.Join(" ", changed) + " | " + playerResult + " | "
                    + again.World.Levels.FindAll(l => l != null).Count + " | " + Uw2LevelProblems(again.World),
                    "none |  | " + (playerBefore != null ? "same" : "Avatar True 19/48 1") + " | 42 | ");
            }
            finally
            {
                try
                {
                    if (Directory.Exists(scratch))
                        Directory.Delete(scratch, true);
                }
                catch (System.Exception)
                {
                }
            }
        }

        /// <summary>DL.DAT's rule written out for the check: light = byte % 10, a minimum where byte &gt;= 10
        /// and the bit is clear or byte &lt; 10 and the bit is set, none elsewhere; a light of 0 keeps
        /// the level's own (0 or none).</summary>
        private static int ExpectedTileMinimum(int lightByte, bool bit)
        {
            int light = lightByte % 10;
            bool high = lightByte >= 10;

            if (light == 0)
                return high ? 0 : -1;

            return (high && !bit) || (!high && bit) ? light : -1;
        }

        /// <summary>Every level of a world against its block; the problems found, at most a few.</summary>
        private static string Uw2LevelProblems(UWSessionWorld world)
        {
            UWLevArkFile file = UWLevArkFile.Uw2;
            List<string> problems = new List<string>();

            for (int levelIndex = 0; levelIndex < file.LevelCount && problems.Count < 6; levelIndex++)
            {
                UWLevel level = world.Levels[levelIndex];
                byte[] rawBlock = world.Ark.ReadBlock(file.MapBlock(levelIndex));

                if (level == null)
                {
                    if (rawBlock.Length >= file.BlockSize)
                        problems.Add((levelIndex + 1) + " not built");

                    continue;
                }

                UWLevelBlock block = UWLevelBlock.Read(rawBlock, file);
                UWTextureMapUw2 map = UWTextureMapUw2.Read(world.Ark.ReadBlock(file.TextureMapBlock(levelIndex)));
                int textures = 0;
                int inTiles = 0;
                int chained = 0;

                for (int tileIndex = 0; tileIndex < UWLevArkLayout.TileCount; tileIndex++)
                {
                    UWTile tile = level.TileData[tileIndex];
                    int wall = map != null ? map.Textures[block.WallTexture(tileIndex)] : block.WallTexture(tileIndex);
                    int floor = map != null ? map.Textures[block.FloorTexture(tileIndex)] : block.FloorTexture(tileIndex);
                    int ceiling = map != null ? map.Textures[UWTile.Uw2CeilingSlot] : UWTile.Uw2CeilingSlot;

                    textures += tile.TextureWall != wall || tile.TextureFloor != floor || tile.TextureCeiling != ceiling ? 1 : 0;
                    inTiles += tile.ObjectsInTile.Count;

                    for (int objectIndex = block.FirstObject(tileIndex), guard = 0; objectIndex != 0 && guard < UWLevArkLayout.ObjectCount; guard++)
                    {
                        chained++;
                        objectIndex = UWBinary.ReadU16(rawBlock, RecordOffset(objectIndex) + 4) >> 6;
                    }
                }

                if (textures != 0)
                    problems.Add((levelIndex + 1) + " textures " + textures);

                if (inTiles + level.InFlight.Count != chained)
                    problems.Add((levelIndex + 1) + " objects " + inTiles + "+" + level.InFlight.Count + "/" + chained);

                if (!SameList(level.FreeMobileSlots, block.MobileFreeList) || !SameList(level.FreeStaticSlots, block.StaticFreeList)
                    || !SameList(level.ActiveMobiles, block.ActiveMobiles))
                    problems.Add((levelIndex + 1) + " lists");

                if (level.Animations.Entries.Count != block.Overlays.Entries.Count || !SameList(level.Timers, block.Timers))
                    problems.Add((levelIndex + 1) + " overlays or timers");

                if (level.Masterlist.Count != UWLevArkLayout.ObjectCount || level.LevelNumber != levelIndex + 1 || !level.IsUw2)
                    problems.Add((levelIndex + 1) + " shape");
            }

            return string.Join("; ", problems);
        }

        private static int RecordOffset(int objectIndex)
        {
            return UWLevArkLayout.IsMobileSlot(objectIndex)
                ? UWLevArkLayout.MobileBase + (objectIndex * UWLevArkLayout.MobileRecordSize)
                : UWLevArkLayout.MobileBase + (UWLevArkLayout.MobileCount * UWLevArkLayout.MobileRecordSize)
                    + ((objectIndex - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize);
        }

        private static bool SameList(IReadOnlyList<int> first, IReadOnlyList<int> second)
        {
            if (first.Count != second.Count)
                return false;

            for (int at = 0; at < first.Count; at++)
            {
                if (first[at] != second[at])
                    return false;
            }

            return true;
        }
    }
}
