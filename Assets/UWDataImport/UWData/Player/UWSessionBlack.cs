#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE VIEW'S BLACK: where the session's black is drawn -
    /// the black's level or the flash's palette colour over the view, the input's hold while a black is up. Each game's front
    /// end is one (the first game draws in its window, the second over its view); without one
    /// (a run without pictures) the black counts its time alone.
    /// </summary>
    public interface IUWBlackPort
    {
        /// <summary>Whether anything can be shown now (the first game's classic frame may not be built yet): a blink is
        /// refused and a night and a flash are skipped while not.</summary>
        bool CanShow { get; }

        /// <summary>Whether this palette colour can be shown (fill_FB's; false without the palettes).</summary>
        bool CanFlash(int paletteIndex);

        /// <summary>The view as the black stands: the flash's palette colour over all while it runs (-1: none), else the black
        /// at this level while one is up, else nothing over the view.</summary>
        void Draw(bool blackUp, float blackAlpha, int flashPalette);

        /// <summary>The input is held while a black is up; night: the night's (the first game's classic scheme holds it as a
        /// modal hold, the pointer shows).</summary>
        void HoldInput(bool night);

        void ReleaseInput();
    }

    /// <summary>
    /// THE VIEW'S BLACK IS THE SESSION'S, one class for both games: what the originals do with fadeout3d, fadein3d and fill_FB
    /// over the 3D view - the move's blink with its action after one frame shown fully black and its
    /// action at the end, the night's black with the clock held, the colour flash - the timer and the waiting
    /// actions are rules (a move, the night's next step), the port draws the level (IUWBlackPort). Stepped once a
    /// frame at its own stage of the tick (UWTickStage.Black, where the second game's sleep loop stepped it), run with or without a picture.
    ///
    /// THE ONE CLOCK: every black and flash counts the view's frame time (the frame input's real seconds: the frame's unscaled
    /// time, the session trace's fixed one), a frame's step at most MaxStep - a level load's long frame would skip a fade.
    ///
    /// WHERE THE GAMES' BLACKS PART (IUWTravelVariant.NightFades, BlinkRidesNight): the first game's
    /// night is a hard black without fades, a move waits for it and for a flash; the second game's night fades out and in, and
    /// a move takes its black.
    /// </summary>
    public sealed class UWSessionBlack
    {
        /// <summary>fadeout3d and fadein3d (UWSleepRules.FadeSeconds): both games' blinks and the second game's night fades.</summary>
        public const float FadeSeconds = UWSleepRules.FadeSeconds;

        /// <summary>A frame's largest step (a level load's long frame would skip the fade out).</summary>
        public const float MaxStep = 1f / 30f;

        private readonly UWGameSession _session;

        private float _left;
        private float _total;
        private float _fade;
        private bool _night;
        private bool _fullBlackShown;
        private bool _held;
        private Action? _atBlack;
        private Action? _atEnd;
        private float _flashLeft;
        private int _flashPalette = -1;

        public UWSessionBlack(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The front end's port, null without pictures.</summary>
        private IUWBlackPort? Port => _session.Ports.Black;

        private bool CanShow => Port == null || Port.CanShow;

        private UWTravelFacts Style => _session.Game.Facts.Travel;

        /// <summary>A black or a flash runs.</summary>
        public bool IsActive => _left > 0f || _flashLeft > 0f;

        /// <summary>A night's black lies over the view.</summary>
        public bool IsNight => _night && _left > 0f;

        /// <summary>A blink has not yet reached its black: its action still waits.</summary>
        public bool IsBlinking => _atBlack != null;

        /// <summary>A blink's action or end waits.</summary>
        public bool IsTaken => _atBlack != null || _atEnd != null;

        /// <summary>A move waits before it starts its own black (the travel's BlackBusy): a blink's action or end waits, or a
        /// black or flash runs that this game's moves do not ride.</summary>
        public bool IsBusy => IsTaken || (!Style.BlinkRidesNight && IsActive);

        /// <summary>How black the view is now, 0 to 1 (the flash aside).</summary>
        public float Alpha => _left > 0f ? BlackAlpha() : 0f;

        /// <summary>The flash's palette colour while it runs, else -1.</summary>
        public int FlashPalette => _flashLeft > 0f ? _flashPalette : -1;

        /// <summary>
        /// The move's black (new_player_pos with NewPlyFade 3): the view fades out, atBlack runs after one frame shown fully
        /// black, the view fades back, atEnd runs; the world takes no input meanwhile. False when the black is taken (another
        /// blink's action or end waits, or a black this game does not ride) or nothing can be shown: the caller acts at once.
        /// </summary>
        public bool Blink(Action? atBlack, Action? atEnd)
        {
            if (atBlack == null || IsTaken || !CanShow)
                return false;

            if (IsNight && Style.BlinkRidesNight)
            {
                _atBlack = atBlack;
                _atEnd = atEnd;

                return true;
            }

            // A black runs that the blink does not ride; the first game's flash refuses it as well ( its window
            // black and flash were one picture), the second game's flash lies over the blink.
            if (_left > 0f || (!Style.BlinkRidesNight && _flashLeft > 0f))
                return false;

            _atBlack = atBlack;
            _atEnd = atEnd;
            Start(0f, FadeSeconds, false);

            return true;
        }

        /// <summary>The night's black for seconds (each game's look: the first game's hard, the second's with its fades). A night of 0 seconds is its fades alone where the night fades (the second game's passing out).</summary>
        public void Night(float seconds)
        {
            float fade = Style.NightFades ? FadeSeconds : 0f;

            if (seconds < 0f || seconds + (2f * fade) <= 0f || !CanShow)
                return;

            Start(seconds, fade, true);
        }

        /// <summary>The night's black ends at once (a dream's cutscene takes its place).</summary>
        public void EndNight()
        {
            if (_left > 0f)
                End();
        }

        /// <summary>fill_FB: the view in one palette colour for seconds, input left alone.</summary>
        public void Flash(int paletteIndex, float seconds)
        {
            IUWBlackPort? port = Port;

            if (seconds <= 0f || (port != null && (!port.CanShow || !port.CanFlash(paletteIndex))))
                return;

            _flashPalette = paletteIndex;
            _flashLeft = seconds;
            Draw();
        }

        /// <summary>The frame's step (UWTickStage.Black) on the frame's real seconds: the fades, the blink's action after one
        /// frame fully black, the end. Nothing while no black or flash runs.</summary>
        public void Step(double frameSeconds)
        {
            if (!IsActive)
                return;

            float frame = (float)frameSeconds;

            if (_flashLeft > 0f)
                _flashLeft -= frame;

            if (_left > 0f)
            {
                _left -= Math.Min(frame, MaxStep);

                // A blink's action at the black's middle, the full black - ONE FRAME SHOWN FULLY BLACK FIRST: otherwise at a level change the
                // old picture would still show through the black while the new level loads.
                if (_atBlack != null && _left <= _total * 0.5f)
                {
                    if (!_fullBlackShown)
                    {
                        _fullBlackShown = true;
                        _left = _total * 0.5f;
                        Draw();

                        return;
                    }

                    Action action = _atBlack;

                    _atBlack = null;
                    _fullBlackShown = false;

                    try
                    {
                        action();
                    }
                    catch (Exception error)
                    {
                        UWLog.Error("[Black] The action at full black failed: " + error);
                    }
                }

                if (_left <= 0f)
                {
                    End();

                    return;
                }
            }

            Draw();
        }

        /// <summary>The scene goes: the black ends without drawing, its input hold is let go, a blink's action is dropped and
        /// its end runs (the travel lets its hold and its fade go).</summary>
        public void Drop()
        {
            _flashLeft = 0f;
            _left = 0f;
            _night = false;
            _session.Program.ClockHolds.Release(UWClockHolds.NightHold);
            _atBlack = null;
            _fullBlackShown = false;
            ReleaseInput();

            Action? atEnd = _atEnd;

            _atEnd = null;
            atEnd?.Invoke();
        }

        /// <summary>A black of seconds between two fades of fade (a blink's middle is its one frame of full black).</summary>
        private void Start(float seconds, float fade, bool night)
        {
            _fade = fade;
            _total = seconds + (2f * fade);
            _left = _total;
            _night = night;
            _fullBlackShown = false;

            // The world stands in the night's black.
            if (night)
                _session.Program.ClockHolds.Hold(UWClockHolds.NightHold);

            HoldInput(night);
            Draw();
        }

        private void End()
        {
            _left = 0f;
            _night = false;
            _session.Program.ClockHolds.Release(UWClockHolds.NightHold);
            _atBlack = null;
            _fullBlackShown = false;
            ReleaseInput();
            Draw();

            Action? atEnd = _atEnd;

            _atEnd = null;
            atEnd?.Invoke();
        }

        /// <summary>In and out at both ends of the black; a hard black (no fades) full throughout.</summary>
        private float BlackAlpha()
        {
            if (_fullBlackShown || _fade <= 0f)
                return 1f;

            float alpha = Math.Min(_left, _total - _left) / _fade;

            return alpha < 0f ? 0f : alpha > 1f ? 1f : alpha;
        }

        private void Draw()
        {
            Port?.Draw(_left > 0f, Alpha, FlashPalette);
        }

        private void HoldInput(bool night)
        {
            ReleaseInput();

            if (Port == null)
                return;

            _held = true;
            Port.HoldInput(night);
        }

        private void ReleaseInput()
        {
            if (!_held)
                return;

            _held = false;
            Port?.ReleaseInput();
        }
    }
}
