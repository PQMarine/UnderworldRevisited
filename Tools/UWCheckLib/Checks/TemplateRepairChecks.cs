using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE DYING TEMPLATES OF OLD SAVES (UWTemplateRepair): the game's own level 1 as a save, the giant rat's template
    /// (slot 255, the creation trap at 3/17) given the dying animation and a fight's state as the shared bytes of older
    /// versions left it; the repair restores exactly its nineteen creature bytes and touches an intact save not.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckTemplateRepair(CheckContext context)
        {
            Check.Group("Template repair: a dying creation-trap template of an old save restored from the game's data");

            string arkPath = context.DataPath != null ? Path.Combine(context.DataPath, "LEV.ARK") : null;

            if (arkPath == null || !File.Exists(arkPath))
            {
                Check.Pass("template repair", "no LEV.ARK in the data folder - skipped");
                return;
            }

            byte[] data = File.ReadAllBytes(arkPath);
            UWLevArkFile file = UWGameProfiles.Uw1.LevArk;

            Check.Str("an intact save: nothing repaired", string.Join(", ", UWTemplateRepair.Repair((byte[])data.Clone(), data, file)), string.Empty);

            byte[] save = (byte[])data.Clone();
            int record = (int)UWLevArkCodec.ReadBlockOffsets(save)[file.MapBlock(0)] + UWLevArkLayout.MobileBase + 255 * UWLevArkLayout.MobileRecordSize;
            byte[] fight = { 0x08, 0xa0, 0x04, 0x08, 0x30, 0x90, 0x80, 0x82, 0x24, 0x08, 0x01, 0x02, 0x84, 0x0c, 0x10, 0x0d, 0x1c, 0x01, 0x00 };

            System.Array.Copy(fight, 0, save, record + 8, fight.Length);

            string repaired = string.Join(", ", UWTemplateRepair.Repair(save, data, file));
            bool same = true;

            for (int at = 0; at < save.Length; at++)
                same &= save[at] == data[at];

            Check.Str("the rat's template dying (as an earlier version saved it): repaired, the save as the data again",
                repaired + " | " + same, "level 1 slot 255 (id 0x43) | True");

            // A dying record that is no creation trap's template stays (a creature dying in the world when saved).
            byte[] other = (byte[])data.Clone();
            int level = (int)UWLevArkCodec.ReadBlockOffsets(other)[file.MapBlock(0)];
            int active = UWLevArkCodec.ReadActiveMobiles(other, level)[2];

            other[level + UWLevArkLayout.MobileBase + active * UWLevArkLayout.MobileRecordSize + 0x15] = 0x0C;
            Check.Str("a creature in the world dying when saved: left alone", string.Join(", ", UWTemplateRepair.Repair(other, data, file)), string.Empty);
        }
    }
}
