#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE ARROW KEYS' RULES IN THE KIT'S WINDOWS: what Left and
    /// Right do to a slider with the focus, and how far a scrolled area or a window moves so the entry
    /// with the focus shows whole. The kit (UWKitRows, UWKitKeyNav) reads the keys and draws; the
    /// arithmetic is here, in layout units, so the self-check holds it without the engine.
    ///
    /// A SLIDER BY THE KEYS: Left and Right move it by its row's own step - the volumes' five per cent,
    /// the grime's half steps, Shadows at once whole steps, whatever the row snaps to - and land on that
    /// step's grid as the bar's own drag lands (the value rounded to a multiple of the step, as
    /// UWKitRows.Slider snaps it), kept within the slider's ends. A row without a step of its own (the
    /// colours, most Remastered effects: the bar sets any value) moves by about a twentieth of its range,
    /// rounded down to 1, 2 or 5 times a power of ten so the values read round (0.05 over 0 to 1, 0.1
    /// over 0 to 3, 0.2 over 0 to 4, 0.01 over 0 to 0.2).
    /// </summary>
    public static class UWKeyNavRules
    {
        /// <summary>A slider without a step of its own crosses its range in about this many key steps.</summary>
        private const float StepsPerRange = 20f;

        /// <summary>What a key moves a slider by: the row's step, or for a row without one about
        /// 1/StepsPerRange of the range as 1, 2 or 5 times a power of ten (0 for an empty range).</summary>
        public static float SliderKeyStep(float step, float min, float max)
        {
            if (step > 0f)
                return step;

            float range = Math.Abs(max - min);

            if (!(range > 0f))
                return 0f;

            // A hair over the share, so a share that is itself round (1/20 = 0.05) is not lost to the
            // float's last bit.
            double wanted = range / StepsPerRange * 1.00001;
            double power = Math.Pow(10.0, Math.Floor(Math.Log10(wanted)));
            double roundStep = power * 5.0 <= wanted ? power * 5.0 : (power * 2.0 <= wanted ? power * 2.0 : power);

            return (float)roundStep;
        }

        /// <summary>The value a key moves a slider to, direction -1 (Left) or 1 (Right): one key step
        /// (SliderKeyStep) on, on the step's grid as the bar snaps (the multiple of the step nearest to
        /// it, rounded as Mathf.Round), within min and max. An off-grid value moves to the grid point
        /// beyond it in that direction.</summary>
        public static float SliderKeyValue(float value, int direction, float step, float min, float max)
        {
            float keyStep = SliderKeyStep(step, min, max);

            if (direction == 0 || !(keyStep > 0f))
                return value;

            float at = (value + (Math.Sign(direction) * keyStep)) / keyStep;
            float snapped = (float)UWRounding.HalfToEvenWhole(at) * keyStep;
            float low = Math.Min(min, max);
            float high = Math.Max(min, max);

            return snapped < low ? low : (snapped > high ? high : snapped);
        }

        /// <summary>
        /// How far a stretch start..end has to move to lie within low..high: 0 where it does
        /// already, else the least move - negative up (or left), positive down (or right); a stretch
        /// longer than the room moves its start to low. A window dragged partly off the screen
        /// (the palette effects') moves by it so the focused row shows.
        /// </summary>
        public static float RevealShift(float start, float end, float low, float high)
        {
            if (end - start >= high - low || start < low)
                return low - start;

            if (end > high)
                return high - end;

            return 0f;
        }

        /// <summary>
        /// The scroll position at which a scrolled area view high shows its inside's stretch
        /// top..bottom whole (the inside's own coordinates, scroll the position now): unchanged
        /// where it shows, else moved by the least, a stretch taller than the view to its top - and kept
        /// within 0 and room (how far the inside can scroll).
        /// </summary>
        public static float RevealScroll(float scroll, float view, float top, float bottom, float room)
        {
            float newScroll = scroll - RevealShift(top - scroll, bottom - scroll, 0f, view);
            float clampedRoom = Math.Max(0f, room);

            return newScroll < 0f ? 0f : (newScroll > clampedRoom ? clampedRoom : newScroll);
        }
    }
}
