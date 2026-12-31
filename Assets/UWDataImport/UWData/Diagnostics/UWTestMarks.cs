#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// TEST MARKS: what a prepared test is about, as a file the developer puts beside
    /// settings.json - test-focus.json. The traps of the second game run many chains at once (timers, oscillators,
    /// the castle's edges), so a test needs the square named and the one line of the trap log that matters picked out
    /// among the others. A mark names a square with a number, a short label and
    /// the expected result; the game draws the numbers over the squares (UWTestMarkView), lists the marks with where
    /// they lie from the player in the debug report's Test section, and tags every trap log line whose chain starts or
    /// aims at a marked square with its number (UWTrapLog), keeping those lines in a log of their own so the busy
    /// chains do not push them out.
    ///
    /// A DEVELOPER TOOL: without the file nothing changes; the file is written for a test and deleted after it. The
    /// format:
    ///
    ///   { "test": "44.8", "title": "Creatures on enter triggers",
    ///     "marks": [ { "game": "uw2", "level": 1, "x": 29, "y": 46,
    ///                  "label": "edge square, creatures only", "expect": "Hack 62 sends the creature home" } ] }
    ///
    /// The marks are numbered in their order from 1. "game" (uw1 or uw2) may be left out for both games; "level" is
    /// 1-based as the game shows it.
    /// </summary>
    public sealed class UWTestMarks
    {
        public const string FileName = "test-focus.json";

        public sealed class Mark
        {
            /// <summary>1-based, the mark's place in the file.</summary>
            public int Number;

            /// <summary>"uw1", "uw2" or null for both.</summary>
            public string? Game;

            /// <summary>1-based.</summary>
            public int Level;

            public int X;

            public int Y;

            public string Label = string.Empty;

            public string Expect = string.Empty;

            /// <summary>The mark belongs to this game and level.</summary>
            public bool IsOn(bool isUw2, int level)
            {
                return level == Level && (Game == null || Game == (isUw2 ? "uw2" : "uw1"));
            }
        }

        public string Test = string.Empty;

        public string Title = string.Empty;

        public readonly List<Mark> Marks = new List<Mark>();

        /// <summary>The marks in force, null without a file. Set by the host when it reads the file.</summary>
        public static UWTestMarks? Current;

        /// <summary>The marks of a test-focus.json text, or null with the reason.</summary>
        public static UWTestMarks? Parse(string text, out string? error)
        {
            Dictionary<string, object?>? root = UWJsonReader.TryParseObject(text, out error);

            if (root == null)
                return null;

            UWTestMarks marks = new UWTestMarks
            {
                Test = UWJsonReader.GetString(root, "test") ?? string.Empty,
                Title = UWJsonReader.GetString(root, "title") ?? string.Empty
            };

            List<object?>? list = UWJsonReader.GetList(root, "marks");

            if (list == null)
            {
                error = "no \"marks\" list";
                return null;
            }

            foreach (object? item in list)
            {
                Dictionary<string, object?>? mark = item as Dictionary<string, object?>;

                if (mark == null)
                {
                    error = "a mark is not an object";
                    return null;
                }

                string? game = UWJsonReader.GetString(mark, "game");

                marks.Marks.Add(new Mark
                {
                    Number = marks.Marks.Count + 1,
                    Game = string.IsNullOrEmpty(game) ? null : game.ToLowerInvariant(),
                    Level = (int)UWJsonReader.GetNumber(mark, "level", 0),
                    X = (int)UWJsonReader.GetNumber(mark, "x", -1),
                    Y = (int)UWJsonReader.GetNumber(mark, "y", -1),
                    Label = UWJsonReader.GetString(mark, "label") ?? string.Empty,
                    Expect = UWJsonReader.GetString(mark, "expect") ?? string.Empty
                });
            }

            error = null;

            return marks;
        }

        /// <summary>The numbers of the marks on that square of that game's level, none when there are none.</summary>
        public void Collect(bool isUw2, int level, int tileX, int tileY, List<int> numbers)
        {
            foreach (Mark mark in Marks)
            {
                if (mark.IsOn(isUw2, level) && mark.X == tileX && mark.Y == tileY && !numbers.Contains(mark.Number))
                    numbers.Add(mark.Number);
            }
        }

        /// <summary>
        /// Where a square lies from the player in words, for the tester who does not think in tile numbers: "here", or the
        /// squares north or south and east or west ("3 south, 1 east"), and the floor's step up or down when it differs.
        /// North is +y.
        /// </summary>
        public static string Direction(int fromX, int fromY, int toX, int toY, int heightSteps)
        {
            List<string> parts = new List<string>();
            int dy = toY - fromY;
            int dx = toX - fromX;

            if (dy != 0)
                parts.Add(Math.Abs(dy) + (dy > 0 ? " north" : " south"));

            if (dx != 0)
                parts.Add(Math.Abs(dx) + (dx > 0 ? " east" : " west"));

            string where = parts.Count == 0 ? "here" : string.Join(", ", parts.ToArray());

            if (heightSteps != 0)
                where += heightSteps > 0 ? ", " + heightSteps + " up" : ", " + (-heightSteps) + " down";

            return where;
        }
    }
}
