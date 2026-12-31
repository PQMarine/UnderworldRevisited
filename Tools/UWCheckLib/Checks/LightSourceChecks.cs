using System;
using System.Globalization;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The light sources, the flicker and the ground-shadow rule, engine-free in UWLightSourceTable, UWFlicker and
    /// UWGroundShadowRule.
    ///
    /// THE TABLE PINS: every value of every row against the literals the Unity classes held (the
    /// remastered lights' recipes and the palette effects' light levels), and the lava's numbers
    /// from both classes.
    ///
    /// THE FORMULA PINS: each UWFlicker and UWGroundShadowRule function against a line-by-line
    /// transcription of the expression the Unity code computed (the light flicker, the lighting update, the
    /// palette effects' light update and source collection, the palette render toggle's rotation step,
    /// the remastered ground shadows' placement and the caster collection), on a grid
    /// of inputs and a stand-in noise, compared bit for bit: the same noise gives the same float.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckLightSources()
        {
            Check.Group("Light sources, flicker, ground shadows (cleanup step 6.4)");

            CheckLightSourceRows();
            CheckFlickerFormulas();
            CheckGroundShadowRule();
        }

        /// <summary>One expected row: Id, Tiles, Brightness, Flicker, Shadows, OpenFire, Glow,
        /// Fire, the palette light level, the glow threshold.</summary>
        private static readonly object[][] s_expectedLightRows =
        {
            new object[] { 145, 3f,   0.8f,  1f,    true,  true,  1.5f, 1f,    2f, 0f }, // torch
            new object[] { 146, 1.5f, 0.5f,  0.9f,  false, true,  1.2f, 0.35f, 1f, 0f }, // candle
            new object[] { 144, 3.5f, 0.9f,  0.08f, true,  false, 1f,   0f,    3f, 0f }, // lantern
            new object[] { 298, 4f,   1.1f,  1.2f,  true,  true,  1.8f, 1.8f,  3f, 0f }, // campfire
            new object[] { 120, 4f,   1.0f,  1.2f,  false, true,  2f,   1.4f,  3f, 0.25f }, // fire elemental (glow)
            new object[] { 297, 2f,   0.35f, 0f,    false, false, 1f,   0f,    1f, 0f }, // glowing stone
            new object[] { 184, 1.5f, 0.25f, 0f,    false, false, 0.8f, 0f,    1f, 0f }, // glowing mushroom
            new object[] { 279, 2.5f, 0.6f,  0f,    true,  false, 2f,   0f,    2f, 0.25f }, // orb (shadows and glow)
            new object[] { 274, 2.5f, 0.6f,  0f,    true,  false, 2f,   0f,    2f, 0.25f }, // orb stone (shadows and glow)
        };

        private void CheckLightSourceRows()
        {
            Check.Int("lights: nine glowing things", UWLightSourceTable.Count, s_expectedLightRows.Length);

            for (int at = 0; at < s_expectedLightRows.Length; at++)
            {
                object[] expected = s_expectedLightRows[at];
                int id = (int)expected[0];
                string name = "lights: id " + id;

                Check.Int(name + " in table order", Session.LightSourceTable.GetRow(at).Id, id);

                if (!Session.LightSourceTable.TryGet(id, out UWLightSourceTable.Row row))
                {
                    Check.Fail(name, "not in the table");

                    continue;
                }

                FloatPin(name + " tiles", row.Tiles, (float)expected[1]);
                FloatPin(name + " brightness", row.Brightness, (float)expected[2]);
                FloatPin(name + " flicker", row.Flicker, (float)expected[3]);
                Check.Bool(name + " shadows", row.Shadows, (bool)expected[4]);
                Check.Bool(name + " open fire", row.OpenFire, (bool)expected[5]);
                Check.Bool(name + " IsOpenFire", Session.LightSourceTable.IsOpenFire(id), (bool)expected[5]);
                FloatPin(name + " glow", row.Glow, (float)expected[6]);
                FloatPin(name + " fire", row.Fire, (float)expected[7]);
                FloatPin(name + " palette level", row.PaletteLightLevel, (float)expected[8]);
                FloatPin(name + " glow threshold", row.GlowThreshold, (float)expected[9]);
                Check.Bool(name + " is a light source", Session.LightSourceTable.IsLightSource(id), true);
            }

            // The lit carried lights (148-151), the taper and other things are not placed sources.
            foreach (int id in new[] { 0, 147, 148, 149, 150, 151, 299, 0x40, 1023 })
                Check.Bool("lights: id " + id + " is no light source", Session.LightSourceTable.IsLightSource(id), false);

            FloatPin("lights: fallback colour red", UWLightSourceTable.FallbackRed, 1f);
            FloatPin("lights: fallback colour green", UWLightSourceTable.FallbackGreen, 0.78f);
            FloatPin("lights: fallback colour blue", UWLightSourceTable.FallbackBlue, 0.5f);

            FloatPin("lights: lava tiles (Remastered)", UWLightSourceTable.LavaTiles, 3f);
            FloatPin("lights: lava brightness (Remastered)", UWLightSourceTable.LavaBrightness, 0.7f);
            FloatPin("lights: lava flicker (Remastered)", UWLightSourceTable.LavaFlicker, 0.12f);
            FloatPin("lights: lava red", UWLightSourceTable.LavaRed, 1f);
            FloatPin("lights: lava green", UWLightSourceTable.LavaGreen, 0.45f);
            FloatPin("lights: lava blue", UWLightSourceTable.LavaBlue, 0.12f);
            FloatPin("lights: lava level (palette)", UWLightSourceTable.LavaPaletteLightLevel, 1f);
            FloatPin("lights: lava dimming (palette)", UWLightSourceTable.LavaPaletteDim, 3f);
        }

        /// <summary>A stand-in for Mathf.PerlinNoise: any deterministic 0..1 function will do, the
        /// pins compare the same noise through the old and the new expression.</summary>
        private static float StandInNoise(float x, float y)
        {
            double value = Math.Sin((x * 12.9898) + (y * 78.233)) * 43758.5453;

            return (float)(value - Math.Floor(value));
        }

        private static readonly UWFlicker.Noise2D s_standInNoise = StandInNoise;

        private static void CheckFlickerFormulas()
        {
            Func<float, float, float> p = StandInNoise;
            UWFlicker.Noise2D noise = s_standInNoise;
            int mismatch = 0;
            int cases = 0;

            float[] times = { 0f, 0.016f, 0.5f, 1f, 3.3f, 17.25f, 123.456f, 3600.5f };
            float[] seeds = { 0f, 12.5f, 57.31f, 99.99f };
            float[] amounts = { 0f, 0.06f, 0.1f, 0.35f, 1.2f };

            foreach (float time in times)
            {
                foreach (float seed in seeds)
                {
                    // UWLightFlicker.Update before the step.
                    float oldNoise = (p(seed, time * 4.1f) * 0.65f)
                        + (p(seed + 17.3f, time * 11.7f) * 0.35f);
                    float newNoise = UWFlicker.PlacedNoise(noise, seed, time);

                    cases++;
                    mismatch += oldNoise == newNoise ? 0 : 1;

                    foreach (float amount in amounts)
                    {
                        float oldFactor = 1f - (amount * oldNoise);

                        cases++;
                        mismatch += oldFactor == UWFlicker.PlacedFactor(amount, newNoise) ? 0 : 1;

                        // The jitter: (noise - 0.5) * (2 * jitter) per axis.
                        float scale = 2f * amount;
                        float oldX = (p(seed + 3.1f, time * 6.3f) - 0.5f) * scale;
                        float oldY = (p(seed + 7.7f, time * 5.1f) - 0.5f) * scale;
                        float oldZ = (p(seed + 11.9f, time * 6.9f) - 0.5f) * scale;

                        UWFlicker.Jitter(noise, seed, time, amount, out float x, out float y, out float z);

                        cases++;
                        mismatch += oldX == x && oldY == y && oldZ == z ? 0 : 1;
                    }
                }

                // UWLighting.Update before the step (speed 6.5, the Inspector default).
                foreach (float speed in new[] { 6.5f, 1f, 10f })
                {
                    float oldNoise = p(time * speed, 0f) + p(0f, time * speed * 0.37f);
                    float newNoise = UWFlicker.CarriedNoise(noise, time, speed);

                    cases++;
                    mismatch += oldNoise == newNoise ? 0 : 1;

                    foreach (float amount in amounts)
                    {
                        cases++;
                        mismatch += (1f + ((oldNoise - 1f) * amount)) == UWFlicker.CarriedFactor(amount, newNoise) ? 0 : 1;
                    }
                }

                // UWPaletteEffects before the step: the phase from the place, the swing of 0.5 levels.
                foreach (float x in new[] { 0f, 96f, 1234.5f, 4000f })
                {
                    foreach (float z in new[] { 0f, 32f, 2047.75f })
                    {
                        float oldPhase = (x * 0.137f) + (z * 0.711f);
                        float newPhase = UWFlicker.PalettePhase(x, z);

                        cases++;
                        mismatch += oldPhase == newPhase ? 0 : 1;

                        foreach (float baseLevel in new[] { 1f, 2f, 3f })
                        {
                            float oldNoise = p(oldPhase, time * 3f) - 0.5f;
                            float oldLevel = baseLevel + (oldNoise * 2f * 0.5f);

                            cases++;
                            mismatch += oldLevel == UWFlicker.PaletteFireLevel(noise, newPhase, time, baseLevel) ? 0 : 1;
                        }
                    }
                }

                // The palette rotation's step (Mathf.FloorToInt(Time.time * steps)).
                foreach (float steps in new[] { 4f, 1f, 7.5f, 0f })
                {
                    float product = time * steps;

                    cases++;
                    mismatch += (int)Math.Floor(product) == UWFlicker.RotationStep(time, steps) ? 0 : 1;
                }
            }

            Check.Int("flicker: " + cases + " cases equal the expressions before the step", mismatch, 0);

            Check.Int("flicker: rotation step at 2.99 s, 4 a second", UWFlicker.RotationStep(2.99f, 4f), 11);
            Check.Int("flicker: rotation step at 3 s, 4 a second", UWFlicker.RotationStep(3f, 4f), 12);
            FloatPin("flicker: palette fire swing", UWFlicker.PaletteFireSwing, 0.5f);
        }

        private void CheckGroundShadowRule()
        {
            Check.Bool("ground shadow: a key casts one", Session.GroundShadowRule.Casts(0x100, false), true);
            Check.Bool("ground shadow: nothing in flight", Session.GroundShadowRule.Casts(0x100, true), false);

            for (int at = 0; at < UWLightSourceTable.Count; at++)
            {
                int id = Session.LightSourceTable.GetRow(at).Id;

                Check.Bool("ground shadow: light source " + id + " casts none", Session.GroundShadowRule.Casts(id, false), false);
            }

            FloatPin("ground shadow: smallest diameter", UWGroundShadowRule.MinDiameter, 10f);
            FloatPin("ground shadow: width without a collider", UWGroundShadowRule.FallbackWidth, 16f);
            FloatPin("ground shadow: palette levels at most", UWGroundShadowRule.MaxPaletteLevels, 6f);

            int mismatch = 0;
            int cases = 0;
            float[] sizes = { 0f, 2f, 9.99f, 10f, 16f, 23.5f, 64f, 120f };

            foreach (float x in sizes)
            {
                foreach (float z in sizes)
                {
                    // Mathf.Max(size.x, size.z), the collider's larger side.
                    float oldWidth = x > z ? x : z;
                    float width = UWGroundShadowRule.Width(true, x, z);

                    cases++;
                    mismatch += oldWidth == width ? 0 : 1;

                    // UWPaletteEffects.CollectCasters: Mathf.Max(10, width) * 0.5.
                    cases++;
                    mismatch += ((10f > oldWidth ? 10f : oldWidth) * 0.5f) == UWGroundShadowRule.PaletteRadius(width) ? 0 : 1;

                    // UWRemasterGroundShadows.Place: Mathf.Max(10, width * size).
                    foreach (float size in new[] { 0.5f, 1f, 1.3f, 2f })
                    {
                        float product = oldWidth * size;

                        cases++;
                        mismatch += (10f > product ? 10f : product) == UWGroundShadowRule.RemasterDiameter(width, size) ? 0 : 1;
                    }
                }
            }

            Check.Int("ground shadow: " + cases + " sizes equal the expressions before the step", mismatch, 0);
            FloatPin("ground shadow: no collider", UWGroundShadowRule.Width(false, 40f, 40f), 16f);
        }

        private static void FloatPin(string name, float actual, float expected)
        {
            Check.Str(name, actual.ToString("R", CultureInfo.InvariantCulture), expected.ToString("R", CultureInfo.InvariantCulture));
        }
    }
}
