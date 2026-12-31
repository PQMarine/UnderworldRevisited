using System;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// THE CHECK FOR A NEWER RELEASE (UWUpdateCheck, GitHub issue 36): GitHub's answer read, versions compared, a day
        /// between checks, only the project's release pages opened, the kept state read back.
        /// </summary>
        private static void CheckUpdateCheck()
        {
            Check.Group("Update check (UWUpdateCheck - issue 36)");

            string answer = "{\"tag_name\":\"v0.20.0\",\"name\":\"0.20.0 - Theme\",\"draft\":false,"
                + "\"html_url\":\"https://github.com/PQMarine/UnderworldRevisited/releases/tag/v0.20.0\",\"assets\":[]}";

            ExpectBool("update: GitHub's answer read (tag, title, page)",
                UWUpdateCheck.TryParseLatest(answer, out string tag, out string title, out string url)
                && tag == "v0.20.0" && title == "0.20.0 - Theme" && url.EndsWith("/releases/tag/v0.20.0", StringComparison.Ordinal), true);
            ExpectBool("update: an answer pointing elsewhere is refused",
                UWUpdateCheck.TryParseLatest(answer.Replace("https://github.com/PQMarine/UnderworldRevisited/releases/", "https://example.com/"),
                    out string _, out string _, out string _), false);
            ExpectBool("update: no JSON, no tag", UWUpdateCheck.TryParseLatest("rate limit", out string _, out string _, out string _), false);

            ExpectBool("update: 0.20.0 is newer than 0.19.2", UWUpdateCheck.IsNewer("0.19.2", "v0.20.0"), true);
            ExpectBool("update: 0.19.10 is newer than 0.19.9 (numbers, not text)", UWUpdateCheck.IsNewer("0.19.9", "v0.19.10"), true);
            ExpectBool("update: the same is not newer", UWUpdateCheck.IsNewer("0.19.2", "v0.19.2"), false);
            ExpectBool("update: an older one is not newer (a build of our own)", UWUpdateCheck.IsNewer("0.20.0", "v0.19.2"), false);
            ExpectBool("update: an unreadable version never nags", UWUpdateCheck.IsNewer("dev", "v9.0.0"), false);

            DateTime now = new DateTime(2026, 11, 11, 12, 0, 0, DateTimeKind.Utc);

            ExpectBool("update: never checked is due", UWUpdateCheck.IsDue(DateTime.MinValue, now), true);
            ExpectBool("update: 23 hours later is not due", UWUpdateCheck.IsDue(now.AddHours(-23), now), false);
            ExpectBool("update: a day later is due", UWUpdateCheck.IsDue(now.AddHours(-24), now), true);
            ExpectBool("update: a check in the future (clock set back) is due", UWUpdateCheck.IsDue(now.AddHours(5), now), true);

            UWUpdateCheck.State state = new UWUpdateCheck.State
            {
                CheckedUtc = now, Tag = "v0.20.0", Title = "0.20.0 - Theme",
                Url = "https://github.com/PQMarine/UnderworldRevisited/releases/tag/v0.20.0"
            };
            UWUpdateCheck.State back = UWUpdateCheck.Read(UWUpdateCheck.Write(state));

            ExpectBool("update: the kept state reads back", back.CheckedUtc == now && back.Tag == state.Tag
                && back.Title == state.Title && back.Url == state.Url, true);
            ExpectBool("update: a kept page not of the project's releases is dropped",
                UWUpdateCheck.Read("url=https://example.com/x\n").Url.Length == 0, true);
        }
    }
}
