namespace UWDataImport.UWData
{
	/// <summary>
	/// TALKTO (cleanup plan 2 G-f3e-4a, D173 (a); uw1 conv/CONVERSE.C:117, uw2 :95), one for both games: the game's own
	/// things first (IUWConversationVariant.TalkBefore - the first game's shrine chants and its texture map object's
	/// princess, the second game's wisp speaks through its stand-in), then anything not a creature "You cannot talk to
	/// that!", the second game's silent goal 15 and stopped time, the refusal (UWClickRules.CreatureAnswers), the
	/// conversation's slot by ONE formula (whoami, or 0x100 + the creature's class for whoami 0) and its code in the
	/// conversation file; else "You get no response.". The conversation opens through the seat. The player's talk, a
	/// conversation trap's and a critter's that comes to talk all come here. Until this step the first game's UWWorldUse
	/// (its own slot formula) and the second game's UWSessionControllerUw2 each ran it.
	/// </summary>
	public sealed class UWSessionTalk
	{
		private readonly UWGameSession mOSession;

		public UWSessionTalk(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		/// <summary>"You cannot talk to that!" (block 7, entry 0, ours one higher).</summary>
		public const int CannotTalkString = 0 + 1;

		/// <summary>"You get no response." (block 7, entry 1, ours one higher).</summary>
		public const int NoResponseString = 1 + 1;

		/// <summary>The conversation block (7).</summary>
		public const int ConversationBlock = 7;

		/// <summary>The talk at pOThing (null: nothing under the pointer). True when a conversation opened.</summary>
		public bool TalkTo(UWObject pOThing)
		{
			IUWUseScene lIScene = mOSession.Use.Scene;
			IUWConversationVariant lIVariant = mOSession.Game.Conversation;

			if (lIScene == null)
				return false;

			if (pOThing == null)
			{
				if (lIVariant.NothingToTalkString > 0)
					lIScene.Say(lIVariant.NothingToTalkString);
				else
					fSayConversationLine(lIScene, CannotTalkString);

				return false;
			}

			UWObject lOPartner = lIVariant.TalkBefore(mOSession, lIScene, pOThing, out bool lbDone);

			if (lbDone)
				return false;

			UWTalkRules.AnswerEnum leAnswer = UWTalkRules.Answer(lOPartner, mOSession.World.Data != null
				? mOSession.World.Data.Conversations : null, UWSessionPlayer.IsTimeFrozen, lIVariant, out int liSlot);

			if (leAnswer != UWTalkRules.AnswerEnum.Talks)
			{
				fSayConversationLine(lIScene, leAnswer == UWTalkRules.AnswerEnum.NotACreature ? CannotTalkString : NoResponseString);
				return false;
			}

			return lIScene.OpenConversation((UWNpc)lOPartner, liSlot);
		}

		private void fSayConversationLine(IUWUseScene pIScene, int piIndex)
		{
			string lsLine = UWText.Block(mOSession.World.Data, ConversationBlock, piIndex, string.Empty);

			if (!string.IsNullOrWhiteSpace(lsLine))
				pIScene.SayLine(lsLine.TrimEnd('\r', '\n'));
		}
	}
}
