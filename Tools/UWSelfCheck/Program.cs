using System;
using System.Diagnostics;
using System.IO;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Reads a complete Ultima Underworld 1 installation once and reports what came through.
    ///
    /// It answers two questions. For someone trying the port: does my copy of the game work
    /// with it? For the project itself: does everything still load after a change to the data
    /// layer - all nine levels, the strings, every texture, the 3D models from UW.EXE, all
    /// cutscenes and the sound. The check only reads, it changes nothing and needs no engine.
    ///
    /// Exit code 0 means everything passed, 1 means at least one check failed, 2 that the
    /// data was not found at all or the command line was wrong, 3 that no group matched the
    /// filter.
    ///
    /// The checks live in Tools/UWCheckLib (SelfChecks.BuildCatalog, the options in
    /// CheckOptions); this is their runner.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            CheckRunner runner = new CheckRunner();
            CheckOptions options = CheckOptions.Parse(args, runner);

            if (options.Help)
            {
                PrintUsage();

                return 0;
            }

            if (options.Error != null)
            {
                Console.Error.WriteLine(options.Error);

                return 2;
            }

            if (options.Root != null)
            {
                if (!Directory.Exists(Path.Combine(options.Root, "Assets")))
                {
                    Console.Error.WriteLine("--root " + options.Root + " is no project root (no Assets folder in it)");

                    return 2;
                }

                CheckContext.RootOverride = Path.GetFullPath(options.Root);
            }

            if (options.List)
            {
                foreach (CheckEntry entry in new SelfChecks(new CheckContext(null)).BuildCatalog().Entries)
                {
                    if (runner.Matches(entry))
                        Console.WriteLine(string.Format("  {0,-26} {1}{2}", entry.Name,
                            entry.NeedsData ? "data  " : "      ", string.Join(" ", entry.Tags)));
                }

                return 0;
            }

            string dataPath = null;

            if (options.DataArgument != null)
            {
                dataPath = DataPath.Resolve(options.DataArgument, out string error);

                if (dataPath == null)
                {
                    Console.Error.WriteLine(error);

                    return 2;
                }

                Console.WriteLine("Data folder: " + dataPath);
                Console.WriteLine();
            }
            else if (!runner.NoData)
            {
                PrintUsage();

                return 2;
            }

            Stopwatch total = Stopwatch.StartNew();
            CheckContext context = new CheckContext(dataPath)
            {
                SavesPath = options.Saves, Uw2SavesPath = options.Uw2Saves, Record = options.Record, SweepRuns = options.SweepRuns
            };

            if (options.DataArgument != null)
                context.ImagePath = UWDataImport.Install.UWGogInstall.FindImage(options.DataArgument);

            // The second game comes from the same image (UW2 plan phase 0 step 6): its own cache folder.
            if (context.ImagePath != null && UWDataImport.Install.UWGogInstall.HasGame(context.ImagePath, UWDataImport.UWData.UWGameProfiles.Uw2))
            {
                context.Uw2DataPath = DataPath.Resolve(context.ImagePath, UWDataImport.UWData.UWGameProfiles.Uw2, out string uw2Error);

                if (context.Uw2DataPath == null)
                    Console.Error.WriteLine("The second game's data: " + uw2Error);
            }

            runner.Run(new SelfChecks(context).BuildCatalog(), context);
            total.Stop();
            runner.PrintSummary(total.ElapsedMilliseconds);

            if (options.JUnitPath != null)
            {
                JUnitReport.Write(options.JUnitPath, "uwselfcheck", runner.Results, total.ElapsedMilliseconds);
                Console.WriteLine("JUnit report: " + Path.GetFullPath(options.JUnitPath));
            }

            if (runner.Ran == 0)
            {
                Console.WriteLine("No group matched the filter.");

                return 3;
            }

            return Check.Failures == 0 ? 0 : 1;
        }

        private static void PrintUsage()
        {
            Console.WriteLine("uwselfcheck - reads a complete installation and reports what came through.");
            Console.WriteLine();
            CheckOptions.PrintUsage("uwselfcheck");
        }
    }
}
