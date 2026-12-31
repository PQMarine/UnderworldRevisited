#nullable enable

using System;
using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// ANOTHER MODS FOLDER FOR ONE RUN (for a tool that starts the game with a mod to try, such as the Underworld Editor
    /// (Avalonia)'s planned "Run in Underworld Revisited"): -mods followed by a folder, or -mods=folder, makes that folder
    /// the Mods folder for this start - its mods and its order.json - and leaves the player's own Mods folder alone. A
    /// relative folder counts from the working directory. No argument, or one without a folder: the normal Mods folder.
    /// </summary>
    public static class UWModFolderArgument
    {
        public const string Argument = "-mods";

        /// <summary>The folder the arguments name, as a full path; null for none.</summary>
        public static string? Find(string[] arguments, string workingDirectory)
        {
            for (int at = 0; at < arguments.Length; at++)
            {
                string argument = arguments[at];

                if (argument == null)
                    continue;

                string? folder = null;

                if (string.Equals(argument, Argument, StringComparison.OrdinalIgnoreCase))
                    folder = at + 1 < arguments.Length ? arguments[at + 1] : null;
                else if (argument.StartsWith(Argument + "=", StringComparison.OrdinalIgnoreCase))
                    folder = argument.Substring(Argument.Length + 1);

                if (string.IsNullOrWhiteSpace(folder) || folder.StartsWith("-", StringComparison.Ordinal))
                    continue;

                folder = folder.Trim().Trim('"');

                return Path.IsPathRooted(folder) || string.IsNullOrEmpty(workingDirectory)
                    ? Path.GetFullPath(folder)
                    : Path.GetFullPath(Path.Combine(workingDirectory, folder));
            }

            return null;
        }
    }
}
