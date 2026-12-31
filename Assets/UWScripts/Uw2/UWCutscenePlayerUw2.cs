using System.Collections;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>THE SECOND GAME'S CUTSCENES: UWCutsceneRunnerUw2 over the indexed screen, full screen or in the 3D view's
    /// window.</summary>
    public sealed class UWCutscenePlayerUw2 : IUWCutscenePlayer
    {
        private UWInput Input => _player.Scene.Input;

        private readonly UWIntroPlayer _player;

        private readonly UWCutsceneView _view;

        /// <summary>The interpreter of the running cutscene, null while none runs.</summary>
        private UWCutsceneRunnerUw2 _runner;

        private readonly byte[] _screen = new byte[UWCutsceneScreenUw2.ScreenWidth * UWCutsceneScreenUw2.ScreenHeight];

        public UWCutscenePlayerUw2(UWIntroPlayer player, UWCutsceneView view)
        {
            _player = player;
            _view = view;
        }

        public bool IsRunning => _runner != null;

        public bool PrepareLogos(int cutscene)
        {
            _view.EnsureCanvas();

            return true;
        }

        public IEnumerator Play(int cutscene)
        {
            string scriptPath = Path.Combine(_player.CutsPath, UWCutscene.FileName(cutscene, 0));
            UWCutsceneScript script = new UWCutsceneScript(scriptPath, UWGame.Uw2);

            if (!script.IsLoaded)
            {
                Debug.LogWarning("UWCutscenePlayerUw2: " + Path.GetFileName(scriptPath) + " not found.");

                return null;
            }

            Port host = new Port(_player);
            bool subtitles = UWCutsceneSubtitles.WithSpeech(_player.Scene.Settings.CutsceneSubtitles, cutscene, _player.Data.GameData.GameText);

            // A cutscene in the 3D view's window starts from the game's palette (st.palette is the DAC's: PALS.DAT's
            // game palette, 0); a full-screen one fades it out first and takes its files' palettes.
            bool windowed = cutscene >= UWCutsceneRunner.FirstViewportCutscene;

            _runner = new UWCutsceneRunnerUw2(cutscene, script, _player.Data.GameData.Texts, host, windowed ? host.LoadQuickPalette(0) : null, true, subtitles,
                _player.Scene.Session.PresentationRandom);

            _view.InViewport = windowed;
            _view.EnsureCanvas();

            if (windowed)
                _view.PlaceWindow(_runner.WindowX, _runner.WindowTop, _runner.WindowWidth, _runner.WindowHeight);
            else
                _view.PlacePicture(false);

            _view.ShowSubtitle(null, Color.white);
            Debug.Log("[Cutscene] " + cutscene + " (" + Path.GetFileName(scriptPath) + ").");

            return Run();
        }

        private IEnumerator Run()
        {
            bool running = _runner.Start();

            Present();

            while (running)
            {
                yield return null;

                running = _runner.Tick(Time.unscaledDeltaTime);
                Present();
            }

            _player.Finish();
        }

        private void Present()
        {
            if (_runner == null)
                return;

            _runner.Screen.Compose(_screen);
            _view.ShowIndexed(_screen, _runner.Screen.Shown, _runner.Screen.Overlay, _runner.Screen.Unfaded);
        }

        public void Click()
        {
            _runner.RequestInput();
        }

        /// <summary>Keys are input too (mouse_get_input), and Escape its own: it ends the cutscene where the script lets it,
        /// with the fade-out after the file (gobble_input_events).</summary>
        public void ReadKeys(bool fresh)
        {
            if (_player.Scene.InputLayers.Takes(UWInputLayer.Cutscene))
                _runner.RequestEscape();
            else if (Input.AnyKeyPressed && !fresh)
                _runner.RequestInput();
        }

        public void Stop()
        {
            _runner = null;
        }

        /// <summary>What the second game's runner asks for: the CUTS folder, PALS.DAT, the BSP recordings, the music, the
        /// subtitle in FONT_BIG.</summary>
        private sealed class Port : IUWCutscenePortUw2
        {
            private readonly UWIntroPlayer _player;

            private float _speechUntil = -1f;

            public Port(UWIntroPlayer player)
            {
                _player = player;
            }

            public UWCutscene OpenAnimation(string fileName)
            {
                string path = Path.Combine(_player.CutsPath, fileName);

                try
                {
                    return File.Exists(path) ? new UWCutscene(path) : null;
                }
                catch (System.Exception error)
                {
                    Debug.LogWarning("UWCutscenePlayerUw2: " + fileName + " not readable - " + error.Message);

                    return null;
                }
            }

            public byte[] LoadBack(int number)
            {
                string path = Path.Combine(_player.CutsPath, "LBACK" + System.Convert.ToString(number, 8).PadLeft(3, '0') + ".BYT");

                return File.Exists(path) ? File.ReadAllBytes(path) : null;
            }

            public byte[] LoadQuickPalette(int number)
            {
                string path = Path.Combine(_player.Data.GameData.DataPath, "PALS.DAT");

                if (!File.Exists(path))
                    return null;

                byte[] all = File.ReadAllBytes(path);

                if (number < 0 || (number + 1) * UWCutsceneScreenUw2.PaletteBytes > all.Length)
                    return null;

                byte[] palette = new byte[UWCutsceneScreenUw2.PaletteBytes];

                System.Array.Copy(all, number * UWCutsceneScreenUw2.PaletteBytes, palette, 0, palette.Length);

                return palette;
            }

            public bool StartSpeech(int voice)
            {
                string name = "BSP" + voice.ToString("00");
                AudioClip clip = _player.Speech.GetClip(name);

                if (clip == null)
                {
                    Debug.LogWarning("UWCutscenePlayerUw2: recording '" + name + "' missing, the line shows its text.");

                    return false;
                }

                _player.Speech.StopSpeech();
                _player.Speech.Play(name);
                _speechUntil = Time.unscaledTime + clip.length;

                return true;
            }

            public bool IsSpeechPlaying => Time.unscaledTime < _speechUntil;

            public void StopSpeech()
            {
                _speechUntil = -1f;
                _player.Speech.StopSpeech();
            }

            public void Music(int theme)
            {
                if (theme == 0)
                    _player.Scene.Audio.StopMusic();
                else
                    _player.Scene.Audio.MusicUw2?.RequestNow(theme);
            }

            public void DrawText(UWCutsceneScreenUw2 screen, string text, int colour)
            {
                UWFont font = _player.Data.GameData.Fonts != null ? _player.Data.GameData.Fonts.Get(UWFonts.FontType.Big) : null;

                UWCutsceneTextUw2.Draw(screen, font, UWTextLayout.CleanText(text), colour);
            }
        }
    }
}
