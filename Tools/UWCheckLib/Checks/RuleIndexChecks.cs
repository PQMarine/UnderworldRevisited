using System.IO;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// The index of where the original is implemented (Docs/RULES-INDEX.md, built by
        /// UWRuleIndexScan, written by Tools/UWRuleIndex). Two things are asked of it here, so
        /// that neither can rot between releases:
        ///
        ///   - NO PLACE of UW.EXE may be implemented in two rule classes unless the pairing is
        ///     declared in s_expectedPairs with a reason. That is the audit against rules
        ///     written twice.
        ///   - THE FILE ON DISK must match the sources, so that nobody reads a stale index.
        ///     Fails with the one command that repairs it.
        ///
        /// Needs no game data, only the source tree; if that is not found - a published build
        /// without sources - the check says so and passes.
        /// </summary>
        private static void CheckRuleIndex()
        {
            Check.Group("Index of the implemented places");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Pass("rule index", "no source tree here, nothing to check");

                return;
            }

            UWRuleIndexScan.Result result = UWRuleIndexScan.Scan(root);

            if (result == null)
            {
                Fail("rule index", "no citations of the original found - has the comment style changed?");

                return;
            }

            Pass("rule index", result.Citations + " citations of " + result.Places
                + " places, " + result.Shared + " of them in more than one engine-free file");

            if (result.Suspects.Count == 0)
            {
                Pass("rule index: no place is implemented in two rule classes", "none");
            }
            else
            {
                foreach (string suspect in result.Suspects)
                    Fail("rule index: implemented in two rule classes", suspect);
            }

            string path = UWRuleIndexScan.GetIndexPath(root);

            if (!File.Exists(path))
            {
                Fail("rule index: the file exists", "missing - run dotnet run --project Tools/UWRuleIndex");

                return;
            }

            if (File.ReadAllText(path).Replace("\r\n", "\n") == result.Markdown.Replace("\r\n", "\n"))
                Pass("rule index: the file matches the sources", "current");
            else
                Fail("rule index: the file matches the sources",
                    "out of date - run dotnet run --project Tools/UWRuleIndex");
        }
    }
}
