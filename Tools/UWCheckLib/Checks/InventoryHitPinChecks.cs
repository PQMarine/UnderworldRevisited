using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SECOND GAME'S INVENTORY HITS, PINNED: FindInventoryHit (uw2 inv/INVPANEL.C InvDisplay) over every point of the
    /// 320 x 200 screen, y counted up - as the classic screen asks it (UWClassicLayoutUw2.Inventory.FindHit from display 0)
    /// and as the core's UWPaperdollGeometry.Uw2 answers it (SpotAt, SlotAt; rows from the top, FindHit over their ranges).
    /// Per row the runs of each answer, kept in Pins/inventory-hits.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckInventoryHitPin(CheckContext context)
        {
            Check.Group("The second game's inventory hits (FindInventoryHit)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            UWPaperdollGeometry geometry = UWPaperdollGeometry.Uw2;
            int width = UWClassicLayout.Screen.Width;
            int height = UWClassicLayout.Screen.Height;

            for (int y = 0; y < height; y++)
            {
                int row = height - 1 - y;
                List<string> displays = new List<string>();
                List<string> spots = new List<string>();
                List<string> slots = new List<string>();

                for (int x = 0; x < width; x++)
                {
                    displays.Add(UWClassicLayoutUw2.Inventory.FindHit(x, y).ToString());
                    spots.Add(geometry.SpotAt(x, row).ToString());

                    UWArmorItemMap.BodySlot? slot = geometry.SlotAt(x, row);

                    slots.Add(slot.HasValue ? slot.Value.ToString() : "-");
                }

                string displayRuns = Runs(displays);
                string spotRuns = Runs(spots);
                string slotRuns = Runs(slots);

                // Rows holding nothing but none are left out, so the file keeps to the panel.
                if (displayRuns == "-1*" + width && spotRuns == "None*" + width && slotRuns == "-*" + width)
                    continue;

                now["y " + y.ToString("D3")] = "display " + displayRuns + " | spot " + spotRuns + " | slot " + slotRuns;
            }

            Check.Bool("the panel has rows with hits", now.Count > 0, true);

            ComparePins(context, "inventory-hits.txt", "inventory hits", now, key => "rows");
        }

        /// <summary>A row as runs: value*count, separated by spaces.</summary>
        private static string Runs(List<string> values)
        {
            StringBuilder text = new StringBuilder();
            int at = 0;

            while (at < values.Count)
            {
                int end = at;

                while (end + 1 < values.Count && values[end + 1] == values[at])
                    end++;

                if (text.Length > 0)
                    text.Append(' ');

                text.Append(values[at]).Append('*').Append(end - at + 1);
                at = end + 1;
            }

            return text.ToString();
        }
    }
}
