#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A running conversation: connects the virtual machine (UWConversationVM) with the
    /// game and keeps the history that the display shows.
    ///
    /// This class is the host of the machine. Before the start it fills the imported
    /// game globals from NPC and player, receives the output during the conversation,
    /// and at the end writes back what the NPC should remember - attitude and whether you have
    /// already talked to each other.
    ///
    /// ENGINE-FREE: the player's numbers (UWConversationPlayer), the world and the inventory are the game session's, the
    /// world the one it began in; a look at a traded thing goes through the talk's port (IUWTalkPort).
    /// UWConversationView only shows what this class keeps.
    /// </summary>
    public partial class UWConversationSession : UWConversationVM.IHost
    {
        /// <summary>One line of the history.</summary>
        public struct Line
        {
            /// <summary>The NPC speaks. Otherwise it is a message without a speaker, or a
            /// reply the player already chose.</summary>
            public bool IsNpc;

            public bool IsPlayer;

            public string Text;

            /// <summary>The typed answer said again by the script (TryReprint) in the second game: it comes as a
            /// say does, after the wait, and keeps its line even when it is empty.</summary>
            public bool IsReprint;

            /// <summary>No text but switch_pic's change of the portrait at this place of the history: its whoami, or
            /// 0x100 + a generic head; 0 on a line of text.</summary>
            public int Picture;
        }

        private readonly DataImport? _data;

        private readonly UWNpc? _npc;

        /// <summary>The player's numbers.</summary>
        private readonly UWConversationPlayer _player;

        /// <summary>The world the conversation takes place in; null without one (a check without a level).</summary>
        private readonly IUWWorld? _world;

        /// <summary>The game the conversation runs in: its rule set and random source.</summary>
        private readonly UWGameSession _game;

        private readonly UWConversations.Conversation? _conversation;

        private readonly UWConversationVM? _vm;

        private UWConversationVM Vm => _vm ?? throw new InvalidOperationException("The slot holds no conversation: nothing runs.");

        private readonly List<Line> _lines = new List<Line>();

        /// <summary>The import id of "gronk_door" (see GronkDoor). CallUnknown looks the name up; the
        /// dispatch-coverage check proves that every conversation imports gronk_door under this id.</summary>
        public const int GronkDoorFunction = 0x0025;

        /// <summary>The creature goal "attack" - the same number as UWCritter.GoalAttack on the
        /// Unity side.</summary>
        private const int GoalAttack = UWNpc.GoalAttack;

        /// <summary>
        /// The string number under which the player character's name is found. The conversations
        /// insert it via "@GS8" - the imported global play_name holds a
        /// string number. The reference appends the name to the string block for this; here it is
        /// a number that no block reaches, and GetConversationString knows it.
        /// </summary>
        private const int PlayerNameString = 30000;

        /// <summary>From this whoami on get_name ignores the personal name (who &lt; 0xF0).</summary>
        private const int FirstUnnamedWhoami = 0xF0;

        /// <summary>The trade, see UWConversationTrade. Null without a conversation partner.</summary>
        public UWConversationTrade? Trade { get; private set; }

        /// <summary>What has been said so far, oldest line first.</summary>
        public IReadOnlyList<Line> Lines
        {
            get { return _lines; }
        }

        /// <summary>The reply options currently open. Empty when no
        /// choice is pending.</summary>
        public IReadOnlyList<string> Choices
        {
            get
            {
                if (!_lizard || _game.Program.LizardWords == UWLizardWordsEnum.Off)
                    return Vm.PendingChoices;

                // Built anew only when the answers or the knowledge changed (the views ask every frame). The VM
                // clears and refills ONE list for every menu, so the answers themselves are compared: otherwise a next
                // menu with as many answers would show the last one's (Sseetharee).
                if (!SameChoices() || _choicesVersion != _game.Knowledge.Version || _choicesMode != _game.Program.LizardWords)
                {
                    _choicesSource.Clear();
                    _choicesSource.AddRange(Vm.PendingChoices);
                    _choicesVersion = _game.Knowledge.Version;
                    _choicesMode = _game.Program.LizardWords;
                    _choicesShown.Clear();

                    foreach (string choice in Vm.PendingChoices)
                        _choicesShown.Add(Shown(choice));
                }

                return _choicesShown;
            }
        }

        /// <summary>The reply options as the script gives them, without the lizard words' meanings.</summary>
        public IReadOnlyList<string> RawChoices => _vm != null ? _vm.PendingChoices : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>A lizardman's conversation (GitHub issue 20): its lines and answers show the lizard words'
        /// meanings as the setting says (UWLizardWords) - on display only.</summary>
        private readonly bool _lizard;

        /// <summary>The VM's answers the shown list was made from.</summary>
        private readonly List<string> _choicesSource = new List<string>();

        private bool SameChoices()
        {
            List<string> pending = Vm.PendingChoices;

            if (pending.Count != _choicesSource.Count)
                return false;

            for (int i = 0; i < pending.Count; i++)
            {
                if (!string.Equals(pending[i], _choicesSource[i], StringComparison.Ordinal))
                    return false;
            }

            return true;
        }

        private int _choicesVersion;

        private UWLizardWordsEnum _choicesMode;

        private readonly List<string> _choicesShown = new List<string>();

        /// <summary>A line as shown: in a lizardman's conversation with the words' meanings.</summary>
        private string Shown(string text)
        {
            return _lizard ? UWLizardWords.Shown(_game.Program.LizardWords, text, _game.Knowledge) : text;
        }

        public string PartnerName { get; private set; }

        public bool IsFinished { get; private set; }

        /// <summary>Set when the machine aborted. For debugging only.</summary>
        public string? Error { get; private set; }

        /// <summary>Functions the conversation called that do not exist yet -
        /// the same list as in the test run, here for observation in game.</summary>
        public readonly List<string> MissingFunctions = new List<string>();

        /// <param name="host">The game around the conversation. May be null for a bare test
        /// run: the conversation then has no player, no world and no inventory.</param>
        /// <param name="game">The running game: the barter's rules and the script's random.</param>
        public UWConversationSession(DataImport? data, UWNpc? npc, int slot,
            UWGameSession game)
        {
            _data = data;
            _npc = npc;
            _player = new UWConversationPlayer(game);
            _world = game.World.LevelWorld;
            _game = game;

            _conversation = data != null
                ? data.GameData.Conversations.GetConversation(slot)
                : null;

            PartnerName = GetPartnerName(slot);
            _lizard = FileUw2 == null && UWLizardWords.IsLizardConversation(slot);

            // THE NAME UNDER THE PORTRAIT is get_name's (GAMESTRN.C): a creature with
            // a whoami of 1 to 0xEF shows its personal name from block 7 - and NOTHING when that is
            // empty; the others (whoami 0, the generic conversations from 256, and 0xF0 on) show
            // their object name, for the wisp "Wisp".
            // The second game's get_name falls through to the object's name when the personal one is empty.
            if (npc != null && (npc.WhoAmI == 0 || npc.WhoAmI >= FirstUnnamedWhoami
                || (FileUw2 != null && string.IsNullOrEmpty(PartnerName))))
                PartnerName = GetObjectName(npc.ID);

            if (_conversation == null || data == null)
            {
                IsFinished = true;
                Error = "No conversation in slot " + slot + ".";

                return;
            }

            _vm = new UWConversationVM(_conversation, this,
                index => GetConversationString(_conversation.StringBlock, index), _game.Rules.Deviations.ConversationPatches);

            // What the partner says can teach a mantra or a spell (GitHub issue 19) - the first game's
            // conversations; their strings stand one higher in our numbering.
            if (FileUw2 == null)
                _vm.Said = index => _game.Knowledge.SawString(_conversation.StringBlock, index + 1,
                    _conversation.StringBlock == UWKnowledgeSources.DoorStringBlock ? UWKnowledgeSources.DoorWho : PartnerName);

            // THE SECOND GAME'S TEACHERS for the help (UWTrainersUw2): a conversation that can advance a skill is
            // remembered as met, with its level and the name shown.
            if (FileUw2 != null && npc != null && data.GameData.TrainersUw2.Teaches(slot))
                _game.Knowledge.MetTeacher(slot, DungeonLevel, PartnerName);

            // First the memory, then the globals on top - like the reference.
            _memoryWords = data.Session.ConversationMemory != null ? data.Session.ConversationMemory.GetWords(slot) : null;
            _vm.LoadMemory(_memoryWords);

            SetGlobals(slot);

            // Even without a creature (Garamon's ghost): the player's trade area accepts goods,
            // as in the original. The trade functions check the
            // partner for null themselves.
            Trade = new UWConversationTrade(data, npc, _player, _world,
                stringIndex => Say(GetConversationString(_conversation.StringBlock, stringIndex)),
                PlayerSay, RegisterString, game);

            // The partner's inventory, rolled once before the script runs (Converse,
            // UnderworldExhumed conv/CONVERSE.C:329-330) - see UWConversationPartnerGoods.GenerateInventory.
            Trade.PartnerGoods.GenerateInventory();
        }

        /// <summary>The memory of this conversation, see UWConversationGlobals.</summary>
        private int[]? _memoryWords;

        /// <summary>Texts that only come into being during the conversation (identify_inv describes an item),
        /// under numbers above all blocks.</summary>
        private readonly Dictionary<int, string> _dynamicStrings = new Dictionary<int, string>();

        private int _nextDynamicString = PlayerNameString + 1;

        /// <summary>Gives a text a string number that GetConversationString knows.</summary>
        public int RegisterString(string text)
        {
            int number = _nextDynamicString++;

            _dynamicStrings[number] = text ?? string.Empty;

            return number;
        }

        /// <summary>An item on the player's own side of the trade area: 1 + Lore against 15, rolled
        /// anew and kept nowhere (ovr095_683, see UWItemDescriptions.DetailFromLoreCheck).</summary>
        public void LookAtOwnTradeItem(UWObject item)
        {
            int lore = _player.GetSkill(UWSkill.Lore);

            LookAt(item, 1 + (int)_game.SkillCheck.Check(lore, _game.Rules.Trade.Lore.OwnTarget));
        }

        /// <summary>An item on the partner's side: 2 on a success of Lore against 20, else 1.</summary>
        public void LookAtPartnerTradeItem(UWObject item)
        {
            int lore = _player.GetSkill(UWSkill.Lore);

            LookAt(item, UWSkillCheck.IsSuccess(_game.SkillCheck.Check(lore, _game.Rules.Trade.Lore.PartnerTarget)) ? 2 : 1);
        }

        /// <summary>Describes an item of the trade area in the history - the right click there.
        /// </summary>
        public void LookAt(UWObject item, int detail = UWItemDescriptions.DetailFromLoreCheck)
        {
            IUWTalkPort? port = _game.Ports.Talk;

            if (item == null || port == null)
                return;

            string? text = port.DescribeItem(item, detail);

            if (text == null || text.Length == 0)
                return;

            // Shown for a moment in the answer scroll, not written into the conversation (see
            // UWConversationScreen.ShowLookText) - where there is no such place, as a line.
            if (!port.ShowLookText(text))
                Print(text);
        }

        /// <summary>Runs the conversation until it needs a reply or ends.</summary>
        public void Advance()
        {
            if (IsFinished || _vm == null)
                return;

            UWConversationVM.RunState state;

            // A FAILING GAME FUNCTION ENDS THE CONVERSATION instead of leaving it stuck with no way
            // out, Escape included; the error is the machine's, as for a fault in the script.
            try
            {
                state = _vm.Run();
            }
            catch (Exception exception)
            {
                Error = exception.ToString();
                state = UWConversationVM.RunState.Failed;
            }

            if (state == UWConversationVM.RunState.AwaitingChoice)
                return;

            if (state == UWConversationVM.RunState.AwaitingInput)
            {
                IsAskingText = true;
                return;
            }

            if (state == UWConversationVM.RunState.Failed && Error == null)
                Error = _vm.Error;

            IsFinished = true;

            WriteBackGlobals();

            if (Trade != null)
                Trade.EndConversation();
        }

        /// <summary>The conversation waits for typed text (babl_ask) - such as a
        /// password or a name. Answered with SupplyText.</summary>
        public bool IsAskingText { get; private set; }

        /// <summary>The typed reply, into the machine AS TYPED (getInputText_ovr103_1117,
        /// CONVERSE.C: the text goes into the dynamic string unchanged; compare and
        /// contains ignore case, so the logic is the same either way). So conversation 187's echo of the
        /// typed word keeps its case.</summary>
        public void SupplyText(string text)
        {
            if (!IsAskingText || _vm == null)
                return;

            IsAskingText = false;

            string answer = text ?? string.Empty;

            // babl_ask writes nothing into the history in either game (uw1 and uw2 conv/CONVERSE.C getInputText): the answer
            // stays in the answer scroll, and the script says it again or not (TryReprint). After Escape only the script's
            // "???" stands there.

            _vm.SupplyTypedInput(RegisterString(answer));

            Advance();
        }

        /// <summary>Answers the open choice, one-based.</summary>
        public void Choose(int choice)
        {
            if (IsFinished || _vm == null || _vm.PendingChoices.Count == 0)
                return;

            if (choice < 1 || choice > _vm.PendingChoices.Count)
                return;

            _lines.Add(new Line { IsPlayer = true, Text = Shown(_vm.PendingChoices[choice - 1]) });
            _playerSpokeLast = true;

            _vm.SupplyChoice(choice);

            Advance();
        }

        /// <summary>Aborts the conversation without playing it to the end.</summary>
        public void Abort()
        {
            if (IsFinished)
                return;

            IsFinished = true;

            WriteBackGlobals();

            if (Trade != null)
                Trade.EndConversation();
        }

        public void Say(string text)
        {
            _playerSpokeLast = false;

            if (TryReprint(text))
                return;

            _lines.Add(new Line { IsNpc = true, Text = Shown(text) });
        }

        /// <summary>A line the game speaks as the player's own (play_say, CONVERSE.C): the appraisal
        /// of do_judgement. The echo of a chosen answer goes the same way (Choose).</summary>
        public void PlayerSay(string text)
        {
            _playerSpokeLast = true;
            _lines.Add(new Line { IsPlayer = true, Text = Shown(text) });
        }

        /// <summary>convo_say_flag (CONVERSE.C): the player's line came last - the echo of a chosen
        /// answer or play_say set it, the partner's say clears it; narration (print) and a typed
        /// answer leave it as it is.</summary>
        private bool _playerSpokeLast;

        /// <summary>The partner was left hostile: the script's npc_attitude was 0 at the end
        /// (update_converse_data's answer).</summary>
        private bool _leftHostile;

        /// <summary>
        /// HOW THE FINISHED CONVERSATION CLOSES (Converse, CONVERSE.C): the last
        /// line stays for the timed pause only when the player's line came last and the partner was
        /// not left hostile; otherwise it stays until a key or a click (scroll_wait(0)). The pause's
        /// length is our own choice (UWConversationScreen.EndHoldSeconds).
        /// </summary>
        public bool EndsWithTimedPause => IsFinished && _playerSpokeLast && !_leftHostile;

        public void Print(string text)
        {
            if (TryReprint(text))
                return;

            _lines.Add(new Line { Text = text });
        }

        /// <summary>The first game's empty typed answer as the script says it again.</summary>
        public const string EmptyAnswerShown = "???";

        /// <summary>
        /// THE REPRINT OF TYPED INPUT: two conversations say "\1@SS1\0" after babl_ask - the
        /// typed text between the scroll's colour codes \1 (the player's colour) and \0 (back to
        /// normal), as the reference notes (conversationio.TextSubstitute). The codes are stripped so they
        /// do not stand in the history verbatim. It becomes the player's line.
        /// </summary>
        private bool TryReprint(string text)
        {
            if (!text.StartsWith("\\1") || !text.EndsWith("\\0"))
                return false;

            string reprinted = text.Substring(2, text.Length - 4);

            if (FileUw2 != null)
            {
                _lines.Add(new Line { IsPlayer = true, IsReprint = true, Text = reprinted.Trim() });

                return true;
            }

            // THE FIRST GAME shows an empty answer said again as "???" (in the player's colour under the chosen line, as the
            // original does after Escape).
            _lines.Add(new Line { IsPlayer = true, Text = reprinted.Trim().Length > 0 ? reprinted : EmptyAnswerShown });

            return true;
        }

        /// <summary>The reference (get_quest) reads flag 36 for every flag from 36 on - that is what the
        /// original does; everything above is not a quest flag.</summary>
        private const int LastQuestFlag = 36;

        public int GetQuest(int flag)
        {
            if (flag < 0)
                return 0;

            if (FileUw2 != null)
                return FileUw2.GetQuest(flag);

            return _game.Quests.Get(flag > LastQuestFlag ? LastQuestFlag : flag);
        }

        public void SetQuest(int flag, int value)
        {
            if (FileUw2 != null)
                FileUw2.SetQuest(flag, value);
            else
                _game.Quests.Set(flag, value);
        }

        /// <summary>The script's random (BabRand in the decompilation's BABL.C): 1 to maximum,
        /// from the session's generator.</summary>
        public int Random(int maximum)
        {
            return maximum <= 0 ? 0 : _game.Random.Next(1, maximum + 1);
        }

        public int CallUnknown(string name, int functionId, IReadOnlyList<int> arguments,
            IReadOnlyList<int> addresses, UWConversationVM vm)
        {
            UWConversationFunctionTable.Entry entry;

            // A trade function needs the trade. The session has one whenever the machine runs;
            // the test is the one CallUnknown always made before it asked the trade.
            // The functions this session knows by name (UWConversationFunctionTable):
            // the game's, sealed data shared by its sessions (the profile's ConversationFunctions).
            if (_game.Game.ConversationFunctions.TryGet(name, out entry)
                && (entry.Provider != UWConversationFunctionTable.Provider.Trade || Trade != null))
            {
                int result = entry.Function(this,
                    new UWConversationFunctionTable.Call(name, functionId, arguments, addresses, vm));

                // An accepted deal is carried out at once, as in the reference right
                // after the function - the next function already sees the goods swapped.
                if (entry.Provider == UWConversationFunctionTable.Provider.Trade && Trade != null && Trade.PendingSwap)
                    Trade.Swap();

                return result;
            }

            // For everything that is not implemented yet: instead of guessing,
            // the call is noted and answered with 0 - that is the value the
            // conversations read as "no, nothing, nobody", so it breaks the least.
            if (!MissingFunctions.Contains(name))
                MissingFunctions.Add(name);

            return 0;
        }

        /// <summary>The session's own functions (the trade registers its own,
        /// UWConversationTrade.RegisterFunctions). sex, x_skills and x_traps are both games' (registered here once; what the
        /// games read differently is IUWConversationVariant's XSkills and XTraps).</summary>
        internal static void RegisterFunctions(UWConversationFunctionTable table)
        {
            const UWConversationFunctionTable.Provider SessionProvider = UWConversationFunctionTable.Provider.Session;

            table
                .Register("gronk_door", SessionProvider, (session, call) => session.GronkDoor(call.Arguments))

                // compare(a, b): same text, ignoring case (reference) - UWConversationTextRules.SameText,
                // which folds a translation's umlauts too.
                .Register("compare", SessionProvider, (session, call) =>
                    UWConversationTextRules.SameText(session.StringOf(call.Argument(0)), session.StringOf(call.Argument(1))) ? 1 : 0)

                // contains(keyword, text): the keyword as a whole word in the text
                // (see Contains_ovr093_ED4).
                .Register("contains", SessionProvider, (session, call) =>
                {
                    // See UWConversationTextRules.
                    string keyword = session.StringOf(call.Argument(0));
                    string text = session.StringOf(call.Argument(1));

                    return UWConversationTextRules.ContainsWord(text, keyword) ? 1 : 0;
                })
                .Register("length", SessionProvider, (session, call) => session.StringOf(call.Argument(0)).Length)

                // sex(male, female): the string number that matches the character (the second game's record, else the
                // first game's player data). Confirmed by the pairs "lad"/"lass", "son"/"daughter", "He"/"She" in the
                // data - the first is always the male one.
                .Register("sex", SessionProvider, (session, call) => call.Argument(session.IsFemale ? 1 : 0))
                .Register("x_skills", SessionProvider, (session, call) =>
                    session._game.Game.Conversation.XSkills(session._player, call.Argument(0), call.Argument(1)))
                .Register("x_traps", SessionProvider, (session, call) =>
                    session._game.Game.Conversation.XTraps(session._game, call.Argument(0), call.Argument(1)));

            // UW1 BINDS NO give_all_stuff AND NO do_input_wait (Converse, CONVERSE.C: neither among
            // its bab_fun calls; give_all_stuff is UW2's) - an unbound import answers 0, as
            // CallUnknown does for any name not in the table. No UW1 conversation imports them.
        }

        /// <summary>
        /// "gronk_door" (uw-formats.txt 7.6, Id 0x25): opens or closes the door on a
        /// tile. With it an NPC lets the player in or locks him out - for the portcullis
        /// of the goblins on level 1 that is exactly the mechanism.
        ///
        /// Arguments in push order: tile X, tile Y, and the mode. UW.EXE (GronkDoor_ovr094_649):
        /// 0 opens (OpenDoor_seg040_352B_21E6), 1 closes (CloseDoor_seg040_352B_22FD),
        /// 2 toggles (DoorToggle_seg040_352B_23B7), anything else does nothing; the result is 1
        /// when the tile holds a door (or a moving one), 0 otherwise. Conversation 12 opens the goblins' portcullis
        /// with 3, 10, 0; the talking door (conversation 25, level 6, 4/2) closes itself with 1 and opens with 0.
        /// </summary>
        private int GronkDoor(IReadOnlyList<int> arguments)
        {
            if (arguments.Count < 3)
                return 0;

            return SetDoorState(arguments[0], arguments[1], arguments[2]) ? 1 : 0;
        }

        /// <summary>
        /// Opens or closes the door or portcullis on a tile, without a switch
        /// and without a trigger. This is used by the built-in conversation function
        /// "gronk_door" (uw-formats.txt 7.6, Id 0x25): an NPC lets the player in or
        /// locks him out. False without a door on the tile or a door component for it.
        ///
        /// A lock is deliberately NOT touched here - unlike with the door trap. The
        /// function means "open the door", not "change its lock", and in the original a
        /// switch likewise leaves the lock state untouched.
        ///
        /// The mode is gronk_door's: open, close or toggle (GronkDoorOpen ...).
        /// Where the door is heading decides, not only whether it is shut: a door still swinging
        /// shut counts as closed, so "open" turns it round (the talking door closes itself at the
        /// start of its conversation and opens again at "Very well ..."). The rule is
        /// UWLevelDoor.Gronk: the original's OpenDoor, CloseDoor and ToggleDoor,
        /// which the door trap uses as well.
        /// </summary>
        private bool SetDoorState(int tileX, int tileY, int mode)
        {
            IUWWorld? world = _world;

            if (world == null)
                return false;

            UWObject? doorData = UWTrapRules.FindDoorInTile(tileX, tileY, world.Level);

            if (doorData == null)
                return false;

            UWLevelDoor? door = world.Doors.Find(doorData);

            if (door == null)
                return false;

            door.Gronk(mode);

            return true;
        }

        /// <summary>The dungeon level, 1-based, 1 without a world - what the conversations call
        /// dungeon_level, the conversation's convention of the four (IUWWorld.LevelIndex).</summary>
        private int DungeonLevel => _world != null ? _world.LevelIndex + 1 : 1;

        public const int GronkDoorOpen = 0;

        public const int GronkDoorClose = 1;

        public const int GronkDoorToggle = 2;

        /// <summary>A text by its number - from the conversation's block or from those created
        /// during the conversation (typed replies, see RegisterString).</summary>
        private string StringOf(int number)
        {
            return _conversation != null ? GetConversationString(_conversation.StringBlock, number) : string.Empty;
        }

        // x_skills' and x_traps' values (10000 raises a skill, 10001 only queries it - that is how the calls appear in the
        // data, e.g. with Shak and the cartographer) are the games' variants'.

        /// <summary>Clock of the original: this many units are one game minute here (UW.EXE divides
        /// the clock at 0xCE by 0x3BC4, not by the 0x3C00 of the rest of the game - see
        /// UWGameClock.ConversationUnitsPerMinute).</summary>
        private const int ClockUnitsPerMinute = UWGameClock.ConversationUnitsPerMinute;

        private const int MinutesPerDay = 1440;

        /// <summary>npc_health/play_health without a base value in the table.</summary>
        private const int HealthWithoutVitality = 0x80;

        /// <summary>
        /// Fills the imported game globals exactly like UW.EXE
        /// ImportConversationVariables_ovr103_0 (dungeon_level, game time, hunger, level, sex, name
        /// and the creature's table values among them). Which globals
        /// exist is listed in the import table of the respective conversation - only what
        /// appears there is set (UWConversationVM.SetImportedGlobal).
        /// </summary>
        private void SetGlobals(int slot)
        {
            Vm.SetImportedGlobal("npc_whoami", _npc != null ? _npc.WhoAmI : slot);

            Vm.SetImportedGlobal("dungeon_level", DungeonLevel);
            Vm.SetImportedGlobal("play_name", PlayerNameString);
            Vm.SetImportedGlobal("new_player_exp", 0);

            // npc_name is a string number: with its own conversation the partner name (block 7,
            // whoami + 16), otherwise the object name (block 4). Here a registered text.
            Vm.SetImportedGlobal("npc_name", RegisterString(_npc == null
                ? PartnerName
                : _npc.WhoAmI != 0 ? GetPartnerName(slot) : GetObjectName(_npc.ID)));

            if (_npc != null)
            {
                UWObjectClassProperties.Critter stats = default;
                bool hasStats = _data != null
                    && _data.GameData.ObjectClassProperties.TryGetCritter(_npc.ID, out stats);

                Vm.SetImportedGlobal("npc_hunger", _npc.Fed ? 0x10 : 0xC0);
                Vm.SetImportedGlobal("npc_health", hasStats && stats.Vitality != 0
                    ? Health(_npc.HitPoints, stats.Vitality)
                    : HealthWithoutVitality);
                Vm.SetImportedGlobal("npc_hp", _npc.HitPoints);
                Vm.SetImportedGlobal("npc_arms", hasStats ? (sbyte)stats.Weapon : 0);
                Vm.SetImportedGlobal("npc_power", hasStats ? stats.Power + stats.SpellPower : 0);
                Vm.SetImportedGlobal("npc_goal", _npc.Goal);
                Vm.SetImportedGlobal("npc_gtarg", _npc.GTarg);
                Vm.SetImportedGlobal("npc_talkedto", _npc.TalkedTo ? 1 : 0);
                Vm.SetImportedGlobal("npc_level", hasStats ? stats.ConversationLevel : 0);

                // The home is stored in Quality and Owner (see UWCritter.Initialise).
                Vm.SetImportedGlobal("npc_xhome", _npc.Quality & 0x3F);
                Vm.SetImportedGlobal("npc_yhome", _npc.Owner & 0x3F);

                // Whoever is currently attacking the player (goal 5, target 1) counts as hostile, an
                // ally reads as 6.
                int attitude = _npc.Goal == GoalAttack && _npc.GTarg == 1
                    ? 0
                    : _npc.IsAlly ? 6 : _npc.Attitude;

                Vm.SetImportedGlobal("npc_attitude", attitude);
            }

            if (_player.IsThere)
            {
                int hp = _player.HitPoints;
                int mana = _player.Mana;
                int maxHp = _player.MaxHitPoints;

                // UW.EXE divides by the table slot of the player object (127). The game fills it
                // at runtime with the maximum vitality.
                Vm.SetImportedGlobal("play_hunger", _player.Hunger);
                Vm.SetImportedGlobal("play_health", maxHp != 0
                    ? Health(hp, maxHp)
                    : HealthWithoutVitality);
                Vm.SetImportedGlobal("play_hp", hp);
                Vm.SetImportedGlobal("play_arms", _player.Attack + _player.Strength);
                Vm.SetImportedGlobal("play_power", _player.Dexterity + mana
                    + _player.GetSkill(UWSkill.Missile));
                Vm.SetImportedGlobal("play_mana", mana);
                Vm.SetImportedGlobal("play_level", _player.Level);

                int minutes = _player.Clock / ClockUnitsPerMinute;

                Vm.SetImportedGlobal("game_time", minutes);
                Vm.SetImportedGlobal("game_mins", minutes % MinutesPerDay);
                Vm.SetImportedGlobal("game_days", minutes / MinutesPerDay);
                Vm.SetImportedGlobal("play_poison", _player.Poison & 0xF);
                // The session player's drawn weapon, the record's bit both games read.
                Vm.SetImportedGlobal("play_drawn", _game.PlayerState.IsWeaponDrawn ? 1 : 0);
            }

            Vm.SetImportedGlobal("play_sex", IsFemale ? 1 : 0);

            // The private globals outlive the conversation: they come from the memory loaded
            // before this (UWConversationGlobals, zeros in a new game) and are written back in
            // WriteBackGlobals.
        }

        private bool IsFemale => _data?.Session.PlayerState.Record.File?.IsFemale ?? FileUw2?.IsFemale ?? false;

        /// <summary>Health in signed 16-bit arithmetic like UW.EXE: (hp shl 8) as a
        /// signed word, divided as integers. Hit points from 128 on become
        /// negative - Garamon (234 of 40) reads as -140 in the original.</summary>
        private static int Health(int hp, int maxHp)
        {
            return (short)((hp & 0xFF) << 8) / maxHp;
        }

        /// <summary>The bare singular name, capitalised like a name: the original shows "Wisp",
        /// not "a_wisp". Through UWGameTexts.ObjectName.</summary>
        private string GetObjectName(int objectId)
        {
            return UWText.Capitalised(_game.Texts.ObjectName(objectId));
        }

        /// <summary>
        /// Writes back like UW.EXE RetrieveImportedVariablesAfterConversation_ovr103_492:
        /// for the partner hunger bit, hit points, home, goal and target, "already talked to"
        /// and attitude; for the player hunger, hit points, mana, poison and the experience from
        /// new_player_exp.
        /// </summary>
        private void WriteBackGlobals()
        {
            // The conversation's memory - including the imported globals, that is how
            // the reference does it; they are set anew on the next start anyway.
            if (_vm != null)
                _vm.SaveMemory(_memoryWords);

            if (_vm != null)
                WriteBackPlayer();

            if (_npc == null)
                return;

            _npc.TalkedTo = true;

            if (_vm == null)
                return;

            // ONLY WHAT THE CONVERSATION IMPORTS. What it does not know reads as zero - and
            // zero is the hostile attitude, so writing it back would turn the partner hostile (Bragit).
            int value;

            // Hunger: below 0x20 sets the fed bit.
            if (_vm.TryGetImportedGlobal("npc_hunger", out value))
                _npc.Fed = (short)value < 0x20;

            if (_vm.TryGetImportedGlobal("npc_hp", out value))
                _npc.HitPoints = value;

            if (_vm.TryGetImportedGlobal("npc_xhome", out value))
                _npc.Quality = (ushort)(value & 0x3F);

            if (_vm.TryGetImportedGlobal("npc_yhome", out value))
                _npc.Owner = (ushort)(value & 0x3F);

            // An attitude above 3 means "follow me": friendly and allied (reference:
            // ConversationVM.ExportVariables).
            if (_vm.TryGetImportedGlobal("npc_attitude", out value))
            {
                _leftHostile = value == 0;

                if (value > 3)
                {
                    _npc.Attitude = 3;
                    _npc.IsAlly = true;
                }
                else
                    _npc.Attitude = Math.Max(0, Math.Min(3, value));
            }

            // The goal too: a conversation can mean "follow me" or "stay here".
            // THROUGH THE ORIGINAL'S GOAL WRITER (update_converse_data -> change_critter_goal ->
            // critter_set_goal): a critter whose goal is 4 (guard) when the
            // conversation ends saves it as its backup goal first, so a later critter_discard_goal
            // brings it back to guarding.
            int gTarg;

            if (_vm.TryGetImportedGlobal("npc_goal", out value) && _vm.TryGetImportedGlobal("npc_gtarg", out gTarg))
                _npc.SetNewGoal(value & UWNpcRecordCodec.GoalMask, gTarg & UWNpcRecordCodec.GTargMask);
        }

        /// <summary>The player values from RetrieveImportedVariablesAfterConversation: hunger,
        /// hit points, mana, poison, and new_player_exp as experience without halving
        /// (EXPChange). Only what the conversation imports.</summary>
        private void WriteBackPlayer()
        {
            if (!_player.IsThere)
                return;

            int hunger, hp, mana, poison, experience;

            if (!Vm.TryGetImportedGlobal("play_hunger", out hunger))
                hunger = _player.Hunger;

            if (!Vm.TryGetImportedGlobal("play_hp", out hp))
                hp = _player.HitPoints;

            if (!Vm.TryGetImportedGlobal("play_mana", out mana))
                mana = _player.Mana;

            if (!Vm.TryGetImportedGlobal("play_poison", out poison))
                poison = _player.Poison;

            _player.ApplyConversationValues(hunger, hp, mana, poison);

            if (Vm.TryGetImportedGlobal("new_player_exp", out experience) && (short)experience != 0)
            {
                _player.ChangeExperience((short)experience, DungeonLevel);

                // Do not award twice in case values are written back again.
                Vm.SetImportedGlobal("new_player_exp", 0);
            }
        }

        /// <summary>The conversation partner, for reading back his goal after the conversation.</summary>
        public UWNpc? Npc => _npc;

        private string GetPartnerName(int slot)
        {
            if (_data == null || !_data.GameData.Strings.TryGetString(UWConversations.PartnerNameStringBlock,
                UWConversations.GetPartnerNameIndex(slot), out string? name))
                return string.Empty;

            // As the language shows it: a German name's prefix comes off (IUWGrammar.PersonName).
            return _game.Texts.Grammar.PersonName(name.TrimEnd('\r', '\n'));
        }

        /// <summary>
        /// A conversation text. With the project's usual offset of one - without it the NPC says
        /// the line before his greeting, and the greeting appears as the player's first
        /// reply.
        /// </summary>
        private string GetConversationString(int block, int index)
        {
            if (index == PlayerNameString && FileUw2 != null)
                return FileUw2.Name;

            if (index == PlayerNameString)
            {
                string? name = _data?.Session.PlayerState.Record.File?.Name;

                return string.IsNullOrEmpty(name) ? "Avatar" : name;
            }

            string dynamicText;

            if (_dynamicStrings.TryGetValue(index, out dynamicText))
                return dynamicText;

            try
            {
                if (_data == null || !_data.GameData.Strings.Blocks.ContainsKey(block))
                    return string.Empty;

                var stringBlock = _data.GameData.Strings.Blocks[block];

                int lineIndex = index + 1;

                if (lineIndex < 0 || lineIndex >= stringBlock.Strings.Count)
                    return string.Empty;

                // A NEWLINE AT THE END STAYS (the original's Miranda leaves an empty line
                // after each cut line of power, her "@SS1SI10" ends in one; 30 conversation strings of the second game do, 2
                // of the first). CleanText takes it off, so it is put back; an answer drops it (UWConversationVM's menu).
                string raw = stringBlock.Strings[lineIndex].TrimEnd('\r');
                string clean = UWTextLayout.CleanText(raw);

                return raw.EndsWith("\n") && clean.Length > 0 ? clean + "\n" : clean;
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
