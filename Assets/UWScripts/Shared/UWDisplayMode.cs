using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Window or borderless fullscreen, and the resolution. Chosen in the Display dialog of
    /// the menu bar (UWSetupMenu), kept in settings.json (UWUserSettings) and put in place before
    /// the first scene loads. A first start goes borderless at the desktop's size.
    ///
    /// ONLY IN A BUILT GAME: in the editor the Game view decides the size, so nothing is applied
    /// there; the dialog says so.
    ///
    /// Borderless fullscreen only offers resolutions of the desktop's shape - any other would be
    /// stretched or framed by the system. A window offers every size up to the desktop's.
    /// </summary>
    public static class UWDisplayMode
    {
        public enum ModeEnum
        {
            Window = 0,
            BorderlessFullscreen = 1
        }

        /// <summary>Smaller resolutions are not offered.</summary>
        private const int MinWidth = 640;

        private const int MinHeight = 480;

        public static void ApplyAtStartup(UWUserSettings settings)
        {
            if (Application.isEditor)
                return;

            ApplyFrameRate(settings);

            Vector2Int size = SavedResolution(settings);

            Screen.SetResolution(size.x, size.y, UnityMode(SavedMode(settings)));

            Application.quitting += () => RememberWindow(settings);
        }

        /// <summary>
        /// THE WINDOW CAN BE DRAGGED TO ANY SIZE (PlayerSettings
        /// resizableWindow). The size it had at the end is kept for the next start, so dragging
        /// counts like a choice in the dialog. Such a size is usually not in the dialog's list,
        /// which then marks nothing.
        /// </summary>
        private static void RememberWindow(UWUserSettings settings)
        {
            if (CurrentMode != ModeEnum.Window)
                return;

            Vector2Int size = CurrentResolution;

            if (size.x < MinWidth || size.y < MinHeight
                || (size.x == settings.ResolutionWidth && size.y == settings.ResolutionHeight))
                return;

            settings.DisplayMode = (int)ModeEnum.Window;
            settings.ResolutionWidth = size.x;
            settings.ResolutionHeight = size.y;
            settings.Save();
        }

        /// <summary>The mode from the file; not chosen yet means borderless fullscreen.</summary>
        public static ModeEnum SavedMode(UWUserSettings settings) => settings.DisplayMode == (int)ModeEnum.Window
            ? ModeEnum.Window : ModeEnum.BorderlessFullscreen;

        /// <summary>The resolution from the file, the desktop's when none is kept or the kept one
        /// no longer fits the screen (another monitor).</summary>
        public static Vector2Int SavedResolution(UWUserSettings settings)
        {
            Vector2Int desktop = Desktop;
            int width = settings.ResolutionWidth;
            int height = settings.ResolutionHeight;

            if (width < MinWidth || height < MinHeight || width > desktop.x || height > desktop.y)
                return desktop;

            return new Vector2Int(width, height);
        }

        /// <summary>What the game shows in right now.</summary>
        public static ModeEnum CurrentMode => Screen.fullScreenMode == FullScreenMode.Windowed
            ? ModeEnum.Window : ModeEnum.BorderlessFullscreen;

        public static Vector2Int CurrentResolution => new Vector2Int(Screen.width, Screen.height);

        /// <summary>The desktop's resolution on the game's monitor.</summary>
        public static Vector2Int Desktop
        {
            get
            {
                Display display = Display.main;

                if (display != null && display.systemWidth > 0 && display.systemHeight > 0)
                    return new Vector2Int(display.systemWidth, display.systemHeight);

                Resolution current = Screen.currentResolution;

                return new Vector2Int(current.width, current.height);
            }
        }

        /// <summary>The resolutions to choose from in a mode, largest first, the desktop's always
        /// among them.</summary>
        public static List<Vector2Int> GetResolutions(ModeEnum mode)
        {
            Vector2Int desktop = Desktop;
            List<Vector2Int> result = new List<Vector2Int> { desktop };
            float desktopShape = (float)desktop.x / desktop.y;

            foreach (Resolution resolution in Screen.resolutions)
            {
                Vector2Int size = new Vector2Int(resolution.width, resolution.height);

                if (size.x < MinWidth || size.y < MinHeight || size.x > desktop.x || size.y > desktop.y)
                    continue;

                if (mode == ModeEnum.BorderlessFullscreen
                    && Mathf.Abs(((float)size.x / size.y) - desktopShape) > 0.01f)
                    continue;

                if (!result.Contains(size))
                    result.Add(size);
            }

            result.Sort((a, b) => a.x != b.x ? b.x.CompareTo(a.x) : b.y.CompareTo(a.y));

            return result;
        }

        /// <summary>Switches at once and keeps the choice. A resolution the mode does not offer
        /// becomes the desktop's.</summary>
        public static void Apply(UWUserSettings settings, ModeEnum mode, Vector2Int size)
        {
            if (!GetResolutions(mode).Contains(size))
                size = Desktop;

            settings.DisplayMode = (int)mode;
            settings.ResolutionWidth = size.x;
            settings.ResolutionHeight = size.y;
            settings.Save();

            if (!Application.isEditor)
                Screen.SetResolution(size.x, size.y, UnityMode(mode));
        }

        /// <summary>
        /// VERTICAL SYNC AND THE FRAME LIMIT (UWFrameRateRules): handed to Unity at the start and when
        /// either changes. Not in the editor, where a quality setting changed in play would stay in the project; the built
        /// game takes it. With vertical sync on and no limit this is what the quality level "Good" always gave (vSyncCount 1,
        /// targetFrameRate -1).
        /// </summary>
        public static void ApplyFrameRate(UWUserSettings settings)
        {
            if (Application.isEditor)
                return;

            UWFrameRateRules.Target(settings.VSync, settings.FrameRateLimit, out int vSyncCount, out int targetFrameRate);

            QualitySettings.vSyncCount = vSyncCount;
            Application.targetFrameRate = targetFrameRate;
        }

        private static FullScreenMode UnityMode(ModeEnum mode)
        {
            return mode == ModeEnum.Window ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
        }
    }
}
