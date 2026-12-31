using System;
using System.IO;
using UnityEngine;
using UWDataImport.UWData;
using Defs = UWDataImport.UWData.UWUserSettingsTable;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE ENGINE'S SIDE OF THE PLAYER'S SETTINGS (IUWUserSettingsPort): settings.json in UWUserFolder, written with JsonUtility,
    /// because a build never writes the settings asset back - the same reason as UWGraphicsDetail; and what follows a changed
    /// setting at once: the key bindings, the windows' theme, the frame rate, running on without the focus.
    /// </summary>
    public sealed class UWUserSettingsPort : IUWUserSettingsPort
    {
        private const string FileName = "settings.json";

        private readonly UWUserFolder _userFolder;

        /// <summary>A setting the key bindings hang on was changed (UWKeyBindings.Follow). The settings are there before the input
        /// is; without a game (the editor's windows) nobody listens.</summary>
        public Action<UWSettingDef> KeysChanged;

        public UWUserSettingsPort(UWUserFolder userFolder)
        {
            _userFolder = userFolder;
        }

        public UWUserData Load()
        {
            try
            {
                string path = _userFolder.Combine(FileName);

                return File.Exists(path) ? JsonUtility.FromJson<UWUserData>(File.ReadAllText(path)) : null;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Settings not read: " + error.Message);

                return null;
            }
        }

        public void Save(UWUserData data)
        {
            try
            {
                File.WriteAllText(_userFolder.Combine(FileName), JsonUtility.ToJson(data, true));
            }
            catch (Exception error)
            {
                Debug.LogWarning("Settings not saved: " + error.Message);
            }
        }

        public string ToText(UWUserData data)
        {
            return JsonUtility.ToJson(data);
        }

        public UWUserData FromText(string text)
        {
            try
            {
                return JsonUtility.FromJson<UWUserData>(text);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[Settings] The other game's layout could not be read, it starts from the defaults: " + error.Message);

                return null;
            }
        }

        public string StorePath(string path)
        {
            return _userFolder.StorePath(path);
        }

        public string ResolvePath(string path)
        {
            return _userFolder.ResolvePath(path);
        }

        public void Changed(UWUserSettings settings, UWSettingDef setting)
        {
            if (setting == Defs.GamepadSwapSticks || setting == Defs.LeftStickDeadzone || setting == Defs.RightStickDeadzone || setting == Defs.DebugKeys)
                KeysChanged?.Invoke(setting);
            else if (setting == Defs.WindowTheme || setting == Defs.WindowBackground)
                UWGuiTheme.Follow(settings);
            else if (setting == Defs.VSync || setting == Defs.FrameRateLimit)
                UWDisplayMode.ApplyFrameRate(settings);
            else if (setting == Defs.RunInBackground)
                Application.runInBackground = settings.RunInBackground;
        }

        public void Replaced(UWUserSettings settings)
        {
            UWGuiTheme.Follow(settings);
            UWColourVision.Follow(settings);
            UWTextLabel.Follow(settings);
        }
    }
}
