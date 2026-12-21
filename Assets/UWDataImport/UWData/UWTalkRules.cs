namespace UWDataImport.UWData
{
	/// <summary>
	/// WHO ANSWERS A TALK, both games (TalkTo, uw1 conv/CONVERSE.C:117, uw2 :95; cleanup plan 2 G-f3e-4a - the second
	/// game's UWTalkRulesUw2.Answer until then, the first game's UWWorldUse with its own slot formula): anything not a
	/// creature cannot be talked to; in the second game a critter with goal 15, or any critter while time stands still,
	/// gives no response (IUWConversationVariant.StillnessSilences); otherwise the game's always-answering whoami talk,
	/// and a critter turned against the player or the mute whoami 0xFF only with goal 10 (UWClickRules.CreatureAnswers).
	/// The conversation is the whoami's slot, or 0x100 + the creature's class for whoami 0, and must exist in the
	/// conversation file with code.
	/// </summary>
	public static class UWTalkRules
	{
		public enum AnswerEnum
		{
			/// <summary>The conversation starts.</summary>
			Talks,

			/// <summary>"You cannot talk to that!"</summary>
			NotACreature,

			/// <summary>"You get no response."</summary>
			NoResponse
		}

		/// <summary>A goal that never answers (the second game).</summary>
		public const int SilentGoal = 15;

		/// <summary>The slots of the creature classes, whoami 0.</summary>
		public const int GenericFirstSlot = 0x100;

		/// <summary>OBJ_INMAJOR: the creature's class.</summary>
		private const int ClassMask = 0x3F;

		/// <summary>The slot a creature talks with: its whoami, or the slot of its class.</summary>
		public static int SlotOf(UWNpc pONpc)
		{
			return pONpc.NPCwhoami != 0 ? pONpc.NPCwhoami : GenericFirstSlot + (pONpc.ID & ClassMask);
		}

		/// <summary>Whether this thing will answer; piSlot its conversation. pOConversations null skips the test that the
		/// slot exists.</summary>
		public static AnswerEnum Answer(UWObject pOThing, UWConversations pOConversations, bool pbTimeStands, IUWConversationVariant pIVariant,
			out int piSlot)
		{
			piSlot = 0;

			UWNpc lONpc = pOThing as UWNpc;

			if (lONpc == null || !UWObjectIds.IsCreature(lONpc.ID))
				return AnswerEnum.NotACreature;

			if (pIVariant.StillnessSilences && (lONpc.NPCGoal == SilentGoal || pbTimeStands))
				return AnswerEnum.NoResponse;

			if (!UWClickRules.CreatureAnswers(lONpc.NPCwhoami, lONpc.NPCGoal, lONpc.NPCGTarg, lONpc.NPCAttitude, lONpc.NPCIsAlly, pIVariant))
				return AnswerEnum.NoResponse;

			piSlot = SlotOf(lONpc);

			if (pOConversations != null)
			{
				UWConversations.Conversation lOConversation = piSlot < pOConversations.SlotCount ? pOConversations.GetConversation(piSlot) : null;

				if (lOConversation == null || lOConversation.Code == null || lOConversation.Code.Length == 0)
					return AnswerEnum.NoResponse;
			}

			return AnswerEnum.Talks;
		}
	}
}
