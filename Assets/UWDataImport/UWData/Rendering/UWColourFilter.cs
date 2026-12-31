#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Colour help for colour vision deficiencies, engine-free: a 3x3
    /// matrix over the colours plus brightness and contrast.
    ///
    /// HOW IT WORKS (daltonisation, the usual method): first the picture is simulated as the eye
    /// in question sees it. What is lost in that step - the difference between the original and
    /// the simulation - is then put back into the channels the eye CAN tell apart. For red-green
    /// deficiencies that means the lost red-green difference ends up in green and blue, so a red
    /// and a green object that looked alike now differ in brightness and in blue.
    ///
    /// Both steps are linear, so they collapse into one matrix: M = I + S * (I - Sim). The host
    /// applies it to whatever carries colour - the palette table of the interface and the
    /// palette renderer, the pictures of the menu screens, and, in the Remastered path, the
    /// channel mixer of the render pipeline.
    ///
    /// The simulation matrices are the ones commonly used for protanopia, deuteranopia and
    /// tritanopia; the redistribution is the classic one from the daltonisation papers.
    /// </summary>
    public class UWColourFilter
    {
        public enum ModeEnum
        {
            /// <summary>No change.</summary>
            Off = 0,

            /// <summary>Red-blind (protanopia).</summary>
            Red = 1,

            /// <summary>Green-blind (deuteranopia).</summary>
            Green = 2,

            /// <summary>Blue-blind (tritanopia).</summary>
            Blue = 3
        }

        private static readonly float[] s_protanopia =
        {
            0.567f, 0.433f, 0.000f,
            0.558f, 0.442f, 0.000f,
            0.000f, 0.242f, 0.758f
        };

        private static readonly float[] s_deuteranopia =
        {
            0.625f, 0.375f, 0.000f,
            0.700f, 0.300f, 0.000f,
            0.000f, 0.300f, 0.700f
        };

        private static readonly float[] s_tritanopia =
        {
            0.950f, 0.050f, 0.000f,
            0.000f, 0.433f, 0.567f,
            0.000f, 0.475f, 0.525f
        };

        /// <summary>Where the lost difference goes. For red and green deficiencies into green and
        /// blue, for the blue one into red and green.</summary>
        private static readonly float[] s_shiftRedGreen =
        {
            0.000f, 0.000f, 0.000f,
            0.700f, 1.000f, 0.000f,
            0.700f, 0.000f, 1.000f
        };

        private static readonly float[] s_shiftBlue =
        {
            1.000f, 0.000f, 0.700f,
            0.000f, 1.000f, 0.700f,
            0.000f, 0.000f, 0.000f
        };

        /// <summary>The matrix in use, row by row (nine values).</summary>
        public float[] Matrix { get; private set; } = Identity();

        public ModeEnum Mode { get; private set; }

        /// <summary>Brightness as a factor, 1 leaves it alone.</summary>
        public float Brightness { get; private set; } = 1f;

        /// <summary>Contrast as a factor around mid grey, 1 leaves it alone.</summary>
        public float Contrast { get; private set; } = 1f;

        public bool IsActive => Mode != ModeEnum.Off
            || Math.Abs(Brightness - 1f) > 0.001f || Math.Abs(Contrast - 1f) > 0.001f;

        /// <summary>Whether the colour matrix alone does anything - the render pipeline needs to
        /// know, it does brightness and contrast itself.</summary>
        public bool HasMatrix => Mode != ModeEnum.Off;

        /// <summary>
        /// Sets the correction. strength runs from 0 (off) to 1 (full daltonisation) and simply
        /// blends between the identity and the matrix.
        /// </summary>
        public void Set(ModeEnum mode, float strength, float brightness, float contrast)
        {
            Mode = mode;
            Brightness = brightness;
            Contrast = contrast;

            if (mode == ModeEnum.Off)
            {
                Matrix = Identity();

                return;
            }

            float[] simulation = mode == ModeEnum.Red
                ? s_protanopia : (mode == ModeEnum.Green ? s_deuteranopia : s_tritanopia);

            float[] shift = mode == ModeEnum.Blue ? s_shiftBlue : s_shiftRedGreen;

            // M = I + S * (I - Sim)
            float[] lost = new float[9];

            for (int at = 0; at < 9; at++)
                lost[at] = (at % 4 == 0 ? 1f : 0f) - simulation[at];

            float[] matrix = Multiply(shift, lost);

            for (int at = 0; at < 9; at++)
                matrix[at] += at % 4 == 0 ? 1f : 0f;

            // Strength: between doing nothing and the full correction.
            float clampedStrength = strength < 0f ? 0f : (strength > 1f ? 1f : strength);

            for (int at = 0; at < 9; at++)
            {
                float identity = at % 4 == 0 ? 1f : 0f;

                matrix[at] = identity + ((matrix[at] - identity) * clampedStrength);
            }

            Matrix = matrix;
        }

        /// <summary>One colour through matrix, brightness and contrast. Values 0 to 255 in and
        /// out.</summary>
        public void Apply(ref byte red, ref byte green, ref byte blue)
        {
            if (!IsActive)
                return;

            float inRed = red / 255f;
            float inGreen = green / 255f;
            float inBlue = blue / 255f;

            float outRed = (Matrix[0] * inRed) + (Matrix[1] * inGreen) + (Matrix[2] * inBlue);
            float outGreen = (Matrix[3] * inRed) + (Matrix[4] * inGreen) + (Matrix[5] * inBlue);
            float outBlue = (Matrix[6] * inRed) + (Matrix[7] * inGreen) + (Matrix[8] * inBlue);

            red = ToByte(Adjust(outRed));
            green = ToByte(Adjust(outGreen));
            blue = ToByte(Adjust(outBlue));
        }

        private float Adjust(float value)
        {
            return ((value * Brightness) - 0.5f) * Contrast + 0.5f;
        }

        private static byte ToByte(float value)
        {
            int rounded = (int)((value * 255f) + 0.5f);

            return (byte)(rounded < 0 ? 0 : (rounded > 255 ? 255 : rounded));
        }

        private static float[] Identity()
        {
            return new float[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
        }

        /// <summary>Row-by-row product of two 3x3 matrices.</summary>
        private static float[] Multiply(float[] left, float[] right)
        {
            float[] result = new float[9];

            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    float sum = 0f;

                    for (int at = 0; at < 3; at++)
                        sum += left[(row * 3) + at] * right[(at * 3) + column];

                    result[(row * 3) + column] = sum;
                }
            }

            return result;
        }
    }
}
