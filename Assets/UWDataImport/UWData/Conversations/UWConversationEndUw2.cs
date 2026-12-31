#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT FOLLOWS A CONVERSATION IN THE SECOND GAME (free_converse, uw2 conv/CONVERSE.C), in its order: the schedules brought up
    /// to date while the partner is still the one talked to, the moving doors eight steps at once, the teleports the script
    /// asked for (do_babl_teleport) and the cutscene it left (cs_check, uw2 game/SKILLS.C) - number 2 is the end of the game.
    /// </summary>
    public sealed class UWConversationEndUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.ConversationEndUw2).</summary>
        public UWConversationEndUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>free_converse's steps of the door clock (update_animobj(1) eight times).</summary>
        private const int DoorFrames = 8;

        /// <summary>free_converse for the conversation that is over; partner is who was talked to.</summary>
        public void Run(UWConversationSession conversation, UWNpc? partner)
        {
            // Sched_SetAllClocks(1) while the partner is still talking_to: a kill row spares it.
            _session.SchedulesUw2.RunAll(partner);

            // The moving doors eight steps at once, without a sound (quick_time; uw2 conv/CONVERSE.C:238-242).
            IUWDoors? doors = _session.World.Doors;

            if (doors != null)
            {
                doors.Quiet = true;
                doors.RunFrames(DoorFrames);
                doors.Quiet = false;
            }

            // do_babl_teleport: the talker first in ours, the player's move below changes the level.
            if (conversation.HasTalkerTeleport && !conversation.DoTalkerTeleport())
                UWLog.Info("[Session] The talker's teleport to " + conversation.TalkerTeleportX + "/" + conversation.TalkerTeleportY + " found no room.");

            // do_babl_teleport: do_teleport with NewPlyFade cleared, then new_player_pos at once.
            if (conversation.HasPlayerTeleport)
                _session.World.LevelWorld?.Travel(UWTravelTarget.Now(conversation.TeleportLevel, conversation.TeleportX, conversation.TeleportY));

            PlayPendingCutscene();
        }

        /// <summary>cs_check: the cutscene the conversation left in quest 143.</summary>
        private void PlayPendingCutscene()
        {
            int cutscene = _session.PlayerState.Record.FileUw2?.Story.TakePendingCutscene() ?? -1;

            if (cutscene == UWStoryRulesUw2.EndingCutscene)
                _session.PlayEnd();
            else if (cutscene >= 0 && _session.Ports.Sequence?.CanShow == true)
                _session.Sequence.Play(cutscene, null);
        }
    }
}
