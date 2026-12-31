#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE STEPS OF THE CONVERSATION RULES WHERE THE GAMES PART, after Underworld Exhumed's list of
    /// differences ("Conversations"). The numbers that differ (the quest bits and
    /// bytes, x_traps' range, the trade slots a side) are each game's data or rule set entries; what
    /// only the second game has (x_skills' skill point, the refusals while time stands still or to a
    /// held critter, the wisp's conversation, the empty demand turned down, the fudge, part of a
    /// stack, the new built-ins) comes with its variant.
    /// </summary>
    public interface IUWConversationVariant
    {
        /// <summary>Whether a creature with this whoami answers whatever it is doing (UW1: 0x16,
        /// Rodrick and Tyball, CONVERSE.C:136; UW2: 0x8C, CONVERSE.C:117).</summary>
        bool AlwaysAnswers(int whoami);

        /// <summary>Whether the partner gives in to a demand (UW1: when the player scores higher,
        /// and an ally always, BARTER.C:719; UW2: an ally only scores one lower, BARTER.C:694).</summary>
        bool DemandGivesIn(int playerScore, int npcScore, bool ally);

        /// <summary>Whether giving in lowers the partner's attitude by one step (UW1: while above 0,
        /// BARTER.C:723; UW2: while above 1, BARTER.C:700).</summary>
        bool GivingInLowersAttitude(int attitude);

        /// <summary>x_skills(skill, value), the game's reading of value (UW1: 10000 raises the skill, 0 to 30 sets it;
        /// UW2: above 10000 a skill point's advance, 1 when it rose, 10000 a raise, 0 to 30 set, BABLHACK.C:402); the
        /// skill's value back (the advance's 1 or 0). Registered once for both games.</summary>
        int XSkills(UWConversationPlayer player, int skill, int value);

        /// <summary>x_traps(variable, value): the game's variable store (UW1: the game variables, written for 0 to 0x3F,
        /// BABLHACK.C:119-128; UW2: the record's numbered variables, written for 0 to 0x3FF); its value back.</summary>
        int XTraps(UWGameSession game, int variable, int value);

        // THE BARTER'S STEPS WHERE THE GAMES PART (uw2 conv/BARTER.C against uw1's).

        /// <summary>Whether the partner's demand score counts half again on this level (UW2 levels 9 and 0x11; UW1 never).</summary>
        bool DemandHardOn(int levelNumber);

        // TALKTO'S STEPS WHERE THE GAMES PART (UWSessionTalk; uw1 conv/CONVERSE.C:117, uw2 :95).

        /// <summary>The game's own things before the creature test: the partner to go on with, or done when the talk ended
        /// here (UW1: the shrine chants the mantra, the texture map object 0x16E names the princess or says nothing; UW2: a
        /// wisp speaks through its stand-in, talk_to_disembodied(0x30)).</summary>
        UWObject TalkBefore(UWGameSession session, UWObject obj, out bool done);

        /// <summary>What the default state's drag talks to instead of using it (player_3dget with def_mode): a creature,
        /// in the second game a wisp too (uw2 ui/INTERACT.C:393).</summary>
        bool IsTalkedTo(UWObject? obj);

        /// <summary>Whether a thing that is not talked to by the drag answers a talk all the same: the modern scheme's E and
        /// the pad's A talk to it then (UW1: the shrine and the chained princess, UWClickRules.ThingAnswers).</summary>
        bool AnswersTalk(UWGameSession session, UWObject? obj);
    }

    /// <summary>
    /// The conversation facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWConversationVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWConversationFacts
    {
        public UWConversationFacts(bool invCreateJoinsStack, bool xObjStuffLinkSpecial, int barterSlots, bool demandsNothingRefused, bool firstOfferAnswered, int piledCoinId, bool valuesInThirtyTwoBits, bool stillnessSilences, int nothingToTalkString)
        {
            InvCreateJoinsStack = invCreateJoinsStack;
            XObjStuffLinkSpecial = xObjStuffLinkSpecial;
            BarterSlots = barterSlots;
            DemandsNothingRefused = demandsNothingRefused;
            FirstOfferAnswered = firstOfferAnswered;
            PiledCoinId = piledCoinId;
            ValuesInThirtyTwoBits = valuesInThirtyTwoBits;
            StillnessSilences = stillnessSilences;
            NothingToTalkString = nothingToTalkString;
        }

        /// <summary>Whether do_inv_create joins a like pile of the partner and answers 0 (UW1: npc_inv_create walks his chain
        /// for one, BARTER.C; UW2: always a new object at the head of his chain, its index). With UW1's join, Jospur's
        /// prize in UW2 would join the player's fee and nothing would be paid out.</summary>
        public bool InvCreateJoinsStack { get; }

        /// <summary>Whether x_obj_stuff writes its link with bit 0x200 set and reads it with that bit masked off (UW1:
        /// LINK_SPECIAL | link, link &amp; 0x1FF; UW2: the raw ten bits both ways, conv/BABLHACK.C:653 and :667). With UW1's
        /// way, Jospur's 8 gold in UW2 would come as the special 0x208, and the prison tower's goblin guard would refuse
        /// the food delivery voucher: he compares the scroll's link with 512 + 33, so the read must keep the 512.</summary>
        public bool XObjStuffLinkSpecial { get; }

        /// <summary>The trade's slots a side (UW1 4, UW2 6).</summary>
        public int BarterSlots { get; }

        /// <summary>Whether do_demand with nothing of the partner's selected is turned down at once (UW2; UW1 demands on).</summary>
        public bool DemandsNothingRefused { get; }

        /// <summary>Whether the first offer at half the threshold or more gets an answer (UW2 judges it as the later ones;
        /// UW1 says nothing and it costs no patience, do_offer_ovr095_110F).</summary>
        public bool FirstOfferAnswered { get; }

        /// <summary>The coin npc_inv_add piles onto a like pile of the partner's (UW1 the gold coin 0xA1, UW2 ITEM_COIN 0xA0).</summary>
        public int PiledCoinId { get; }

        /// <summary>Whether assess_value takes the coins at full quality and its product in 32 bits (UW2); UW1 the quality as
        /// it is and the product in 16 bits, unsigned.</summary>
        public bool ValuesInThirtyTwoBits { get; }

        /// <summary>Whether a critter with goal 15 and every critter while time stands give no response (UW2).</summary>
        public bool StillnessSilences { get; }

        /// <summary>look_nothing for the Talk command: "You cannot talk to that." in our block 1.</summary>
        public int NothingToTalkString { get; }
    }
}
