using System;
using UnityEngine;
using UWDataImport.Install;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ENGINE'S SIDE OF THE INSTALLATION (IUWInstallationPort): the user folder, the platform, a developer's folders from the
    /// settings asset, the mods' packages (UWMods), and the line on the loading cover (UWBusy).
    /// </summary>
    public sealed class UWInstallationPort : IUWInstallationPort
    {
        private readonly UWUserFolder _userFolder;

        private readonly UWMods _mods;

        private readonly Func<UWSettings> _tuning;

        private readonly UWBusy _busy;

        private bool? _linux;

        public UWInstallationPort(UWUserFolder userFolder, UWMods mods, Func<UWSettings> tuning, UWBusy busy)
        {
            _userFolder = userFolder;
            _mods = mods;
            _tuning = tuning;
            _busy = busy;
        }

        public void WarmUp()
        {
            _ = _tuning();
            _ = _userFolder.Path;
            _ = _userFolder.ProgramFolder;
            _ = IsLinux;
        }

        public bool IsMainThread => _busy.IsMainThread;

        public string UserFolder => _userFolder.Path;

        /// <summary>Asked once on the main thread: Application.platform is the main thread's.</summary>
        public bool IsLinux => _linux ??= Application.platform == RuntimePlatform.LinuxPlayer || Application.platform == RuntimePlatform.LinuxEditor;

        // The asset compared by reference: a worker asks too, and the asset loaded from Resources is never destroyed.
        private bool HasAsset => (object)_tuning() != null;

        public string DeveloperInstallFolder => HasAsset ? _tuning().GogInstallPath : null;

        public string DeveloperDataFolder => HasAsset ? _tuning().DataFolder : null;

        public string DeveloperSaveFolder => HasAsset ? _tuning().SavegameFolder : null;

        public bool ForcesSetup => HasAsset && _tuning().ForceFirstRunSetup;

        public string ModsKey(IUWGameProfile game)
        {
            return _mods.PinnedKey(game);
        }

        public string ApplyMods(string extraction, IUWGameProfile game)
        {
            return _mods.BuildGameFiles(extraction, game);
        }

        public void Working(UWInstallationWorkEnum work)
        {
            _busy.SetPhase(work);
        }

        public void Extracted(long done, long total)
        {
            _busy.SetProgress(UWInstallationWorkEnum.Extracting, done, total);
        }
    }
}
