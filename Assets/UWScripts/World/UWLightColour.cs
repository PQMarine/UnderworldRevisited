using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The light colour of an item as a Unity Color, for the placed lights (UWRemasterLights) and the
    /// carried light of the player (UWLighting), so that both match each other. The colour itself is
    /// worked out engine-free in UWObjectLightColour; an image without colour information gives the caller's fallback.
    /// </summary>
    public static class UWLightColour
    {
        /// <summary>The warm fire colour for an image without colour information
        /// (UWLightSourceTable.Fallback*), one value for the placed lights and the carried item.</summary>
        public static readonly Color Fallback = new Color(UWLightSourceTable.FallbackRed,
            UWLightSourceTable.FallbackGreen, UWLightSourceTable.FallbackBlue);

        public static Color FromObject(UWGameSession session, int id, Color fallback, int tone)
        {
            float red, green, blue;

            return Toned(session.ObjectLightColour.TryGet(id, out red, out green, out blue)
                ? new Color(red, green, blue)
                : fallback, tone);
        }

        public const int ToneWarm = 0;

        public const int ToneCool = 1;

        public const int ToneWhite = 2;

        /// <summary>The cool white the Cooler preset mixes in, half and half.</summary>
        private static readonly Color s_coolWhite = new Color(0.82f, 0.9f, 1f);

        private const float CoolShare = 0.5f;

        /// <summary>
        /// THE LIGHT COLOUR PRESET (UWUserSettings.LightTone): Warm keeps each light
        /// its item's colour; Cooler mixes it half with a cool white; White makes it a neutral white. Both
        /// keep the colour's luminance, so a light does not grow brighter or darker by its tone. The
        /// lava's lights are no items' and keep their red.
        /// </summary>
        public static Color Toned(Color colour, int tone)
        {
            if (tone != ToneCool && tone != ToneWhite)
                return colour;

            float luminance = Luminance(colour);

            if (tone == ToneWhite)
                return new Color(luminance, luminance, luminance, colour.a);

            Color cool = s_coolWhite * (luminance / Mathf.Max(Luminance(s_coolWhite), 0.0001f));
            Color mixed = Color.Lerp(colour, cool, CoolShare);

            mixed *= luminance / Mathf.Max(Luminance(mixed), 0.0001f);
            mixed.a = colour.a;

            return mixed;
        }

        private static float Luminance(Color colour)
        {
            return (0.2126f * colour.r) + (0.7152f * colour.g) + (0.0722f * colour.b);
        }
    }
}
