using System.Collections;
using System.IO;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>THE FIRST GAME'S CUTSCENES: UWCutsceneRunner over the animation's own frames, the speech recordings and the
    /// subtitles.</summary>
    public sealed class UWCutscenePlayerUw1 : IUWCutscenePlayer
    {
        private readonly UWIntroPlayer _player;

        private readonly UWCutsceneView _view;

        /// <summary>The control script kept from the last sequence, and whose it is.</summary>
        private UWCutsceneScript _script;

        private int _scriptOf = -1;

        /// <summary>The interpreter of the running cutscene, null while none runs.</summary>
        private UWCutsceneRunner _runner;

        /// <summary>The runner's tuning, refreshed from the Inspector fields before every step.
        /// </summary>
        private readonly UWCutsceneRunner.Timing _timing = new UWCutsceneRunner.Timing();

        public UWCutscenePlayerUw1(UWIntroPlayer player, UWCutsceneView view)
        {
            _player = player;
            _view = view;
        }

        public bool IsRunning => _runner != null;

        /// <summary>The logos stand on what the sequence itself would: its script read, the canvas, the first animation.</summary>
        public bool PrepareLogos(int cutscene) => Prepare(cutscene);

        public IEnumerator Play(int cutscene)
        {
            // Cutscenes 1 to 3 (the end sequence is 1) bring their own music, theme 4 - see
            // UWCutsceneRunner.GetMusicTheme.
            int theme = UWCutsceneRunner.GetMusicTheme(cutscene);

            if (theme >= 0)
                _player.Scene.Audio.MusicUw1?.Request(theme);

            // Before Prepare: it opens the first animation file, which already needs the mode for
            // its viewport crop.
            _view.InViewport = UWCutsceneRunner.PlaysInViewport(cutscene);

            if (!Prepare(cutscene))
                return null;

            _view.PlacePicture(_view.InViewport);

            SyncTiming(cutscene);
            _runner = new UWCutsceneRunner(cutscene, _script, _view.Animation, _player.Data.GameData.Texts, new Port(this, cutscene), _timing,
                _player.Scene.Session);

            return Run(cutscene);
        }

        private bool Prepare(int cutscene)
        {
            if (_script == null || _scriptOf != cutscene)
            {
                string file = UWCutsceneRunner.GetScriptFile(cutscene);

                _script = new UWCutsceneScript(Path.Combine(_player.CutsPath, file), UWGame.Uw1);
                _scriptOf = cutscene;

                if (!_script.IsLoaded)
                {
                    Debug.LogWarning("UWCutscenePlayerUw1: " + file + " not found.");

                    return false;
                }
            }

            _view.EnsureCanvas();

            // What a sequence starts with before the first open-file comes (see UWCutsceneRunner.GetFirstAnimationFile).
            _view.OpenAnimation(UWCutsceneRunner.GetFirstAnimationFile(cutscene));

            return true;
        }

        /// <summary>
        /// The cutscene's clock: the interpreter runs up to its first wait at once, then once per frame after Update (where the
        /// click and Escape are collected) with the unscaled delta.
        /// </summary>
        private IEnumerator Run(int cutscene)
        {
            bool running = _runner.Start();

            while (running)
            {
                yield return null;

                SyncTiming(cutscene);
                running = _runner.Tick(Time.unscaledDeltaTime);
            }

            _player.Finish();
        }

        public void Click()
        {
            _runner.RequestAdvance();
        }

        /// <summary>ESC CANCELS IMMEDIATELY, as in the original (reference: uimanager_mainmenu calls cutsplayer.StopCutscene on
        /// Escape, whether in the menu or in the game). What is meant to come afterwards - the victory screens for the end
        /// sequence - still comes. Unless the script forbade it (opcode 0x0C, the title CS011): then Escape is a key like any
        /// other, a click (show_anm).</summary>
        public void ReadKeys(bool fresh)
        {
            if (!_player.Scene.InputLayers.Takes(UWInputLayer.Cutscene))
                return;

            if (_runner.EscapeEnds)
                _player.Finish();
            else
                _runner.RequestAdvance();
        }

        public void Stop()
        {
            _runner = null;
        }

        /// <summary>The Inspector values the interpreter reads.</summary>
        private void SyncTiming(int cutscene)
        {
            _timing.FallbackFrameRate = _player.FallbackFrameRate;
            _timing.SecondsPerCharacter = _player.SecondsPerCharacter;
            _timing.MinimumLineDuration = _player.MinimumLineDuration;
            _timing.SubtitlesWithSpeech = _player.Data != null
                && UWCutsceneSubtitles.WithSpeech(_player.Scene.Settings.CutsceneSubtitles, cutscene, _player.Data.GameData.GameText);
        }

        /// <summary>What the interpreter asks for, carried out on the picture track, the speech
        /// player and the subtitle.</summary>
        private sealed class Port : IUWCutscenePort
        {
            private readonly UWCutscenePlayerUw1 _owner;

            private readonly int _cutscene;

            public Port(UWCutscenePlayerUw1 owner, int cutscene)
            {
                _owner = owner;
                _cutscene = cutscene;
            }

            public UWCutscene OpenAnimation(string fileName)
            {
                return _owner._view.OpenAnimation(fileName);
            }

            public void ShowFrame(int frame)
            {
                _owner._view.ShowFrame(frame);
            }

            public void SetBrightness(float brightness)
            {
                _owner._view.SetBrightness(brightness);
            }

            public float StartSpeech(int voice)
            {
                // File names are two digits with a leading zero.
                string clipName = voice.ToString("00");
                AudioClip clip = _owner._player.Speech.GetClip(clipName);

                if (clip == null)
                {
                    Debug.LogWarning("UWCutscenePlayerUw1: recording '" + clipName + "' missing, line plays silent.");

                    return -1f;
                }

                // ONE RECORDING AT A TIME. The player plays them as one-shots, so a click that
                // starts the next line before the last one ended would let both run; the original has one
                // channel for its digitised speech, and the next line replaces the last.
                _owner._player.Speech.StopSpeech();
                _owner._player.Speech.Play(clipName);

                return clip.length;
            }

            public void ShowLine(int stringIndex, string subtitle, int colourIndex, float seconds)
            {
                // The subtitle disappears with the end of the recording, not only when the
                // next line replaces it. Otherwise it would stay up across the cut and
                // sit under the next picture, which looks as if the wrong
                // text belonged to it.
                _owner._view.ShowLine(subtitle, colourIndex, Time.unscaledTime + seconds + _owner._player.SubtitleHold);
            }

            // The "Chime" sound in the intro (reference: cutsplayer, SoundEffectKlang).
            public void PlayChime()
            {
                _owner._player.Scene.Audio.PlayEffect(UWSoundEffectId.Chime);
            }

            public void EraseLine()
            {
                _owner._view.ShowLine(null, 0, Time.unscaledTime);
            }
        }
    }
}
