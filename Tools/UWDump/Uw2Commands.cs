using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public static partial class Program
    {
        /// <summary>
        /// info for the second game: what the generic readers
        /// find in its DATA folder - the strings, the palettes, the .GR files and the archives with
        /// their blocks. The game data as a whole (DataImport) reads the first game's formats, so this
        /// survey goes through the format readers directly.
        /// </summary>
        private static int PrintInfoUw2(DumpContext context)
        {
            string data = context.DataPath;

            Console.WriteLine("Game        : " + context.Game.Title);
            Console.WriteLine("Data folder : " + data);

            UWStrings strings = new UWStrings(File.ReadAllBytes(Path.Combine(data, "STRINGS.PAK")));
            int stringCount = 0;

            foreach (UWStringBlock stringBlock in strings.Blocks.Values)
                stringCount += stringBlock.Strings.Count;

            Console.WriteLine("String blocks: " + strings.Blocks.Count + ", " + stringCount + " strings");

            long paletteCount = new FileInfo(Path.Combine(data, "PALS.DAT")).Length / 768;

            Console.WriteLine("Palettes    : " + paletteCount);

            UWPalettes palettes = new UWPalettes(data);
            List<string> files = new List<string>(Directory.GetFiles(data, "*.GR"));

            files.Sort(StringComparer.OrdinalIgnoreCase);
            Console.WriteLine("Pictures    :");

            foreach (string file in files)
            {
                string name = Path.GetFileName(file);

                // No headers in PANELS.GR (phase 3 reads it).
                if (name.Equals("PANELS.GR", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("  " + name.PadRight(14) + " own format, not read yet");

                    continue;
                }

                byte[] fileBytes = File.ReadAllBytes(file);
                List<UWTexture> pictures = UWTextures.ReadImageFile(fileBytes, name, palettes, 0, UWTexture.TextureTypes.OBJECTS);
                int absent = 0;

                for (int at = 0; at < pictures.Count; at++)
                {
                    if (BitConverter.ToInt32(fileBytes, 3 + (4 * at)) >= fileBytes.Length)
                        absent++;
                }

                Console.WriteLine("  " + name.PadRight(14) + string.Format("{0,4} pictures", pictures.Count - absent)
                    + (absent > 0 ? ", " + absent + " absent" : string.Empty));
            }

            Console.WriteLine("Archives    :");

            foreach (string archive in new[] { "LEV.ARK", "CNV.ARK", "BYT.ARK", "SCD.ARK" })
            {
                string path = Path.Combine(data, archive);

                if (!File.Exists(path))
                    continue;

                UWArk ark = UWArk.Read(path, UWArk.LayoutEnum.Uw2);
                int present = 0;
                int compressed = 0;

                for (int block = 0; block < ark.BlockCount; block++)
                {
                    if (ark.ReadBlock(block).Length == 0)
                        continue;

                    present++;

                    if (ark.IsCompressed(block))
                        compressed++;
                }

                Console.WriteLine("  " + archive.PadRight(14) + string.Format("{0,4} blocks, {1,4} present, {2,4} compressed",
                    ark.BlockCount, present, compressed));
            }

            Console.WriteLine("Critters    : own format (AS.AN, CR.AN, PG.MP), not read yet");

            return 0;
        }

        /// <summary>The commands that read the second game: the format readers'
        /// survey, the strings, a level's map and objects, the maps as pictures, the conversations.</summary>
        private static readonly List<string> s_uw2Commands = new List<string> { "info", "strings", "find", "level", "maprender", "conv", "pictures", "palette", "traps",
            "strings-template", "validate-tsv", "strings-checksums" };

        /// <summary>A command on the second game's data, without DataImport.</summary>
        private static int RunUw2(string name, DumpContext context, List<string> args)
        {
            context.Strings = new UWStrings(File.ReadAllBytes(Path.Combine(context.DataPath, "STRINGS.PAK")));

            // The second game's pack (Languages/UW2/<code>.strings.tsv) over its strings, as the game lays it:
            // strings, find and conv show the translation.
            if (context.StringsPath != null)
            {
                if (!File.Exists(context.StringsPath))
                {
                    Console.Error.WriteLine("No game-text pack " + context.StringsPath + ".");

                    return 2;
                }

                Console.OutputEncoding = new System.Text.UTF8Encoding(false);
                LoadOwnTexts(context.StringsPath);

                UWGameTextPack pack = UWGameTextPack.Load(context.StringsPath, context.Strings);

                if (pack != null)
                    Console.Error.WriteLine("Game-text pack " + context.StringsPath + ": " + pack.Applied + " strings, " + pack.Mismatched
                        + " left English (their checksum names other English), " + pack.Problems.Count + " problems.");
            }

            switch (name)
            {
                case "strings-template": return StringsTemplate(context, args);
                case "validate-tsv": return ValidateTsv(context, args);
                case "strings-checksums": return StringsChecksums(context, args);
                case "strings": return PrintStrings(context, args);
                case "find": return FindString(context, args);
                case "level": return PrintLevelUw2(context, args);
                case "maprender": return RenderMapsUw2(context, args);
                case "conv": return ConversationUw2(context, args);
                case "pictures": return DumpPictures(context, args);
                case "palette": return DumpPalette(context, args);
                case "traps": return PrintTrapsUw2(context, args);
                default: return PrintInfoUw2(context);
            }
        }

        /// <summary>The objects in a tile: its chain from the tile's first object through each record's
        /// next link (word 2, bits 6-15), as item id and index.</summary>
        private static List<KeyValuePair<int, int>> TileObjectsUw2(byte[] block, UWLevelBlock levelBlock, int tile)
        {
            List<KeyValuePair<int, int>> objects = new List<KeyValuePair<int, int>>();
            int index = levelBlock.FirstObject(tile);

            for (int guard = 0; index > 0 && index < UWLevArkLayout.ObjectCount && guard < UWLevArkLayout.ObjectCount; guard++)
            {
                int at = UWLevArkLayout.ObjectOffset(index);

                objects.Add(new KeyValuePair<int, int>(UWBinary.ReadU16(block, at) & 0x1FF, index));
                index = UWBinary.ReadU16(block, at + 4) >> 6;
            }

            return objects;
        }

        /// <summary>level &lt;1-80&gt; [x y radius]: the tile map as the first game's command prints it, then
        /// the objects of each tile with their names (string block 4, id + 1).</summary>
        private static int PrintLevelUw2(DumpContext context, List<string> args)
        {
            UWLevArkFile file = context.Game.LevArk;

            if (args.Count < 1 || !Parse(args[0], out int level) || level < 1 || level > file.LevelCount)
            {
                Console.Error.WriteLine("Which level, 1 to " + file.LevelCount + "? For example: uwdump level --game uw2 1");

                return 1;
            }

            UWArk ark = UWArk.Read(Path.Combine(context.SavePath ?? context.DataPath, "LEV.ARK"), context.Game.ArchiveLayout);
            byte[] block = ark.ReadBlock(file.MapBlock(level - 1));
            UWLevelBlock levelBlock = UWLevelBlock.Read(block, file);

            if (levelBlock == null)
            {
                Console.Error.WriteLine("Level " + level + " is not in the archive.");

                return 4;
            }

            int floorAt = args.IndexOf("--floor");

            if (floorAt > 0 && floorAt + 1 < args.Count && Parse(args[floorAt + 1], out int floorId))
            {
                // --floor id: every tile whose floor shows that texture (the level's texture map, TxmID).
                UWTextureMapUw2 map = UWTextureMapUw2.Read(ark.ReadBlock(file.TextureMapBlock(level - 1)));

                for (int tile = 0; tile < 64 * 64; tile++)
                {
                    if (levelBlock.TileType(tile) != 0 && map != null && map.Textures[levelBlock.FloorTexture(tile)] == floorId)
                        Console.WriteLine(string.Format("{0,2}/{1,2}  type {2}  floor height {3}", tile & 63, tile >> 6, levelBlock.TileType(tile), levelBlock.FloorHeight(tile)));
                }

                return 0;
            }

            int centreX = args.Count > 2 ? Argument(args, 1, 32) : 32;
            int centreY = args.Count > 2 ? Argument(args, 2, 32) : 32;
            int radius = Argument(args, 3, 31);
            int fromX = Math.Max(0, centreX - radius);
            int toX = Math.Min(63, centreX + radius);
            int fromY = Math.Max(0, centreY - radius);
            int toY = Math.Min(63, centreY + radius);

            for (int y = toY; y >= fromY; y--)
            {
                System.Text.StringBuilder line = new System.Text.StringBuilder(y.ToString("D2") + " ");

                for (int x = fromX; x <= toX; x++)
                    line.Append(TileCharacterUw2(levelBlock, x + (64 * y)));

                Console.WriteLine(line.ToString());
            }

            Console.WriteLine();

            List<string> names = context.Strings.Blocks.TryGetValue(4, out UWStringBlock nameBlock) ? nameBlock.Strings : new List<string>();

            for (int y = toY; y >= fromY; y--)
            {
                for (int x = fromX; x <= toX; x++)
                {
                    foreach (KeyValuePair<int, int> tileObject in TileObjectsUw2(block, levelBlock, x + (64 * y)))
                    {
                        string name = tileObject.Key + 1 < names.Count ? OneLine(names[tileObject.Key + 1]) : "?";

                        int at = UWLevArkLayout.ObjectOffset(tileObject.Value);

                        Console.WriteLine(string.Format("{0,2}/{1,2}  {2,4}  {3}  (object {4}, words {5:X4} {6:X4} {7:X4} {8:X4}{9})", x, y, tileObject.Key, name, tileObject.Value,
                            UWBinary.ReadU16(block, at), UWBinary.ReadU16(block, at + 2), UWBinary.ReadU16(block, at + 4), UWBinary.ReadU16(block, at + 6),
                            tileObject.Value < 256 ? ", whoami " + block[at + 0x1A] : string.Empty));

                        PrintContentsUw2(block, names, tileObject.Value, "      ", 0);
                    }
                }
            }

            return 0;
        }

        /// <summary>traps --game uw2 [level] [--id 0xNNN]: every trigger lying in a tile or held by an object there
        /// (a lock, a switch), with its target square and the chain of traps behind it (each trap's link, as UseTrap
        /// follows it; a condition trap's else branch is the linked object's next), then a count of every trap kind
        /// reached and where it is first met. With --id only the chains holding that trap kind.</summary>
        private static int PrintTrapsUw2(DumpContext context, List<string> args)
        {
            UWLevArkFile file = context.Game.LevArk;
            UWArk ark = UWArk.Read(Path.Combine(context.SavePath ?? context.DataPath, "LEV.ARK"), context.Game.ArchiveLayout);
            List<string> names = context.Strings.Blocks.TryGetValue(4, out UWStringBlock nameBlock) ? nameBlock.Strings : new List<string>();
            int only = 0;
            int wanted = -1;

            for (int arg = 0; arg < args.Count; arg++)
            {
                if (args[arg] == "--id" && arg + 1 < args.Count)
                    Parse(args[++arg], out wanted);
                else if (Parse(args[arg], out int levelArg))
                    only = levelArg;
            }

            SortedDictionary<int, int> counts = new SortedDictionary<int, int>();
            Dictionary<int, List<string>> sites = new Dictionary<int, List<string>>();

            for (int level = 1; level <= file.LevelCount; level++)
            {
                if (only > 0 && level != only)
                    continue;

                byte[] block;

                try
                {
                    block = ark.ReadBlock(file.MapBlock(level - 1));
                }
                catch
                {
                    continue;
                }

                UWLevelBlock levelBlock = block != null ? UWLevelBlock.Read(block, file) : null;

                if (levelBlock == null)
                    continue;

                for (int tile = 0; tile < 64 * 64; tile++)
                {
                    foreach (KeyValuePair<int, int> tileObject in TileObjectsUw2(block, levelBlock, tile))
                        TrapsUnder(block, names, level, tile & 63, tile >> 6, tileObject.Value, 0, wanted, counts, sites);
                }
            }

            Console.WriteLine();
            Console.WriteLine("Trap kinds reached from triggers:");

            foreach (KeyValuePair<int, int> count in counts)
            {
                string name = count.Key + 1 < names.Count ? OneLine(names[count.Key + 1]) : "?";

                Console.WriteLine(string.Format("  0x{0:X3} {1,-24} {2,4}   first at {3}", count.Key, name, count.Value,
                    string.Join(", ", sites[count.Key])));
            }

            return 0;
        }

        /// <summary>A tile object, and what it holds, searched for triggers (four deep).</summary>
        private static void TrapsUnder(byte[] block, List<string> names, int level, int x, int y, int objectIndex, int depth,
            int wanted, SortedDictionary<int, int> counts, Dictionary<int, List<string>> sites)
        {
            int at = UWLevArkLayout.ObjectOffset(objectIndex);

            if (depth > 3 || at + 8 > block.Length)
                return;

            int word0 = UWBinary.ReadU16(block, at);
            int id = word0 & 0x1FF;

            if (id >= 0x1A0 && id < 0x1C0)
            {
                PrintTriggerChain(block, names, level, x, y, objectIndex, wanted, counts, sites);

                return;
            }

            if ((word0 & 0x8000) != 0)
                return;

            int next = UWBinary.ReadU16(block, at + 6) >> 6;

            for (int steps = 0; next > 0 && steps < 64; steps++)
            {
                int itemAt = UWLevArkLayout.ObjectOffset(next);

                if (itemAt + 8 > block.Length)
                    return;

                TrapsUnder(block, names, level, x, y, next, depth + 1, wanted, counts, sites);
                next = UWBinary.ReadU16(block, itemAt + 4) >> 6;
            }
        }

        /// <summary>One trigger and its chain, on one line each step.</summary>
        private static void PrintTriggerChain(byte[] block, List<string> names, int level, int x, int y, int trigger,
            int wanted, SortedDictionary<int, int> counts, Dictionary<int, List<string>> sites)
        {
            List<string> steps = new List<string>();
            List<int> kinds = new List<int>();
            int at = UWLevArkLayout.ObjectOffset(trigger);
            int triggerId = UWBinary.ReadU16(block, at) & 0x1FF;
            int targetX = UWBinary.ReadU16(block, at + 4) & 0x3F;
            int targetY = UWBinary.ReadU16(block, at + 6) & 0x3F;
            int link = UWBinary.ReadU16(block, at + 6) >> 6;
            HashSet<int> seen = new HashSet<int>();

            for (int stepCount = 0; link > 0 && link < UWLevArkLayout.ObjectCount && stepCount < 12 && seen.Add(link); stepCount++)
            {
                int trapAt = UWLevArkLayout.ObjectOffset(link);

                if (trapAt + 8 > block.Length)
                    break;

                int word0 = UWBinary.ReadU16(block, trapAt);
                int word1 = UWBinary.ReadU16(block, trapAt + 2);
                int id = word0 & 0x1FF;

                if ((id >> 6) != 6)
                {
                    steps.Add(string.Format("[{0} {1}]", id, id + 1 < names.Count ? OneLine(names[id + 1]) : "?"));

                    break;
                }

                steps.Add(string.Format("0x{0:X3}(q{1} o{2} z{3} h{4} fx{5} fy{6} #{7})", id, UWBinary.ReadU16(block, trapAt + 4) & 0x3F,
                    UWBinary.ReadU16(block, trapAt + 6) & 0x3F, word1 & 0x7F, (word1 >> 7) & 7, (word1 >> 13) & 7, (word1 >> 10) & 7, link));

                if (id >= 0x1A0)
                    break;

                kinds.Add(id);
                link = UWBinary.ReadU16(block, trapAt + 6) >> 6;
            }

            if (wanted >= 0 && !kinds.Contains(wanted))
                return;

            foreach (int kind in kinds)
            {
                counts[kind] = counts.TryGetValue(kind, out int count) ? count + 1 : 1;

                if (!sites.TryGetValue(kind, out List<string> kindSites))
                    sites[kind] = kindSites = new List<string>();

                if (kindSites.Count < 3)
                    kindSites.Add(string.Format("{0}:{1}/{2}", level, x, y));
            }

            Console.WriteLine(string.Format("L{0,2} {1,2}/{2,2}  0x{3:X3} flags {4} -> {5}/{6}  {7}", level, x, y, triggerId,
                (UWBinary.ReadU16(block, at) >> 9) & 0xF, targetX, targetY, string.Join(" > ", steps)));
        }

        /// <summary>What an object holds (its quantity bit clear and a link in word 3): the chain along the
        /// next links of word 2, each with its words, indented, and what those hold in turn (a wand's spell, a
        /// bag's things) - at most four deep and 64 to a chain.</summary>
        private static void PrintContentsUw2(byte[] block, List<string> names, int objectIndex, string indent, int depth)
        {
            int at = UWLevArkLayout.ObjectOffset(objectIndex);

            if (depth > 3 || at + 8 > block.Length || (UWBinary.ReadU16(block, at) & 0x8000) != 0)
                return;

            int next = UWBinary.ReadU16(block, at + 6) >> 6;

            for (int steps = 0; next > 0 && steps < 64; steps++)
            {
                int itemAt = UWLevArkLayout.ObjectOffset(next);

                if (itemAt + 8 > block.Length)
                    return;

                int id = UWBinary.ReadU16(block, itemAt) & 0x1FF;
                string name = id + 1 < names.Count ? OneLine(names[id + 1]) : "?";

                Console.WriteLine(string.Format("{0}holds {1,4}  {2}  (object {3}, words {4:X4} {5:X4} {6:X4} {7:X4})", indent, id, name, next,
                    UWBinary.ReadU16(block, itemAt), UWBinary.ReadU16(block, itemAt + 2), UWBinary.ReadU16(block, itemAt + 4),
                    UWBinary.ReadU16(block, itemAt + 6)));

                PrintContentsUw2(block, names, next, indent + "  ", depth + 1);
                next = UWBinary.ReadU16(block, itemAt + 4) >> 6;
            }
        }

        /// <summary>The first game's characters: # solid, / a diagonal, s a slope, . an open floor at
        /// height 0, else its height as a hex digit.</summary>
        private static char TileCharacterUw2(UWLevelBlock block, int tile)
        {
            int type = block.TileType(tile);

            if (type == 0)
                return '#';

            if (type >= 2 && type <= 5)
                return '/';

            if (type >= 6)
                return 's';

            int height = block.FloorHeight(tile);

            return height == 0 ? '.' : "0123456789abcdef"[height];
        }

        /// <summary>maprender --game uw2 --out dir [--highlight id ...]: every level the archive holds as
        /// Level01.png to Level80.png in the first game's colours (walkable light by height, doors blue),
        /// and the floor's terrain class: water blue, lava red, ice pale.</summary>
        private static int RenderMapsUw2(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");
            List<int> highlight = new List<int>();
            int at = args.FindIndex(a => string.Equals(a, "--highlight", StringComparison.OrdinalIgnoreCase));

            if (at >= 0)
            {
                args.RemoveAt(at);

                while (at < args.Count && Parse(args[at], out int id))
                {
                    highlight.Add(id);
                    args.RemoveAt(at);
                }
            }

            if (outputPath == null)
            {
                Console.Error.WriteLine("Where to? For example: uwdump maprender --game uw2 --out maps2");

                return 1;
            }

            Directory.CreateDirectory(outputPath);

            UWLevArkFile file = context.Game.LevArk;
            UWArk ark = UWArk.Read(Path.Combine(context.SavePath ?? context.DataPath, "LEV.ARK"), context.Game.ArchiveLayout);
            UWTerrainUw2 terrain = new UWTerrainUw2(File.ReadAllBytes(Path.Combine(context.DataPath, "TERRAIN.DAT")));
            int size = 64 * MapPixelsPerTile;

            for (int level = 0; level < file.LevelCount; level++)
            {
                byte[] block = ark.ReadBlock(file.MapBlock(level));
                UWLevelBlock levelBlock = UWLevelBlock.Read(block, file);

                if (levelBlock == null)
                    continue;

                UWTextureMapUw2 map = UWTextureMapUw2.Read(ark.ReadBlock(file.TextureMapBlock(level)));
                Rgba[] pixels = new Rgba[size * size];
                List<string> found = new List<string>();

                for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
                {
                    Rgba colour = TileColourUw2(levelBlock, map, terrain, tile);

                    foreach (KeyValuePair<int, int> tileObject in TileObjectsUw2(block, levelBlock, tile))
                    {
                        if (!highlight.Contains(tileObject.Key))
                            continue;

                        colour = s_mapHighlight;
                        found.Add(string.Format("{0} at {1}/{2}", tileObject.Key, tile % 64, tile / 64));
                    }

                    Fill(pixels, size, tile % 64, tile / 64, MapPixelsPerTile, colour);
                }

                DrawGrid(pixels, size);
                PngWriter.Write(Path.Combine(outputPath, string.Format("Level{0:00}.png", level + 1)), size, size, ToBytes(pixels), true);
                Console.WriteLine(string.Format("Level {0}: {1}", level + 1, found.Count == 0 ? "nothing highlighted" : string.Join(", ", found)));
            }

            return 0;
        }

        private static Rgba TileColourUw2(UWLevelBlock block, UWTextureMapUw2 map, UWTerrainUw2 terrain, int tile)
        {
            int type = block.TileType(tile);

            if (type == 0)
                return s_mapSolid;

            if (block.HasDoor(tile))
                return s_mapDoor;

            int terrainClass = map == null ? 0 : terrain.Class(map.Textures[block.FloorTexture(tile)]);

            switch (terrainClass)
            {
                case UWTerrainUw2.ClassWater: return new Rgba(50, 90, 200, 255);
                case UWTerrainUw2.ClassLava: return new Rgba(210, 70, 30, 255);
                case UWTerrainUw2.ClassIce: return new Rgba(190, 225, 240, 255);
            }

            byte shade = (byte)(90 + (Math.Clamp(block.FloorHeight(tile) * 16 / 192f, 0f, 1f) * (double)130f));

            return type != 1
                ? new Rgba((byte)(shade * (double)0.8f), shade, (byte)(shade * (double)0.7f), 255)
                : new Rgba(shade, shade, (byte)(shade * (double)0.92f), 255);
        }

        /// <summary>conv --game uw2 &lt;slot|all&gt;: a conversation's bytecode with its strings, the first
        /// game's disassembler on the second game's block (the same format); all: one line each.</summary>
        private static int ConversationUw2(DumpContext context, List<string> args)
        {
            UWArk ark = UWArk.Read(Path.Combine(context.DataPath, "CNV.ARK"), context.Game.ArchiveLayout);
            string which = args.Count > 0 ? args[0] : "all";

            if (!string.Equals(which, "all", StringComparison.OrdinalIgnoreCase))
            {
                if (!Parse(which, out int slot) || slot < 0 || slot >= ark.BlockCount || ark.ReadBlock(slot).Length == 0)
                {
                    Console.Error.WriteLine("Slot " + which + " holds no conversation (0 to " + (ark.BlockCount - 1) + ").");

                    return 4;
                }

                UWConversations.Conversation conversation = UWConversations.Parse(ark.ReadBlock(slot), 0, slot);

                Console.WriteLine(string.Format("--- Slot {0}, string block 0x{1:X4} ---", slot, conversation.StringBlock));
                Console.Write(UWConversationDisassembler.Disassemble(conversation, context.Strings));

                return 0;
            }

            int used = 0;
            int words = 0;

            for (int slot = 0; slot < ark.BlockCount; slot++)
            {
                byte[] block = ark.ReadBlock(slot);

                if (block.Length == 0)
                    continue;

                UWConversations.Conversation conversation = UWConversations.Parse(block, 0, slot);

                used++;
                words += conversation.Code.Length;
                Console.WriteLine(string.Format("{0,3}  string block 0x{1:X4}  {2,5} words  {3,3} imports", slot, conversation.StringBlock,
                    conversation.Code.Length, conversation.Imports.Count));
            }

            Console.WriteLine(string.Format("{0} slots, {1} conversations, {2} code words.", ark.BlockCount, used, words));

            return 0;
        }
    }
}
