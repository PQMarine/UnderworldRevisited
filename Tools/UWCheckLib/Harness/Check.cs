using System;
using System.Collections.Generic;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The expectations of the self-check and their two outcomes. Every passing expectation
    /// prints a line unless Quiet is set; every failing one prints and counts. The names are
    /// the stable part of the output: a run before and after a refactor must produce the same
    /// set of OK and FAIL names, which is what the baseline comparison of the cleanup relies on.
    /// </summary>
    public static class Check
    {
        /// <summary>Print only failures and the summary.</summary>
        public static bool Quiet;

        public static int Failures { get; private set; }
        public static int Passes { get; private set; }

        /// <summary>The check group currently running, for the failure summary.</summary>
        public static string CurrentGroup = "";

        /// <summary>Every failure as its line, in order (for the --junit report).</summary>
        public static readonly List<string> FailLines = new List<string>();

        public static void Pass(string name, string detail)
        {
            Passes++;

            if (!Quiet)
                Console.WriteLine(string.Format("  OK   {0,-10} {1}", name, detail));
        }

        public static void Fail(string name, string detail)
        {
            Failures++;

            string line = string.Format("  FAIL {0,-10} {1}", name, detail);

            FailLines.Add(line.Trim());
            Console.WriteLine(line);
        }

        /// <summary>A group heading, printed as the checks always did: a blank line, then the title.</summary>
        public static void Group(string title)
        {
            CurrentGroup = title;

            if (Quiet)
                return;

            Console.WriteLine();
            Console.WriteLine(title);
        }

        public static void Bool(string name, bool actual, bool expected)
        {
            if (actual == expected)
                Pass(name, actual.ToString());
            else
                Fail(name, "got " + actual + ", expected " + expected);
        }

        public static void Int(string name, int actual, int expected)
        {
            if (actual == expected)
                Pass(name, actual.ToString());
            else
                Fail(name, "got " + actual + ", expected " + expected);
        }

        public static void Str(string name, string actual, string expected)
        {
            if (string.Equals(actual, expected, StringComparison.Ordinal))
                Pass(name, actual ?? "null");
            else
                Fail(name, "got \"" + (actual ?? "null") + "\", expected \"" + (expected ?? "null") + "\"");
        }

        /// <summary>Within a tolerance, for the few float rules.</summary>
        public static void Near(string name, double actual, double expected, double tolerance)
        {
            if (Math.Abs(actual - expected) <= tolerance)
                Pass(name, actual.ToString("R"));
            else
                Fail(name, "got " + actual.ToString("R") + ", expected " + expected.ToString("R") + " within " + tolerance.ToString("R"));
        }

        /// <summary>Two sequences element by element; the first difference is reported.</summary>
        public static void Seq(string name, int[] actual, int[] expected)
        {
            if (actual == null || expected == null)
            {
                Bool(name, actual == null && expected == null, true);
                return;
            }

            int count = Math.Min(actual.Length, expected.Length);

            for (int at = 0; at < count; at++)
            {
                if (actual[at] != expected[at])
                {
                    Fail(name, "differs at " + at + ": got " + actual[at] + ", expected " + expected[at]);
                    return;
                }
            }

            if (actual.Length != expected.Length)
            {
                Fail(name, "length " + actual.Length + ", expected " + expected.Length);
                return;
            }

            Pass(name, string.Join(" ", actual));
        }
    }
}
