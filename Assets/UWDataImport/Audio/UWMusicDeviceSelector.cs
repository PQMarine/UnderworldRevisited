#nullable enable

using System;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
    /// <summary>The values of UWUserSettings.MusicDevice (settings.json): 0 the AdLib, 1 General
    /// MIDI, 2 the MT-32.</summary>
    public enum UWMusicDeviceId
    {
        AdLib,
        GeneralMidi,
        Mt32
    }

    /// <summary>
    /// THE MUSIC DEVICE: the music
    /// can instead play its MT-32 version (UW*.XMI) on General MIDI - UWGmMusicDevice with the
    /// soundfont in StreamingAssets/UWMusic - or on the MT-32 itself, UWMt32MusicDevice (Munt's
    /// libmt32emu) with the player's own ROMs. A device that cannot start (no soundfont, no ROMs,
    /// no library) leaves the AdLib playing.
    ///
    /// The choice, the fallback and the MT-32 ROM discovery are engine-free: the host gives the soundfont path, the ROM folder and where the
    /// messages go.
    ///
    /// Devices are made on the first wish for them and kept: the General MIDI soundfont is tried
    /// once, the MT-32 again on every switch to it until it starts, so ROMs put into the folder
    /// later are taken. Making one happens outside the audio lock (UWAudioMixer), switching under
    /// it (UWAudioMixCore.SwitchDevice).
    /// </summary>
    public sealed class UWMusicDeviceSelector : IDisposable
    {
        private readonly IUWMusicDevice?[] _devices = new IUWMusicDevice?[3];

        private readonly int _outputRate;

        private readonly string _soundFontPath;

        private readonly Func<string?>? _romFolder;

        private readonly Action<string> _log;

        private readonly Action<string> _warn;

        private bool _gmFailed;

        /// <param name="adlib">The chip's device, always there.</param>
        /// <param name="outputRate">The rate General MIDI and the MT-32 render at.</param>
        /// <param name="soundFontPath">The General MIDI soundfont.</param>
        /// <param name="romFolder">Where the MT-32 ROMs are looked for, asked on every try.</param>
        /// <param name="log">A device started (may be null).</param>
        /// <param name="warn">A device could not start (may be null).</param>
        public UWMusicDeviceSelector(UWAdlibMusicDevice adlib, int outputRate, string soundFontPath,
            Func<string?>? romFolder, Action<string> log, Action<string> warn)
        {
            _devices[(int)UWMusicDeviceId.AdLib] = adlib;
            Adlib = adlib;
            _outputRate = outputRate;
            _soundFontPath = soundFontPath;
            _romFolder = romFolder;
            _log = log;
            _warn = warn;
        }

        public UWAdlibMusicDevice Adlib { get; }

        /// <summary>The device the music plays on now: the one the settings ask for, unless it
        /// could not start - then the AdLib.</summary>
        public UWMusicDeviceId Current { get; private set; } = UWMusicDeviceId.AdLib;

        public IUWMusicDevice CurrentDevice => _devices[(int)Current] ?? Adlib;

        /// <summary>How many device slots there are (GetDevice).</summary>
        public int SlotCount => _devices.Length;

        /// <summary>The device in a slot (UWMusicDeviceId), null when it was never made. The
        /// lifecycle loops go over the slots in this order: AdLib, General MIDI, MT-32.</summary>
        public IUWMusicDevice? GetDevice(int slot)
        {
            return _devices[slot];
        }

        /// <summary>The device a wish comes to: the one asked for when it can start (made now if
        /// it was not yet), else the AdLib. Does not switch - see UWAudioMixCore.SwitchDevice.</summary>
        public UWMusicDeviceId Resolve(UWMusicDeviceId wanted)
        {
            if (wanted == UWMusicDeviceId.GeneralMidi && EnsureGm())
                return UWMusicDeviceId.GeneralMidi;

            if (wanted == UWMusicDeviceId.Mt32 && EnsureMt32())
                return UWMusicDeviceId.Mt32;

            return UWMusicDeviceId.AdLib;
        }

        /// <summary>The device the music plays on from now on; it must have been made (Resolve).
        /// Under the audio lock.</summary>
        public void SetCurrent(UWMusicDeviceId device)
        {
            Current = _devices[(int)device] != null ? device : UWMusicDeviceId.AdLib;
        }

        private bool EnsureGm()
        {
            if (_devices[(int)UWMusicDeviceId.GeneralMidi] != null)
                return true;

            if (_gmFailed)
                return false;

            try
            {
                _devices[(int)UWMusicDeviceId.GeneralMidi] = new UWGmMusicDevice(_soundFontPath, _outputRate);
            }
            catch (Exception error)
            {
                _gmFailed = true;
                _warn?.Invoke("General MIDI not available (" + _soundFontPath + "): " + error.Message);

                return false;
            }

            return true;
        }

        /// <summary>The MT-32 emulation, made once from the ROMs found. Asked again on every
        /// switch to the MT-32, so ROMs put into the folder later are taken.</summary>
        private bool EnsureMt32()
        {
            if (_devices[(int)UWMusicDeviceId.Mt32] != null)
                return true;

            string? error;
            UWMt32MusicDevice? device = UWMt32MusicDevice.TryCreate(_romFolder != null ? _romFolder() : null, _outputRate, out error);

            if (device == null)
            {
                _warn?.Invoke("MT-32 not available: " + error);

                return false;
            }

            _log?.Invoke("MT-32 emulation with " + device.Description);
            _devices[(int)UWMusicDeviceId.Mt32] = device;

            return true;
        }

        public void Dispose()
        {
            for (int slot = 0; slot < _devices.Length; slot++)
            {
                _devices[slot]?.Dispose();
            }

            _devices[(int)UWMusicDeviceId.GeneralMidi] = null;
            _devices[(int)UWMusicDeviceId.Mt32] = null;
            Current = UWMusicDeviceId.AdLib;
        }
    }
}
