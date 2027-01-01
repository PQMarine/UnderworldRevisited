using System.Collections.Generic;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What the conversation checks talk through: the virtual machine's host that only listens (UWConversationVM.IHost), and
    /// a conversation begun in a fake world.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// A conversation host that only listens, for running a script's routine or a few
        /// hand-made words: what is said is kept, the quest flags read 0 and are not written,
        /// an unknown function answers 0. Random answers 1, or with RollDice a roll of 1 to n on
        /// the session's generator.
        /// </summary>
        private sealed class FakeScriptHost : UWConversationVM.IHost
        {
            private readonly CheckContext _context;

            public FakeScriptHost(CheckContext context)
            {
                _context = context;
            }

            public readonly List<string> Said = new List<string>();

            /// <summary>Each call as it arrived: the quests read and set, the host's own functions with their values.</summary>
            public readonly List<string> Calls = new List<string>();

            /// <summary>Roll Random on the session's generator instead of answering 1.</summary>
            public bool RollDice;

            public void Say(string text) { Said.Add(text); }

            public void Print(string text) { }

            public int GetQuest(int flag)
            {
                Calls.Add("get " + flag);
                return 0;
            }

            public void SetQuest(int flag, int value) { Calls.Add("set " + flag + " " + value); }

            public int Random(int maximum)
            {
                if (!RollDice)
                    return 1;

                return maximum <= 0 ? 0 : _context.Session.Random.Next(1, maximum + 1);
            }

            public int CallUnknown(string name, int functionId, IReadOnlyList<int> arguments,
                IReadOnlyList<int> addresses, UWConversationVM vm)
            {
                Calls.Add(name + " " + string.Join(" ", arguments));
                return 0;
            }
        }

        /// <summary>A conversation in a FakeWorld over the given level, its number the level's own (0 without one). The
        /// player is the session's: none while its vitals have not begun.</summary>
        private UWConversationSession TalkOn(UWLevel level, DataImport data, UWNpc npc, int slot)
        {
            return TalkIn(new FakeWorld(_context) { Level = level, LevelIndex = (level != null ? level.LevelNumber : 0) - 1 }, data, npc, slot);
        }

        /// <summary>A conversation in a world the check holds - to read what the conversation did to it. The conversation keeps
        /// the world it began in, so the session has its own again at once.</summary>
        private UWConversationSession TalkIn(FakeWorld world, DataImport data, UWNpc npc, int slot)
        {
            Session.World.UseWorldForChecks(world);

            try
            {
                return new UWConversationSession(data, npc, slot, Session);
            }
            finally
            {
                Session.World.UseWorldForChecks(null);
            }
        }
    }
}
