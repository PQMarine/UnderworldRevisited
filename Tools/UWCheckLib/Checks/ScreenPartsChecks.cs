using System;
using System.Collections.Generic;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SCREENS' SHARED PARTS (cleanup plan 2 phase B step 11, cluster 16 part 2, 2026-11-29): the save game's name
    /// line both games' classic options type into (UWSaveNameLine), the one picture lookup the second game's screens
    /// share (UWTextures.Find) and its classic screens' pixel rule (UWUploadPixels.FromTextureWhole). The slide the
    /// second game's classic screen now runs on is UWPanelTurn's, pinned with the Classic Wide frame (HudArtCompose).
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckScreenParts(CheckContext pOContext)
        {
            Check.Group("The screens' shared parts (save-name line, picture lookup, whole pixels)");

            fCheckSaveNameLine();

            if (pOContext.HasData)
                fCheckPictureFind(pOContext.Data, "uw1");

            if (pOContext.Uw2DataPath != null)
            {
                DataImport lOUw2 = new DataImport(pOContext.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                fCheckPictureFind(lOUw2, "uw2");
                fCheckWholePixels(lOUw2);
            }
            else
                Check.Pass("uw2", "no second game here: picture lookup and pixels skipped");
        }

        /// <summary>The two copies' rule: the slot's name cut to the limit, the first character replacing it whole,
        /// Backspace editing it, the limit, the second game's refused backslash.</summary>
        private static void fCheckSaveNameLine()
        {
            UWSaveNameLine lOFirst = new UWSaveNameLine(30, false);

            lOFirst.Begin("<not used yet>");
            Check.Str("save name: the slot's name stands first", lOFirst.Text + " " + lOFirst.IsFresh, "<not used yet> True");

            lOFirst.Type('A');
            Check.Str("save name: the first character replaces it whole", lOFirst.Text + " " + lOFirst.IsFresh, "A False");

            lOFirst.Begin("Henrietta");
            lOFirst.Backspace();
            lOFirst.Type('s');
            Check.Str("save name: Backspace edits it instead", lOFirst.Text, "Henrietts");

            lOFirst.Begin(new string('x', 40));
            Check.Int("save name: a longer name cut to the limit", lOFirst.Text.Length, 30);

            lOFirst.Backspace();
            Check.Bool("save name: the limit takes one more after a Backspace", lOFirst.Type('y') && !lOFirst.Type('z') && lOFirst.Text.Length == 30, true);

            lOFirst.Begin("a");
            Check.Bool("save name: the first game's line takes a backslash", lOFirst.Type('\\') && lOFirst.Text == "\\", true);

            UWSaveNameLine lOSecond = new UWSaveNameLine(UWClassicLayoutUw2.Options.DescriptionLength, true);

            lOSecond.Begin("Old");
            Check.Bool("save name: the second game's line refuses a backslash and keeps the old name whole",
                !lOSecond.Type('\\') && lOSecond.Text == "Old" && lOSecond.IsFresh, true);

            lOFirst.Begin(string.Empty);
            lOFirst.Backspace();
            Check.Str("save name: Backspace on nothing", lOFirst.Text + "|" + lOFirst.IsFresh, "|False");
            Check.Int("save name: both games' limit", UWClassicLayoutUw2.Options.DescriptionLength, 30);
        }

        /// <summary>Find hands out what GetTextureByType does, null where that throws for an index off the list or a kind
        /// the game lacks - over every kind and its indices one beyond each end.</summary>
        private static void fCheckPictureFind(DataImport pOData, string psGame)
        {
            int liLookups = 0;
            int liSame = 0;
            int liNone = 0;

            foreach (UWTexture.TextureTypes leType in Enum.GetValues(typeof(UWTexture.TextureTypes)))
            {
                int liCount = 0;

                try
                {
                    List<UWTexture> lOList = pOData.Textures.GetTexturesByType(leType);
                    liCount = lOList != null ? lOList.Count : 0;
                }
                catch (KeyNotFoundException)
                {
                }

                for (int liIndex = -1; liIndex <= liCount; liIndex++)
                {
                    liLookups++;

                    UWTexture lOExpected = null;
                    bool lbThrew = false;

                    try
                    {
                        lOExpected = pOData.Textures.GetTextureByType(leType, liIndex);
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        lbThrew = true;
                    }
                    catch (KeyNotFoundException)
                    {
                        lbThrew = true;
                    }

                    UWTexture lOFound = pOData.Textures.Find(leType, liIndex);

                    if (lbThrew ? lOFound == null : lOFound != null && lOExpected != null && lOFound.Width == lOExpected.Width
                        && lOFound.Height == lOExpected.Height && lOFound.IsEmptyEntry == lOExpected.IsEmptyEntry)
                        liSame++;

                    if (lbThrew)
                        liNone++;
                }
            }

            Check.Int(psGame + " picture lookup: Find as GetTextureByType, null where it throws (" + liLookups + " lookups, " + liNone + " none)",
                liSame, liLookups);
        }

        /// <summary>The whole pixels: opaque the conversation's rule (FromTexture, alpha 255 everywhere), clear the classic
        /// screen's (alpha 0 exactly where the index is 0, the colours FromTexture's).</summary>
        private static void fCheckWholePixels(DataImport pOData)
        {
            int liPictures = 0;
            int liGood = 0;

            foreach (UWTexture.TextureTypes leType in new[] { UWTexture.TextureTypes.PANELS, UWTexture.TextureTypes.CHARHEAD,
                UWTexture.TextureTypes.BUTTONS, UWTexture.TextureTypes.CHAINS })
            {
                List<UWTexture> lOList = pOData.Textures.GetTexturesByType(leType);

                for (int liIndex = 0; lOList != null && liIndex < lOList.Count; liIndex++)
                {
                    UWTexture lOPicture = pOData.Textures.Find(leType, liIndex);

                    if (lOPicture == null || lOPicture.PaletteIndices == null || lOPicture.Width <= 0 || lOPicture.Height <= 0)
                        continue;

                    liPictures++;

                    byte[] lyPlain = UWUploadPixels.FromTexture(lOPicture, null);
                    byte[] lyOpaque = UWUploadPixels.FromTextureWhole(lOPicture, null, false);
                    byte[] lyClear = UWUploadPixels.FromTextureWhole(lOPicture, null, true);
                    bool lbGood = lyPlain.Length == lyOpaque.Length && lyPlain.Length == lyClear.Length;

                    for (int liAt = 0; lbGood && liAt < lyPlain.Length; liAt++)
                    {
                        int liPixel = liAt / UWUploadPixels.BytesPerPixel;
                        int liRow = lOPicture.Height - 1 - (liPixel / lOPicture.Width);
                        int liIndexInPicture = (liRow * lOPicture.Width) + (liPixel % lOPicture.Width);
                        bool lbZero = liIndexInPicture < lOPicture.PaletteIndices.Length && lOPicture.PaletteIndices[liIndexInPicture] == 0;

                        if (liAt % UWUploadPixels.BytesPerPixel == 3)
                            lbGood = lyOpaque[liAt] == 255 && lyClear[liAt] == (lbZero ? 0 : 255);
                        else
                            lbGood = lyOpaque[liAt] == lyPlain[liAt] && lyClear[liAt] == lyPlain[liAt];
                    }

                    if (lbGood)
                        liGood++;
                }
            }

            Check.Bool("uw2 whole pixels: pictures checked", liPictures > 0, true);
            Check.Int("uw2 whole pixels: opaque all, clear exactly at index 0, the colours FromTexture's", liGood, liPictures);
        }
    }
}
