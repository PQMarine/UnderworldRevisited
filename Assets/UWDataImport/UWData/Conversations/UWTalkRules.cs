#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHO ANSWERS A TALK, both games (TalkTo, uw1 conv/CONVERSE.C:117, uw2 :95): anything not a
    /// creature cannot be talked to; in the second game a critter with goal 15, or any critter while time stands still,
    /// gives no response (UWConversationFacts.StillnessSilences); otherwise the game's always-answering whoami talk,
    /// and a critter turned against the player or the mute whoami 0xFF only with goal 10 (UWClickRules.CreatureAnswers).
    /// The conversation is the whoami's slot, or 0x100 + the creature's class for whoami 0, and must exist in the
    /// conversation file with code.
    /// </summary>
    public sealed class UWTalkRules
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

        private readonly IUWGameProfile _game;

        /// <summary>The talk of one game (UWGameSession.TalkRules).</summary>
        public UWTalkRules(IUWGameProfile game)
        {
            _game = game;
        }

        /// <summary>The slot a creature talks with: its whoami, or the slot of its class.</summary>
        public int SlotOf(UWNpc npc)
        {
            return npc.WhoAmI != 0 ? npc.WhoAmI : GenericFirstSlot + (npc.ID & ClassMask);
        }

        /// <summary>Whether this thing will answer; slot its conversation. conversations null skips the test that the
        /// slot exists.</summary>
        public AnswerEnum Answer(UWObject obj, UWConversations? conversations, bool timeStands, out int slot)
        {
            IUWConversationVariant variant = _game.Conversation;

            slot = 0;

            UWNpc? npc = obj as UWNpc;

            if (npc == null || !UWObjectIds.IsCreature(npc.ID))
                return AnswerEnum.NotACreature;

            if (_game.Facts.Conversation.StillnessSilences && (npc.Goal == SilentGoal || timeStands))
                return AnswerEnum.NoResponse;

            if (!UWClickRules.CreatureAnswers(npc.WhoAmI, npc.Goal, npc.GTarg, npc.Attitude, npc.IsAlly, variant))
                return AnswerEnum.NoResponse;

            slot = SlotOf(npc);

            if (conversations != null)
            {
                UWConversations.Conversation? conversation = slot < conversations.SlotCount ? conversations.GetConversation(slot) : null;

                if (conversation == null || conversation.Code.Length == 0)
                    return AnswerEnum.NoResponse;
            }

            return AnswerEnum.Talks;
        }
    }
}
