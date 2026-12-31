using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Reads the original Ultima Underworld data without a game engine - the first game's whole, the
    /// second's through the generic readers (--game uw2, info).
    ///
    /// Everything it prints comes from the same layer the game itself loads from
    /// (Assets/UWDataImport), compiled here with the plain .NET SDK. The tool is useful in
    /// its own right - for looking things up while working on the port - and it is the
    /// standing proof that the layer needs no engine.
    ///
    /// The commands sit in a registry: name, usage, whether they need
    /// the game data, and the method that runs them; the ones that need no data skip the load.
    /// The dump commands (strings, area, tile, NPCs, objects, conversations, automap,
    /// maps) run without Unity and without editing a constant.
    /// The commands live in the partial files beside this one, one per domain.
    /// </summary>
    public static partial class Program
    {
        /// <summary>One command of the registry.</summary>
        private sealed class Command
        {
            public string Name;

            /// <summary>Arguments after the name (without the data path), for the usage text.</summary>
            public string Usage;

            public string Summary;

            /// <summary>False: the command runs without loading the game data.</summary>
            public bool NeedsData;

            public Func<DumpContext, List<string>, int> Run;
        }

        /// <summary>What a command gets: the data (loaded before it runs when it needs it) and
        /// the folders it came from.</summary>
        private sealed class DumpContext
        {
            public string DataPath;

            /// <summary>The save game folder given with --save, or null for the pristine world.</summary>
            public string SavePath;

            /// <summary>The game-text pack given with --strings, laid over the English strings; null
            /// for none.</summary>
            public string StringsPath;

            /// <summary>The game given with --game (uw1, uw2), the first without it (UW2 plan phase 0
            /// step 6).</summary>
            public IUWGameProfile Game = UWGameProfiles.Uw1;

            /// <summary>The strings of either game: the first game's from its data, the second's from
            /// STRINGS.PAK (phase 1 step 6).</summary>
            public UWStrings Strings;

            public DataImport Data;
        }

        private static readonly List<Command> s_commands = new List<Command>();

        private static void Register(string name, string usage, string summary, bool needsData,
            Func<DumpContext, List<string>, int> run)
        {
            s_commands.Add(new Command
            {
                Name = name, Usage = usage, Summary = summary, NeedsData = needsData, Run = run
            });
        }

        private static void RegisterAll()
        {
            Register("info", "", "what was found and loaded", true, PrintInfo);
            Register("strings", "<block> [from] [n]", "strings of a block", true, PrintStrings);
            Register("find", "<text>", "search all string blocks", true, FindString);
            Register("strings-export", "[--out file]", "every string, lossless, one line each", true, ExportStrings);
            Register("strings-template", "<code> [--out file] [--empty]", "a game-text pack of the player's STRINGS.PAK to translate", true, StringsTemplate);
            Register("validate-tsv", "<file.strings.tsv> [--language code]", "check a game-text pack against the English strings", true, ValidateTsv);
            Register("strings-checksums", "<file.strings.tsv> [--out file] [--renew]", "add the checksums of the English to a game-text pack made without them", true, StringsChecksums);
            Register("fit", "[--over]", "game strings in the classic look's fixed boxes: width, box, OVER where clipped (with --strings)", true, Fit);
            Register("typed-words", "", "the mantras and the words conversations compare typed answers with, and their hints", true, TypedWords);
            Register("looks","[family ...] [--hashes]", "every look sentence the data gives (with --strings, in that language)", true, Looks);
            Register("level", "<1-9> [x y radius] [--detail]", "tile map and what stands in it", true, PrintLevel);
            Register("tile", "<1-9> <x> <y> [radius]", "tile type, heights, textures and objects", true, PrintTile);
            Register("object", "<id>", "properties of an object type", true, PrintObject);
            Register("triggers", "", "every move trigger, its flags and traps", true, PrintMoveTriggers);
            Register("traps", "[level] [--id 0xNNN]", "--game uw2: every trigger and the trap chain behind it, a count per kind", true,
                (context, args) => { Console.Error.WriteLine("traps reads the second game (--game uw2); for the first see triggers."); return 1; });
            Register("where", "<id|from-to ...> [--level n] [--detail]", "where objects lie, inside containers too", true, PrintWhere);
            Register("npcs", "[1-9|all]", "creatures with their behaviour fields", true, PrintNpcs);
            Register("conv", "[slot|all] [--out dir] | --run <slot|all>", "conversations as bytecode, or run (answer 1 each time)", true, DumpConversation);
            Register("automap", "[1-9] [--png file]", "automap values (use --save for a save game's map)", true, PrintAutomap);
            Register("maprender", "--out dir [--highlight id ...]", "a top view of every level as PNG", true, RenderMaps);
            Register("pictures", "<NAME.GR|BYT> --out dir [--palette n]", "a picture file (or the second game's BYT.ARK screens) as PNGs", true, DumpPictures);
            Register("weapon-frames", "--out dir [--both-hands]", "the weapon pictures sorted by weapon and move, for painting (WEAPONS.GR)", true, WeaponFrames);
            Register("picture-template", "--out dir", "the pictures with English painted into them, named for a language's own pictures", true, PictureTemplate);
            Register("palette", "[n|all] --out dir", "the game's palettes as .gpl and .act (palette 0 unless given), the PNGs' colours", true, DumpPalette);
            Register("weapon-guide", "--out dir [--scale n]", "every weapon picture at its place on a wide screen, with its cut edges (edges.txt)", true, WeaponGuide);
            Register("pack-strip", "--from painted-dir --out pack-dir", "whole painted weapon pictures into a pack of only the new pixels", true, PackStrip);
            Register("pack-check", "--pack dir-or-zip", "what the game makes of a picture pack: names, colours, overlaps, shifts", true, PackCheck);
            Register("uwmod-check", "--pack file.uwmod", "whether an editor's mod (.uwmod) applies to this game, what it changes", true, UwmodCheck);
            Register("text-template", "<code> [--out file] [--from existing.tsv]", "Underworld Revisited's own texts in English to translate, or a translation brought up to date", false, TextTemplate);
            Register("rules-template", "[filter] [--game uw2]", "the rule set at the original's values, a rules.json with a meaning per key", false, PrintRulesTemplate);
            Register("constants", "[filter]", "every constant of the engine-free layer (the self-check's constant pin)", false, PrintConstants);
        }

        public static int Main(string[] args)
        {
            RegisterAll();

            if (args.Length < 1)
            {
                PrintUsage();

                return 1;
            }

            string name = args[0].ToLowerInvariant();
            Command command = s_commands.Find(c => c.Name == name);

            if (command == null)
            {
                PrintUsage();

                return 1;
            }

            List<string> argList = new List<string>(args);

            argList.RemoveAt(0);

            DumpContext context = new DumpContext { SavePath = TakeOption(argList, "--save"), StringsPath = TakeOption(argList, "--strings") };
            string gameName = TakeOption(argList, "--game");

            if (gameName != null)
            {
                context.Game = Enum.TryParse(gameName, true, out UWGame game) ? UWGameProfiles.Of(game) : null;

                if (context.Game == null)
                {
                    Console.Error.WriteLine("No game " + gameName + " - uw1 or uw2.");

                    return 1;
                }
            }

            if (!command.NeedsData)
                return command.Run(context, argList);

            // The second game's data is not DataImport's yet (phase 2): its own commands, from the format
            // readers (phase 1 step 6).
            if (context.Game != UWGameProfiles.Uw1 && !s_uw2Commands.Contains(command.Name))
            {
                Console.Error.WriteLine(command.Name + " reads the first game's data only so far; for " + context.Game.Title
                    + " there are " + string.Join(", ", s_uw2Commands) + ".");

                return 1;
            }

            string error;

            if (argList.Count > 0 && LooksLikePath(argList[0]))
            {
                context.DataPath = DataPath.Resolve(argList[0], context.Game, out error);
                argList.RemoveAt(0);
            }
            else
            {
                context.DataPath = DataPath.Find(context.Game, out error);
            }

            if (context.DataPath == null)
            {
                Console.Error.WriteLine(error);

                return 2;
            }

            if (context.Game != UWGameProfiles.Uw1)
                return RunUw2(command.Name, context, argList);

            if (context.StringsPath != null && !File.Exists(context.StringsPath))
            {
                Console.Error.WriteLine("No game-text pack " + context.StringsPath + ".");

                return 2;
            }

            // A pack's texts go beyond ASCII: printed as UTF-8, not in the console's code page. The
            // English is ASCII, so without a pack the output stays as it was.
            if (context.StringsPath != null)
                Console.OutputEncoding = new System.Text.UTF8Encoding(false);

            // One code, two files, as the game reads them (UWLanguage): beside de.strings.tsv the port's
            // own texts of de.tsv - the grammar's sentence frames among them ("Du siehst {0}.").
            LoadOwnTexts(context.StringsPath);

            if (context.SavePath != null && !File.Exists(Path.Combine(context.SavePath, "LEV.ARK")))
            {
                // DataImport would quietly fall back to the pristine world.
                Console.Error.WriteLine("No save game in " + context.SavePath + " (LEV.ARK missing).");

                return 2;
            }

            try
            {
                context.Data = new DataImport(context.DataPath, context.SavePath, context.StringsPath, context.Game);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Could not read the game data in " + context.DataPath + ": " + exception.Message);

                return 3;
            }

            context.Strings = context.Data.GameData.Strings;

            return command.Run(context, argList);
        }

        /// <summary>The port's own texts beside a game-text pack (Languages/de.tsv beside
        /// Languages/de.strings.tsv) put in force, when there are; a note on stderr.</summary>
        private static void LoadOwnTexts(string stringsPath)
        {
            string code = UWGrammar.CodeOfPackFile(stringsPath);
            string texts = UWGameTextPack.OwnTextsOf(stringsPath);

            if (string.IsNullOrEmpty(code) || texts == null)
                return;

            UWTextLanguageFile file = UWText.LoadLanguage(code, texts);

            if (file != null)
                Console.Error.WriteLine("Underworld Revisited's own texts of " + code + " from " + texts + ": " + file.Texts.Count + " texts, "
                    + file.Problems.Count + " lines skipped.");
        }

        private static void PrintUsage()
        {
            Console.WriteLine("uwdump - reads Ultima Underworld data without a game engine.");
            Console.WriteLine();

            foreach (Command command in s_commands)
            {
                string left = "  uwdump " + command.Name + (command.NeedsData ? " [path] " : " ") + command.Usage;

                Console.WriteLine(left.PadRight(66) + " " + command.Summary);
            }

            Console.WriteLine();
            Console.WriteLine("[path] is the DATA folder of an installation, or the GOG installation folder or");
            Console.WriteLine("game.gog itself - the image is then extracted into a cache once. Without it the");
            Console.WriteLine("environment variable UW_DATA is used, then the common installation folders.");
            Console.WriteLine("--game uw2 reads the second game from the same game.gog (its own cache): info, strings, find, level,");
            Console.WriteLine("maprender, conv, pictures, palette, traps and the game-text packs (strings-template, validate-tsv,");
            Console.WriteLine("strings-checksums; its pack is Languages/UW2/<code>.strings.tsv) so far.");
            Console.WriteLine("--save <folder> reads the world of a save game (SAVE1 ...) instead of the pristine one.");
            Console.WriteLine("--strings <file> lays a game-text pack (Languages/<code>.strings.tsv) over the English");
            Console.WriteLine("strings, as the game does, e.g. to see a translated conversation with conv --run;");
            Console.WriteLine("its <code>.tsv beside it gives Underworld Revisited's own texts (the look sentence's frames).");
            Console.WriteLine("Levels count from 1, object ids may be written as 0x...; nothing is ever written");
            Console.WriteLine("to the game's folders.");
        }

        /// <summary>The first argument is the data path when it names something on disk or is
        /// written like a path; anything else (a level, a slot, a search word) is the command's. A
        /// .tsv file is a game-text pack, never the data.</summary>
        private static bool LooksLikePath(string arg)
        {
            if (string.IsNullOrEmpty(arg) || arg.StartsWith("--", StringComparison.Ordinal)
                || arg.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase))
                return false;

            return Directory.Exists(arg) || File.Exists(arg)
                || arg.IndexOf('/') >= 0 || arg.IndexOf('\\') >= 0 || arg.IndexOf(':') >= 0;
        }

        /// <summary>Removes "--name value" from the arguments and returns the value, or null.</summary>
        private static string TakeOption(List<string> args, string name)
        {
            int at = args.FindIndex(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

            if (at < 0 || at + 1 >= args.Count)
                return null;

            string value = args[at + 1];

            args.RemoveRange(at, 2);

            return value;
        }

        /// <summary>Removes a flag from the arguments; true when it was there.</summary>
        private static bool TakeFlag(List<string> args, string name)
        {
            int at = args.FindIndex(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));

            if (at < 0)
                return false;

            args.RemoveAt(at);

            return true;
        }

        private static bool Parse(string text, out int value)
        {
            if (text != null && text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.TryParse(text.Substring(2), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out value);

            return int.TryParse(text, out value);
        }

        /// <summary>The argument at index as a number, or fallback when it is missing or not one.</summary>
        private static int Argument(List<string> args, int index, int fallback)
        {
            return index < args.Count && Parse(args[index], out int value) ? value : fallback;
        }

        /// <summary>A level by its number (1-9), or null after printing why.</summary>
        private static UWDataImport.UWData.UWLevel Level(DumpContext context, int level)
        {
            UWDataImport.UWData.UWLevel found = context.Data.Session.World.Levels == null
                ? null
                : context.Data.Session.World.Levels.Find(l => l != null && l.LevelNumber == level);

            if (found == null || found.TileData == null)
                Console.Error.WriteLine("Level " + level + " does not exist.");

            return found == null || found.TileData == null ? null : found;
        }

        /// <summary>The strings carry the original line breaks; for a list one line is enough.
        /// </summary>
        private static string OneLine(string text)
        {
            return text == null ? string.Empty : text.Replace("\r", " ").Replace("\n", " ").Trim();
        }

        /// <summary>An object type's name: string block 4, entry id + 1; "?" for an id past the
        /// block's end.</summary>
        private static string Name(DumpContext context, int id)
        {
            try
            {
                return OneLine(context.Data.GameData.GetObjectDescription(id + 1));
            }
            catch (ArgumentOutOfRangeException)
            {
                return "?";
            }
        }
    }
}
