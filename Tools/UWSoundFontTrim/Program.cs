using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Cuts a SoundFont 2 file down to a list of presets.
    ///
    /// WHY: the General MIDI music path (UWGmMusicDriver) ships a soundfont so it works out of the
    /// box. FluidR3_GM (Frank Wen, MIT) is 140 MB; the pieces of the two games use only a few
    /// dozen of its presets, so the shipped file keeps those and the drum kit and nothing else.
    ///
    /// HOW: the preset headers of the wanted presets are kept with their zones; every instrument
    /// they reach is kept with its zones, every sample those reach (and the other half of a stereo
    /// pair) is copied with the 46 zero points the format wants after each sample. All indices are
    /// renumbered; nothing inside a zone is changed, so the kept presets sound as in the full file.
    /// Only 16-bit data is copied (an sm24 chunk is dropped).
    ///
    /// A preset can be limited to some keys (bank:preset=key,key,...): then only its zones and
    /// those of its instruments whose key range takes one of the keys stay. That is for the drum
    /// kit, of which the pieces play a few drums - the whole kit alone is 11 MB. A key may be a range
    /// (40-52), and @file reads the presets from a file, one to a line, # starting a comment:
    /// presets.txt beside this file is the list of the shipped soundfont. The self-check (AudioMix)
    /// fails when a piece of either game plays a preset or a key the shipped file does not have.
    ///
    ///   uwsoundfonttrim &lt;in.sf2&gt; &lt;out.sf2&gt; &lt;bank:preset[=key,...]&gt; ...
    ///   uwsoundfonttrim FluidR3_GM.sf2 UWGeneralMidi.sf2 @presets.txt
    /// </summary>
    internal static class Program
    {
        private const int GeneratorInstrument = 41;

        private const int GeneratorSampleId = 53;

        private const int GeneratorKeyRange = 43;

        private const int SamplePadding = 46;

        private sealed class Chunk
        {
            public string Id;

            public byte[] Data;
        }

        private static int Main(string[] args)
        {
            if (args.Length < 3)
            {
                Console.WriteLine("uwsoundfonttrim <in.sf2> <out.sf2> <bank:preset> ...");

                return 1;
            }

            HashSet<int> wanted = new HashSet<int>();
            Dictionary<int, HashSet<int>> wantedKeys = new Dictionary<int, HashSet<int>>();

            foreach (string preset in ReadPresets(args))
            {
                string[] argParts = preset.Split('=');
                string[] parts = argParts[0].Split(':');
                int id = (int.Parse(parts[0]) << 16) | int.Parse(parts[1]);

                wanted.Add(id);

                if (argParts.Length > 1)
                {
                    HashSet<int> keys = new HashSet<int>();

                    foreach (string range in argParts[1].Split(','))
                    {
                        string[] ends = range.Split('-');

                        for (int key = int.Parse(ends[0]); key <= int.Parse(ends[ends.Length - 1]); key++)
                            keys.Add(key);
                    }

                    wantedKeys[id] = keys;
                }
            }

            byte[] file = File.ReadAllBytes(args[0]);

            if (Encoding.ASCII.GetString(file, 0, 4) != "RIFF" || Encoding.ASCII.GetString(file, 8, 4) != "sfbk")
            {
                Console.WriteLine("not a SoundFont 2 file: " + args[0]);

                return 1;
            }

            Dictionary<string, Chunk> lists = new Dictionary<string, Chunk>();
            Dictionary<string, byte[]> chunks = new Dictionary<string, byte[]>();

            ReadChunks(file, 12, file.Length, lists, chunks);

            byte[] samples = chunks["smpl"];
            byte[] phdr = chunks["phdr"];
            byte[] pbag = chunks["pbag"];
            byte[] pmod = chunks["pmod"];
            byte[] pgen = chunks["pgen"];
            byte[] inst = chunks["inst"];
            byte[] ibag = chunks["ibag"];
            byte[] imod = chunks["imod"];
            byte[] igen = chunks["igen"];
            byte[] shdr = chunks["shdr"];

            // Presets: 38 bytes each, the last one is the terminal EOP record.
            int presetCount = (phdr.Length / 38) - 1;
            List<int> keptPresets = new List<int>();
            Dictionary<int, HashSet<int>> presetKeys = new Dictionary<int, HashSet<int>>();

            for (int preset = 0; preset < presetCount; preset++)
            {
                int program = U16(phdr, (preset * 38) + 20);
                int bank = U16(phdr, (preset * 38) + 22);
                int id = (bank << 16) | program;

                if (!wanted.Remove(id))
                    continue;

                keptPresets.Add(preset);

                if (wantedKeys.TryGetValue(id, out HashSet<int> keys))
                    presetKeys[preset] = keys;
            }

            foreach (int missing in wanted)
                Console.WriteLine("not in the file: " + (missing >> 16) + ":" + (missing & 0xFFFF));

            // Instruments reached from the kept presets.
            List<int> keptInstruments = new List<int>();
            Dictionary<int, int> instrumentMap = new Dictionary<int, int>();

            // An instrument reached only from key-limited presets takes their keys; one reached
            // from any other preset stays whole (null).
            Dictionary<int, HashSet<int>> instrumentKeys = new Dictionary<int, HashSet<int>>();

            foreach (int preset in keptPresets)
            {
                presetKeys.TryGetValue(preset, out HashSet<int> keys);

                for (int bag = U16(phdr, (preset * 38) + 24); bag < U16(phdr, ((preset + 1) * 38) + 24); bag++)
                {
                    if (!ZoneTakes(pgen, U16(pbag, bag * 4), U16(pbag, (bag + 1) * 4), keys))
                        continue;

                    for (int gen = U16(pbag, bag * 4); gen < U16(pbag, (bag + 1) * 4); gen++)
                    {
                        if (U16(pgen, gen * 4) != GeneratorInstrument)
                            continue;

                        int instrument = U16(pgen, (gen * 4) + 2);

                        if (!instrumentMap.ContainsKey(instrument))
                        {
                            instrumentMap[instrument] = keptInstruments.Count;
                            keptInstruments.Add(instrument);
                            instrumentKeys[instrument] = keys;
                        }
                        else if (keys == null)
                        {
                            instrumentKeys[instrument] = null;
                        }
                        else if (instrumentKeys[instrument] != null)
                        {
                            instrumentKeys[instrument] = new HashSet<int>(instrumentKeys[instrument]);
                            instrumentKeys[instrument].UnionWith(keys);
                        }
                    }
                }
            }

            // Samples reached from the kept instruments, with the other half of a stereo pair.
            List<int> keptSamples = new List<int>();
            Dictionary<int, int> sampleMap = new Dictionary<int, int>();

            foreach (int instrument in keptInstruments)
            {
                for (int bag = U16(inst, (instrument * 22) + 20); bag < U16(inst, ((instrument + 1) * 22) + 20); bag++)
                {
                    if (!ZoneTakes(igen, U16(ibag, bag * 4), U16(ibag, (bag + 1) * 4), instrumentKeys[instrument]))
                        continue;

                    for (int gen = U16(ibag, bag * 4); gen < U16(ibag, (bag + 1) * 4); gen++)
                    {
                        if (U16(igen, gen * 4) == GeneratorSampleId)
                            KeepSample(shdr, U16(igen, (gen * 4) + 2), keptSamples, sampleMap);
                    }
                }
            }

            // New sample data and headers.
            MemoryStream smpl = new MemoryStream();
            MemoryStream shdrOut = new MemoryStream();

            foreach (int sample in keptSamples)
            {
                int headerOffset = sample * 46;
                uint start = U32(shdr, headerOffset + 20);
                uint end = U32(shdr, headerOffset + 24);
                uint loopStart = U32(shdr, headerOffset + 28);
                uint loopEnd = U32(shdr, headerOffset + 32);
                uint newStart = (uint)(smpl.Length / 2);

                smpl.Write(samples, (int)(start * 2), (int)((end - start) * 2));
                smpl.Write(new byte[SamplePadding * 2], 0, SamplePadding * 2);

                byte[] header = new byte[46];
                Array.Copy(shdr, headerOffset, header, 0, 46);
                Put32(header, 20, newStart);
                Put32(header, 24, newStart + (end - start));
                Put32(header, 28, newStart + (loopStart - start));
                Put32(header, 32, newStart + (loopEnd - start));

                int link = U16(shdr, headerOffset + 42);
                int type = U16(shdr, headerOffset + 44);

                Put16(header, 42, (type & 0x0E) != 0 && sampleMap.TryGetValue(link, out int newLink) ? newLink : 0);
                shdrOut.Write(header, 0, 46);
            }

            byte[] eos = new byte[46];
            Encoding.ASCII.GetBytes("EOS").CopyTo(eos, 0);
            shdrOut.Write(eos, 0, 46);

            // Instruments with their zones; the sample generator renumbered.
            MemoryStream instOut = new MemoryStream();
            MemoryStream ibagOut = new MemoryStream();
            MemoryStream imodOut = new MemoryStream();
            MemoryStream igenOut = new MemoryStream();

            foreach (int instrument in keptInstruments)
            {
                byte[] header = new byte[22];
                Array.Copy(inst, instrument * 22, header, 0, 22);
                Put16(header, 20, (int)(ibagOut.Length / 4));
                instOut.Write(header, 0, 22);

                for (int bag = U16(inst, (instrument * 22) + 20); bag < U16(inst, ((instrument + 1) * 22) + 20); bag++)
                {
                    if (!ZoneTakes(igen, U16(ibag, bag * 4), U16(ibag, (bag + 1) * 4), instrumentKeys[instrument]))
                        continue;

                    WriteBag(ibagOut, igenOut, imodOut);
                    CopyGenerators(igen, U16(ibag, bag * 4), U16(ibag, (bag + 1) * 4), GeneratorSampleId, sampleMap, igenOut);
                    imodOut.Write(imod, U16(ibag, (bag * 4) + 2) * 10, (U16(ibag, ((bag + 1) * 4) + 2) - U16(ibag, (bag * 4) + 2)) * 10);
                }
            }

            WriteTerminal(instOut, 22, "EOI", 20, (int)(ibagOut.Length / 4));
            WriteBag(ibagOut, igenOut, imodOut);
            igenOut.Write(new byte[4], 0, 4);
            imodOut.Write(new byte[10], 0, 10);

            // Presets with their zones; the instrument generator renumbered.
            MemoryStream phdrOut = new MemoryStream();
            MemoryStream pbagOut = new MemoryStream();
            MemoryStream pmodOut = new MemoryStream();
            MemoryStream pgenOut = new MemoryStream();

            foreach (int preset in keptPresets)
            {
                byte[] header = new byte[38];
                Array.Copy(phdr, preset * 38, header, 0, 38);
                Put16(header, 24, (int)(pbagOut.Length / 4));
                phdrOut.Write(header, 0, 38);

                presetKeys.TryGetValue(preset, out HashSet<int> keys);

                for (int bag = U16(phdr, (preset * 38) + 24); bag < U16(phdr, ((preset + 1) * 38) + 24); bag++)
                {
                    if (!ZoneTakes(pgen, U16(pbag, bag * 4), U16(pbag, (bag + 1) * 4), keys))
                        continue;

                    WriteBag(pbagOut, pgenOut, pmodOut);
                    CopyGenerators(pgen, U16(pbag, bag * 4), U16(pbag, (bag + 1) * 4), GeneratorInstrument, instrumentMap, pgenOut);
                    pmodOut.Write(pmod, U16(pbag, (bag * 4) + 2) * 10, (U16(pbag, ((bag + 1) * 4) + 2) - U16(pbag, (bag * 4) + 2)) * 10);
                }
            }

            WriteTerminal(phdrOut, 38, "EOP", 24, (int)(pbagOut.Length / 4));
            WriteBag(pbagOut, pgenOut, pmodOut);
            pgenOut.Write(new byte[4], 0, 4);
            pmodOut.Write(new byte[10], 0, 10);

            // Write: INFO as it was, the new sdta and pdta.
            using (FileStream output = File.Create(args[1]))
            {
                MemoryStream body = new MemoryStream();
                body.Write(Encoding.ASCII.GetBytes("sfbk"), 0, 4);
                WriteList(body, "INFO", lists["INFO"].Data);

                MemoryStream sdta = new MemoryStream();
                WriteChunk(sdta, "smpl", smpl.ToArray());
                WriteList(body, "sdta", sdta.ToArray());

                MemoryStream pdta = new MemoryStream();
                WriteChunk(pdta, "phdr", phdrOut.ToArray());
                WriteChunk(pdta, "pbag", pbagOut.ToArray());
                WriteChunk(pdta, "pmod", pmodOut.ToArray());
                WriteChunk(pdta, "pgen", pgenOut.ToArray());
                WriteChunk(pdta, "inst", instOut.ToArray());
                WriteChunk(pdta, "ibag", ibagOut.ToArray());
                WriteChunk(pdta, "imod", imodOut.ToArray());
                WriteChunk(pdta, "igen", igenOut.ToArray());
                WriteChunk(pdta, "shdr", shdrOut.ToArray());
                WriteList(body, "pdta", pdta.ToArray());

                WriteChunk(output, "RIFF", body.ToArray());
            }

            Console.WriteLine(keptPresets.Count + " presets, " + keptInstruments.Count + " instruments, "
                + keptSamples.Count + " samples, " + new FileInfo(args[1]).Length + " bytes");

            return 0;
        }

        /// <summary>The presets of the command line from the third argument on, an @file replaced by its lines.</summary>
        private static List<string> ReadPresets(string[] args)
        {
            List<string> presets = new List<string>();

            for (int arg = 2; arg < args.Length; arg++)
            {
                if (!args[arg].StartsWith("@"))
                {
                    presets.Add(args[arg]);

                    continue;
                }

                foreach (string line in File.ReadAllLines(args[arg].Substring(1)))
                {
                    string preset = line.Split('#')[0].Trim();

                    if (preset.Length > 0)
                        presets.Add(preset);
                }
            }

            return presets;
        }

        private static void ReadChunks(byte[] file, int start, int end, Dictionary<string, Chunk> lists, Dictionary<string, byte[]> chunks)
        {
            int at = start;

            while (at + 8 <= end)
            {
                string id = Encoding.ASCII.GetString(file, at, 4);
                int length = (int)U32(file, at + 4);

                if (id == "LIST")
                {
                    string type = Encoding.ASCII.GetString(file, at + 8, 4);
                    byte[] data = new byte[length - 4];
                    Array.Copy(file, at + 12, data, 0, data.Length);
                    lists[type] = new Chunk { Id = type, Data = data };
                    ReadChunks(file, at + 12, at + 8 + length, lists, chunks);
                }
                else
                {
                    byte[] data = new byte[length];
                    Array.Copy(file, at + 8, data, 0, length);
                    chunks[id] = data;
                }

                at += 8 + length + (length & 1);
            }
        }

        /// <summary>Whether a zone stays under a key limit: always without a limit or without a
        /// key range of its own (a global zone has none), else when the range takes a key.</summary>
        private static bool ZoneTakes(byte[] gen, int from, int to, HashSet<int> keys)
        {
            if (keys == null)
                return true;

            for (int genIndex = from; genIndex < to; genIndex++)
            {
                if (U16(gen, genIndex * 4) != GeneratorKeyRange)
                    continue;

                int low = gen[(genIndex * 4) + 2];
                int high = gen[(genIndex * 4) + 3];

                foreach (int key in keys)
                {
                    if (key >= low && key <= high)
                        return true;
                }

                return false;
            }

            return true;
        }

        private static void KeepSample(byte[] shdr, int sample, List<int> kept, Dictionary<int, int> map)
        {
            if (map.ContainsKey(sample))
                return;

            map[sample] = kept.Count;
            kept.Add(sample);

            // A left or right half pulls in its partner (sample types 2 and 4, linked by index).
            int type = U16(shdr, (sample * 46) + 44);

            if ((type & 0x06) != 0)
                KeepSample(shdr, U16(shdr, (sample * 46) + 42), kept, map);
        }

        private static void CopyGenerators(byte[] gen, int from, int to, int indexGenerator, Dictionary<int, int> map, MemoryStream output)
        {
            for (int genIndex = from; genIndex < to; genIndex++)
            {
                byte[] genRecord = new byte[4];
                Array.Copy(gen, genIndex * 4, genRecord, 0, 4);

                if (U16(genRecord, 0) == indexGenerator)
                    Put16(genRecord, 2, map[U16(genRecord, 2)]);

                output.Write(genRecord, 0, 4);
            }
        }

        private static void WriteBag(MemoryStream bag, MemoryStream gen, MemoryStream mod)
        {
            byte[] bagRecord = new byte[4];
            Put16(bagRecord, 0, (int)(gen.Length / 4));
            Put16(bagRecord, 2, (int)(mod.Length / 10));
            bag.Write(bagRecord, 0, 4);
        }

        private static void WriteTerminal(MemoryStream output, int size, string name, int bagOffset, int bag)
        {
            byte[] record = new byte[size];
            Encoding.ASCII.GetBytes(name).CopyTo(record, 0);
            Put16(record, bagOffset, bag);
            output.Write(record, 0, size);
        }

        private static void WriteChunk(Stream output, string id, byte[] data)
        {
            byte[] header = new byte[8];
            Encoding.ASCII.GetBytes(id).CopyTo(header, 0);
            Put32(header, 4, (uint)data.Length);
            output.Write(header, 0, 8);
            output.Write(data, 0, data.Length);

            if ((data.Length & 1) != 0)
                output.WriteByte(0);
        }

        private static void WriteList(Stream output, string type, byte[] data)
        {
            byte[] body = new byte[data.Length + 4];
            Encoding.ASCII.GetBytes(type).CopyTo(body, 0);
            Array.Copy(data, 0, body, 4, data.Length);
            WriteChunk(output, "LIST", body);
        }

        private static int U16(byte[] data, int at) => data[at] | (data[at + 1] << 8);

        private static uint U32(byte[] data, int at) => (uint)(data[at] | (data[at + 1] << 8) | (data[at + 2] << 16) | (data[at + 3] << 24));

        private static void Put16(byte[] data, int at, int value)
        {
            data[at] = (byte)value;
            data[at + 1] = (byte)(value >> 8);
        }

        private static void Put32(byte[] data, int at, uint value)
        {
            data[at] = (byte)value;
            data[at + 1] = (byte)(value >> 8);
            data[at + 2] = (byte)(value >> 16);
            data[at + 3] = (byte)(value >> 24);
        }
    }
}
