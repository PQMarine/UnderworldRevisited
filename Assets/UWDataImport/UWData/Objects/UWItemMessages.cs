#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SENTENCES BUILT AROUND AN ITEM NAME. UW.EXE assembles these from pieces instead of
    /// taking a finished string from STRINGS.PAK: "The ", the bare name, " is locked." (UseCont,
    /// UnderworldExhumed USEITEMS.C), " is empty." (DumpTheBag), " is too full." (INVPANEL.C,
    /// the bag that refuses a thing). Each is one function here, and a missing name is
    /// "item" everywhere.
    ///
    /// The frames are UWText ids (msg.item.*, UWTextEnglish.Messages) and the name is the grammar's
    /// (UWGameTexts.TheObjectName: English the bare name, German with the definite article in the frame's
    /// case), the line written as the language writes a sentence (UWGameTexts.Sentence). The look
    /// catalog's message family (Pins/look-strings.txt) records them. The read header, the taste, the
    /// missing ammunition, "Use ... on what?" and the theft line are here too.
    /// </summary>
    public sealed class UWItemMessages
    {
        private readonly UWGameTexts _texts;

        /// <summary>The sentences over a game's texts (UWGameTexts.Items).</summary>
        public UWItemMessages(UWGameTexts texts)
        {
            _texts = texts;
        }

        /// <summary>What stands in for a name the strings do not have. The original writes
        /// "UNNAMED" for a container (UseCont); ours keeps the word the refusal messages used.</summary>
        public static string UnnamedItem => UWText.T("msg.item.unnamed");

        /// <summary>
        /// "The pole cannot be used on that." for any item. The original has the sentence only
        /// for the pole (block 1, 0x9E in its numbering, UsePoleOn) and answers any other failed
        /// use with message 0x84; the port says it with the item's own name.
        /// </summary>
        public string CannotBeUsedOnThat(int objectId)
        {
            return _texts.Sentence("msg.item.cannot_use_on", Name(objectId));
        }

        /// <summary>"The map case is too full."</summary>
        public string IsTooFull(int objectId)
        {
            return _texts.Sentence("msg.item.too_full", Name(objectId));
        }

        /// <summary>"The chest is locked." - with the full stop of the original's UseCont
        /// (" is locked.\n").</summary>
        public string IsLocked(int objectId)
        {
            return _texts.Sentence("msg.item.locked", Name(objectId));
        }

        /// <summary>"The barrel is empty." - only when nothing came out and the player asked
        /// (DumpTheBag with to_player).</summary>
        public string IsEmpty(int objectId)
        {
            return _texts.Sentence("msg.item.empty", Name(objectId));
        }

        /// <summary>The second game's DumpTheBag when something came out: "You empty the &lt;name&gt;." (built from pieces in
        /// the program, as "The &lt;name&gt; is empty.").</summary>
        public string Emptied(int objectId)
        {
            return _texts.Sentence("msg.item.emptied", _texts.TheObject(objectId, UWGrammarCase.Accusative, UnnamedItem));
        }

        /// <summary>
        /// Why a container refused an item (UWContainerCapacity), in the numbers of the game's own strings: the rune bag's own message,
        /// "That item does not fit.", or "The map case is too full." with the container's name.
        /// Null when it fit, or when a too-full result comes without the container.
        /// </summary>
        public string? ContainerRejection(UWContainerCapacity.ResultEnum result, UWObject container)
        {
            switch (result)
            {
                case UWContainerCapacity.ResultEnum.RunesOnly:
                    return _texts.General(_texts.Game.Texts.GeneralMessage(UWStringIds.RunesOnlyMessage));

                case UWContainerCapacity.ResultEnum.WrongType:
                    return _texts.General(_texts.Game.Texts.GeneralMessage(UWStringIds.DoesNotFitMessage));

                case UWContainerCapacity.ResultEnum.TooHeavy:
                    return container != null ? IsTooFull(container.ID) : null;

                default:
                    return null;
            }
        }

        // ------------------------------------------------- The other sentences around a name

        /// <summary>"Use torch on what?" - the original's sentence, assembled by UW.EXE from pieces
        /// (UWClassicUseMode); the name in the accusative.</summary>
        public string UseOnWhat(int objectId)
        {
            return _texts.Sentence("prompt.use_on_what",
                _texts.TheObject(objectId, UWGrammarCase.Accusative, UnnamedItem));
        }

        /// <summary>
        /// The line before a book's or scroll's text: "You read the " + the item's name + "...", for
        /// books and scrolls alike (UseReadable_seg040_352B_19A8 and Read_ovr122_586, which put the
        /// item name between two strings of UW.EXE; "UNNAMED" when it has none). Confirmed on the
        /// original (UWLookService.TryReadBook). The name in the accusative.
        /// </summary>
        public string ReadHeader(int objectId)
        {
            return _texts.Sentence("msg.item.read",
                _texts.TheObject(objectId, UWGrammarCase.Accusative, UWText.T("msg.item.read_unnamed")));
        }

        /// <summary>"That apple tasted great." - "That " (UW.EXE), the bare name (nominative) and one
        /// of the five taste words of block 1 from FirstTasteMessage (UWItemUse, food without a
        /// message of its own; step 0 to 4).</summary>
        public string Taste(int objectId, int step)
        {
            return Taste(objectId, step, FirstTasteMessage);
        }

        /// <summary>The same with the game's first taste line (the second game's lie elsewhere in its block).</summary>
        public string Taste(int objectId, int step, int firstTaste)
        {
            return _texts.Sentence("msg.item.taste", _texts.TheObject(objectId, UWGrammarCase.Nominative),
                UWText.Fragment(_texts.General(firstTaste + step)));
        }

        /// <summary>" tasted putrid." (block 1); the next four up to " tasted great.".</summary>
        public const int FirstTasteMessage = 173;

        /// <summary>
        /// "Sorry, you have no arrows." - a launcher whose ammunition is missing (UWPlayerRangedRules):
        /// the plural the original makes by adding an "s" to the bare name instead of taking the
        /// plural of the string block (reference: GetSimpleObjectNameUW plus "s"; for the three
        /// ammunition types the result is the same) - UWGameTexts.ObjectNameAddedPlural, the language's
        /// plural in a language with a grammar of its own.
        ///
        /// IT IS NOT IN STRINGS.PAK, BUT IN UW.EXE. The reference names string block 1, number 207
        /// for it - for us that holds "You flip the switch.", and the whole block has no such
        /// sentence. The game binary has the wording: "Sorry, you have no " is stored as
        /// raw text in the executable, the item name is appended at runtime. The original says
        /// "Sorry, you have no arrows." with the bow and "Sorry, you have no sling
        /// stones." with the sling. The full stop at the end comes from there.
        /// </summary>
        public string NoAmmunition(int ammunitionId)
        {
            return _texts.Sentence("msg.item.no_ammunition", _texts.ObjectAddedPlural(ammunitionId));
        }

        /// <summary>"a goblin is angered by your action." - the creature's name with its article
        /// (nominative) and the theft line of its attitude (a theft that angers the
        /// owners: UWCritterRules.TheftMessageBase plus the attitude). English
        /// keeps the original's small first letter.</summary>
        public string Angered(int creatureId, int attitude)
        {
            return Angered(creatureId, attitude, UWCritterRules.TheftMessageBase);
        }

        /// <summary>The same with the game's first line of the three (the second game's lie at block 1 0xF0).</summary>
        public string Angered(int creatureId, int attitude, int messageBase)
        {
            return _texts.Sentence("msg.item.angered", _texts.ObjectPhrase(creatureId, false, true),
                UWText.Fragment(_texts.General(messageBase + attitude)));
        }

        /// <summary>A container's or a tool's name in the nominative, "item" when it has none.</summary>
        private UWNamePhrase Name(int objectId)
        {
            return _texts.TheObject(objectId, UWGrammarCase.Nominative, UnnamedItem);
        }
    }
}
