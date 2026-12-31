using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// UWObject's stack, UWText and UWItemMessages: the one stack definition
        /// against the original's reading (is_quant and not the 0x200 bit; a 0 stays 0 in the
        /// raw count; the enchanted flag plays no part), the safe lookups, and the sentences
        /// built around a name. The last pass counts the enchanted is_quant objects below 512
        /// in the shipped levels - the only objects on which an enchanted test and the
        /// original's threshold would differ.
        /// </summary>
        private void CheckStackRules(DataImport data)
        {
            Check.Group("Stack rules (UWObject)");

            UWObject pile = new UWObject(0x10) { HasQuantity = true, Quantity = 7 };
            UWObject single = new UWObject(0x10) { HasQuantity = true, Quantity = 1 };
            UWObject zero = new UWObject(0x10) { HasQuantity = true, Quantity = 0 };
            UWObject linked = new UWObject(0x80) { HasQuantity = false, Quantity = 300 };
            UWObject special = new UWObject(0x20) { HasQuantity = true, Quantity = 719, IsEnchanted = true };
            UWObject enchantedPile = new UWObject(0x10) { HasQuantity = true, Quantity = 3, IsEnchanted = true };

            ExpectInt("stack: a pile of seven counts seven", pile.StackCount, 7);
            ExpectInt("stack: a single piece counts one", single.StackCount, 1);
            ExpectInt("stack: a field of 0 stays 0 in the raw count (chkTenacious, the barter value)", zero.StackCount, 0);
            ExpectInt("stack: ... and is one piece where a number is shown", zero.PieceCount, 1);
            ExpectInt("stack: a link is one piece", linked.StackCount, 1);
            ExpectInt("stack: a special property (719, the enchanted cap of SAVE4) is one piece", special.StackCount, 1);
            ExpectBool("stack: ... and is not stackable", special.IsStackable, false);
            ExpectBool("stack: ... but has a special property", special.HasSpecialProperty, true);
            ExpectBool("stack: the enchanted flag alone does not stop a count (USEITEMS.C tests only 0x200)",
                enchantedPile.IsStackable, true);
            ExpectInt("stack: ... so an enchanted pile of three counts three", enchantedPile.StackCount, 3);
            ExpectBool("stack: a pile is a stack", pile.IsStack, true);
            ExpectBool("stack: a single piece is not", single.IsStack, false);
            ExpectBool("stack: a special property is not", special.IsStack, false);

            ExpectBool("take one: off a pile of seven", pile.TryTakeOne(), true);
            ExpectInt("take one: ... leaves six", pile.Quantity, 6);
            ExpectBool("take one: a single piece goes whole (invRemoveObject)", single.TryTakeOne(), false);
            ExpectInt("take one: ... and is untouched", single.Quantity, 1);
            ExpectBool("take one: a special property goes whole, its spell untouched", special.TryTakeOne(), false);
            ExpectInt("take one: ... 719 stays", special.Quantity, 719);
            ExpectInt("stack: the cap is 511, the port's deliberate deviation", UWObject.MaxStackCount, 511);

            Check.Group("Compass needle: the view's heading byte (UWHeadings)");

            ExpectInt("compass: 11.2 degrees truncates to byte 7 (still north)", UWHeadings.DegreesToHeadingByte(11.2f), 7);
            ExpectInt("compass: 11.3 degrees is byte 8 (the next step)", UWHeadings.DegreesToHeadingByte(11.3f), 8);

            Check.Group("Safe string lookups (UWText)");

            Check.Str("text: a missing block gives the fallback", data.GameData.Texts.Block(999, 0, "none"), "none");
            Check.Str("text: a missing entry gives the fallback", data.GameData.Texts.General(1000000, "none"), "none");
            Check.Str("text: no data gives the fallback", UWGameTexts.None.ObjectName(1, false, false, "item"), "item");
            ExpectBool("text: a general message is trimmed of CR/LF", data.GameData.Texts.General(96).TrimEnd('\r', '\n') == data.GameData.Texts.General(96)
                && data.GameData.Texts.General(96).Length > 0, true);

            int poleId = -1;
            int badNames = 0;
            int named = 0;

            for (int id = 0; id < 464; id++)
            {
                string raw = data.GameData.Texts.RawObjectName(id, null);

                if (raw == null)
                    continue;

                named++;

                if (raw == "a_pole")
                    poleId = id;

                string name = data.GameData.Texts.ObjectName(id);
                string plural = data.GameData.Texts.ObjectName(id, true);
                string withArticle = data.GameData.Texts.ObjectName(id, false, true);

                if (name.Length == 0 || name.IndexOf('_') >= 0 || name.IndexOf('&') >= 0
                    || plural.IndexOf('&') >= 0 || withArticle.IndexOf('_') >= 0 || !withArticle.EndsWith(name))
                    badNames++;
            }

            if (badNames == 0)
                Pass("text: every object name resolves its & and _", named + " names");
            else
                Fail("text: every object name resolves its & and _", badNames + " of " + named + " do not");

            if (poleId >= 0)
            {
                Check.Str("text: the pole's bare name", data.GameData.Texts.ObjectName(poleId), "pole");
                Check.Str("text: ... with its article", data.GameData.Texts.ObjectName(poleId, false, true), "a pole");
                Check.Str("messages: the pole's refusal is the original's string 0x9E (ours 159)",
                    data.GameData.Texts.Items.CannotBeUsedOnThat(poleId), data.GameData.Texts.General(159));
            }
            else
                Fail("text: the pole's bare name", "no a_pole in block 4");

            Check.Group("SpecialLook lines (UWItemDescriptions.SpecialLookLine)");

            UWObject key = new UWObject(0x100) { Owner = 1 };
            UWObject pick = new UWObject(0x101);
            UWObject skull = new UWObject(0xC2) { Owner = 7 };
            UWObject bonePile = new UWObject(0xC6) { Owner = 0x3F };
            UWObject nobody = new UWObject(0xC4) { Owner = 0x28 };

            Check.Str("look: a key with lock 1 says block 5 line 0x64 + 1 (KeyLook)",
                Session.ItemDescriptions.SpecialLookLine(key), data.GameData.Texts.Block(5, 0x64 + 1 + 1));
            ExpectBool("look: a key without a line of its own says nothing",
                Session.ItemDescriptions.SpecialLookLine(pick) == null, true);
            Check.Str("look: a skull of creature 0x47 (BonesLook, 0x16)",
                Session.ItemDescriptions.SpecialLookLine(skull),
                data.GameData.Texts.General(0x16 + 1) + data.GameData.Texts.ObjectName(0x47, false, true) + ".");
            Check.Str("look: a pile of an adventurer's bones (0x17, the literal)",
                Session.ItemDescriptions.SpecialLookLine(bonePile), data.GameData.Texts.General(0x17 + 1) + "an adventurer.");
            ExpectBool("look: owner 0x28 says nothing",
                Session.ItemDescriptions.SpecialLookLine(nobody) == null, true);

            Check.Group("Item messages (UWItemMessages)");

            UWObject container = new UWObject(0x80);

            ExpectBool("messages: a fitting item gives no message",
                data.GameData.Texts.Items.ContainerRejection(UWContainerCapacity.ResultEnum.Fits, container) == null, true);
            ExpectBool("messages: the rune bag's message is a game string",
                data.GameData.Texts.Items.ContainerRejection(UWContainerCapacity.ResultEnum.RunesOnly, container).Length > 0, true);
            ExpectBool("messages: a too-full container without the container gives nothing",
                data.GameData.Texts.Items.ContainerRejection(UWContainerCapacity.ResultEnum.TooHeavy, null) == null, true);
            ExpectBool("messages: a too-full container names itself",
                data.GameData.Texts.Items.ContainerRejection(UWContainerCapacity.ResultEnum.TooHeavy, container)
                    == "The " + data.GameData.Texts.ObjectName(0x80) + " is too full.", true);
            Check.Str("messages: a missing name is \"item\", never empty",
                UWGameTexts.None.Items.IsTooFull(0x80), "The item is too full.");
            ExpectBool("messages: locked ends with the original's full stop (UseCont)",
                data.GameData.Texts.Items.IsLocked(0x80).EndsWith(" is locked."), true);

            // THE DATA: on which objects would the old enchanted test and the original's
            // threshold differ? Only the records a tile reaches count (the free records of
            // LEV.ARK carry junk); doors reuse the enchanted bit as a state bit and are never
            // counted; anything else enchanted with a count below 512 is reported.
            int differingCount = 0;
            List<string> differing = new List<string>();

            if (data.Session.World.Levels != null)
            {
                for (int levelIndex = 0; levelIndex < data.Session.World.Levels.Count; levelIndex++)
                {
                    UWLevel level = data.Session.World.Levels[levelIndex];

                    if (level == null || level.Masterlist == null || level.TileData == null)
                        continue;

                    HashSet<int> seen = new HashSet<int>();
                    Stack<int> toVisit = new Stack<int>();

                    foreach (UWTile tile in level.TileData)
                        if (tile != null && tile.FirstObjectIndex != 0)
                            toVisit.Push(tile.FirstObjectIndex);

                    while (toVisit.Count > 0)
                    {
                        int at = toVisit.Pop();

                        if (at <= 0 || at >= level.Masterlist.Count || !seen.Add(at))
                            continue;

                        UWObject obj = level.Masterlist[at];

                        if (obj == null)
                            continue;

                        if (obj.Link != 0)
                            toVisit.Push(obj.Link);

                        if (!obj.HasQuantity && obj.Quantity != 0)
                            toVisit.Push(obj.Quantity);

                        if (obj.IsEnchanted && obj.IsStackable
                            && obj.GetCategory() != UWObject.ObjectCategoryEnum.Doors)
                        {
                            differingCount++;

                            if (differing.Count < 12)
                                differing.Add(string.Format("level {0} 0x{1:X3} {2} x{3}", levelIndex + 1, obj.ID,
                                    data.GameData.Texts.ObjectName(obj.ID), obj.Quantity));
                        }
                    }
                }
            }

            Pass("stack: enchanted is_quant objects below 512 reachable from a tile (doors aside)",
                differingCount + (differingCount > 0 ? ": " + string.Join(", ", differing) : string.Empty));
        }

        /// <summary>
        /// WHO MINDS A THEFT (UWCritterRules.MindsTheft, AngerNPCByIllegalAction_ovr104_C37) and
        /// what becomes of the owner (ovr104_E4C) - the cases of the disassembly, and the three
        /// messages by attitude from the game's own strings.
        /// </summary>
        private static void CheckTheft(DataImport data)
        {
            Check.Group("Theft");

            ExpectBool("theft: a goblin minds the goblins' chest",
                UWCritterRules.MindsTheft(6, 6, false, 0), true);
            ExpectBool("theft: another race does not",
                UWCritterRules.MindsTheft(6, 7, false, 0), false);
            ExpectBool("theft: a locked goblin does not, without bit 5",
                UWCritterRules.MindsTheft(6, 6, true, 0), false);
            ExpectBool("theft: with bit 5 it does",
                UWCritterRules.MindsTheft(0x26, 6, true, 0), true);
            ExpectBool("theft: bit 5 still takes the unlocked ones",
                UWCritterRules.MindsTheft(0x26, 6, false, 0), true);
            ExpectBool("theft: owner 0x20 exactly, only the locked",
                UWCritterRules.MindsTheft(0x20, 0, false, 0), false);
            ExpectBool("theft: owner 0x20 exactly, a locked one of race 0",
                UWCritterRules.MindsTheft(0x20, 0, true, 0), true);
            ExpectBool("theft: the knights mind it while you are none",
                UWCritterRules.MindsTheft(0x0D, 0x0D, false, 2), true);
            ExpectBool("theft: and not once you are one",
                UWCritterRules.MindsTheft(0x0D, 0x0D, false, 3), false);
            ExpectBool("theft: no owner, nobody",
                UWCritterRules.MindsTheft(0, 0, false, 0), false);

            // The area: seven back and eight forward, the far end included (RunCodeOnObjectsInArea).
            ExpectInt("theft: the area reaches seven tiles back", UWCritterRules.TheftAreaBack, 7);
            ExpectInt("theft: and eight forward", UWCritterRules.TheftAreaForward, 8);

            ExpectInt("theft: goodwill drops by one", UWCritterRules.LowerAttitudeForTheft(2), 1);
            ExpectInt("theft: and not below hostile", UWCritterRules.LowerAttitudeForTheft(0), 0);

            ExpectBool("theft: the owner goes up to 0x1B",
                UWCritterRules.ClearsOwnerAfterTheft(0x1B), true);
            ExpectBool("theft: and stays from 0x1C",
                UWCritterRules.ClearsOwnerAfterTheft(0x1C), false);
            // Where and how far a creature looks (AngerNPCByIllegalAction_ovr104_C37): at the item's
            // zpos + height + 12, and the eighths divided by 8 before squaring.
            ExpectInt("theft: sight height of a fish on floor 12", UWCritterRules.GetTheftSightZ(96, 4), 112);
            ExpectBool("theft: seven tiles away in range 7", UWCritterRules.IsWithinTheftSight(56, 0, 7), true);
            ExpectBool("theft: 63 eighths still count as seven tiles", UWCritterRules.IsWithinTheftSight(63, 0, 7), true);
            ExpectBool("theft: eight tiles away out of range 7", UWCritterRules.IsWithinTheftSight(-64, 0, 7), false);
            ExpectBool("theft: five and five is beyond seven", UWCritterRules.IsWithinTheftSight(40, 40, 7), false);

            ExpectBool("theft: the limit looks at the race bits only",
                UWCritterRules.ClearsOwnerAfterTheft(0x3B), true);

            string[] expected = { "angered", "annoyed", "notes" };

            for (int attitude = 0; attitude < expected.Length; attitude++)
            {
                string text = data.GameData.GetGeneralMessage(UWCritterRules.TheftMessageBase + attitude) ?? string.Empty;

                ExpectBool("theft: attitude " + attitude + " says \"" + text.Trim() + "\"",
                    text.Contains(expected[attitude]), true);
            }
        }
    }
}
