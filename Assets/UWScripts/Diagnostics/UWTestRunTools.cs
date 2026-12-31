using System;
using System.IO;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>What the smoke run and the session trace both need before they have a scene: the command line and a copy of a save.</summary>
    internal static class UWTestRunTools
    {
        /// <summary>The value after an option of the program's command line, null without it.</summary>
        internal static string Argument(string option)
        {
            string[] args = Environment.GetCommandLineArgs();

            for (int at = 0; at + 1 < args.Length; at++)
                if (string.Equals(args[at], option, StringComparison.OrdinalIgnoreCase))
                    return args[at + 1];

            return null;
        }

        /// <summary>
        /// A save folder's files into another folder, as both runs start from it. THE NAMES
        /// WITH A TILDE FIRST: the fixed smoke save of the first game holds old files named like short names (UWR~1.JSO beside
        /// UWR.json). Copied in the folder's order onto a drive with short names on, the new UWR.json would get the short name
        /// UWR~1.JSO and the next copy would write the old file over it. A name with a tilde copied first is taken as it is,
        /// and the long names after it get short names still free.
        /// </summary>
        internal static void CopySaveFolder(string from, string to)
        {
            Directory.CreateDirectory(to);

            string[] files = Directory.GetFiles(from);

            foreach (bool tilde in new[] { true, false })
            {
                foreach (string file in files)
                {
                    string name = Path.GetFileName(file);

                    if (name.IndexOf('~') >= 0 == tilde)
                        File.Copy(file, Path.Combine(to, name), true);
                }
            }
        }
    }
}
