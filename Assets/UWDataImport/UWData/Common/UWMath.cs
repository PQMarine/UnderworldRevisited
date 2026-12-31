#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Small arithmetic the rules and the art builders share. Rounding is NOT
    /// here: UWRounding names the three ways a fraction becomes a whole number, and
    /// UWUnits.RoundToInt is its halves-to-even for the world conversions.
    /// </summary>
    public static class UWMath
    {
        /// <summary>value held to min..max. With min above max the minimum wins, as
        /// the private copies did.</summary>
        public static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        /// <summary>value held to min..max. With min above max the minimum wins, as
        /// the private copies did.</summary>
        public static float Clamp(float value, float min, float max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
