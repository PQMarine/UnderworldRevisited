#nullable enable

using System.Collections.Generic;
using UWDataImport.UWData;

namespace UWDataImport.Presentation
{
    /// <summary>
    /// THE SLOT CIRCLE and the freed slot ring (MAIN.BYT). UWHudArt forwards to this builder.
    /// Build reads MAIN.BYT, Compose works on the frame picture given.
    ///
    /// THE SECOND GAME'S CIRCLE: a ring engraved in
    /// marble, dark at the top left and light at the bottom right, 16 pixels across. It is cut from the
    /// inventory page itself (PANELS.GR 0, the left shoulder's circle, which stands alone - the pack's eight
    /// are joined by ornaments), in a box of the first game's 17 so the windows' measures hold.
    /// </summary>
    public static class UWSlotBuilder
    {
        /// <summary>The left shoulder's circle on the second game's inventory page: the ring at x 8 to 23 and
        /// y 5 to 20, a pixel of marble left of it and above it.</summary>
        [UWClassicLayout.Measured("UW2 PANELS.GR 0")]
        public static readonly UWRectInt Uw2Circle = new UWRectInt(7, 4, 17, 17);

        private const int Uw2PagePicture = 0;

        /// <summary>The second game's inventory page as a picture.</summary>
        internal static UWPicture Uw2Page(UWTextures textures)
        {
            return UWPicture.From(textures.GetTextureByType(UWTexture.TextureTypes.PANELS, Uw2PagePicture));
        }

        // ------------------------------------------------- The slot circle (MAIN.BYT)

        /// <summary>The slot circle's size (UWMainFrame.SlotCircle).</summary>
        public const int SlotSize = 17;

        /// <summary>One slot circle, 17 x 17, the corners outside the circle transparent so the
        /// leather shows there.</summary>
        public static UWPicture BuildCircle(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildSlotCircle(textures);
        }

        public static UWPicture ComposeCircle(UWPicture main)
        {
            return ComposeCircle(main, UWMainFrame.SlotCircle);
        }

        /// <summary>The circle at place of the picture given.</summary>
        public static UWPicture ComposeCircle(UWPicture main, UWRectInt place)
        {
            UWPicture circle = main.Crop(place);
            float centre = (SlotSize - 1) * 0.5f;

            for (int y = 0; y < circle.Height; y++)
            {
                for (int x = 0; x < circle.Width; x++)
                {
                    float offsetX = x - centre;
                    float offsetY = y - centre;

                    if ((offsetX * offsetX) + (offsetY * offsetY) > UWHudTuning.Slot.CircleRadius * UWHudTuning.Slot.CircleRadius)
                        circle.Set(x, y, UWPixelOps.Transparent);
                }
            }

            return circle;
        }

        /// <summary>
        /// THE SLOT CIRCLE WITHOUT ITS LEATHER (on a part with a back of its own
        /// the circles would show squares of leather):
        /// only the carved ring - its dark line and the light edges beside it, the pixels between
        /// radius 5.5 and the rim that are darker or lighter than the leather -, transparent inside
        /// and outside, so the back shows through. With carve (a back's shade ramp, darkest first)
        /// the ring is CARVED INTO THE BACK as into the leather: its dark pixels in the darkest shade,
        /// its light ones in the lightest. Inside the ring a light shadow (black, a fifth opaque) keeps
        /// the slot a hollow on any pattern.
        /// </summary>
        public static UWPicture BuildRing(UWTextures textures, List<UWColor32>? carve = null)
        {
            return UWClassicLayouts.LayoutOf(textures).BuildSlotRing(textures, carve);
        }

        /// <summary>The second game's ring (BuildRing, through UWClassicLayoutUw2): its page's left shoulder circle.</summary>
        public static UWPicture BuildRingUw2(UWTextures textures, List<UWColor32>? carve)
        {
            return ComposeRing(Uw2Page(textures), Uw2Circle, UWHudTuning.Slot.RingDarkLumaUw2, UWHudTuning.Slot.RingLightLumaUw2, carve);
        }

        public static UWPicture ComposeRing(UWPicture main, List<UWColor32>? carve = null)
        {
            return ComposeRing(main, UWMainFrame.SlotCircle, UWHudTuning.Slot.RingDarkLuma, UWHudTuning.Slot.RingLightLuma, carve);
        }

        /// <summary>The ring of the circle at place: its pixels are those at or under darkLuma and at or over
        /// lightLuma.</summary>
        public static UWPicture ComposeRing(UWPicture main, UWRectInt place, float darkLuma, float lightLuma, List<UWColor32>? carve = null)
        {
            UWPicture circle = ComposeCircle(main, place);
            float centre = (SlotSize - 1) * 0.5f;

            for (int y = 0; y < circle.Height; y++)
            {
                for (int x = 0; x < circle.Width; x++)
                {
                    float offsetX = x - centre;
                    float offsetY = y - centre;
                    UWColor32 pixel = circle.Get(x, y);
                    float luma = UWPixelRules.Luma(pixel);
                    float square = (offsetX * offsetX) + (offsetY * offsetY);
                    bool inner = square < UWHudTuning.Slot.RingInnerRadius * UWHudTuning.Slot.RingInnerRadius;
                    bool ring = pixel.A > 0 && !inner && (luma <= darkLuma || luma >= lightLuma);

                    if (!ring)
                        circle.Set(x, y, inner ? UWHudTuning.Slot.Hollow : UWPixelOps.Transparent);
                    else if (carve != null && carve.Count > 0)
                        circle.Set(x, y, luma <= darkLuma ? carve[0] : carve[carve.Count - 1]);
                }
            }

            return circle;
        }
    }
}
