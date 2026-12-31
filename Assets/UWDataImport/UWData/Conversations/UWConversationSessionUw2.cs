#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S BUILT-INS (UW2 plan phase 3 step 7), as Underworld Exhumed's uw2 conv/BABLHACK.C and
    /// conv/CONVERSE.C have them. What the record holds is done here (the quests, the numbered variables, the X
    /// clocks, the skills set outright); teleports and the portrait are noted for the conversation screen, and
    /// the built-ins whose rules come in phase 4 write what they would do into RulesToCome.
    /// </summary>
    public partial class UWConversationSession
    {
        /// <summary>babl_hack's and the skills' answers while their rules are not built.</summary>
        public readonly List<string> RulesToCome = new List<string>();

        /// <summary>teleport_player: done when the conversation is over (do_babl_teleport).</summary>
        public bool HasPlayerTeleport { get; private set; }

        public int TeleportX { get; private set; }

        public int TeleportY { get; private set; }

        public int TeleportLevel { get; private set; }

        /// <summary>teleport_talker: the talker's tile, done when the conversation is over (do_babl_teleport).</summary>
        public bool HasTalkerTeleport { get; private set; }

        public int TalkerTeleportX { get; private set; }

        public int TalkerTeleportY { get; private set; }

        private UWLevel? LevelUw2 => _world != null ? _world.Level : null;

        /// <summary>do_babl_teleport's second half (BABLHACK.C:318): teleport_critter on the talker, on the player's level.
        /// False when it stays where it is (no room, a solid tile) or nothing was asked.</summary>
        public bool DoTalkerTeleport()
        {
            if (!HasTalkerTeleport || _npc == null || _world == null)
                return false;

            HasTalkerTeleport = false;

            bool flier = _data != null
                && _data.GameData.ObjectClassProperties.TryGetCritter(_npc.ID, out UWObjectClassProperties.Critter critter) && critter.IsFlier;

            return _game.ConversationRulesUw2.TeleportCritter(_world, _npc, TalkerTeleportX, TalkerTeleportY, flier);
        }

        private void TransformTalker(int item, int whoAmI, int powerful, int terrain)
        {
            if (_npc == null)
                return;

            _game.ConversationRulesUw2.TransformCreature(_npc, item, whoAmI, powerful, terrain,
                _data != null ? _data.GameData.ObjectClassProperties : null, _world);

            if (_world != null)
                _world.Objects.Redraw(_npc);
        }

        private UWPlayerRecordUw2? FileUw2 => _game != null ? _game.PlayerState.Record.FileUw2 : null;

        /// <summary>x_clock reads above this.</summary>
        private const int ClockReadAbove = 0x100;

        /// <summary>babl_hack's modes that need the record only.</summary>
        private const int HackRunningAway = 1;

        private const int HackTakeDebt = 3;

        private const int HackInPits = 4;

        private const int HackSpeech = 6;

        private const int HackScaleGreed = 8;

        private const int HackFudge = 9;

        private const int JospurDebtByte = 5;

        internal static void RegisterFunctionsUw2(UWConversationFunctionTable table)
        {
            const UWConversationFunctionTable.Provider SessionProvider = UWConversationFunctionTable.Provider.Session;

            table
                // sex, x_skills and x_traps are the shared table's (RegisterFunctions).
                .Register("x_clock", SessionProvider, (session, call) => session.XClock(call.Argument(0), call.Argument(1)))
                // x_exp(n): player_get_exp(n) - halved as every gain of the second game (UWPlayerVariantUw2) - and the
                // total / 16 back (BABLHACK.C:276, G5 part 1).
                .Register("x_exp", SessionProvider, (session, call) =>
                {
                    session._player.ChangeExperience(call.Argument(0), session.DungeonLevel);

                    return session.FileUw2 != null ? (int)(session.FileUw2.Experience >> 4) : 0;
                })
                .Register("babl_hack", SessionProvider, (session, call) => session.BablHack(call))

                // pause(n): scroll_wait(n * 0x1F4). The machine runs on to the next question here, so the wait
                // would come after what is said behind it; the text stands at once.
                .Register("pause", SessionProvider, (session, call) => 1)
                // set_sequence(whoami, sequence, frame): the first such creature's animation (G5 part 2).
                .Register("set_sequence", SessionProvider, (session, call) =>
                {
                    session._game.ConversationRulesUw2.SetSequence(session.LevelUw2, call.Argument(0), call.Argument(1), call.Argument(2));

                    return 0;
                })

                // transform_talker(item, whoami, powerful, terrain): the talker becomes another creature, drawn anew (G5 part 2).
                .Register("transform_talker", SessionProvider, (session, call) =>
                {
                    session.TransformTalker(call.Argument(0), call.Argument(1), call.Argument(2), call.Argument(3));

                    return 0;
                })

                // teleport_talker(x, y): noted; do_babl_teleport moves the talker when the conversation is over (G5 part 2).
                .Register("teleport_talker", SessionProvider, (session, call) =>
                {
                    session.HasTalkerTeleport = true;
                    session.TalkerTeleportX = call.Argument(0);
                    session.TalkerTeleportY = call.Argument(1);

                    return 1;
                })
                .Register("teleport_player", SessionProvider, (session, call) =>
                {
                    session.HasPlayerTeleport = true;
                    session.TeleportX = call.Argument(0);
                    session.TeleportY = call.Argument(1);
                    session.TeleportLevel = call.Argument(2);

                    return 0;
                })
                .Register("switch_pic", SessionProvider, (session, call) =>
                {
                    // In the history: the machine runs on to the next question, and the partner changes between lines.
                    session._lines.Add(new Line { Picture = call.Argument(0) });

                    return 1;
                });
        }

        /// <summary>args[-n] of a built-in: the argument pushed n-th from the last.</summary>
        private static int FromEnd(UWConversationFunctionTable.Call call, int fromEnd)
        {
            return call.Argument(call.Arguments.Count - fromEnd);
        }

        private void Note(string call)
        {
            if (!RulesToCome.Contains(call))
                RulesToCome.Add(call);
        }

        private int XClock(int clock, int value)
        {
            if (FileUw2 == null)
                return 0;

            if (value > ClockReadAbove)
                return FileUw2.XClock(clock);

            FileUw2.SetXClock(clock, value);

            return 0;
        }

        /// <summary>babl_hack's odd jobs; the pit fights (0, 1, 2) are UWArenaRulesUw2's (G6 part 4).</summary>
        private int BablHack(UWConversationFunctionTable.Call call)
        {
            int mode = call.Arguments.Count > 0 ? call.Arguments[call.Arguments.Count - 1] : 0;

            switch (mode)
            {
                case HackSpeech:
                    return 0;

                // The pits (G6 part 4, UWArenaRulesUw2): the challenge, running away, a fight's opponents.
                case UWArenaRulesUw2.HackChallenge:
                {
                    UWLevel? level = LevelUw2;

                    _game.ArenaRulesUw2.Challenge(FileUw2, _npc != null && level != null ? System.Math.Max(0, UWAreaWalk.MobileIndexOf(level, _npc)) : 0);

                    return 0;
                }

                case HackRunningAway:
                    return _game.ArenaRulesUw2.TakeRunningAway();

                case UWArenaRulesUw2.HackSetUpFight:
                {
                    IUWWorld? world = _world;

                    return _game.ArenaRulesUw2.SetUpFight(FileUw2, FromEnd(call, 4), FromEnd(call, 3), FromEnd(call, 2),
                        (power, x, y) => _game.ArenaRulesUw2.PlacePitFighter(world, power, x, y));
                }

                case HackTakeDebt:
                {
                    int debt = FileUw2 != null ? FileUw2.Record[UWPlayerRecordUw2.QuestBytesOffset + JospurDebtByte] : 0;

                    if (FileUw2 != null)
                        FileUw2.Record[UWPlayerRecordUw2.QuestBytesOffset + JospurDebtByte] = 0;

                    return debt;
                }

                case HackScaleGreed:
                    return Trade != null ? Trade.ScaleGreed(FromEnd(call, 2)) : 0;

                case HackFudge:
                    return Trade != null ? Trade.SetFudge(FromEnd(call, 2)) : 0;

                case HackInPits:
                    return FileUw2 != null && FileUw2.IsInPits ? 1 : 0;

                // The Guardian's signet ring on either hand (G5 part 1).
                case UWConversationRulesUw2.HackSignetRing:
                {
                    UWInventoryModel? inventory = _world != null ? _world.Player.Inventory : null;

                    return inventory != null && UWConversationRulesUw2.WearsSignetRing(inventory.GetEquipped(UWArmorItemMap.BodySlot.RightRing),
                        inventory.GetEquipped(UWArmorItemMap.BodySlot.LeftRing)) ? 1 : 0;
                }

                // The first creature with that whoami a loner: Nelson's Patterson (G5 part 2).
                case UWConversationRulesUw2.HackLoner:
                    _game.ConversationRulesUw2.MakeLoner(LevelUw2, FromEnd(call, 2));

                    return 0;

                // useNSpellCharges(thing, n) on a carried thing: Merzan's recharge (G5 part 1).
                case UWConversationRulesUw2.HackWandCharges:
                    return _game.ConversationRulesUw2.ChangeCharges(Trade != null ? Trade.Handles.Resolve(FromEnd(call, 2)) : null, FromEnd(call, 3));
            }

            Note("babl_hack " + mode);

            return 0;
        }
    }
}
