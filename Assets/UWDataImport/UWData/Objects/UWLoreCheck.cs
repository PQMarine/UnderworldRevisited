#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// Whether you can tell by looking at an item what is attached to it - the original's
    /// Lore check (the reference: interaction/look.LoreCheck).
    ///
    /// THIS IS HOW IT LOOKS IN THE GAME: you see THAT a piece of armour
    /// is enchanted, and with enough Lore also WHAT the enchantment is called. Numbers are
    /// shown nowhere - neither the armour value nor the strength of the enchantment.
    ///
    /// Three levels:
    ///
    ///     1   nothing - the item looks ordinary
    ///     2   "magical" before the name, but without saying what it can do
    ///     3   the full name ("a sword of Very Great Damage") including charges
    ///
    /// THE CHECK IS ROLLED ONLY ONCE. The item itself remembers the result,
    /// namely in its HEADING FIELD: bit 2 means "already attempted", bits 0 and 1
    /// hold the level. That is why looking at a piece again and again does not help. If
    /// the skill rises later, a new roll may only improve the old result, never
    /// worsen it - the reference explicitly notes that a previously achieved
    /// result must not be lost.
    ///
    /// THAT THE FIELD IS USED TWICE is no oversight: only things that need no heading
    /// can be identified. For this the reference excludes major classes 5
    /// (doors, switches) and 6 (traps, triggers) as well as everything with render type 2.
    /// Recalculated against COMOBJ.DAT: render type 2 is carried by exactly the forty-nine
    /// objects that have a direction in the game - all fifteen 3D models, all doors and
    /// the projectiles. So no item that can be picked up loses its direction.
    /// </summary>
    public sealed class UWLoreCheck
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.LoreCheck).</summary>
        public UWLoreCheck(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Nothing to see.</summary>
        public const int ResultUnknown = 1;

        /// <summary>You only see that something is attached to it.</summary>
        public const int ResultMagical = 2;

        /// <summary>Full name of the enchantment.</summary>
        public const int ResultNamed = 3;

        /// <summary>Target value of the check: 0x0A in seg024_24DC_109B, the inventory look (the
        /// reference had 8). The trade area uses 15 and 20 of its own, see
        /// UWItemDescriptions.DetailFromLoreCheck.</summary>
        public const int LoreTarget = 10;

        /// <summary>The trade area's two checks (ovr095_683, see UWConversationTrade): own side and the
        /// partner's side.</summary>
        public const int OwnTradeTarget = 15;

        public const int PartnerTradeTarget = 20;

        /// <summary>Bit 2 of the heading: a roll has already been made.</summary>
        private const int AttemptedBit = 0x4;

        /// <summary>Bits 0 and 1 hold the level achieved.</summary>
        private const int ResultMask = 0x3;

        /// <summary>Doors and switches.</summary>
        private const int DoorMajorClass = UWObjectMechanics.DoorMajorClass;

        /// <summary>Traps and triggers.</summary>
        private const int TrapMajorClass = UWObjectMechanics.TrapMajorClass;

        /// <summary>Render type from COMOBJ.DAT, byte 9, lower two bits. Whatever carries this type
        /// really uses its heading field.</summary>
        private const int DirectionalRenderType = UWObjectMechanics.DirectionalRenderType;

        /// <summary>Mask of that render type. Same value as ResultMask, but a different meaning.</summary>
        private const int RenderTypeMask = 0x3;

        public static bool CanBeIdentified(UWObject item, UWCommonObjectProperties? common)
        {
            int majorClass = UWObjectIds.Major(item.ID);

            if (majorClass == DoorMajorClass || majorClass == TrapMajorClass)
                return false;

            if (common == null)
                return true;

            UWCommonObjectProperties.Entry entry;

            if (!common.TryGet(item.ID, out entry))
                return true;

            return (entry.Byte9 & RenderTypeMask) != DirectionalRenderType;
        }

        /// <summary>The item is known by its full name already, from an earlier look or the Name Enchantment spell; rolls
        /// nothing.</summary>
        public static bool IsNamed(UWObject item, UWCommonObjectProperties? common)
        {
            return CanBeIdentified(item, common) && (item.Heading & ResultMask) == ResultNamed;
        }

        /// <summary>
        /// The level for this item. Rolls the first time and writes the
        /// result into the item; after that it returns the same again.
        /// </summary>
        public int Evaluate(UWObject item, int loreSkill, UWCommonObjectProperties common)
        {
            if (!CanBeIdentified(item, common))
                return ResultUnknown;

            if ((item.Heading & AttemptedBit) != 0)
                return item.Heading & ResultMask;

            // The check returns -1 to 2, the result should be 1 to 3. The critical
            // failure thereby slides onto the same level as the ordinary one.
            // The game's target (UWInventoryFacts.LoreLookTarget): UW2's inv_look rolls against 8, the first game 0x0A.
            int target = _session.Game.Facts.Inventory.LoreLookTarget;
            int result = (int)_session.SkillCheck.Check(loreSkill, target) + 1;

            if (result < ResultUnknown)
                result = ResultUnknown;

            int previous = item.Heading & ResultMask;

            if (result < previous)
                result = previous;

            item.Heading = (ushort)(AttemptedBit | result);

            return result;
        }

        /// <summary>
        /// Makes all world items forget that a roll has already been made - after
        /// an increase in Lore.
        ///
        /// WHY THIS IS NEEDED: the check is rolled only once per item and the
        /// result noted in the heading field. Without this reset a better Lore
        /// would bring nothing at all - you would keep seeing the same names. The
        /// reference therefore clears bit 2 of all world objects (uwObject.ResetIdentification)
        /// and leaves the achieved level in bits 0 and 1; so it can only get
        /// better, because Evaluate takes the old result as the lower bound.
        ///
        /// ONLY IN THE WORLD, NOT IN THE BACKPACK. The reference notes this oddity
        /// itself ("oddly enough not on objects the player has in inventory") - whatever you
        /// carry keeps its state.
        ///
        /// AND ONLY ON THE LEVEL ONE IS STANDING ON. ResetObjectIdentifcation_ovr107_19BC walks
        /// the CURRENT tile map and nothing else, so what lies on the other eight levels keeps
        /// the result it was given. There is no per-level record to keep, although the byte really
        /// is there: right after the reset, SkillGain_ovr143_271 (label 39E to 3B5, 393089-393108)
        /// stores the Lore skill into PLAYER.DAT at 0xC2 plus the dungeon level, for levels up to
        /// eight - a record of "identified with this much Lore". NOTHING EVER READS IT. The
        /// whole image holds exactly one access to those bytes, and it is that write. So the
        /// original reserved the record, filled it and never used it, and the other levels stay
        /// as they were - which is what we do.
        ///
        /// NOT THE MOBILE OBJECTS THEMSELVES: clear_loretry (UnderworldExhumed WORLDEV.C) returns at
        /// once for an object in the mobile slots - creatures, whose heading field is their facing,
        /// and whatever else moves -, while what they carry is still walked. masterlist is the
        /// level's object list by slot, so its first UWLevArkLayout.MobileCount entries are left
        /// alone (clearing bit 2 of a creature's facing would turn it by half a circle).
        /// </summary>
        public static void ResetAttempts(IList<UWObject?> masterlist,
            UWCommonObjectProperties common)
        {
            for (int slot = 0; slot < masterlist.Count; slot++)
            {
                UWObject? obj = masterlist[slot];

                if (obj == null || UWLevArkLayout.IsMobileSlot(slot) || !CanBeIdentified(obj, common))
                    continue;

                obj.Heading = (ushort)(obj.Heading & ResultMask);
            }
        }

        /// <summary>
        /// THE CARRIED THINGS TOO (a potion in the pack is looked at anew after Lore rose): clear_all_loretries walks every
        /// tile's chain with Obj_Check, which goes into each object's
        /// contents - and the player object lies in its tile's chain with the inventory as its contents
        /// (ThePlayer->ol.link), so the pack, the worn things and what lies in the bags are cleared as well (uw1 and uw2
        /// event/WORLDEV.C, obj/OBJECTS.C Obj_Check). Ours keeps the inventory beside the level's list: it is walked
        /// here (UWInventoryModel.EnumerateAll). The thing on the pointer is in no chain and keeps its mark.
        /// </summary>
        public static void ResetAttempts(IEnumerable<UWObject> carried, UWCommonObjectProperties common)
        {
            if (carried == null)
                return;

            foreach (UWObject obj in carried)
            {
                if (obj == null || !CanBeIdentified(obj, common))
                    continue;

                obj.Heading = (ushort)(obj.Heading & ResultMask);
            }
        }

        /// <summary>
        /// Sets an item permanently to the highest level - the Name Enchantment
        /// spell. For this the reference simply writes seven into the heading,
        /// i.e. "already attempted" plus level three, and checks the same exclusions as the
        /// check. Returns false if the item cannot be identified.
        /// </summary>
        public static bool Identify(UWObject item, UWCommonObjectProperties common)
        {
            if (!CanBeIdentified(item, common))
                return false;

            item.Heading = (ushort)(AttemptedBit | ResultNamed);

            return true;
        }
    }
}
