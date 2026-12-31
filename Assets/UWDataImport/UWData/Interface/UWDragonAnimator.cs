#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>THE PORT OF THE DRAGONS: the pictures the animator drives (UWDragonAnimator), one of each per side (0 left, 1
    /// right).</summary>
    public interface IUWDragonPort
    {
        void ShowTail(int side, int image);

        void ShowOverlay(int side, int image);

        void HideOverlay(int side);

        /// <summary>The overlay's top-left corner in the frame's pixels, y from the top.</summary>
        void PlaceOverlay(int side, int x, int y);

        void ShowHead(int side, int image);

        void HideHead(int side);
    }

    /// <summary>
    /// THE HUD DRAGONS' FRAME LOGIC, after UW.EXE (UpdateUIAnim_seg036_3087_3DF mode 4 for the requests,
    /// Dragons_seg036_3087_A20 for the state machine, UI update seg036_3087_5A5 for the tail roll). The pictures and the
    /// step timing stay with the Unity class.
    ///
    /// THREE HEAD ANIMATIONS, requested by the game:
    ///   1 scroll  the message scroll moves on         frames 2..5 twice, then hidden
    ///   2 nod     the player kills a creature         frames 6,7,8,9,8,9,8,9,8,7,6
    ///   3 cover   heavy damage or damage below 16 HP  frames 10..13, hold 6 steps, back to 10
    /// The right dragon uses the same frames plus 18. A request for an animation that already runs
    /// or waits on either dragon is ignored; each dragon has one waiting slot, and a waiting request
    /// cuts the running animation short (scroll finishes its pass, nod plays backward, cover ends
    /// its hold).
    ///
    /// THE TAIL WAG (frames 14,15,16,17,16,15,14) is rolled at random, about 5 % per step. UW.EXE
    /// sets the wrong redraw bit for it (the flask bit instead of the dragon's), so the wag only
    /// plays while that dragon's state machine runs anyway - during or right after a head
    /// animation. That quirk is kept, and so is the shared tail frame counter of both dragons.
    ///
    /// THE RANDOM DRAWS keep the original's order: per step first the flask bubble roll of UW.EXE, which does not change
    /// the dragons, then the tail roll; a request with both dragons free, or both busy with nothing waiting, draws the
    /// side. The generator is handed in (the Unity class keeps its clock-seeded System.Random); the self-check scripts it.
    ///
    /// The animator tells its pictures (IUWDragonPort) what to show: a frame of DRAGONS.GR on the tail
    /// or the head's overlay, the overlay's corner in the original's pixels (UWClassicLayout.
    /// Dragons.Overlay, the right dragon moved by the widened frame's columns), the head hidden
    /// while it covers its eyes.
    /// </summary>
    public sealed class UWDragonAnimator
    {
        public const int ScrollAnimation = 1;

        public const int NodAnimation = 2;

        public const int CoverAnimation = 3;

        /// <summary>Right dragon images are the left ones plus this.</summary>
        public const int RightImageOffset = 18;

        public const int NeckImage = 0;

        public const int HeadImage = 1;

        public const int TailRestImage = 14;

        /// <summary>RNG() &lt; 0x666 of 0..32767, UW.EXE seg036_3087_5A5.</summary>
        public const int TailRollThreshold = 0x666;

        private static readonly int[] s_tailSequence = { 14, 15, 16, 17, 16, 15, 14 };

        private static readonly int[] s_firstFrame = { 2, 6, 10 };

        private static readonly int[] s_lastFrame = { 5, 9, 13 };

        private readonly IUWDragonPort _pictures;

        /// <summary>How far the right dragon's pictures lie right of their original places - the
        /// widened frame's columns (Classic Wide).</summary>
        private readonly int _rightShift;

        /// <summary>The random draw: a value from 0 to the bound given, exclusive (System.Random.Next).</summary>
        private readonly Func<int, int> _next;

        private readonly int[] _current = new int[2];

        private readonly int[] _pending = new int[2];

        private readonly int[] _phase = new int[2];

        private readonly int[] _counter = new int[2];

        private readonly int[] _loop = new int[2];

        private readonly bool[] _running = new bool[2];

        private readonly bool[] _tailWag = new bool[2];

        /// <summary>Shared by both dragons, as in UW.EXE (dseg 91C).</summary>
        private int _tailCounter;

        public UWDragonAnimator(IUWDragonPort pictures, int rightShift, Func<int, int> next)
        {
            _pictures = pictures;
            _rightShift = rightShift;
            _next = next;
        }

        /// <summary>The animation a dragon plays, 0 for none.</summary>
        public int Current(int side)
        {
            return _current[side];
        }

        /// <summary>The dragon covers its eyes: its resting head is hidden.</summary>
        public bool IsCovering(int side)
        {
            return _current[side] == CoverAnimation;
        }

        /// <summary>An animation is under way on the overlay (its phase is not 0).</summary>
        public bool IsOverlayActive(int side)
        {
            return _phase[side] != 0;
        }

        /// <summary>
        /// A request from the game - UW.EXE UpdateUIAnim_seg036_3087_3DF case 4. Picks the dragon:
        /// a free one if only one is free, otherwise at random or the one without a waiting request.
        /// </summary>
        public void Request(int value)
        {
            if (value == _pending[0] || value == _pending[1] || value == _current[0] || value == _current[1])
                return;

            int side;

            if (_current[0] == 0 && _current[1] == 0)
                side = _next(2);
            else if (_current[0] != 0 && _current[1] == 0)
                side = 1;
            else if (_current[0] == 0)
                side = 0;
            else if (_pending[0] == 0 && _pending[1] == 0)
                side = _next(2);
            else if (_pending[0] != 0 && _pending[1] == 0)
                side = 1;
            else
                side = 0;

            _pending[side] = value;
            _running[side] = true;
        }

        /// <summary>One step of the 0.25 s clock (the Unity class keeps the time).</summary>
        public void Step()
        {
            // The flask bubble roll comes first in UW.EXE; it does not change the dragons.
            _next(32768);

            int roll = _next(32768);

            if (roll < TailRollThreshold && !_tailWag[roll & 1])
                _tailWag[roll & 1] = true;

            for (int side = 0; side < 2; side++)
            {
                if (_running[side])
                    StepSide(side);
            }
        }

        private void StepSide(int side)
        {
            if (_tailWag[side])
            {
                _pictures.ShowTail(side, s_tailSequence[_tailCounter] + (side * RightImageOffset));

                if (++_tailCounter >= s_tailSequence.Length)
                {
                    _tailCounter = 0;
                    _tailWag[side] = false;
                }
            }

            if (_phase[side] == 0 && _pending[side] != 0)
            {
                _current[side] = _pending[side];
                _phase[side] = 1;
            }

            switch (_current[side])
            {
                case 0:
                    if (!_tailWag[side])
                        _running[side] = false;
                    break;

                case ScrollAnimation:
                    StepScroll(side);
                    break;

                case NodAnimation:
                    StepNod(side);
                    break;

                case CoverAnimation:
                    StepCover(side);
                    break;
            }
        }

        private int First(int side) => s_firstFrame[_current[side] - 1] + (side * RightImageOffset);

        private int Last(int side) => s_lastFrame[_current[side] - 1] + (side * RightImageOffset);

        private void Begin(int side, int loops)
        {
            _pending[side] = 0;
            _counter[side] = First(side);
            _loop[side] = loops;

            // [side, animation - 1]: overlay corner (dseg 824/830, 91E/92A).
            (int X, int Y) corner = UWClassicLayout.Dragons.Overlay[side, _current[side] - 1];

            _pictures.PlaceOverlay(side, corner.X + (side * _rightShift), corner.Y);
        }

        private void End(int side)
        {
            _pictures.HideOverlay(side);
            _current[side] = 0;
            _phase[side] = 0;
        }

        /// <summary>Scroll: P1 start, P3 forward loop, P4 last pass, P5 hide.</summary>
        private void StepScroll(int side)
        {
            switch (_phase[side])
            {
                case 1:
                    Begin(side, 1);
                    _phase[side] = 3;
                    goto case 3;

                case 3:
                    _pictures.ShowOverlay(side, _counter[side]++);

                    if (_counter[side] > Last(side))
                    {
                        _counter[side] = First(side);
                        _loop[side]--;
                    }

                    if (_pending[side] != 0 || _loop[side] == 0)
                        _phase[side] = 4;
                    break;

                case 4:
                    _pictures.ShowOverlay(side, _counter[side]++);

                    if (_counter[side] > Last(side))
                        _phase[side] = 5;
                    break;

                case 5:
                    End(side);
                    break;
            }
        }

        /// <summary>Nod: P2 lead-in, P3 loop over the last two frames, P4 backward, P5 hide.</summary>
        private void StepNod(int side)
        {
            switch (_phase[side])
            {
                case 1:
                    Begin(side, 3);
                    _phase[side] = 2;
                    goto case 2;

                case 2:
                    _pictures.ShowOverlay(side, _counter[side]++);

                    if (_counter[side] > First(side) + 1)
                        _phase[side] = 3;
                    break;

                case 3:
                    _pictures.ShowOverlay(side, _counter[side]++);

                    if (_counter[side] > Last(side))
                    {
                        _counter[side] = First(side) + 2;
                        _loop[side]--;
                    }

                    if (_pending[side] != 0 || _loop[side] == 0)
                        _phase[side] = 4;
                    break;

                case 4:
                    _pictures.ShowOverlay(side, _counter[side]--);

                    if (_counter[side] < First(side))
                        _phase[side] = 5;
                    break;

                case 5:
                    End(side);
                    break;
            }
        }

        /// <summary>Cover: P1 hide the head, P2 forward, P3 hold, P4 backward, P5 head back.</summary>
        private void StepCover(int side)
        {
            switch (_phase[side])
            {
                case 1:
                    _pictures.HideHead(side);
                    Begin(side, 6);
                    _phase[side] = 2;
                    goto case 2;

                case 2:
                    _pictures.ShowOverlay(side, _counter[side]++);

                    if (_counter[side] > Last(side))
                    {
                        _counter[side]--;
                        _phase[side] = 3;
                    }
                    break;

                case 3:
                    if (_pending[side] != 0 || --_loop[side] == 0)
                        _phase[side] = 4;
                    break;

                case 4:
                    _pictures.ShowOverlay(side, --_counter[side]);

                    if (_counter[side] == First(side))
                        _phase[side] = 5;
                    break;

                case 5:
                    _pictures.ShowHead(side, HeadImage + (side * RightImageOffset));
                    End(side);
                    break;
            }
        }
    }
}
