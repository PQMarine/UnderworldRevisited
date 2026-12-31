#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S CONVERSATION STEPS (UW2 plan phase 3 step 7), from Underworld Exhumed's uw2
    /// conv/CONVERSE.C and conv/BARTER.C.
    /// </summary>
    public sealed class UWConversationVariantUw2 : IUWConversationVariant
    {
        /// <summary>Whoami 0x8C talks whatever it is doing (CONVERSE.C:117).</summary>
        private const int AlwaysTalksWhoami = 0x8C;

        public bool AlwaysAnswers(int whoami)
        {
            return whoami == AlwaysTalksWhoami;
        }

        /// <summary>The scores alone: an ally's mood of -1 is in its score (BARTER.C:694).</summary>
        public bool DemandGivesIn(int playerScore, int npcScore, bool ally)
        {
            return playerScore > npcScore;
        }

        /// <summary>Down to 1 (BARTER.C:700).</summary>
        public bool GivingInLowersAttitude(int attitude)
        {
            return attitude > 1;
        }

        /// <summary>npc_inv_create (uw2 conv/BARTER.C:999): CreateObj, quality 0x3F, Obj_Add, its index.</summary>

        /// <summary>x_obj_stuff: obj->ol.f.link = *link and *link = obj->ol.f.link, the raw ten bits.</summary>

        /// <summary>do_demand's levels where the partner's score counts half again (uw2 conv/BARTER.C).</summary>
        public bool DemandHardOn(int levelNumber) => levelNumber == DemandHardLevelOne || levelNumber == DemandHardLevelTwo;

        private const int DemandHardLevelOne = 9;

        private const int DemandHardLevelTwo = 0x11;

        /// <summary>ITEM_COIN, valued at full quality (assess_value) and the one kind npc_inv_add piles.</summary>

        public const int CoinId = 0xA0;        /// <summary>x_skills(skill, value) (BABLHACK.C:402, G5 part 1): above 10000 a skill point on grant_skill_advance,
        /// 1 when it rose; 10000 get_skill; 0 to 30 set; else read. The skill's value back but for the point.</summary>
        public int XSkills(UWConversationPlayer player, int skill, int value)
        {
            if (!player.IsThere)
                return 0;

            switch (UWConversationRulesUw2.SkillCall(value))
            {
                case UWConversationRulesUw2.SkillCallEnum.AdvanceByPoint:
                    return player.AdvanceSkillByPoint(skill) ? 1 : 0;

                case UWConversationRulesUw2.SkillCallEnum.RaiseWithoutPoint:
                    player.TryIncreaseSkill(skill);
                    break;

                case UWConversationRulesUw2.SkillCallEnum.Set:
                    player.SetSkillByNumber(skill, value);
                    break;
            }

            return player.GetSkillByNumber(skill);
        }

        /// <summary>The highest value x_traps writes into a numbered variable.</summary>
        private const int MaxVariable = 0x3FF;

        /// <summary>x_traps(variable, value): the record's numbered variable, written for 0 to 0x3FF; its value back.</summary>
        public int XTraps(UWGameSession game, int variable, int value)
        {
            UWPlayerRecordUw2? file = game.PlayerState.Record.FileUw2;

            if (value >= 0 && value <= MaxVariable)
                file?.SetNumbered(variable, value);

            return file?.GetNumbered(variable) ?? 0;
        }
    
        /// <summary>A wisp is talked to through its stand-in (talk_to_disembodied(0x30), UWTalkRulesUw2.WispSpeaker).</summary>
        public UWObject TalkBefore(UWGameSession session, UWObject obj, out bool done)
        {
            done = false;

            return UWTalkRulesUw2.IsWisp(obj) ? UWTalkRulesUw2.WispSpeaker() : obj;
        }

        /// <summary>A creature or a wisp.</summary>
        public bool IsTalkedTo(UWObject? obj) => obj != null && (UWObjectIds.IsCreature(obj.ID) || UWTalkRulesUw2.IsWisp(obj));

        /// <summary>Nothing else answers: this game has no shrine and no princess.</summary>
        public bool AnswersTalk(UWGameSession session, UWObject? obj) => false;

        /// <summary>This game's UWConversationFacts.</summary>
        public static readonly UWConversationFacts Facts = new UWConversationFacts(
            invCreateJoinsStack: false,
            xObjStuffLinkSpecial: false,
            barterSlots: UWConversationTrade.SlotCountUw2,
            demandsNothingRefused: true,
            firstOfferAnswered: true,
            piledCoinId: CoinId,
            valuesInThirtyTwoBits: true,
            stillnessSilences: true,
            nothingToTalkString: UWTalkRulesUw2.NothingFirstString + UWTalkRulesUw2.NothingTalk + 1);
    }
}
