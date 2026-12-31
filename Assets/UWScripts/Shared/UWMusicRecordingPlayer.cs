using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UWDataImport.Audio;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Plays the player's recording of a piece (UWMusicRecordings) on an AudioSource of its own,
    /// beside the synthesizers' mix (UWAudioMixer). Once, as the pieces play: when it ends, the theme
    /// logic goes on as after a synthesized piece.
    ///
    /// The file is read in the background (UnityWebRequestMultimedia) and kept compressed in memory,
    /// decoded while it plays, so a theme change does not stall the frame and a long recording costs
    /// little memory. While it loads it counts as playing, so the theme logic does not take the
    /// silence for the end of the piece.
    /// </summary>
    public class UWMusicRecordingPlayer : MonoBehaviour
    {
        private AudioSource _source;

        private Coroutine _loading;

        private string _loadingPath;

        private AudioClip _clip;

        /// <summary>Loading or playing a recording.</summary>
        public bool IsBusy => _loading != null || (_source != null && _source.isPlaying);

        /// <summary>The gain the music has now (UWAudioSettings.MusicGain), set every frame by the
        /// mixer.</summary>
        public float Volume
        {
            set
            {
                if (_source != null)
                    _source.volume = Mathf.Clamp01(value);
            }
        }

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
        }

        /// <summary>Plays the recording in path from its start; whatever played before stops.
        /// failed is called when the file cannot be read or holds nothing to play, so the caller can
        /// play the piece another way.</summary>
        public void Play(string path, System.Action failed)
        {
            Stop();

            _loadingPath = path;
            _loading = StartCoroutine(LoadAndPlay(path, failed));
        }

        public void Stop()
        {
            if (_loading != null)
            {
                StopCoroutine(_loading);
                _loading = null;
            }

            _loadingPath = null;

            if (_source != null)
            {
                _source.Stop();
                _source.clip = null;
            }

            if (_clip != null)
            {
                Destroy(_clip);
                _clip = null;
            }
        }

        private IEnumerator LoadAndPlay(string path, System.Action failed)
        {
            AudioType type = path.EndsWith(".wav", System.StringComparison.OrdinalIgnoreCase) ? AudioType.WAV : AudioType.OGGVORBIS;
            string uri = new System.Uri(path).AbsoluteUri;

            using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(uri, type))
            {
                ((DownloadHandlerAudioClip)request.downloadHandler).compressed = true;

                yield return request.SendWebRequest();

                // Stopped or replaced while it loaded.
                if (_loadingPath != path)
                    yield break;

                _loading = null;
                _loadingPath = null;

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("UWMusicRecordingPlayer: " + path + " not read: " + request.error);
                    failed?.Invoke();
                    yield break;
                }

                AudioClip clip = DownloadHandlerAudioClip.GetContent(request);

                if (clip == null || clip.length <= 0f)
                {
                    Debug.LogWarning("UWMusicRecordingPlayer: " + path + " holds no sound Unity can play.");

                    if (clip != null)
                        Destroy(clip);

                    failed?.Invoke();
                    yield break;
                }

                _clip = clip;
                _source.clip = clip;
                _source.Play();
            }
        }

        private void OnDestroy()
        {
            Stop();
        }
    }
}
