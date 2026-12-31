using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The paper doll's choice of pictures (UWPaperdollRules). Pinned: the four conditions as quarters of the quality, the empty slot,
    /// the men's plate legs two rows lower, and the body index's fallback.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckPaperdoll()
        {
            Check.Group("Paper doll (UWPaperdollRules - cleanup step 4.6)");

            ExpectBool("paperdoll: quality 0 to 15 is damaged",
                UWPaperdollRules.GetArmorCondition(0) == UWWearables.ArmorConditions.Damaged
                && UWPaperdollRules.GetArmorCondition(15) == UWWearables.ArmorConditions.Damaged, true);
            ExpectBool("paperdoll: a breastplate at quality 20 is worn, as in the original",
                UWPaperdollRules.GetArmorCondition(20) == UWWearables.ArmorConditions.Worn, true);
            ExpectBool("paperdoll: 32 to 47 serviceable, 48 to 63 excellent",
                UWPaperdollRules.GetArmorCondition(32) == UWWearables.ArmorConditions.Servicable
                && UWPaperdollRules.GetArmorCondition(47) == UWWearables.ArmorConditions.Servicable
                && UWPaperdollRules.GetArmorCondition(48) == UWWearables.ArmorConditions.Excellent
                && UWPaperdollRules.GetArmorCondition(63) == UWWearables.ArmorConditions.Excellent, true);

            UWPaperdollRules.SlotLook empty = UWPaperdollRules.GetSlotLook(null, UWWearables.Sex.Male);

            ExpectBool("paperdoll: an empty slot shows nothing and drops nothing",
                empty.Type == UWWearables.ArmorTypes.None && empty.Drop == 0, true);

            UWPaperdollRules.SlotLook vest = UWPaperdollRules.GetSlotLook(new UWObject(32) { Quality = 20 }, UWWearables.Sex.Male);

            ExpectBool("paperdoll: a leather vest at 20 is the worn leather chest",
                vest.Type == UWWearables.ArmorTypes.Chest && vest.Material == UWWearables.ArmorMaterials.Leather
                && vest.Condition == UWWearables.ArmorConditions.Worn && vest.Drop == 0, true);

            ExpectInt("paperdoll: a man's plate leggings sit two rows lower",
                UWPaperdollRules.GetSlotLook(new UWObject(37) { Quality = 40 }, UWWearables.Sex.Male).Drop, 2);
            ExpectInt("paperdoll: a woman's do not",
                UWPaperdollRules.GetSlotLook(new UWObject(37) { Quality = 40 }, UWWearables.Sex.Female).Drop, 0);
            ExpectBool("paperdoll: a sword is no armour",
                UWPaperdollRules.GetSlotLook(new UWObject(4) { Quality = 40 }, UWWearables.Sex.Male).Type == UWWearables.ArmorTypes.None, true);

            ExpectInt("paperdoll: without player data the Inspector's body", UWPaperdollRules.ValidBodyIndex(3), 3);
            ExpectInt("paperdoll: an out-of-range body falls back to 9", UWPaperdollRules.ValidBodyIndex(12), 9);
            ExpectBool("paperdoll: the first five bodies are men",
                UWPaperdollRules.GetSex(4) == UWWearables.Sex.Male && UWPaperdollRules.GetSex(5) == UWWearables.Sex.Female, true);
        }
    }
}
