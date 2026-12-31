#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE CHECK FOR A NEWER RELEASE (GitHub issue 36; opt-in, the option only, in the Game
    /// window): what the game asks GitHub, how it reads the answer, how it compares versions, when the next check is
    /// due and what it keeps between starts. Engine-free; UWUpdateChecker sends the request and the main menu shows
    /// the result. Nothing but the request itself goes out: no id, no settings, no statistics.
    /// </summary>
    public static class UWUpdateCheck
    {
        /// <summary>The newest published release (drafts and pre-releases are never "latest").</summary>
        public const string LatestReleaseUrl = "https://api.github.com/repos/PQMarine/UnderworldRevisited/releases/latest";

        /// <summary>The only pages the game opens from an answer: the project's own releases.</summary>
        public const string ReleasePagePrefix = "https://github.com/PQMarine/UnderworldRevisited/releases/";

        /// <summary>The hours between two checks: at most one a day.</summary>
        public const double HoursBetweenChecks = 24.0;

        /// <summary>The file beside settings.json that keeps the last check and its answer.</summary>
        public const string StateFileName = "update-check.txt";

        /// <summary>What the last check found and when.</summary>
        public sealed class State
        {
            public DateTime CheckedUtc = DateTime.MinValue;

            /// <summary>The latest release's tag (v0.20.0), empty when none is known.</summary>
            public string Tag = string.Empty;

            /// <summary>Its title as GitHub lists it (0.20.0 - Theme).</summary>
            public string Title = string.Empty;

            /// <summary>Its page, only ever under ReleasePagePrefix.</summary>
            public string Url = string.Empty;
        }

        /// <summary>The answer of LatestReleaseUrl read: tag_name, name and html_url. False when it is not JSON, has no
        /// tag, or its page is not one of the project's releases.</summary>
        public static bool TryParseLatest(string json, out string tag, out string title, out string url)
        {
            tag = title = url = string.Empty;

            Dictionary<string, object?>? release = UWJsonReader.TryParseObject(json, out string? _);

            if (release == null)
                return false;

            tag = release.TryGetValue("tag_name", out object? tagValue) ? tagValue as string ?? string.Empty : string.Empty;
            title = release.TryGetValue("name", out object? name) ? name as string ?? string.Empty : string.Empty;
            url = release.TryGetValue("html_url", out object? urlValue) ? urlValue as string ?? string.Empty : string.Empty;

            return ParseVersion(tag) != null && IsReleasePage(url);
        }

        /// <summary>Whether a page may be opened: one of the project's release pages, nothing else.</summary>
        public static bool IsReleasePage(string url)
        {
            return !string.IsNullOrEmpty(url) && url.StartsWith(ReleasePagePrefix, StringComparison.Ordinal)
                && url.IndexOfAny(new[] { ' ', '"', '\'', '<', '>', '\\', '\n', '\r', '\t' }) < 0;
        }

        /// <summary>"v0.19.2" or "0.19.2" as its numbers; null when it is not one to three numbers with dots.</summary>
        public static int[]? ParseVersion(string version)
        {
            if (string.IsNullOrEmpty(version))
                return null;

            string text = version.Trim();

            if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                text = text.Substring(1);

            string[] parts = text.Split('.');

            if (parts.Length < 1 || parts.Length > 3)
                return null;

            int[] numbers = new int[3];

            for (int at = 0; at < parts.Length; at++)
            {
                if (!int.TryParse(parts[at], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[at]))
                    return null;
            }

            return numbers;
        }

        /// <summary>Whether latest is newer than current; false when either cannot be read (a build of our own
        /// never nags).</summary>
        public static bool IsNewer(string current, string latest)
        {
            int[]? currentParts = ParseVersion(current);
            int[]? latestParts = ParseVersion(latest);

            if (currentParts == null || latestParts == null)
                return false;

            for (int at = 0; at < 3; at++)
            {
                if (latestParts[at] != currentParts[at])
                    return latestParts[at] > currentParts[at];
            }

            return false;
        }

        /// <summary>Whether a check is due: never checked, a day past, or the last check lies in the future (a clock
        /// set back).</summary>
        public static bool IsDue(DateTime checkedUtc, DateTime nowUtc)
        {
            return checkedUtc == DateTime.MinValue || checkedUtc > nowUtc
                || (nowUtc - checkedUtc).TotalHours >= HoursBetweenChecks;
        }

        /// <summary>The state as the file keeps it: key=value lines.</summary>
        public static string Write(State state)
        {
            StringBuilder text = new StringBuilder();

            text.Append("checked=").Append(state.CheckedUtc == DateTime.MinValue ? string.Empty
                : state.CheckedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append('\n');
            text.Append("tag=").Append(OneLine(state.Tag)).Append('\n');
            text.Append("title=").Append(OneLine(state.Title)).Append('\n');
            text.Append("url=").Append(OneLine(state.Url)).Append('\n');

            return text.ToString();
        }

        /// <summary>The state read back; what cannot be read stays empty (a page not of the project's releases too).</summary>
        public static State Read(string text)
        {
            State state = new State();

            if (string.IsNullOrEmpty(text))
                return state;

            foreach (string line in text.Replace("\r", string.Empty).Split('\n'))
            {
                int at = line.IndexOf('=');

                if (at <= 0)
                    continue;

                string key = line.Substring(0, at);
                string value = line.Substring(at + 1);

                switch (key)
                {
                    case "checked":
                        if (DateTime.TryParseExact(value, "yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture,
                            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime checkedUtc))
                            state.CheckedUtc = checkedUtc;
                        break;
                    case "tag":
                        state.Tag = ParseVersion(value) != null ? value : string.Empty;
                        break;
                    case "title":
                        state.Title = value;
                        break;
                    case "url":
                        state.Url = IsReleasePage(value) ? value : string.Empty;
                        break;
                }
            }

            return state;
        }

        private static string OneLine(string text)
        {
            return text.Replace("\r", " ").Replace("\n", " ");
        }
    }
}
