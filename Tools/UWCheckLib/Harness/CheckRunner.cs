using System;
using System.Collections.Generic;
using System.Diagnostics;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Runs the catalog: filters the groups, guards the static state around each, seeds the
    /// random source per group so no group depends on what an earlier one drew, catches an
    /// exception so one broken group does not hide the results of the rest, reloads the world
    /// after a group that changed it, times every group and prints the summary.
    /// </summary>
    public sealed class CheckRunner
    {
        /// <summary>What one group came to, for the summary and the --junit report.</summary>
        public sealed class GroupResult
        {
            public CheckEntry Entry;

            public long Milliseconds;

            public int Passes;

            public int Failures;

            /// <summary>Skipped for want of the game data; nothing ran.</summary>
            public bool Skipped;

            /// <summary>The group's FAIL lines, in order.</summary>
            public readonly List<string> FailLines = new List<string>();

            public string Name
            {
                get { return Entry.Name; }
            }
        }

        /// <summary>Only groups whose name contains one of these (case-insensitive); empty means all.</summary>
        public readonly List<string> Only = new List<string>();

        /// <summary>Groups whose name contains one of these are skipped.</summary>
        public readonly List<string> Skip = new List<string>();

        /// <summary>Only groups carrying one of these tags; empty means all.</summary>
        public readonly List<string> Tags = new List<string>();

        /// <summary>Run only groups that need no data; the data folder may then be missing.</summary>
        public bool NoData;

        /// <summary>Print the per-group timing table at the end.</summary>
        public bool Times;

        /// <summary>
        /// Added to every group's seed. The default seeds are fixed, so a run repeats; a different
        /// offset flushes out an expectation that only holds for one seed.
        /// </summary>
        public int SeedOffset;

        private readonly List<GroupResult> _results = new List<GroupResult>();
        private int _ran;
        private int _skipped;

        public int Ran
        {
            get { return _ran; }
        }

        /// <summary>Every group that matched the filter, run or skipped, in the order of the run.</summary>
        public IReadOnlyList<GroupResult> Results
        {
            get { return _results; }
        }

        public bool Matches(CheckEntry entry)
        {
            if (Only.Count > 0 && !ContainsAny(entry.Name, Only))
                return false;

            if (Skip.Count > 0 && ContainsAny(entry.Name, Skip))
                return false;

            if (Tags.Count > 0)
            {
                bool tagged = false;

                foreach (string tag in Tags)
                    tagged |= entry.HasTag(tag);

                if (!tagged)
                    return false;
            }

            return true;
        }

        public void Run(CheckCatalog catalog, CheckContext context)
        {
            foreach (CheckEntry entry in catalog.Entries)
            {
                if (!Matches(entry))
                    continue;

                if (entry.NeedsData && (NoData || !context.HasData))
                {
                    _skipped++;
                    _results.Add(new GroupResult { Entry = entry, Skipped = true });

                    if (!Check.Quiet)
                        Console.WriteLine(string.Format("  SKIP {0,-10} needs the game data", entry.Name));

                    continue;
                }

                RunOne(entry, context);
            }
        }

        private void RunOne(CheckEntry entry, CheckContext context)
        {
            int failuresBefore = Check.Failures;
            int passesBefore = Check.Passes;
            int failLinesBefore = Check.FailLines.Count;
            StateGuard guard = new StateGuard(context);
            Stopwatch watch = Stopwatch.StartNew();

            // A fixed seed per group, derived from its name, so a group's rolls do not depend
            // on which groups ran before it. A group that needs a particular seed sets its own.
            context.Session.Random.Reseed(SeedOf(entry.Name) + SeedOffset);

            try
            {
                entry.Run(context);
            }
            catch (Exception exception)
            {
                Check.Fail(entry.Name, "threw " + exception.GetType().Name + ": " + exception.Message);
            }
            finally
            {
                watch.Stop();
                guard.Restore();

                if (entry.MutatesData)
                    context.FreshData();
            }

            _ran++;

            GroupResult result = new GroupResult
            {
                Entry = entry,
                Milliseconds = watch.ElapsedMilliseconds,
                Passes = Check.Passes - passesBefore,
                Failures = Check.Failures - failuresBefore
            };

            result.FailLines.AddRange(Check.FailLines.GetRange(failLinesBefore, Check.FailLines.Count - failLinesBefore));
            _results.Add(result);
        }

        public void PrintSummary(long totalMilliseconds)
        {
            if (Times)
            {
                Console.WriteLine();
                Console.WriteLine("Group timings");

                foreach (GroupResult result in _results)
                {
                    if (!result.Skipped)
                        Console.WriteLine(string.Format("  {0,6} ms  {1}{2}", result.Milliseconds, result.Name,
                            result.Failures > 0 ? "  (" + result.Failures + " failed)" : ""));
                }
            }

            if (Check.Failures > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Groups with failures:");

                foreach (GroupResult result in _results)
                    if (result.Failures > 0)
                        Console.WriteLine("  " + result.Name + " (" + result.Failures + ")");
            }

            Console.WriteLine();
            Console.WriteLine(Check.Failures == 0
                ? string.Format("Everything passed, in {0} ms.", totalMilliseconds)
                : string.Format("{0} check(s) FAILED, in {1} ms.", Check.Failures, totalMilliseconds));

            if (_skipped > 0)
                Console.WriteLine(string.Format("{0} group(s) skipped for want of the game data.", _skipped));
        }

        private static bool ContainsAny(string name, List<string> parts)
        {
            foreach (string part in parts)
                if (name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

            return false;
        }

        /// <summary>A stable hash of the name (FNV-1a), the same on every run and machine.</summary>
        private static int SeedOf(string name)
        {
            uint hash = 2166136261u;

            foreach (char at in name)
                hash = unchecked((hash ^ at) * 16777619u);

            return (int)(hash & 0x7FFFFFFF);
        }
    }
}
