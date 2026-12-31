#nullable enable

using System.Collections.Generic;
using System.IO;

namespace UWDataImport.Audio
{
    /// <summary>
    /// A piece of music in XMI format (Extended MIDI of the Miles Sound library) from the
    /// "sound" folder. The game documentation only says "TODO tear exult engine apart" about it -
    /// but the format itself is an ordinary IFF and well enough known.
    ///
    /// Structure:
    ///   FORM XDIR   contains INFO with the number of sequences
    ///   CAT  XMID   contains one FORM XMID per sequence with
    ///                 TIMB  the instruments used (program/bank per entry)
    ///                 EVNT  the events
    ///
    /// Two things distinguish XMI from ordinary MIDI, and both are
    /// handled here:
    /// - The delay before an event is stored as a series of 0x7F bytes plus one
    ///   remainder byte, not as the usual variable length.
    /// - A note-on carries its DURATION directly after it; there is no separate note-off.
    ///
    /// This class reads the structure and the events. It plays nothing itself - playback
    /// is UWXmiSequencer driving UWAdlibMusicDriver with the AdLib timbres from UW.AD
    /// (the MT-32 timbres in UW.MT are not used).
    /// </summary>
    public class UWXmi
    {
        public struct Timbre
        {
            public byte Patch;

            public byte Bank;
        }

        public struct Note
        {
            /// <summary>Start time in XMI ticks since the start of the sequence.</summary>
            public int StartTick;

            /// <summary>Duration in ticks - in XMI part of the note-on event.</summary>
            public int DurationTicks;

            public byte Channel;

            public byte Key;

            public byte Velocity;
        }

        /// <summary>
        /// A MIDI event for the sequencer (UWXmiSequencer). A note-on with
        /// duration becomes two: the note-on and a note-off at start plus duration. A
        /// meta event carries status 0xFF, the type in Data1 and, for tempo (0x51), the value
        /// in Tempo.
        /// </summary>
        public struct Event
        {
            public int Tick;

            public byte Status;

            public byte Data1;

            public byte Data2;

            public int Tempo;
        }

        public class Sequence
        {
            public List<Timbre> Timbres = new List<Timbre>();

            public List<Note> Notes = new List<Note>();

            /// <summary>All events in time order, note-offs before everything else on the same
            /// tick, for playback.</summary>
            public List<Event> Events = new List<Event>();

            /// <summary>Length in ticks, derived from the last event.</summary>
            public int LengthTicks;
        }

        private readonly List<Sequence> _sequences = new List<Sequence>();

        public IReadOnlyList<Sequence> Sequences => _sequences;

        public bool IsLoaded { get; private set; }

        public UWXmi(string fileName)
        {
            if (!File.Exists(fileName))
                return;

            byte[] data = File.ReadAllBytes(fileName);

            // Collect all FORM XMID chunks; each one is a sequence.
            for (int cursor = 0; cursor + 12 <= data.Length; cursor++)
            {
                if (!IsTag(data, cursor, "FORM") || !IsTag(data, cursor + 8, "XMID"))
                    continue;

                int length = ReadBigEndian32(data, cursor + 4);
                Sequence sequence = ReadSequence(data, cursor + 12, System.Math.Min(cursor + 8 + length, data.Length));

                _sequences.Add(sequence);
            }

            IsLoaded = _sequences.Count > 0;
        }

        private static Sequence ReadSequence(byte[] data, int start, int end)
        {
            Sequence sequence = new Sequence();
            int cursor = start;

            while (cursor + 8 <= end)
            {
                string tag = ReadTag(data, cursor);
                int length = ReadBigEndian32(data, cursor + 4);
                int payload = cursor + 8;

                if (tag == "TIMB")
                {
                    // First word is the count, then two bytes each for program and bank.
                    if (payload + 1 < data.Length)
                    {
                        int count = data[payload] | (data[payload + 1] << 8);

                        for (int index = 0; index < count; index++)
                        {
                            int offset = payload + 2 + (index * 2);

                            if (offset + 1 >= data.Length)
                                break;

                            sequence.Timbres.Add(new Timbre
                            {
                                Patch = data[offset],
                                Bank = data[offset + 1]
                            });
                        }
                    }
                }
                else if (tag == "EVNT")
                {
                    ReadEvents(data, payload, System.Math.Min(payload + length, end), sequence);
                }

                // IFF chunks are padded to an even length.
                cursor = payload + length + (length & 1);
            }

            return sequence;
        }

