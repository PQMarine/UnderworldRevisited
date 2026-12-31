#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FLICKER RULES in one place: the formulas behind the placed
    /// Remastered lights (UWLightFlicker), the carried light (UWLighting) and the palette light
    /// sources (UWPaletteEffects). Which source flickers at all is the table's (UWLightSourceTable:
    /// Flicker, OpenFire).
    ///
    /// THE NOISE IS THE FRONT END'S: every formula takes a two-dimensional noise in 0..1 (Unity
    /// passes Mathf.PerlinNoise, see UWLightFlicker.Perlin), so the shapes, rates and amplitudes
    /// stay here and the front end only supplies the noise. Every rate
    /// is per second of the front end's clock (Unity: Time.time), not per frame.
    ///
    /// THE ORIGINAL'S OWN FLICKER is no noise at all: it rotates colour ranges of the palette
    /// (UWPaletteRotation) - the flames of wall torches, the torch and candle icons, the light
    /// spell's icon. RotationStep is that clock, shared by the palette path's rotation table (world
    /// and icons, UWRenderPathHost) and the Remastered pre-baked texture steps
    /// (UWAnimatedTextures).
    /// </summary>
    public static class UWFlicker
    {
        /// <summary>A noise in 0..1 over two coordinates.</summary>
        public delegate float Noise2D(float x, float y);

        // ------------------------------------------------- Placed lights (Remastered)

        /// <summary>
        /// The placed light's noise, 0..1: TWO NOISE VALUES layered, a slow one for the rise and
        /// fall of the flame and a fast one for the twitching - with only one it looks periodic.
        /// The seed is the light's own (random per light), so no two lights flicker alike.
        /// </summary>
        public static float PlacedNoise(Noise2D noise, float seed, float time)
        {
            return (noise(seed, time * 4.1f) * 0.65f)
                + (noise(seed + 17.3f, time * 11.7f) * 0.35f);
        }

        /// <summary>The factor on a placed light's intensity (and on its sprite's glow, with the
        /// much weaker RemasterSpriteFlicker as the amount): the noise only ever dims.</summary>
        public static float PlacedFactor(float amount, float noise)
        {
            return 1f - (amount * noise);
        }

        /// <summary>
        /// THE JITTER of open fire, the real gain: a light that only gets brighter and darker looks
        /// like a bad light bulb. If it also wanders by one or two units, the shadows dance on the
        /// wall - that is what fire looks like. The offset from the light's resting place, in world units; the carried light
        /// uses seed 0.
        /// </summary>
        public static void Jitter(Noise2D noise, float seed, float time, float jitter,
            out float x, out float y, out float z)
        {
            float scale = 2f * jitter;

            x = (noise(seed + 3.1f, time * 6.3f) - 0.5f) * scale;
            y = (noise(seed + 7.7f, time * 5.1f) - 0.5f) * scale;
            z = (noise(seed + 11.9f, time * 6.9f) - 0.5f) * scale;
        }

        // ------------------------------------------------- Carried light

        /// <summary>The carried light's noise, 0..2: two superimposed noise values so that the
        /// flicker does not look periodic; the speed is UWLighting's Inspector value.</summary>
        public static float CarriedNoise(Noise2D noise, float time, float speed)
        {
            return noise(time * speed, 0f)
                + noise(0f, time * speed * 0.37f);
        }

        /// <summary>The factor on the carried light's intensity: around 1, by the amount (the
        /// Inspector's, or RemasterFireFlicker for open fire in the hand in Remastered).</summary>
        public static float CarriedFactor(float amount, float noise)
        {
            return 1f + ((noise - 1f) * amount);
        }

        // ------------------------------------------------- Palette light sources

        /// <summary>How far the light level of open fire swings, in levels.</summary>
        public const float PaletteFireSwing = 0.5f;

        /// <summary>A palette source's phase of the flicker, from where it stood when found (world
        /// units), so two fires side by side do not swing together.</summary>
        public static float PalettePhase(float x, float z)
        {
            return (x * 0.137f) + (z * 0.711f);
        }

        /// <summary>The light level of a changing palette source (open fire, a creature): its
        /// base level swung by up to PaletteFireSwing either way.</summary>
        public static float PaletteFireLevel(Noise2D noise, float phase, float time, float baseLevel)
        {
            float centred = noise(phase, time * 3f) - 0.5f;

            return baseLevel + (centred * 2f * PaletteFireSwing);
        }

        // ------------------------------------------------- The original's palette rotation

        /// <summary>The palette rotation's step at this time (UWSettings.PaletteRotationStepsPerSecond,
        /// independent of the frame rate); the caller wraps it to the table's step count.</summary>
        public static int RotationStep(float time, float stepsPerSecond)
        {
            // Through a float, as Unity's Mathf.FloorToInt(float) took it before the step.
            float steps = time * stepsPerSecond;

            return (int)Math.Floor(steps);
        }
    }
}
