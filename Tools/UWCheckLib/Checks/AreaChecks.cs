using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE AREAS OF THE UNITY SIDE: every file under Assets/UWScripts lies in the folder of its area and is in the namespace of
    /// the same name (UnderworldRevisited.World). Which area may use which is the table below; Diagnostics, the test runs, may
    /// use all of them and is an assembly of its own, so nothing in the game can use it. The uses against that direction are pinned file by file with the types they name
    /// (Pins/area-links.txt), so a new one shows: put the code where it belongs, hand the thing in through an interface, or
    /// record it when it is meant. Comments and strings are left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly SortedDictionary<string, string[]> s_areas = new SortedDictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "Shared", new string[0] },
            { "World", new[] { "Shared" } },
            { "Uw1", new[] { "Shared", "World" } },
            { "Uw2", new[] { "Shared", "World" } },
            { "ModernUi", new[] { "Shared", "World" } },
            { "Setup", new[] { "Shared", "World" } },
            { "Diagnostics", new[] { "Shared", "World", "Uw1", "Uw2", "ModernUi", "Setup" } },
        };

        /// <summary>The attributes of the game's assembly; no type is in it.</summary>
        private const string AreaAssemblyFile = "AssemblyInfo.cs";

        private static readonly Regex s_areaNamespace = new Regex(@"^namespace\s+([\w.]+)", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex s_areaType = new Regex(
            @"^    (?:(?:public|internal|sealed|abstract|static|partial|readonly|ref)\s+)*(?:class|struct|interface|enum|delegate\s+[\w<>\[\].]+)\s+(\w+)",
            RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex s_areaUsing = new Regex(@"^using\s+UnderworldRevisited\.(\w+);", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex s_areaWord = new Regex(@"\b[A-Z]\w+", RegexOptions.Compiled);

        private static void CheckAreas(CheckContext context)
        {
            Check.Group("Areas of the Unity side (folder, namespace and who uses whom)");

            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("areas", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> sources = new SortedDictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> areaOf = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string path in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(scripts, path).Replace('\\', '/');

                if (relative == AreaAssemblyFile)
                    continue;

                int slash = relative.IndexOf('/');
                string area = slash > 0 ? relative.Substring(0, slash) : string.Empty;

                if (!s_areas.ContainsKey(area))
                {
                    Check.Fail("areas: " + relative, "lies in no area's folder (" + string.Join(", ", s_areas.Keys) + ")");

                    continue;
                }

                string code = LintStripCommentsAndStrings(File.ReadAllText(path));

                foreach (Match named in s_areaNamespace.Matches(code))
                {
                    if (named.Groups[1].Value != "UnderworldRevisited." + area)
                        Check.Fail("areas: " + relative, "is in the namespace " + named.Groups[1].Value + ", not in its folder's");
                }

                if (!s_areaNamespace.IsMatch(code))
                    Check.Fail("areas: " + relative, "is in no namespace");

                sources[relative] = code;

                foreach (Match type in s_areaType.Matches(code))
                    areaOf[type.Groups[1].Value] = area;
            }

            Check.Bool("areas: the types are seen", areaOf.Count >= sources.Count, true);

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> source in sources)
            {
                string area = source.Key.Substring(0, source.Key.IndexOf('/'));
                SortedDictionary<string, SortedSet<string>> used = AreasUsed(source.Value, area, areaOf);

                foreach (KeyValuePair<string, SortedSet<string>> other in used)
                {
                    if (Array.IndexOf(s_areas[area], other.Key) < 0)
                        now[source.Key + " | " + other.Key] = string.Join(", ", other.Value);
                }

                foreach (Match line in s_areaUsing.Matches(source.Value))
                {
                    if (!used.ContainsKey(line.Groups[1].Value))
                        Check.Fail("areas: " + source.Key, "has a using for " + line.Groups[1].Value + " and names none of its types");
                }
            }

            Check.Pass("areas: files read", sources.Count.ToString());
            ComparePins(context, "area-links.txt", "areas", now, key => key.Substring(0, key.IndexOf('/')) + " to " + key.Substring(key.LastIndexOf(' ') + 1));
        }

        /// <summary>The other areas a source uses, each with the types it names.</summary>
        private static SortedDictionary<string, SortedSet<string>> AreasUsed(string code, string own, Dictionary<string, string> areaOf)
        {
            SortedDictionary<string, SortedSet<string>> used = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);

            foreach (Match word in s_areaWord.Matches(code))
            {
                if (!areaOf.TryGetValue(word.Value, out string area) || area == own)
                    continue;

                if (!used.TryGetValue(area, out SortedSet<string> types))
                    used[area] = types = new SortedSet<string>(StringComparer.Ordinal);

                types.Add(word.Value);
            }

            return used;
        }
    }
}
