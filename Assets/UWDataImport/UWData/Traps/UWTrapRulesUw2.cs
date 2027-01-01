#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S TRIGGERS AND TRAP CHAINS, from Underworld Exhumed's uw2 event/TRIGGER.C: UseTrigger, SetOffTrap,
    /// UseTrap's chain and its else branch, the numbered variables. Its own class beside UWTrapRules: the second game's
    /// TRIGGER.C differs in nearly every step - who may set a trigger off (a thing needs id bit 9), the trigger modes (16 of
    /// them, two minor classes), the chain's else branch, the numbered variables over the quests and X clocks. What both
    /// games share is called, not copied: the frame (UWTrapTable, IUWTrapHost, UWTrapLog, UWTrapChainRemoval) and the kinds
    /// that are the same code (the damage trap, the arrow's launch).
    ///
    /// THE CHAIN (UseTrap's tail): after a kind's case the trap's link is followed when it names a trap or a trigger -
    /// a trap runs at the same square, a trigger with mode -1 (no mode or setter test) at its own; the create-object,
    /// delete-object and ward traps end it, the door trap when its owner is set. A CONDITION trap that fails
    /// takes the else branch instead (RUN_ELSE_CHAIN): the object after the one it links to, and the chain goes on from
    /// there only - the variable check here, the skill, proximity and inventory checks with their kinds.
    /// </summary>
    public sealed class UWTrapRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TrapRulesUw2).</summary>
        public UWTrapRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        // ------------------------------------------------- The trigger modes (Triggers[16], OBJECTS.DAT 0xD92)

        public const int MoveMode = 0;

        public const int PickUpMode = 2;

        public const int UseMode = 4;

        public const int LookMode = 5;

        public const int EnterMode = 6;

        public const int PressureMode = 7;

        public const int OpenMode = 8;

        public const int CloseMode = 9;

        public const int TimerMode = 0xA;

        public const int UnlockMode = 0xB;

        public const int ScheduledMode = 0xC;

        public const int ExitMode = 0xE;

        public const int ReleaseMode = 0xF;

        /// <summary>A trigger reached along a chain or by a special case: no mode and no setter test.</summary>
        public const int ChainMode = -1;

        /// <summary>The shipped table, the same 16 bytes for 0x1A0-0x1AF and 0x1B0-0x1BF (trap_init reads them; the
        /// self-check compares it with the game's OBJECTS.DAT).</summary>
        private static readonly int[] s_modes = { MoveMode, PickUpMode, UseMode, LookMode, PressureMode, ReleaseMode, EnterMode,
            ExitMode, UnlockMode, TimerMode, OpenMode, CloseMode, ScheduledMode, 0, 0, 0 };

        /// <summary>Where trap_init reads the table in OBJECTS.DAT.</summary>
        public const int ModeTableOffset = 0xD92;

        public const int ModeTableLength = 16;

        /// <summary>The mode of a trigger item (Triggers[id &amp; ID_INCLASS]).</summary>
        public static int ModeOf(int triggerId)
        {
            return s_modes[triggerId & 0xF];
        }

        /// <summary>Minor class 2 and 3 of major class 6 (0x1A0-0x1BF): the second game's triggers; the first game's
        /// UseTrigger knows minor 2 alone.</summary>
        public static bool IsTrigger(int objectId)
        {
            return UWObjectIds.Major(objectId) == UWObjectMechanics.TrapMajorClass && (UWObjectIds.Minor(objectId) & 2) != 0;
        }

        /// <summary>A trap (minor 0 and 1 of major class 6, 0x180-0x19F).</summary>
        public static bool IsTrap(int objectId)
        {
            return UWObjectIds.Major(objectId) == UWObjectMechanics.TrapMajorClass && (UWObjectIds.Minor(objectId) & 2) == 0;
        }

        // ------------------------------------------------- Who sets it off

        /// <summary>Flags bit 0 (word 0 bit 0x200, ID_FLAG9): a thing - or nobody - sets it off.</summary>
        public const int ThingSetsOffFlag = 1;

        /// <summary>
        /// UseTrigger's setter test: the player needs id bit 11 (flags bit 2), a creature the enchanted bit 12 (flags
        /// bit 3), anything else - a thing in flight, nobody - bit 9 (flags bit 0). The first game lets a thing set off
        /// any trigger but an enchanted one without bit 11 (UWTrapRules.MaySetOff).
        /// </summary>
        public static bool MaySetOff(UWObject trigger, UWTrapRules.Setter setter)
        {
            if (trigger == null)
                return false;

            switch (setter)
            {
                case UWTrapRules.Setter.Player:
                    return (trigger.Flags & UWTrapRules.PlayerSetsOffFlag) != 0;
                case UWTrapRules.Setter.Creature:
                    return (trigger.Flags & UWTrapRules.OthersSetOffFlag) != 0;
                default:
                    return (trigger.Flags & ThingSetsOffFlag) != 0;
            }
        }

        private UWLevel LevelOf(IUWTrapHost host) => _session.TrapRules.Level(host);

        /// <summary>Who set the firing off, by the host's value.</summary>
        private UWTrapRules.Setter SetterOf(IUWTrapHost host)
        {
            return host.Firing.Opener;
        }

        // ------------------------------------------------- UseTrigger

        /// <summary>Emergency brake against a chain that runs in a circle.</summary>
        private const int MaxDepth = 16;

        /// <summary>Flags bit 1 (word 0 bit 0x400, ID_FLAG10): the trigger stays after it has run.</summary>
        public const int RepeatableFlag = UWTrapRules.RepeatableTrapFlag;

        /// <summary>A button's class (0x170-0x17F) and its "on" half (index 8 and up, CLASS_SWITCH and OBJ_INCLASS &gt; 7).</summary>
        private const int SwitchClassMask = 0x1F0;

        private const int SwitchClassBase = 0x170;

        private const int SwitchOnBit = 8;

        /// <summary>
        /// UseTrigger (TRIGGER.C:86): a trigger of the action's mode runs its trap at its target square (quality, owner),
        /// with the host's setter as the one who set it off and start as the object acted on. Mode -1 skips the switch,
        /// mode and setter tests (a trigger reached along a chain). A trigger without id bit 10 is used up: its trap goes
        /// with its whole chain and every trigger aiming at it (UWTrapChainRemoval). searchSkill is the player's Search
        /// for a look trigger with a z above 0. True when the trap ran.
        /// </summary>
        public bool UseTrigger(UWObject? start, UWObject? trigger, int mode, IUWTrapHost? host, int searchSkill = 0)
        {
            return UseTriggerAtDepth(start, trigger, mode, host, searchSkill, 0);
        }

        private bool UseTriggerAtDepth(UWObject? start, UWObject? trigger, int mode, IUWTrapHost? host, int searchSkill, int depth)
        {
            UWLevel? level = host?.World.Level;

            if (trigger == null || host == null || level == null || !IsTrigger(trigger.ID) || depth > MaxDepth)
                return false;

            if (mode >= 0)
            {
                // AN "ON" SWITCH PASSES THE ACTION TO THE TRIGGER AFTER THIS ONE, and that one again while there is a next.
                if (start != null && (start.ID & SwitchClassMask) == SwitchClassBase && (start.ID & SwitchOnBit) != 0)
                {
                    int place = start.Contents.IndexOf(trigger);

                    if (place >= 0 && place + 1 < start.Contents.Count)
                        return UseTriggerAtDepth(start, start.Contents[place + 1], mode, host, searchSkill, depth + 1);
                }

                if (ModeOf(trigger.ID) != mode || !MaySetOff(trigger, SetterOf(host)))
                    return false;

                if (mode == LookMode && SetterOf(host) == UWTrapRules.Setter.Player && trigger.ZPos > 0
                    && !UWSkillCheck.IsSuccess(_session.SkillCheck.Check(searchSkill, trigger.ZPos)))
                    return false;
            }

            UWObject? trap = UWObjectMechanics.GetLinkedObject(trigger, level.Masterlist);

            if (trap == null)
                return false;

            int levelBefore = _session.TrapRules.LevelIndexOf(host);

            // The log names the chain's first trigger and who set it off (UWTrapLog.BeginChain); a nested call keeps it.
            _session.TrapLog.BeginChain(trigger, host);

            try
            {
                SetOffTrap(trap, trigger, start, host, depth + 1);
            }
            finally
            {
                _session.TrapLog.EndChain();
            }

            // It went off (UseTrigger's result past its tests), whatever the kind did.
            bool ran = true;

            // Used up (delete_trap on the target square) - not after a level change, whose tiles are another level's.
            if ((trigger.Flags & RepeatableFlag) == 0 && _session.TrapRules.LevelIndexOf(host) == levelBefore)
                new UWTrapChainRemoval(LevelOf(host), UWGameProfiles.Uw2).AfterOneShotTrigger(trigger, trap);

            return ran;
        }

        // ------------------------------------------------- SetOffTrap and UseTrap's chain

        /// <summary>
        /// SetOffTrap and UseTrap (TRIGGER.C:135, 279): the trap's kind from the game's table, then the else branch of a
        /// failed condition or the chain through the link. trigger carries the target square for every trap of the
        /// chain until a trigger in it brings its own.
        /// </summary>
        private bool SetOffTrap(UWObject trap, UWObject trigger, UWObject? start, IUWTrapHost host, int depth)
        {
            if (depth > MaxDepth)
                return false;

            int levelBefore = _session.TrapRules.LevelIndexOf(host);

            _session.TrapLog.Detail = null;

            // A condition is decided before the kind's log line (the skill trap rolls once); none of them changes anything.
            bool takesElse = TakesElseBranch(trap, trigger, host);
            bool handled = host.World.Session.TrapKinds.Run(trap, trigger, start, host);

            _session.TrapLog.Record(trap, trigger, handled);

            if (_session.TrapRules.LevelIndexOf(host) != levelBefore)
                return handled;

            List<UWObject?> master = LevelOf(host).Masterlist;

            if (takesElse)
            {
                RunElseChain(trap, trigger, start, host, depth);

                return handled;
            }

            if (EndsChain(trap))
                return handled;

            UWObject? next = UWObjectMechanics.GetLinkedObject(trap, master);

            if (next == null || UWObjectIds.Major(next.ID) != UWObjectMechanics.TrapMajorClass)
                return handled;

            if (IsTrigger(next.ID))
                UseTriggerAtDepth(start, next, ChainMode, host, 0, depth + 1);
            else
                SetOffTrap(next, trigger, start, host, depth + 1);

            return handled;
        }

        /// <summary>
        /// RUN_ELSE_CHAIN: the object after the one the trap links to - a trigger runs with mode -1, a trap at the same
        /// square. The original hands any object there to UseTrap, which would read a non-trap's class bits as a trap
        /// kind; no shipped chain does that, so ours runs a trap or a trigger only.
        /// </summary>
        private void RunElseChain(UWObject trap, UWObject trigger, UWObject? start, IUWTrapHost host, int depth)
        {
            List<UWObject?> master = LevelOf(host).Masterlist;
            UWObject? linked = UWObjectMechanics.GetLinkedObject(trap, master);

            if (linked == null || linked.Link == 0)
                return;

            UWObject? elseObject = linked.GetNextObjectInLine(master);

            if (elseObject == null || UWObjectIds.Major(elseObject.ID) != UWObjectMechanics.TrapMajorClass)
                return;

            if (IsTrigger(elseObject.ID))
                UseTriggerAtDepth(start, elseObject, ChainMode, host, 0, depth + 1);
            else
                SetOffTrap(elseObject, trigger, start, host, depth + 1);
        }

        /// <summary>The kinds whose case clears continue_chain: create object, delete object, ward; the door trap when
        /// its owner is set (a lock is swapped, TRIGGER.C:594 - the original asks for a door on the square as well; no
        /// shipped door trap with an owner aims at a square without one, so ours asks for the owner alone).</summary>
        public static bool EndsChain(UWObject trap)
        {
            switch (trap.ID)
            {
                case UWObjectMechanics.CreateObjectTrapId:
                case UWObjectMechanics.DeleteObjectTrapId:
                case UWObjectMechanics.WardTrapId:
                    return true;
                case UWObjectMechanics.DoorTrapId:
                    return trap.Owner != 0;
                default:
                    return false;
            }
        }

        /// <summary>Whether a condition trap fails and takes its else branch: the variable check when the values
        /// differ and the trap links to something. The skill, proximity and inventory checks come with their kinds.</summary>
        private bool TakesElseBranch(UWObject trap, UWObject trigger, IUWTrapHost host)
        {
            if (!UWObjectMechanics.HasTarget(trap))
                return false;

            switch (trap.ID)
            {
                case UWObjectMechanics.CheckVariableTrapId:
                    return !CheckVariableHolds(trap, Record(host));
                case UWObjectMechanics.InventoryTrapId:
                    return InventoryTrips(trap, host);
                case SkillTrapId:
                    return SkillPasses(trap, host);
                case ProximityTrapId:
                    return !WithinProximity(trap, trigger, host);
                default:
                    return false;
            }
        }

        // ------------------------------------------------- The numbered variables

        /// <summary>The second game's player record the variables live in.</summary>
        private UWPlayerRecordUw2? Record(IUWTrapHost host)
        {
            return host?.World.Session.PlayerState.Record.FileUw2;
        }

        /// <summary>do_math_op (TRIGGER.C:151): 0 add, 1 subtract, 2 set, 3 and, 4 or, 5 xor, 6 shift left, 7 count up
        /// while equal (value + 1 when it equals right, else 0); another op leaves the value.</summary>
        public static int DoMathOp(int value, int op, int right)
        {
            switch (op)
            {
                case 0: return value + right;
                case 1: return value - right;
                case 2: return right;
                case 3: return value & right;
                case 4: return value | right;
                case 5: return value ^ right;
                case 6: return value << right;
                case 7: return value == right ? value + 1 : 0;
                default: return value;
            }
        }

        /// <summary>The signs of do_math_op's eight ops, for the trap log.</summary>
        private static readonly string[] s_ops = { "+", "-", ":=", "&", "|", "^", "<<", "count" };

        /// <summary>The first numbered variable past the game variables: the quest bits (0x100-0x17F), the quest bytes
        /// (0x180-0x18F), the X clocks (0x190-0x19F).</summary>
        public const int FirstQuestBit = 0x100;

        public const int FirstQuestByte = 0x180;

        public const int FirstXClock = 0x190;

        /// <summary>X clock 15, XC_CHANGED: counted up by a set-variable trap with a fine y.</summary>
        public const int ChangedXClock = 15;

        /// <summary>The set-variable trap's variable: z + fine x * 128.</summary>
        public static int SetVariableIndex(UWObject trap)
        {
            return trap.ZPos + (trap.XPos << 7);
        }

        /// <summary>Its right side: quality * 64 + owner.</summary>
        public static int SetVariableValue(UWObject trap)
        {
            return (trap.Quality << 6) + trap.Owner;
        }

        /// <summary>TRAP_SET_VARIABLE: the variable, op the heading; a fine y counts XC_CHANGED up.</summary>
        private bool FireSetVariable(UWObject trap, IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);

            if (file == null)
                return false;

            int index = SetVariableIndex(trap);
            int old = file.GetNumbered(index);

            file.SetNumbered(index, trap.Heading, SetVariableValue(trap));

            if (trap.YPos != 0)
                file.SetNumbered(FirstXClock + ChangedXClock,
                    file.GetNumbered(FirstXClock + ChangedXClock) + 1);

            _session.TrapLog.Detail = string.Format("-> var 0x{0:X}: {1} {2} {3} = {4}{5}", index, old, s_ops[trap.Heading & 7],
                SetVariableValue(trap), file.GetNumbered(index), trap.YPos != 0 ? ", changed clock up" : string.Empty);

            return true;
        }

        /// <summary>The check-variable trap's first variable: z, with fine x bits 0-1 as bits 7-8.</summary>
        public static int CheckVariableFirst(UWObject trap)
        {
            return trap.ZPos | ((trap.XPos & 3) << 7);
        }

        /// <summary>What it compares with: ((quality * 32 | owner) * 8) | fine y.</summary>
        public static int CheckVariableExpected(UWObject trap)
        {
            return (((trap.Quality << 5) | trap.Owner) << 3) | trap.YPos;
        }

        /// <summary>The value of the checked range: heading + 1 variables from the first, summed when fine x bit 2 is set,
        /// else packed three bits each, the first on top.</summary>
        public int CheckVariableValue(UWObject trap, UWPlayerRecordUw2 file)
        {
            int first = CheckVariableFirst(trap);
            int value = 0;

            for (int at = first; at <= first + trap.Heading; at++)
            {
                int variable = file.GetNumbered(at);

                value = (trap.XPos >> 2) != 0 ? value + variable : (value << 3) | (variable & 7);
            }

            return value;
        }

        /// <summary>Whether the check holds (the chain goes on through the link); otherwise the else branch.</summary>
        public bool CheckVariableHolds(UWObject trap, UWPlayerRecordUw2? file)
        {
            return file == null || CheckVariableValue(trap, file) == CheckVariableExpected(trap);
        }

        private bool FireCheckVariable(UWObject trap, IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);

            if (file == null)
                return false;

            bool holds = CheckVariableHolds(trap, file);

            _session.TrapLog.Detail = string.Format("-> var 0x{0:X}..0x{1:X} = {2}, expected {3} -> {4}", CheckVariableFirst(trap),
                CheckVariableFirst(trap) + trap.Heading, CheckVariableValue(trap, file), CheckVariableExpected(trap),
                holds ? "on" : UWObjectMechanics.HasTarget(trap) ? "else branch" : "stops");

            return true;
        }

        // ------------------------------------------------- The kinds

        /// <summary>The player record's word 0x62 bit 5 (b62_5): a text trap with owner bit 5 speaks only while it is set;
        /// nothing sets it and no shipped text trap has the bit.</summary>
        private const int TextFlagOffset = UWPlayerRecordUw2.AutomapByteOffset;

        private const int TextFlagBit = 0x20;

        /// <summary>The trap text's number in block 9: quality * 32 + (owner &amp; 31), ours one higher.</summary>
        public static int TextIndex(UWObject trap)
        {
            return (((trap.Quality & 0x3F) << 5) | (trap.Owner & 0x1F)) + 1;
        }

        /// <summary>TRAP_TEXT_STRING: the string, printed when owner bit 5 is clear or b62_5 is set.</summary>
        private bool FireText(UWObject trap, IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);
            bool allowed = (trap.Owner >> 5) == 0 || (file != null && (file.Record[TextFlagOffset] & TextFlagBit) != 0);

            _session.TrapLog.Detail = string.Format("-> text {0}{1}", TextIndex(trap), allowed ? string.Empty : " (owner bit 5, silent)");

            if (!allowed || !host.World.Presentation.ShowsMessages || host.World.Data == null)
                return true;

            try
            {
                string text = host.World.Data.GameData.GetLevelMessage(TextIndex(trap));

                if (!string.IsNullOrWhiteSpace(text))
                {
                    host.World.Presentation.AddMessage(text.TrimEnd('\r', '\n'));
                    _session.SawLine(UWGameData.LevelMessageBlock, TextIndex(trap), null);
                }
            }
            catch
            {
                // A missing entry is not an error, as for the first game's text trap.
            }

            return true;
        }

        /// <summary>
        /// TRAP_TELEPORT: only the player moves (do_teleport records his move for the main loop; anyone else gets
        /// trap_teleport_data -1 and stays). The target, the fall from the ceiling, the heading and the map scrap are
        /// UWTeleportUw2's; the session carries it out (IUWWorld.Travel).
        /// </summary>
        private bool FireTeleport(UWObject trap, IUWTrapHost host)
        {
            if (SetterOf(host) != UWTrapRules.Setter.Player)
            {
                _session.TrapLog.Detail = "-> not the player: nobody moved";

                return true;
            }

            UWTravelTarget target = UWTeleportUw2.Decode(trap);

            _session.TrapLog.Detail = string.Format("-> level {0}, tile {1}/{2}{3}{4}", target.Level == 0 ? "this" : target.Level.ToString(),
                target.TileX, target.TileY, target.Falls ? ", from above" : string.Empty, target.AutomapOff ? ", map off" : string.Empty);

            host.World.Travel(target);

            return true;
        }

        /// <summary>The second game's trap kinds, sealed - a new table each call, for its profile. Kinds without an
        /// entry are written to the trap log as not built, and the chain goes on past them.</summary>
        public UWTrapTable CreateTrapTable()
        {
            UWTrapTable table = new UWTrapTable()

                // The same code in both games (whack_thing, WORLDEV.C); the 7-in-10 roll before it only picks an
                // argument whack_thing does not read.
                .Register(UWObjectMechanics.DamageTrapId, "damage",
                    (trap, trigger, switchObject, host) => _session.TrapRules.FireDamageTrap(trap, host))
                .Register(UWTeleportUw2.TrapId, "teleport",
                    (trap, trigger, switchObject, host) => FireTeleport(trap, host))

                // trap_fire: the first game's launch; the second game plays sound 0xA at the missile (the host).
                .Register(UWObjectMechanics.ArrowTrapId, "arrow",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return _session.TrapEffects.FireArrow(trap, x, y, host);
                    })
                .Register(UWObjectMechanics.ChangeTerrainTrapId, "change terrain",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireChangeTerrain(trap, x, y, host);
                    })
                .Register(UWObjectMechanics.SpellTrapId, "spell",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireSpell(trap, x, y, host);
                    })
                .Register(UWObjectMechanics.CreateObjectTrapId, "create object",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireCreateObject(trap, x, y, host);
                    })
                .Register(UWObjectMechanics.DoorTrapId, "door",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireDoor(trap, x, y, host);
                    })
                .Register(UWObjectMechanics.DeleteObjectTrapId, "delete object",
                    (trap, trigger, switchObject, host) => FireDeleteObject(trap, host))
                .Register(UWObjectMechanics.InventoryTrapId, "inventory",
                    (trap, trigger, switchObject, host) =>
                    {
                        _session.TrapLog.Detail = string.Format("-> item 0x{0:X3}{1}{2}: {3}", UWObjectMechanics.GetInventoryTrapItemId(trap),
                            trap.XPos != 0 ? ", worn" : string.Empty, trap.ZPos > 0 ? ", at least " + trap.ZPos : string.Empty,
                            InventoryTrips(trap, host) ? "missing, else branch" : "there, on");

                        return true;
                    })
                .Register(SpecialEffectTrapId, "special effect",
                    (trap, trigger, switchObject, host) => FireSpecialEffect(trap, host))
                .Register(SkillTrapId, "skill",
                    (trap, trigger, switchObject, host) => true)
                .Register(ExperienceTrapId, "experience",
                    (trap, trigger, switchObject, host) => FireExperience(trap, host))
                .Register(JumpTrapId, "jump",
                    (trap, trigger, switchObject, host) => FireJump(trap, host))
                .Register(ChangeFromTrapId, "change from",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireChangeFrom(trap, x, y, host);
                    })

                // UseTrap has no case for the change-to trap: it is the change-from trap's data, and the chain goes on.
                .Register(ChangeToTrapId, "change to",
                    (trap, trigger, switchObject, host) => true)
                .Register(OscillatorTrapId, "oscillator",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireOscillator(trap, x, y, host);
                    })
                .Register(ProximityTrapId, "proximity",
                    (trap, trigger, switchObject, host) => true)
                .Register(PitTrapId, "pit",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FirePit(trap, x, y, host);
                    })
                .Register(BridgeTrapId, "bridge",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return FireBridge(trap, x, y, host);
                    })
                .Register(UWObjectMechanics.DoTrapId, "hack",
                    (trap, trigger, switchObject, host) => host.World.Session.DoActions.Run(trap, trigger, switchObject, host))
                .Register(UWObjectMechanics.SetVariableTrapId, "set variable",
                    (trap, trigger, switchObject, host) => FireSetVariable(trap, host))
                .Register(UWObjectMechanics.CheckVariableTrapId, "check variable",
                    (trap, trigger, switchObject, host) => FireCheckVariable(trap, host))

                // UseTrap has no case for the null trap: the chain simply goes on.
                .Register(NullTrapId, "null",
                    (trap, trigger, switchObject, host) =>
                    {
                        _session.TrapLog.Detail = "-> nothing, the chain goes on";

                        return true;
                    })
                .Register(UWObjectMechanics.TextStringTrapId, "text string",
                    (trap, trigger, switchObject, host) => FireText(trap, host));

            table.Seal();

            return table;
        }

        // ------------------------------------------------- Change terrain

        /// <summary>The bounds of the second game's change_terrain: a height up to 0xE (0xF only with adjust 4, which no
        /// trap passes), a floor below 0xF, a wall below 0x3F, a type below 10.</summary>
        public const int MaxTerrainHeight = 0xE;

        public const int FloorLimit = 0xF;

        public const int WallLimit = 0x3F;

        public const int TypeLimit = 10;

        /// <summary>
        /// TRAP_CHANGE_TERRAIN (TRIGGER.C:324) and change_terrain (uw2 WORLDEV.C, ChangeTile_ovr110_F37): over the
        /// target square and fine x, fine y squares on, the wall (owner), the floor (quality / 2), the height (z / 8)
        /// and the type (heading * 2 + quality's bit 0, 15 read as 10) within their bounds. Unlike the first game:
        ///   - a floor of water makes every later square of the change remove its lying things as they move, a floor of
        ///     lava one time in two, a solid type as well (the flag is the function's, it does not reset per square);
        ///   - what stands over the edge from a neighbour moves with the floor too (filter: the thing's footprint by its
        ///     COMOBJ radius reaches over the edge at the right height); doors and traps never move;
        ///   - a thing lifted above the ceiling (height * 8 + its COMOBJ height over 0x7F) is struck for 0xFF.
        /// The creatures go with the floor of the changed square (UWTrapEffects.MoveCreaturesWithFloor, as for the first
        /// game: ours keeps them in their records); a sinking creature falls in the original, ours goes down at once.
        /// </summary>
        private bool FireChangeTerrain(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            int type = (trap.Heading << 1) + (trap.Quality & 1);

            if (type == 15)
                type = 10;

            bool changed = ChangeTerrain(tileX, tileY, trap.Owner, trap.Quality >> 1, trap.ZPos >> 3, type,
                trap.XPos, trap.YPos, host);

            _session.TrapLog.Detail = string.Format("-> {0}/{1}+{2}/{3}: height {4}, floor {5}, wall {6}, type {7}", tileX, tileY,
                trap.XPos, trap.YPos, trap.ZPos >> 3, trap.Quality >> 1, trap.Owner, type);

            return changed;
        }

        /// <summary>change_terrain (see FireChangeTerrain). adjust: 0 the trap's form; 1 and 3 raise or lower each square
        /// by one instead of setting height; 4 also allows height 0xF (the oscillator and the pit).</summary>
        public bool ChangeTerrain(int x, int y, int wall, int floor, int height, int type, int dx, int dy,
            IUWTrapHost host, int adjust = 0)
        {
            UWLevel? level = host.World.Level;

            if (level == null)
                return false;

            bool solid = false;
            bool changed = false;
            UWTerrain? terrain = host.World.Data != null ? host.World.Data.GameData.Terrain : null;

            for (int tileX = x; tileX <= x + dx; tileX++)
            {
                for (int tileY = y; tileY <= y + dy; tileY++)
                {
                    UWTile? tile = level.GetTile(tileX, tileY);

                    if (tile == null)
                        continue;

                    changed = true;

                    int old = tile.FloorHeight >> 4;
                    bool wasSolid = tile.TileType == UWTile.TileTypeEnum.solid;

                    if (adjust == 1 || adjust == 3)
                        height = old + 2 - adjust;

                    if (height >= 0 && height <= MaxTerrainHeight)
                        tile.FloorHeight = (ushort)(height << 4);

                    if (height == 0xF && adjust == 4)
                        tile.FloorHeight = 0xF << 4;

                    if (floor < FloorLimit && level.TextureInfos != null && floor + tile.FloorSlotBase < level.TextureInfos.Length)
                    {
                        tile.SetFloorTexture(floor, level.TextureInfos);

                        UWTerrain.TerrainType terrainType = terrain != null ? terrain.GetFloorTerrain(tile.TextureFloor) : UWTerrain.TerrainType.Normal;

                        if (terrainType == UWTerrain.TerrainType.Lava)
                            solid = (_session.Random.Next(0x8000) & 1) != 0;
                        else if (terrainType == UWTerrain.TerrainType.Water)
                            solid = true;
                    }

                    if (wall < WallLimit && level.TextureInfos != null && wall < level.TextureInfos.Length)
                        tile.SetWallTexture(wall, level.TextureInfos);

                    if (type < TypeLimit)
                    {
                        tile.TileType = (UWTile.TileTypeEnum)type;
                        tile.Slope = (byte)(type >= (int)UWTile.TileTypeEnum.slope_n ? 16 : 0);

                        if (tile.TileType == UWTile.TileTypeEnum.solid)
                            solid = true;
                    }

                    if (wasSolid && tile.TileType != UWTile.TileTypeEnum.solid)
                        host.SpawnPendingObjectsInTile(tileX, tileY);

                    int newHeight = tile.FloorHeight >> 4;

                    if (newHeight == old)
                        continue;

                    _session.TrapEffects.MoveCreaturesWithFloor(host.World, tileX, tileY, old << 3, newHeight << 3);

                    // The player, wherever filter lets him through (on the square, or reaching over from a neighbour).
                    MovePlayerWithFloor(tileX, tileY, old, newHeight, adjust, host);

                    // The square and, at the change's edge, the neighbours beyond it (xmin..xmax, ymin..ymax).
                    int fromX = tileX == x && tileX > 1 ? tileX - 1 : tileX;
                    int toX = tileX == x + dx && tileX < 0x3F ? tileX + 1 : tileX;
                    int fromY = tileY == y && tileY > 1 ? tileY - 1 : tileY;
                    int toY = tileY == y + dy && tileY < 0x3F ? tileY + 1 : tileY;

                    for (int nearX = fromX; nearX <= toX; nearX++)
                    {
                        for (int nearY = fromY; nearY <= toY; nearY++)
                            MoveWithFloor(level.GetTile(nearX, nearY), tileX, tileY, old, newHeight, solid, host);
                    }
                }
            }

            if (changed)
                host.RebuildGeometry();

            return changed;
        }

        /// <summary>raise_up and put_down over one square's list, for the things filter lets through.</summary>
        private void MoveWithFloor(UWTile? near, int changedX, int changedY, int old, int newHeight, bool solid,
            IUWTrapHost host)
        {
            if (near == null)
                return;

            UWLevel level = LevelOf(host);
            UWCommonObjectProperties? common = host.World.Data != null ? host.World.Data.GameData.CommonObjectProperties : null;
            int newZ = newHeight << 3;
            int oldZ = old << 3;

            foreach (UWObject obj in new List<UWObject>(near.ObjectsInTile))
            {
                if (obj == null || obj is UWNpc || !TerrainMoves(obj, near.X, near.Z, changedX, changedY, old, newHeight, common))
                    continue;

                int index = level.Masterlist.IndexOf(obj);
                bool isStatic = index >= UWLevArkLayout.MobileCount;

                if (newHeight > old)
                {
                    // Lifted above the ceiling: struck for 0xFF (damage_item, type 0).
                    if (common != null && common.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry) && newZ + entry.Height > 0x7F)
                        host.World.Blows.Damage(UWDamageTarget.ObjectOf(obj), UWBlow.Trap(0xFF, 0));

                    if (obj.ZPos >= newZ)
                        continue;
                }
                else if (obj.ZPos != oldZ)
                    continue;

                int was = obj.ZPos;

                obj.ZPos = (ushort)newZ;
                host.OnObjectHeightChanged(obj, was);

                // Obj_Punt(..., 0): a lying thing on a square turned to water, lava or rock goes, unless it is tenacious
                // against range 10 (Obj_Elem_Fate, UWObjectLimitRules.CullingTest).
                if (isStatic && solid && UWObjectLimitRules.CullingTest(obj, PuntRange, common, level.Masterlist,
                        () => _session.Random.Next(0x8000)))
                    host.World.Objects.Remove(obj);
            }
        }

        /// <summary>Obj_Punt's range for Obj_Elem_Fate.</summary>
        private const int PuntRange = 10;

        /// <summary>filter (uw2 WORLDEV.C): whether a thing on square (nearX, nearY) moves with the floor of the changed
        /// square - anything on it but traps and doors, and from a neighbour a thing at the right height whose footprint
        /// reaches over the edge.</summary>
        public static bool TerrainMoves(UWObject obj, int nearX, int nearY, int changedX, int changedY, int old, int newHeight,
            UWCommonObjectProperties? common)
        {
            int major = UWObjectIds.Major(obj.ID);

            if (major == UWObjectMechanics.TrapMajorClass || major == RectMajorClass)
                return false;

            int radius = common != null && common.TryGet(obj.ID, out UWCommonObjectProperties.Entry entry) ? entry.Radius : 0;

            return TerrainMovesAt(nearX, nearY, changedX, changedY, old, newHeight, obj.XPos, obj.YPos, obj.ZPos, radius);
        }

        /// <summary>filter's test for a thing at fine x, y (0 to 7) and zpos with its radius on square (nearX, nearY):
        /// anything on the changed square, and from a neighbour a thing at the right height reaching over the edge.</summary>
        public static bool TerrainMovesAt(int nearX, int nearY, int changedX, int changedY, int old, int newHeight,
            int fineX, int fineY, int zPos, int radius)
        {
            if (nearX == changedX && nearY == changedY)
                return true;

            if (old > newHeight ? zPos != old << 3 : zPos < old << 3 || zPos >= newHeight << 3)
                return false;

            int x = ((nearX - changedX) << 3) + fineX;
            int y = ((nearY - changedY) << 3) + fineY;

            bool reachesX = (x < 0 && x + radius >= 0) || (x > 7 && x - radius <= 7) || nearX == changedX;
            bool reachesY = (y < 0 && y + radius >= 0) || (y > 7 && y - radius <= 7) || nearY == changedY;

            return reachesX && reachesY;
        }

        /// <summary>
        /// raise_up and put_down for ThePlayer (WORLDEV.C): the player stands in no square's list here, so the terrain
        /// change asks him apart - where his feet are, filter's test with the adventurer's radius, then the motion follows
        /// the floor (IUWPlayerAvatar.FollowFloor; set onto a step of one, adjust 1 or 3, else put in the air).
        /// </summary>
        private void MovePlayerWithFloor(int changedX, int changedY, int old, int newHeight, int adjust, IUWTrapHost host)
        {
            IUWPlayerAvatar player = host.World.Player;

            if (!player.HasBody)
                return;

            UWSpot feet = player.FeetSpot;

            if (!feet.IsOnMap || System.Math.Abs(feet.Tile.X - changedX) > 1 || System.Math.Abs(feet.Tile.Y - changedY) > 1)
                return;

            UWCommonObjectProperties? common = host.World.Data != null ? host.World.Data.GameData.CommonObjectProperties : null;
            int radius = common != null && common.TryGet(UWObjectMechanics.AdventurerObjectId, out UWCommonObjectProperties.Entry entry)
                ? entry.Radius : 0;

            if (!TerrainMovesAt(feet.Tile.X, feet.Tile.Y, changedX, changedY, old, newHeight, feet.FineX, feet.FineY, feet.ZPos, radius))
                return;

            player.FollowFloor(old << 3, newHeight << 3, adjust == 1 || adjust == 3);
        }

        /// <summary>MAJOR_RECT: the doors and the other things of class 5, which a floor change never moves.</summary>
        private const int RectMajorClass = 5;

        // ------------------------------------------------- Create object, door, delete, inventory

        /// <summary>The adventurer, a create trap's template for a random castle monster (ITEM_ADVENTURER).</summary>
        public const int AdventurerTemplateId = 0x7F;

        /// <summary>The Tombs of Praecor Loth (world 6 counted from 0, levels 49-56) create nothing once quest 7 is set
        /// (quests[1] bit 3; Praecor Loth's death sets it, WORLDEV.C:805).</summary>
        public const int TombsWorld = 6;

        public const int TombsClearedQuest = 7;

        private const int LevelsPerWorld = 8;

        /// <summary>
        /// TRAP_CREATE_OBJECT (TRIGGER.C:523): nothing when rand() * 0x3F / 0x8000 is below the quality
        /// (UWTrapRules.CreateObjectRollFails), when the trap has the quantity bit, when no template is linked, when a
        /// temporary creature is about the template (dont_create_wandering_monster_here - the first game's crowding
        /// area), or in world 6 once quest 7 is set. THE ADVENTURER TEMPLATE (0x7F) becomes a random castle monster for
        /// the copy (RollCastleMonster): the template takes its kind and a new creature's set-up (init_this_critter,
        /// UWNpc.InitialiseAsNew, home 32/32) and the loner bit, is copied, and is an adventurer again; the copy
        /// is hostile and temporary. The copy - the record and the first thing it holds (UWObject.Clone) - is put down
        /// near the target square at the template's spot (put_at with range 4). The chain ends here either way.
        /// </summary>
        private bool FireCreateObject(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            if (!host.AlwaysFireCreateObjectTraps && UWTrapRules.CreateObjectRollFails(_session.Random.Next(0x8000), trap.Quality))
            {
                _session.TrapLog.Detail = "-> the roll: nothing";

                return true;
            }

            if (trap.HasQuantity)
            {
                _session.TrapLog.Detail = "-> quantity bit: nothing";

                return true;
            }

            UWLevel level = LevelOf(host);
            UWObject? template = UWObjectMechanics.GetLinkedObject(trap, level.Masterlist);
            UWPlayerRecordUw2? file = Record(host);

            if (template == null)
                return false;

            if (UWObjectIds.IsCreature(template.ID) && host.World.Creatures.Find(UWTileArea.Around(new UWTilePos(template.TileX, template.TileY),
                    host.World.Session.Rules.Respawn.CrowdTilesBack, host.World.Session.Rules.Respawn.CrowdTilesForward, UWCreatureTile.Body),
                    UWCreatureFilter.Spawned, new List<UWCreatureRef>()) > 0)
            {
                _session.TrapLog.Detail = "-> a wandering creature is about: nothing";

                return true;
            }

            if (file != null && (level.LevelNumber - 1) / LevelsPerWorld == TombsWorld && file.GetQuest(TombsClearedQuest) != 0)
            {
                _session.TrapLog.Detail = "-> the Tombs are cleared: nothing";

                return true;
            }

            bool castleMonster = template.ID == AdventurerTemplateId && template is UWNpc;

            if (castleMonster)
            {
                int kind = RollCastleMonster(level.LevelNumber, file != null ? file.XClock(CastleXClock) : 0,
                    file != null ? file.CharacterLevel : 1, host.World.Data != null ? host.World.Data.GameData.ObjectClassProperties : null);

                if (kind < 0)
                {
                    _session.TrapLog.Detail = "-> no castle monster fits";

                    return false;
                }

                template.ID = (ushort)kind;

                UWNpc setUp = (UWNpc)template;
                int vitality = host.World.Data != null && host.World.Data.GameData.ObjectClassProperties.TryGetCritter(kind, out UWObjectClassProperties.Critter stats)
                    ? stats.Vitality : 0;

                setUp.InitialiseAsNew(vitality, _session.Random.Next(UWNpc.NewCreatureHitPointRollRange), _session.Game.Critter);
                setUp.AttitudeLocked = true;
            }

            UWObject copy = UWObject.Clone(template, level.Masterlist);

            if (castleMonster)
                template.ID = AdventurerTemplateId;

            if (castleMonster && copy is UWNpc npc)
            {
                npc.Attitude = UWNpc.AttitudeHostile;
                npc.IsTemporary = true;
            }

            bool placed = host.World.Objects.PutAt(copy, new UWTilePos(tileX, tileY), UWTrapRules.CreateObjectPutAtRange);

            _session.TrapLog.Detail = string.Format("-> 0x{0:X3}{1} {2}", copy.ID, castleMonster ? " (castle monster)" : string.Empty,
                placed ? "placed" : "found no room");

            return placed;
        }

        /// <summary>The castle's plot clock (XC_CASTLE).</summary>
        public const int CastleXClock = 1;

        /// <summary>The first creature item (FIRST_CREATURE).</summary>
        private const int FirstCreature = 0x40;

        /// <summary>
        /// The random castle monster (TRIGGER.C:538): lo = ((level within the world * 3) + the castle clock) / 9, at least
        /// 1; range = the character level + the castle clock + 1, at most 16; the kind 0x40 + (rand() % lo) * 16 +
        /// rand() % range, drawn again until eligible_castle_monster takes it (strength 0 never, else one time in its
        /// strength). -1 when none fits after many draws (the original would draw on for ever).
        /// </summary>
        public int RollCastleMonster(int dungeonLevel, int castleClock, int characterLevel, UWObjectClassProperties? properties)
        {
            int low = ((((dungeonLevel - 1) % LevelsPerWorld) + 1) * 3 + castleClock) / 9;
            int range = System.Math.Min(16, characterLevel + castleClock + 1);

            if (low < 1)
                low = 1;

            if (properties == null || range < 1)
                return -1;

            for (int draw = 0; draw < 4096; draw++)
            {
                int kind = ((_session.Random.Next(0x8000) % low) << 4) + (_session.Random.Next(0x8000) % range) + FirstCreature;

                if (properties.TryGetCritter(kind, out UWObjectClassProperties.Critter stats) && stats.Power != 0
                    && _session.Random.Next(0x8000) % stats.Power == 0)
                    return kind;
            }

            return -1;
        }

        /// <summary>
        /// DoWanderingMonsters' UseTrap (TRIGGER.C:1033): a create-object trap without flags whose template is a mobile
        /// record marks the template temporary and runs at its own square (as the respawn pass hands it). False for any
        /// other trap.
        /// </summary>
        public bool FireWanderingTrap(UWObject trap, int tileX, int tileY, IUWTrapHost? host)
        {
            UWLevel? level = host?.World.Level;

            if (trap == null || host == null || level == null || trap.ID != UWObjectMechanics.CreateObjectTrapId || (trap.Flags & 0xF) != 0
                || trap.Quantity <= 0 || trap.Quantity >= UWLevArkLayout.MobileCount)
                return false;

            if (UWObjectMechanics.GetLinkedObject(trap, level.Masterlist) is UWNpc template)
                template.IsTemporary = true;

            UWObject carrier = SquareCarrier(tileX, tileY);

            // A chain of its own for the log: set off by the game, a test mark on the trap's square tags it (UWTrapLog).
            _session.TrapLog.BeginChain(carrier, host, "the game");

            try
            {
                return SetOffTrap(trap, carrier, null, host, 0);
            }
            finally
            {
                _session.TrapLog.EndChain();
            }
        }

        /// <summary>
        /// TRAP_DOOR (TRIGGER.C:594): the door on the target square opens (1), closes (2) or toggles (3) - a moving door
        /// is turned round as in the first game (UWLevelDoor.AnswerTrap); THEN, only when the trap's owner is set, the lock
        /// goes and a copy of the trap's linked lock takes its place. The first game swaps the lock first and always.
        /// </summary>
        private bool FireDoor(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            UWObject? doorData = UWTrapRules.FindDoorInTile(tileX, tileY, host.World.Level);
            UWLevelDoor? door = doorData != null ? host.World.Doors.Find(doorData) : null;

            if (door == null)
            {
                _session.TrapLog.Detail = "-> no door there";

                return true;
            }

            UWLevelDoor.TrapOutcome outcome = door.AnswerTrap(trap.Quality);

            if (outcome.Toggle)
                door.Toggle(host.Firing.Opener);

            bool swapsLock = host.World.Session.Game.Traps.SwapsLock(trap.Owner);

            if (swapsLock)
                door.ReplaceLock(!trap.HasQuantity ? UWObjectMechanics.GetLinkedObject(trap, LevelOf(host).Masterlist) : null);

            _session.TrapLog.Detail = string.Format("-> door {0}/{1}: {2}{3}", tileX, tileY, outcome.Toggle ? "moves" : "stays",
                swapsLock ? ", lock swapped" : string.Empty);

            return true;
        }

        /// <summary>
        /// TRAP_DELETE_OBJECT (TRIGGER.C:649): the object the trap links to, on square (quality, owner). A trap or a
        /// trigger goes as trap_obj_del has it (UWTrapChainRemoval.DeleteTrapObject: a trigger counts its
        /// trap's triggers down, the last takes the trap along); anything else leaves the world with what it holds.
        /// </summary>
        private bool FireDeleteObject(UWObject trap, IUWTrapHost host)
        {
            UWLevel level = LevelOf(host);
            UWObject? victim = UWObjectMechanics.GetLinkedObject(trap, level.Masterlist);

            if (victim == null)
                return false;

            _session.TrapLog.Detail = string.Format("-> 0x{0:X3} on {1}/{2}", victim.ID, trap.Quality, trap.Owner);

            if (UWObjectIds.Major(victim.ID) == UWObjectMechanics.TrapMajorClass)
            {
                new UWTrapChainRemoval(level, UWGameProfiles.Uw2).DeleteTrapObject(victim, level.GetTile(trap.Quality, trap.Owner));

                return true;
            }

            return host.World.Objects.Remove(victim);
        }

        /// <summary>
        /// TRAP_INVENTORY (TRIGGER.C:664): the item quality * 32 + owner, searched as FindObj does (the paperdoll, the
        /// backpack, then inside them); it trips - the else branch - when it is not carried, when fine x asks for it worn
        /// and it is not (ObjWorn: armour slots 0-4, the rings 9 and 10, a shield in the off hand), or when z asks for
        /// at least that many of a counted stack. The first game ends the chain where this takes the else branch.
        /// </summary>
        public bool InventoryTrips(UWObject trap, IUWTrapHost host)
        {
            int wanted = UWObjectMechanics.GetInventoryTrapItemId(trap);
            int slot = -1;
            UWObject? found = host.World.Player.Inventory?.FindLikeFindObj(wanted, out slot);

            if (found == null)
                return true;

            UWPlayerRecordUw2? file = Record(host);

            if (trap.XPos != 0 && !ObjWorn(wanted, slot, file != null && file.LeftyBit))
                return true;

            return trap.ZPos > 0 && found.HasQuantity && (found.Quantity & UWObjectRecordCodec.SpecialLinkBit) == 0
                && trap.ZPos > found.Quantity;
        }

        /// <summary>ObjWorn (uw2 INVDATA.C:382): slots 0-4 and 9-10 always; the hand at lefty + 7 for a shield (major 0,
        /// minor 2 or 3, class index 0xB-0xF).</summary>
        public static bool ObjWorn(int id, int slot, bool lefty)
        {
            if ((slot >= 0 && slot <= 4) || slot == 9 || slot == 10)
                return true;

            if ((lefty ? 1 : 0) + 7 != slot)
                return false;

            return (id >> 6) == 0 && ((id & 0x30) >> 4) >= 2 && (id & 0xF) >= 0xB;
        }

        // ------------------------------------------------- The spell trap

        /// <summary>
        /// TRAP_SPELL (TRIGGER.C:517): inanimate_spell -> do_spell(quality, owner) with the TRAP as the caster and whoever
        /// set it off as the target. With an object as the caster the lasting spells of classes 0 to 3 do nothing
        /// (set_curmagic only for the player), nor do a heal (it heals the trap), a backfire, restoring mana or the
        /// extra spells but Tremor (xt_spells: "caster == ThePlayer || sub == 9"). The shipped traps use class 5 (the
        /// missiles), 11/9 (Tremor), 13/5 (hallucination), 14 (cutscenes) and 0/0 (nothing). The casting is engine work
        /// (IUWTrapHost.FireSpellTrap, the second game's branch).
        /// </summary>
        private bool FireSpell(UWObject trap, int tileX, int tileY, IUWTrapHost host)
        {
            int major = trap.Quality;
            int minor = trap.Owner;

            if (!SpellTrapCasts(major, minor))
            {
                _session.TrapLog.Detail = string.Format("-> spell {0}/{1}: nothing with a trap as the caster", major, minor);

                return true;
            }

            _session.TrapLog.Detail = string.Format("-> spell {0}/{1}", major, minor);

            return _session.TrapEffects.CastSpellTrap(trap, tileX, tileY, major, minor, host);
        }

        /// <summary>The targeted spells' class (do_spell's case 7, nail_1area).</summary>
        private const int TargetSpellClass = 7;

        /// <summary>Whether a spell trap of this class and minor does anything (see FireSpell).</summary>
        public static bool SpellTrapCasts(int major, int minor)
        {
            if (major <= 4 || major == 9 || major == 10)
                return false;

            // Class 7, the targeted spells: nail_1area gives only the PLAYER a target (uw2 combat/SPELLS.C:783-795), so a
            // trap as the caster does nothing.
            if (major == TargetSpellClass)
                return false;

            return major != UWExtraSpellRulesUw2.MajorClass || (minor & 0x3F) == UWExtraSpellRulesUw2.TremorSpell;
        }

        // ------------------------------------------------- checkTrap

        /// <summary>sp_true_sight (uw2 SPELLS2.C:439): the first look trigger (0x1A3) in the thing's chain goes off with mode 5
        /// as by the player, his Search raised to searchSkill for the call. False when the thing holds none.</summary>
        public bool RevealLook(UWObject? obj, IUWTrapHost? host, int searchSkill)
        {
            UWLevel? level = host?.World.Level;

            if (obj == null || level == null || obj.HasQuantity)
                return false;

            foreach (UWObject held in obj.Contents)
            {
                if (held != null && held.ID == UWObjectMechanics.LookTriggerId)
                {
                    UseTrigger(obj, held, LookMode, host, searchSkill);

                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// checkTrap (uw2 obj/OBJUSE.C:388): the traps and triggers in obj's chain after something happened to it -
        /// mode 4 a use, 8 and 9 a door opening and closing, 0xB an unlock. The first trap-class thing of the chain; on a
        /// switch only one, and a switch that is on (index above 7) takes the second. A trigger goes to UseTrigger with
        /// obj as the thing acted on, then the next trap-class thing after it; a plain trap without flags, other than a
        /// door trap, goes off on a use only, at the object's square (tileX, tileY), and is deleted.
        /// </summary>
        public void CheckTrap(UWObject? obj, int mode, int tileX, int tileY, IUWTrapHost? host, int searchSkill = 0)
        {
            UWLevel? level = host?.World.Level;

            if (obj == null || host == null || level == null || obj.HasQuantity)
                return;

            // Over a copy: a one-shot trigger leaves the chain once it has run.
            List<UWObject> chain = new List<UWObject>(obj.Contents);
            int at = NextTrapClass(chain, 0);
            bool runNext = true;
            int levelBefore = _session.TrapRules.LevelIndexOf(host);

            if ((obj.ID & SwitchClassMask) == SwitchClassBase)
            {
                runNext = false;

                if ((obj.ID & SwitchOnBit) != 0 && at >= 0)
                {
                    int second = NextTrapClass(chain, at + 1);

                    if (second >= 0)
                        at = second;
                }
            }

            for (int guard = 0; at >= 0 && guard < MaxDepth; guard++)
            {
                UWObject trap = chain[at];

                if (IsTrigger(trap.ID))
                {
                    int next = NextTrapClass(chain, at + 1);

                    UseTrigger(obj, trap, mode, host, searchSkill);

                    if (_session.TrapRules.LevelIndexOf(host) != levelBefore || !runNext)
                        return;

                    at = next;

                    continue;
                }

                if ((trap.Flags & 0xF) == 0 && mode == UseMode && trap.ID != UWObjectMechanics.DoorTrapId)
                {
                    SetOffTrap(trap, SquareCarrier(tileX, tileY), obj, host, 0);
                    new UWTrapChainRemoval(level, UWGameProfiles.Uw1).RemoveTrapFromChain(obj, trap);
                }

                return;
            }
        }

        /// <summary>SetOffTrap takes a square where ours takes the trigger that names it: a stand-in trigger for a trap set
        /// off without one (a plain trap on a used thing, a fumbled disarm of one).</summary>
        public static UWObject SquareCarrier(int tileX, int tileY)
        {
            return new UWObject((ushort)UWObjectMechanics.UseTriggerId) { Quality = (ushort)tileX, Owner = (ushort)tileY };
        }

        /// <summary>Obj_InList(.., MAJOR_TRAP, -1, -1): the first trap-class thing from from on, or -1.</summary>
        private static int NextTrapClass(List<UWObject> chain, int from)
        {
            for (int at = from; at < chain.Count; at++)
            {
                if (chain[at] != null && UWObjectIds.Major(chain[at].ID) == UWObjectMechanics.TrapMajorClass)
                    return at;
            }

            return -1;
        }

        // ------------------------------------------------- Finding and disarming

        /// <summary>
        /// DetectedTrap (uw2 game/SKILLS.C:874): a trigger of minor class 3 in the thing's chain (UWObjectSpellRulesUw2.TryFindTrap)
        /// and skill_check(skill, 10 + twice the world); null when there is none (the original's 0). The look asks on a
        /// success, Detect Trap reports a success; Remove Trap goes on for any result but a plain failure ("if
        /// (DetectedTrap(target, 0x2D))" - a critical failure is not 0).
        /// </summary>
        public UWSkillCheck.ResultEnum? DetectTrap(UWObject obj, List<UWObject?> records, int skill, int dungeonLevel)
        {
            if (!UWObjectSpellRulesUw2.TryFindTrap(obj, records, out _, out _))
                return null;

            return _session.SkillCheck.Check(skill, UWObjectSpellRulesUw2.DetectTarget(dungeonLevel));
        }

        /// <summary>
        /// RemoveTrap (uw2 game/SKILLS.C:893): skill_check(skill, 8 + the world) on the found trigger's trap.
        ///   success        "The <trap> on the <thing> was successfully disarmed." - the trap goes from the trigger's
        ///                  target square with every trigger aiming at it (delete_trap), the thing's own one included when it
        ///                  lies in the level;
        ///   critical fail  "Your bumbling attempts have set off the <trap>." - the trigger goes off with mode -1, the
        ///                  player setting it off and the thing acted on;
        ///   failure        "Unable to defuse trap.".
        /// Null when the thing holds no such trigger. The messages go to the firing's presentation.
        /// </summary>
        public UWSkillCheck.ResultEnum? RemoveTrap(UWObject obj, int skill, IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;
            DataImport? data = host.World.Data;

            if (level == null || !UWObjectSpellRulesUw2.TryFindTrap(obj, level.Masterlist, out UWObject? trigger, out UWObject? trap))
                return null;

            UWSkillCheck.ResultEnum result = _session.SkillCheck.Check(skill, UWObjectSpellRulesUw2.DisarmTarget(level.LevelNumber));
            IUWPresentation shown = host.World.Presentation;
            string trapName = _session.ObjectSpellRulesUw2.TrapName(trap);

            if (UWSkillCheck.IsSuccess(result))
            {
                shown.AddMessage("The " + trapName + " on the " + _session.Texts.ObjectName(obj.ID)
                    + _session.Texts.General(UWObjectSpellRulesUw2.DisarmedString));

                if (trap != null)
                    new UWTrapChainRemoval(level, UWGameProfiles.Uw2).AfterOneShotTrigger(trigger, trap);

                return result;
            }

            if (result == UWSkillCheck.ResultEnum.CriticalFailure)
            {
                shown.AddMessage(_session.Texts.General(UWObjectSpellRulesUw2.SetOffString) + trapName
                    + _session.Texts.General(UWObjectSpellRulesUw2.PeriodString, "."));

                UseTrigger(obj, trigger, ChainMode, host);

                return result;
            }

            shown.AddGeneralMessage(UWObjectSpellRulesUw2.UnableToDefuseString);

            return result;
        }

        /// <summary>"You found a trap! Do you wish to try to disarm it? " (string 0x103 of block 1, ours one higher).</summary>
        public const int TrapFoundString = 0x103 + 1;

        // ------------------------------------------------- The second game's own kinds

        public const int SpecialEffectTrapId = 0x184;

        public const int SkillTrapId = 0x18A;

        public const int ExperienceTrapId = 0x191;

        public const int JumpTrapId = 0x192;

        public const int ChangeFromTrapId = 0x193;

        public const int ChangeToTrapId = 0x194;

        public const int OscillatorTrapId = 0x195;

        public const int ProximityTrapId = 0x196;

        public const int PitTrapId = 0x197;

        public const int BridgeTrapId = 0x198;

        /// <summary>
        /// TRAP_SPECIAL_EFFECT (do_sfx, uw2 event/WORLDEV.C:635) with the trap's quality as the type and owner as the
        /// argument: 5 to 8 flash the screen in colour owner + 0x40 * (8 - type), 2 plays sound owner + 0x64, 4 shakes the
        /// screen for owner * 2. The flash waits for the second game's presentation (its FlashWindow is empty so far).
        /// </summary>
        private bool FireSpecialEffect(UWObject trap, IUWTrapHost host)
        {
            int type = trap.Quality;
            int argument = trap.Owner;
            IUWPresentation shown = host.World.Presentation;

            switch (type)
            {
                case 5:
                case 6:
                case 7:
                case 8:
                    shown.FlashWindow(argument + (0x40 * (8 - type)), FlashSeconds);
                    _session.TrapLog.Detail = string.Format("-> flash in colour {0}", argument + (0x40 * (8 - type)));

                    return true;

                case 2:
                    shown.PlaySoundAtPlayer((argument + SoundBase) & 0xFF);
                    _session.TrapLog.Detail = string.Format("-> sound 0x{0:X}", (argument + SoundBase) & 0xFF);

                    return true;

                case 4:
                    shown.ShakeScreen((argument << 1) & 0xFF);
                    _session.TrapLog.Detail = string.Format("-> shake {0}", (argument << 1) & 0xFF);

                    return true;

                default:
                    _session.TrapLog.Detail = string.Format("-> type {0}: nothing", type);

                    return true;
            }
        }

        /// <summary>do_sfx's sounds start at 0x64.</summary>
        private const int SoundBase = 0x64;

        /// <summary>fill_FB's flash, as long as the first game's coloured flashes last.</summary>
        private const float FlashSeconds = 0.25f;

        /// <summary>
        /// TRAP_SKILL (TRIGGER.C:364): the value of quality - 0 to 2 an attribute (strength, dexterity, intelligence), 3 the
        /// value 15, 4 and up the skill quality - 4 in the record's numbering - against owner * 3: with heading 1 a
        /// skill_check that must not fail, else a plain comparison. When it PASSES the chain takes the else branch.
        /// </summary>
        private bool SkillPasses(UWObject trap, IUWTrapHost host)
        {
            UWPlayerVitals? vitals = host.World.Player.Vitals;
            int which = trap.Quality;
            int value = vitals == null ? 0
                : which == 0 ? vitals.Skills.Strength : which == 1 ? vitals.Skills.Dexterity : which == 2 ? vitals.Skills.Intelligence
                : which == 3 ? 15 : vitals.Skills.GetSkillByNumber(which - 4);
            int difficulty = trap.Owner * 3;
            bool failed = trap.Heading == 1
                ? _session.SkillCheck.Check(value, difficulty) <= UWSkillCheck.ResultEnum.Failure
                : value < difficulty;

            _session.TrapLog.Detail = string.Format("-> {0} {1} against {2}{3}: {4}", which < 3 ? "attribute" : which == 3 ? "fixed" : "skill",
                value, difficulty, trap.Heading == 1 ? " (rolled)" : string.Empty, failed ? "failed, on" : "passed, else branch");

            return !failed;
        }

        /// <summary>
        /// TRAP_PROXIMITY (TRIGGER.C:386): whether who set it off stands in the rectangle from the target square to quality
        /// squares east and owner squares north, and - unless fine x is set - not above the trap's height, and - unless
        /// fine y is set - above it. Outside, the chain takes the else branch. The player's spot is the world's, a
        /// creature's its record's (UWTrapFiring.SetterSpot); a thing's is not known and counts as outside.
        /// </summary>
        private bool WithinProximity(UWObject trap, UWObject trigger, IUWTrapHost host)
        {
            (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);
            UWSpot spot = host.Firing.ByCreature || host.Firing.ByThing ? host.Firing.SetterSpot : host.World.Player.FeetSpot;

            bool inside = ProximityHolds(trap, x, y, spot);

            _session.TrapLog.Detail = string.Format("-> {0} {1}/{2} z {3}: {4}", host.Firing.ByCreature ? "creature" : host.Firing.ByThing ? "thing" : "player",
                spot.Tile.X, spot.Tile.Y, spot.ZPos, inside ? "inside, on" : "outside, else branch");

            return inside;
        }

        /// <summary>The proximity test for a spot (see WithinProximity), the target square given.</summary>
        public static bool ProximityHolds(UWObject trap, int x, int y, UWSpot spot)
        {
            if (!spot.IsOnMap)
                return false;

            int spotX = spot.Tile.X;
            int spotY = spot.Tile.Y;
            int z = spot.ZPos;

            return spotX >= x && spotY >= y && spotX - x <= trap.Quality && spotY - y <= trap.Owner
                && (trap.XPos != 0 || z <= trap.ZPos) && (trap.YPos != 0 || z > trap.ZPos);
        }

        /// <summary>TRAP_EXPERIENCE (TRIGGER.C:501): ((quality * 8 + (owner &amp; 7)) - 0x100) * 2^(owner &gt;&gt; 3), which can be
        /// negative, through player_get_exp (UWPlayerSkills.ChangeExperience).</summary>
        public static int ExperienceOf(UWObject trap)
        {
            return ((trap.Quality << 3) + (trap.Owner & 7) - 0x100) * (1 << (trap.Owner >> 3));
        }

        private bool FireExperience(UWObject trap, IUWTrapHost host)
        {
            UWPlayerVitals? vitals = host.World.Player.Vitals;

            if (vitals == null)
                return false;

            vitals.Skills.ChangeExperience(ExperienceOf(trap), LevelOf(host).LevelNumber);
            _session.TrapLog.Detail = string.Format("-> experience {0}", ExperienceOf(trap));

            return true;
        }

        /// <summary>TRAP_JUMP (set_jmp(quality, owner, heading)): the mover that set it off jumps when fast enough. The player
        /// through the avatar; a creature's or a thing's jump is not built (none of the shipped jump traps answers them).</summary>
        private bool FireJump(UWObject trap, IUWTrapHost host)
        {
            if (host.Firing.ByCreature || host.Firing.ByThing)
            {
                _session.TrapLog.Detail = "-> not the player: not built";

                return false;
            }

            bool jumped = host.World.Player.Jump(trap.Quality, trap.Owner != 0, trap.Heading);

            // The log tells a throw from too slow a pass.
            _session.TrapLog.Detail = string.Format("-> {0} {1}{2} from speed {3}", jumped ? "jump" : "too slow, no jump", trap.Quality,
                trap.Owner != 0 ? ", stopping" : string.Empty, trap.Heading * 0x2F);

            return true;
        }

        /// <summary>The limits of do_change_grokking's four fields - wall, floor, type, height: a field at its limit in the
        /// change-to trap is left, in the change-from trap matches anything.</summary>
        private static readonly int[] s_grokLimits = { 0x3F, 0x0F, 0x0A, 0x0F };

        /// <summary>A change trap's four fields: quality the wall, heading + zpos bit 4 / 2 the floor, owner the type, zpos's
        /// low four bits the height.</summary>
        public static int[] ChangeFields(UWObject trap)
        {
            return new[] { trap.Quality, trap.Heading + ((trap.ZPos & 0x10) >> 1), trap.Owner, trap.ZPos & 0xF };
        }

        /// <summary>
        /// TRAP_CHANGE_FROM (do_change_grokking, uw2 event/WORLDEV.C): over fine x by fine y squares from the target square
        /// (fine y 0: as many as fine x; fine x 0: the whole map, 1 to 0x3E), every square whose fields match the change-from
        /// trap's - only the fields the linked change-to trap sets are compared, a change-from field at its limit matches
        /// anything - takes the change-to values (change_terrain).
        /// </summary>
        private bool FireChangeFrom(UWObject trap, int x, int y, IUWTrapHost host)
        {
            UWLevel level = LevelOf(host);
            UWObject? toTrap = UWObjectMechanics.GetLinkedObject(trap, level.Masterlist);

            if (toTrap == null)
                return false;

            int[] from = ChangeFields(trap);
            int[] to = ChangeFields(toTrap);
            int startX = x;
            int startY = y;
            int width = trap.XPos;
            int depth = trap.YPos;

            if (width == 0)
            {
                startX = 1;
                startY = 1;
                width = 0x3E;
                depth = 0x3E;
            }
            else if (depth == 0)
                depth = width;

            int changed = 0;

            for (int tileX = startX; tileX < startX + width; tileX++)
            {
                for (int tileY = startY; tileY < startY + depth; tileY++)
                {
                    UWTile? tile = level.GetTile(tileX, tileY);

                    if (tile == null)
                        continue;

                    int[] now = { WallSlot(tile), FloorSlot(tile), (int)tile.TileType, tile.FloorHeight >> 4 };
                    bool matches = true;

                    for (int field = 0; field < 4; field++)
                    {
                        if (to[field] < s_grokLimits[field])
                        {
                            matches &= from[field] == now[field] || from[field] == s_grokLimits[field];
                            now[field] = to[field];
                        }
                    }

                    if (matches && ChangeTerrain(tileX, tileY, now[0], now[1], now[3], now[2], 0, 0, host))
                        changed++;
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} squares changed", changed);

            return true;
        }

        /// <summary>The tile's wall slot (TILE_WALL, raw bits 16-21) and floor slot (raw bits 10-13).</summary>
        public static int WallSlot(UWTile tile)
        {
            return (int)((tile.RawTileData >> 16) & 0x3F);
        }

        public static int FloorSlot(UWTile tile)
        {
            return (int)((tile.RawTileData >> 10) & 0xF);
        }

        /// <summary>
        /// TRAP_OSCILLATOR (TRIGGER.C:401): steps the target square's height (fine x bits 1-2 = 0), floor (1) or wall (2)
        /// by one - up with fine x bit 0 set, else down - while the new value stays within quality to owner (change_terrain
        /// with adjust 4). A height going below a solid square opens it at 15; one going to 16 on an open square closes
        /// it. At the end it turns: fine x bit 0 is cleared at owner on the way up, set at quality on the way down (the
        /// limit 15 for heights, 0x3F with owner 0x10) - and on level 0x44 the sunken moongate is checked
        /// (check_for_sunken_moongate). The trap keeps its direction in its own record.
        /// </summary>
        private bool FireOscillator(UWObject trap, int x, int y, IUWTrapHost host)
        {
            UWLevel level = LevelOf(host);
            UWTile? tile = level.GetTile(x, y);

            if (tile == null)
                return false;

            int mode = (trap.XPos & 6) >> 1;
            int step = (trap.XPos & 1) != 0 ? 1 : -1;
            int floor = FloorLimit;
            int wall = WallLimit;
            int height = 0x3F;
            int type = 0xF;
            int limit = 0x3F;
            int now = 0;

            switch (mode)
            {
                case 0:
                    limit = 0xF;
                    now = height = (tile.FloorHeight >> 4) + step;

                    if (tile.TileType == UWTile.TileTypeEnum.solid && step < 0)
                    {
                        type = (int)UWTile.TileTypeEnum.open;
                        height = 0xF;
                    }
                    else if (tile.TileType == UWTile.TileTypeEnum.open && height == 0x10)
                        type = (int)UWTile.TileTypeEnum.solid;

                    if (trap.Owner == 0x10)
                        limit = 0x3F;

                    break;

                case 1:
                    now = floor = FloorSlot(tile) + step;

                    break;

                case 2:
                    now = wall = WallSlot(tile) + step;

                    break;
            }

            bool moved = trap.Quality <= now && trap.Owner >= now;

            if (moved)
                ChangeTerrain(x, y, wall, floor, height, type, 0, 0, host, 4);

            if (step == 1)
            {
                if (trap.Owner == now && trap.Quality < limit)
                    trap.XPos = (ushort)(trap.XPos & 6);
            }
            else if (trap.Quality == now && trap.Owner < limit)
            {
                trap.XPos = (ushort)((trap.XPos & 6) + 1);

                if (level.LevelNumber == SunkenMoongateLevel)
                    CheckSunkenMoongate(host);
            }

            _session.TrapLog.Detail = string.Format("-> {0} {1} to {2}{3}", mode == 0 ? "height" : mode == 1 ? "floor" : "wall",
                step > 0 ? "up" : "down", now, moved ? string.Empty : " (beyond its range, stays)");

            return true;
        }

        /// <summary>Level 0x44, where the oscillators lower the moongate's square.</summary>
        public const int SunkenMoongateLevel = 0x44;

        /// <summary>check_for_sunken_moongate (TRIGGER.C:1247): once 0x18/2 has risen, it and the squares beside it go down
        /// to 0 and 2/0x15 comes up to 4.</summary>
        private void CheckSunkenMoongate(IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(0x18, 2);

            if (tile == null || (tile.FloorHeight >> 4) == 0)
                return;

            ChangeTerrain(0x18, 2, 0x17, 4, 0, 1, 6, 5, host);
            ChangeTerrain(2, 0x15, 0x14, 4, 4, 1, 0, 0, host);
        }

        /// <summary>
        /// TRAP_PIT (TRIGGER.C:450): a square at height 0 is filled to fine x + fine y * 8 with owner's floor (above 15 it
        /// turns solid); any other is dug to 0 with quality's floor. The type becomes open, or stays when it is open already
        /// (change_terrain with adjust 4).
        /// </summary>
        private bool FirePit(UWObject trap, int x, int y, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);

            if (tile == null)
                return false;

            int height;
            int floor;

            if ((tile.FloorHeight >> 4) == 0)
            {
                height = trap.XPos + ((trap.YPos & 7) << 3);
                floor = trap.Owner;
            }
            else
            {
                height = 0;
                floor = trap.Quality;
            }

            int type = height > 15 ? (int)UWTile.TileTypeEnum.solid
                : tile.TileType != UWTile.TileTypeEnum.open ? (int)UWTile.TileTypeEnum.open : 0x3F;

            ChangeTerrain(x, y, WallLimit, floor, height, type, 0, 0, host, 4);
            _session.TrapLog.Detail = string.Format("-> {0}/{1} to height {2}, floor {3}", x, y, height, floor);

            return true;
        }

        /// <summary>The bridge object (ITEM_BRIDGE).</summary>
        public const int BridgeId = 0x164;

        /// <summary>
        /// TRAP_BRIDGE (TRIGGER.C:469): quality squares from the target square, east with heading 2, west 6, north 0, south
        /// 4 (heading is kept even); owner bits 4-5 say 1 place a bridge (place_bridge: none there yet of that heading and
        /// height, set down at fine 3 or 4 by the heading) or 2 take it away (destroy_bridge); a placed one gets owner's low
        /// bits as its flags.
        /// </summary>
        private bool FireBridge(UWObject trap, int x, int y, IUWTrapHost host)
        {
            trap.Heading = (ushort)(trap.Heading & 6);

            int heading = trap.Heading;
            int sign = heading < 4 ? 1 : -1;
            int dx = (heading & 2) != 0 ? sign : 0;
            int dy = (heading & 2) != 0 ? 0 : sign;
            int mode = trap.Owner >> 4;
            int done = 0;
            int tileX = x;
            int tileY = y;

            for (int left = trap.Quality; left > 0; left--, tileX += dx, tileY += dy)
            {
                if (mode == 1)
                {
                    UWObject? bridge = PlaceBridge(tileX, tileY, trap.ZPos, heading, host);

                    if (bridge != null)
                    {
                        bridge.Flags = (ushort)(trap.Owner & 0xF);
                        done++;
                    }
                }
                else if (mode == 2)
                {
                    UWObject? bridge = FindBridge(tileX, tileY, trap.ZPos, heading, host.World.Level);

                    if (bridge != null && host.World.Objects.Remove(bridge))
                        done++;
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} bridges {1}", done, mode == 1 ? "placed" : mode == 2 ? "removed" : "(nothing to do)");

            return true;
        }

        /// <summary>A bridge of that heading and height on the square, or null.</summary>
        private static UWObject? FindBridge(int x, int y, int z, int heading, UWLevel? level)
        {
            UWTile? tile = level?.GetTile(x, y);

            return tile != null
                ? tile.ObjectsInTile.Find(o => o != null && o.ID == BridgeId && o.Heading == heading && o.ZPos == z) : null;
        }

        /// <summary>place_bridge (TRIGGER.C:1190): the bridge there, or a new one at fine (3 + heading above 2, 3 + heading 2
        /// or 4), that height and heading.</summary>
        private UWObject? PlaceBridge(int x, int y, int z, int heading, IUWTrapHost host)
        {
            UWObject? there = FindBridge(x, y, z, heading, host.World.Level);

            if (there != null)
                return there;

            if (LevelOf(host).GetTile(x, y) == null)
                return null;

            UWObject? bridge = host.World.Data?.GameData.ObjectFactory.CreatePictured(BridgeId, UWObjectFactory.Unset, 0);

            if (bridge == null)
                return null;

            bridge.XPos = (ushort)(3 + (heading > 2 ? 1 : 0));
            bridge.YPos = (ushort)(3 + (heading == 2 || heading == 4 ? 1 : 0));
            bridge.ZPos = z;
            bridge.Heading = (ushort)heading;

            return host.World.Objects.Spawn(bridge, new UWTilePos(x, y)) ? bridge : null;
        }

        // ------------------------------------------------- Enter, exit and pressure plates

        /// <summary>The plate thresholds of check_pplate: more than 4, or 84 with fine y bit 2 (tenths of a stone).</summary>
        public const int LightPlate = 4;

        public const int HeavyPlate = 84;

        /// <summary>
        /// THE ENTER AND EXIT TRIGGERS BEHIND ANOTHER TRIGGER (deviations.everyEnterExitTrigger, Fix bugs of the original):
        /// check_pplate asks only the first trigger of a square as an enter or exit trigger and then
        /// turns to the pressure mode, so one further down the list never goes off. Six such squares ship; two carry content
        /// that is lost so: level 17 (27, 35) the Guardian's speech (spell trap #450, cutscene 5; the original never
        /// plays it), and level 3 (15, 53) and (16, 53), which set game variable 52 to 1 and 0 - SCD.ARK block 1 reads it to
        /// put Miranda where she meets the player, and 1 is set nowhere else. The other four lose nothing (an empty trigger,
        /// the move trigger's own chain again, a variable nothing reads). With the fix every trigger of the mode in hand is
        /// asked; the plates are untouched.
        /// </summary>
        public const bool EveryEnterExitTriggerApplied = true;

        private bool EveryEnterExitTrigger(IUWTrapHost host)
        {
            UWRules? rules = host.World.Session != null ? host.World.Session.Rules : null;

            return rules != null && rules.Deviations.EveryEnterExitTrigger;
        }

        /// <summary>
        /// check_pplate (uw2 event/TRIGGER.C:1091) for the setter the host names, on the square and at height z: mode 6
        /// enter or 0xE exit (a change of square), 7 pressure or 0xF release (a change of height on the square, a pick-up, a
        /// thing coming to rest). Only the first trigger of the square's list is asked as an enter or exit trigger (by the
        /// mover); from then on the mode is the pressure mode. A plate - a trigger of that mode at height z - goes off as by
        /// the player when the weight there crosses its threshold (fine y bit 0 its state: released on pressure, pressed on
        /// release), and then every plate of the square flips (UpdatePlate). With none gone off, a plate of the other mode
        /// that passes the same test flips them without going off. True when the square has a plate.
        /// </summary>
        public bool CheckPlates(UWTile? tile, int z, int mode, IUWTrapHost? host)
        {
            if (tile == null || host == null)
                return false;

            int plateMode = mode;
            bool plate = false;
            bool ran = false;
            UWObject? previous = null;
            UWTrapHostAsPlayer asPlayer = new UWTrapHostAsPlayer(host) { PlateTile = tile };
            bool every = (mode & 7) == EnterMode && EveryEnterExitTrigger(host);

            foreach (UWObject trigger in new List<UWObject>(tile.ObjectsInTile))
            {
                if (trigger == null || !IsTrigger(trigger.ID))
                    continue;

                int triggerMode = ModeOf(trigger.ID);

                if (triggerMode == plateMode && (plateMode & 7) == EnterMode)
                    UseTrigger(null, trigger, plateMode, host);
                // The fix: one behind the first is asked too (the original's loop has turned to the pressure mode by then).
                else if (every && triggerMode == mode)
                    UseTrigger(null, trigger, mode, host);

                if ((plateMode & 7) == EnterMode)
                    plateMode++;

                if ((plateMode & 7) == PressureMode && triggerMode == plateMode)
                {
                    plate = true;

                    if (trigger.ZPos != z || !PlateTurns(trigger, plateMode, tile, host))
                        continue;

                    if (UseTrigger(null, trigger, plateMode, asPlayer))
                        UpdatePlate(trigger, tile, host);

                    ran = true;
                }
                else if ((plateMode & 7) == PressureMode && (triggerMode & 7) == PressureMode)
                    previous = trigger;
            }

            if (previous != null && !ran)
            {
                plate = true;

                if (PlateTurns(previous, plateMode, tile, host))
                    UpdatePlate(previous, tile, host);
            }

            return plate;
        }

        /// <summary>Whether a plate in the state its fine y bit 0 gives changes under mode: a released plate on pressure when
        /// the weight is over its threshold, a pressed one on release when it is not.</summary>
        private bool PlateTurns(UWObject plate, int mode, UWTile tile, IUWTrapHost host)
        {
            bool pressed = (plate.YPos & 1) != 0;

            if (!((pressed && mode == ReleaseMode) || (!pressed && mode == PressureMode)))
                return false;

            bool heavy = WeightOn(tile, plate.ZPos, host) > ((plate.YPos & 4) != 0 ? HeavyPlate : LightPlate);

            return heavy == (mode == PressureMode);
        }

        /// <summary>
        /// update_pplate (TRIGGER.C:1147): every plate of the square (a trigger of mode 7 or 0xF) takes the flipped state in
        /// fine y bit 0, and with the plate's fine y bit 1 the square's floor steps one up when it is pressed now, one down
        /// when released.
        /// </summary>
        public void UpdatePlate(UWObject plate, UWTile tile, IUWTrapHost host)
        {
            int notSet = (plate.YPos & 1) != 0 ? 0 : 1;

            foreach (UWObject at in tile.ObjectsInTile)
            {
                if (at != null && IsTrigger(at.ID) && (ModeOf(at.ID) & 7) == PressureMode)
                    at.YPos = (ushort)(notSet + (at.YPos & 6));
            }

            if ((plate.YPos & 2) == 0)
                return;

            UWLevel? level = host.World.Level;
            int floor = FloorSlot(tile) + (notSet != 0 ? 1 : -1);

            if (level != null && level.TextureInfos != null && floor >= 0 && floor + tile.FloorSlotBase < level.TextureInfos.Length)
            {
                tile.SetFloorTexture(floor, level.TextureInfos);
                host.RebuildGeometry();
            }
        }

        /// <summary>
        /// check_weight with the player's load (OBJECTS.C:530, Ply_Weight): at height z on the square, every lying thing's
        /// mass times its count, a container with what it holds (at that height, as the original walks it); the creatures
        /// whose records stand there; the player when his feet are there, his own mass and his load (the record's carried
        /// weight and the thing on the pointer). Tenths of a stone.
        /// </summary>
        public int WeightOn(UWTile tile, int z, IUWTrapHost host)
        {
            IUWWorld world = host.World;
            UWCommonObjectProperties? common = world.Data != null ? world.Data.GameData.CommonObjectProperties : null;
            int weight = 0;

            foreach (UWObject at in tile.ObjectsInTile)
            {
                if (at != null && !(at is UWNpc))
                    weight += WeightAt(at, z, common, 0);
            }

            List<UWCreatureRef> creatures = new List<UWCreatureRef>();

            world.Creatures.Find(UWTileArea.Around(new UWTilePos(tile.X, tile.Z), 0, 0, UWCreatureTile.Record), UWCreatureFilter.Living, creatures);

            foreach (UWCreatureRef creature in creatures)
            {
                if (creature.Npc != null && creature.Npc.ZPos == z)
                    weight += Mass(creature.ObjectId, common);
            }

            UWSpot feet = world.Player.FeetSpot;

            if (feet.IsOnMap && feet.Tile.X == tile.X && feet.Tile.Y == tile.Z && feet.ZPos == z)
            {
                UWPlayerRecordUw2? file = world.Session != null ? world.Session.PlayerState.Record.FileUw2 : null;
                UWObject? held = world.Player.Inventory != null ? world.Player.Inventory.CursorItem : null;

                weight += Mass(UWObjectMechanics.AdventurerObjectId, common) + (file != null ? file.Weight : 0)
                    + (held != null && common != null ? common.WeighTenthStones(held) : 0);
            }

            return weight;
        }

        private static int Mass(int id, UWCommonObjectProperties? common)
        {
            return common != null && common.TryGet(id, out UWCommonObjectProperties.Entry entry) ? entry.MassTenthStones : 0;
        }

        /// <summary>check_weight's step for one thing at the height (its contents walked at the same height).</summary>
        private static int WeightAt(UWObject obj, int z, UWCommonObjectProperties? common, int depth)
        {
            if (obj.ZPos != z || depth > 8)
                return 0;

            if (obj.HasQuantity)
                return Mass(obj.ID, common) * ((obj.Quantity & UWObjectRecordCodec.SpecialLinkBit) == 0 ? obj.Quantity : 1);

            int weight = Mass(obj.ID, common);

            if (!obj.LinksToTarget)
            {
                foreach (UWObject at in obj.Contents)
                {
                    if (at != null)
                        weight += WeightAt(at, z, common, depth + 1);
                }
            }

            return weight;
        }

        /// <summary>
        /// A mover's change, as the original's physics reports it (change_GrSq, set_phys_data, hgt_change): from one square
        /// to another, the exit plates of the old one at the old height and the enter plates of the new; on the same
        /// square at another height, release at the old height and - when the square has a plate - pressure at the new.
        /// </summary>
        public void MoverMoved(UWTile from, int fromZ, UWTile to, int toZ, IUWTrapHost? host)
        {
            if (from != to)
            {
                CheckPlates(from, fromZ, ExitMode, host);
                CheckPlates(to, toZ, EnterMode, host);

                return;
            }

            if (fromZ != toZ && CheckPlates(to, fromZ, ReleaseMode, host))
                CheckPlates(to, toZ, PressureMode, host);
        }

        /// <summary>
        /// THE PLAYER PUT ONTO A SQUARE (player_setup, uw2 PHYSICS.C:497: change_GrSq(-1, -1), then GrSq set straight): only
        /// the exit plates of the square he left go off; the square he arrives on is entered without its enter plates
        /// (new_player_pos, UWEDIT.C:466, after every teleport). Example, level 25: the drain at 28/30
        /// sends the player to 28/34, whose enter trigger sends whoever steps on it back to 28/29. A teleport is not a step, so
        /// the original leaves him at 28/34.
        /// </summary>
        public void PlayerSetUp(UWTile from, int fromZ, IUWTrapHost? host)
        {
            if (from != null)
                CheckPlates(from, fromZ, ExitMode, host);
        }

        // ------------------------------------------------- Timer triggers

        /// <summary>The timer clock wraps at 128 steps (timer_tick).</summary>
        public const int TimerTickWrap = 0x80;

        /// <summary>A timer goes off only within this many squares of its target square, on both axes.</summary>
        public const int TimerReach = 8;

        /// <summary>
        /// update_animobj's timers (uw2 obj/EFFECT.C:243): each timer trigger of the level's list with height z goes off
        /// once for every multiple of z + 1 the step counter passes in these frames steps, as by the player with mode 0xA -
        /// only while the player (or the eye of Roaming Sight, eye when it roams) is within 8 squares of its target square
        /// on both axes. Returns the counter after the steps, wrapped at 128.
        /// </summary>
        public int TickTimers(int tick, int frames, UWTilePos player, UWTilePos eye, IUWTrapHost? host)
        {
            UWLevel? level = host?.World.Level;

            if (level != null && level.Timers != null)
            {
                foreach (int index in new List<int>(level.Timers))
                {
                    UWObject? timer = index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] : null;

                    if (timer == null)
                        continue;

                    int left = ((tick + frames) / (timer.ZPos + 1)) - (tick / (timer.ZPos + 1));

                    if (left <= 0 || !(Near(player, timer) || Near(eye, timer)))
                        continue;

                    for (; left > 0; left--)
                        UseTrigger(null, timer, TimerMode, host);
                }
            }

            return (tick + frames) & (TimerTickWrap - 1);
        }

        private static bool Near(UWTilePos at, UWObject timer)
        {
            return at.IsOnMap && System.Math.Abs(at.X - timer.Quality) < TimerReach && System.Math.Abs(at.Y - timer.Owner) < TimerReach;
        }

        /// <summary>a_null trap (0x18F).</summary>
        public const int NullTrapId = 0x018F;

        /// <summary>The second game's hack traps (do_trap_hack, 0x183): the general ones; a quality without
        /// an entry is written to the trap log as not built.</summary>
        public UWDoActionTable CreateDoActionTable()
        {
            UWDoActionTable table = new UWDoActionTable()
                .Register(CrystalBallHack, "crystal ball",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return CrystalBall(trap, x, y, host);
                    })
                .Register(EightPositionTileHack, "eight-position switch (tile)",
                    (trap, trigger, switchObject, host) => EightPositionSwitch(trap, trigger, switchObject, host))
                .Register(EightPositionObjectHack, "eight-position switch (object)",
                    (trap, trigger, switchObject, host) => EightPositionSwitch(trap, trigger, switchObject, host))
                .Register(TrespassHack, "trespass", (trap, trigger, switchObject, host) => Trespass(trap, host))
                .Register(VendSelectHack, "vending: choose", (trap, trigger, switchObject, host) => At(trigger, (x, y) => Vend(VendSelectHack, trap, x, y, switchObject, host)))
                .Register(VendBuyHack, "vending: buy", (trap, trigger, switchObject, host) => At(trigger, (x, y) => Vend(VendBuyHack, trap, x, y, switchObject, host)))
                .Register(VendShowHack, "vending: show", (trap, trigger, switchObject, host) => At(trigger, (x, y) => Vend(VendShowHack, trap, x, y, switchObject, host)))
                .Register(SleepHack, "sleep", (trap, trigger, switchObject, host) => FireSleepHack(trap, host))
                .Register(ArenaRunsHack, "arena: running", (trap, trigger, switchObject, host) => Arena(ArenaRunsHack, host))
                .Register(ArenaFireHack, "arena: fire", (trap, trigger, switchObject, host) => Arena(ArenaFireHack, host))
                .Register(RaiseObjectsHack, "raise two objects", (trap, trigger, switchObject, host) => ToggleObjectHeight(trap, true, host))
                .Register(RaiseObjectHack, "raise an object", (trap, trigger, switchObject, host) => ToggleObjectHeight(trap, false, host))
                .Register(SetOwnerHack, "set owner", (trap, trigger, switchObject, host) => SetLinkedField(trap, false, host))
                .Register(SetOwnerHackB, "set owner", (trap, trigger, switchObject, host) => SetLinkedField(trap, false, host))
                .Register(SetQualityHack, "set quality", (trap, trigger, switchObject, host) => SetLinkedField(trap, true, host))
                .Register(InvisibleHack, "show or hide", (trap, trigger, switchObject, host) => SetInvisible(trap, host))
                .Register(GoalByWhoamiHack, "goal by whoami", (trap, trigger, switchObject, host) => GoalByWhoami(trap, host))
                .Register(UnseenHack, "map unseen",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return MakeUnseen(x, y, trap.Owner, host);
                    })
                .Register(SetterGoalHack, "the setter's goal", (trap, trigger, switchObject, host) => SetterGoal(trap, host))
                .Register(BestWeaponHack, "best weapon", (trap, trigger, switchObject, host) => At(trigger, (x, y) => BestWeapon(x, y, trap.Owner, host)))
                .Register(FrazniumHack, "fraznium field",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return Fraznium(x, y, trap.Owner, host);
                    })
                .Register(CycleFloorHack, "texture cycle",
                    (trap, trigger, switchObject, host) =>
                    {
                        (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                        return CycleFloor(x, y, trap.XPos * 2, trap.YPos * 2, trap.Owner, trap.ZPos, trap.Heading != 0, host);
                    })
                .Register(ThinIceHack, "thin ice", (trap, trigger, switchObject, host) => ThinIce(trap, host))
                .Register(StandingWaveHack, "standing wave", (trap, trigger, switchObject, host) => At(trigger, (x, y) => StandingWave(trap, x, y, host)))
                .Register(SwitchFlipHack, "flip a switch", (trap, trigger, switchObject, host) => At(trigger, (x, y) => SwitchFlip(x, y, trap.Owner, host)))
                .Register(ArrowPillarsHack, "arrow pillars", (trap, trigger, switchObject, host) => At(trigger, (x, y) => ResetArrowPillars(x, y, trap.Owner != 0, host)))
                .Register(PillarsHack, "Scintillus pillars", (trap, trigger, switchObject, host) => At(trigger, (x, y) => TogglePillars(trap, x, y, host)))
                .Register(ForceFieldHack, "force field", (trap, trigger, switchObject, host) => At(trigger, (x, y) => ToggleForceFields(x, y, host)))
                .Register(RandomSwitchesHack, "random switches", (trap, trigger, switchObject, host) => At(trigger, (x, y) => PlayWithSwitches(x, y, host)))
                .Register(LightSpheresHack, "light spheres", (trap, trigger, switchObject, host) => At(trigger, (x, y) => RechargeLights(x, y, host)))
                .Register(GemRotateHack, "gem facet", (trap, trigger, switchObject, host) => FireGemRotate(host))
                .Register(GemTripHack, "gem travel", (trap, trigger, switchObject, host) => GemTrip(host))
                .Register(GraffitiHack, "graffiti", (trap, trigger, switchObject, host) => At(trigger, (x, y) => Graffiti(x, y, trap.Owner, host)))
                .Register(BottlesHack, "bottle return", (trap, trigger, switchObject, host) => At(trigger, (x, y) => RedeemBottles(x, y, host)))
                .Register(CurePotionsHack, "spoiled cure potions", (trap, trigger, switchObject, host) => At(trigger, (x, y) => RuinCurePotions(x, y, host)))
                .Register(CourtyardHack, "Britannia goes dry", (trap, trigger, switchObject, host) => At(trigger, (x, y) => Courtyard(trap, x, y, host)))
                .Register(BliySkupHack, "Bliy Skup's chamber", (trap, trigger, switchObject, host) => BliySkup(host))
                .Register(CastleDayHack, "the castle's day", (trap, trigger, switchObject, host) => CastleDay(host))
                .Register(SchedulesHack, "the schedules", (trap, trigger, switchObject, host) => RunSchedules(host))
                .Register(QbertHack, "q*bert floor", (trap, trigger, switchObject, host) => Qbert(trap.Owner, host));

            table.Seal();

            return table;
        }

        // ------------------------------------------------- The general hacks

        public const int CrystalBallHack = 2;

        /// <summary>do_trap_hack 3 and 4, eight_pos_switch (uw2 event/TRIGGER.C:781-783, WORLDEV.C:596-608): the height
        /// is the trap's z plus the used switch's flags times 8; quality 3 sets the target square's floor to it over 8
        /// (change_terrain, below 0x68), quality 4 the z of the object the trap's link names (ten bits). The
        /// first game's is UWTrapRules'.</summary>
        public const int EightPositionTileHack = 3;

        public const int EightPositionObjectHack = 4;

        private const int EightPositionHeightLimit = 0x68;

        private const int EightPositionLinkMask = 0x3FF;

        private bool EightPositionSwitch(UWObject trap, UWObject trigger, UWObject? switchObject, IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;

            if (switchObject == null || level == null)
                return false;

            int height = trap.ZPos + ((switchObject.Flags & 0xF) << 3);

            if (trap.Quality == EightPositionTileHack)
            {
                (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

                _session.TrapLog.Detail = string.Format("-> tile {0}/{1} height {2}", x, y, height >> 3);

                return height < EightPositionHeightLimit
                    && ChangeTerrain(x, y, 0xFF, 0xFF, height >> 3, 0xFF, 0, 0, host);
            }

            int index = trap.Quantity & EightPositionLinkMask;
            UWObject? moved = index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] : null;

            if (moved == null)
                return false;

            moved.ZPos = height;
            host.World.Objects.Redraw(moved);
            _session.TrapLog.Detail = string.Format("-> z {0} for object {1}", height, index);

            return true;
        }

        // ------------------------------------------------- Vending, sleep, the arena

        /// <summary>
        /// Hacks 40 to 42, go_vend (uw2 event/WORLDEV.C; the vending machines of levels 41, 44 and 46): the machine is the
        /// trap's owner, its choice vars[machine]. 40 stores the eight-position button's flags as the choice; 41 sells the
        /// chosen thing for (value + 1) / 2 + 1 coins taken from the target square (vend_check_gold: only when they cover
        /// it), a new one of quality 0x3F put down there; 42 says "&lt;Thing&gt; is the current selection (N gp)." (0x15D).
        /// </summary>
        public const int VendSelectHack = 40;

        public const int VendBuyHack = 41;

        public const int VendShowHack = 42;

        /// <summary>Hack 44, player_sleep(trap owner): the sleep set off by a trap (level 12's at 30/38, owner 0: camping).</summary>
        public const int SleepHack = 44;

        /// <summary>Hacks 30 and 31, the arena (level 57): only in a pit fight (player->in_pits) - a fighter or the player
        /// running from it, the fighters rescued from the fire. Outside a pit fight they do nothing, as in the original.
        /// The rescue is not built (see Arena).</summary>
        public const int ArenaRunsHack = 30;

        public const int ArenaFireHack = 31;

        /// <summary>go_vend's vend_items: fish, meat, ale, leeches, water, dagger, lockpick, torch.</summary>
        public static readonly int[] VendItems = { 0xB6, 0xB0, 0xBB, 0x125, 0xBC, 0x03, 0x101, 0x91 };

        /// <summary>" is the current selection " (0x15D) and "." (0x60), our numbering one higher.</summary>
        public const int VendSelectionString = 0x15D + 1;

        public const int VendFullStopString = 0x60 + 1;

        /// <summary>The sold thing's height before it falls (SET_Z(item, 0x76)).</summary>
        private const int VendDropZ = 0x76;

        /// <summary>The sold thing: quality 0x3F.</summary>
        private const int VendQuality = 0x3F;

        /// <summary>The price of a vending machine's thing: (COMOBJ value + 1) / 2 + 1, a byte.</summary>
        public static int VendPrice(int value)
        {
            return (((value + 1) >> 1) + 1) & 0xFF;
        }

        private bool Vend(int which, UWObject trap, int x, int y, UWObject? switchObject, IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);
            int machine = trap.Owner;

            if (file == null)
                return false;

            if (which == VendSelectHack)
            {
                int choice = switchObject != null ? switchObject.Flags & 7 : 0;

                file.SetNumbered(machine, choice);
                _session.TrapLog.Detail = string.Format("-> machine {0} chooses {1}", machine, choice);

                return true;
            }

            int id = VendItems[file.GetNumbered(machine) & 7];
            int price = VendPrice(host.World.Data != null
                && host.World.Data.GameData.CommonObjectProperties.TryGet(id, out UWCommonObjectProperties.Entry entry) ? entry.Value : 0);

            if (which == VendShowHack)
            {
                string name = _session.Texts.ObjectName(id, false, true);

                if (name.Length > 0)
                    name = char.ToUpperInvariant(name[0]) + name.Substring(1);

                host.World.Presentation.AddMessage(name + _session.Texts.Block(1, VendSelectionString, " is the current selection ")
                    + "(" + price + " gp)" + _session.Texts.Block(1, VendFullStopString, "."));
                _session.TrapLog.Detail = string.Format("-> machine {0} shows 0x{1:X} for {2}", machine, id, price);

                return true;
            }

            if (!VendGold(x, y, price, true, host))
            {
                _session.TrapLog.Detail = string.Format("-> 0x{0:X} for {1}: not enough coins on {2}/{3}", id, price, x, y);

                return true;
            }

            VendGold(x, y, price, false, host);

            UWObject? obj = host.World.Data?.GameData.ObjectFactory.CreatePictured(id, UWObjectFactory.Unset, VendQuality);
            UWTile? tile = LevelOf(host).GetTile(x, y);

            if (obj != null && tile != null)
            {
                // CreateObj's fine position 3/3, near the middle of the square (map/MAPADDR.C; a corner
                // would put it out of reach), z 0x76, then obj_deal: it falls from above onto the square's floor, as in the
                // original. Where it cannot fall, it is put on the floor.
                obj.XPos = 3;
                obj.YPos = 3;
                obj.ZPos = VendDropZ;
                obj.WasSpawned = true;

                if (!host.World.Objects.DropThing(obj, x, y))
                {
                    obj.ZPos = (ushort)(tile.FloorHeight >> 1);
                    host.World.Objects.Spawn(obj, new UWTilePos(x, y));
                }
            }

            _session.TrapLog.Detail = string.Format("-> machine {0} sells 0x{1:X} for {2}", machine, id, price);

            return true;
        }

        /// <summary>vend_check_gold: the coins on the square cover money (check), or are taken - whole piles while they
        /// fit, the last one counted down.</summary>
        private bool VendGold(int x, int y, int money, bool check, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);
            int remaining = money;

            if (tile == null)
                return remaining == 0;

            foreach (UWObject coins in new List<UWObject>(tile.ObjectsInTile))
            {
                if (remaining <= 0)
                    break;

                if (coins == null || coins.ID != CoinId)
                    continue;

                int count = coins.HasQuantity && (coins.Quantity & SpecialLink) == 0 ? coins.Quantity : 1;

                if (remaining >= count)
                {
                    if (!check)
                        host.World.Objects.Remove(coins);

                    remaining -= count;
                }
                else
                {
                    if (!check)
                    {
                        coins.Quantity = (ushort)(count - remaining);
                        host.World.Objects.Redraw(coins);
                    }

                    remaining = 0;
                }
            }

            return remaining == 0;
        }

        /// <summary>The link's special bit (LINK_SPECIAL).</summary>
        private const int SpecialLink = 0x200;

        private bool FireSleepHack(UWObject trap, IUWTrapHost host)
        {
            _session.TrapLog.Detail = string.Format("-> sleep {0}", trap.Owner);
            UWSleepRules.TrapSleep(trap.Owner, out bool bedroll, out bool bed);
            host.SleepByTrap(bedroll, bed);

            return true;
        }

        private bool Arena(int hack, IUWTrapHost host)
        {
            if (Record(host)?.IsInPits != true)
            {
                _session.TrapLog.Detail = "-> not in a pit fight: nothing";

                return true;
            }

            if (hack == ArenaFireHack)
            {
                // maybe_cheat_arena_fire: not built, see UWArenaRulesUw2 (the original reads fine positions as tiles).
                _session.TrapLog.Detail = "-> the arena's fire: not built (the original's rescue reads past the map)";

                return true;
            }

            // Hack 30 (TRIGGER.C:846): the player running, or the creature that set it off (arena_opponent_runs).
            UWPlayerRecordUw2? file = Record(host);
            UWLevel? level = host.World.Level;

            if (host.Firing.ByCreature)
            {
                int index = host.Firing.SetterIndex;
                UWNpc? opponent = level != null && index > 0 && index < level.Masterlist.Count ? level.Masterlist[index] as UWNpc : null;

                _session.ArenaRulesUw2.OpponentRuns(file, opponent, index);
                _session.TrapLog.Detail = string.Format("-> opponent {0} runs: pit record {1}", index, file?.GetQuest(UWArenaRulesUw2.PitRecordQuest));

                return true;
            }

            if (host.Firing.ByThing)
            {
                // CharacterThatTriggeredTrap is the thing itself in the original, handed to arena_opponent_runs; ours keeps
                // no thing here.
                _session.TrapLog.Detail = "-> set off by a thing: nothing";

                return true;
            }

            int first = _session.ArenaRulesUw2.PlayerRuns(file, level, npc => { if (npc != null) host.TalkTo(npc); });

            _session.TrapLog.Detail = string.Format("-> the player runs: fighter {0} talks", first);

            return true;
        }

        /// <summary>Hack 5, player_did_bad(trap owner) (uw2 event/WORLDEV.C:578): the owners of
        /// the trap's owner race near the player who see him grow less friendly and say so - player_grabbed with the player
        /// as the stolen thing, the first game's trespass search (UWTheftRules.PlayerSeen). Owner 0: nothing.</summary>
        public const int TrespassHack = 5;

        private bool Trespass(UWObject trap, IUWTrapHost host)
        {
            int angered = trap.Owner != 0 ? _session.TheftRules.PlayerSeen(host.World, trap.Owner, UWCritterRules.TheftAreaBack, UWCritterRules.TheftAreaForward) : 0;

            _session.TrapLog.Detail = string.Format("-> owner {0}: {1} angered", trap.Owner, angered);

            return true;
        }

        public const int RaiseObjectsHack = 21;

        public const int RaiseObjectHack = 22;

        public const int SetOwnerHack = 23;

        public const int SetQualityHack = 27;

        public const int SetOwnerHackB = 28;

        public const int InvisibleHack = 39;

        public const int GoalByWhoamiHack = 43;

        public const int UnseenHack = 45;

        public const int SetterGoalHack = 62;

        public const int BestWeaponHack = 10;

        // change_weapon_playerbest's items (uw2 include/items.h).
        private const int ManiStoneId = 0x0F4;

        private const int WoodenShieldId = 0x03C;

        private const int LeatherGlovesId = 0x026;

        private const int SlingStoneId = 0x010;

        private const int ShortswordId = 0x004;

        private const int HandAxeId = 0x000;

        private const int CudgelId = 0x007;

        /// <summary>
        /// Hack 10, change_weapon_playerbest (uw2 event/WORLDEV.C:1449; used by the open trigger
        /// of the door at 1:19/50, the castle's armoury): the weapon numbered owner (major 0, minor 0) on the target square
        /// becomes the thing for the player's best skill. Magic (the higher of Casting and Mana) at least as high as the
        /// best of Unarmed to Missile (the first highest wins): a Mani stone, or with no magic at all a wooden shield, both
        /// quality 0x3F; else Unarmed leather gloves (0x3F), Missile 30 to 41 sling stones (rand*8/0x8000 + rand*4/0x8000
        /// + 30), Sword a shortsword, Axe a hand axe, Mace a cudgel.
        /// </summary>
        private bool BestWeapon(int x, int y, int owner, IUWTrapHost host)
        {
            UWPlayerVitals? vitals = host.World.Player.Vitals;
            UWTile? tile = host.World.Level?.GetTile(x, y);
            UWObject? weapon = tile != null ? tile.ObjectsInTile.Find(o => o != null && o.ID == (owner & 0xF)) : null;

            if (vitals == null || weapon == null)
            {
                _session.TrapLog.Detail = string.Format("-> no weapon {0} on {1}/{2}", owner & 0xF, x, y);

                return true;
            }

            UWSkill[] combatSkills = { UWSkill.Unarmed, UWSkill.Sword, UWSkill.Axe,
                UWSkill.Mace, UWSkill.Missile };
            int combat = -1;
            UWSkill best = UWSkill.Unarmed;

            foreach (UWSkill skill in combatSkills)
            {
                if (vitals.Skills.GetSkill(skill) > combat)
                {
                    combat = vitals.Skills.GetSkill(skill);
                    best = skill;
                }
            }

            int magic = System.Math.Max(vitals.Skills.GetSkill(UWSkill.Casting), vitals.Skills.GetSkill(UWSkill.Mana));
            int item;
            int quality = -1;
            int count = 0;

            if (magic >= combat)
            {
                item = magic > 0 ? ManiStoneId : WoodenShieldId;
                quality = 0x3F;
            }
            else
            {
                switch (best)
                {
                    case UWSkill.Unarmed:
                        item = LeatherGlovesId;
                        quality = 0x3F;
                        break;

                    case UWSkill.Missile:
                        item = SlingStoneId;
                        count = (_session.Random.Next(0x8000) * 8 / 0x8000) + (_session.Random.Next(0x8000) * 4 / 0x8000) + 0x1E;
                        break;

                    case UWSkill.Sword:
                        item = ShortswordId;
                        break;

                    case UWSkill.Axe:
                        item = HandAxeId;
                        break;

                    default:
                        item = CudgelId;
                        break;
                }
            }

            weapon.ID = (ushort)item;

            if (quality != -1)
                weapon.Quality = (ushort)quality;

            if (count > 0)
            {
                weapon.HasQuantity = true;
                weapon.Quantity = (ushort)count;
            }

            host.World.Objects.Redraw(weapon);
            _session.TrapLog.Detail = string.Format("-> best skill {0} ({1}), magic {2}: 0x{3:X3}{4}", best, combat, magic, item,
                count > 0 ? " x" + count : string.Empty);

            return true;
        }

        /// <summary>Hack 2, crystal_ball (uw2 game/PLAYER.C): the core's for both games (UWTrapEffects.CrystalBall, with the
        /// second game's Search 45 and the status pass at the end).</summary>
        private bool CrystalBall(UWObject trap, int x, int y, IUWTrapHost host)
        {
            _session.TrapLog.Detail = string.Format("-> vision at {0}/{1}, z {2}, facing {3}", x, y, trap.ZPos, trap.Heading);

            return _session.TrapEffects.CrystalBall(trap, x, y, host);
        }

        /// <summary>Hacks 21 and 22, toggle_object_height (uw2 WORLDEV.C): the linked object - and with 21 the next one of
        /// its group of five - goes to the trap's height, or to that plus owner when it is not above it already.</summary>
        private bool ToggleObjectHeight(UWObject trap, bool two, IUWTrapHost host)
        {
            List<UWObject?> master = LevelOf(host).Masterlist;
            int link = trap.Quantity & 0x3FF;

            for (int at = 0; at <= (two ? 1 : 0); at++)
            {
                int index = ((link / 5) * 5) + ((link + at) % 5);
                UWObject? linked = index > 0 && index < master.Count ? master[index] : null;

                if (linked == null)
                    continue;

                int z = trap.ZPos;

                if (linked.ZPos <= z)
                    z += trap.Owner;

                int was = linked.ZPos;

                linked.ZPos = z;
                host.OnObjectHeightChanged(linked, was);
            }

            _session.TrapLog.Detail = string.Format("-> object {0}{1} height", link, two ? " and its neighbour" : string.Empty);

            return true;
        }

        /// <summary>Hacks 23 and 28 set the linked object's owner to the trap's owner, 27 its quality.</summary>
        private bool SetLinkedField(UWObject trap, bool quality, IUWTrapHost host)
        {
            UWObject? linked = UWObjectMechanics.GetLinkedObject(trap, LevelOf(host).Masterlist);

            if (linked == null)
                return false;

            if (quality)
                linked.Quality = trap.Owner;
            else
                linked.Owner = trap.Owner;

            _session.TrapLog.Detail = string.Format("-> 0x{0:X3} {1} {2}", linked.ID, quality ? "quality" : "owner", trap.Owner);

            return true;
        }

        /// <summary>Hack 39, SET_INVIS: the linked object shown (owner 0) or hidden (owner 1).</summary>
        private bool SetInvisible(UWObject trap, IUWTrapHost host)
        {
            UWObject? linked = UWObjectMechanics.GetLinkedObject(trap, LevelOf(host).Masterlist);

            if (linked == null)
                return false;

            host.World.Objects.SetHidden(linked, (trap.Owner & 1) != 0);
            _session.TrapLog.Detail = string.Format("-> 0x{0:X3} {1}", linked.ID, (trap.Owner & 1) != 0 ? "hidden" : "shown");

            return true;
        }

        /// <summary>
        /// Hack 43 (gronk_whoami with gronkify_change_goal): the creature of whoami z (+ 128 with a heading) - every one with
        /// fine x set, else the first - takes goal owner (critter_set_goal), its target the player with fine y set, else
        /// whoever set the chain off.
        /// </summary>
        private bool GoalByWhoami(UWObject trap, IUWTrapHost host)
        {
            int whoami = ((trap.Heading > 0 ? 1 : 0) << 7) + trap.ZPos;
            bool all = trap.XPos > 0;
            int target = trap.YPos > 0 ? UWCritterBrain.PlayerIndex : SetterIndex(host);
            List<UWCreatureRef> creatures = new List<UWCreatureRef>();
            int changed = 0;

            host.World.Creatures.Find(UWTileArea.WholeLevel, UWCreatureFilter.Living, creatures);

            foreach (UWCreatureRef creature in creatures)
            {
                if (!(creature.Object is UWNpc npc) || npc.WhoAmI != whoami)
                    continue;

                if (host.World.Creatures.SetGoal(creature.Index, trap.Owner, target, -1))
                    changed++;

                if (!all)
                    break;
            }

            _session.TrapLog.Detail = string.Format("-> whoami {0}: goal {1}, target {2} ({3} changed)", whoami, trap.Owner, target, changed);

            return true;
        }

        /// <summary>Who set the chain off as a mobile index: a creature's (UWTrapFiring.SetterIndex), the player's 1, 0 for
        /// a thing or nobody.</summary>
        private int SetterIndex(IUWTrapHost host)
        {
            if (host.Firing.ByCreature)
                return host.Firing.SetterIndex;

            return host.Firing.ByThing ? 0 : UWCritterBrain.PlayerIndex;
        }

        /// <summary>Hack 62: when the trap links to the creature that set the chain off (or links to 1, anyone), that
        /// creature takes goal owner.</summary>
        private bool SetterGoal(UWObject trap, IUWTrapHost host)
        {
            if (!host.Firing.ByCreature)
            {
                _session.TrapLog.Detail = "-> not set off by a creature";

                return true;
            }

            int link = trap.Quantity & 0x3FF;

            if (link != 1 && link != host.Firing.SetterIndex)
            {
                _session.TrapLog.Detail = "-> another creature";

                return true;
            }

            List<UWCreatureRef> creatures = new List<UWCreatureRef>();

            host.World.Creatures.Find(UWTileArea.WholeLevel, UWCreatureFilter.Any, creatures);

            foreach (UWCreatureRef creature in creatures)
            {
                if (creature.Index == host.Firing.SetterIndex && creature.Npc != null)
                {
                    creature.Npc.Goal = trap.Owner;
                    _session.TrapLog.Detail = string.Format("-> the creature's goal {0}", trap.Owner);

                    return true;
                }
            }

            return true;
        }

        public const int FrazniumHack = 11;

        public const int CycleFloorHack = 14;

        public const int ThinIceHack = 17;

        /// <summary>The fraznium gauntlets and circlet (ITEM_FRAZNIUM_GAUNTLETS, ITEM_FRAZNIUM_CIRCLET) and the force field
        /// (MAJOR_RECT minor 2 class 0xD).</summary>
        public const int FrazniumGauntletsId = 0x33;

        public const int FrazniumCircletId = 0x34;

        public const int ForceFieldId = 0x16D;

        /// <summary>The paperdoll slots check_fraznium reads: Inventory[2] the hands, Inventory[0] the head.</summary>
        private const int HandsSlot = 2;

        private const int HeadSlot = 0;

        /// <summary>
        /// Hack 11, check_fraznium (uw2 WORLDEV.C): the force field on the target square goes up out of the way (z 0x7F)
        /// when, with owner 0, the player wears the fraznium gauntlets or the circlet; otherwise down (z 0), in the way.
        /// </summary>
        private bool Fraznium(int x, int y, int owner, IUWTrapHost host)
        {
            bool worn = false;
            UWInventoryModel? inventory = host.World.Player.Inventory;

            if (owner == 0 && inventory != null)
            {
                UWObject?[] equipment = inventory.GetSavegameEquipment();

                worn = (equipment.Length > HandsSlot && equipment[HandsSlot]?.ID == FrazniumGauntletsId)
                    || (equipment.Length > HeadSlot && equipment[HeadSlot]?.ID == FrazniumCircletId);
            }

            UWTile? tile = LevelOf(host).GetTile(x, y);
            UWObject? field = tile != null ? tile.ObjectsInTile.Find(o => o != null && o.ID == ForceFieldId) : null;

            if (field == null)
                return false;

            int was = field.ZPos;

            field.ZPos = worn ? 0x7F : 0;
            host.OnObjectHeightChanged(field, was);
            _session.TrapLog.Detail = worn ? "-> fraznium worn: the field rises" : "-> the field stands";

            return true;
        }

        /// <summary>Hack 14, cycle_floor (uw2 WORLDEV.C): over the target square and fine x * 2 by fine y * 2 squares on,
        /// every floor (and with a heading every wall) between owner and z steps one on, after z back to owner.</summary>
        private bool CycleFloor(int x, int y, int width, int depth, int first, int last, bool walls, IUWTrapHost host)
        {
            UWLevel level = LevelOf(host);

            if (level.TextureInfos == null)
                return false;

            for (int tileX = x; tileX <= x + width; tileX++)
            {
                for (int tileY = y; tileY <= y + depth; tileY++)
                {
                    UWTile? tile = level.GetTile(tileX, tileY);

                    if (tile == null)
                        continue;

                    int floor = FloorSlot(tile);

                    if (floor >= first && floor <= last)
                        tile.SetFloorTexture(floor + 1 > last ? first : floor + 1, level.TextureInfos);

                    int wall = WallSlot(tile);

                    if (walls && wall >= first && wall <= last)
                        tile.SetWallTexture(wall + 1 > last ? first : wall + 1, level.TextureInfos);
                }
            }

            host.RebuildGeometry();
            _session.TrapLog.Detail = string.Format("-> textures {0}..{1} cycled", first, last);

            return true;
        }

        /// <summary>
        /// Hack 17, do_ice_hack (TRIGGER.C:1168): when the player stands on floor owner and an Acrobat check against his
        /// load / 12 (when that is over 20, else 0) fails critically, his square drops by one and takes floor fine y * 8 +
        /// fine x - the ice breaks.
        /// </summary>
        private bool ThinIce(UWObject trap, IUWTrapHost host)
        {
            UWSpot feet = host.World.Player.FloorSpot;
            UWTile? tile = feet.IsOnMap ? LevelOf(host).GetTile(feet.Tile.X, feet.Tile.Y) : null;
            UWPlayerVitals? vitals = host.World.Player.Vitals;
            UWPlayerRecordUw2? file = Record(host);

            if (tile == null || vitals == null)
                return false;

            int weight = (file != null ? file.Weight : 0) / 12;
            UWSkillCheck.ResultEnum check = _session.SkillCheck.Check(vitals.Skills.GetSkill(UWSkill.Acrobat), weight > 20 ? weight : 0);

            if (FloorSlot(tile) != trap.Owner || check != UWSkillCheck.ResultEnum.CriticalFailure)
            {
                _session.TrapLog.Detail = "-> the ice holds";

                return true;
            }

            int height = System.Math.Max(0, (tile.FloorHeight >> 4) - 1);

            ChangeTerrain(feet.Tile.X, feet.Tile.Y, WallLimit, (trap.YPos << 3) | trap.XPos, height, 0x10, 0, 0, host);
            _session.TrapLog.Detail = "-> the ice breaks";

            return true;
        }

        // ------------------------------------------------- The world hacks

        public const int StandingWaveHack = 12;

        public const int SwitchFlipHack = 18;

        public const int ArrowPillarsHack = 19;

        public const int PillarsHack = 20;

        public const int ForceFieldHack = 26;

        public const int RandomSwitchesHack = 29;

        public const int LightSpheresHack = 35;

        public const int GemRotateHack = 54;

        public const int GemTripHack = 55;

        /// <summary>A hack at the trigger's target square.</summary>
        private static bool At(UWObject trigger, System.Func<int, int, bool> action)
        {
            (int x, int y) = UWObjectMechanics.GetTriggerTargetTile(trigger);

            return action(x, y);
        }

        /// <summary>Hack 12, standing_wave (uw2 WORLDEV.C): the seven squares south of the target (y - 1 to y - 7) take the
        /// target's height plus a wave {0 1 2 1 0 -1 -2 -1} times its size by the phase owner / 2; the phase counts up in
        /// the trap, 0 to 15.</summary>
        private bool StandingWave(UWObject trap, int x, int y, IUWTrapHost host)
        {
            int[] wave = { 0, 1, 2, 1, 0, -1, -2, -1 };
            UWTile? tile = LevelOf(host).GetTile(x, y);

            if (tile == null)
                return false;

            int height = tile.FloorHeight >> 4;
            int phase = trap.Owner;
            int size = phase < 8 ? 4 - System.Math.Abs(4 - phase) : System.Math.Abs(12 - phase) - 4;

            for (int at = 1; at < 8; at++)
                ChangeTerrain(x, y - at, WallLimit, FloorLimit, height + (size * wave[at] / 2), 0xF, 0, 0, host);

            trap.Owner = (ushort)((phase + 1) & 0xF);
            _session.TrapLog.Detail = string.Format("-> wave phase {0}", phase);

            return true;
        }

        /// <summary>The switches (MAJOR_RECT minor 3, 0x170-0x17F): index 8 and up is the second state.</summary>
        private static bool IsSwitch(UWObject obj)
        {
            return obj != null && (obj.ID & SwitchClassMask) == SwitchClassBase;
        }

        /// <summary>flip_switch (uw2 OBJUSE.C): state 3 always flips; 1 or 2 only a switch in its first state, 4 and up only
        /// one in its second; 0 never. The record flips (UWObjectMechanics.FlipButton), the picture follows (IUWTrapHost.WallControlMoved), with the
        /// click. True when it flipped.</summary>
        public bool FlipSwitch(UWObject switchObject, int state, IUWTrapHost host)
        {
            if (state == 0 || !IsSwitch(switchObject))
                return false;

            bool second = (switchObject.ID & SwitchOnBit) != 0;

            if (state != 3 && second != (state > 2))
                return false;

            UWObjectMechanics.FlipButton(switchObject);
            host.WallControlMoved(switchObject);

            host.World.Presentation.PlaySoundAtPlayer(SwitchClickSound);

            return true;
        }

        private const int SwitchClickSound = 0x13;

        /// <summary>Hack 18, switch_flip_hack: the switch on the target square flips to state owner, and if it did its use
        /// triggers go off as by nobody (checkTrap(0L, obj, 4)).</summary>
        private bool SwitchFlip(int x, int y, int state, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);
            UWObject? switchObject = tile != null ? tile.ObjectsInTile.Find(IsSwitch) : null;

            if (switchObject == null || !FlipSwitch(switchObject, state, host))
            {
                _session.TrapLog.Detail = "-> no switch flipped";

                return true;
            }

            CheckTrap(switchObject, UseMode, x, y, new UWTrapHostAsPlayer(host, new UWTrapFiring(false, true)));
            _session.TrapLog.Detail = string.Format("-> switch {0}/{1} flipped", x, y);

            return true;
        }

        /// <summary>Hack 29, play_with_switches: every switch in the 5 by 2 squares from the target flips one time in two
        /// (flip_switch with 3), no triggers.</summary>
        private bool PlayWithSwitches(int x, int y, IUWTrapHost host)
        {
            int flipped = 0;

            for (int dx = 0; dx < 5; dx++)
            {
                for (int dy = 0; dy < 2; dy++)
                {
                    UWTile? tile = LevelOf(host).GetTile(x + dx, y + dy);

                    if (tile == null)
                        continue;

                    foreach (UWObject at in new List<UWObject>(tile.ObjectsInTile))
                    {
                        if (IsSwitch(at) && _session.Random.Next(2) != 0 && FlipSwitch(at, 3, host))
                            flipped++;
                    }
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} switches flipped", flipped);

            return true;
        }

        /// <summary>
        /// Hack 19, reset_arrow_pillars: from the target square east and north to the first solid square, every square with
        /// a pressure trigger (0x1A4 or 0x1B4) goes back to that trigger's height; with owner set it takes a floor by the
        /// direction to the trigger's target (1 on its row, 2 when behind it), else keeps its floor.
        /// </summary>
        private bool ResetArrowPillars(int x, int y, bool floors, IUWTrapHost host)
        {
            UWLevel level = LevelOf(host);
            int reset = 0;

            for (int tileX = x; tileX < 0x3F; tileX++)
            {
                for (int tileY = y; tileY < 0x3F; tileY++)
                {
                    UWTile? tile = level.GetTile(tileX, tileY);

                    if (tile == null)
                        break;

                    if (tile.TileType == UWTile.TileTypeEnum.solid)
                    {
                        if (tileY == y)
                            tileX = 0x3F;

                        break;
                    }

                    UWObject? plate = tile.ObjectsInTile.Find(o => o != null && (o.ID == 0x1A4 || o.ID == 0x1B4));

                    if (plate == null || (tile.FloorHeight >> 4) == plate.ZPos >> 3)
                        continue;

                    int dx = plate.Quality - tileX;
                    int dy = plate.Owner - tileY;
                    int floor = floors ? (dy == 0 ? 1 : 0) | ((dx < 0 || dy < 0) ? 2 : 0) : FloorLimit;

                    ChangeTerrain(tileX, tileY, WallLimit, floor, plate.ZPos >> 3, 0x10, 0, 0, host);
                    reset++;
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} pillars reset", reset);

            return true;
        }

        /// <summary>Hack 20, toggle_pillars_hack: in a 5 by 3 grid of squares three apart from the target, the pillars
        /// whose bit is set in fine x | fine y &lt;&lt; 3 | heading &lt;&lt; 6 | z &lt;&lt; 9 switch between the lower height
        /// ((owner &amp; 3) + 1) * 2 and the upper lower + 2 + (owner &amp; 0x1C) / 2.</summary>
        private bool TogglePillars(UWObject trap, int x, int y, IUWTrapHost host)
        {
            int lower = ((trap.Owner & 3) + 1) * 2;
            int upper = lower + 2 + ((trap.Owner & 0x1C) >> 1);
            int mask = trap.XPos | (trap.YPos << 3) | (trap.Heading << 6) | (trap.ZPos << 9);

            for (int i = 0; i < 5; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    if ((mask & (1 << ((i * 3) + j))) == 0)
                        continue;

                    UWTile? tile = LevelOf(host).GetTile(x + (i * 3), y + (j * 3));

                    if (tile == null)
                        continue;

                    int newHeight = (tile.FloorHeight >> 4) <= lower ? upper : lower;

                    ChangeTerrain(x + (i * 3), y + (j * 3), WallLimit, FloorLimit, newHeight, 0xF, 0, 0, host);
                }
            }

            _session.TrapLog.Detail = string.Format("-> pillars {0:X} between {1} and {2}", mask, lower, upper);

            return true;
        }

        /// <summary>Hack 26, find_and_gronk_force_field: every force field on the target square (and in what lies there)
        /// goes up out of the way, or back down when it was up.</summary>
        private bool ToggleForceFields(int x, int y, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);
            int toggled = 0;

            if (tile != null)
            {
                foreach (UWObject field in Deep(tile.ObjectsInTile))
                {
                    if (field.ID != ForceFieldId)
                        continue;

                    int was = field.ZPos;

                    field.ZPos = was < 0x7F ? 0x7F : 0;
                    host.OnObjectHeightChanged(field, was);
                    toggled++;
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} force fields toggled", toggled);

            return true;
        }

        /// <summary>Hack 35, recharge_lightbulbs: every light sphere (0x93) on the target square, in what lies there too,
        /// gets full quality; then each thing of the square's list that is one or holds one gets the lightning 0x1CC at its
        /// own spot and height for four frames (put_effect(obj, 0xC, 4, 0, 0, tx, ty), WORLDEV.C:1600).</summary>
        private bool RechargeLights(int x, int y, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);
            int charged = 0;

            if (tile != null)
            {
                foreach (UWObject at in Deep(tile.ObjectsInTile))
                {
                    if (at.ID == LightSphereId)
                    {
                        at.Quality = 0x3F;
                        charged++;
                    }
                }

                // HasOrIsObj(obj, 0x93) for each of the square's own list, the effect at that thing (z: its own, 0 eighths).
                foreach (UWObject at in new List<UWObject>(tile.ObjectsInTile))
                {
                    if (at != null && Deep(new List<UWObject> { at }).Exists(o => o.ID == LightSphereId))
                        host.World.Objects.ShowEffectAt(at, RechargeEffectId, UWAreaSpellRules.EffectSeconds, 0);
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} light spheres recharged", charged);

            return true;
        }

        public const int LightSphereId = 0x93;

        /// <summary>The recharge's picture: animation class 0xC, the lightning 0x1CC.</summary>
        public const int RechargeEffectId = UWObjectClassProperties.AnimationFirstId + 0xC;

        /// <summary>Obj_Check's walk: the things of a list and, depth first, what each holds.</summary>
        private static List<UWObject> Deep(List<UWObject> list)
        {
            List<UWObject> all = new List<UWObject>();

            foreach (UWObject at in new List<UWObject>(list))
                Collect(at, all, 0);

            return all;
        }

        private static void Collect(UWObject obj, List<UWObject> into, int depth)
        {
            if (obj == null || depth > 8)
                return;

            into.Add(obj);

            if (obj.HasQuantity || obj is UWNpc || obj.LinksToTarget)
                return;

            foreach (UWObject at in obj.Contents)
                Collect(at, into, depth + 1);
        }

        // ------------------------------------------------- The rest of the world hacks

        public const int GraffitiHack = 24;

        public const int BliySkupHack = 25;

        public const int QbertHack = 32;

        public const int BottlesHack = 33;

        public const int CourtyardHack = 34;

        /// <summary>Hack 36, move_folks_around, and hack 37, Sched_SetAllClocks (G6 part 1).</summary>
        public const int CastleDayHack = 36;

        public const int SchedulesHack = 37;

        /// <summary>Hack 36: the castle people's next places (UWScheduleRulesUw2.MoveFolksAround).</summary>
        private bool CastleDay(IUWTrapHost host)
        {
            if (host.Schedules == null)
                return false;

            _session.TrapLog.Detail = "-> " + _session.ScheduleRulesUw2.MoveFolksAround(host.Schedules) + " castle people sent";

            return true;
        }

        /// <summary>Hack 37: every schedule brought up to date (refused, as the original's busy workspace refuses it, while
        /// the schedules themselves run this trap).</summary>
        private bool RunSchedules(IUWTrapHost host)
        {
            UWScheduleBookUw2? book = _session.World.Schedules;
            IUWScheduleHost? schedules = host.Schedules;

            if (schedules == null || book == null)
                return false;

            _session.TrapLog.Detail = "-> schedules " + _session.ScheduleRulesUw2.SetAllClocks(book, schedules);

            return true;
        }

        public const int CurePotionsHack = 38;

        /// <summary>The wall picture (special tmap object, MAJOR_RECT minor 2 class 0xE): its owner is its picture.</summary>
        public const int WallPictureId = 0x16E;

        /// <summary>
        /// Hack 24, do_graffiti (uw2 WORLDEV.C): over the target square and 8 squares east and north, every wall picture
        /// showing picture "from" turns to "to" with chance p in 16, by owner: 1 0x3E to 0x25 (16), 2 0x3F to 0x2A (10), 3
        /// 0x3D to 0x3C (6), 4 0x3B to 0x3A (6), 5 0x29 to 0x2A (16); any other owner does nothing.
        /// </summary>
        private bool Graffiti(int x, int y, int owner, IUWTrapHost host)
        {
            int from;
            int to;
            int chance;

            switch (owner)
            {
                case 1: from = 0x3E; to = 0x25; chance = 0x10; break;
                case 2: from = 0x3F; to = 0x2A; chance = 10; break;
                case 3: from = 0x3D; to = 0x3C; chance = 6; break;
                case 4: from = 0x3B; to = 0x3A; chance = 6; break;
                case 5: from = 0x29; to = 0x2A; chance = 0x10; break;
                default: return true;
            }

            int changed = 0;

            for (int tileX = x; tileX <= x + 8; tileX++)
            {
                for (int tileY = y; tileY <= y + 8; tileY++)
                {
                    UWTile? tile = LevelOf(host).GetTile(tileX, tileY);

                    if (tile == null)
                        continue;

                    foreach (UWObject picture in new List<UWObject>(tile.ObjectsInTile))
                    {
                        if (picture == null || picture.ID != WallPictureId || picture.Owner != from || _session.Random.Next(0x8000) % 16 >= chance)
                            continue;

                        picture.Owner = (ushort)to;
                        host.World.Objects.Redraw(picture);
                        changed++;
                    }
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} wall pictures changed", changed);

            return true;
        }

        public const int BottleId = 0x13D;

        public const int CoinId = 0xA0;

        /// <summary>Hack 33, redeem_all_bottles: every empty bottle (0x13D) on the target square, inside what lies there too,
        /// becomes a coin.</summary>
        private bool RedeemBottles(int x, int y, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);
            int redeemed = 0;

            if (tile != null)
            {
                foreach (UWObject at in Deep(tile.ObjectsInTile))
                {
                    if (at.ID != BottleId)
                        continue;

                    at.ID = CoinId;
                    host.World.Objects.Redraw(at);
                    redeemed++;
                }
            }

            _session.TrapLog.Detail = string.Format("-> {0} bottles redeemed", redeemed);

            return true;
        }

        public const int RedPotionId = 0xE5;

        public const int GreenPotionId = 0xE4;

        public const int BottleOfWaterId = 0xBC;

        /// <summary>
        /// Hack 38, ruin_cure_potions with morpheus_ruin_potion: on the target square - and in the player's pack and on his
        /// pointer when he stands there - every red potion with the quantity bit, flags bit 2 and a link becomes a green
        /// potion holding a poison trap of 1 to 8 (CreateObj of a damage trap, owner 1).
        /// </summary>
        private bool RuinCurePotions(int x, int y, IUWTrapHost host)
        {
            UWLevel level = LevelOf(host);
            UWTile? tile = level.GetTile(x, y);
            List<UWObject> things = tile != null ? Deep(tile.ObjectsInTile) : new List<UWObject>();
            UWSpot feet = host.World.Player.FloorSpot;
            UWInventoryModel? inventory = host.World.Player.Inventory;

            if (feet.IsOnMap && feet.Tile.X == x && feet.Tile.Y == y && inventory != null)
            {
                List<UWObject> carried = new List<UWObject>();

                foreach (UWObject? worn in inventory.GetSavegameEquipment())
                {
                    if (worn != null)
                        carried.Add(worn);
                }

                foreach (UWObject? packed in inventory.Backpack)
                {
                    if (packed != null)
                        carried.Add(packed);
                }

                if (inventory.CursorItem != null)
                    carried.Add(inventory.CursorItem);

                things.AddRange(Deep(carried));
            }

            int ruined = 0;

            foreach (UWObject potion in things)
            {
                if (potion.ID != RedPotionId || !potion.HasQuantity || (potion.Flags & UWTrapRules.PlayerSetsOffFlag) == 0 || potion.Quantity == 0)
                    continue;

                UWObject? trap = host.World.Data?.GameData.ObjectFactory.CreatePictured(UWObjectMechanics.DamageTrapId);

                if (trap == null)
                {
                    potion.ID = BottleOfWaterId;
                }
                else
                {
                    trap.Quality = (ushort)(_session.Random.Next(0x8000) % 8 + 1);
                    trap.Owner = 1;
                    potion.HasQuantity = false;
                    potion.Quantity = 0;
                    potion.SetContents(new List<UWObject> { trap });
                    potion.ID = GreenPotionId;
                }

                host.World.Objects.Redraw(potion);
                ruined++;
            }

            _session.TrapLog.Detail = string.Format("-> {0} cure potions spoiled", ruined);

            return true;
        }

        public const int PlantId = 0xD9;

        public const int WiltedPlantId = 0xDA;

        public const int DebrisPileId = 0xD6;

        public const int GrassId = 0xC1;

        public const int MushroomId = 0xB9;

        /// <summary>The fountain's water (MAJOR_ANIMOBJ minor 0 class 9) and the fountain (MAJOR_SPEC minor 2 class 0xE).</summary>
        public const int FountainWaterId = 0x1C9;

        public const int FountainId = 0x12E;


        /// <summary>
        /// Hack 34, courtyard_hacking (uw2 WORLDEV.C): once per stage of the castle plot, over the target square and fine x
        /// by fine y squares on, the plants wilt (kill_plants: one in three steps on - a plant wilts, a wilted one becomes
        /// debris, grass or a mushroom - and shifts a little); from stage 13 a mushroom springs up in 43 in 100 squares
        /// where it fits; from stage 3 the fountains' water goes, their floor turns to the trap's owner and the fountains
        /// run dry (quality 0).
        /// </summary>
        private bool Courtyard(UWObject trap, int x, int y, IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);

            if (file == null)
                return false;

            // The stages handled are the session's (UWSessionQuirks).
            UWSessionQuirks quirks = host.World.Session.Quirks;

            int stage = file.XClock(CastleXClock);

            if ((quirks.CourtyardDried & (1 << stage)) != 0)
            {
                _session.TrapLog.Detail = string.Format("-> stage {0} done already", stage);

                return true;
            }

            quirks.CourtyardDried |= 1 << stage;

            UWLevel level = LevelOf(host);

            for (int tileX = x; tileX <= x + trap.XPos; tileX++)
            {
                for (int tileY = y; tileY <= y + trap.YPos; tileY++)
                {
                    UWTile? tile = level.GetTile(tileX, tileY);

                    if (tile == null)
                        continue;

                    foreach (UWObject at in Deep(tile.ObjectsInTile))
                    {
                        if (KillPlant(at))
                            host.World.Objects.Redraw(at);
                    }

                    if (stage >= 13)
                    {
                        if (_session.Random.Next(0x8000) * 100 / 0x8000 < 0x2B)
                        {
                            int fineX = (_session.Random.Next(0x8000) * 6 / 0x8000) + 1;
                            int fineY = (_session.Random.Next(0x8000) * 6 / 0x8000) + 1;
                            int z = (tile.FloorHeight >> 4) << 3;

                            if (host.World.Objects.CanPlace(MushroomId, (tileX << 3) + fineX, (tileY << 3) + fineY, z, false, 0))
                            {
                                UWObject? mushroom = host.World.Data?.GameData.ObjectFactory.CreatePictured(MushroomId);

                                if (mushroom != null)
                                {
                                    mushroom.XPos = (ushort)fineX;
                                    mushroom.YPos = (ushort)fineY;
                                    mushroom.ZPos = z;
                                    host.World.Objects.Spawn(mushroom, new UWTilePos(tileX, tileY));
                                }
                            }
                        }
                    }
                    else if (stage >= 3)
                    {
                        UWObject water = tile.ObjectsInTile.Find(o => o != null && o.ID == FountainWaterId);

                        if (water != null)
                        {
                            host.World.Objects.Remove(water);

                            if (level.TextureInfos != null)
                            {
                                tile.SetFloorTexture(trap.Owner & 0xF, level.TextureInfos);
                                host.RebuildGeometry();
                            }
                        }

                        UWObject fountain = tile.ObjectsInTile.Find(o => o != null && o.ID == FountainId);

                        if (fountain != null)
                            fountain.Quality = 0;
                    }
                }
            }

            _session.TrapLog.Detail = string.Format("-> the courtyard at stage {0}", stage);

            return true;
        }

        /// <summary>kill_plants: true when the thing changed.</summary>
        private bool KillPlant(UWObject plant)
        {
            if (_session.Random.Next(0x8000) * 3 / 0x8000 != 0)
                return false;

            int item;

            switch (plant.ID)
            {
                case PlantId:
                    item = WiltedPlantId;
                    break;

                case WiltedPlantId:
                    item = DebrisPileId;

                    if (_session.Random.Next(0x8000) * 2 / 0x8000 != 0)
                        item = GrassId;

                    if (_session.Random.Next(0x8000) * 2 / 0x8000 != 0)
                        item = MushroomId;

                    break;

                case GrassId:
                    // The draw of a mushroom or debris is made and never used (as in DOS).
                    _session.Random.Next(0x8000);

                    return false;

                default:
                    return false;
            }

            plant.ID = (ushort)item;

            if (plant.XPos != 0 && plant.XPos != 7)
                plant.XPos = (ushort)(plant.XPos + (_session.Random.Next(0x8000) * 2 / 0x8000) + (_session.Random.Next(0x8000) * 2 / 0x8000) - 1);

            if (plant.YPos != 0 && plant.YPos != 7)
                plant.YPos = (ushort)(plant.YPos + (_session.Random.Next(0x8000) * 2 / 0x8000) + (_session.Random.Next(0x8000) * 2 / 0x8000) - 1);

            return true;
        }

        /// <summary>Bliy Skup Ductosnore's death (quest 122).</summary>
        public const int BliySkupQuest = 122;

        /// <summary>
        /// Hack 25, skup_ductosnore (uw2 WORLDEV.C): after his death, with the thing 0xAE on 0x3A/4 and a crystal (0xA1) of
        /// quality 2 or 6 on each of 0x39/4 and 0x3B/4, both crystals go to the middle (0x3A/3, fine 3/3, on its floor), the
        /// trigger at 0x3A/5 goes off as by nobody (fire_trigger_at) and the quest flag is cleared.
        /// </summary>
        private bool BliySkup(IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);
            UWLevel level = LevelOf(host);

            if (file == null || file.GetQuest(BliySkupQuest) == 0)
            {
                _session.TrapLog.Detail = "-> Bliy Skup lives: nothing";

                return true;
            }

            UWObject? middle = FirstOf(level, 0x3A, 4, 0xAE);
            UWObject? west = FirstOf(level, 0x39, 4, 0xA1);
            UWObject? east = FirstOf(level, 0x3B, 4, 0xA1);

            if (middle == null || west == null || east == null || !(west.Quality == 2 || west.Quality == 6)
                || !(east.Quality == 2 || east.Quality == 6))
            {
                _session.TrapLog.Detail = "-> the crystals are not in place";

                return true;
            }

            UWTile? centre = level.GetTile(0x3A, 3);
            int z = centre != null ? (centre.FloorHeight >> 4) << 3 : 0;

            foreach (UWObject crystal in new[] { west, east })
            {
                if (!host.World.Objects.Remove(crystal))
                    continue;

                crystal.XPos = 3;
                crystal.YPos = 3;
                crystal.ZPos = z;
                host.World.Objects.PutAt(crystal, new UWTilePos(0x3A, 3), 3);
            }

            FireTriggerAt(0x3A, 5, new UWTrapHostAsPlayer(host, new UWTrapFiring(false, true)));
            file.SetQuest(BliySkupQuest, 0);
            _session.TrapLog.Detail = "-> the crystals move to the middle";

            return true;
        }

        private static UWObject? FirstOf(UWLevel level, int x, int y, int id)
        {
            UWTile? tile = level.GetTile(x, y);

            return tile != null ? tile.ObjectsInTile.Find(o => o != null && o.ID == id) : null;
        }

        /// <summary>fire_trigger_at (uw2 WORLDEV.C): the first trap or trigger in the square's list goes off - a trigger with
        /// mode -1, a trap at that square - as the host's setter has it (nobody in the original).</summary>
        public bool FireTriggerAt(int x, int y, IUWTrapHost host)
        {
            UWTile? tile = LevelOf(host).GetTile(x, y);
            UWObject? first = tile != null
                ? tile.ObjectsInTile.Find(o => o != null && UWObjectIds.Major(o.ID) == UWObjectMechanics.TrapMajorClass) : null;

            if (first == null)
                return false;

            return IsTrigger(first.ID)
                ? UseTrigger(null, first, ChainMode, host)
                : SetOffTrap(first, SquareCarrier(x, y), null, host, 0);
        }

        // ------------------------------------------------- The q*bert floor (hack 32)

        /// <summary>do_qbert's state in the numbered variables 100 to 108: the colour sequence (7), done, the last square.</summary>
        private const int QbertFirstVariable = 100;

        private const int QbertDone = 107;

        private const int QbertLastSquare = 108;

        /// <summary>The gates' links by colour (gate_links).</summary>
        private static readonly int[] s_qbertGates = { 0x21, 0x7F, 0x4F, 0x5B, 0x10, 0x29, 0xC2 };

        /// <summary>The pyramid's corner, the gate pieces (fixed object numbers of level 69) and the plate at 49/51.</summary>
        private const int QbertCornerX = 0x31;

        private const int QbertCornerY = 0x33;

        private const int QbertResetSquare = 0xCF1;

        private const int QbertLevel = 0x45;

        private int QbertGet(UWPlayerRecordUw2 file, int at)
        {
            return (short)file.GetNumbered(QbertFirstVariable + at);
        }

        private void QbertSet(UWPlayerRecordUw2 file, int at, int value)
        {
            UWBinary.Write16(file.Record, UWPlayerRecordUw2.VariablesOffset + ((QbertFirstVariable + at) * 2), value & 0xFFFF);
        }

        /// <summary>
        /// Hack 32, do_qbert (uw2 WORLDEV.C) - the Ethereal Void's colour pyramid. Owner 0x3F (from a plate): the plate's square
        /// takes the next colour of the learnt sequence; when the whole pyramid (49..53 by 51..55, a triangle) shows one
        /// colour, its walls take it and a gate opens to that colour's world (and with the fifth colour learnt a hidden
        /// thing shows); stepping off breaks it again. Owner below 10: the colour is learnt (the fifth brings 5 after it)
        /// and the player goes to 0x31/0x33 of level 0x45. Owner 10 to 19: a random teleport within level 0x45 by the tables
        /// in the walls of column owner + 0x2E. Owner 0x1E and up: a crystal ball over the colour's place when it is learnt.
        /// </summary>
        private bool Qbert(int owner, IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);
            UWLevel level = LevelOf(host);

            if (file == null)
                return false;

            if (QbertGet(file, 0) != 6)
            {
                QbertSet(file, 0, 6);

                for (int at = 1; at < 7; at++)
                    QbertSet(file, at, -1);
            }

            if (owner == 0x3F)
                return QbertPlate(file, level, host);

            if (owner < 0xA)
            {
                int at = 0;

                while (at < 6 && QbertGet(file, at) != -1 && QbertGet(file, at) != owner)
                    at++;

                if (QbertGet(file, at) != owner)
                {
                    QbertSet(file, at, owner);

                    if (at == 4)
                        QbertSet(file, at + 1, 5);
                }

                host.World.Travel(UWTeleportUw2.FromWord(QbertLevel, QbertCornerX, QbertCornerY, 0x3D));
                _session.TrapLog.Detail = string.Format("-> colour {0} learnt, to the pyramid", owner);

                return true;
            }

            if (owner < 0x14)
                return QbertTeleport(owner, level, host);

            int colour = owner - 0x1E;

            for (int at = 0; at < 7; at++)
            {
                if (QbertGet(file, at) != colour)
                    continue;

                int y = 0x1D - ((6 - at) * (7 - at) / 2);
                UWObject eye = new UWObject((ushort)UWObjectMechanics.DoTrapId) { XPos = 3, YPos = 3, ZPos = 0x74 };

                _session.TrapEffects.CrystalBall(eye, 0x20, y, host);
                _session.TrapLog.Detail = string.Format("-> a vision of colour {0}", colour);
            }

            return true;
        }

        /// <summary>do_qbert's owner 0x3F (see Qbert).</summary>
        private bool QbertPlate(UWPlayerRecordUw2 file, UWLevel level, IUWTrapHost host)
        {
            UWTile? plate = host is UWTrapHostAsPlayer asPlayer ? asPlayer.PlateTile : null;

            if (plate == null || level.TextureInfos == null)
            {
                _session.TrapLog.Detail = "-> not from a plate";

                return true;
            }

            int square = (plate.Z << 6) + plate.X;

            if (square == QbertResetSquare)
            {
                for (int x = 0x1D; x <= 0x23; x++)
                {
                    UWObject? picture = FirstOf(level, x, 4, WallPictureId);

                    for (int at = 0; picture != null && at < 7 && QbertGet(file, at) != -1; at++)
                    {
                        if (QbertGet(file, at) == picture.Owner)
                        {
                            picture.Owner = 5;
                            host.World.Objects.Redraw(picture);
                        }
                    }
                }
            }

            if (QbertGet(file, 8) == square)
                return true;

            QbertSet(file, 8, square);

            int floor = FloorSlot(plate);
            int index = 0;

            while (index < 6 && QbertGet(file, index) != floor && QbertGet(file, index) != -1)
                index++;

            if (QbertGet(file, index) != floor)
            {
                if (QbertGet(file, 0) > 0)
                    SetFloor(plate, QbertGet(file, 0), level, host);

                return true;
            }

            index++;

            if (index > 6 || QbertGet(file, index) == -1)
                index = 0;

            SetFloor(plate, QbertGet(file, index), level, host);

            // The pyramid: rows 0x33..0x37, each from 0x31 back to 0x31 - 4 + row.
            int colour = -1;
            int top = -1;
            bool same = true;

            for (int row = 0; row < 5 && same; row++)
            {
                for (int col = 0; col > row - 5 && same; col--)
                {
                    UWTile? tile = level.GetTile(col + QbertCornerX, row + QbertCornerY);

                    top = tile != null ? FloorSlot(tile) : -2;

                    if (colour == -1)
                        colour = top;
                    else if (colour != top)
                        same = false;
                }
            }

            bool complete = colour == top && same;
            List<UWObject?> master = level.Masterlist;

            if (complete)
            {
                for (int row = 0; row < 6; row++)
                {
                    for (int col = 0; col > row - 6; col--)
                    {
                        UWTile? tile = level.GetTile(col + QbertCornerX, row + QbertCornerY);

                        if (tile != null && colour >= 0)
                            tile.SetWallTexture(colour, level.TextureInfos);
                    }
                }

                QbertSet(file, 7, 0);
                SetZ(AtIndex(master, 0x3CC), 0x60, host);

                UWObject? gate = AtIndex(master, 0x3CD);

                if (gate != null)
                {
                    if (colour == 5)
                    {
                        gate.Quality = 0x20;
                        gate.Owner = 0x19;
                        gate.Heading = 0;
                    }
                    else
                    {
                        gate.Quality = 4;
                        gate.Owner = (ushort)((colour * 6) + 4);

                        if (QbertGet(file, 4) == colour)
                        {
                            UWObject? shown = AtIndex(master, 0x29A);
                            UWObject? lift = AtIndex(master, 0x279);

                            if (shown != null)
                            {
                                host.World.Objects.SetHidden(shown, false);

                                if (lift != null)
                                    SetZ(lift, shown.ZPos, host);
                            }
                        }
                    }
                }

                UWObject? moongate = AtIndex(master, 0x3CE);

                if (moongate != null && colour >= 0 && colour < s_qbertGates.Length)
                {
                    moongate.HasQuantity = true;
                    moongate.Quantity = (ushort)(UWObjectRecordCodec.SpecialLinkBit | s_qbertGates[colour]);
                    host.World.Objects.SetHidden(moongate, false);

                    // The moongate's colour is its link (UWObjectSpawner's moongate colour): its model is built anew so that the
                    // pyramid and the gate show the same colour.
                    host.World.Objects.Redraw(moongate);
                }
            }

            if ((QbertGet(file, 7) & 0xFF) == 0 && !complete)
            {
                QbertSet(file, 7, 1);
                SetZ(AtIndex(master, 0x3CC), 0, host);

                UWObject? moongate = AtIndex(master, 0x3CE);

                if (moongate != null)
                    host.World.Objects.SetHidden(moongate, true);
            }

            host.RebuildGeometry();
            _session.TrapLog.Detail = string.Format("-> pyramid square {0}/{1} to colour {2}{3}", plate.X, plate.Z, FloorSlot(plate),
                complete ? ", complete" : string.Empty);

            return true;
        }

        /// <summary>do_qbert's owner 10 to 19: a random teleport within level 0x45 by the tables in the walls of column
        /// owner + 0x2E (row 1 the count, rows 0x20 on the x, rows 2 on the y with the facing in their floors).</summary>
        private bool QbertTeleport(int owner, UWLevel level, IUWTrapHost host)
        {
            int column = owner + 0x2E;
            UWTile? count = level.GetTile(column, 1);
            int range = count != null ? WallSlot(count) : 0;
            UWSpot player = host.World.Player.FloorSpot;

            if (range <= 0)
                return false;

            int tries = 0;
            UWTile? from;
            UWTile? to;
            int x;
            int y;

            do
            {
                int pick = _session.Random.Next(0x8000) % ((range * 3) >> 1);

                if (pick >= range)
                    pick = 1;

                from = level.GetTile(column, pick + 0x20);
                to = level.GetTile(column, pick + 2);
                x = from != null ? WallSlot(from) : 0;
                y = to != null ? WallSlot(to) : 0;
            }
            while (++tries < 4 && System.Math.Abs(x - player.Tile.X) < 3 && System.Math.Abs(y - player.Tile.Y) < 3);

            if (from == null || to == null)
                return false;

            int word = ((FloorSlot(to) + 8) << 2) + ((FloorSlot(from) & 8) >> 3);
            int targetLevel = QbertLevel - (FloorSlot(from) & 7);

            host.World.Travel(UWTeleportUw2.FromWord(targetLevel, x, y, word));
            _session.TrapLog.Detail = string.Format("-> to level {0}, {1}/{2}", targetLevel, x, y);

            return true;
        }

        private void SetFloor(UWTile tile, int floor, UWLevel level, IUWTrapHost host)
        {
            if (level.TextureInfos == null || floor < 0 || floor + tile.FloorSlotBase >= level.TextureInfos.Length)
                return;

            tile.SetFloorTexture(floor, level.TextureInfos);
            host.RebuildGeometry();
        }

        private static UWObject? AtIndex(List<UWObject?> master, int index)
        {
            return index < master.Count ? master[index] : null;
        }

        private void SetZ(UWObject? obj, int z, IUWTrapHost host)
        {
            if (obj == null)
                return;

            int was = obj.ZPos;

            obj.ZPos = z;
            host.OnObjectHeightChanged(obj, was);
        }

        // ------------------------------------------------- The blackrock gem (hacks 54 and 55)

        /// <summary>vars[6]: the facet the gem shows.</summary>
        public const int GemFacetVariable = 6;

        /// <summary>QB_GEMS_USED (quest byte 2): a bit per world's gem used; QB_WORLDS_VISITED (13): a bit per world seen.</summary>
        public const int GemsUsedQuestByte = 2;

        public const int WorldsVisitedQuestByte = 13;

        /// <summary>black_gem_trip's worlds[]: each facet's level, square and teleport word.</summary>
        private static readonly int[,] s_gemWorlds =
        {
            { 0x09, 0x21, 0x20, 0x38 }, { 0x11, 0x1B, 0x22, 0x20 }, { 0x19, 0x12, 0x27, 0x30 }, { 0x21, 0x1F, 0x1F, 0x01 },
            { 0x29, 0x04, 0x26, 0x30 }, { 0x39, 0x3B, 0x14, 0x20 }, { 0x31, 0x20, 0x20, 0x30 }, { 0x45, 0x20, 0x16, 0x23 }
        };

        /// <summary>The gem's middle in eighths (0xE3, 0x143).</summary>
        private const int GemX8 = 0xE3;

        private const int GemY8 = 0x143;

        /// <summary>"That face of the gem remains opaque, and you are bounced back." (0x15C of block 1, ours one higher).</summary>
        public const int GemOpaqueString = 0x15C + 1;

        /// <summary>Hack 54, black_gem_rotate: a new random facet among the first 1, 3, 6 or all 8 by the castle plot (below
        /// 4, 8, 13), not the one shown and not a used one - 8 (none) after eight tries.</summary>
        private bool FireGemRotate(IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);

            if (file == null)
                return false;

            int facet = GemRotate(file.GetNumbered(GemFacetVariable), file.XClock(CastleXClock),
                file.GetNumbered(FirstQuestByte + GemsUsedQuestByte));

            file.SetNumbered(GemFacetVariable, facet);
            _session.TrapLog.Detail = string.Format("-> the gem shows facet {0}", facet);

            return true;
        }

        /// <summary>black_gem_rotate's draw (see FireGemRotate).</summary>
        public int GemRotate(int old, int castle, int used)
        {
            int range = castle < 4 ? 1 : castle < 8 ? 3 : castle < 0xD ? 6 : 8;
            int gem = _session.Random.Next(0x8000) % range;
            int tries = 0;

            while ((gem == old || ((1 << gem) & used) != 0) && tries++ < 8)
                gem = (gem + 1) % range;

            return tries >= 8 ? 8 : gem;
        }

        /// <summary>The facet the player stands at, from his spot in eighths around the gem (black_gem_trip).</summary>
        public static int GemFacet(int playerX8, int playerY8)
        {
            int relX = playerX8 - GemX8;
            int relY = playerY8 - GemY8;
            int facet = System.Math.Abs(relX) < System.Math.Abs(relY) ? 1 : 0;

            if (relY > 0)
                facet = 1 - facet;
            else
                facet += 2;

            if (relX < 0)
                facet = 7 - facet;

            return facet;
        }

        /// <summary>
        /// Hack 55, black_gem_trip (uw2 WORLDEV.C): the facet the player stands at takes him to its world when that world's
        /// gem has been used or the gem shows that facet - its level, square and facing (worlds[]); the world is marked
        /// visited (facets 5 and 6 swapped for the bit). Otherwise "That face of the gem remains opaque, and you are bounced
        /// back.".
        /// </summary>
        private bool GemTrip(IUWTrapHost host)
        {
            UWPlayerRecordUw2? file = Record(host);
            UWSpot player = host.World.Player.FloorSpot;

            if (file == null || !player.IsOnMap)
                return false;

            int facet = GemFacet(player.EighthsX, player.EighthsY);
            int used = file.GetNumbered(FirstQuestByte + GemsUsedQuestByte);
            bool open = ((1 << facet) & used) != 0 || (file.GetNumbered(GemFacetVariable) & 7) == facet;

            if (!open)
            {
                host.World.Presentation.AddGeneralMessage(GemOpaqueString);
                _session.TrapLog.Detail = string.Format("-> facet {0}: opaque", facet);

                return true;
            }

            int bit = facet == 5 ? 6 : facet == 6 ? 5 : facet;

            file.SetNumbered(FirstQuestByte + WorldsVisitedQuestByte,
                file.GetNumbered(FirstQuestByte + WorldsVisitedQuestByte) | (1 << bit));

            host.World.Travel(UWTeleportUw2.FromWord(s_gemWorlds[facet, 0], s_gemWorlds[facet, 1], s_gemWorlds[facet, 2],
                s_gemWorlds[facet, 3]));
            _session.TrapLog.Detail = string.Format("-> facet {0}: to level {1}", facet, s_gemWorlds[facet, 0]);

            return true;
        }

        /// <summary>Hack 45, make_terrain_unseen (uw2 ui/AUTOMAP.C): the automap of the square and owner squares east and
        /// north - a seen square's value of 5 or below goes up by 10, back to unseen.</summary>
        private bool MakeUnseen(int x, int y, int size, IUWTrapHost host)
        {
            UWLevel? level = host.World.Level;
            byte[]? map = level != null ? level.AutomapTiles : null;

            if (map == null)
                return false;

            for (int tileX = x; tileX <= x + size && tileX < 64; tileX++)
            {
                for (int tileY = y; tileY <= y + size && tileY < 64; tileY++)
                {
                    int at = (tileY * 64) + tileX;
                    int low = map[at] & 0xF;

                    if (low <= 5)
                        low += 0xA;

                    map[at] = (byte)((map[at] & 0xF0) | (low & 0xF));
                }
            }

            _session.TrapLog.Detail = string.Format("-> map {0}/{1} + {2} unseen", x, y, size);

            return true;
        }
    }
}
