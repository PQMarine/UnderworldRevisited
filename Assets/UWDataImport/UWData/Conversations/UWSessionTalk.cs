#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE TALK: the conversation's screen, one per game's front end. The conversation itself, the player's
    /// numbers and the world are the session's (UWConversationSession). Without a port no conversation opens and a look at a
    /// traded thing shows nothing.
    /// </summary>
    public interface IUWTalkPort
    {
        /// <summary>Whether a conversation can open now: the screen is there and no talk is open.</summary>
        bool CanOpen { get; }

        /// <summary>The conversation with the partner (null: nobody in the world) on its slot opens (newscr(4)); false when it
        /// cannot.</summary>
        bool Open(UWNpc? partner, int slot);

        /// <summary>The full look description of a thing in the trade area ("You see ..."); null when the front end has shown
        /// it itself or there is none.</summary>
        string? DescribeItem(UWObject item, int detail);

        /// <summary>Shows a look text for a moment in the answer scroll without writing it into the conversation. False if
        /// there is no such place; the conversation then prints it as a line.</summary>
        bool ShowLookText(string text);
    }

    /// <summary>
    /// TALKTO (uw1 conv/CONVERSE.C:117, uw2 :95), one for both games: the game's own things first
    /// (IUWConversationVariant.TalkBefore - the first game's shrine chants and its texture map object's princess, the
    /// second game's wisp speaks through its stand-in), then anything not a creature "You cannot talk to that!", the second
    /// game's silent goal 15 and stopped time, the refusal (UWClickRules.CreatureAnswers), the conversation's slot by ONE
    /// formula (whoami, or 0x100 + the creature's class for whoami 0) and its code in the conversation file; else "You get no
    /// response.". The conversation opens through the port (IUWTalkPort). The player's talk, a conversation trap's and a critter's that
    /// comes to talk all come here.
    /// </summary>
    public sealed class UWSessionTalk
    {
        private readonly UWGameSession _session;

        public UWSessionTalk(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>"You cannot talk to that!" (block 7, entry 0, ours one higher).</summary>
        public const int CannotTalkString = 0 + 1;

        /// <summary>"You get no response." (block 7, entry 1, ours one higher).</summary>
        public const int NoResponseString = 1 + 1;

        /// <summary>The conversation block (7).</summary>
        public const int ConversationBlock = 7;

        /// <summary>The talk at obj (null: nothing under the pointer). True when a conversation opened.</summary>
        public bool TalkTo(UWObject obj)
        {
            IUWConversationVariant variant = _session.Game.Conversation;
            UWConversationFacts facts = _session.Game.Facts.Conversation;

            if (obj == null)
            {
                _session.Presentation.AddGeneralMessage(facts.NothingToTalkString);

                return false;
            }

            UWObject partner = variant.TalkBefore(_session, obj, out bool done);

            if (done)
                return false;

            UWTalkRules.AnswerEnum answer = _session.TalkRules.Answer(partner, _session.World.Data != null
                ? _session.World.Data.GameData.Conversations : null, _session.PlayerState.IsTimeFrozen, out int slot);

            if (answer != UWTalkRules.AnswerEnum.Talks)
            {
                SayConversationLine(answer == UWTalkRules.AnswerEnum.NotACreature ? CannotTalkString : NoResponseString);
                return false;
            }

            return _session.Ports.Talk != null && _session.Ports.Talk.Open((UWNpc)partner, slot);
        }

        /// <summary>Whether a conversation can open now (IUWTalkPort.CanOpen); not without a port.</summary>
        public bool CanOpen => _session.Ports.Talk != null && _session.Ports.Talk.CanOpen;

        /// <summary>A talk the player did not ask for - a creature's own, a trap's: TalkTo as for a click (crit_talk and
        /// gronkify_talkto_player call it too), unless a conversation runs.</summary>
        public bool TryTalkTo(UWObject npc)
        {
            return npc != null && CanOpen && TalkTo(npc);
        }

        /// <summary>A conversation without a partner in the world - the talking door (a_do trap 42), whose conversation slot
        /// is hard-wired and belongs to no NPC -, unless one runs.</summary>
        public bool TryBegin(int slot)
        {
            return CanOpen && _session.Ports.Talk != null && _session.Ports.Talk.Open(null, slot);
        }

        private void SayConversationLine(int index)
        {
            string line = _session.Texts.Block(ConversationBlock, index, string.Empty);

            if (!string.IsNullOrWhiteSpace(line))
                _session.Presentation.AddMessage(line.TrimEnd('\r', '\n'));
        }
    }
}
