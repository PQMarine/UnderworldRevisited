using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The pins: checks that compare the current
    /// state of the code against a recorded one, so that a refactor which changes a byte of a
    /// save, a rule constant or a pixel of the composed HUD art is caught at once. Recorded with
    /// --record into Tools/UWSelfCheck/Pins; a run without that option compares. The save round
    /// trip (SaveRoundTripChecks) and the HUD art hashes (HudArtChecks) have files of their own;
    /// the pin files, the constant snapshot and the CRC stay here.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string PinsFolder = "Tools/UWSelfCheck/Pins";

        /// <summary>The folder of the pin files, or null outside the source tree.</summary>
        private static string GetPinsFolder()
        {
            string root = CheckContext.ProjectRoot;

            return root != null ? Path.Combine(root, PinsFolder.Replace('/', Path.DirectorySeparatorChar)) : null;
        }

        // ------------------------------------------------- constant snapshot

        /// <summary>
        /// EVERY CONSTANT of the engine-free layer, by name and value, against the recorded list
        /// in Pins/rule-constants.txt: the const fields and the static readonly scalars and
        /// primitive arrays (the tables). A refactor that moves a constant keeps its name in
        /// the list under the new type, so a renamed home shows as one line removed and one
        /// added; a changed value shows as a change. Re-record with --record after a change
        /// that is meant.
        /// </summary>
        private static void CheckConstants(CheckContext context)
        {
            Check.Group("Constant snapshot (every const and table of the engine-free layer)");

            // The scan is shared with uwdump constants (Tools/Shared/UWConstantScan), so
            // that command lists exactly what is pinned here.
            SortedDictionary<string, string> now = UWConstantScan.Scan(out int typesSkipped);

            ComparePins(context, "rule-constants.txt", "constants", now, line => line);

            if (typesSkipped > 0)
                Check.Fail("constants: every type readable", typesSkipped + " type(s) could not be reflected");
        }

        /// <summary>
        /// Compares a computed name-to-value map with a pin file (one "name = value" per line,
        /// sorted); with --record the file is written instead. familyOf groups the names for
        /// the pass lines, so a thousand matching entries print as a few lines.
        /// </summary>
        private static void ComparePins(CheckContext context, string file, string label,
            SortedDictionary<string, string> now, Func<string, string> familyOf)
        {
            string folder = GetPinsFolder();

            if (folder == null)
            {
                Check.Pass(label + ": pins", "no source tree here, nothing to compare");

                return;
            }

            string path = Path.Combine(folder, file);

            if (context.Record)
            {
                Directory.CreateDirectory(folder);

                StringBuilder text = new StringBuilder();

                foreach (KeyValuePair<string, string> entry in now)
                    text.Append(entry.Key).Append(" = ").Append(entry.Value).Append('\n');

                File.WriteAllText(path, text.ToString());
                Check.Pass(label + ": recorded", now.Count + " entries into " + PinsFolder + "/" + file);

                return;
            }

            if (!File.Exists(path))
            {
                Check.Fail(label + ": pin file " + PinsFolder + "/" + file, "missing - run once with --record");

                return;
            }

            Dictionary<string, string> pinned = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string line in File.ReadAllLines(path))
            {
                int at = line.IndexOf(" = ", StringComparison.Ordinal);

                if (at > 0)
                    pinned[line.Substring(0, at)] = line.Substring(at + 3);
            }

            List<string> changed = new List<string>();
            List<string> added = new List<string>();
            List<string> removed = new List<string>();
            SortedDictionary<string, int> families = new SortedDictionary<string, int>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> entry in now)
            {
                string pinnedValue;

                if (!pinned.TryGetValue(entry.Key, out pinnedValue))
                    added.Add(entry.Key);
                else if (pinnedValue != entry.Value)
                    changed.Add(entry.Key + ": now " + entry.Value + ", pinned " + pinnedValue);
                else
                {
                    string family = familyOf(entry.Key);
                    int count;

                    families.TryGetValue(family, out count);
                    families[family] = count + 1;
                }
            }

            foreach (string key in pinned.Keys)
                if (!now.ContainsKey(key))
                    removed.Add(key);

            if (familyOf == null || families.Count > 40)
                Check.Pass(label + ": entries as pinned", (now.Count - added.Count - changed.Count) + " of " + now.Count);
            else
                foreach (KeyValuePair<string, int> family in families)
                    Check.Pass(label + ": " + family.Key, family.Value + " as pinned");

            ReportPinList(label + ": changed", changed);
            ReportPinList(label + ": added (not pinned)", added);
            ReportPinList(label + ": removed (pinned, gone)", removed);
        }

        private static void ReportPinList(string name, List<string> entries)
        {
            if (entries.Count == 0)
                return;

            Check.Fail(name, entries.Count + " entr" + (entries.Count == 1 ? "y" : "ies") + " - re-record with --record if meant");

            for (int at = 0; at < entries.Count && at < 12; at++)
                Console.WriteLine("         " + entries[at]);

            if (entries.Count > 12)
                Console.WriteLine("         ... and " + (entries.Count - 12) + " more");
        }

        // ------------------------------------------------- CRC32

        private static uint[] s_crcTable;

        private static uint Crc32(byte[] bytes)
        {
            if (s_crcTable == null)
            {
                s_crcTable = new uint[256];

                for (uint at = 0; at < 256; at++)
                {
                    uint crc = at;

                    for (int bit = 0; bit < 8; bit++)
                        crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;

                    s_crcTable[at] = crc;
                }
            }

            uint result = 0xFFFFFFFFu;

            foreach (byte dataByte in bytes)
                result = s_crcTable[(result ^ dataByte) & 0xFF] ^ (result >> 8);

            return result ^ 0xFFFFFFFFu;
        }

        private static uint Crc32(UWPicture picture)
        {
            byte[] bytes = new byte[picture.Pixels.Length * 4];

            for (int at = 0; at < picture.Pixels.Length; at++)
            {
                UWColor32 colour = picture.Pixels[at];

                bytes[at * 4] = colour.R;
                bytes[(at * 4) + 1] = colour.G;
                bytes[(at * 4) + 2] = colour.B;
                bytes[(at * 4) + 3] = colour.A;
            }

            return Crc32(bytes);
        }

        private static uint Crc32(bool[] mask)
        {
            byte[] bytes = new byte[mask.Length];

            for (int at = 0; at < mask.Length; at++)
                bytes[at] = mask[at] ? (byte)1 : (byte)0;

            return Crc32(bytes);
        }

        private static uint Crc32(int[] values)
        {
            byte[] bytes = new byte[values.Length * 4];

            for (int at = 0; at < values.Length; at++)
            {
                bytes[at * 4] = (byte)values[at];
                bytes[(at * 4) + 1] = (byte)(values[at] >> 8);
                bytes[(at * 4) + 2] = (byte)(values[at] >> 16);
                bytes[(at * 4) + 3] = (byte)(values[at] >> 24);
            }

            return Crc32(bytes);
        }
    }
}
