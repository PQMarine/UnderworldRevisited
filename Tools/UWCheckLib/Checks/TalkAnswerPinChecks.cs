using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// WHETHER A CREATURE ANSWERS, PINNED (cleanup plan 2 phase B step 11, its tenth cluster, 2026-11-29): the first game's
    /// UWClickRules.CreatureAnswers and the second game's UWTalkRulesUw2.Answer over every goal, target, attitude, ally bit
    /// and a set of whoamis (the always-answering ones, the mute 255, plain ones), each game with its own variant, kept
    /// in Pins/talk-answer.txt. Recorded before the second game's answer took the shared test.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckTalkAnswerPin(CheckContext pOContext)
        {
            Check.Group("Whether a creature answers (both games' tests over every case)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int[] liWhoamis = { 0, 5, 0x16, 0x8E, 0xE7, 0x40, 0xFF };
            UWGameSession lOBefore = UWGameSession.Current;

            try
            {
                foreach (int liWho in liWhoamis)
                {
                    StringBuilder lOUw1 = new StringBuilder();
                    StringBuilder lOUw2 = new StringBuilder();

                    for (int liGoal = 0; liGoal < 16; liGoal++)
                    {
                        for (int liTarget = 0; liTarget < 3; liTarget++)
                        {
                            for (int liAttitude = 0; liAttitude < 4; liAttitude++)
                            {
                                foreach (bool lbAlly in new[] { false, true })
                                {
                                    lOUw1.Append(UWClickRules.CreatureAnswers(liWho, liGoal, liTarget, liAttitude, lbAlly) ? '1' : '0');

                                    UWNpc lONpc = new UWNpc(0x44)
                                    {
                                        ID = 0x44,
                                        NPCwhoami = (byte)liWho,
                                        NPCGoal = (byte)liGoal,
                                        NPCGTarg = (byte)liTarget,
                                        NPCAttitude = (byte)liAttitude,
                                        NPCIsAlly = lbAlly
                                    };

                                    lOUw2.Append((int)UWTalkRulesUw2.Answer(lONpc, null, false, UWGameProfiles.Uw2.Conversation, out int _));
                                }
                            }
                        }
                    }

                    lONow["uw1 whoami " + liWho.ToString("X2")] = lOUw1.ToString();
                    lONow["uw2 whoami " + liWho.ToString("X2")] = lOUw2.ToString();
                }
            }
            finally
            {
                UWGameSession.MakeCurrent(lOBefore);
            }

            fComparePins(pOContext, "talk-answer.txt", "talk answer", lONow, psKey => psKey.Substring(0, 3));
        }
    }
}
