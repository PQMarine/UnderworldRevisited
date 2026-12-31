using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// Small rules both interface schemes print or show, each with one engine-free home - the picture of an open container
    /// (UWObjectAppearance), the remaining carry weight (UWInventoryWeight), the body slot of a place on the inventory page
    /// (UWClickRules.BodySlotOf) and the class and skill names and the level ordinal (UWCharacterText).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckUiHelpers()
        {
            Check.Group("Interface helpers (open picture, remaining weight, body slots, ordinal - cleanup step 5.6)");

            // The open variant: sack to gold coffer with bit 0 set ("| 1", an open number stays).
            ExpectInt("open picture: a sack (128) opens to 129", UWObjectIds.OpenPicture(128), 129);
            ExpectInt("open picture: an already open sack stays 129", UWObjectIds.OpenPicture(129), 129);
            ExpectInt("open picture: the gold coffer (138) opens to 139", UWObjectIds.OpenPicture(138), 139);
            ExpectInt("open picture: urn, quiver and bowl show themselves",
                UWObjectIds.OpenPicture(140) + UWObjectIds.OpenPicture(141) + UWObjectIds.OpenPicture(142), 140 + 141 + 142);
            ExpectBool("open picture: no container, no picture",
                UWObjectAppearance.OpenContainerPicture(null, new UWObject(128)) == null
                && UWObjectAppearance.OpenContainerPicture(null, null) == null, true);

            // Without a player there is no capacity: the classic circle showed 0 then.
            ExpectInt("weight left: no player shows 0", UWInventoryWeight.RemainingStones(0, 30), 0);
            ExpectInt("weight left: 12.0 stones show 12", UWInventoryWeight.RemainingStones(0, -120), 12);

            // The body slot of a spot (UWClickRules.BodySlotOf): by where the spot
            // lies, the screen's left being the character's right.
            ExpectBodySlot("body slot: helmet", UWClickRules.InventorySpot.Helmet, UWArmorItemMap.BodySlot.Helmet);
            ExpectBodySlot("body slot: chest", UWClickRules.InventorySpot.Chest, UWArmorItemMap.BodySlot.Chest);
            ExpectBodySlot("body slot: gloves", UWClickRules.InventorySpot.Gloves, UWArmorItemMap.BodySlot.Gloves);
            ExpectBodySlot("body slot: legs", UWClickRules.InventorySpot.Legs, UWArmorItemMap.BodySlot.Legs);
            ExpectBodySlot("body slot: boots", UWClickRules.InventorySpot.Boots, UWArmorItemMap.BodySlot.Boots);
            ExpectBodySlot("body slot: the left shoulder is the right off hand", UWClickRules.InventorySpot.ShoulderLeft,
                UWArmorItemMap.BodySlot.RightOffHandSlot);
            ExpectBodySlot("body slot: the right shoulder is the left off hand", UWClickRules.InventorySpot.ShoulderRight,
                UWArmorItemMap.BodySlot.LeftOffHandSlot);
            ExpectBodySlot("body slot: the left hand spot is the right hand", UWClickRules.InventorySpot.HandLeft,
                UWArmorItemMap.BodySlot.RightHandSlot);
            ExpectBodySlot("body slot: the right hand spot is the left hand", UWClickRules.InventorySpot.HandRight,
                UWArmorItemMap.BodySlot.LeftHandSlot);
            ExpectBodySlot("body slot: the left ring spot is the right ring", UWClickRules.InventorySpot.RingLeft,
                UWArmorItemMap.BodySlot.RightRing);
            ExpectBodySlot("body slot: the right ring spot is the left ring", UWClickRules.InventorySpot.RingRight,
                UWArmorItemMap.BodySlot.LeftRing);
            ExpectBool("body slot: none, the backpack, the container icon and the arrows have none",
                UWClickRules.BodySlotOf(UWClickRules.InventorySpot.None).HasValue
                || UWClickRules.BodySlotOf(UWClickRules.InventorySpot.Backpack0).HasValue
                || UWClickRules.BodySlotOf(UWClickRules.InventorySpot.Backpack7).HasValue
                || UWClickRules.BodySlotOf(UWClickRules.InventorySpot.ContainerIcon).HasValue
                || UWClickRules.BodySlotOf(UWClickRules.InventorySpot.ScrollLeft).HasValue
                || UWClickRules.BodySlotOf(UWClickRules.InventorySpot.ScrollRight).HasValue, false);
            ExpectBool("body slot: a point on the helmet (277, row 15) is the helmet slot",
                UWClickRules.BodySlotOf(UWClickRules.InventorySpotAt(277, 199 - 15)) == UWArmorItemMap.BodySlot.Helmet, true);

            // The ordinal of the original's stats page, as UWHudPanel and UWModernStatsPage wrote it.
            Check.Str("ordinal: 1ST 2ND 3RD 4TH",
                UWCharacterText.Ordinal(1) + " " + UWCharacterText.Ordinal(2) + " " + UWCharacterText.Ordinal(3) + " "
                + UWCharacterText.Ordinal(4), "1ST 2ND 3RD 4TH");
            Check.Str("ordinal: 11TH 12TH 13TH take TH",
                UWCharacterText.Ordinal(11) + " " + UWCharacterText.Ordinal(12) + " " + UWCharacterText.Ordinal(13), "11TH 12TH 13TH");
            Check.Str("ordinal: 16TH, the highest level", UWCharacterText.Ordinal(16), "16TH");
            Check.Str("ordinal: 21ST 22ND 23RD 101ST 111TH",
                UWCharacterText.Ordinal(21) + " " + UWCharacterText.Ordinal(22) + " " + UWCharacterText.Ordinal(23) + " "
                + UWCharacterText.Ordinal(101) + " " + UWCharacterText.Ordinal(111), "21ST 22ND 23RD 101ST 111TH");
            Check.Str("title case: as the help window wrote it", UWCharacterText.TitleCase(" FIGHTER\n"), "Fighter");
            Check.Str("title case: null is empty", UWCharacterText.TitleCase(null), string.Empty);
            ExpectInt("skill list: Attack, Defense and eighteen skills", UWCharacterText.SkillEntryCount, 20);
            Check.Str("names: no strings, the fallback", UWGameTexts.None.ClassName(0, "x") + UWGameTexts.None.SkillName(0, "y")
                + UWGameTexts.None.ClassName(-1), "xy");
        }

        private static void ExpectBodySlot(string name, UWClickRules.InventorySpot spot, UWArmorItemMap.BodySlot slot)
        {
            UWArmorItemMap.BodySlot? foundSlot = UWClickRules.BodySlotOf(spot);

            ExpectBool(name, foundSlot.HasValue && foundSlot.Value == slot, true);
        }

        private static void CheckUiHelpersData(DataImport data)
        {
            Check.Group("Interface helpers with the game's data (cleanup step 5.6)");

            UWTextures textures = data.GameData.Textures;

            // The picture the classic frame showed above the open container: OBJECTS.GR at the
            // open variant - the modern original page shows it too since B29.
            ExpectBool("open picture: a sack shows OBJECTS.GR 129",
                UWObjectAppearance.OpenContainerPicture(textures, new UWObject(128))
                == textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, 129), true);
            ExpectBool("open picture: a bowl shows its own picture 142",
                UWObjectAppearance.OpenContainerPicture(textures, new UWObject(142))
                == textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, 142), true);
            ExpectBool("open picture: the open sack's picture is not the closed one",
                UWObjectAppearance.OpenContainerPicture(textures, new UWObject(128))
                != textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS, 128), true);

            // The remaining weight, as the classic circle, the modern page, the help window and CanCarry compute it: capacity
            // minus load; the circle in whole stones, never below 0. The template PLAYER.DAT carries no capacity, so a copy with
            // 420 tenth-stones (strength 21) stands in, as in CheckInventoryModel - the loaded data is not touched.
            if (data.Session.PlayerState.Record.FileUw1 != null)
            {
                UWPlayerRecordUw1 player = UWPlayerRecordUw1.FromPlain(data.Session.PlayerState.Record.FileUw1.ToPlain());

                UWBinary.Write16(player.Record, UWPlayerRecordLayout.MaxWeight, 420);

                int max = player.MaxWeight;

                ExpectInt("weight left: the stand-in carries 42 stones", max, 420);

                ExpectInt("weight left: 7.9 stones left show as 7",
                    UWInventoryWeight.RemainingStones(max, max - 79), 7);
                ExpectInt("weight left: exactly full shows 0", UWInventoryWeight.RemainingStones(max, max), 0);
                ExpectInt("weight left: overloaded shows 0, not a negative number",
                    UWInventoryWeight.RemainingStones(max, max + 15), 0);
            }

            // The class and skill words: every page trimmed them with Trim() (spaces too), character
            // creation and the shrine only of CR/LF (UWGameTexts.Block). Pinned that no word carries a
            // space at either end and none is empty, so routing all of them through
            // UWGameTexts changes no shown word.
            UWStrings strings = data.GameData.Strings;
            UWGameTexts texts = data.GameData.Texts;
            bool classesClean = true;
            bool skillsClean = true;

            for (int playerClass = 0; playerClass < UWCharacterGeneration.ClassCount; playerClass++)
            {
                string raw = strings.Line(UWGameTexts.CharacterWordsBlock, UWStringIds.ClassNameBase + playerClass);

                classesClean &= raw.Length > 0 && raw == raw.Trim() && texts.ClassName(playerClass) == raw;
            }

            for (int entry = 0; entry < UWCharacterText.SkillEntryCount; entry++)
            {
                string raw = strings.Line(UWGameTexts.CharacterWordsBlock, UWStringIds.SkillNameBase + entry);

                skillsClean &= raw.Length > 0 && raw == raw.Trim() && texts.SkillName(entry) == raw;
            }

            ExpectBool("names: the eight class words are set and need no trimming", classesClean, true);
            ExpectBool("names: the twenty skill words are set and need no trimming", skillsClean, true);
            Check.Str("names: class 0 upper-cased for the original's page", texts.ClassName(0).ToUpper(), "FIGHTER");
            Check.Str("names: skill entries 0, 1 and 2 in title case",
                UWCharacterText.TitleCase(texts.SkillName(0)) + " "
                + UWCharacterText.TitleCase(texts.SkillName(1)) + " "
                + UWCharacterText.TitleCase(texts.SkillName(2)), "Attack Defense Unarmed");
            Check.Str("names: the last skill entry is swimming",
                UWCharacterText.TitleCase(texts.SkillName(UWCharacterText.SkillEntryCount - 1)), "Swimming");
        }
    }
}