        private static void ReadEvents(byte[] data, int start, int end, Sequence sequence)
        {
            int cursor = start;
            int tick = 0;

            // For the time order: note-offs first, then the rest in file order.
            List<KeyValuePair<long, Event>> ordered = new List<KeyValuePair<long, Event>>();
            int serial = 0;

            void Add(Event midiEvent, bool noteOff)
            {
                long key = ((long)midiEvent.Tick << 24) | ((noteOff ? 0L : 1L) << 23) | (uint)(serial++ & 0x7FFFFF);
                ordered.Add(new KeyValuePair<long, Event>(key, midiEvent));
            }

            while (cursor < end)
            {
                byte dataByte = data[cursor];

                // Delay: any number of 0x7F, then a value below 0x80 as the remainder.
                if (dataByte < 0x80)
                {
                    tick += dataByte;
                    cursor++;

                    while (dataByte == 0x7F && cursor < end && data[cursor] < 0x80)
                    {
                        dataByte = data[cursor];
                        tick += dataByte;
                        cursor++;
                    }

                    continue;
                }

                int status = dataByte;
                cursor++;

                if (status == 0xFF)
                {
                    // Meta event: type, then length as a variable-length number.
                    if (cursor >= end)
                        break;

                    int metaType = data[cursor++];
                    int metaLength = ReadVariableLength(data, ref cursor, end);

                    if (metaType == 0x51 && metaLength == 3 && cursor + 2 < data.Length)
                    {
                        Add(new Event
                        {
                            Tick = tick,
                            Status = 0xFF,
                            Data1 = 0x51,
                            Tempo = (data[cursor] << 16) | (data[cursor + 1] << 8) | data[cursor + 2]
                        }, false);
                    }

                    cursor += metaLength;

                    if (metaType == 0x2F)
                    {
                        Add(new Event { Tick = tick, Status = 0xFF, Data1 = 0x2F }, false);
                        break;
                    }

                    continue;
                }

                int command = status & 0xF0;
                byte channel = (byte)(status & 0x0F);

                if (command == 0x90)
                {
                    // Note-on: key, velocity, then the duration as a variable-length number. That
                    // is exactly the XMI peculiarity - there is no note-off.
                    if (cursor + 1 >= end)
                        break;

                    byte key = data[cursor++];
                    byte velocity = data[cursor++];
                    int duration = ReadVariableLength(data, ref cursor, end);

                    sequence.Notes.Add(new Note
                    {
                        StartTick = tick,
                        DurationTicks = duration,
                        Channel = channel,
                        Key = key,
                        Velocity = velocity
                    });

                    Add(new Event { Tick = tick, Status = (byte)status, Data1 = key, Data2 = velocity }, false);
                    Add(new Event { Tick = tick + duration, Status = (byte)(0x80 | channel), Data1 = key, Data2 = 0 }, true);

                    if (tick + duration > sequence.LengthTicks)
                        sequence.LengthTicks = tick + duration;
                }
                else if (command == 0xC0 || command == 0xD0)
                {
                    // Program change and channel pressure have one data byte.
                    if (cursor < end)
                        Add(new Event { Tick = tick, Status = (byte)status, Data1 = data[cursor] }, false);

                    cursor++;
                }
                else if (command == 0xF0)
                {
                    // System exclusive - length as a variable-length number.
                    int length = ReadVariableLength(data, ref cursor, end);
                    cursor += length;
                }
                else
                {
                    // Everything else has two data bytes.
                    if (cursor + 1 < end)
                    {
                        Add(new Event
                        {
                            Tick = tick,
                            Status = (byte)status,
                            Data1 = data[cursor],
                            Data2 = data[cursor + 1]
                        }, false);
                    }

                    cursor += 2;
                }
            }

            ordered.Sort((left, right) => left.Key.CompareTo(right.Key));

            foreach (KeyValuePair<long, Event> pair in ordered)
                sequence.Events.Add(pair.Value);
        }

        private static int ReadVariableLength(byte[] data, ref int cursor, int end)
        {
            int result = 0;

            while (cursor < end)
            {
                byte dataByte = data[cursor++];
                result = (result << 7) | (dataByte & 0x7F);

                if ((dataByte & 0x80) == 0)
                    break;
            }

            return result;
        }

        private static bool IsTag(byte[] data, int offset, string tag)
        {
            if (offset + tag.Length > data.Length)
                return false;

            for (int index = 0; index < tag.Length; index++)
            {
                if (data[offset + index] != tag[index])
                    return false;
            }

            return true;
        }

        private static string ReadTag(byte[] data, int offset)
        {
            char[] tag = new char[4];

            for (int index = 0; index < 4; index++)
                tag[index] = (char)data[offset + index];

            return new string(tag);
        }

        /// <summary>IFF lengths are stored most significant byte first.</summary>
        private static int ReadBigEndian32(byte[] data, int offset)
        {
            return (data[offset] << 24) | (data[offset + 1] << 16)
                | (data[offset + 2] << 8) | data[offset + 3];
        }
    }
}
