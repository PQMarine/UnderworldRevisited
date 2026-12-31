using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHAT THE HAND TAKES: pick_3d in both games (ui/INTERACT.C) sets releaseable = co->pickable &amp;&amp;
    /// !IsMobElem(obj), and struct ComObj's "pickable" is byte 7 bit 5 (UWCommonObjectProperties.Entry.Pickable), not byte
    /// 3 bit 5 ("pickup", Entry.CanBePickedUp). The first game's hand-checked scenery list is
    /// held against the bit; the second game's objects are held to what the original does.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPickable(CheckContext context)
        {
            Check.Group("What the hand takes: COMOBJ's pickable bit (byte 7 bit 5)");

            if (context.DataPath != null)
            {
                DataImport uw1 = new DataImport(context.DataPath, null, null, UWGameProfiles.Uw1);

                // The hand-checked scenery list: plant 0xC0, grass, debris 0xD0-0xD2, stalactite, anvil, rubble, chips, bones, the
                // blood stains, fountain, cauldron, urn, orb, campfire - not taken; a coin, a bottle, the plant 0xCE are.
                Check.Str("pickable: the first game's hand-checked scenery is not taken, its loose things are",
                    PickableList(uw1, 0xC0, 0xC1, 0xD0, 0xD1, 0xD2, 0xD3, 0xD7, 0xDA, 0xDB, 0xDC, 0xDD, 0xDE, 0xDF, 0x12E, 0x12F, 0x8C, 0x117, 0x12A)
                    + " | " + PickableList(uw1, 0xA0, 0xCE),
                    "000000000000000000 | 11");
            }

            if (context.Uw2DataPath != null)
            {
                DataImport uw2 = new DataImport(context.Uw2DataPath, null, null, UWGameProfiles.Uw2);

                // In the original: the castle's plant 0xD9, the fountain 0x12E, the campfire 0x12A and the shelf 0x169 are
                // not taken; the key ring, coins, bottles and potions are.
                Check.Str("pickable: the second game's plant, fountain, campfire and shelf are not taken; key ring, coin, bottle, red potion are",
                    PickableList(uw2, 0xD9, 0x12E, 0x12A, 0x169) + " | " + PickableList(uw2, 0x8C, 0xA0, 0x13D, 0xE5),
                    "0000 | 1111");
            }
        }

        private static string PickableList(DataImport data, params int[] ids)
        {
            List<char> bits = new List<char>();

            foreach (int id in ids)
                bits.Add(data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry) && entry.Pickable ? '1' : '0');

            return new string(bits.ToArray());
        }
    }
}
