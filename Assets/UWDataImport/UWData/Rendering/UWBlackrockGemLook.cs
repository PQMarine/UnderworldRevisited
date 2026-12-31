#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE LARGE BLACKROCK GEM'S COLOURS (do_rect for model 0x1E, uw2 3d/DRAWOBJ.C:381): in the original
    /// the gem changes its colour and the unlocked facets glow. The model's eight facets take colour registers 0, 1, 2
    /// and 0xC to 0x10 (facet n in that order), its body register 3. A facet whose gem is used (QB_GEMS_USED bit n) glows
    /// 0x4D, the facet the gem shows (vars[6] &amp; 7) is 0x4F, the others are dark 0x52; the body pulses 0x53 to 0x56 and
    /// back, a step every 64 ticks of the 1/256 s game clock. Once every gem is used (0xFF) the facets blink between
    /// 0x4C and 0x4F every 128 ticks, alternating, and the body is 0x50.
    /// </summary>
    public static class UWBlackrockGemLook
    {
        /// <summary>The large blackrock gem's model.</summary>
        public const int Model = 0x1E;

        public const int BodyRegister = 3;

        public const int FacetCount = 8;

        public const int UsedFacet = 0x4D;

        public const int ShownFacet = 0x4F;

        public const int DarkFacet = 0x52;

        public const int FirstBodyColour = 0x53;

        public const int AllUsedBody = 0x50;

        public const int AllUsedFacet = 0x4C;

        public const int AllUsed = 0xFF;

        /// <summary>The facet a colour register paints, -1 for none: 0, 1, 2, then 0xC to 0x10 for facets 3 to 7.</summary>
        public static int FacetOf(int register)
        {
            if (register >= 0 && register <= 2)
                return register;

            if (register >= 0xC && register <= 0x10)
                return register - 0xC + 3;

            return -1;
        }

        /// <summary>The palette colour of a register, or -1 when the gem does not set it (the model's own record then).
        /// gemsUsed the quest byte, shownFacet vars[6], gameTime the 1/256 s clock.</summary>
        public static int Colour(int register, int gemsUsed, int shownFacet, long gameTime)
        {
            bool allUsed = (gemsUsed & 0xFF) == AllUsed;

            if (register == BodyRegister)
            {
                if (allUsed)
                    return AllUsedBody;

                // The clock step of every colour animated by the clock (do_rect's flag 0x80, UWMoongateLook).
                return FirstBodyColour + UWMoongateLook.ClockStep(gameTime);
            }

            int facet = FacetOf(register);

            if (facet < 0)
                return -1;

            if (allUsed)
                return (((facet + (int)((gameTime >> 7) & 1)) & 1) * 3) + AllUsedFacet;

            if (((1 << facet) & gemsUsed) != 0)
                return UsedFacet;

            return (shownFacet & 7) == facet ? ShownFacet : DarkFacet;
        }
    }
}
