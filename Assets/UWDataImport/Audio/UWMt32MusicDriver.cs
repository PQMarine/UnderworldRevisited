#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace UWDataImport.Audio
{
    /// <summary>
    /// The game's MT-32 music (UW*.XMI) on the MT-32 itself, emulated by Munt's libmt32emu
    /// (LGPL 2.1 or later), which ships as its own unmodified native library (mt32emu.dll,
    /// libmt32emu.so) and is only called through its C interface - nothing of it is compiled into
    /// our code. The emulation needs the ROMs of a real unit, which belong to Roland and never
    /// ship: the player puts them into a folder (FindRoms).
    ///
    /// The pieces are written for this device (see UWGmMusicDriver), so the events pass as they
    /// are, apart from the Miles driver's own XMIDI controllers 110-120, which UWXmiSequencer
    /// drops before they get here.
    ///
    /// THE INSTRUMENT CHANNEL: the game plays the mandolin and the flute on a channel the
    /// MT-32 does not receive (only 2-10 by default). UW.EXE gets a channel from the Miles
    /// driver for it (PlayMusicalInstrument_seg014_1195), which locks one of the music's: the
    /// music on it falls silent while the instrument plays and gets its sound back afterwards. So
    /// here: events on a channel the device does not receive lock the highest part (channel 9),
    /// the music's events for it only update a shadow of program, volume, pan, expression and
    /// bend, and ReleaseLockedChannel gives the part back with that state.
    /// </summary>
    public sealed class UWMt32MusicDriver : IUWRenderingMidiDriver, IDisposable
    {
        private const string Library = "mt32emu";

        private const int AddedControlRom = 1;

        private const int AddedPcmRom = 2;

        private const int QualityGood = 2;

        /// <summary>The part an instrument borrows: MIDI channel 9, the MT-32's part 8.</summary>
        private const int LockedPart = 8;

        /// <summary>The machines whose ROMs are taken, best first: the MT-32 of 1990-1992 the game
        /// was written for, then the later and the compatible units.</summary>
        private static readonly string[] s_machines =
        {
            "mt32_1_07", "mt32_1_06", "mt32_1_05", "mt32_1_04", "mt32_bluer",
            "mt32_2_07", "mt32_2_06", "mt32_2_04", "mt32_2_03",
            "cm32l_1_02", "cm32l_1_00", "cm32ln_1_00"
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct RomInfo
        {
            public IntPtr ControlRomId;
            public IntPtr ControlRomDescription;
            public IntPtr ControlRomSha1;
            public IntPtr PcmRomId;
            public IntPtr PcmRomDescription;
            public IntPtr PcmRomSha1;
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr mt32emu_create_context(IntPtr reportHandler, IntPtr instanceData);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void mt32emu_free_context(IntPtr context);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int mt32emu_identify_rom_data(ref RomInfo romInfo, byte[] data, UIntPtr size, string machineId);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int mt32emu_add_rom_data(IntPtr context, IntPtr data, UIntPtr size, IntPtr sha1);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int mt32emu_get_best_analog_output_mode(double sampleRate);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void mt32emu_set_analog_output_mode(IntPtr context, int mode);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void mt32emu_set_stereo_output_samplerate(IntPtr context, double sampleRate);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void mt32emu_set_samplerate_conversion_quality(IntPtr context, int quality);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int mt32emu_open_synth(IntPtr context);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void mt32emu_close_synth(IntPtr context);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern int mt32emu_play_msg(IntPtr context, uint message);

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        private static extern void mt32emu_render_float(IntPtr context, float[] stream, uint frames);

        /// <summary>What FindRoms found: the machine and the two ROM images for it.</summary>
        public sealed class RomSet
        {
            public string Machine = string.Empty;

            public string Description = string.Empty;

            public readonly byte[] Control;

            public readonly byte[] Pcm;

            public RomSet(byte[] control, byte[] pcm)
            {
                Control = control;
                Pcm = pcm;
            }
        }

        /// <summary>A shadow of what the music set on the locked part.</summary>
        private struct PartState
        {
            public int Program;
            public int Volume;
            public int Pan;
            public int Expression;
            public int BendLow;
            public int BendHigh;
        }

        private IntPtr _context;

        private readonly List<IntPtr> _romMemory = new List<IntPtr>();

        private float[] _interleaved = new float[0];

        private bool _locked;

        private PartState _shadow;

        public int SampleRate { get; }

        public string Description { get; }

        private UWMt32MusicDriver(RomSet roms, int sampleRate)
        {
            SampleRate = sampleRate;
            Description = roms.Description;

            _context = mt32emu_create_context(IntPtr.Zero, IntPtr.Zero);

            if (_context == IntPtr.Zero)
                throw new InvalidOperationException("libmt32emu gave no context");

            AddRom(roms.Control);
            AddRom(roms.Pcm);

            mt32emu_set_analog_output_mode(_context, mt32emu_get_best_analog_output_mode(sampleRate));
            mt32emu_set_stereo_output_samplerate(_context, sampleRate);
            mt32emu_set_samplerate_conversion_quality(_context, QualityGood);

            int result = mt32emu_open_synth(_context);

            if (result != 0)
            {
                Dispose();
                throw new InvalidOperationException("libmt32emu did not open (" + result + ")");
            }

            ResetShadow();
        }

        /// <summary>The emulation for the ROMs in a folder, or null with the reason - no ROMs, or
        /// no library on this system.</summary>
        public static UWMt32MusicDriver? TryCreate(string? romFolder, int sampleRate, out string? error)
        {
            try
            {
                RomSet? roms = FindRoms(romFolder);

                if (roms == null)
                {
                    error = "no MT-32 or CM-32L ROMs in " + romFolder;

                    return null;
                }

                error = null;

                return new UWMt32MusicDriver(roms, sampleRate);
            }
            catch (Exception exception)
            {
                error = exception.Message;

                return null;
            }
        }

        /// <summary>
        /// The best full control and PCM ROM pair in a folder (its own files, not below), by the
        /// order of s_machines; Munt tells each file by its SHA1. Null without a pair. Throws when
        /// the library is missing.
        /// </summary>
        public static RomSet? FindRoms(string? folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                return null;

            List<byte[]> images = new List<byte[]>();

            foreach (string file in Directory.GetFiles(folder))
            {
                long length = new FileInfo(file).Length;

                // Control ROMs are 64 or 128 KB, PCM ROMs 512 KB or 1 MB.
                if (length == 65536 || length == 131072 || length == 524288 || length == 1048576)
                    images.Add(File.ReadAllBytes(file));
            }

            foreach (string machine in s_machines)
            {
                byte[]? control = null;
                byte[]? pcm = null;
                string description = string.Empty;

                foreach (byte[] image in images)
                {
                    RomInfo info = new RomInfo();

                    if (mt32emu_identify_rom_data(ref info, image, (UIntPtr)image.Length, machine) != 0)
                        continue;

                    if (info.ControlRomId != IntPtr.Zero && control == null)
                    {
                        control = image;
                        description = Marshal.PtrToStringAnsi(info.ControlRomDescription);
                    }
                    else if (info.PcmRomId != IntPtr.Zero && pcm == null)
                    {
                        pcm = image;
                    }
                }

                if (control != null && pcm != null)
                    return new RomSet(control, pcm) { Machine = machine, Description = description };
            }

            return null;
        }

        private void AddRom(byte[] image)
        {
            // Munt keeps the pointer, so the copy lives as long as the context.
            IntPtr memory = Marshal.AllocHGlobal(image.Length);

            Marshal.Copy(image, 0, memory, image.Length);
            _romMemory.Add(memory);

            int result = mt32emu_add_rom_data(_context, memory, (UIntPtr)image.Length, IntPtr.Zero);

            if (result != AddedControlRom && result != AddedPcmRom)
                throw new InvalidOperationException("libmt32emu refused a ROM (" + result + ")");
        }

        public void Handle(int status, int data1, int data2)
        {
            int channel = status & 0x0F;
            int command = status & 0xF0;

            // Channels 1 and 11-16 reach no part: an instrument, which borrows part 8.
            if (channel == 0 || channel > 9)
            {
                if (!_locked)
                {
                    _locked = true;
                    Send(0xB0 | LockedPart, 123, 0);
                }

                Send(command | LockedPart, data1, data2);

                return;
            }

            if (channel == LockedPart)
            {
                Remember(command, data1, data2);

                if (_locked)
                    return;
            }

            Send(status, data1, data2);
        }

        /// <summary>The instrument is put down: part 8 goes back to the music with the state the
        /// music gave it in the meantime.</summary>
        public void ReleaseLockedChannel()
        {
            if (!_locked)
                return;

            _locked = false;
            Send(0xB0 | LockedPart, 123, 0);
            Send(0xC0 | LockedPart, _shadow.Program, 0);
            Send(0xB0 | LockedPart, 7, _shadow.Volume);
            Send(0xB0 | LockedPart, 10, _shadow.Pan);
            Send(0xB0 | LockedPart, 11, _shadow.Expression);
            Send(0xE0 | LockedPart, _shadow.BendLow, _shadow.BendHigh);
        }

        private void Remember(int command, int data1, int data2)
        {
            switch (command)
            {
                case 0xC0:
                    _shadow.Program = data1;
                    break;

                case 0xE0:
                    _shadow.BendLow = data1;
                    _shadow.BendHigh = data2;
                    break;

                case 0xB0:
                    if (data1 == 7)
                        _shadow.Volume = data2;
                    else if (data1 == 10)
                        _shadow.Pan = data2;
                    else if (data1 == 11)
                        _shadow.Expression = data2;
                    break;
            }
        }

        private void ResetShadow()
        {
            _shadow = new PartState { Program = 0, Volume = 100, Pan = 64, Expression = 127, BendLow = 0, BendHigh = 64 };
        }

        public void AllNotesOff()
        {
            for (int channel = 1; channel <= 9; channel++)
            {
                Send(0xB0 | channel, 64, 0);
                Send(0xB0 | channel, 123, 0);
            }
        }

        /// <summary>Notes off, controllers and bend back, the instrument's part returned - the
        /// programs stay, every piece sets its own.</summary>
        public void Reset()
        {
            AllNotesOff();
            _locked = false;

            for (int channel = 1; channel <= 9; channel++)
            {
                Send(0xB0 | channel, 121, 0);
                Send(0xE0 | channel, 0, 64);
            }

            ResetShadow();
        }

        /// <summary>The next count stereo samples into the two buffers, from their start.</summary>
        public void Render(float[] left, float[] right, int count)
        {
            if (_context == IntPtr.Zero)
                return;

            if (_interleaved.Length < count * 2)
                _interleaved = new float[count * 2];

            mt32emu_render_float(_context, _interleaved, (uint)count);

            for (int at = 0; at < count; at++)
            {
                left[at] = _interleaved[at * 2];
                right[at] = _interleaved[(at * 2) + 1];
            }
        }

        /// <summary>
        /// One message into Munt's queue, played at the start of the next render. NOT the
        /// "_now" call: that one has no effect while the synth aborts a poly, which a key struck
        /// again does all the time, so with it every second note of the pieces would go missing.
        /// </summary>
        private void Send(int status, int data1, int data2)
        {
            if (_context != IntPtr.Zero)
                mt32emu_play_msg(_context, (uint)((status & 0xFF) | ((data1 & 0x7F) << 8) | ((data2 & 0x7F) << 16)));
        }

        public void Dispose()
        {
            if (_context != IntPtr.Zero)
            {
                mt32emu_close_synth(_context);
                mt32emu_free_context(_context);
                _context = IntPtr.Zero;
            }

            foreach (IntPtr memory in _romMemory)
                Marshal.FreeHGlobal(memory);

            _romMemory.Clear();
        }
    }
}
