namespace UWDataImport.UWData
{
	/// <summary>
	/// THE STEPS OF THE CONVERSATION RULES WHERE THE GAMES PART (Docs/UW2-PLAN.md section 4.3, phase
	/// 0 step 2, 2026-10-28), from Underworld Exhumed's list of differences
	/// (docs/UW1-UW2-DIFFERENCES.md, "Conversations"). The numbers that differ (the quest bits and
	/// bytes, x_traps' range, the trade slots a side) are each game's data or rule set entries; what
	/// only the second game has (x_skills' skill point, the refusals while time stands still or to a
	/// held critter, the wisp's conversation, the empty demand turned down, the fudge, part of a
	/// stack, the new built-ins) comes with its variant in phase 4.
	/// </summary>
	public interface IUWConversationVariant
	{
		/// <summary>Whether a creature with this whoami answers whatever it is doing (UW1: 0x16,
		/// Rodrick and Tyball, CONVERSE.C:136; UW2: 0x8C, CONVERSE.C:117).</summary>
		bool AlwaysAnswers(int piWhoami);

		/// <summary>Whether the partner gives in to a demand (UW1: when the player scores higher,
		/// and an ally always, BARTER.C:719; UW2: an ally only scores one lower, BARTER.C:694).</summary>
		bool DemandGivesIn(int piPlayerScore, int piNpcScore, bool pbAlly);

		/// <summary>Whether giving in lowers the partner's attitude by one step (UW1: while above 0,
		/// BARTER.C:723; UW2: while above 1, BARTER.C:700).</summary>
		bool GivingInLowersAttitude(int piAttitude);

		/// <summary>Whether do_inv_create joins a like pile of the partner and answers 0 (UW1: npc_inv_create walks his chain
		/// for one, BARTER.C; UW2: always a new object at the head of his chain, its index - per user 2026-11-17, Jospur's
		/// prize joined the player's fee and nothing was paid out).</summary>
		bool InvCreateJoinsStack { get; }

		/// <summary>Whether x_obj_stuff writes its link with bit 0x200 set and reads it with that bit masked off (UW1:
		/// LINK_SPECIAL | link, link &amp; 0x1FF; UW2: the raw ten bits both ways, conv/BABLHACK.C:653 and :667 - per user
		/// 2026-11-17, Jospur's 8 gold came as the special 0x208; per user 2026-11-19, the prison tower's goblin guard
		/// refused the food delivery voucher: he compares the scroll's link with 512 + 33, the read had dropped the 512).</summary>
		bool XObjStuffLinkSpecial { get; }

		/// <summary>x_skills(skill, value), the game's reading of value (UW1: 10000 raises the skill, 0 to 30 sets it;
		/// UW2: above 10000 a skill point's advance, 1 when it rose, 10000 a raise, 0 to 30 set, BABLHACK.C:402); the
		/// skill's value back (the advance's 1 or 0). Registered once for both games since cleanup plan 2 phase B step 11.</summary>
		int XSkills(IUWConversationHost pIHost, int piSkill, int piValue);

		/// <summary>x_traps(variable, value): the game's variable store (UW1: the game variables, written for 0 to 0x3F,
		/// BABLHACK.C:119-128; UW2: the record's numbered variables, written for 0 to 0x3FF); its value back.</summary>
		int XTraps(UWGameSession pOGame, int piVariable, int piValue);
	}
}
