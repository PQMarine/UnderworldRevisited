using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S INVENTORY HITS, PINNED (cleanup plan 2, phase F step F-0, the net before the three copies become
    /// one): FindInventoryHit (uw2 inv/INVPANEL.C InvDisplay) over every point of the 320 x 200 screen, y counted up - as
    /// the classic screen asks it (UWClassicLayoutUw2.Inventory.FindHit from display 0, the one copy since F-c1; until
    /// then the screen's fInventoryHit, restated here), and as the core's UWPaperdollGeometry.Uw2 answers it (SpotAt,
    /// SlotAt; rows from the top, FindHit over their ranges). Per row the runs of each answer, kept in
    /// Pins/inventory-hits.txt.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckInventoryHitPin(CheckContext pOContext)
        {
            Check.Group("The second game's inventory hits (FindInventoryHit)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            UWPaperdollGeometry lOGeometry = UWPaperdollGeometry.Uw2;
            int liWidth = UWClassicLayout.Screen.Width;
            int liHeight = UWClassicLayout.Screen.Height;

            for (int liY = 0; liY < liHeight; liY++)
            {
                int liRow = liHeight - 1 - liY;
                List<string> lODisplays = new List<string>();
                List<string> lOSpots = new List<string>();
                List<string> lOSlots = new List<string>();

                for (int liX = 0; liX < liWidth; liX++)
                {
                    lODisplays.Add(UWClassicLayoutUw2.Inventory.FindHit(liX, liY).ToString());
                    lOSpots.Add(lOGeometry.SpotAt(liX, liRow).ToString());

                    UWArmorItemMap.BodySlot? leSlot = lOGeometry.SlotAt(liX, liRow);

                    lOSlots.Add(leSlot.HasValue ? leSlot.Value.ToString() : "-");
                }

                string lsDisplays = fRuns(lODisplays);
                string lsSpots = fRuns(lOSpots);
                string lsSlots = fRuns(lOSlots);

                // Rows holding nothing but none are left out, so the file keeps to the panel.
                if (lsDisplays == "-1*" + liWidth && lsSpots == "None*" + liWidth && lsSlots == "-*" + liWidth)
                    continue;

                lONow["y " + liY.ToString("D3")] = "display " + lsDisplays + " | spot " + lsSpots + " | slot " + lsSlots;
            }

            Check.Bool("the panel has rows with hits", lONow.Count > 0, true);

            fComparePins(pOContext, "inventory-hits.txt", "inventory hits", lONow, psKey => "rows");
        }

        /// <summary>A row as runs: value*count, separated by spaces.</summary>
        private static string fRuns(List<string> pOValues)
        {
            StringBuilder lOText = new StringBuilder();
            int liAt = 0;

            while (liAt < pOValues.Count)
            {
                int liEnd = liAt;

                while (liEnd + 1 < pOValues.Count && pOValues[liEnd + 1] == pOValues[liAt])
                    liEnd++;

                if (lOText.Length > 0)
                    lOText.Append(' ');

                lOText.Append(pOValues[liAt]).Append('*').Append(liEnd - liAt + 1);
                liAt = liEnd + 1;
            }

            return lOText.ToString();
        }
    }
}
