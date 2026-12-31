using System.Collections.Generic;
using System.IO;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The input facade's table of actions (UWActionTable) held against the maps as Unity builds them - the recording
    /// of the editor check UWInputLockCheck, Tools/Fixtures/input/typing-lock.expected.txt. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string TypingLockFixture = "Tools/Fixtures/input/typing-lock.expected.txt";

        /// <summary>One line of the recording: map, action, binding count, silent while typing.</summary>
        private struct RecordedAction
        {
            public string Map;

            public string Action;

            public int Bindings;

            public bool Silent;
        }

        /// <summary>The recording's two sections (not typing, typing), null outside the source tree or
        /// without the file.</summary>
        private static List<RecordedAction>[] ReadTypingLockFixture()
        {
            string root = CheckContext.ProjectRoot;

            if (root == null)
                return null;

            string path = Path.Combine(root, TypingLockFixture.Replace('/', Path.DirectorySeparatorChar));

            if (!File.Exists(path))
                return null;

            List<RecordedAction>[] sections = { new List<RecordedAction>(), new List<RecordedAction>() };
            int section = -1;

            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();

                if (line.Length == 0)
                    continue;

                if (line.StartsWith("===="))
                {
                    section = line == "==== typing" ? 1 : 0;
                    continue;
                }

                // "Map|Action (bindings) free|silent"
                int bar = line.IndexOf('|');
                int open = line.IndexOf(" (");
                int close = line.IndexOf(") ");

                if (section < 0 || bar < 0 || open < bar || close < open)
                    continue;

                sections[section].Add(new RecordedAction
                {
                    Map = line.Substring(0, bar),
                    Action = line.Substring(bar + 1, open - bar - 1),
                    Bindings = int.Parse(line.Substring(open + 2, close - open - 2)),
                    Silent = line.Substring(close + 2) == "silent"
                });
            }

            return sections;
        }

        /// <summary>
        /// Every UWAct names an action of the maps UWControls builds, in their order, and every
        /// action of those maps has its UWAct - the same map and action strings settings.json keeps its
        /// rebinds under ("Map|Action|BindingIndex|path"), so no action is renamed.
        /// </summary>
        private static void CheckActionTable()
        {
            Check.Group("Action table (UWAct, UWActionTable - cleanup step 7.4)");

            List<string> table = new List<string>();
            HashSet<string> unique = new HashSet<string>();

            for (int actIndex = 0; actIndex < UWActionTable.Count; actIndex++)
            {
                UWAct act = (UWAct)actIndex;
                string key = UWActionTable.MapOf(act) + "|" + UWActionTable.NameOf(act);

                table.Add(key);
                unique.Add(key);

                UWAct found;

                if (!UWActionTable.TryFind(UWActionTable.MapOf(act), UWActionTable.NameOf(act), out found) || found != act)
                    Check.Fail("act found by its map and name: " + act, "found " + found);
            }

            Check.Int("each map and name once", unique.Count, UWActionTable.Count);
            Check.Str("the noclip map's walk", UWActionTable.MapOf(UWAct.NoclipMove) + "|" + UWActionTable.NameOf(UWAct.NoclipMove), "Noclip|Move");
            Check.Str("the debug map's overlay key", UWActionTable.MapOf(UWAct.ToggleOverlay) + "|" + UWActionTable.NameOf(UWAct.ToggleOverlay), "Debug|ToggleOverlay");
            Check.Str("the action bar's last slot", UWActionTable.NameOf(UWActionTable.ModernSlot(9)), "ModernSlot10");

            UWAct none;

            Check.Bool("no act for an action no map has", UWActionTable.TryFind("Player", "NoSuchAction", out none), false);

            List<RecordedAction>[] recorded = ReadTypingLockFixture();

            if (recorded == null)
            {
                Check.Pass("the maps as recorded", "skipped - " + TypingLockFixture + " not found (outside the source tree)");
                return;
            }

            List<string> maps = new List<string>();

            foreach (RecordedAction action in recorded[0])
                maps.Add(action.Map + "|" + action.Action);

            Check.Int("as many acts as the maps have actions", table.Count, maps.Count);
            Check.Str("the acts in the maps' order", string.Join(", ", table), string.Join(", ", maps));
        }

        /// <summary>
        /// The input contexts (UWInputContexts) give the answers of
        /// UWControlScheme. THE TYPING LOCK'S SET: the actions the TextEntry context
        /// silences are exactly those the recording found silent while typing (52 Player actions, four noclip ones, the whole debug map),
        /// the others stay free (who locks is InputLayers' group). And what blocks the world and the inventory
        /// (UWControlScheme.IsWorldInputBlocked, IsInventoryInputBlocked), and which context lies on top.
        /// </summary>
        private static void CheckInputContexts()
        {
            Check.Group("Input contexts (UWInputContexts, the typing lock - cleanup step 7.4)");

            List<RecordedAction>[] recorded = ReadTypingLockFixture();

            if (recorded == null)
                Check.Pass("the typing lock's set as recorded", "skipped - " + TypingLockFixture + " not found (outside the source tree)");
            else
            {
                List<string> silentNow = new List<string>();
                List<string> silentRecorded = new List<string>();
                List<string> freeRecorded = new List<string>();

                for (int actIndex = 0; actIndex < UWActionTable.Count; actIndex++)
                {
                    UWAct act = (UWAct)actIndex;

                    if (UWInputContexts.Silences(UWInputContext.World | UWInputContext.TextEntry, act))
                        silentNow.Add(UWActionTable.MapOf(act) + "|" + UWActionTable.NameOf(act));

                    if (UWInputContexts.Silences(UWInputContext.World | UWInputContext.UiModal | UWInputContext.Conversation
                        | UWInputContext.ScreenMenu | UWInputContext.Cutscene, act))
                        Check.Fail("only TextEntry silences: " + act, "silent without it");
                }

                foreach (RecordedAction action in recorded[1])
                {
                    if (action.Silent)
                        silentRecorded.Add(action.Map + "|" + action.Action);
                    else
                        freeRecorded.Add(action.Map + "|" + action.Action);
                }

                Check.Int("silent while typing: as many as recorded", silentNow.Count, silentRecorded.Count);
                Check.Str("silent while typing: the recorded set", string.Join(", ", silentNow), string.Join(", ", silentRecorded));
                Check.Str("free while typing (recorded)", string.Join(", ", freeRecorded),
                    "Player|Look, Player|LookStick, Player|CursorDrag, Player|Interact, Player|ToggleHelp, Player|ModernAttack, "
                    + "Player|PadBack, Player|PadJump, Player|PadCast, Player|PadSlotPrevious, Player|PadSlotNext, Player|PadSlotUse, "
                    + "Player|PadPointer, Player|PadClick, Player|PadContext, Noclip|Look");

                foreach (RecordedAction action in recorded[0])
                {
                    if (action.Silent)
                        Check.Fail("nothing silent without typing: " + action.Map + "|" + action.Action, "silent in the recording");
                }
            }

            // What blocks the world and the inventory: a modal hold (a menu, the remote view, asleep)
            // both, a conversation the world only - the inventory trades.
            Check.Bool("world alone: the world goes on", UWInputContexts.BlocksWorld(UWInputContext.World), false);
            Check.Bool("world alone: the inventory goes on", UWInputContexts.BlocksInventory(UWInputContext.World), false);
            Check.Bool("modal: the world stops", UWInputContexts.BlocksWorld(UWInputContext.World | UWInputContext.UiModal), true);
            Check.Bool("modal: the inventory stops", UWInputContexts.BlocksInventory(UWInputContext.World | UWInputContext.UiModal), true);
            Check.Bool("conversation: the world stops", UWInputContexts.BlocksWorld(UWInputContext.World | UWInputContext.Conversation), true);
            Check.Bool("conversation: the inventory goes on", UWInputContexts.BlocksInventory(UWInputContext.World | UWInputContext.Conversation), false);
            Check.Bool("typing alone blocks no world", UWInputContexts.BlocksWorld(UWInputContext.World | UWInputContext.TextEntry), false);

            Check.Str("top: typing over a conversation",
                UWInputContexts.Top(UWInputContext.World | UWInputContext.Conversation | UWInputContext.TextEntry).ToString(), "TextEntry");
            Check.Str("top: a cutscene over everything",
                UWInputContexts.Top(UWInputContext.World | UWInputContext.UiModal | UWInputContext.Cutscene | UWInputContext.TextEntry).ToString(), "Cutscene");
            Check.Str("top: the world alone", UWInputContexts.Top(UWInputContext.World).ToString(), "World");
        }
    }
}
