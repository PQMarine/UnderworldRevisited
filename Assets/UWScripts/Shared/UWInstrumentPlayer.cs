using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Playing instruments - mandolin and flute (the Cup of Wonder, and with it the ending, can only be reached by
    /// playing the flute).
    ///
    /// PER UW.EXE (PlayMusicalInstrument_seg014_1195, SpawnCupOfWonder_seg014_14C3):
    ///   Start      "You play the instrument.  (Use 0-9 to play, or ESC to return to game)"
    ///              Timbre per instrument from the table at dseg_164: mandolin 0x39, flute 0x48.
    ///   Notes      keys 1-9 and 0 from the table at dseg_166: 60 62 64 65 67 69 71 72 74 76
    ///              (C D E F G A B C D E). Alt (key bit 0x200) raises by an octave, Ctrl (0x100)
    ///              lowers (play_instrument, UnderworldExhumed sound/SOUND.C).
    ///   Duration   the note sounds until the next one comes or 0x40 ticks of the 1/256 s game
    ///              clock have passed - a quarter of a second (NoteSeconds).
    ///   Memory     every note goes into a ring of 16 places, starting from the first note.
    ///   End        ESC: "You put the instrument down." - NOT when the cup appears: then its own
    ///              line stands alone (play_instrument returns before 0xFB).
    ///   Cup        only with the flute, on level 3, at most 2 tiles away from 24/45, as long as
    ///              the cup has not appeared yet: the first nine notes equal "@CA>@GHGC"
    ///              (64 67 65 62 64 71 72 71 67, keys 3 5 4 2 3 7 8 7 5). Then the cup lies in
    ///              the hand, "An object appears in the air and falls into your hand...", and
    ///              PLAYER.DAT 0x60 bit 7 is set. The notes and the cup are the core's (UWInstrumentRules).
    ///
    /// While playing, the keyboard is locked for everything else (UWInputLayers.HoldsLetters).
    ///
    /// THE SECOND GAME (play_instrument, uw2 sound/SOUND.C:1413): the same keys and notes, its own lines (0x109 and
    /// 0x10A), a note sounding half a second (0x80 ticks) without a next one, and no cup: the ring of notes is kept but
    /// nothing reads it (BeginSecondGame).
    /// </summary>
    public class UWInstrumentPlayer : UWSceneBehaviour
    {
        /// <summary>The patches: mandolin, flute, and the second game's horn (play_instrument(2)).</summary>
        private static readonly int[] s_programs = { 0x39, 0x48, 0x5C };

        /// <summary>How long a note sounds without a next one: 0x40 ticks of the 1/256 s game clock
        /// (play_instrument, GAME_TIME).</summary>
        private const float NoteSeconds = 0x40 / 256f;

        private int _instrument;

        private int _soundingNote = -1;

        private float _noteOffTime;

        private int _startFrame;

        /// <summary>The second game's notes sound twice as long: 0x80 ticks.</summary>
        private const float SecondGameNoteSeconds = 0x80 / 256f;

        /// <summary>Playing for the second game: its lines through say, no cup.</summary>
        private bool _isUw2;

        private System.Action<int> _say;

        /// <summary>The second game's play_instrument: the item's instrument (mandolin or flute), the lines (block 1, our
        /// numbering) to say. False if it is not one or one is already played.</summary>
        public static bool BeginSecondGame(UWSceneObjects scene, GameObject host, UWObject item, System.Action<int> say)
        {
            if (item == null || !UWItemUse.IsInstrument(item.ID))
                return false;

            return BeginSecondGame(scene, host, item.ID - UWItemUse.MandolinObjectId, say, 0);
        }

        /// <summary>The second game's play_instrument by its patch number (0 mandolin, 1 flute, 2 the horn); afterLine, when
        /// not 0, follows the end line (UseUnique's horn line).</summary>
        public static bool BeginSecondGame(UWSceneObjects scene, GameObject host, int instrument, System.Action<int> say, int afterLine)
        {
            if (host == null || scene.Screens.IsInstrumentPlaying)
                return false;

            UWInstrumentPlayer player = host.GetComponent<UWInstrumentPlayer>();

            if (player == null)
                player = scene.Add<UWInstrumentPlayer>(host);

            player._isUw2 = true;
            player._say = say;
            player._afterLine = afterLine;
            player.BeginPlaying(instrument);

            return true;
        }

        /// <summary>A line after the end line (the horn's), 0 for none.</summary>
        private int _afterLine;

        /// <summary>Takes up the instrument. Returns false if it is not one.</summary>
        public static bool Begin(UWSceneObjects scene, GameObject host, UWObject item)
        {
            if (host == null || item == null || !UWItemUse.IsInstrument(item.ID) || scene.Screens.IsInstrumentPlaying)
                return false;

            UWInstrumentPlayer player = host.GetComponent<UWInstrumentPlayer>();

            if (player == null)
                player = scene.Add<UWInstrumentPlayer>(host);

            player.BeginPlaying(item.ID - UWItemUse.MandolinObjectId);

            return true;
        }

        private void BeginPlaying(int instrument)
        {
            _instrument = Mathf.Clamp(instrument, 0, s_programs.Length - 1);
            Scene.Session.InstrumentRules.Begin(UWItemUse.MandolinObjectId + _instrument);
            _soundingNote = -1;
            _startFrame = Time.frameCount;
            Scene.Screens.IsInstrumentPlaying = true;

            if (_isUw2)
                _say?.Invoke(UWToolRulesUw2.InstrumentStartString);
            else
                Scene.Scroll.AddGeneralMessage(UWInstrumentRules.StartMessage);

            Scene.Audio.BeginInstrument(s_programs[_instrument]);
        }

        protected override void Entered()
        {
            JoinInput(UWInputLayer.Instrument, () => Scene.Screens.IsInstrumentPlaying);
        }

        private void Update()
        {
            if (!Scene.Screens.IsInstrumentPlaying)
                return;

            // The click that took up the instrument should not already play a note.
            if (Time.frameCount == _startFrame)
                return;

            if (_soundingNote >= 0 && Time.time >= _noteOffTime)
                StopNote();

            Keyboard keyboard = Input.Keyboard;

            if (keyboard == null)
                return;

            if (Scene.InputLayers.Takes(UWInputLayer.Instrument))
            {
                End();
                return;
            }

            for (int digit = 0; digit <= 9; digit++)
            {
                if (!DigitPressed(keyboard, digit))
                    continue;

                // Key 1 is the first note, key 0 the tenth.
                int note = UWInstrumentRules.NoteOfDigit(digit);

                if (keyboard.altKey.isPressed)
                    note += 12;

                if (keyboard.ctrlKey.isPressed)
                    note -= 12;

                PlayNote(note);
                break;
            }
        }

        private static bool DigitPressed(Keyboard keyboard, int digit)
        {
            Key key = digit == 0 ? Key.Digit0 : (Key)((int)Key.Digit1 + digit - 1);
            Key numpad = (Key)((int)Key.Numpad0 + digit);

            return keyboard[key].wasPressedThisFrame || keyboard[numpad].wasPressedThisFrame;
        }

        private void PlayNote(int note)
        {
            if (_soundingNote >= 0)
                StopNote();

            Scene.Session.InstrumentRules.Play(note);
            Scene.Audio.PlayInstrumentNote(note);

            _soundingNote = note;
            _noteOffTime = Time.time + (_isUw2 ? SecondGameNoteSeconds : NoteSeconds);
        }

        private void StopNote()
        {
            if (_soundingNote >= 0)
                Scene.Audio.StopInstrumentNote(_soundingNote);

            _soundingNote = -1;
        }

        private void End()
        {
            StopNote();
            ReleaseChannel();
            Scene.Screens.IsInstrumentPlaying = false;

            if (_isUw2)
            {
                _say?.Invoke(UWToolRulesUw2.InstrumentEndString);

                if (_afterLine != 0)
                    _say?.Invoke(_afterLine);

                _afterLine = 0;
                _isUw2 = false;
                _say = null;

                return;
            }

            Scene.Session.InstrumentRules.End();
        }

        private void OnDisable()
        {
            if (Scene.Screens.IsInstrumentPlaying)
            {
                StopNote();
                ReleaseChannel();
                Scene.Screens.IsInstrumentPlaying = false;
            }
        }

        /// <summary>The channel goes back to the music, as UW.EXE releases the one it got from the
        /// driver (matters on the MT-32 - UWAudioMixCore.EndInstrument).</summary>
        private void ReleaseChannel()
        {
            Scene.Audio.EndInstrument();
        }
    }
}
