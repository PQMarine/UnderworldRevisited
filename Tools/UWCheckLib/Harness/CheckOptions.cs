using System;
using System.Collections.Generic;
using System.Globalization;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The command line of a check runner: the filters go into
    /// the runner, --quiet into Check, the rest is kept here for the runner's Main. A runner over
    /// another source of rules (a mod validator) takes the same options.
    /// </summary>
    public sealed class CheckOptions
    {
        /// <summary>The path argument: a DATA folder, a GOG installation folder or game.gog.</summary>
        public string DataArgument;

        /// <summary>--saves: a folder of save games for the round-trip check.</summary>
        public string Saves;

        /// <summary>--uw2-saves: a folder of the second game's save games (UNDEROM2) the DOS game wrote,
        /// for the PLAYER.DAT round trip (UW2 plan phase 1 step 3).</summary>
        public string Uw2Saves;

        /// <summary>--root: the project root for the checks of the source tree and the pins.</summary>
        public string Root;

        /// <summary>--junit: where to write the JUnit XML report.</summary>
        public string JUnitPath;

        public bool List;

        public bool Record;

        /// <summary>--sweep n: the motion sweep's runs a level (MotionSweepChecks).</summary>
        public int SweepRuns;

        public bool Help;

        /// <summary>What was wrong with the command line, or null.</summary>
        public string Error;

        public static CheckOptions Parse(string[] args, CheckRunner runner)
        {
            CheckOptions options = new CheckOptions();

            for (int at = 0; at < args.Length && options.Error == null; at++)
            {
                string arg = args[at];

                switch (arg)
                {
                    case "--only": runner.Only.AddRange(Split(Value(args, ref at, options))); break;
                    case "--skip": runner.Skip.AddRange(Split(Value(args, ref at, options))); break;
                    case "--tag": runner.Tags.AddRange(Split(Value(args, ref at, options))); break;
                    case "--seed":
                        string seed = Value(args, ref at, options);

                        if (seed != null && !int.TryParse(seed, NumberStyles.Integer, CultureInfo.InvariantCulture, out runner.SeedOffset))
                            options.Error = "--seed needs a whole number, not " + seed;

                        break;
                    case "--saves": options.Saves = Value(args, ref at, options); break;
                    case "--uw2-saves": options.Uw2Saves = Value(args, ref at, options); break;
                    case "--root": options.Root = Value(args, ref at, options); break;
                    case "--junit": options.JUnitPath = Value(args, ref at, options); break;
                    case "--list": options.List = true; break;
                    case "--quiet": Check.Quiet = true; break;
                    case "--no-data": runner.NoData = true; break;
                    case "--times": runner.Times = true; break;
                    case "--record": options.Record = true; break;
                    case "--sweep":
                        string runs = Value(args, ref at, options);

                        if (runs != null && (!int.TryParse(runs, NumberStyles.Integer, CultureInfo.InvariantCulture, out options.SweepRuns) || options.SweepRuns < 1))
                            options.Error = "--sweep needs a positive whole number, not " + runs;

                        break;
                    case "--help":
                    case "-h":
                        options.Help = true;
                        break;
                    default:
                        if (arg.StartsWith("--", StringComparison.Ordinal))
                            options.Error = "Unknown option " + arg;
                        else
                            options.DataArgument = arg;

                        break;
                }
            }

            return options;
        }

        /// <summary>The options as the usage lists them, under the runner's own first lines.</summary>
        public static void PrintUsage(string tool)
        {
            Console.WriteLine("  " + tool + " <path> [options]");
            Console.WriteLine("  " + tool + " --no-data [options]");
            Console.WriteLine();
            Console.WriteLine("<path> is the DATA folder of an installation, or the GOG installation");
            Console.WriteLine("folder or game.gog itself.");
            Console.WriteLine();
            Console.WriteLine("  --only a,b      run only the groups whose name contains a or b");
            Console.WriteLine("  --skip a,b      skip the groups whose name contains a or b");
            Console.WriteLine("  --tag t,u       run only the groups tagged t or u");
            Console.WriteLine("  --list          print the groups the filters select and stop");
            Console.WriteLine("  --quiet         print only failures and the summary");
            Console.WriteLine("  --no-data       run only the groups that need no game data");
            Console.WriteLine("  --times         print the time every group took");
            Console.WriteLine("  --seed n        add n to every group's random seed");
            Console.WriteLine("  --sweep n       the motion sweep runs n starts a level and prints its report");
            Console.WriteLine("  --saves <dir>   a folder of save games for the round-trip check");
            Console.WriteLine("  --root <dir>    the project root for the source and pin checks (default: the");
            Console.WriteLine("                  folder with Assets above the working directory)");
            Console.WriteLine("  --junit <file>  also write the result as a JUnit XML report, one case per group");
            Console.WriteLine("  --record        the pin checks write Tools/UWSelfCheck/Pins instead of comparing");
            Console.WriteLine();
            Console.WriteLine("Exit code 0: everything passed; 1: a check failed; 2: no data or a wrong");
            Console.WriteLine("command line; 3: no group matched the filter.");
        }

        private static string Value(string[] args, ref int at, CheckOptions options)
        {
            if (at + 1 >= args.Length)
            {
                options.Error = args[at] + " needs a value";

                return null;
            }

            at++;

            return args[at];
        }

        private static IEnumerable<string> Split(string list)
        {
            if (string.IsNullOrEmpty(list))
                yield break;

            foreach (string part in list.Split(','))
                if (part.Trim().Length > 0)
                    yield return part.Trim();
        }
    }
}
