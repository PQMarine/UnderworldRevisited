#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE FIRST GAME'S CONVERSATION STEPS: the steps of a conversation that differ between the games.
    /// </summary>
    public sealed class UWConversationVariantUw1 : IUWConversationVariant
    {
        /// <summary>Whoami 0x16 always talks.</summary>
        private const int AlwaysTalksWhoami = 0x16;

        /// <summary>Rodrick always talks.</summary>
        private const int RodrickWhoami = 0x8E;

        /// <summary>Tyball always talks.</summary>
        private const int TyballWhoami = 0xE7;

        public bool AlwaysAnswers(int whoami)
        {
            return whoami == AlwaysTalksWhoami || whoami == RodrickWhoami || whoami == TyballWhoami;
        }

        /// <summary>The player wins when his score is higher - and an ally gives in whatever the
        /// scores say.</summary>
        public bool DemandGivesIn(int playerScore, int npcScore, bool ally)
        {
            return playerScore > npcScore || ally;
        }

        /// <summary>Down to 0.</summary>
        public bool GivingInLowersAttitude(int attitude)
        {
            return attitude > 0;
        }

        public bool DemandHardOn(int levelNumber) => false;

        /// <summary>The original's gold coin (ITEM_GOLD_COIN) - the one kind npc_inv_add puts onto a pile the partner
        /// already has.</summary>

        public const int GoldCoinId = 0xA1;

        /// <summary>x_skills's raise (10000).</summary>
        private const int SkillIncrease = 10000;

        /// <summary>The highest value x_skills sets.</summary>
        private const int MaxSkillValue = UWPlayerFile.MaxSkillValue;

        /// <summary>x_skills(skill, value): 10000 raises the skill (as the trainer does), 0 to 30 sets it, anything else
        /// only reads; the value back. Needs the player.</summary>
        public int XSkills(UWConversationPlayer player, int skill, int value)
        {
            if (!player.IsThere)
                return 0;

            if (value == SkillIncrease)
                player.TryIncreaseSkill(skill);
            else if (value >= 0 && value <= MaxSkillValue)
                player.SetSkillByNumber(skill, value);

            return player.GetSkillByNumber(skill);
        }

        /// <summary>x_traps writes a value up to this one.</summary>
        private const int XTrapsLargestValue = 0x3F;

        /// <summary>x_traps(variable, value): sets a game variable (those of the variable traps, see UWGameSession.Variables) and
        /// returns its value - written only for a value of 0 to 0x3F, any other only reads (uw1 conv/BABLHACK.C:119-128;
        /// no shipped conversation passes more).</summary>
        public int XTraps(UWGameSession game, int variable, int value)
        {
            if (variable < 0)
                return 0;

            if (value >= 0 && value <= XTrapsLargestValue)
                game.Variables.Set(variable, value);

            return game.Variables.Get(variable);
        }
    
        /// <summary>The shrine chants the mantra (mantra_advance); the texture map object 0x16E says "There is no reaction from
        /// the princess." on the princess's wall texture and nothing on any other (UWClickRules.TalkToThing).</summary>
        public UWObject TalkBefore(UWGameSession session, UWObject obj, out bool done)
        {
            done = false;

            if (obj.ID != UWShrineRules.ShrineObjectId && obj.ID != UWClickRules.SpecialDecorationObjectId)
                return obj;

            done = true;

            switch (UWClickRules.TalkToThing(obj.ID, IsPrincess(session.Data, obj)))
            {
                case UWClickRules.ThingTalkAnswer.ChantMantra:
                    session.Use.AskMantra();
                    break;

                case UWClickRules.ThingTalkAnswer.NoReactionFromPrincess:
                    session.Presentation.AddGeneralMessage(UWClickRules.NoReactionFromPrincessMessage);
                    break;
            }

            return obj;
        }

        public bool IsTalkedTo(UWObject? obj) => obj != null && UWObjectIds.IsCreature(obj.ID);

        /// <summary>The shrine and the chained princess.</summary>
        public bool AnswersTalk(UWGameSession session, UWObject? obj)
        {
            return obj != null && UWClickRules.ThingAnswers(UWClickRules.TalkToThing(obj.ID, IsPrincess(session.Data, obj)));
        }

        /// <summary>Whether the decal's wall texture is the chained princess (w64_types 8, TERRAIN.DAT).</summary>
        private static bool IsPrincess(UWGameData? data, UWObject obj)
        {
            return data != null && data.Terrain.IsLoaded && obj.Texture != null
                && data.Terrain.GetWallTerrain(obj.Texture.Index) == UWTerrain.TerrainType.ChainedPrincess;
        }

        /// <summary>This game's UWConversationFacts.</summary>
        public static readonly UWConversationFacts Facts = new UWConversationFacts(
            invCreateJoinsStack: true,
            xObjStuffLinkSpecial: true,
            barterSlots: UWConversationTrade.SlotCount,
            demandsNothingRefused: false,
            firstOfferAnswered: false,
            piledCoinId: GoldCoinId,
            valuesInThirtyTwoBits: false,
            stillnessSilences: false,
            nothingToTalkString: 157);
    }
}
