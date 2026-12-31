#nullable enable

using UWDataImport.Presentation;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PAPERDOLL PAGE'S MEASURES PER GAME: where the page lies on the game's 320 x 200 screen, where the body and the
    /// armour are drawn on it, the six places that show a worn thing's own picture, and which place a point of
    /// the page belongs to. The modern character panel reads all of it from here, so the same window shows the
    /// first game's leather page and the second game's marble page.
    ///
    /// THE FIRST GAME's numbers are those of UWPaperdollLayout, UWPaperdollBuilder's
    /// page with its widening and UWClickRules.InventorySpotAt. THE SECOND GAME's come from InvDisplay
    /// (UWClassicLayoutUw2.Inventory: the pictures' places and the hit rectangles, y counted up from the screen's
    /// bottom) and the panel's place (UWClassicLayoutUw2.Panel).
    ///
    /// Coordinates are the game's screen pixels, rows from the top, the top-left corner of a piece.
    ///
    /// THE WHOLE PAGE: the backpack's eight places, the weight left, the open
    /// bag's back, its icon and the two arrows, and which spot of the page a point is (SpotAt, the spots of the first
    /// game's table for both) - for the modern scheme's original character page (UWModernInventoryPage). The first
    /// game's numbers are UWClickRules' table and the places that page has as constants; the second game's are
    /// InvDisplay's displays 12 to 22, OpenTheBag's back and the weight's string_to_screen.
    /// </summary>
    public sealed class UWPaperdollGeometry
    {
        /// <summary>The armour pieces in the order the panel hands them over.</summary>
        public const int Helmet = 0;

        public const int Gloves = 1;

        public const int Legs = 2;

        public const int Chest = 3;

        public const int Boots = 4;

        public const int ArmourPieces = 5;

        /// <summary>The page's places, hits and arrows come from the second game's InvDisplay table
        /// (UWClassicLayoutUw2.Inventory); the first game's from its click table and frame measures.</summary>
        public bool UsesDisplayTable { get; private set; }

        /// <summary>The page and the bag's back are drawn opaque and the arrows clear in their colour 0 (the second game's
        /// pictures, UW2 plan stage U5 step 2); the first game's as pictures.</summary>
        public bool PicturesOpaque { get; private set; }

        /// <summary>The page above the backpack on the game's screen.</summary>
        public UWRectInt Page { get; private set; }

        /// <summary>The page's width as the panel shows it (the first game's is widened to the backpack window's).</summary>
        public int PageWidth { get; private set; }

        /// <summary>How far the widening moves what lies on the page.</summary>
        public int Shift { get; private set; }

        public int BodyX { get; private set; }

        public int BodyY { get; private set; }

        /// <summary>The armour's places, by Helmet to Boots.</summary>
        public int[] ArmourX { get; private set; } = System.Array.Empty<int>();

        public int[] ArmourY { get; private set; } = System.Array.Empty<int>();

        /// <summary>The order the pieces are drawn in, first to last.</summary>
        public int[] ArmourOrder { get; private set; } = System.Array.Empty<int>();

        /// <summary>The figure's middle, round which the panel narrows it to the original's proportion.</summary>
        public float FigureAxisX { get; private set; }

        /// <summary>The rings, hands and shoulders, in UWPaperdollLayout.IconSlots' order of places.</summary>
        public UWPaperdollLayout.IconSlot[] IconSlots { get; private set; } = System.Array.Empty<UWPaperdollLayout.IconSlot>();

        /// <summary>The small step up a ring's picture takes (the first game's 4 x 4 ring places).</summary>
        public float RingIconYOffset { get; private set; }

        /// <summary>The page row the panel's Sleep and Track buttons begin at.</summary>
        public int FootButtonTop { get; private set; }

        // ------------------------------------------------- The whole page (stage U5 step 2)

        /// <summary>Where the whole page (PANELS.GR 0, the backpack included) lies on the screen.</summary>
        public int PanelLeft { get; private set; }

        public int PanelTop { get; private set; }

        /// <summary>The backpack's places, 0 to 7 in rows from the top left: the box a click takes (rows from the top,
        /// both ends in) and the middle a thing's picture is centred on.</summary>
        public UWRectInt[] BackpackBoxes { get; private set; } = System.Array.Empty<UWRectInt>();

        public float[] BackpackCentreX { get; private set; } = System.Array.Empty<float>();

        public float[] BackpackCentreRow { get; private set; } = System.Array.Empty<float>();

        /// <summary>The weight left: the middle of its number, and its colour (a colour of palette 0 by its index, or
        /// the fixed colour below 0).</summary>
        public float WeightCentreX { get; private set; }

        public float WeightCentreRow { get; private set; }

        public int WeightColourIndex { get; private set; }

        public UWColor32 FixedWeightColour { get; private set; }

        /// <summary>The open container's back (INV.GR), its top-left corner.</summary>
        public int BagBackPicture { get; private set; }

        public int BagBackLeft { get; private set; }

        public int BagBackTop { get; private set; }

        /// <summary>The open container's own picture: its left and the row below its bottom.</summary>
        public int BagIconLeft { get; private set; }

        public int BagIconBottom { get; private set; }

        /// <summary>The arrows (BUTTONS.GR): the up one raises the offset; the row below their bottom.</summary>
        public int UpArrowPicture { get; private set; }

        public int DownArrowPicture { get; private set; }

        public int ArrowBottom { get; private set; }

        /// <summary>An arrow's left edge, from the two pictures' widths: the first game's lie by their right edges at
        /// 314, the up one 3 left of the down one; the second game's at InvDisplay 21 and 22.</summary>
        public int ArrowLeft(bool up, int upWidth, int downWidth)
        {
            if (UsesDisplayTable)
                return UWClassicLayoutUw2.Inventory.PictureX[up ? UWClassicLayoutUw2.Inventory.UpArrowDisplay : UWClassicLayoutUw2.Inventory.DownArrowDisplay];

            return up ? Uw1ArrowsRight - downWidth - Uw1ArrowGap - upWidth : Uw1ArrowsRight - downWidth;
        }

        /// <summary>The weight's colour from the game's palettes.</summary>
        public UWColor32 WeightColour(UWPalettes palettes)
        {
            if (WeightColourIndex < 0)
                return FixedWeightColour;

            UWPalette? palette = palettes.GetPalette(0);

            if (palette == null)
                return FixedWeightColour;

            UWColor32 colour = palette.GetUWColor(WeightColourIndex);

            colour.A = 255;

            return colour;
        }

        /// <summary>
        /// THE SPOT OF THE PAGE AT A POINT of the screen (rows from the top), None for none: the first game's table
        /// (UWClickRules.InventorySpotAt), the second game's FindInventoryHit over displays 1 to 22 - the first whose
        /// rectangle holds it - each display named by the first game's spot: the paperdoll's by their slot, 12 to 19
        /// the backpack, 20 the open bag, 21 the up arrow (the left one), 22 the down arrow.
        /// </summary>
        public UWClickRules.InventorySpot SpotAt(int x, int row)
        {
            int y = UWClassicLayout.Screen.Height - 1 - row;

            if (!UsesDisplayTable)
                return UWClickRules.InventorySpotAt(x, y);

            int display = UWClassicLayoutUw2.Inventory.FindHit(x, y, 1, UWClassicLayoutUw2.Inventory.DownArrowDisplay);

            return display < 0 ? UWClickRules.InventorySpot.None : Uw2Spot(display);
        }

        /// <summary>A second-game display as the first game's spot.</summary>
        private static UWClickRules.InventorySpot Uw2Spot(int display)
        {
            if (display >= Uw2FirstBackpackDisplay && display < Uw2FirstBackpackDisplay + UWInventoryModel.BackpackSize)
                return UWClickRules.InventorySpot.Backpack0 + (display - Uw2FirstBackpackDisplay);

            if (display == UWClassicLayoutUw2.Inventory.OpenBagDisplay)
                return UWClickRules.InventorySpot.ContainerIcon;

            if (display == UWClassicLayoutUw2.Inventory.UpArrowDisplay)
                return UWClickRules.InventorySpot.ScrollLeft;

            if (display == UWClassicLayoutUw2.Inventory.DownArrowDisplay)
                return UWClickRules.InventorySpot.ScrollRight;

            UWArmorItemMap.BodySlot? place = UWInventoryModel.FromSavegameSlot(UWClassicLayoutUw2.Inventory.DisplayToSlot[display]);

            for (UWClickRules.InventorySpot spot = UWClickRules.InventorySpot.Helmet; spot <= UWClickRules.InventorySpot.RingRight; spot++)
            {
                if (place.HasValue && UWClickRules.BodySlotOf(spot) == place)
                    return spot;
            }

            return UWClickRules.InventorySpot.None;
        }

        /// <summary>The screen column a column of the shown page stands for.</summary>
        public int ColumnToScreen(int column)
        {
            if (!UsesDisplayTable)
                return UWPaperdollBuilder.PageColumnToMain(column);

            return Page.X + System.Math.Min(System.Math.Max(column, 0), Page.Width - 1);
        }

        /// <summary>The paperdoll place at a point of the screen (rows from the top), null for none.</summary>
        public UWArmorItemMap.BodySlot? SlotAt(int x, int row)
        {
            // Both tables count y up from the bottom of the 320 x 200 screen.
            int y = UWClassicLayout.Screen.Height - 1 - row;

            if (!UsesDisplayTable)
                return UWClickRules.BodySlotOf(UWClickRules.InventorySpotAt(x, y));

            // FindInventoryHit: the first display whose rectangle holds the point; 1 to 11 are the paperdoll's.
            int display = UWClassicLayoutUw2.Inventory.FindHit(x, y, 1, UWClassicLayoutUw2.Inventory.FirstItemDisplay + IconSlotCount - 1);

            return display < 0 ? null : UWInventoryModel.FromSavegameSlot(UWClassicLayoutUw2.Inventory.DisplayToSlot[display]);
        }

        private const int IconSlotCount = 6;

        /// <summary>The measures for the data's game.</summary>
        public static UWPaperdollGeometry Of(UWTextures textures)
        {
            return UWClassicLayouts.LayoutOf(textures).Paperdoll;
        }

        public static readonly UWPaperdollGeometry Uw1 = new UWPaperdollGeometry
        {
            Page = UWClassicLayout.Paperdoll.Page,
            PageWidth = UWPaperdollBuilder.PaperdollPageWidth,
            Shift = UWPaperdollBuilder.PaperdollShift,
            BodyX = UWPaperdollLayout.BodyX,
            BodyY = UWPaperdollLayout.BodyY,
            ArmourX = new[] { UWPaperdollLayout.HelmetX, UWPaperdollLayout.GlovesX, UWPaperdollLayout.LegsX, UWPaperdollLayout.ChestX, UWPaperdollLayout.BootsX },
            ArmourY = new[] { UWPaperdollLayout.HelmetY, UWPaperdollLayout.GlovesY, UWPaperdollLayout.LegsY, UWPaperdollLayout.ChestY, UWPaperdollLayout.BootsY },
            ArmourOrder = new[] { Helmet, Gloves, Legs, Chest, Boots },
            FigureAxisX = Uw1FigureAxisX,
            IconSlots = UWPaperdollLayout.IconSlots,
            RingIconYOffset = UWPaperdollLayout.RingIconYOffset,
            FootButtonTop = Uw1FootButtonTop,
            PanelLeft = UWClassicLayout.Panel.Left,
            PanelTop = UWClassicLayout.Panel.Top,
            BackpackBoxes = Uw1BackpackBoxes(),
            BackpackCentreX = Uw1BackpackCentres(true),
            BackpackCentreRow = Uw1BackpackCentres(false),
            WeightCentreX = UWClassicLayout.Backpack.WeightCentreX,
            WeightCentreRow = UWClassicLayout.Backpack.WeightCentreY,
            WeightColourIndex = -1,
            FixedWeightColour = UWClassicLayout.Backpack.WeightColour,
            BagBackPicture = Uw1BagBackPicture,
            BagBackLeft = Uw1BagBackLeft,
            BagBackTop = Uw1BagBackTop,
            BagIconLeft = Uw1BagIconLeft,
            BagIconBottom = Uw1BagBottom,
            UpArrowPicture = Uw1UpArrowPicture,
            DownArrowPicture = Uw1UpArrowPicture + 1,
            ArrowBottom = Uw1BagBottom
        };

        /// <summary>The first game's container view as the classic frame draws it (UWHudInventory), the places the
        /// modern original page had as constants: the back INV.GR 6 at 236/80, the icon from x 241 ending above row
        /// 80, the arrows BUTTONS.GR 27 and 28 ending at x 314 and above row 80, 3 apart.</summary>
        private const int Uw1BagBackPicture = 6;

        private const int Uw1BagBackLeft = 236;

        private const int Uw1BagBackTop = 80;

        private const int Uw1BagIconLeft = 241;

        private const int Uw1BagBottom = 80;

        private const int Uw1UpArrowPicture = 27;

        private const int Uw1ArrowsRight = 314;

        private const int Uw1ArrowGap = 3;

        /// <summary>The first game's backpack boxes: UWClickRules' table areas, y turned into rows.</summary>
        private static UWRectInt[] Uw1BackpackBoxes()
        {
            UWRectInt[] boxes = new UWRectInt[UWInventoryModel.BackpackSize];

            for (int slot = 0; slot < boxes.Length; slot++)
            {
                UWClickRules.Area area = UWClickRules.BackpackArea(slot);

                boxes[slot] = new UWRectInt(area.X0, UWClassicLayout.Screen.Height - 1 - area.Y1, area.X1 + 1 - area.X0, area.Y1 + 1 - area.Y0);
            }

            return boxes;
        }

        /// <summary>The first game's pictures' middles: the areas' middles, the odd one a pixel left
        /// (UWClassicLayout.Backpack.OddSlot) - as the modern original page centred them.</summary>
        private static float[] Uw1BackpackCentres(bool x)
        {
            float[] centres = new float[UWInventoryModel.BackpackSize];

            for (int slot = 0; slot < centres.Length; slot++)
            {
                UWClickRules.Area area = UWClickRules.BackpackArea(slot);
                float odd = slot == UWClassicLayout.Backpack.OddSlot ? 1f : 0f;

                centres[slot] = x ? ((area.X0 + area.X1 + 1) * 0.5f) - odd : (UWClassicLayout.Screen.Height - 0.5f) - ((area.Y0 + area.Y1) * 0.5f);
            }

            return centres;
        }

        /// <summary>The figure's middle on MAIN.BYT (the body picture's, 260 + 36 / 2).</summary>
        private const float Uw1FigureAxisX = 278f;

        private const int Uw1FootButtonTop = 60;

        // ------------------------------------------------- The second game

        /// <summary>The rows of the inventory page (PANELS.GR 0) above the backpack: down to the light line over
        /// the pack's circles, which closes the page as its bottom edge.</summary>
        [UWClassicLayout.Measured("UW2 PANELS.GR 0")]
        public const int Uw2PageRows = 71;

        /// <summary>The buttons' top row on the second game's shorter page.</summary>
        [UWClassicLayout.UserTuned("2026-11-23, set by eye on a rendering")]
        public const int Uw2FootButtonTop = 53;

        /// <summary>InvDisplay's displays of the armour, by Helmet to Boots (DISPLAY_TO_SLOT: display 2 the helmet,
        /// 4 the gloves, 1 the leggings, 3 the chest, 5 the boots).</summary>
        private static readonly int[] s_uw2ArmourDisplays = { 2, 4, 1, 3, 5 };

        public static readonly UWPaperdollGeometry Uw2 = BuildUw2();

        private static int Uw2X(int display)
        {
            return UWClassicLayoutUw2.Inventory.PictureX[display];
        }

        private static int Uw2Y(int display)
        {
            return UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Inventory.PictureY[display];
        }

        private static UWPaperdollGeometry BuildUw2()
        {
            int[] x = new int[ArmourPieces];
            int[] y = new int[ArmourPieces];

            for (int piece = 0; piece < ArmourPieces; piece++)
            {
                x[piece] = Uw2X(s_uw2ArmourDisplays[piece]);
                y[piece] = Uw2Y(s_uw2ArmourDisplays[piece]);
            }

            // ArmorSlots' drawing order (leggings, chest, boots, gloves, helmet) as pieces.
            int[] order = new int[ArmourPieces];

            for (int at = 0; at < ArmourPieces; at++)
                order[at] = System.Array.IndexOf(s_uw2ArmourDisplays, UWClassicLayoutUw2.Inventory.ArmourDisplays[at]);

            // The six places with a thing's own picture, in the first game's order of places, each found by its
            // display's slot. All are 16 x 16 here, the rings too.
            UWPaperdollLayout.IconSlot[] slots = new UWPaperdollLayout.IconSlot[UWPaperdollLayout.IconSlots.Length];

            for (int slot = 0; slot < slots.Length; slot++)
            {
                UWArmorItemMap.BodySlot place = UWPaperdollLayout.IconSlots[slot].Slot;

                for (int display = UWClassicLayoutUw2.Inventory.FirstItemDisplay; display < UWClassicLayoutUw2.Inventory.FirstItemDisplay + IconSlotCount; display++)
                {
                    if (UWInventoryModel.FromSavegameSlot(UWClassicLayoutUw2.Inventory.DisplayToSlot[display]) == place)
                        slots[slot] = new UWPaperdollLayout.IconSlot(place, Uw2X(display), Uw2Y(display), UWClassicLayoutUw2.Inventory.PictureWidth[display]);
                }
            }

            // The backpack: the hit rectangles as boxes (rows from the top), the pictures' middles from their places.
            UWRectInt[] boxes = new UWRectInt[UWInventoryModel.BackpackSize];
            float[] centreX = new float[UWInventoryModel.BackpackSize];
            float[] centreRow = new float[UWInventoryModel.BackpackSize];

            for (int slot = 0; slot < boxes.Length; slot++)
            {
                int display = Uw2FirstBackpackDisplay + slot;

                boxes[slot] = new UWRectInt(UWClassicLayoutUw2.Inventory.HitLeft[display],
                    UWClassicLayout.Screen.Height - 1 - UWClassicLayoutUw2.Inventory.HitTop[display],
                    UWClassicLayoutUw2.Inventory.HitRight[display] + 1 - UWClassicLayoutUw2.Inventory.HitLeft[display],
                    UWClassicLayoutUw2.Inventory.HitTop[display] + 1 - UWClassicLayoutUw2.Inventory.HitBottom[display]);
                centreX[slot] = Uw2X(display) + (UWClassicLayoutUw2.Inventory.PictureWidth[display] * 0.5f);
                centreRow[slot] = Uw2Y(display) + (UWClassicLayoutUw2.Inventory.PictureHeight[display] * 0.5f);
            }

            return new UWPaperdollGeometry
            {
                UsesDisplayTable = true,
                PicturesOpaque = true,
                Page = new UWRectInt(UWClassicLayoutUw2.Panel.Left, UWClassicLayoutUw2.Panel.Top, Uw2PageWidth, Uw2PageRows),
                PageWidth = Uw2PageWidth,
                Shift = 0,
                BodyX = Uw2X(0),
                BodyY = Uw2Y(0),
                ArmourX = x,
                ArmourY = y,
                ArmourOrder = order,
                FigureAxisX = Uw2X(0) + (UWClassicLayoutUw2.Inventory.PictureWidth[0] * 0.5f),
                IconSlots = slots,
                RingIconYOffset = 0f,
                FootButtonTop = Uw2FootButtonTop,
                PanelLeft = UWClassicLayoutUw2.Panel.Left,
                PanelTop = UWClassicLayoutUw2.Panel.Top,
                BackpackBoxes = boxes,
                BackpackCentreX = centreX,
                BackpackCentreRow = centreRow,
                WeightCentreX = UWClassicLayoutUw2.Inventory.WeightCentreX,
                WeightCentreRow = UWClassicLayoutUw2.Inventory.WeightTop + (Uw2WeightFontRows * 0.5f),
                WeightColourIndex = UWClassicLayoutUw2.Inventory.WeightColour,
                FixedWeightColour = UWClassicLayout.Backpack.WeightColour,
                BagBackPicture = UWClassicLayoutUw2.Inventory.OpenBagBackPicture,
                BagBackLeft = UWClassicLayoutUw2.Inventory.OpenBagBackLeft,
                BagBackTop = UWClassicLayoutUw2.Inventory.OpenBagBackTop,
                BagIconLeft = Uw2X(UWClassicLayoutUw2.Inventory.OpenBagDisplay),
                BagIconBottom = Uw2Y(UWClassicLayoutUw2.Inventory.OpenBagDisplay) + UWClassicLayoutUw2.Inventory.PictureHeight[UWClassicLayoutUw2.Inventory.OpenBagDisplay],
                UpArrowPicture = UWClassicLayoutUw2.Inventory.UpArrowPicture,
                DownArrowPicture = UWClassicLayoutUw2.Inventory.DownArrowPicture,
                ArrowBottom = Uw2Y(UWClassicLayoutUw2.Inventory.UpArrowDisplay) + UWClassicLayoutUw2.Inventory.PictureHeight[UWClassicLayoutUw2.Inventory.UpArrowDisplay]
            };
        }

        /// <summary>The backpack's displays, 12 to 19 (DISPLAY_TO_SLOT: slots 11 to 18).</summary>
        private const int Uw2FirstBackpackDisplay = 12;

        /// <summary>The weight's font (FONT5X6P, the second game's classic page draws it in UWFonts' Normal): its rows,
        /// for the number's middle under string_to_screen's top.</summary>
        [UWClassicLayout.Measured("UW2 FONT5X6P.SYS, its height")]
        public const int Uw2WeightFontRows = 6;

        /// <summary>The inventory page's width (PANELS.GR 0).</summary>
        [UWClassicLayout.Measured("UW2 PANELS.GR 0")]
        public const int Uw2PageWidth = 79;
    }
}
