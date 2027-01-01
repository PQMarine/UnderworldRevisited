#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S MOVE TO ANOTHER PLACE, ONCE FOR BOTH GAMES. The originals
    /// do it in two parts (UnderworldExhumed event/WORLDEV.C and game/UWEDIT.C, the same shape in both games):
    ///
    ///   do_teleport, THE REQUEST (Request): the game's own refusal (IUWTravelVariant); on the level the player is on
    ///     the strict room search must find a tile near the target, else nothing happens - unless the caller knows the
    ///     square (the coordinates 0x3F, UWTravelTarget.NoRoomTest); then NewPlayerX, NewPlayerY and NewPlayerLevel are
    ///     written and nothing moves. A later request replaces an earlier one, as the three words do.
    ///   new_player_pos, THE MOVE (Carry): at the start of the next pass (RunPending at the tick's stage
    ///     NewPlayerPos), between its fade out and its fade in when the target fades
    ///     (IsFading; the world stands meanwhile in both games), or at once by the callers that call it themselves
    ///     (UWTravelTarget.AtOnce). ChangeLevel when the level differs - the level
    ///     left written down, its creatures sent home, do_level_hacks(from, 1), the next level in hand,
    ///     do_level_hacks(to, 0) - then the arrival's search (the strict pass, the clearing one, else hp 0), the heading,
    ///     player_setup. The steps that differ by game are IUWTravelVariant's rows, the scene's are IUWTravelSeat's.
    /// </summary>
    public sealed class UWLevelTravel
    {
        private readonly UWGameSession _session;

        /// <summary>The moves of one game session (UWGameSession.Travel).</summary>
        public UWLevelTravel(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>A requested move waits for its carrying out.</summary>
        public bool HasPending { get; private set; }

        /// <summary>The waiting move: its level resolved (never 0), its square the room test's.</summary>
        public UWTravelTarget Pending { get; private set; }

        /// <summary>How many requests were accepted (do_teleport's answer 0x10): the player's movement asks whether its
        /// triggers teleported - a fall that ended on one leaves no impact (UWSessionMovement.StepTriggers).</summary>
        public int Count { get; private set; }

        /// <summary>The move carried out last found room for the player.</summary>
        public bool HadRoom { get; private set; }

        /// <summary>
        /// do_teleport for the player. False when the game refuses it or the level the player is on has no room near
        /// the target; then nothing is recorded. seat searches the level (and serves the game's rows).
        /// </summary>
        public bool Request(UWTravelTarget target, IUWTravelSeat seat)
        {
            UWLevel? level = _session.World.CurrentLevel;

            if (level == null)
                return false;

            // The move's black runs (the world stands, nothing asks in the original): counted, not taken.
            if (IsFading)
            {
                Count++;

                return false;
            }

            IUWTravelVariant game = _session.Game.Travel;
            int here = level.LevelNumber;

            if (game.Refuses(_session, target))
                return false;

            game.BeforeRoomTest(_session, target);

            if (target.LevelFrom(here) == here && !target.NoRoomTest
                && target.TileX != UWArrivalRules.NoSearchCoordinate && target.TileY != UWArrivalRules.NoSearchCoordinate)
            {
                if (!seat.FindArrivalTile(target.TileX, target.TileY, false, out int x, out int y))
                {
                    UWLog.Info(string.Format("[Travel] To tile {0}/{1} of this level: no room, nothing happens.", target.TileX, target.TileY));

                    return false;
                }

                target.TileX = x;
                target.TileY = y;
            }

            target.Level = target.LevelFrom(here);
            game.Accepted(_session, target, here, seat);

            Pending = target;
            HasPending = true;
            Count++;

            return true;
        }

        /// <summary>The move's black runs: the view fades out, the move is made at full black, the view fades in
        /// (NewPlyFade 3). The world stands meanwhile, and a request is not taken (Request).</summary>
        public bool IsFading { get; private set; }

        /// <summary>
        /// THE STAGE NewPlayerPos, the tick's first (new_player_pos, the pass's first handler): the move that waits is
        /// carried out - a fading one between its fade out and its fade in (IUWTravelSeat.Black), another at once. A
        /// fading move waits while another black runs (IUWTravelSeat.BlackBusy); a seat that can show no black moves at once. Until E8c only the first game's move waited for this stage,
        /// without a black; the second game's was made at the call or at its blink's black.
        /// </summary>
        public void RunPending(IUWTravelSeat seat)
        {
            if (IsFading || !HasPending)
                return;

            // A fading move waits while another black lies over the view (the night's): it starts its own after it.
            if (Pending.Fade && seat.BlackBusy)
                return;

            if (!TakePending(out UWTravelTarget move))
                return;

            if (move.Fade)
            {
                IsFading = true;

                if (seat.Black(() => Carry(move, seat), () => IsFading = false))
                    return;

                IsFading = false;
            }

            Carry(move, seat);
        }

        /// <summary>new_player_pos with no room at all: hp 0 (uw1 game/UWEDIT.C, uw2 game/UWEDIT.C:479-485).</summary>
        public const int NoRoomDamage = 0x7FFF;

        /// <summary>
        /// new_player_pos for the player: the move target (its level resolved by Request, or by the level in hand)
        /// carried out. False when nothing moved - a level the world does not have. No move is refused for following another
        /// closely: the original has no lockout. A move that found no
        /// room is carried out: the player lies dead on the target's square.
        /// </summary>
        public bool Carry(UWTravelTarget target, IUWTravelSeat seat)
        {
            UWLevel? level = _session.World.CurrentLevel;

            if (level == null)
                return false;

            IUWTravelVariant game = _session.Game.Travel;
            int from = level.LevelNumber;
            int to = target.LevelFrom(from);

            // Any move made drops one that still waits (a death's return, the debug jump).
            HasPending = false;

            game.Starting(_session, target, from);

            if (!seat.HasLevel(to))
            {
                UWLog.Warning("[Travel] To level " + to + ", which is not in this world.");

                return false;
            }

            bool changed = to != from;

            // ChangeLevel (GAMEWRAP.C): SaveLevel, do_level_hacks(from, 1), GetLevel, do_level_hacks(to, 0) - only when the
            // level differs (new_player_pos). A move within the level does not build it anew: the creature clock and kin alarm
            // keep running, the flights are kept and the effects' slots stay.
            if (changed)
            {
                // clear_fight_state and the use-on mode's end, before anything of the level goes.
                seat.EndFightAndUseOn();

                // What happened here into the level's data before its scene goes - otherwise everything would be as
                // before on coming back (UWWorldCapture.CaptureLevel).
                seat.CaptureLevel();

                // On leaving a level the original tidies up among its creatures: home to the home tile, wounds partly
                // healed, allies independent again, the attitude per race balanced (UWLevelExit; the second game's
                // level moves on as if time had passed).
                if (seat.Edit != null)
                    _session.LevelExit.LeaveLevel(_session.World.Placement, _session.Game);

                game.Leaving(_session, from, to, seat);

                // The carried objects leave the old level's static slots (ClearObjectList_ovr118_4BE), after the
                // running effects gave back theirs, and take new ones in the next (ovr118_3CB) - UWCarriedSlots and
                // UWWorldEdit. Both games do this.
                IList<UWObject> carried = seat.CarriedChain();

                seat.Edit?.LeaveLevel(carried);

                seat.BuildLevel(to);

                // GetLevel's order: the level is built, the slots are taken, room is made only for what
                // they did not cover - around the tile the player arrives on. RestorePlayerInv ends with
                // FixPlayerEquips: a worn curse strikes on arrival (the player host's pass).
                int carriedCount = seat.CarriedObjectCount();
                int culled = seat.Edit?.ArriveInLevel(carried, carriedCount, OnMap(target.TileX), OnMap(target.TileY)) ?? 0;

                _session.PlayerState.Host?.RequestStatusPass();

                if (culled > 0)
                    UWLog.Info(string.Format("[Travel] Level {0}: {1} carried objects arrived in a full level, culled {2}.", to, carriedCount, culled));

                game.Built(_session, to, target.TileX, target.TileY, seat);
            }

            // npp_func, after ChangeLevel and before the search.
            target.AfterLevel?.Invoke();

            // WHERE HE ARRIVES (new_player_pos, UWArrivalRules): the nearest tile with room, then the same search
            // clearing what stands in the way, then - nowhere at all - death, without the set-up.
            bool found = seat.FindArrivalTile(target.TileX, target.TileY, false, out int x, out int y)
                || (!target.Unharmed && seat.FindArrivalTile(target.TileX, target.TileY, true, out x, out y));

            HadRoom = found;

            if (!found && !target.Unharmed)
            {
                seat.PlacePlayer(target.TileX, target.TileY);

                if (seat.World != null)
                    seat.World.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.ArrivalNowhere(NoRoomDamage)));

                UWLog.Info(string.Format("[Travel] To level {0}, tile {1}/{2}: no room - the player dies.", to, target.TileX, target.TileY));

                return true;
            }

            if (!found)
            {
                x = target.TileX;
                y = target.TileY;
            }

            if (target.HasHeading)
                seat.SetHeading(target.Heading);

            seat.PlacePlayer(x, y);

            // player_setup: put onto the square, not moved there - no enter plates at the arrival.
            seat.PlayerSetUp();

            if (target.Falls)
                seat.DropFromCeiling(x, y);

            if (target.HasArrivalZPos && x == target.TileX && y == target.TileY)
                seat.RaisePlayerTo(x, y, target.ArrivalZPos);

            UWLog.Info(string.Format("[Travel] To level {0}, tile {1}/{2} for {3}/{4}{5}.", to, x, y, target.TileX, target.TileY,
                target.Falls ? ", falling" : string.Empty));

            game.Arrived(_session, to, changed, x, y, seat);

            return true;
        }

        private static int OnMap(int tile)
        {
            return tile < 0 ? 0 : (tile > UWWorldScale.TilesPerAxis - 1 ? UWWorldScale.TilesPerAxis - 1 : tile);
        }

        /// <summary>The waiting move handed to who carries it out; nothing waits afterwards.</summary>
        public bool TakePending(out UWTravelTarget target)
        {
            target = Pending;

            if (!HasPending)
                return false;

            HasPending = false;

            return true;
        }

        /// <summary>A move made by another way drops the one that waits (a death's return, the debug jump).</summary>
        public void DropPending()
        {
            HasPending = false;
        }
    }
}
