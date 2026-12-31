using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The tables both interface schemes read, in the engine-free layer: the hand weapons (UWObjectIds.IsHandWeapon, read
    /// by the modern bags and action bar), the paper doll's places and icon slots (UWPaperdollLayout, read by the classic
    /// frame, the modern panel and the modern original page) and the save and load message numbers both schemes' menus
    /// print (UWStringIds). Pinned with their values, and the messages' wording against the game's strings.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUiTables()
        {
            Check.Group("Interface tables (UWObjectIds weapons, UWPaperdollLayout - cleanup step 5.1)");

            // The weapons the hand takes: 0x00-0x0F and 0x18-0x1F, not the ammunition between.
            ExpectBool("weapons: 0x00 and 0x0F are hand weapons",
                UWObjectIds.IsHandWeapon(0x00) && UWObjectIds.IsHandWeapon(0x0F), true);
            ExpectBool("weapons: 0x10 and 0x17 (ammunition, spell missiles) are not",
                UWObjectIds.IsHandWeapon(0x10) || UWObjectIds.IsHandWeapon(0x17), false);
            ExpectBool("weapons: 0x18 and 0x1F (the launchers) are",
                UWObjectIds.IsHandWeapon(0x18) && UWObjectIds.IsHandWeapon(0x1F), true);
            ExpectBool("weapons: 0x20 is not", UWObjectIds.IsHandWeapon(0x20), false);
            ExpectBool("weapons: a melee weapon ends at 0x0F",
                UWObjectIds.IsMeleeWeapon(0x0F) && !UWObjectIds.IsMeleeWeapon(0x10), true);
            ExpectBool("weapons: only a melee weapon wears in the hand (UWEquipmentWear, as the 0x10 limit did)",
                UWEquipmentWear.IsWearableWeapon(new UWObject(0x0F)) && !UWEquipmentWear.IsWearableWeapon(new UWObject(0x10))
                && !UWEquipmentWear.IsWearableWeapon(new UWObject(0x18)), true);

            // The paper doll's places, as UWGameUI, UWModernPanel and UWModernInventoryPage had them.
            ExpectBool("paperdoll: the body at 260/11, the same as UWHudArt's",
                UWPaperdollLayout.BodyX == 260 && UWPaperdollLayout.BodyY == 11
                && UWPaperdollLayout.BodyX == UWHudArt.PaperdollBodyX && UWPaperdollLayout.BodyY == UWHudArt.PaperdollBodyY, true);
            ExpectBool("paperdoll: helmet 267/10 (one pixel up, per user 2026-09-23), gloves 261/42",
                UWPaperdollLayout.HelmetX == 267 && UWPaperdollLayout.HelmetY == 10
                && UWPaperdollLayout.GlovesX == 261 && UWPaperdollLayout.GlovesY == 42, true);
            ExpectBool("paperdoll: chest 262/22, legs 268/24, boots 266/66",
                UWPaperdollLayout.ChestX == 262 && UWPaperdollLayout.ChestY == 22
                && UWPaperdollLayout.LegsX == 268 && UWPaperdollLayout.LegsY == 24
                && UWPaperdollLayout.BootsX == 266 && UWPaperdollLayout.BootsY == 66, true);

            // The six icon slots in UWHudInventory.s_armorHitZoneSlots' order, with the exact floats.
            UWPaperdollLayout.IconSlot[] slots = UWPaperdollLayout.IconSlots;

            ExpectInt("icon slots: six", slots.Length, 6);
            ExpectIconSlot("icon slots: left ring", slots[0], UWArmorItemMap.BodySlot.LeftRing, 291.03f, 56.9f, 4f);
            ExpectIconSlot("icon slots: right ring", slots[1], UWArmorItemMap.BodySlot.RightRing, 260f, 56.9f, 4f);
            ExpectIconSlot("icon slots: right hand (drawn left)", slots[2], UWArmorItemMap.BodySlot.RightHandSlot, 242f, 34.82566f, 16f);
            ExpectIconSlot("icon slots: left hand", slots[3], UWArmorItemMap.BodySlot.LeftHandSlot, 296f, 34.826f, 16f);
            ExpectIconSlot("icon slots: left shoulder", slots[4], UWArmorItemMap.BodySlot.LeftOffHandSlot, 294f, 12.792999f, 16f);
            ExpectIconSlot("icon slots: right shoulder", slots[5], UWArmorItemMap.BodySlot.RightOffHandSlot, 244.9f, 12.793f, 16f);
            ExpectBool("icon slots: a ring's icon is 16 wide, 0.8 up",
                UWPaperdollLayout.RingIconSize == 16f && UWPaperdollLayout.RingIconYOffset == 0.8f, true);

            (UWArmorItemMap.BodySlot slot, float x, float y, float size) = slots[2];

            ExpectBool("icon slots: deconstruct as the tuples did",
                slot == UWArmorItemMap.BodySlot.RightHandSlot && x == 242f && y == 34.82566f && size == 16f, true);
        }

        private static void ExpectIconSlot(string name, UWPaperdollLayout.IconSlot iconSlot, UWArmorItemMap.BodySlot slot,
            float x, float y, float size)
        {
            ExpectBool(name, iconSlot.Slot == slot && iconSlot.X == x && iconSlot.Y == y && iconSlot.Size == size, true);
        }

        private static void CheckUiMessageIds(DataImport data)
        {
            Check.Group("Interface message ids (UWStringIds - cleanup step 5.1)");

            UWSaveFacts save = UWGameProfiles.Uw1.Facts.Save;

            Check.Str("message 162", data.GameData.Texts.General(save.NoSaveMessage), "No save game there.");
            Check.Bool("message 165, with its colour code", data.GameData.Texts.General(save.FailedMessage)
                .StartsWith("\\4Save Game Failed.", System.StringComparison.Ordinal), true);
            Check.Bool("message 166, with its colour code", data.GameData.Texts.General(save.SucceededMessage)
                .StartsWith("\\6Save Game Succeeded.", System.StringComparison.Ordinal), true);
            Check.Str("message 187", data.GameData.Texts.General(UWStringIds.CannotBarterContainerMessage),
                "You cannot barter a container.  Instead, remove the contents you want to trade.");
        }
    }
}
