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

		public bool AlwaysAnswers(int piWhoami)
		{
			return piWhoami == AlwaysTalksWhoami;
		}

		/// <summary>The scores alone: an ally's mood of -1 is in its score (BARTER.C:694).</summary>
		public bool DemandGivesIn(int piPlayerScore, int piNpcScore, bool pbAlly)
		{
			return piPlayerScore > piNpcScore;
		}

		/// <summary>Down to 1 (BARTER.C:700).</summary>
		public bool GivingInLowersAttitude(int piAttitude)
		{
			return piAttitude > 1;
		}

		/// <summary>npc_inv_create (uw2 conv/BARTER.C:999): CreateObj, quality 0x3F, Obj_Add, its index.</summary>
		public bool InvCreateJoinsStack => false;

		/// <summary>x_obj_stuff: obj->ol.f.link = *link and *link = obj->ol.f.link, the raw ten bits.</summary>
		public bool XObjStuffLinkSpecial => false;

		public int BarterSlots => UWConversationTrade.SlotCountUw2;

		public bool DemandsNothingRefused => true;

		public bool FirstOfferAnswered => true;

		/// <summary>do_demand's levels where the partner's score counts half again (uw2 conv/BARTER.C).</summary>
		public bool DemandHardOn(int piLevelNumber) => piLevelNumber == DemandHardLevelOne || piLevelNumber == DemandHardLevelTwo;

		private const int DemandHardLevelOne = 9;

		private const int DemandHardLevelTwo = 0x11;

		/// <summary>ITEM_COIN, valued at full quality (assess_value) and the one kind npc_inv_add piles.</summary>
		public int PiledCoinId => CoinId;

		public const int CoinId = 0xA0;

		public bool ValuesInThirtyTwoBits => true;
		/// <summary>x_skills(skill, value) (BABLHACK.C:402, G5 part 1): above 10000 a skill point on grant_skill_advance,
		/// 1 when it rose; 10000 get_skill; 0 to 30 set; else read. The skill's value back but for the point.</summary>
		public int XSkills(IUWConversationHost pIHost, int piSkill, int piValue)
		{
			if (pIHost == null)
				return 0;

			switch (UWConversationRulesUw2.SkillCall(piValue))
			{
				case UWConversationRulesUw2.SkillCallEnum.AdvanceByPoint:
					return pIHost.AdvancePlayerSkillByPoint(piSkill) ? 1 : 0;

				case UWConversationRulesUw2.SkillCallEnum.RaiseWithoutPoint:
					pIHost.TryIncreasePlayerSkill(piSkill);
					break;

				case UWConversationRulesUw2.SkillCallEnum.Set:
					pIHost.SetPlayerSkillByNumber(piSkill, piValue);
					break;
			}

			return pIHost.GetPlayerSkillByNumber(piSkill);
		}

		/// <summary>The highest value x_traps writes into a numbered variable.</summary>
		private const int MaxVariable = 0x3FF;

		/// <summary>x_traps(variable, value): the record's numbered variable, written for 0 to 0x3FF; its value back.</summary>
		public int XTraps(UWGameSession pOGame, int piVariable, int piValue)
		{
			UWPlayerFile lOFile = pOGame != null ? pOGame.PlayerState.Record.FileUw2 : null;

			if (piValue >= 0 && piValue <= MaxVariable)
				UWPlayerRecordUw2.SetNumbered(lOFile, piVariable, piValue);

			return UWPlayerRecordUw2.GetNumbered(lOFile, piVariable);
		}
	
		/// <summary>A wisp is talked to through its stand-in (talk_to_disembodied(0x30), UWTalkRulesUw2.WispSpeaker).</summary>
		public UWObject TalkBefore(UWGameSession pOSession, IUWUseScene pIScene, UWObject pOThing, out bool pbDone)
		{
			pbDone = false;

			return UWTalkRulesUw2.IsWisp(pOThing) ? UWTalkRulesUw2.WispSpeaker() : pOThing;
		}

		public bool StillnessSilences => true;

		public int NothingToTalkString => UWTalkRulesUw2.NothingFirstString + UWTalkRulesUw2.NothingTalk + 1;
	}
}
