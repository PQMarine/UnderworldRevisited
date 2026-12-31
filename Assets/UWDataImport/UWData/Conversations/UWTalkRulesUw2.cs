#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S OWN TALK: a wisp is talked to through talk_to_disembodied(0x30), its
    /// stand-in; the nothing line. Who answers is the shared UWTalkRules'.
    /// </summary>
    public static class UWTalkRulesUw2
    {
        /// <summary>The object a wisp stands for, the body talk_to_disembodied makes for it, and that body's
        /// conversation, attitude and goal.</summary>
        public const int WispId = 0x1CD;

        public const int WispBodyId = 0x40;

        public const int WispWhoami = 0x30;

        public const int WispAttitude = 3;

        public const int WispGoal = 10;

        /// <summary>look_nothing's game_sprint(how + 0xA6) when the pointer is on nothing (ui/INTERACT.C): how is
        /// 0 use, 2 look, 3 get, 4 talk.</summary>
        public const int NothingFirstString = 0xA6;

        public const int NothingTalk = 4;

        public static bool IsWisp(UWObject obj)
        {
            return obj != null && obj.ID == WispId;
        }

        /// <summary>talk_to_disembodied (event/WORLDEV.C): the wisp is no creature, so a rotworm is made with its
        /// conversation, friendly and come to talk, talked to and forgotten.</summary>
        public static UWNpc WispSpeaker()
        {
            return new UWNpc(WispBodyId)
            {
                ID = WispBodyId,
                WhoAmI = WispWhoami,
                Attitude = WispAttitude,
                Goal = WispGoal
            };
        }
    }
}
