using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHETHER A CREATURE ANSWERS, PINNED: the first game's UWClickRules.CreatureAnswers and the second game's
    /// UWTalkRulesUw2.Answer over every goal, target, attitude, ally bit and a set of whoamis (the always-answering ones,
    /// the mute 255, plain ones), each game with its own variant, kept in Pins/talk-answer.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckTalkAnswerPin(CheckContext context)
        {
            Check.Group("Whether a creature answers (both games' tests over every case)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int[] whoamis = { 0, 5, 0x16, 0x8E, 0xE7, 0x40, 0xFF };
            UWGameSession before = Session;

            try
            {
                foreach (int who in whoamis)
                {
                    StringBuilder uw1 = new StringBuilder();
                    StringBuilder uw2 = new StringBuilder();

                    for (int goal = 0; goal < 16; goal++)
                    {
                        for (int target = 0; target < 3; target++)
                        {
                            for (int attitude = 0; attitude < 4; attitude++)
                            {
                                foreach (bool ally in new[] { false, true })
                                {
                                    uw1.Append(UWClickRules.CreatureAnswers(who, goal, target, attitude, ally, Session.Game.Conversation) ? '1' : '0');

                                    UWNpc npc = new UWNpc(0x44)
                                    {
                                        ID = 0x44,
                                        WhoAmI = (byte)who,
                                        Goal = (byte)goal,
                                        GTarg = (byte)target,
                                        Attitude = (byte)attitude,
                                        IsAlly = ally
                                    };

                                    uw2.Append((int)new UWTalkRules(UWGameProfiles.Uw2).Answer(npc, null, false, out int _));
                                }
                            }
                        }
                    }

                    now["uw1 whoami " + who.ToString("X2")] = uw1.ToString();
                    now["uw2 whoami " + who.ToString("X2")] = uw2.ToString();
                }
            }
            finally
            {
                Session = before;
            }

            ComparePins(context, "talk-answer.txt", "talk answer", now, key => key.Substring(0, 3));
        }
    }
}
