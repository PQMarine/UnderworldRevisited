using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SCREENS' SHARED PARTS: the save game's name
    /// line both games' classic options type into (UWSaveNameLine), the one picture lookup the second game's screens
    /// share (UWTextures.Find) and its classic screens' pixel rule (UWUploadPixels.FromTextureWhole). The slide the
    /// second game's classic screen runs on is UWPanelTurn's, pinned with the Classic Wide frame (HudArtCompose).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckScreenParts(CheckContext context)
        {
            Check.Group("The screens' shared parts (save-name line, picture lookup, whole pixels)");

            CheckSaveNameLine();

            if (context.HasData)
                CheckPictureFind(context.Data, "uw1");

            if (context.Uw2DataPath != null)
            {
                DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                CheckPictureFind(uw2, "uw2");
                CheckWholePixels(uw2);
            }
            else
                Check.Pass("uw2", "no second game here: picture lookup and pixels skipped");
        }

        /// <summary>The two copies' rule: the slot's name cut to the limit, the first character replacing it whole,
        /// Backspace editing it, the limit, the refused backslash.</summary>
        private static void CheckSaveNameLine()
        {
            UWSaveNameLine first = new UWSaveNameLine(UWSaveFacts.DescriptionLength);

            first.Begin("<not used yet>");
            Check.Str("save name: the slot's name stands first", first.Text + " " + first.IsFresh, "<not used yet> True");

            first.Type('A');
            Check.Str("save name: the first character replaces it whole", first.Text + " " + first.IsFresh, "A False");

            first.Begin("Henrietta");
            first.Backspace();
            first.Type('s');
            Check.Str("save name: Backspace edits it instead", first.Text, "Henrietts");

            first.Begin(new string('x', 40));
            Check.Int("save name: a longer name cut to the limit", first.Text.Length, 30);

            first.Backspace();
            Check.Bool("save name: the limit takes one more after a Backspace", first.Type('y') && !first.Type('z') && first.Text.Length == 30, true);

            first.Begin("Old");
            Check.Bool("save name: a backslash is refused and the old name stays whole",
                !first.Type('\\') && first.Text == "Old" && first.IsFresh, true);

            first.Begin(string.Empty);
            first.Backspace();
            Check.Str("save name: Backspace on nothing", first.Text + "|" + first.IsFresh, "|False");
            Check.Int("save name: both games' limit", UWSaveFacts.DescriptionLength, 30);
        }

        /// <summary>Find hands out what GetTextureByType does, null where that throws for an index off the list or a kind
        /// the game lacks - over every kind and its indices one beyond each end.</summary>
        private static void CheckPictureFind(DataImport data, string game)
        {
            int lookups = 0;
            int same = 0;
            int none = 0;

            foreach (UWTexture.TextureTypes type in Enum.GetValues(typeof(UWTexture.TextureTypes)))
            {
                int count = 0;

                try
                {
                    List<UWTexture> list = data.GameData.Textures.GetTexturesByType(type);
                    count = list != null ? list.Count : 0;
                }
                catch (KeyNotFoundException)
                {
                }

                for (int index = -1; index <= count; index++)
                {
                    lookups++;

                    UWTexture expected = null;
                    bool threw = false;

                    try
                    {
                        expected = data.GameData.Textures.GetTextureByType(type, index);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        threw = true;
                    }
                    catch (KeyNotFoundException)
                    {
                        threw = true;
                    }

                    UWTexture found = data.GameData.Textures.Find(type, index);

                    if (threw ? found == null : found != null && expected != null && found.Width == expected.Width
                        && found.Height == expected.Height && found.IsEmptyEntry == expected.IsEmptyEntry)
                        same++;

                    if (threw)
                        none++;
                }
            }

            Check.Int(game + " picture lookup: Find as GetTextureByType, null where it throws (" + lookups + " lookups, " + none + " none)",
                same, lookups);
        }

        /// <summary>The whole pixels: opaque the conversation's rule (FromTexture, alpha 255 everywhere), clear the classic
        /// screen's (alpha 0 exactly where the index is 0, the colours FromTexture's).</summary>
        private static void CheckWholePixels(DataImport data)
        {
            int pictures = 0;
            int goodCount = 0;

            foreach (UWTexture.TextureTypes type in new[] { UWTexture.TextureTypes.PANELS, UWTexture.TextureTypes.CHARHEAD,
                UWTexture.TextureTypes.BUTTONS, UWTexture.TextureTypes.CHAINS })
            {
                List<UWTexture> list = data.GameData.Textures.GetTexturesByType(type);

                for (int index = 0; list != null && index < list.Count; index++)
                {
                    UWTexture picture = data.GameData.Textures.Find(type, index);

                    if (picture == null || !picture.HasPixels || picture.Width <= 0 || picture.Height <= 0)
                        continue;

                    pictures++;

                    byte[] plain = UWUploadPixels.FromTexture(picture, null);
                    byte[] opaque = UWUploadPixels.FromTextureWhole(picture, null, false);
                    byte[] clear = UWUploadPixels.FromTextureWhole(picture, null, true);
                    bool good = plain.Length == opaque.Length && plain.Length == clear.Length;

                    for (int at = 0; good && at < plain.Length; at++)
                    {
                        int pixel = at / UWUploadPixels.BytesPerPixel;
                        int row = picture.Height - 1 - (pixel / picture.Width);
                        int indexInPicture = (row * picture.Width) + (pixel % picture.Width);
                        bool zero = indexInPicture < picture.PaletteIndices.Length && picture.PaletteIndices[indexInPicture] == 0;

                        if (at % UWUploadPixels.BytesPerPixel == 3)
                            good = opaque[at] == 255 && clear[at] == (zero ? 0 : 255);
                        else
                            good = opaque[at] == plain[at] && clear[at] == plain[at];
                    }

                    if (good)
                        goodCount++;
                }
            }

            Check.Bool("uw2 whole pixels: pictures checked", pictures > 0, true);
            Check.Int("uw2 whole pixels: opaque all, clear exactly at index 0, the colours FromTexture's", goodCount, pictures);
        }
    }
}
