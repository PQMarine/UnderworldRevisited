using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The look texts against the original's LookAt,
    /// do_of and CritterLook (UnderworldExhumed obj/LOOK.C) - the charges of the charged form
    /// only, the creature whose name is in lower case, the owner's "belonging to".
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckLook(DataImport data)
        {
            Check.Group("Look texts (UWItemDescriptions, LookAt and CritterLook)");

            CheckLookCharges(data);
            CheckLookCreatures(data);
            CheckLookOwner(data);
            CheckLookBooks(data);
            CheckLookStack(data);
            CheckLookSaysNothing(data);
            CheckLookRunes();
        }

        /// <summary>A rune of the bag is looked at as the runestone it stands for: the sentence of one at full quality.</summary>
        private void CheckLookRunes()
        {
            List<string> other = new List<string>();

            for (int rune = 0; rune < UWPlayerFile.RuneCount; rune++)
            {
                string bag = Session.ItemDescriptions.DescribeRune(rune);
                UWObject stone = new UWObject((ushort)(UWPlayerFile.FirstRuneObjectId + rune)) { Quality = UWObjectIds.MaxQuality };

                if (bag != Session.ItemDescriptions.DescribeItem(stone, 0, UWLoreCheck.ResultUnknown))
                    other.Add(rune + " " + bag);
            }

            Check.Str("look: the bag's runes say what their stones say", string.Join("; ", other), string.Empty);
            Check.Str("look: the first rune", Session.ItemDescriptions.DescribeRune(0), "You see an An stone.");
        }

        /// <summary>RectLook prints nothing for a decal without the lookable bit outside its classes 4, 5, 6, 14 and 15: the
        /// force field 0x16D (UW2 level 69: it must not say "You see ."). The decals 0x160-0x16F that say
        /// nothing, by this game's COMOBJ.</summary>
        private static void CheckLookSaysNothing(DataImport data)
        {
            List<string> silent = new List<string>();

            for (int id = 0x160; id < 0x170; id++)
                if (data.Session.ItemDescriptions.LookSaysNothing(new UWObject((ushort)id)))
                    silent.Add(id.ToString("X"));

            Check.Str("look: the decals whose look says nothing (RectLook, the force field)", string.Join(" ", silent), "16D");
        }

        /// <summary>A stack keeps its quality word between the count and the plural (LookAt;
        /// "5 day old ears of corn").</summary>
        private void CheckLookStack(DataImport data)
        {
            UWObject corn = new UWObject(0xB4) { HasQuantity = true, Quantity = 5, Quality = 40 };
            UWObject one = new UWObject(0xB4) { HasQuantity = true, Quantity = 1, Quality = 40 };
            string stack = Session.ItemDescriptions.DescribeItem(corn, 0, UWLoreCheck.ResultNamed) ?? string.Empty;
            string oneDescription = Session.ItemDescriptions.DescribeItem(one, 0, UWLoreCheck.ResultNamed) ?? string.Empty;
            string word = Session.ItemDescriptions.GetItemConditionWord(corn);

            ExpectBool("look: a stack shows its quality word (\"" + stack + "\")",
                !string.IsNullOrEmpty(word) && stack.StartsWith("You see 5 " + word + " "), true);
            ExpectBool("look: ... and a single piece keeps it too (\"" + oneDescription + "\")",
                oneDescription.Contains(word), true);
        }

        /// <summary>checkSpell with how 0: a thing in the world with a charged spell casts it
        /// and spends a charge; a wand the player touches does not; the uncharged form does not.
        /// The shipped sceptre (level 5, 59/54) carries Ally, which does nothing with a thing as
        /// the caster.</summary>
        private void CheckWorldObjectSpell(DataImport data)
        {
            Check.Group("World objects with a charged spell (UWItemSpellRules.TryCastFromWorldObject)");

            List<UWObject> master;
            UWObject sceptre = ThingWithSpell(0xAA, 0x4, 0x25, 5, out master);

            ExpectBool("thing spell: the sceptre casts", Session.ItemSpellRules.TryCastFromWorldObject(sceptre, true,
                out int major, out int minor), true);
            ExpectInt("thing spell: ... rune spell 37's class", major, Session.RunicMagic.AllSpells[0x25].MajorClass);
            ExpectBool("thing spell: ... which does nothing with a thing as the caster (Ally)",
                UWTrapRules.SpellTrapCastsFor(major, false, false), false);
            ExpectInt("thing spell: ... and spends a charge, 5 to 4", master[1].Quality, 4);

            UWObject wand = ThingWithSpell(0x98, 0x4, 0x25, 5, out master);

            ExpectBool("thing spell: a wand the player touches casts nothing",
                Session.ItemSpellRules.TryCastFromWorldObject(wand, true, out major, out minor), false);
            ExpectInt("thing spell: ... and keeps its charges", master[1].Quality, 5);
            ExpectBool("thing spell: ... another user would cast",
                Session.ItemSpellRules.TryCastFromWorldObject(wand, false, out major, out minor), true);

            UWObject plain = ThingWithSpell(0xAA, 0x0, 0x25, 5, out master);

            ExpectBool("thing spell: the uncharged form casts nothing",
                Session.ItemSpellRules.TryCastFromWorldObject(plain, true, out major, out minor), false);

            UWObject classItem = ThingWithSpell(0xAA, 0x4, 0x45, 3, out master);

            ExpectBool("thing spell: an item class spell (link 0x45) casts", Session.ItemSpellRules.TryCastFromWorldObject(classItem,
                true, out major, out minor) && major == 13 && minor == 5, true);
        }

        /// <summary>A thing whose chain holds one spell object with these flags, link and quality.</summary>
        private static UWObject ThingWithSpell(int id, int flags, int link, int charges, out List<UWObject> master)
        {
            UWObject obj = new UWObject((ushort)id) { Quantity = 1 };
            UWObject spell = new UWObject((ushort)UWEnchantment.SpellObjectId)
            {
                Flags = (ushort)flags,
                Quantity = (ushort)link,
                Quality = (ushort)charges
            };

            master = new List<UWObject> { new UWObject(0), spell };
            obj.ResolveContents(master);

            return obj;
        }

        /// <summary>UseBook and BookLook: ID_FLAG10 plays cutscene 0x100 + the text number (the map
        /// piece, level 7 24/62, text 8: CS410), a text number from 0x100 on reads without "You
        /// read the" (the recipe).</summary>
        private void CheckLookBooks(DataImport data)
        {
            UWObject piece = new UWObject(0x138) { HasQuantity = true, Quantity = 0x208, Flags = 0x2 };
            UWObject plain = new UWObject(0x138) { HasQuantity = true, Quantity = 0x208 };
            UWObject recipe = new UWObject(0x13E) { HasQuantity = true, Quantity = 0x301 };

            ExpectInt("book: the map piece plays cutscene 0x108", UWObjectMechanics.GetBookCutscene(piece), 0x108);
            Check.Str("book: ... from CS410.N01", UWCutscene.FileName(UWObjectMechanics.GetBookCutscene(piece), 1), "CS410.N01");
            ExpectInt("book: the same scroll without the flag plays none", UWObjectMechanics.GetBookCutscene(plain), -1);
            ExpectBool("book: ... and reads with the header", UWObjectMechanics.ReadsWithHeader(plain), true);
            ExpectBool("book: the recipe reads without it", UWObjectMechanics.ReadsWithHeader(recipe), false);
            ExpectBool("book: ... and stays the recipe", Session.StewRules.IsRecipe(recipe), true);
            recipe.Flags = 0x2;
            ExpectBool("book: a flagged recipe plays its cutscene instead", Session.StewRules.IsRecipe(recipe), false);
            Check.Str("cutscene: the intro is CS000.N01", UWCutscene.FileName(0, 1), "CS000.N01");

            // The one flagged scroll UW1 places: level 7 (index 6), 24/62, text 8. The list
            // holds four more flagged readables in free slots (tile 0/0), never placed.
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 6 ? data.Session.World.Levels[6] : null;
            int text = -1;

            if (level != null && level.Masterlist != null)
            {
                foreach (UWObject obj in level.Masterlist)
                {
                    if (obj != null && obj.TileX == 24 && obj.TileY == 62
                        && obj.GetCategory() == UWObject.ObjectCategoryEnum.BooksAndScrolls
                        && UWObjectMechanics.GetBookCutscene(obj) >= 0)
                        text = UWObjectMechanics.GetBookTextNumber(obj);
                }
            }

            ExpectInt("book: the flagged scroll on level 7 at 24/62 has text 8", text, 8);
        }

        private const int LookWandId = 0x98;

        /// <summary>do_of: " with N full charges" only when the chained spell object carries
        /// ID_FLAG11 (Flags bit 2), never for a curse (major 9).</summary>
        private void CheckLookCharges(DataImport data)
        {
            ExpectBool("charges: the charged form shows its charges",
                DescribeWand(data, 0x4, 0x05, 5).Contains("with 5 full charges"), true);
            ExpectBool("charges: the plain form shows none (ID_FLAG11 clear)",
                DescribeWand(data, 0x0, 0x25, 5).Contains("charge"), false);
            ExpectBool("charges: a curse shows none",
                DescribeWand(data, 0x0, 0x90, 5).Contains("charge"), false);
            ExpectBool("charges: ... and reads cursed",
                DescribeWand(data, 0x0, 0x90, 5).Contains("cursed"), true);
        }

        /// <summary>A wand whose chain holds one spell object with these flags, value and quality,
        /// looked at with the full Lore result.</summary>
        private string DescribeWand(DataImport data, int flags, int value, int charges)
        {
            UWObject wand = new UWObject(LookWandId) { Quantity = 1 };
            UWObject spell = new UWObject((ushort)UWEnchantment.SpellObjectId)
            {
                Flags = (ushort)flags,
                Quantity = (ushort)value,
                Quality = (ushort)charges
            };
            List<UWObject> list = new List<UWObject> { new UWObject(0), spell };

            wand.ResolveContents(list);

            return Session.ItemDescriptions.DescribeItem(wand, 0, UWLoreCheck.ResultNamed) ?? string.Empty;
        }

        /// <summary>CritterLook: a lower-case name replaces the kind, an upper-case one follows it
        /// with "named"; from whoami 0xF0 (but 0xFF) no attitude word.</summary>
        private void CheckLookCreatures(DataImport data)
        {
            int lower = FindWhoami(data, "head bandit");
            int upper = -1;

            for (int who = 1; who < 0xF0 && upper < 0; who++)
            {
                string name = PartnerName(data, who);

                if (name.Length > 1 && name[0] >= 'A' && name[0] <= 'Z' && name.IndexOf('_') < 0)
                    upper = who;
            }

            ExpectBool("creature: block 7 holds the head bandit and an upper-case name", lower > 0 && upper > 0, true);

            if (lower <= 0 || upper <= 0)
                return;

            string upperName = PartnerName(data, upper);

            Check.Str("creature: a lower-case name replaces the kind",
                Session.ItemDescriptions.DescribeCreature(Creature(lower, 0), "an_outcast"), "You see a hostile head bandit.");
            Check.Str("creature: an upper-case name follows the kind",
                Session.ItemDescriptions.DescribeCreature(Creature(upper, 2), "an_outcast"),
                "You see a mellow outcast named " + upperName + ".");
            Check.Str("creature: no name, the kind after the attitude",
                Session.ItemDescriptions.DescribeCreature(Creature(0, 3), "a_mountainman&mountainmen"),
                "You see a friendly mountainman.");
            // A whoami from 0xF0 with a kind (latent): no attitude word; the lower-case name
            // "a_bolt of lightning" replaces the kind and loses its article (fix_name_string with
            // article 0, as the kind is there).
            Check.Str("creature: whoami 0xF0 is the bolt of lightning", PartnerName(data, 0xF0), "a_bolt of lightning");
            Check.Str("creature: from whoami 0xF0 no attitude word, the lower-case name without article",
                Session.ItemDescriptions.DescribeCreature(Creature(0xF0, 0), "an_outcast"), "You see bolt of lightning.");
            Check.Str("creature: without a kind the name stands alone",
                Session.ItemDescriptions.DescribeCreature(Creature(upper, 0), ""), "You see " + upperName + ".");
            ExpectBool("creature: neither kind nor name gives nothing",
                Session.ItemDescriptions.DescribeCreature(Creature(0, 0), "") == null, true);
        }

        private static UWNpc Creature(int who, int attitude)
        {
            return new UWNpc(0x40) { WhoAmI = (byte)who, Attitude = (byte)attitude };
        }

        private static string PartnerName(DataImport data, int who)
        {
            return data.GameData.Texts.Block(UWConversations.PartnerNameStringBlock, UWConversations.GetPartnerNameIndex(who)).Trim();
        }

        private static int FindWhoami(DataImport data, string name)
        {
            for (int who = 1; who < 0x100; who++)
            {
                if (PartnerName(data, who) == name)
                    return who;
            }

            return -1;
        }

        /// <summary>LookAt: "belonging to" for an owner field above 0 whose race is at most 0x1B -
        /// 0x20 is "a denizen of the area" (race 0), race 28 is not named.</summary>
        private void CheckLookOwner(DataImport data)
        {
            int ownable = -1;

            for (int id = 0; id < 0x100 && ownable < 0; id++)
            {
                if (data.GameData.CommonObjectProperties != null
                    && data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry) && entry.CanHaveOwner)
                    ownable = id;
            }

            ExpectBool("owner: COMOBJ has an ownable item", ownable >= 0, true);

            if (ownable < 0)
                return;

            string denizen = data.GameData.Texts.General(UWItemDescriptions.FirstOwnerNameMessage);

            Check.Str("owner: 0x20 belongs to race 0", Session.ItemDescriptions.DescribeOwner(
                new UWObject((ushort)ownable) { Owner = 0x20 }), " belonging to" + denizen);
            ExpectBool("owner: ... a denizen of the area", denizen.Contains("denizen"), true);
            Check.Str("owner: race 0x1B is named", Session.ItemDescriptions.DescribeOwner(
                new UWObject((ushort)ownable) { Owner = 0x1B }),
                " belonging to" + data.GameData.Texts.General(UWItemDescriptions.FirstOwnerNameMessage + 0x1B));
            Check.Str("owner: race 28 is not", Session.ItemDescriptions.DescribeOwner(
                new UWObject((ushort)ownable) { Owner = 28 }), string.Empty);
            Check.Str("owner: 0 is nobody", Session.ItemDescriptions.DescribeOwner(
                new UWObject((ushort)ownable) { Owner = 0 }), string.Empty);
        }
    }
}
