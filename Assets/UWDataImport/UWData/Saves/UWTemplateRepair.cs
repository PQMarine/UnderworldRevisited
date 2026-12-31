#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE DYING TEMPLATES OF OLD SAVES: a creation trap's template creature could be saved with a dying state
    /// (the giant rat generator of UW1 level 1 at 3/17 made rats that died at their first tick near the player).
    ///
    /// A creation trap copies its template creature byte for byte (UWTrapRules, UWObject.Clone). An older copy
    /// shared the template's nineteen creature bytes, so a copy that fought and died wrote its state - the dying animation
    /// 0x0C among it - into the template, and the save kept it. Every copy made from such a template inherits the
    /// dying animation and finishes its death at its first tick. The copy is fixed; the saves made before it are repaired on load.
    ///
    /// THE REPAIR, when a first-game save's LEV.ARK is read (UWSaveCodec): a creation trap's template - a mobile record
    /// its link names, lying in no square's list and not on the active list - whose animation is the dying one gets its
    /// nineteen creature bytes back from the game's own DATA\LEV.ARK, where the same slot holds the same kind. The template
    /// is never shown or moved, so its only state is the one its copies take; the original's templates never die. A
    /// template whose kind the data holds elsewhere is left alone.
    /// </summary>
    public static class UWTemplateRepair
    {
        /// <summary>The animation of a dying creature (UWCritterBrain.AnimDying).</summary>
        private const int DyingAnimation = UWCritterBrain.AnimDying;

        /// <summary>Bits 0-5 of the animation byte.</summary>
        private const int AnimationMask = 0x3F;

        /// <summary>The creature bytes start here in a mobile record.</summary>
        private const int CreatureBytesStart = UWLevArkLayout.MobileRecordSize - UWNpcRecordCodec.ByteCount;

        /// <summary>
        /// Repairs the dying templates of the first game's levels in save (a save's LEV.ARK, changed in place) from data
        /// (the game's DATA\LEV.ARK). The block offsets are those of file's map blocks. Returns the repaired templates as
        /// "level n slot s (id 0x..)", empty when there was nothing to do.
        /// </summary>
        public static List<string> Repair(byte[] save, byte[] data, UWLevArkFile file)
        {
            List<string> repaired = new List<string>();

            List<uint> saveOffsets = UWLevArkCodec.ReadBlockOffsets(save);
            List<uint> dataOffsets = UWLevArkCodec.ReadBlockOffsets(data);

            for (int level = 0; level < file.LevelCount; level++)
            {
                int block = file.MapBlock(level);

                if (block >= saveOffsets.Count || block >= dataOffsets.Count)
                    continue;

                int saveStart = (int)saveOffsets[block];
                int dataStart = (int)dataOffsets[block];

                if (saveStart <= 0 || dataStart <= 0 || saveStart + UWLevArkLayout.CommonBlockSize > save.Length
                    || dataStart + UWLevArkLayout.CommonBlockSize > data.Length)
                    continue;

                RepairLevel(save, saveStart, data, dataStart, level + 1, repaired);
            }

            return repaired;
        }

        private static void RepairLevel(byte[] save, int saveStart, byte[] data, int dataStart, int level, List<string> repaired)
        {
            HashSet<int> listed = Listed(save, saveStart);

            for (int staticIndex = UWLevArkLayout.MobileCount; staticIndex < UWLevArkLayout.ObjectCount; staticIndex++)
            {
                int at = saveStart + UWLevArkLayout.StaticBase + (staticIndex - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize;
                int word0 = UWBinary.ReadU16(save, at);
                int word3 = UWBinary.ReadU16(save, at + 6);

                // A creation trap in a square's list, its link a template (no quantity bit, a mobile slot).
                if ((word0 & 0x1FF) != UWObjectMechanics.CreateObjectTrapId || (word0 & 0x8000) != 0 || !listed.Contains(staticIndex))
                    continue;

                int template = word3 >> 6;

                if (template < UWLevArkLayout.FirstFreeMobileSlot || template >= UWLevArkLayout.MobileCount || listed.Contains(template)
                    || IsActive(save, saveStart, template))
                    continue;

                int record = saveStart + UWLevArkLayout.MobileBase + template * UWLevArkLayout.MobileRecordSize;
                int original = dataStart + UWLevArkLayout.MobileBase + template * UWLevArkLayout.MobileRecordSize;

                if ((save[record + CreatureBytesStart + UWNpcRecordCodec.AnimationByte] & AnimationMask) != DyingAnimation)
                    continue;

                int kind = UWBinary.ReadU16(save, record) & 0x1FF;

                if ((UWBinary.ReadU16(data, original) & 0x1FF) != kind)
                    continue;

                System.Array.Copy(data, original + CreatureBytesStart, save, record + CreatureBytesStart, UWNpcRecordCodec.ByteCount);
                repaired.Add(string.Format("level {0} slot {1} (id 0x{2:X})", level, template, kind));
            }
        }

        /// <summary>Every object in a square's list (the lists' chains through word 2, not into contents).</summary>
        private static HashSet<int> Listed(byte[] ark, int block)
        {
            HashSet<int> listed = new HashSet<int>();

            for (int tile = 0; tile < UWLevArkLayout.TileCount; tile++)
            {
                int index = (int)(UWBinary.Read32(ark, block + tile * UWLevArkLayout.TileRecordSize) >> UWLevArkLayout.TileFirstObjectShift);

                for (int steps = 0; index > 0 && index < UWLevArkLayout.ObjectCount && steps < UWLevArkLayout.ObjectCount; steps++)
                {
                    if (!listed.Add(index))
                        break;

                    int at = index < UWLevArkLayout.MobileCount
                        ? block + UWLevArkLayout.MobileBase + index * UWLevArkLayout.MobileRecordSize
                        : block + UWLevArkLayout.StaticBase + (index - UWLevArkLayout.MobileCount) * UWLevArkLayout.StaticRecordSize;

                    index = UWBinary.ReadU16(ark, at + 4) >> 6;
                }
            }

            return listed;
        }

        /// <summary>Whether a mobile slot is on the level's active list (a creature or a thing in the world).</summary>
        private static bool IsActive(byte[] ark, int block, int slot)
        {
            return UWLevArkCodec.ReadActiveMobiles(ark, block).Contains(slot);
        }
    }
}
