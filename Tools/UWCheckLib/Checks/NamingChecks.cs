using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The code uses the common .NET names (.editorconfig): PascalCase types and members, camelCase locals and
    /// parameters, _camelCase and s_camelCase non-public fields. The core and the tools are held to it by the
    /// compiler (EnforceCodeStyleInBuild, IDE1006); the Unity side is not built by dotnet, so this check reads every
    /// C# file under Assets as text and fails on an identifier in the old prefix style (lOThing, psKey, mOWorld,
    /// msName, fCollect). Comments and string literals are left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The old prefixes: scope letter(s) and type letters.</summary>
        private static readonly HashSet<string> s_oldPrefixes = new HashSet<string>(
            ("l p li pi ls lf m ps lb pb pf pe ly mi ms py mb le mf ll ld lc my pl lu pd me pc la msb ml pa pu md msi luy "
            + "msf lab ma puy pls mv msy pas las liy po msu mu mls miy mo ph mq mfy pfy lv mse piy").Split(' '),
            StringComparer.Ordinal);

        private static readonly Regex s_identifier = new Regex(@"(?<![\w.@])[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);

        private static readonly Regex s_commentsAndStrings = new Regex(
            @"//[^\n]*|/\*.*?\*/|@""(?:[^""]|"""")*""|\$?""(?:[^""\\\n]|\\.)*""|'(?:[^'\\\n]|\\.)'",
            RegexOptions.Compiled | RegexOptions.Singleline);

        private static void CheckNaming()
        {
            Check.Group("Naming (.NET style; the Unity side read as text)");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("naming: no old prefixes", "skipped - no source tree");

                return;
            }

            StringBuilder found = new StringBuilder();
            int files = 0;
            int hits = 0;

            foreach (string file in Directory.GetFiles(Path.Combine(root, "Assets"), "*.cs", SearchOption.AllDirectories))
            {
                string relative = file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');

                if (relative.StartsWith("Assets/Standard Assets/", StringComparison.Ordinal)
                    || relative.StartsWith("Assets/Plugins/", StringComparison.Ordinal))
                    continue;

                files++;
                string code = s_commentsAndStrings.Replace(File.ReadAllText(file), " ");
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);

                foreach (Match match in s_identifier.Matches(code))
                {
                    if (!IsOldStyleName(match.Value) || !seen.Add(match.Value))
                        continue;

                    hits++;

                    if (hits <= 20)
                        found.Append(relative).Append(": ").Append(match.Value).Append("; ");
                }
            }

            Check.Str("naming: identifiers in the old prefix style in " + files + " files", hits == 0 ? "" : hits + ": " + found, "");
        }

        /// <summary>True for lOThing, psKey, mOWorld, msName, miyCodes, fCollect; false for mayDrop, padClick, p0,
        /// lavaProof, fixed and the new names.</summary>
        private static bool IsOldStyleName(string name)
        {
            // the OPL2 chip's own term for the frequency number of a voice
            if (name == "fNumber")
                return false;

            if (name.Length >= 2 && name[0] == 'f' && char.IsUpper(name[1]))
                return true;

            foreach (string scope in new[] { "ms", "m", "l", "p" })
            {
                if (!name.StartsWith(scope, StringComparison.Ordinal))
                    continue;

                for (int letters = 3; letters >= 0; letters--)
                {
                    int at = scope.Length + letters;

                    if (at + 1 >= name.Length)
                        continue;

                    string prefix = name.Substring(0, at);

                    if (!s_oldPrefixes.Contains(prefix) || !prefix.Substring(scope.Length).All(c => "ifsbyedlcuaohvq".IndexOf(c) >= 0))
                        continue;

                    string tail = name.Substring(at);
                    bool code = (tail[0] == 'O' || tail[0] == 'I' || tail[0] == 'F') && (char.IsUpper(tail[1]) || char.IsDigit(tail[1]));

                    if (!char.IsUpper(tail[0]))
                        continue;

                    if (letters == 0 && !code && scope != "m" && scope != "ms")
                        continue;

                    return true;
                }
            }

            return false;
        }
    }
}
