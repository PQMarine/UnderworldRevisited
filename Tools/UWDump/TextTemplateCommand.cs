using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>The template of the port's own texts - needs no game data, so it skips the load.</summary>
    public static partial class Program
    {
        /// <summary>
        /// uwdump text-template &lt;code&gt; [--out file] [--from existing.tsv]:
        /// the port's own texts (UWTextEnglish, about 870) with their ids and the English as
        /// a language file to translate into &lt;code&gt;.tsv - the same bytes as the editor menu
        /// Underworld Revisited / Text / Write the English texts (both UWTextTemplate.English). With
        /// --from a translation is brought up to date instead (UWTextTemplate.Update): its lines kept as
        /// written, the ids it lacks added as comments with their English ("# id TAB English" - remove
        /// the "# " and translate), the ids the table no longer knows listed on stderr and kept at the end
        /// as "# obsolete: ..." comments. Exit 0; 1 for a wrong call, 2 for a --from file that cannot be read.
        /// </summary>
        private static int TextTemplate(DumpContext context, List<string> args)
        {
            string outputPath = TakeOption(args, "--out");
            string from = TakeOption(args, "--from");

            if (args.Count < 1 || !IsLanguageCode(args[0]))
            {
                Console.Error.WriteLine("Which language? A code of letters, digits, - and _, for example: uwdump text-template fr --out fr.tsv");

                return 1;
            }

            string code = args[0];
            string text;
            string report;

            if (from == null)
            {
                text = UWTextTemplate.English();
                report = UWText.TextIds.Count + " texts in English to translate into " + code;
            }
            else
            {
                string existing;

                try
                {
                    existing = File.ReadAllText(from, new UTF8Encoding(false, true));
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine("Cannot read " + from + " as UTF-8: " + error.Message);

                    return 2;
                }

                UWTextTemplate.Result result = UWTextTemplate.Update(existing);

                text = result.Text;
                report = from + " brought up to date: " + result.Kept + " lines kept, " + result.Added.Count
                    + " new ids added as comments with their English, " + result.Obsolete.Count + " obsolete";

                foreach (string id in result.Added)
                    Console.Error.WriteLine("  new: " + id);

                foreach (string id in result.Obsolete)
                    Console.Error.WriteLine("  obsolete: " + id);

                foreach (string problem in result.Problems)
                    Console.Error.WriteLine("  " + problem);
            }

            byte[] encoded = new UTF8Encoding(false).GetBytes(text);

            if (outputPath != null)
            {
                File.WriteAllBytes(outputPath, encoded);
                report += ", written to " + outputPath;
            }
            else
            {
                using (Stream stdout = Console.OpenStandardOutput())
                    stdout.Write(encoded, 0, encoded.Length);
            }

            Console.Error.WriteLine(report);

            return 0;
        }
    }
}
