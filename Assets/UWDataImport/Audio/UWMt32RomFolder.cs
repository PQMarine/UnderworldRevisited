#nullable enable

using System;
using System.IO;
using UWDataImport.UWData;

namespace UWDataImport.Audio
{
    /// <summary>
    /// The MT-32 ROMs of the folder they are looked for in, and why there are none, for the menu. Looked for again when the
    /// folder or its contents changed (the folder's last write time is the key).
    /// </summary>
    public sealed class UWMt32RomFolder
    {
        private readonly Func<string> _folder;

        private string? _checkedFor;

        private UWMt32MusicDriver.RomSet? _roms;

        private string? _problem;

        public UWMt32RomFolder(Func<string> folder)
        {
            _folder = folder;
        }

        public string Path => _folder();

        /// <summary>The ROMs found; null when there are none, Problem then says why.</summary>
        public UWMt32MusicDriver.RomSet? Roms
        {
            get
            {
                Look();

                return _roms;
            }
        }

        /// <summary>Why there are no ROMs, null when there are.</summary>
        public string? Problem
        {
            get
            {
                Look();

                return _problem;
            }
        }

        private void Look()
        {
            string folder = Path;
            string key = folder + "|" + (Directory.Exists(folder) ? Directory.GetLastWriteTimeUtc(folder).Ticks.ToString() : "-");

            if (key == _checkedFor)
                return;

            _checkedFor = key;
            _roms = null;
            _problem = null;

            try
            {
                _roms = UWMt32MusicDriver.FindRoms(folder);

                if (_roms == null)
                    _problem = UWText.T("setup.sound.mt32_no_roms");
            }
            catch (Exception error)
            {
                _problem = UWText.F("setup.sound.mt32_missing", error.GetType().Name);
            }
        }
    }
}
