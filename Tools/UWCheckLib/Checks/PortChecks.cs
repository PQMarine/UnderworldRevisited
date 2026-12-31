using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PORT LINT: one name and one registration for the front end's roles. What the rules ask of a front end is a port: a
    /// core interface that a class in Assets/UWScripts implements is named IUW...Port (IUW...PortUw2 where the second game has
    /// its own), except the interfaces listed here with their reason; a listed one that nobody implements any more fails too,
    /// so the list stays exact. Every port of UWSessionPorts is registered by both games' front ends (UWFrontEndUw1,
    /// UWFrontEndUw2) and by nobody else; the program's port of the choices only by UWProgramStart. Comments and strings
    /// are left out. No pin file: the rule is the list.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string PortsFile = "UWSessionPorts.cs";

        private const string ProgramPortsFile = "UWProgramStart.cs";

        private static readonly string[] s_frontEndFiles = { "UWFrontEndUw1.cs", "UWFrontEndUw2.cs" };

        /// <summary>The core interfaces a Unity class implements without being a port, and why.</summary>
        private static readonly Dictionary<string, string> s_notPorts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "ICreatureView", "one per creature, handed to its actor, not a role of the front end" },
            { "IUWMessageSink", "an argument: where a rule's lines go" },
            { "IUWModernCharacter", "the modern interface's view of a game" },
            { "IUWModernMagic", "the modern interface's view of a game" },
            { "IUWModernMessages", "the modern interface's view of a game" },
            { "IUWModernClosable", "a window of the modern interface" },
            { "IUWMovementInput", "an argument: the frame's movement input" },
            { "IUWPickDecks", "an argument of the pick" },
            { "IUWPickDrawn", "an argument of the pick" },
            { "IUWTraceScene", "the trace run's own role" },
        };

        private static readonly Regex s_interfaceDeclared = new Regex(@"\binterface\s+(I\w+)", RegexOptions.Compiled);

        private static readonly Regex s_baseList = new Regex(@"\b(?:class|struct)\s+(\w+)(?:\s*<[^>{]*>)?\s*:\s*([^{]+)\{", RegexOptions.Compiled);

        private static readonly Regex s_word = new Regex(@"\w+", RegexOptions.Compiled);

        private static readonly Regex s_portName = new Regex(@"^IUW\w+Port(Uw2)?$", RegexOptions.Compiled);

        private static readonly Regex s_portProperty = new Regex(@"\bpublic\s+IUW\w+\?\s+(\w+)\s*\{\s*get;\s*set;\s*\}", RegexOptions.Compiled);

        private static readonly Regex s_portSet = new Regex(@"\bPorts\s*\.\s*(\w+)\s*=(?!=)", RegexOptions.Compiled);

        private static readonly Regex s_choicesSet = new Regex(@"\bProgram\s*\.\s*Choices\s*=(?!=)", RegexOptions.Compiled);

        private static void CheckPorts()
        {
            Check.Group("Port lint (the front end's roles are named Port, registered once by both games' front ends)");

            string root = CheckContext.ProjectRoot;
            string core = root != null ? Path.Combine(root, "Assets", "UWDataImport") : null;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (core == null || !Directory.Exists(core) || !Directory.Exists(scripts))
            {
                Check.Pass("ports", "no source tree here, nothing to check");

                return;
            }

            HashSet<string> coreInterfaces = new HashSet<string>(StringComparer.Ordinal);
            SortedSet<string> ports = new SortedSet<string>(StringComparer.Ordinal);

            foreach (string path in Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories))
            {
                string text = LintStripCommentsAndStrings(File.ReadAllText(path));

                foreach (Match declared in s_interfaceDeclared.Matches(text))
                    coreInterfaces.Add(declared.Groups[1].Value);

                if (Path.GetFileName(path) != PortsFile)
                    continue;

                foreach (Match property in s_portProperty.Matches(text))
                    ports.Add(property.Groups[1].Value);
            }

            SortedDictionary<string, string> misnamed = new SortedDictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> listedSeen = new HashSet<string>(StringComparer.Ordinal);
            Dictionary<string, SortedSet<string>> registered = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            List<string> elsewhere = new List<string>();
            int portClasses = 0;
            bool programSeen = false;

            foreach (string named in s_frontEndFiles)
                registered[named] = new SortedSet<string>(StringComparer.Ordinal);

            foreach (string path in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                string file = Path.GetFileName(path);
                string text = LintStripCommentsAndStrings(File.ReadAllText(path));

                foreach (Match type in s_baseList.Matches(text))
                {
                    foreach (Match word in s_word.Matches(type.Groups[2].Value))
                    {
                        string name = word.Value;

                        if (!coreInterfaces.Contains(name))
                            continue;

                        if (s_portName.IsMatch(name))
                            portClasses++;
                        else if (s_notPorts.ContainsKey(name))
                            listedSeen.Add(name);
                        else
                            misnamed[name] = type.Groups[1].Value;
                    }
                }

                foreach (Match set in s_portSet.Matches(text))
                {
                    if (registered.TryGetValue(file, out SortedSet<string> own))
                        own.Add(set.Groups[1].Value);
                    else
                        elsewhere.Add(file + " sets " + set.Groups[1].Value);
                }

                if (!s_choicesSet.IsMatch(text))
                    continue;

                if (file == ProgramPortsFile)
                    programSeen = true;
                else
                    elsewhere.Add(file + " sets the program's choices");
            }

            // A reader that finds nothing would pass everything.
            if (ports.Count == 0 || portClasses == 0)
                Check.Fail("ports: read", ports.Count + " ports in " + PortsFile + ", " + portClasses + " classes implementing one");
            else
                Check.Pass("ports: read", ports.Count + " ports at the session, " + portClasses + " classes implementing a port");

            if (misnamed.Count > 0)
            {
                foreach (KeyValuePair<string, string> one in misnamed)
                    Check.Fail("ports: " + one.Key, "a core interface implemented by " + one.Value + " in Assets/UWScripts is not named IUW...Port");
            }
            else
                Check.Pass("ports: names", "every role of the front end is named Port");

            foreach (KeyValuePair<string, string> one in s_notPorts)
            {
                if (listedSeen.Contains(one.Key))
                    Check.Pass("ports: " + one.Key, "no port: " + one.Value);
                else
                    Check.Fail("ports: " + one.Key, "is on the lint's list but nothing in Assets/UWScripts implements it - take it off");
            }

            foreach (string named in s_frontEndFiles)
            {
                List<string> missing = new List<string>();

                foreach (string port in ports)
                {
                    if (!registered[named].Contains(port))
                        missing.Add(port);
                }

                if (missing.Count > 0)
                    Check.Fail("ports: registered by " + named, "missing: " + string.Join(", ", missing));
                else
                    Check.Pass("ports: registered by " + named, "all " + ports.Count);
            }

            if (!programSeen)
                Check.Fail("ports: the program's choices", ProgramPortsFile + " does not register them");
            else
                Check.Pass("ports: the program's choices", "registered by " + ProgramPortsFile);

            if (elsewhere.Count > 0)
                Check.Fail("ports: registered anywhere else", string.Join(", ", elsewhere));
            else
                Check.Pass("ports: registered anywhere else", "nowhere");
        }
    }
}
