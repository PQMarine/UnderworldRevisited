#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// The look messages: an item with condition word, quantity, enchantment and owner, a
    /// creature with its attitude and name, the condition of a door. Engine-free.
    /// </summary>
    public sealed class UWItemDescriptions
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ItemDescriptions).</summary>
        public UWItemDescriptions(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>String block 1, our numbering: the owner names follow from here ("a green
        /// goblin" at 371 + 6). The names follow the CRIT.DAT general type (byte 9).</summary>
        public const int FirstOwnerNameMessage = 371;

        /// <summary>The owner field is masked with 0x1F as in the reference (bit 5 only steers
        /// whether passive members get angry).</summary>
        public const int OwnerRaceMask = 0x1F;

        /// <summary>The last race a look names, 0x1B (LookAt); 28, "a creature", is not.</summary>
        public const int LastOwnerValue = 0x1B;

        /// <summary>The owner field, word 3 bits 0-5: any bit set makes an owner (LookAt).</summary>
        private const int OwnerFieldMask = 0x3F;

        /// <summary>Block 5: 97 hostile, 98 upset, 99 mellow, 100 friendly. The reference computes
        /// 96 plus attitude, our block is shifted by one as with the object names (with 96
        /// an upset animal would be called "hostile" and a hostile one nothing at all).</summary>
        private const int AttitudeWordsIndex = 97;

        /// <summary>From this whoami on a creature's look shows no attitude word, except for
        /// NoAttitudeExceptWhoami (CritterLook: who &lt; 0xF0 or who == 0xFF) - the void creatures,
        /// the Slasher of Veils 248.</summary>
        private const int VoidCreatureWhoami = 240;

        /// <summary>The one whoami from 0xF0 on that keeps its attitude word (CritterLook).</summary>
        private const int NoAttitudeExceptWhoami = 0xFF;

        /// <summary>
        /// THE DETAIL LEVEL OF A LOOK DEPENDS ON WHERE THE ITEM IS. The original hands LookAt_ovr122_0
        /// a level from 1 to 3 and decides it by place:
        ///   in the world (Look_seg024_24DC_D20): always 1, no roll - an item on the floor never
        ///     shows "magical", an enchantment's name or a talisman's name;
        ///   in the inventory (seg024_24DC_109B, see UWLoreCheck): Lore against 10, plus one, kept in the item
        ///     (UWLoreCheck.Evaluate) - this value;
        ///   in the trade area (ovr095_683, see UWLoreCheck): the player's own side 1 + Lore against 15, the
        ///     partner's side 2 on a success against 20, else 1 - both rolled anew, kept nowhere.
        /// </summary>
        public const int DetailFromLoreCheck = -1;

        /// <summary>
        /// The look message for an item in the inventory or on the floor, with condition word,
        /// quantity and enchantment.
        ///
        /// An item in the backpack has no health the condition could hang on
        /// - it is stored in its own quality field from 0 to 63. Which
        /// group of six from string block 5 applies is given by the quality type from COMOBJ.DAT.
        ///
        /// Items without condition, such as a sack or a potion, have a type with empty
        /// words - then the message has none.
        /// </summary>
        /// <param name="objectList">The list that holds the item's linked objects (the spell
        /// of a wand): the save game's records or the level's master list.</param>
        public string? DescribeItem(UWObject item, int loreSkill,
            int detail = DetailFromLoreCheck)
        {
            if (_session.Data == null)
                return null;

            // HOW MUCH YOU SEE is decided by the Lore check (see UWLoreCheck): nothing at all,
            // only "magical", or the full name. The roll happens once per item.
            // A fixed detail level comes from the caller where the original rolls nothing or
            // keeps nothing (see DetailFromLoreCheck).
            int lore = detail >= 0
                ? System.Math.Max(UWLoreCheck.ResultUnknown, detail)
                : _session.LoreCheck.Evaluate(item, loreSkill, _session.Data.CommonObjectProperties);

            // Talismans carry their own name and neither article nor condition word - BUT ONLY
            // WITH THE FULL LORE RESULT (with little Lore the Ring of Humility is seen as an iron ring).
            // LookAt_ovr122_0 calls LookAtTalisman_ovr122_CC3 only for detail level 3; that one then prints
            // "You see" and block 1 0x105 + n for the objects of class 0x0A (COMOBJ byte 7 bits 1-4).
            // Otherwise the talisman is described like any other object.
            string? talisman = lore == UWLoreCheck.ResultNamed ? _session.Talismans.GetName(item.ID, _session.Data.Strings) : null;

            IUWGrammar grammar = _session.Texts.Grammar;

            if (!string.IsNullOrEmpty(talisman))
            {
                _session.QuestLog.Notes.Note(UWQuestNotes.KindEnum.Recognised, item.ID);

                return grammar.LookSentence(grammar.LiteralPhrase(talisman));
            }

            int count = item.PieceCount;

            UWEnchantment.Result enchantment = UWEnchantment.Get(item, _session.Data.Strings);

            // The name with its article, or the count and the plural; the condition word, "cursed"
            // and "magical" before it in the original's order (IUWGrammar.ItemPhrase).
            string name = grammar.ItemPhrase(_session.Texts.RawObjectName(item.ID), count, ConditionWords(item),
                lore == UWLoreCheck.ResultNamed && enchantment.IsCursed,
                lore == UWLoreCheck.ResultMagical && enchantment.HasCarrier);

            name += EnchantmentSuffix(enchantment, lore, grammar);

            // WHO OWNS IT is included: "a sword belonging to a knight". The field is
            // the same one theft depends on (see UWTheftRules.ThingGrabbed) - whoever takes it
            // upsets those named, and afterwards the addition is no longer shown.
            name += DescribeOwner(item);

            return grammar.LookSentence(name);
        }

        /// <summary>
        /// The words after the name (do_of, LOOK.C) at the full detail level: " of &lt;enchantment&gt;"
        /// and the charges. A curse comes BEFORE the name (the caller inserts it), an ordinary
        /// enchantment with "of" after it: "a cursed dagger" versus "a dagger of Very Great
        /// Damage". The original ends with "with N full charges" - without "remaining", and for a
        /// single charge in the singular: "with 1 full charge". The
        /// charges stay hidden as long as the spell does. Shared by the look and identify_inv;
        /// the words are the grammar's (IUWGrammar.EnchantmentPart).
        /// </summary>
        public static string EnchantmentSuffix(UWEnchantment.Result enchantment, int detail, IUWGrammar grammar)
        {
            if (detail != UWLoreCheck.ResultNamed)
                return string.Empty;

            return grammar.EnchantmentPart(enchantment.IsCursed ? null : enchantment.Name,
                enchantment.Charges);
        }

        /// <summary>
        /// THE NAME identify_inv HANDS A CONVERSATION (conv_inv_name, CONVERSE.C):
        /// no "You see", no condition word, no owner. A pile of more than one starts with its count
        /// and takes the plural; otherwise the article only when the script asks for it
        /// (article). At detail 2 an enchanted thing is "magical" (and "a magical ..." with the
        /// article), at detail 3 a cursed one "cursed" - before the article the name brings, as the
        /// original builds it ("cursed a crown") - and the enchantment's name and charges follow
        /// (EnchantmentSuffix). The detail is the one the conversation passes, no Lore roll.
        ///
        /// It is not the look sentence: no article and condition word always ("this longsword" in
        /// Shak's repair offer, not "this a fine longsword").
        /// </summary>
        public string IdentifyName(UWObject item, bool article, int detail)
        {
            if (_session.Data == null)
                return string.Empty;

            int count = item.StackCount;
            UWEnchantment.Result enchantment = UWEnchantment.Get(item, _session.Data.Strings);
            IUWGrammar grammar = _session.Texts.Grammar;

            // The count or the article, "magical" or "cursed", the name (IUWGrammar.IdentifyName).
            string name = grammar.IdentifyName(_session.Texts.RawObjectName(item.ID, null), count,
                detail == UWLoreCheck.ResultMagical && enchantment.HasCarrier,
                detail == UWLoreCheck.ResultNamed && enchantment.IsCursed, article);

            return name + EnchantmentSuffix(enchantment, detail, grammar);
        }

        /// <summary>" belonging to a green goblin", or empty for an item nobody owns.</summary>
        public string DescribeOwner(UWObject? item)
        {
            if (item == null || _session.Data == null)
                return string.Empty;

            UWCommonObjectProperties.Entry entry;

            if (!_session.Data.CommonObjectProperties.TryGet(item.ID, out entry)
                || !entry.CanHaveOwner)
                return string.Empty;

            // THE WHOLE FIELD ABOVE 0, ITS RACE AT MOST 0x1B: LookAt (UnderworldExhumed obj/LOOK.C)
            // tests "owner > 0 and (owner & 0x1F) <= 0x1B", so the owner 0x20 (race
            // 0 with bit 5) reads "belonging to a denizen of the area" and race 28 (0x1C, "a
            // creature") is never named - as the theft rule (UWCritterRules.ClearsOwnerAfterTheft).
            int race = item.Owner & OwnerRaceMask;

            if ((item.Owner & OwnerFieldMask) == 0 || race > _session.Game.Facts.Objects.LastOwnerRace)
                return string.Empty;

            return _session.Texts.Grammar.OwnerPart(_session.Texts.General(FirstOwnerNameMessage + race));
        }

        /// <summary>The decal class 0x160-0x16F (CLASS_DECAL).</summary>
        private const int DecalClass = 0x16;

        /// <summary>
        /// A LOOK THAT SAYS NOTHING (the force field 0x16D on UW2 level 69, drawn as a floating eye): LookAt (both games'
        /// obj/LOOK.C) prints the look sentence only for a COMOBJ-lookable thing; a
        /// decal without the bit goes to RectLook, which knows its classes 4 (bridge), 5 (gravestone), 6 (plaque), 14 and 15
        /// (the texture behind it) and prints nothing for any other - the force field, class 13, in both games. SpecialLook
        /// adds nothing for it either.
        /// </summary>
        public bool LookSaysNothing(UWObject obj)
        {
            if (obj == null || (obj.ID >> 4) != DecalClass || _session.Data == null
                || !_session.Data.CommonObjectProperties.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry)
                || entry.HasLookDescription)
                return false;

            switch (obj.ID & 0xF)
            {
                case 4:
                case 5:
                case 6:
                case 14:
                case 15:
                    return false;

                default:
                    return true;
            }
        }

        /// <summary>The highest texture description in our block 10 numbering; the floors are counted down from it.</summary>
        private const int LastTextureDescription = 511;

        /// <summary>From these flags on a bridge carries a floor texture of the level's map (UWObjectAppearance).</summary>
        private const int BridgeFloorFlags = 2;

        /// <summary>
        /// A BRIDGE NAMED AFTER ITS FLOOR: RectLook case 4 (both games' obj/LOOK.C) names a bridge with flags of 2 and up
        /// by its floor texture through look_nothing (UW2 0x1FE minus the map entry flags - 2, UW1 the same by its floor
        /// list) and says "You see a bridge." only below. The block 10 string in our numbering, -1 for the plain bridge.
        /// In the original the plate over the Wine of Compassion is "a marble floor" (UW1) and the plank
        /// in the shaft on UW2 level 49 "a trapdoor" (the second game's single
        /// T64.TR list marks every texture as a wall, so the floor test asks for a floor). The texture the bridge wears is that
        /// map entry (UWObjectAppearance.Apply); without a level's map it keeps its object picture and the plain name.
        /// </summary>
        public static int BridgeTextureDescription(UWObject bridge)
        {
            if (bridge.ID != UWObjectIds.Bridge || bridge.Flags < BridgeFloorFlags || bridge.Texture == null)
                return -1;

            UWTexture.TextureTypes type = bridge.Texture.TextureType;

            if (type != UWTexture.TextureTypes.FLOOR && type != UWTexture.TextureTypes.WALL)
                return -1;

            return LastTextureDescription - bridge.Texture.Index;
        }

        /// <summary>
        /// A BRIDGE DISGUISED AS ITS FLOOR (the plate over the Wine of Compassion, UW1 level 6 27/50,
        /// wears floor 12 on a square with floor 12): a bridge named after its floor (BridgeTextureDescription) whose texture is the
        /// floor of its own square. The modern crosshair names it as little as a floor or a closed secret door; the look still
        /// says "a marble floor", as in the original. A bridge in a texture of its own keeps its label (the second game's
        /// trapdoor, 167 on floor 188).
        /// </summary>
        public static bool BridgeLooksLikeItsFloor(UWObject bridge, UWLevel level)
        {
            if (level == null || BridgeTextureDescription(bridge) < 0)
                return false;

            UWTile? tile = level.GetTile(bridge.TileX, bridge.TileY);

            return tile != null && bridge.Texture != null && tile.TextureFloor == bridge.Texture.Index;
        }

        /// <summary>
        /// THE LOOK AT A THING THAT IS NO ITEM: fixed scenery, a door with its condition word before
        /// the name ("You see a badly damaged door."), the moving door - each with its owner (the
        /// original says "You see a sturdy chest belonging to a green goblin." for barrels and chests;
        /// items on the floor get it through DescribeItem). The
        /// condition word may be null, the item too (then no owner). It is here and not in UWLookService, so the look
        /// catalog of the self-check and uwdump sees the sentence the game shows; the words are the grammar's
        /// (IUWGrammar.ScenePhrase).
        /// </summary>
        public string DescribeScenery(string raw, string? condition, UWObject? item)
        {
            IUWGrammar grammar = _session.Texts.Grammar;

            return grammar.LookSentence(grammar.ScenePhrase(raw, condition) + DescribeOwner(item));
        }

        /// <summary>The look at a rune of the bag (mous_in_rune's right button: LookAt on a runestone made for it, without a
        /// count or an owner, with no lore).</summary>
        public string DescribeRune(int rune)
        {
            return DescribeScenery(_session.Texts.RawObjectName(UWPlayerFile.FirstRuneObjectId + rune), null, null);
        }

        /// <summary>The look at a wall or floor: block 10's texture name in the look sentence (the names
        /// carry their article, "a stone wall").</summary>
        public string DescribeChunk(string text)
        {
            IUWGrammar grammar = _session.Texts.Grammar;

            return grammar.LookSentence(grammar.ChunkPhrase(text));
        }

        /// <summary>
        /// A creature's look as CritterLook builds it (UnderworldExhumed obj/LOOK.C):
        /// "You see a mellow outcast named Bragit.". The parts: the attitude word
        /// (block 5, 0x60 + attitude, shown only for whoami below 0xF0 or 0xFF, and only with a
        /// kind), the kind (the block 4 name, without its article after an attitude word, with it
        /// otherwise) and the conversation name (block 7, whoami + 0x10). A NAME IN LOWER CASE
        /// REPLACES THE KIND: "You see a hostile head bandit." (the golem, the prisoner, the
        /// bandits, the guards, the imp, "spectre named Warren"). A creature without a kind (the
        /// void creatures, whoami 240 and up) shows its name alone: "You see the Slasher of
        /// Veils.".
        /// Null when there is neither kind nor name - the caller describes it otherwise.
        /// </summary>
        /// <param name="raw">The raw object name ("an_outcast", "a_mountainman&mountainmen").</param>
        public string? DescribeCreature(UWNpc npc, string raw)
        {
            if (npc == null || _session.Data == null)
                return null;

            int who = npc.WhoAmI;
            string? kind = NonEmpty(raw);
            string? attitude = null;

            // A NAMELESS KIND (the second game's Void creatures): named by the game's own rule, if it has one.
            int kindString = kind == null
                ? _session.Game.Objects.NamelessCreatureKindString(npc) : -1;

            if (kindString >= 0)
                kind = NonEmpty(_session.Texts.Block(1, kindString, null));
            string? name = null;

            if (who < VoidCreatureWhoami || who == NoAttitudeExceptWhoami)
                attitude = NonEmpty(_session.Texts.Block(5, AttitudeWordsIndex + (npc.Attitude & 3), null));

            if (who > 0)
                name = NonEmpty(_session.Texts.Block(UWConversations.PartnerNameStringBlock,
                    UWConversations.GetPartnerNameIndex(who), null));

            // The sentence is the grammar's (IUWGrammar.CreatureLook).
            return _session.Texts.Grammar.CreatureLook(attitude, kind, name);
        }

        /// <summary>The text trimmed, or null when nothing is left (CritterLook's "*s == 0").</summary>
        private static string? NonEmpty(string? text)
        {
            string? trimmed = text != null ? text.Trim() : null;

            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }

        /// <summary>
        /// SpecialLook (LOOK.C) for an item: the line LookAt prints after the look sentence.
        /// KeyLook - a key (0x100-0x10F) says block 5 line 0x64 + its owner field, the lock it
        /// belongs to ("The handle of this key is tarnished from heavy use."), when there is one.
        /// BonesLook - a skull, bone or pile of bones (0xC2-0xC6) whose owner names a creature
        /// says whose: "It looks to be that of " (0x16), for the pile or more than one "They look
        /// to be those of " (0x17), then the creature's name with its article, or "an adventurer"
        /// for owner 0x3F; owner 0, 0x28 and 0x3C-0x3E say nothing. Books are read by the look
        /// itself (UWLookService.TryReadBook); the spiked door is UWLookService's. Both lines need a
        /// look with detail - the inventory's; in the world a key or bones get none (see
        /// UWLookService.BuildSpecialLookLine). Null when there is no line.
        /// </summary>
        public string? SpecialLookLine(UWObject item)
        {
            if (_session.Data == null)
                return null;

            int id = item.ID;

            if (id >= FirstKeyId && id <= LastKeyId)
                return _session.Texts.Block(LookBlock, KeyLookFirst + (item.Owner & 0x3F) + 1, null);

            if (id < FirstBonesId || id > LastBonesId)
                return null;

            int owner = item.Owner & 0x3F;

            if (owner == 0 || owner == NoBonesOwner || (owner >= FirstSilentBonesOwner && owner != AdventurerBonesOwner))
                return null;

            bool many = id == PileOfBonesId || item.Quantity > 1;
            string? lead = _session.Texts.General(_session.Game.Facts.Objects.BonesLeadString + (many ? 1 : 0), null);
            // "that of" a creature, in the dative where the language has cases ("von einem Goblin").
            string? whose = owner == AdventurerBonesOwner
                ? UWText.T("grammar.bones.adventurer")
                : _session.Texts.ObjectName(FirstCreatureId + owner, false, true, null, UWGrammarCase.Dative);

            if (lead == null || string.IsNullOrEmpty(whose))
                return null;

            return lead + whose + ".";
        }

        private const int LookBlock = 5;
        private const int FirstKeyId = 0x100;
        private const int LastKeyId = 0x10F;
        private const int KeyLookFirst = 0x64;
        private const int FirstBonesId = 0xC2;
        private const int LastBonesId = 0xC6;
        private const int PileOfBonesId = 0xC6;
        private const int NoBonesOwner = 0x28;
        private const int FirstSilentBonesOwner = 0x3C;
        private const int AdventurerBonesOwner = 0x3F;
        private const int FirstCreatureId = 0x40;

        /// <summary>Condition word from string block 5 - broken, badly damaged, damaged, sturdy,
        /// massive - for a condition string index as UWHealth computes it (see
        /// UWCombat.GetConditionStringIndex).</summary>
        public string? GetConditionWord(int conditionStringIndex)
        {
            if (_session.Data == null)
                return null;

            try
            {
                // The project's usual +1: the parsed string blocks are one entry above the
                // game's numbering.
                string word = _session.Data.GetObjectLookAndQualityDescription(conditionStringIndex + 1);

                return string.IsNullOrWhiteSpace(word) ? null : word.TrimEnd('\r', '\n');
            }
            catch
            {
                return null;
            }
        }

        /// <summary>The condition word of an item from its own quality field.</summary>
        public string? GetItemConditionWord(UWObject item)
        {
            UWCommonObjectProperties.Entry entry;

            if (_session.Data == null
                || !_session.Data.CommonObjectProperties.TryGet(item.ID, out entry))
                return null;

            return GetConditionWord(UWCombat.GetConditionStringIndex(entry.QualityType,
                _session.Game.Objects.LookQuality(item.ID, item.Quality), entry.QualityClass));
        }

        /// <summary>The condition word and the game's word before the name (do_mods; the second game's gems).</summary>
        private string? ConditionWords(UWObject item)
        {
            string? condition = GetItemConditionWord(item);
            int wordIndex = _session.Game.Objects.NameWordString(item);
            string? word = wordIndex >= 0 ? _session.Texts.General(wordIndex, null) : null;

            if (string.IsNullOrWhiteSpace(word))
                return condition;

            return string.IsNullOrEmpty(condition) ? word.Trim() : condition + " " + word.Trim();
        }

        /// <summary>Inserts the condition word before the item name. The raw descriptions
        /// separate article and name with "_" (see UWObjectDescriptionFormatter), so "a_door"
        /// becomes "a_sturdy door". The English grammar's (UWGrammarEnglish).</summary>
        public static string InsertCondition(string rawDescription, string condition)
        {
            if (string.IsNullOrEmpty(rawDescription))
                return rawDescription;

            int separator = rawDescription.IndexOf('_');

            return separator < 0
                ? condition + " " + rawDescription
                : rawDescription.Substring(0, separator + 1) + condition + " "
                    + rawDescription.Substring(separator + 1);
        }

    }
}
