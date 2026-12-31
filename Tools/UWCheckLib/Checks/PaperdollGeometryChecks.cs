using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE PAPERDOLL'S MEASURES PER GAME (UWPaperdollGeometry): the modern character panel draws and clicks by them on
    /// both games. Each game's table must agree
    /// with itself - a place's picture lies where a click finds that place - and the first game's must be
    /// the numbers of the widened page (UWPaperdollLayout).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPaperdollGeometry()
        {
            Check.Group("Paperdoll geometry: the page's measures of both games (UWPaperdollGeometry)");

            CheckPaperdollGame("uw1", UWPaperdollGeometry.Uw1);
            CheckPaperdollGame("uw2", UWPaperdollGeometry.Uw2);

            UWPaperdollGeometry first = UWPaperdollGeometry.Uw1;

            Check.Int("uw1: the page as wide as the backpack window", first.PageWidth, 86);
            Check.Int("uw1: the widening's shift", first.Shift, 2);
            Check.Int("uw1: the helmet's place", (first.ArmourX[UWPaperdollGeometry.Helmet] * 1000) + first.ArmourY[UWPaperdollGeometry.Helmet],
                (UWPaperdollLayout.HelmetX * 1000) + UWPaperdollLayout.HelmetY);
            Check.Int("uw1: the boots' place", (first.ArmourX[UWPaperdollGeometry.Boots] * 1000) + first.ArmourY[UWPaperdollGeometry.Boots],
                (UWPaperdollLayout.BootsX * 1000) + UWPaperdollLayout.BootsY);
            Check.Int("uw1: a column left of the widening is the screen's", first.ColumnToScreen(0), first.Page.X);

            UWPaperdollGeometry second = UWPaperdollGeometry.Uw2;

            Check.Int("uw2: nothing widened", second.PageWidth, second.Page.Width);
            Check.Int("uw2: a column is the screen's", second.ColumnToScreen(10), second.Page.X + 10);
            // ArmorSlots draws leggings, chest, boots, gloves, helmet.
            Check.Int("uw2: the leggings drawn first", second.ArmourOrder[0], UWPaperdollGeometry.Legs);
            Check.Int("uw2: the helmet drawn last", second.ArmourOrder[UWPaperdollGeometry.ArmourPieces - 1], UWPaperdollGeometry.Helmet);
        }

        /// <summary>
        /// THE WHOLE PAGE PER GAME: the modern original character page
        /// (UWModernInventoryPage) draws and clicks the backpack, the weight and the open bag by these. The first game's
        /// must be the places of the page's constants (UWClickRules' table, the container view of UWHudInventory);
        /// the second game's are InvDisplay's, and every point of its page is the spot FindInventoryHit gives,
        /// written out here as a list of the displays' spots.
        /// </summary>
        private static void CheckCharacterPageGeometry()
        {
            Check.Group("Character page per game: backpack, weight, open bag (UWPaperdollGeometry - UW2 plan stage U5 step 2)");

            UWPaperdollGeometry first = UWPaperdollGeometry.Uw1;
            UWPaperdollGeometry second = UWPaperdollGeometry.Uw2;
            System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;

            Check.Str("uw1: the page at 236/7, the weight's middle at 305/62", first.PanelLeft + "/" + first.PanelTop + " "
                + first.WeightCentreX.ToString(invariant) + "/" + first.WeightCentreRow.ToString(invariant), "236/7 305/62");
            Check.Str("uw1: the backpack's middles as the page centred them (the odd one a pixel left)",
                first.BackpackCentreX[0].ToString(invariant) + "/" + first.BackpackCentreRow[0].ToString(invariant) + " "
                + first.BackpackCentreX[6].ToString(invariant) + "/" + first.BackpackCentreRow[6].ToString(invariant), "249/90 286/108");
            Check.Str("uw1: the boxes are the table's areas", FormatBox(first.BackpackBoxes[0]) + " " + FormatBox(first.BackpackBoxes[7]), "240,81,18,18 297,99,18,18");
            Check.Str("uw1: the container view: the back, the icon, the arrows (8 wide each)",
                first.BagBackPicture + "@" + first.BagBackLeft + "/" + first.BagBackTop + " " + first.BagIconLeft + "/" + first.BagIconBottom + " "
                + first.UpArrowPicture + "," + first.DownArrowPicture + "@" + first.ArrowLeft(true, 8, 8) + "," + first.ArrowLeft(false, 8, 8) + "/" + first.ArrowBottom,
                "6@236/80 241/80 27,28@295,306/80");

            Check.Str("uw2: the page at 0xEB/7, the weight centred on 0x131 under row 56 in colour 0x88",
                second.PanelLeft + "/" + second.PanelTop + " " + second.WeightCentreX.ToString(invariant) + "/"
                + second.WeightCentreRow.ToString(invariant) + " " + second.WeightColourIndex, "235/7 305/59 136");
            Check.Str("uw2: the backpack's middles, InvDisplay 12 and 19 plus half their 16",
                second.BackpackCentreX[0].ToString(invariant) + "/" + second.BackpackCentreRow[0].ToString(invariant) + " "
                + second.BackpackCentreX[7].ToString(invariant) + "/" + second.BackpackCentreRow[7].ToString(invariant), "247/89 304/107");
            Check.Str("uw2: the boxes are the displays' hit rectangles", FormatBox(second.BackpackBoxes[0]) + " " + FormatBox(second.BackpackBoxes[7]),
                "238,78,18,18 295,96,18,18");
            Check.Str("uw2: the open bag: INV.GR 6 at 0xEE/0x7A, the bag on display 20, the arrows 21 and 22",
                second.BagBackPicture + "@" + second.BagBackLeft + "/" + second.BagBackTop + " " + second.BagIconLeft + "/" + second.BagIconBottom + " "
                + second.UpArrowPicture + "," + second.DownArrowPicture + "@" + second.ArrowLeft(true, 8, 8) + "," + second.ArrowLeft(false, 8, 8) + "/" + second.ArrowBottom,
                "6@238/77 239/77 27,28@294,304/76");

            // Every point of both screens: the first game's spot is its table's; the second game's FindInventoryHit's, the
            // displays named by the first game's spots (1 leggings, 2 helmet, 3 chest, 4 gloves, 5 boots, 6 to 11 the
            // shoulders, hands and rings by the slot SlotAt finds, 12 to 19 the backpack, 20 the bag, 21 up, 22 down).
            UWClickRules.InventorySpot[] displays =
            {
                UWClickRules.InventorySpot.None, UWClickRules.InventorySpot.Legs, UWClickRules.InventorySpot.Helmet, UWClickRules.InventorySpot.Chest,
                UWClickRules.InventorySpot.Gloves, UWClickRules.InventorySpot.Boots
            };
            int firstWrong = 0;
            int secondWrong = 0;
            int slotWrong = 0;
            int[] count = new int[(int)UWClickRules.InventorySpot.ScrollRight + 1];

            for (int row = 0; row < 200; row++)
            {
                for (int x = 0; x < 320; x++)
                {
                    if (first.SpotAt(x, row) != UWClickRules.InventorySpotAt(x, 199 - row))
                        firstWrong++;

                    UWClickRules.InventorySpot spot = second.SpotAt(x, row);
                    int y = 199 - row;
                    int hit = 0;

                    for (int display = 1; display <= 22 && hit == 0; display++)
                    {
                        if (x >= UWClassicLayoutUw2.Inventory.HitLeft[display] && x <= UWClassicLayoutUw2.Inventory.HitRight[display]
                            && y >= UWClassicLayoutUw2.Inventory.HitBottom[display] && y <= UWClassicLayoutUw2.Inventory.HitTop[display])
                            hit = display;
                    }

                    if (hit >= 6 && hit <= 11)
                    {
                        UWArmorItemMap.BodySlot? place = second.SlotAt(x, row);

                        if (!place.HasValue || UWClickRules.BodySlotOf(spot) != place)
                            slotWrong++;
                    }
                    else
                    {
                        UWClickRules.InventorySpot expected = hit == 0 ? UWClickRules.InventorySpot.None
                            : hit < displays.Length ? displays[hit]
                            : hit <= 19 ? UWClickRules.InventorySpot.Backpack0 + (hit - 12)
                            : hit == 20 ? UWClickRules.InventorySpot.ContainerIcon
                            : hit == 21 ? UWClickRules.InventorySpot.ScrollLeft
                            : UWClickRules.InventorySpot.ScrollRight;

                        if (spot != expected)
                            secondWrong++;
                    }

                    count[(int)spot]++;
                }
            }

            Check.Int("uw1: every point of the screen the table's spot", firstWrong, 0);
            Check.Int("uw2: every point of the screen FindInventoryHit's display", secondWrong, 0);
            Check.Int("uw2: the shoulders, hands and rings the places SlotAt finds", slotWrong, 0);
            // The arrows' top row (y 0x85) is the right ring's already, display 11 being found first: 10 x 9, the down
            // arrow's last two columns past the ring's 0x136 keeping it.
            Check.Str("uw2: the backpack's first and last place 18 x 18, the arrows 10 x 10 less the ring's row",
                count[(int)UWClickRules.InventorySpot.Backpack0] + " " + count[(int)UWClickRules.InventorySpot.Backpack7] + " "
                + count[(int)UWClickRules.InventorySpot.ScrollLeft] + " " + count[(int)UWClickRules.InventorySpot.ScrollRight], "324 324 90 92");
        }

        private static string FormatBox(UWRectInt box)
        {
            return box.X + "," + box.Y + "," + box.Width + "," + box.Height;
        }

        private static void CheckPaperdollGame(string game, UWPaperdollGeometry geometry)
        {
            Check.Int(game + ": six places with a thing's own picture", geometry.IconSlots.Length, UWPaperdollLayout.IconSlots.Length);

            for (int slotIndex = 0; slotIndex < geometry.IconSlots.Length; slotIndex++)
            {
                UWPaperdollLayout.IconSlot slot = geometry.IconSlots[slotIndex];
                UWArmorItemMap.BodySlot? hit = geometry.SlotAt((int)(slot.X + (slot.Size * 0.5f)), (int)(slot.Y + (slot.Size * 0.5f)));

                Check.Bool(game + ": the places in the first game's order, place " + slotIndex, slot.Slot == UWPaperdollLayout.IconSlots[slotIndex].Slot, true);
                Check.Bool(game + ": a click on " + slot.Slot + "'s picture finds it", hit.HasValue && hit.Value == slot.Slot, true);
                Check.Bool(game + ": " + slot.Slot + " lies on the page", slot.X >= geometry.Page.X && slot.Y >= geometry.Page.Y
                    && slot.X + slot.Size <= geometry.Page.X + geometry.Page.Width && slot.Y + slot.Size <= geometry.Page.Y + geometry.Page.Height, true);
            }

            Check.Bool(game + ": the body lies on the page", geometry.BodyX >= geometry.Page.X && geometry.BodyY >= geometry.Page.Y
                && geometry.BodyX < geometry.Page.X + geometry.Page.Width, true);
            Check.Bool(game + ": the figure's middle inside the page", geometry.FigureAxisX > geometry.Page.X
                && geometry.FigureAxisX < geometry.Page.X + geometry.Page.Width, true);
            Check.Bool(game + ": nothing beside the page is a place", geometry.SlotAt(geometry.Page.X - 20, geometry.Page.Y + 20).HasValue, false);
        }
    }
}
