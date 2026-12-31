using System;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Networking;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE CHECK FOR A NEWER RELEASE (GitHub issue 36): only while the Game window's "Check for
    /// new versions" is on (off by default, no question asked), from the main menu, at most once a day
    /// (UWUpdateCheck.IsDue). One GET of GitHub's latest release with a plain User-Agent; the answer is kept in
    /// update-check.txt beside settings.json, so the main menu names a newer release between checks too. No download,
    /// no install: the main menu's line opens the release page in the browser. A failure (offline, rate limit, a
    /// timeout) only writes a line to the log and waits for the next day.
    /// </summary>
    public sealed class UWUpdateChecker
    {
        /// <summary>The request's time limit in seconds.</summary>
        private const int TimeoutSeconds = 10;

        private readonly UWUserSettings _settings;

        private readonly UWUserFolder _userFolder;

        private UWUpdateCheck.State _state;

        public UWUpdateChecker(UWUserSettings settings, UWUserFolder userFolder)
        {
            _settings = settings;
            _userFolder = userFolder;
        }

        private bool _running;

        /// <summary>Counts up whenever what Newer says may have changed - the main menu redraws its line then.</summary>
        public int Version { get; private set; }

        /// <summary>The newer release to name, null when there is none, the option is off or nothing is known.</summary>
        public UWUpdateCheck.State Newer
        {
            get
            {
                if (!_settings.CheckForUpdates)
                    return null;

                UWUpdateCheck.State state = CurrentState();

                return UWUpdateCheck.IsNewer(Application.version, state.Tag) && UWUpdateCheck.IsReleasePage(state.Url) ? state : null;
            }
        }

        /// <summary>The main menu shows: a check if the option is on and one is due.</summary>
        public void CheckIfDue()
        {
            if (!_settings.CheckForUpdates || _running || !UWUpdateCheck.IsDue(CurrentState().CheckedUtc, DateTime.UtcNow))
                return;

            _running = true;

            UnityWebRequest request = UnityWebRequest.Get(UWUpdateCheck.LatestReleaseUrl);

            request.timeout = TimeoutSeconds;
            request.SetRequestHeader("Accept", "application/vnd.github+json");
            request.SetRequestHeader("User-Agent", "UnderworldRevisited/" + Application.version);
            request.SendWebRequest().completed += _ => Done(request);
        }

        private void Done(UnityWebRequest request)
        {
            _running = false;

            try
            {
                UWUpdateCheck.State state = CurrentState();

                // Checked either way: a failure waits for the next day too, nothing retries in a loop.
                state.CheckedUtc = DateTime.UtcNow;

                if (request.result == UnityWebRequest.Result.Success
                    && UWUpdateCheck.TryParseLatest(request.downloadHandler.text, out string tag, out string title, out string url))
                {
                    state.Tag = tag;
                    state.Title = title;
                    state.Url = url;
                    Debug.Log("[Update] latest release " + tag + (UWUpdateCheck.IsNewer(Application.version, tag) ? ", newer than " : ", not newer than ") + Application.version);
                }
                else
                {
                    Debug.Log("[Update] no answer (" + request.result + " " + request.responseCode + " " + request.error + ")");
                }

                Save(state);
                Version++;
            }
            finally
            {
                request.Dispose();
            }
        }

        /// <summary>Opens the newer release's page - only one of the project's (UWUpdateCheck.IsReleasePage).</summary>
        public void OpenReleasePage()
        {
            UWUpdateCheck.State newer = Newer;

            if (newer != null)
                Application.OpenURL(newer.Url);
        }

        private string Path()
        {
            return _userFolder.Combine(UWUpdateCheck.StateFileName);
        }

        private UWUpdateCheck.State CurrentState()
        {
            if (_state != null)
                return _state;

            try
            {
                string path = Path();

                _state = File.Exists(path) ? UWUpdateCheck.Read(File.ReadAllText(path)) : new UWUpdateCheck.State();
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                _state = new UWUpdateCheck.State();
            }

            return _state;
        }

        private void Save(UWUpdateCheck.State state)
        {
            _state = state;

            try
            {
                File.WriteAllText(Path(), UWUpdateCheck.Write(state));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Update] could not keep the check (" + error.Message + ")");
            }
        }
    }
}
