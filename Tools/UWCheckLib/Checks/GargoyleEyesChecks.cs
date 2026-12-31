using System.Collections.Generic;
using System.Text;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE GARGOYLE'S EYES (UWGargoyleEyes): the course of adjust_eyes step by step - opening, sixteen steps wide, closing,
    /// a further hit at each stage -, the heading strip's light, and the pictures at their place in both games' data.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckGargoyleEyes(CheckContext context)
        {
            Check.Group("The gargoyle's eyes (adjust_eyes, both games)");

            UWGargoyleEyes eyes = new UWGargoyleEyes();

            Check.Str("eyes: at rest without a hit", EyeSteps(eyes, 8), "0x8");

            // Healthy pictures 1 to 3, wounded 4 to 6, critical 7 to 9.
            eyes.Show(30, 30, "a rat");
            Check.Str("eyes: open, wide for sixteen steps more, close", EyeSteps(eyes, 24), "1x1 2x1 3x17 2x1 1x1 0x3");

            eyes.Show(15, 30, "a rat");
            Check.Str("eyes: a wounded creature's", EyeSteps(eyes, 24), "4x1 5x1 6x17 5x1 4x1 0x3");

            eyes.Show(5, 30, "a rat");
            Check.Str("eyes: a critical creature's", EyeSteps(eyes, 24), "7x1 8x1 9x17 8x1 7x1 0x3");

            eyes.Show(30, 30, "a rat");
            EyeSteps(eyes, 10);
            eyes.Show(30, 30, "a rat");
            Check.Str("eyes: the same condition while wide holds anew", EyeSteps(eyes, 22), "3x17 2x1 1x1 0x3");

            eyes.Show(30, 30, "a rat");
            EyeSteps(eyes, 10);
            eyes.Show(15, 30, "a rat");
            Check.Str("eyes: another condition while wide holds anew in its colour", EyeSteps(eyes, 22), "6x17 5x1 4x1 0x3");

            eyes.Show(30, 30, "a rat");
            EyeSteps(eyes, 1);
            eyes.Show(30, 30, "a rat");
            Check.Str("eyes: the same condition while opening goes to the widest", EyeSteps(eyes, 20), "3x17 2x1 1x1 0x1");

            eyes.Show(30, 30, "a rat");
            EyeSteps(eyes, 1);
            eyes.Show(15, 30, "a rat");
            Check.Str("eyes: another condition while opening goes on opening", EyeSteps(eyes, 21), "5x1 6x17 5x1 4x1 0x1");

            eyes.Show(30, 30, "a rat");
            EyeSteps(eyes, 20);
            Check.Int("eyes: closing", eyes.Picture, 2);
            eyes.Show(15, 30, "a rat");
            Check.Str("eyes: a hit while they close opens them wide again", EyeSteps(eyes, 20), "6x17 5x1 4x1 0x1");

            CheckEyesStrip();

            if (context.HasData)
                CheckEyesPictures(context.Data, "uw1", 0);

            if (context.Uw2DataPath != null)
                CheckEyesPictures(new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2), "uw2", 8);
            else
                Check.Pass("uw2", "no second game here: its eyes' pictures skipped");
        }

        /// <summary>The pictures of a number of steps, equal ones in a row counted.</summary>
        private static string EyeSteps(UWGargoyleEyes eyes, int steps)
        {
            StringBuilder text = new StringBuilder();
            int last = -1;
            int count = 0;

            for (int step = 0; step <= steps; step++)
            {
                if (step < steps)
                    eyes.Advance(UWGargoyleEyes.StepSeconds);

                if (step < steps && eyes.Picture == last)
                {
                    count++;
                    continue;
                }

                if (count > 0)
                    text.Append(text.Length > 0 ? " " : string.Empty).Append(last).Append('x').Append(count);

                last = eyes.Picture;
                count = 1;
            }

            return text.ToString();
        }

        /// <summary>The strip's light: in within its fade, four seconds, a further hit without a new fade, out.</summary>
        private static void CheckEyesStrip()
        {
            const float Frame = 1f / 64f;

            UWGargoyleEyes eyes = new UWGargoyleEyes();

            Check.Bool("strip: dark without a hit", eyes.IsStripLit, false);

            eyes.Show(30, 30, "a rat");
            Check.Bool("strip: lit by the hit", eyes.IsStripLit && eyes.Name == "a rat" && eyes.Group == 0, true);

            AdvanceEyes(eyes, 32, Frame);
            Check.Bool("strip: full after its fade", eyes.Alpha == 1f, true);

            eyes.Show(5, 30, "a bat");

            float least = 1f;

            for (int frame = 0; frame < 32; frame++)
            {
                eyes.Advance(Frame);
                least = System.Math.Min(least, eyes.Alpha);
            }

            Check.Bool("strip: a further hit leaves it lit", least == 1f, true);
            Check.Bool("strip: the last hit's name and condition", eyes.Name == "a bat" && eyes.Group == 2 && eyes.StripPicture == 9, true);

            AdvanceEyes(eyes, 3 * 64, Frame);
            Check.Bool("strip: still lit three and a half seconds after the last hit", eyes.Alpha == 1f, true);

            AdvanceEyes(eyes, 64, Frame);
            Check.Bool("strip: dark four seconds after it and the fade", eyes.IsStripLit, false);
        }

        private static void AdvanceEyes(UWGargoyleEyes eyes, int frames, float seconds)
        {
            for (int frame = 0; frame < frames; frame++)
                eyes.Advance(seconds);
        }

        /// <summary>Ten pictures of the place's size without a clear pixel; the rest picture against the frame under it: the
        /// first game's is the frame's own, the second game's differs in the eyes' slits.</summary>
        private static void CheckEyesPictures(DataImport data, string game, int differing)
        {
            UWTextures textures = data.GameData.Textures;
            UWRectInt place = UWClassicLayouts.LayoutOf(textures).Eyes;
            List<string> problems = new List<string>();

            for (int index = 0; index <= 3 * UWGargoyleEyes.PicturesPerCondition; index++)
            {
                UWTexture picture = textures.Find(UWTexture.TextureTypes.EYES, index);

                if (!UWTexture.IsUsable(picture) || picture.Width != place.Width || picture.Height != place.Height
                    || System.Array.IndexOf(picture.PaletteIndices, (byte)0) >= 0)
                    problems.Add(index.ToString());
            }

            Check.Str("eyes " + game + ": ten opaque pictures of the place's size", string.Join(", ", problems), string.Empty);

            UWTexture rest = textures.Find(UWTexture.TextureTypes.EYES, UWGargoyleEyes.RestPicture);
            UWTexture frame = textures.Find(UWTexture.TextureTypes.MAIN, 0);
            int found = 0;

            for (int y = 0; y < place.Height; y++)
            {
                for (int x = 0; x < place.Width; x++)
                {
                    if (frame.PaletteIndices[((place.Y + y) * frame.Width) + place.X + x] != rest.PaletteIndices[(y * place.Width) + x])
                        found++;
                }
            }

            Check.Int("eyes " + game + ": the rest picture's pixels unlike the frame's", found, differing);
        }
    }
}
