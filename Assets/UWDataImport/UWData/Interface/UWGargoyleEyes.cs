#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GARGOYLE'S EYES ABOVE THE VIEW, BOTH GAMES': adjust_eyes of uw1 and uw2 ui/PANELS.C. A hit on a creature
    /// (do_damage) lights them in the colour of its condition: they open in steps, stay wide for sixteen steps and close
    /// again. A hit while they are lit keeps them wide anew. What is drawn is the front end's: the classic frame shows
    /// Picture, the modern heading strip StripPicture with Alpha, the condition and the name.
    /// </summary>
    public sealed class UWGargoyleEyes
    {
        /// <summary>One call of adjust_eyes: a slow element of update_screen, called when the 1/256 s clock's now >> 6
        /// changes - every 64 ticks, a quarter of a second.</summary>
        public const float StepSeconds = 64f / 256f;

        /// <summary>EYES.GR 0, the eyes unlit.</summary>
        public const int RestPicture = 0;

        /// <summary>Each condition's three pictures follow the last one's (eyes_seq[eyes_frame++] + (setting[7] - 1) * 3).</summary>
        public const int PicturesPerCondition = 3;

        /// <summary>The course waits before this frame, the widest picture on the screen (eyes_frame == 3 &amp;&amp; wait &lt; 0x10).</summary>
        public const int HoldFrame = 3;

        public const int HoldSteps = 0x10;

        /// <summary>The frame a hit on lit eyes goes back to: the widest picture.</summary>
        private const int WidestFrame = 2;

        /// <summary>eyes_seq less the sprite base: the first condition's pictures, opening and closing.</summary>
        private static readonly int[] s_blink = { 1, 2, 3, 2, 1 };

        /// <summary>How long the heading strip stays open after a hit: as long as the course holds its widest picture.</summary>
        public const float StripSeconds = HoldSteps * StepSeconds;

        /// <summary>The strip's eyes fade in and out in this time, the modern look's own.</summary>
        public const float StripFadeSeconds = 0.3f;

        /// <summary>The time towards the next step. It runs on at rest too, as the original's clock does.</summary>
        private float _time;

        /// <summary>The condition of a hit the next step takes up (goal[7]), 1 healthy to 3 critical; 0 without one.</summary>
        private int _hit;

        /// <summary>The condition the course runs in (setting[7]); 0 at rest.</summary>
        private int _condition;

        /// <summary>The frame drawn next (eyes_frame).</summary>
        private int _frame;

        /// <summary>The steps the widest picture has been held (wait).</summary>
        private int _held;

        /// <summary>The seconds the strip stays lit.</summary>
        private float _stripLeft;

        /// <summary>The picture of EYES.GR on the classic frame now.</summary>
        public int Picture { get; private set; }

        /// <summary>The condition of the creature hit last: 0 healthy, 1 wounded, 2 critical.</summary>
        public int Group { get; private set; }

        /// <summary>The creature hit last, as the crosshair names it.</summary>
        public string? Name { get; private set; }

        /// <summary>The heading strip shows the eyes, or they still fade there.</summary>
        public bool IsStripLit => _stripLeft > 0f || Alpha > 0f;

        /// <summary>How strongly the strip shows them. A further hit leaves lit eyes lit.</summary>
        public float Alpha { get; private set; }

        /// <summary>The strip's picture: the course's while it runs, in the colour of the last hit at once; the widest after it.</summary>
        public int StripPicture
        {
            get
            {
                int frame = _condition != 0 || _hit != 0 ? Math.Max(_frame - 1, 0) : WidestFrame;

                return PictureOf(frame, Group + 1);
            }
        }

        /// <summary>The player hit a creature: its hit points left against its table's average (UWCombat.GetEyesGroup).</summary>
        public void Show(int hitPoints, int averageHitPoints, string? name)
        {
            Group = UWCombat.GetEyesGroup(hitPoints, averageHitPoints);
            Name = name;
            _hit = Group + 1;
            _stripLeft = StripSeconds;
        }

        /// <summary>One frame, with the game clock's seconds since the last.</summary>
        public void Advance(float deltaSeconds)
        {
            _time += deltaSeconds;

            while (_time >= StepSeconds)
            {
                _time -= StepSeconds;
                Step();
            }

            float fade = deltaSeconds / StripFadeSeconds;

            _stripLeft = Math.Max(_stripLeft - deltaSeconds, 0f);
            Alpha = _stripLeft > 0f ? Math.Min(Alpha + fade, 1f) : Math.Max(Alpha - fade, 0f);
        }

        /// <summary>adjust_eyes. A hit of another condition while the eyes still open only changes the colour, the
        /// opening goes on.</summary>
        private void Step()
        {
            if (_hit != 0)
            {
                if (_hit == _condition || _held != 0)
                {
                    _frame = WidestFrame;
                    _held = 0;
                }

                _condition = _hit;
                _hit = 0;
            }

            if (_condition == 0)
                return;

            if (_frame == HoldFrame && _held < HoldSteps)
            {
                _held++;

                return;
            }

            if (_frame < s_blink.Length)
            {
                Picture = PictureOf(_frame, _condition);
                _frame++;

                return;
            }

            Picture = RestPicture;
            _condition = 0;
            _frame = 0;
            _held = 0;
        }

        private static int PictureOf(int frame, int condition)
        {
            return s_blink[frame] + ((condition - 1) * PicturesPerCondition);
        }
    }
}
