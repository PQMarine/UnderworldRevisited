using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SCENE LINT: the scene's objects (UWSceneObjects) are handed on, not fetched. Only the files named here read the one
    /// common access, and a component that gets the scene handed is added through UWSceneObjects.Add - AddComponent alone
    /// would leave it without the scene, except in an Awake, whose components are taken along. Comments and strings are
    /// left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_sceneAccess = new Regex(@"\bUWProgramStart\s*\.\s*Scene\b", RegexOptions.Compiled);

        private static readonly Regex s_sceneClass = new Regex(@"\bclass\s+(\w+)\s*:\s*(\w+)", RegexOptions.Compiled);

        private static readonly Regex s_sceneAdded = new Regex(@"\b(?:AddComponent|PartOf)\s*<\s*(\w+)\s*>", RegexOptions.Compiled);

        private static void CheckSceneObjects()
        {
            Check.Group("Scene lint (the scene's objects are handed on)");

            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("scene", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> sources = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach (string path in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
                sources[Path.GetFileNameWithoutExtension(path)] = LintStripCommentsAndStrings(File.ReadAllText(path));

            HashSet<string> handed = SceneClasses(sources.Values);
            SortedSet<string> readers = new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> added = new SortedSet<string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> source in sources)
            {
                if (s_sceneAccess.IsMatch(source.Value))
                    readers.Add(source.Key);

                foreach (Match add in s_sceneAdded.Matches(source.Value))
                {
                    if (handed.Contains(add.Groups[1].Value))
                        added.Add(source.Key + " " + add.Groups[1].Value);
                }
            }

            if (handed.Count < 40)
                Check.Fail("scene: classes that get the scene handed", "only " + handed.Count + ", the lint does not see them");

            Check.Str("scene: files that read UWProgramStart.Scene", string.Join(", ", readers),
                "UWTestRuns");
            Check.Str("scene: components added past UWSceneObjects.Add (each in an Awake)", string.Join(", ", added),
                "UWCharacter UWInventory, UWGameUI UWConversationScreen, UWGameUI UWIntroPlayer, UWGameUI UWInventory, UWGameUI UWSoundPlayer, "
                + "UWGameUI UWWorldInputLoop, UWItemDrag UWInventory");
        }

        /// <summary>UWSceneBehaviour's classes, those of its classes too.</summary>
        private static HashSet<string> SceneClasses(IEnumerable<string> sources)
        {
            List<KeyValuePair<string, string>> bases = new List<KeyValuePair<string, string>>();

            foreach (string source in sources)
            {
                foreach (Match found in s_sceneClass.Matches(source))
                    bases.Add(new KeyValuePair<string, string>(found.Groups[1].Value, found.Groups[2].Value));
            }

            HashSet<string> classes = new HashSet<string>(StringComparer.Ordinal) { "UWSceneBehaviour" };
            bool more = true;

            while (more)
            {
                more = false;

                foreach (KeyValuePair<string, string> pair in bases)
                    more |= classes.Contains(pair.Value) && classes.Add(pair.Key);
            }

            return classes;
        }
    }
}
