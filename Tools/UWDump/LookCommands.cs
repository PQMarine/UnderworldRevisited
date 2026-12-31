using System;
using System.Collections.Generic;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The look sentences (UWLookCatalog): every sentence the game
    /// builds from the data when the player looks - names, items, piles, owners, enchantments,
    /// identify_inv's names, creatures, scenery, walls, keys and bones, the levels' objects. With
    /// --strings and a game-text pack the same sentences in that language and its grammar, so a
    /// translator sees what the names and their format give.
    /// </summary>
    public static partial class Program
    {
        /// <summary>
        /// uwdump looks [path] [family ...] [--hashes]: the lines "family key text", every family or
        /// the ones named; with --hashes only the count and hash per family, as the self-check pins
        /// them (Pins/look-strings.txt).
        /// </summary>
        private static int Looks(DumpContext context, List<string> args)
        {
            bool hashes = TakeFlag(args, "--hashes");
            HashSet<string> wanted = new HashSet<string>(args, StringComparer.OrdinalIgnoreCase);

            foreach (string family in wanted)
            {
                if (Array.IndexOf(UWLookCatalog.Families, family.ToLowerInvariant()) < 0)
                {
                    Console.Error.WriteLine("No family " + family + ". The families: " + string.Join(", ", UWLookCatalog.Families));

                    return 1;
                }
            }

            List<UWLookCatalog.Line> lines = UWLookCatalog.Build(context.Data);

            if (hashes)
            {
                foreach (KeyValuePair<string, string> pair in UWLookCatalog.Hashes(lines))
                {
                    if (wanted.Count == 0 || wanted.Contains(pair.Key))
                        Console.WriteLine(pair.Key + " = " + pair.Value);
                }

                return 0;
            }

            foreach (UWLookCatalog.Line line in lines)
            {
                if (wanted.Count == 0 || wanted.Contains(line.Family))
                    Console.WriteLine(line.Family + " " + line.Key + " " + OneLine(line.Text ?? "(none)"));
            }

            return 0;
        }
    }
}
