#nullable enable

using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// PIECES CUT OUT OF THE FRAME AS THEY ARE: the power gem's stand and the rune hollow (MAIN.BYT). The Build methods
    /// read MAIN.BYT, the Compose methods work on the frame picture given. UWHudArt forwards to this builder.
    /// </summary>
    public static class UWFrameCutBuilder
    {
        // ------------------------------------------------- The power gem's stand (MAIN.BYT)

        /// <summary>The gem with its hexagonal stone collar in MAIN.BYT (UWMainFrame.GemStand); the
        /// ledge below it is the stone shelf's (UWStoneShelfBuilder).</summary>
        public const int GemStandX = UWMainFrame.GemStandX;

        public const int GemStandY = UWMainFrame.GemStandY;

        /// <summary>
        /// THE POWER GEM'S OWN STAND (Classic+): the gem on its hexagonal
        /// stone collar alone - not on the ledge (the ledge is a deco panel of its own, UWStoneShelfBuilder). Freed by
        /// UWHudMasks.GemStand; the collar is hexagonal, so the mask is no ellipse. Kept pixels are all opaque (the original's black inside is index 0).
        /// The gem picture itself changes (inactive, charging, full) and is laid on top at
        /// gemX/gemY, keyed with GemMask.
        /// </summary>
        public static UWPicture BuildGemStand(UWTextures textures, out int gemX, out int gemY)
        {
            return ComposeGemStand(UWMainFrame.Picture(textures), out gemX, out gemY);
        }

        public static UWPicture ComposeGemStand(UWPicture main, out int gemX, out int gemY)
        {
            UWMaskText mask = UWHudMasks.GemStand;
            UWPicture stand = main.Crop(mask.Place);

            UWPixelOps.MakeOpaque(stand);
            UWPixelOps.Clear(stand, mask.Where('.'));

            gemX = UWClassicLayout.PowerGem.Left - mask.Place.X;
            gemY = UWClassicLayout.PowerGem.Top - mask.Place.Y;

            return stand;
        }

        // ------------------------------------------------- The rune hollow (MAIN.BYT)

        /// <summary>The hollow for the prepared runes in the frame's lower edge, with a pixel or two
        /// of its slate rim all round.</summary>
        public const int RuneHollowX = UWClassicLayout.RuneHollow.Left;

        public const int RuneHollowY = UWClassicLayout.RuneHollow.Top;

        /// <summary>The first game's hollow (UWClassicLayout.RuneHollow as the variant's).</summary>
        public static readonly UWRectInt RuneHollowUw1 = new UWRectInt(RuneHollowX, RuneHollowY,
            UWClassicLayout.RuneHollow.Width, UWClassicLayout.RuneHollow.Height);

        /// <summary>Where the first prepared rune lies in it (the frame draws them from 176/138,
        /// UWHudRunes), and the step to the next.</summary>
        public const int RuneHollowRuneX = UWClassicLayout.RuneHollow.RuneLeft - RuneHollowX;

        public const int RuneHollowRuneY = UWClassicLayout.RuneHollow.RuneTop - RuneHollowY;

        public const int RuneHollowPitch = UWClassicLayout.RuneHollow.RunePitch;

        /// <summary>
        /// THE RUNE HOLLOW AS AN ELEMENT (Classic+): the recess of the frame's lower edge, a rectangle, so cut out as it is
        /// with its slate rim - no mask; all opaque. outline: a black pixel all round (an option, as the compass disc's),
        /// the picture a pixel larger each way.
        /// </summary>
        public static UWPicture BuildRuneHollow(UWTextures textures, bool outline)
        {
            return ComposeRuneHollow(UWMainFrame.Picture(textures), outline, RuneHollowOf(textures));
        }

        public static UWPicture ComposeRuneHollow(UWPicture main, bool outline)
        {
            return ComposeRuneHollow(main, outline, RuneHollowUw1);
        }

        /// <summary>The hollow's rectangle on the data's game's frame: the second game's is the right recess of its
        /// marble ledge (UWClassicLayoutUw2.RuneHollow; UW2 plan stage U6 step 1), cut the same way.</summary>
        public static UWRectInt RuneHollowOf(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).RuneHollow;
        }

        /// <summary>
        /// THE ACTIVE SPELLS' HOLLOW (the second game's): the left hollow of its marble ledge
        /// (UWClassicLayoutUw2.SpellHollow), cut as the rune hollow - opaque, the optional outline. Without the ledge's rim
        /// above it: the spells reach a little above the hollow, as they reach into the rim on the frame.
        /// </summary>
        public static UWPicture BuildSpellHollow(UWTextures textures, bool outline)
        {
            return ComposeRuneHollow(UWMainFrame.Picture(textures), outline, UWClassicLayoutUw2.SpellHollow.Place);
        }

        /// <summary>Where an active spell's picture lies in the spells' hollow (the frame's spell_x at 0x37; the first spell
        /// at the right), its top-left corner - its top above the hollow's (negative), as on the frame.</summary>
        public static void SpellHollowIcon(int slot, out int x, out int y)
        {
            x = UWClassicLayoutUw2.Runes.SpellX[slot] - UWClassicLayoutUw2.SpellHollow.Left;
            y = (UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Runes.SpellY) - UWClassicLayoutUw2.SpellHollow.Top;
        }

        /// <summary>Where the first prepared rune lies in the data's game's hollow, and the step to the next.</summary>
        public static void RuneHollowRunes(UWTextures textures, out int x, out int y, out int pitch)
        {
            UWClassicLayouts.LayoutOf(textures).RuneHollowRunes(out x, out y, out pitch);
        }

        public static UWPicture ComposeRuneHollow(UWPicture main, bool outline, UWRectInt place)
        {
            UWPicture hollow = main.Crop(place);

            UWPixelOps.MakeOpaque(hollow);

            if (!outline)
                return hollow;

            UWPicture framed = new UWPicture(hollow.Width + 2, hollow.Height + 2);

            UWPixelOps.Fill(framed, UWPixelOps.Black);
            framed.Overlay(hollow, 1, 1);

            return framed;
        }
    }
}
