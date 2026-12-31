#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>The setting IceGrip: how the second game's ice holds the feet.</summary>
    public enum UWIceGripEnum
    {
        /// <summary>As the original: the ice slides, and at speed the steering does nothing.</summary>
        Off = 0,

        /// <summary>The ice still slides, but the steering always takes at least a sixteenth of the way an
        /// original frame: a drift of about two seconds.</summary>
        Half = 1,

        /// <summary>Flat ice grips like ground: no slide, no bounce off walls. Ice slopes stay the original's under every
        /// mode (UWPlayerMotion.IceAndCurrents): puzzles may need their push.</summary>
        Full = 2
    }

    /// <summary>
    /// THE ICE GRIP (a gameplay aid against the sliding; for every motion
    /// mode, Original, Smooth and Modern, and both schemes, off by default). The original's rule stays the path
    /// (UWPlayerMotion.IceAndCurrents, PHYSICS.C:405-428): HALF only raises the strength munge_vectors blends
    /// with to at least HalfStrength, so the slide, the bounce and the slope push stay; FULL makes the ice tile
    /// count as ice without effects (the floor bits 7 of the original) and slides along walls as on ground.
    /// Read live at every frame (UWProgramRun.IceGrip). Only the second game has ice.
    /// </summary>
    public static class UWIceGrip
    {
        /// <summary>Half's least strength per original frame: a sixteenth of munge_vectors' whole way (0x40), so
        /// steering and braking take about two thirds after a second and nearly all after three. Half should still
        /// slide noticeably, yet stay steerable.</summary>
        public const int HalfStrength = 0x04;

        /// <summary>
        /// HALF'S BLEND: as munge_vectors' ice kind - the first motion moved towards the second
        /// by strength / 0x40 - but in exact numbers. The original's loses about a sixteenth of the speed every call
        /// (the table sine over 0x800 at most 15, the sum over 16), harmless where the original blends only at low
        /// speed, a brake on the run where Half blends at every speed. Headings in the full circle of 16 bits (0
        /// north, clockwise); standing keeps the first heading.
        /// </summary>
        public static void Blend(int heading, int speed, int heading2, int speed2, int strength,
            out int outHeading, out int outSpeed)
        {
            if (strength <= 0)
            {
                outHeading = heading;
                outSpeed = speed;

                return;
            }

            double k = Math.Min(strength, UWMotionVariantUw2.MungeFull) / (double)UWMotionVariantUw2.MungeFull;
            double a1 = heading * Math.PI * 2.0 / 65536.0;
            double a2 = heading2 * Math.PI * 2.0 / 65536.0;
            double x1 = Math.Sin(a1) * speed;
            double y1 = Math.Cos(a1) * speed;
            double x = x1 + (((Math.Sin(a2) * speed2) - x1) * k);
            double y = y1 + (((Math.Cos(a2) * speed2) - y1) * k);

            outSpeed = UWRounding.HalfToEven(Math.Sqrt((x * x) + (y * y)));
            outHeading = outSpeed > 0 ? UWRounding.HalfToEven(Math.Atan2(x, y) * 65536.0 / (Math.PI * 2.0)) & 0xFFFF : heading;
        }

        /// <summary>The original's strength per original frame under the mode: Off as it is, Half at least
        /// HalfStrength, Full the whole way.</summary>
        public static int Strength(int original, UWIceGripEnum mode)
        {
            switch (mode)
            {
                case UWIceGripEnum.Half:
                    return Math.Max(original, HalfStrength);
                case UWIceGripEnum.Full:
                    return UWMotionVariantUw2.MungeFull;
                default:
                    return original;
            }
        }
    }
}
