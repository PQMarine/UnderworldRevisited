using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE CORE KNOWS NO CURRENT SESSION: whoever runs a game holds its session and hands it on. Nothing static of the core, and
    /// nothing of what outlives a game (UWProgramRun), keeps a session or a part of one or gives one without being
    /// asked with it. On the engine's side nothing static keeps or gives one either: the running game's is on the scene's
    /// objects (UWRunningGame), asked each time. Only what lives as long as a session keeps it, the ports and their parts,
    /// and what has to see that it changed. The game's own sessions are all played in the program's one run: each place of the
    /// engine's side that makes one hands it over (UWGameSession.Program).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_staticSession = new Regex(@"\bstatic\s+(?:readonly\s+)?UWGameSession\??\s+\w+\s*(?:=|;|\{)",
            RegexOptions.Compiled);

        private static readonly Regex s_keptSession = new Regex(
            @"\b(?:private|protected|internal|public)\s+(?:readonly\s+)?UWGameSession\??\s+\w+\s*(?:=(?!>)|;|\{\s*get\s*;)", RegexOptions.Compiled);

        /// <summary>A session or a game's data made, with what stands in its brackets up to the end of the statement.</summary>
        private static readonly Regex s_madeSession = new Regex(@"\bnew\s+(?:UWGameSession|DataImport)\s*\(([^;]*);", RegexOptions.Compiled);

        private static void CheckCurrentSession()
        {
            Check.Group("Current session (the core holds none, the engine's side none in a static member)");

            const BindingFlags Statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            const BindingFlags Instances = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

            Type[] types = typeof(UWGameSession).Assembly.GetTypes();

            // The session and what holds one: its rules, its player, its log.
            HashSet<Type> ofSession = new HashSet<Type>(types.Where(type => type.GetFields(Instances)
                .Any(field => field.FieldType == typeof(UWGameSession)) && !type.Name.Contains('<'))) { typeof(UWGameSession) };

            List<string> found = new List<string>();

            foreach (Type type in types)
            {
                foreach (FieldInfo field in type.GetFields(Statics))
                {
                    if (ofSession.Contains(field.FieldType))
                        found.Add(type.Name + "." + field.Name);
                }

                foreach (MethodInfo method in type.GetMethods(Statics))
                {
                    if (ofSession.Contains(method.ReturnType) && method.GetParameters().Length == 0)
                        found.Add(type.Name + "." + method.Name + "()");
                }
            }

            foreach (FieldInfo field in typeof(UWProgramRun).GetFields(Instances))
            {
                if (ofSession.Contains(field.FieldType))
                    found.Add("UWProgramRun." + field.Name);
            }

            Check.Bool("current session: " + ofSession.Count + " classes hold a session", ofSession.Count > 50, true);
            Check.Str("current session: static or outliving a game in the core", string.Join(", ", found), "");

            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("current session: the engine's side", "skipped - no source tree");

                return;
            }

            List<string> holders = new List<string>();
            List<string> makers = new List<string>();
            SortedSet<string> keepers = new SortedSet<string>(StringComparer.Ordinal);

            foreach (string file in Directory.GetFiles(Path.Combine(root, "Assets", "UWScripts"), "*.cs", SearchOption.AllDirectories))
            {
                string code = s_commentOrString.Replace(File.ReadAllText(file), match => new string(' ', match.Length));

                foreach (Match made in s_madeSession.Matches(code))
                    makers.Add(Path.GetFileNameWithoutExtension(file) + (made.Groups[1].Value.Contains(".Program)") ? "" : " WITHOUT THE RUN"));

                if (s_staticSession.IsMatch(code))
                    holders.Add(Path.GetFileName(file));

                if (s_keptSession.IsMatch(code))
                    keepers.Add(Path.GetFileNameWithoutExtension(file));
            }

            Check.Str("current session: static on the engine's side in", string.Join(", ", holders), "");
            makers.Sort(StringComparer.Ordinal);
            Check.Str("current session: made on the engine's side in, with the program's run", string.Join(", ", makers),
                "UWLevelArt, UWRunningGame");
            Check.Str("current session: kept on the engine's side by", string.Join(", ", keepers),
                "UWAnimationExpiry, UWAttackPort, UWCastPort, UWCreaturePort, UWHandPortUw2, UWHitFeedback, UWLevelPort, UWLookService, UWMotionPort, "
                + "UWPendingSpell, UWPlayerMelee, UWPlayerMovement, UWPlayerTerrain, UWPlayerUseOn, UWRunningGame, UWToolUseUw2, "
                + "UWUsePort");
        }
    }
}
