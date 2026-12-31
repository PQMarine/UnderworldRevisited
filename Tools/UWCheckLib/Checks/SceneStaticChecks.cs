using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// NOTHING STATIC GIVES AN OBJECT OF THE SCENE: a component, the control scheme, a window or a screen is asked from the
    /// scene's objects (UWSceneObjects), which are handed on. A static Instance or Current beside them would be a second way
    /// with its own rule for when the object is there. What the scene's objects give is read from their source, so a new one
    /// counts by itself. The members left stand here with their reason. Comments and strings are left out.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>Class.Member and why it is static all the same.</summary>
        private static readonly Dictionary<string, string> s_sceneStatics = new Dictionary<string, string>
        {
            { "UWProgramStart.s_scene", "the one object the scenes hand themselves to" },
            { "UWProgramStart.Scene", "the one object the scenes hand themselves to" },

            { "UWCritterAnimator.s_live", "the list of all there are, kept by themselves" },
            { "UWCritterAnimator.Live", "the list of all there are, kept by themselves" },
            { "UWDoor.s_all", "the list of all there are, kept by themselves" },
            { "UWDoor.All", "the list of all there are, kept by themselves" },
            { "UWPickTarget.s_live", "the list of all there are, kept by themselves" },
            { "UWPickTarget.Live", "the list of all there are, kept by themselves" }
        };

        /// <summary>The classes whose members are the scene's objects.</summary>
        private static readonly string[] s_sceneGivers = { "UWSceneObjects", "UWSceneUw2", "UWModernUi" };

        private static readonly Regex s_sceneType = new Regex(@"\b(?:class|interface)\s+(\w+)(?:\s*:\s*(\w+))?", RegexOptions.Compiled);

        private static readonly Regex s_sceneGiven = new Regex(@"\bpublic\s+(\w+)\s+\w+\s*(?:=>|\{|$)", RegexOptions.Compiled | RegexOptions.Multiline);

        private static readonly Regex s_staticMember = new Regex(
            @"\bstatic\s+(?:readonly\s+)?(?!class\b)([\w.]+(?:<[^;={(]*>)?(?:\[\])?)\s+(\w+)\s*(?:=|;|\{)", RegexOptions.Compiled);

        private static readonly Regex s_typeName = new Regex(@"\w+(?![\w.])", RegexOptions.Compiled);

        private static void CheckSceneStatics()
        {
            Check.Group("Scene statics (nothing static gives an object of the scene)");

            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("scene statics", "no source tree here, nothing to check");

                return;
            }

            SortedDictionary<string, string> sources = new SortedDictionary<string, string>(StringComparer.Ordinal);

            foreach (string path in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
                sources[Path.GetFileNameWithoutExtension(path)] = LintStripCommentsAndStrings(File.ReadAllText(path));

            HashSet<string> ofScene = SceneTypes(sources);
            SortedSet<string> found = new SortedSet<string>(StringComparer.Ordinal);
            HashSet<string> met = new HashSet<string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> source in sources)
            {
                foreach (Match member in s_staticMember.Matches(source.Value))
                {
                    if (!s_typeName.Matches(member.Groups[1].Value).Any(type => ofScene.Contains(type.Value)))
                        continue;

                    string name = source.Key + "." + member.Groups[2].Value;

                    if (s_sceneStatics.ContainsKey(name))
                        met.Add(name);
                    else
                        found.Add(name);
                }
            }

            Check.Bool("scene statics: " + ofScene.Count + " types stand for an object of the scene",
                new[] { "UWSceneObjects", "UWControlScheme", "UWHelpWindow", "UWTextureCache", "UWMenuPointerUw2", "UWModernUi", "UWDoor", "IUWUiScheme" }
                    .All(ofScene.Contains), true);
            Check.Str("scene statics: static members that give one", string.Join(", ", found), "");
            Check.Str("scene statics: exceptions no longer needed",
                string.Join(", ", s_sceneStatics.Keys.Where(name => !met.Contains(name))), "");
        }

        /// <summary>The components, the classes the scene's objects are, and the types their public properties have, as far as
        /// the engine's side declares them.</summary>
        private static HashSet<string> SceneTypes(IDictionary<string, string> sources)
        {
            Dictionary<string, string> bases = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string source in sources.Values)
            {
                // A part of a class without its base does not take the base away.
                foreach (Match type in s_sceneType.Matches(source))
                {
                    if (type.Groups[2].Success || !bases.ContainsKey(type.Groups[1].Value))
                        bases[type.Groups[1].Value] = type.Groups[2].Value;
                }
            }

            HashSet<string> types = new HashSet<string>(StringComparer.Ordinal) { "MonoBehaviour", "ScriptableObject" };

            foreach (string giver in s_sceneGivers)
            {
                types.Add(giver);

                foreach (Match given in s_sceneGiven.Matches(sources[giver]))
                {
                    if (bases.ContainsKey(given.Groups[1].Value))
                        types.Add(given.Groups[1].Value);
                }
            }

            for (int before = 0; before != types.Count;)
            {
                before = types.Count;

                foreach (KeyValuePair<string, string> pair in bases)
                {
                    if (types.Contains(pair.Value))
                        types.Add(pair.Key);
                }
            }

            return types;
        }
    }
}
