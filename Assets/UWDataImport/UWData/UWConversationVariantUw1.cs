namespace UWDataImport.UWData
{
	/// <summary>
	/// THE FIRST GAME'S CONVERSATION STEPS (phase 0 step 2, 2026-10-28): what UWClickRules and
	/// UWConversationTrade did at these steps until then, moved here unchanged.
	/// </summary>
	public sealed class UWConversationVariantUw1 : IUWConversationVariant
	{
		/// <summary>Whoami 0x16 always talks.</summary>
		private const int AlwaysTalksWhoami = 0x16;

		/// <summary>Rodrick always talks.</summary>
		private const int RodrickWhoami = 0x8E;

		/// <summary>Tyball always talks.</summary>
		private const int TyballWhoami = 0xE7;

		public bool AlwaysAnswers(int piWhoami)
		{
			return piWhoami == AlwaysTalksWhoami || piWhoami == RodrickWhoami || piWhoami == TyballWhoami;
		}

		/// <summary>The player wins when his score is higher - and an ally gives in whatever the
		/// scores say.</summary>
		public bool DemandGivesIn(int piPlayerScore, int piNpcScore, bool pbAlly)
		{
			return piPlayerScore > piNpcScore || pbAlly;
		}

		/// <summary>Down to 0.</summary>
		public bool GivingInLowersAttitude(int piAttitude)
		{
			return piAttitude > 0;
		}

		public bool InvCreateJoinsStack => true;

		public bool XObjStuffLinkSpecial => true;

		/// <summary>x_skills's raise (10000).</summary>
		private const int SkillIncrease = 10000;

		/// <summary>The highest value x_skills sets.</summary>
		private const int MaxSkillValue = UWPlayerData.MaxSkillValue;

		/// <summary>x_skills(skill, value): 10000 raises the skill (as the trainer does), 0 to 30 sets it, anything else
		/// only reads; the value back. Needs the player. (UWConversationSession until cleanup plan 2 phase B step 11.)</summary>
		public int XSkills(IUWConversationHost pIHost, int piSkill, int piValue)
		{
			if (pIHost == null || !pIHost.HasPlayer)
				return 0;

			if (piValue == SkillIncrease)
				pIHost.TryIncreasePlayerSkill(piSkill);
			else if (piValue >= 0 && piValue <= MaxSkillValue)
				pIHost.SetPlayerSkillByNumber(piSkill, piValue);

			return pIHost.GetPlayerSkillByNumber(piSkill);
		}

		/// <summary>x_traps writes a value up to this one.</summary>
		private const int XTrapsLargestValue = 0x3F;

		/// <summary>x_traps(variable, value): sets a game variable (those of the variable traps, see UWGameVariables) and
		/// returns its value - written only for a value of 0 to 0x3F, any other only reads (uw1 conv/BABLHACK.C:119-128;
		/// cleanup plan 2, K18, 2026-11-28 - until then up to 9999 was written; no shipped conversation passes more).</summary>
		public int XTraps(UWGameSession pOGame, int piVariable, int piValue)
		{
			if (piVariable < 0)
				return 0;

			if (piValue >= 0 && piValue <= XTrapsLargestValue)
				pOGame.Variables.Set(piVariable, piValue);

			return pOGame.Variables.Get(piVariable);
		}
	}
}
