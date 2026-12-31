#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE A MOVE OF THE PLAYER GOES - one target type for both games, what
    /// do_teleport receives and new_player_pos carries out (UnderworldExhumed event/WORLDEV.C, game/UWEDIT.C): the level,
    /// the square, the second game's trap word (trap_teleport_data: the fall, the heading; its automap bit) and how the
    /// caller wants it made.
    /// </summary>
    public struct UWTravelTarget
    {
        /// <summary>The 1-based level; 0 for the level the player is on.</summary>
        public int Level;

        public int TileX;

        public int TileY;

        /// <summary>Arrives near the ceiling, falling (the second game's player_setup with how 0).</summary>
        public bool Falls;

        /// <summary>Whether the arrival sets the heading, and the 16-bit heading it sets.</summary>
        public bool HasHeading;

        public int Heading;

        /// <summary>Whether the second game's trap stops the automap.</summary>
        public bool AutomapOff;

        /// <summary>The original's coordinates 0x3F: do_teleport skips its room test on the same level, the caller knows
        /// the square (Gate Travel's stone, the silver tree, the gem, the dream's return).</summary>
        public bool NoRoomTest;

        /// <summary>NewPlyFade 3: the view fades out before the move and in after it (a trap, a spell). The callers that
        /// move at once clear it.</summary>
        public bool Fade;

        /// <summary>The caller carries the move out itself, right after the request (the originals call new_player_pos
        /// directly: the death's return, the Void launch, a conversation's end, the jail). Else the move is made at the
        /// next tick's start.</summary>
        public bool AtOnce;

        /// <summary>npp_func: what the caller wants done inside the move, after the level's change and before the arrival's
        /// search (the second game's waking from the Void asks for its theme there, do_dreamret). Null for none.</summary>
        public System.Action AfterLevel;

        /// <summary>Ours: the player stands at this height (zpos) when he arrives on the square asked for, if it is above its
        /// floor (the Void's return to a bridge, UWVoidRulesUw2.WakesAtSleepHeightApplied); with nothing to stand on he falls.</summary>
        public bool HasArrivalZPos;

        public int ArrivalZPos;

        /// <summary>Ours: a move that finds no room puts the player onto the square asked for, alive, and nothing is cleared
        /// away for him (the debug jump, which turns noclip on there, UWLevelTravel.HadRoom). In the original he dies.</summary>
        public bool Unharmed;

        /// <summary>A trap's or a spell's move: recorded, faded.</summary>
        public static UWTravelTarget Faded(int level, int tileX, int tileY)
        {
            return new UWTravelTarget { Level = level, TileX = tileX, TileY = tileY, Fade = true };
        }

        /// <summary>A move the caller makes at once, without the fade.</summary>
        public static UWTravelTarget Now(int level, int tileX, int tileY)
        {
            return new UWTravelTarget { Level = level, TileX = tileX, TileY = tileY, AtOnce = true };
        }

        /// <summary>As Now, to a square the caller chose itself: no room test on the same level.</summary>
        public static UWTravelTarget NowTo(int level, int tileX, int tileY)
        {
            return new UWTravelTarget { Level = level, TileX = tileX, TileY = tileY, AtOnce = true, NoRoomTest = true };
        }

        /// <summary>The level the target takes the player to: its own, or currentLevel for 0.</summary>
        public int LevelFrom(int currentLevel)
        {
            return Level == 0 ? currentLevel : Level;
        }
    }

    /// <summary>
    /// WHAT THE REQUEST AND THE MOVE ASK OF THE GAME'S WORLD (the engine's side of the level travel).
    /// </summary>
    public interface IUWTravelSeat
    {
        /// <summary>find_good_x_and_y over the level the player is on (UWArrivalRules): the strict pass, or the pass that
        /// clears what stands in the way.</summary>
        bool FindArrivalTile(int tileX, int tileY, bool clear, out int foundX, out int foundY);

        /// <summary>arena_player_runs' talk: the first fighter speaks to the player who ran.</summary>
        void TalkAfterRun(UWNpc fighter);

        // ------------------------------------------------- The carrying out's rows

        /// <summary>The world of things of the level in hand (doors, things taken out and put down, damage).</summary>
        IUWWorld? World { get; }

        /// <summary>The lists of the level in hand; another after BuildLevel.</summary>
        UWWorldEdit Edit { get; }

        /// <summary>The trap host of the level in hand, for the second game's leaving triggers; null where there is none.</summary>
        IUWTrapHost? Traps { get; }

        /// <summary>Whether the world has the level (1-based; the second game's world has places without one).</summary>
        bool HasLevel(int level);

        /// <summary>SaveLevel's part of ours: the level in play goes into its data (UWWorldCapture.CaptureLevel).</summary>
        void CaptureLevel();

        /// <summary>GetLevel: the level (1-based) becomes the one in hand, its scene built.</summary>
        void BuildLevel(int level);

        /// <summary>What the player carries, as its chain runs (UWCarriedSlots), and how many objects that is with
        /// contents.</summary>
        IList<UWObject> CarriedChain();

        int CarriedObjectCount();

        /// <summary>The player onto the tile's centre, on its floor.</summary>
        void PlacePlayer(int tileX, int tileY);

        /// <summary>The player turned to a heading (the original's 16 bit circle).</summary>
        void SetHeading(int heading);

        /// <summary>player_setup: put onto the square, not moved there (no enter plates at the arrival).</summary>
        void PlayerSetUp();

        /// <summary>player_setup with how 0: the player near the ceiling over the tile and falling, when that is above
        /// where he stands.</summary>
        void DropFromCeiling(int tileX, int tileY);

        /// <summary>The player at the tile's centre at this height (zpos) when it is above the floor there, then falling
        /// onto what holds him (UWTravelTarget.HasArrivalZPos).</summary>
        void RaisePlayerTo(int tileX, int tileY, int zPos);

        /// <summary>ChangeLevel's Sched_SetAllClocks: the new level catches up on its schedules (the second game's).</summary>
        void CatchUpSchedules();

        /// <summary>The level's load as the music hears it (IUWMusicDirector.LevelChanged).</summary>
        void LevelMusic();

        // ------------------------------------------------- The move's black

        /// <summary>
        /// fadeout3d, the move, fadein3d (new_player_pos with NewPlyFade 3): the view fades out, atBlack runs at full
        /// black, the view fades in, atEnd runs. THE WORLD STANDS MEANWHILE (D44; the original's fades run inside the
        /// one call): the seat holds the clock from the call to the end. False when no black can be shown now (the view
        /// is black already - a night's sleep): nothing is held, the caller moves at once.
        /// </summary>
        bool Black(System.Action atBlack, System.Action atEnd);

        /// <summary>
        /// Another black holds the view and ends by itself - another blink with its action or end waiting, the first
        /// game's window black: a fading move WAITS for its end (UWLevelTravel.RunPending). The second game's night is
        /// not busy: its black takes the move at its middle (UWSessionBlack.Blink). The move is not made at once in the night's
        /// first, still clear frame (the Void would show before the night) and does not wait for the night's end (the camp
        /// would show between the two blacks); as in the original, no picture shows between them.
        /// </summary>
        bool BlackBusy { get; }

        /// <summary>
        /// ChangeLevel's first steps, both games (GAMEWRAP.C): clear_fight_state - a swing or an aimed shot under way ends,
        /// the weapon ready - and the use-on mode with its thing at the pointer ends (GameInputMode 2, CursorObjPtr 0).
        /// </summary>
        void EndFightAndUseOn();
    }

    /// <summary>
    /// THE STEPS OF THE LEVEL TRAVEL WHERE THE GAMES PART: what do_teleport tests and does for the player beyond
    /// the room test both games share - the first game nothing; the second game its refusal asleep in the Void, the
    /// jail's escape and the pits' run (uw2 event/WORLDEV.C:187-219).
    /// </summary>
    public interface IUWTravelVariant
    {
        /// <summary>Whether the request is refused before anything else (UW2: asleep in the Void, out of its world).</summary>
        bool Refuses(UWGameSession session, UWTravelTarget target);

        /// <summary>The request's effects before the room test (UW2: out of the cell is an escape).</summary>
        void BeforeRoomTest(UWGameSession session, UWTravelTarget target);

        /// <summary>The request is accepted, the target's level and square final (UW2: a fighter of the pits who leaves his
        /// quarter of the arena has run).</summary>
        void Accepted(UWGameSession session, UWTravelTarget target, int fromLevel, IUWTravelSeat seat);

        // ------------------------------------------------- The carrying out's rows (E8b, UWLevelTravel.Carry)

        // Both games' carried things give their numbers back and take new ones on every change of level.

        /// <summary>The move begins (UW2: a trap's target with the bit stops the automap on the level left).</summary>
        void Starting(UWGameSession session, UWTravelTarget target, int fromLevel);

        /// <summary>do_level_hacks(from, 1) and what else belongs to leaving, the level left still in hand and its
        /// creatures sent home already (UW1: Tybal's orb gives the mana back; UW2: the level hacks, the automap's level).
        /// Only on a change of level (ChangeLevel).</summary>
        void Leaving(UWGameSession session, int fromLevel, int toLevel, IUWTravelSeat seat);

        /// <summary>do_level_hacks(to, 0)'s part before the arrival's search, the new level in hand (UW2: on level 1 the
        /// player forgets who struck him last, the door on the asked square opens, the Tombs' undead die; then the mana capped
        /// and the schedules caught up, ChangeLevel's last calls). Only on a change
        /// of level; tileX/tileY are the square asked for, before the arrival's search (NewPlayerX/Y).</summary>
        void Built(UWGameSession session, int toLevel, int tileX, int tileY, IUWTravelSeat seat);

        /// <summary>The player stands on his square (UW2: the music, npp_func's pits).
        /// Not reached when the level had no room and the player died.</summary>
        void Arrived(UWGameSession session, int toLevel, bool levelChanged, int tileX, int tileY, IUWTravelSeat seat);
    }

    /// <summary>
    /// The travel facts of a game: the constant answers its rules read, one immutable set per game beside its
    /// IUWTravelVariant, which keeps the behaviour.
    /// </summary>
    public sealed class UWTravelFacts
    {
        public UWTravelFacts(bool nightFades, bool blinkRidesNight)
        {
            NightFades = nightFades;
            BlinkRidesNight = blinkRidesNight;
        }

        /// <summary>The night's black fades out and in (UWSessionBlack.FadeSeconds each), its time between; the first game's is
        /// a hard black.</summary>
        public bool NightFades { get; }

        /// <summary>A blink asked for while the night is black takes the night's black (its action at the night's middle, its
        /// end at the night's end); otherwise the night and a flash make a move wait and refuse a blink. The second game's
        /// (hand test 374).</summary>
        public bool BlinkRidesNight { get; }
    }

    public sealed class UWTravelVariantUw1 : IUWTravelVariant
    {
        /// <summary>Nothing: the first game's teleport has no bits beside its place.</summary>
        public void Starting(UWGameSession session, UWTravelTarget target, int fromLevel)
        {
        }

        /// <summary>Tybal's orb drains the mana in its lair and gives it back on leaving (UWTybalOrbRules); the first
        /// game's do_level_hacks has no more for ours.</summary>
        public void Leaving(UWGameSession session, int fromLevel, int toLevel, IUWTravelSeat seat)
        {
            session.TybalOrbRules.OnLevelChange(session.PlayerState.Vitals, fromLevel - 1, toLevel - 1);
        }

        /// <summary>Nothing: the first game has no arriving hack before the search.</summary>
        public void Built(UWGameSession session, int toLevel, int tileX, int tileY, IUWTravelSeat seat)
        {
        }

        /// <summary>Nothing: the first game's level themes run on, it has no schedules and no pits.</summary>
        public void Arrived(UWGameSession session, int toLevel, bool levelChanged, int tileX, int tileY, IUWTravelSeat seat)
        {
        }

        public bool Refuses(UWGameSession session, UWTravelTarget target)
        {
            return false;
        }

        public void BeforeRoomTest(UWGameSession session, UWTravelTarget target)
        {
        }

        public void Accepted(UWGameSession session, UWTravelTarget target, int fromLevel, IUWTravelSeat seat)
        {
        }

        /// <summary>This game's UWTravelFacts.</summary>
        public static readonly UWTravelFacts Facts = new UWTravelFacts(
            nightFades: false,
            blinkRidesNight: false);
    }

    public sealed class UWTravelVariantUw2 : IUWTravelVariant
    {
        /// <summary>The teleport trap's bit: the automap stops on the level left (UWAutomapStateUw2.StopByTrap).</summary>
        public void Starting(UWGameSession session, UWTravelTarget target, int fromLevel)
        {
            UWPlayerRecordUw2? file = File(session);

            if (!target.AutomapOff || file == null)
                return;

            file.Automap.StopByTrap(fromLevel);
            UWLog.Info("[Session] The teleport trap stops the automap on level " + fromLevel + ".");
        }

        /// <summary>do_level_hacks(from, 1) with the level still in hand (UWLevelHacksUw2.Leaving, G6 part 5), then the
        /// automap's change of level.</summary>
        public void Leaving(UWGameSession session, int fromLevel, int toLevel, IUWTravelSeat seat)
        {
            UWPlayerRecordUw2? file = File(session);

            if (file == null)
                return;

            session.LevelHacksUw2.Leaving(fromLevel, file, seat.World?.Objects, seat.Traps);
            file.Automap.ChangeLevel(fromLevel, toLevel);
        }

        /// <summary>do_level_hacks(to, 0) inside ChangeLevel, before new_player_pos's search: on level 1 the player object
        /// forgets who struck him last, and UWLevelHacksUw2.Arriving - the door on the ASKED square opens
        /// (gruesome_door_hack on NewPlayerX/Y), the Tombs' undead die. The door is looked for on the asked square, not on
        /// the square the search FOUND: a shut door would take its square's room and the player would stand beside it
        /// (examples: level 2 teleport #1010 to 37/40, level 3 teleport #1012 to 15/53).
        /// Then ChangeLevel's last two calls, both still before the search and the player's move:
        /// restore_mana(ThePlayer, 0) caps the mana at its maximum (UWPlayerVitals.CapManaOnLevelChange), and
        /// Sched_SetAllClocks(1) lets the new level catch up on its schedules (CatchUpSchedules). It runs before the search,
        /// so a creature a schedule moved onto the asked square takes its room.</summary>
        public void Built(UWGameSession session, int toLevel, int tileX, int tileY, IUWTravelSeat seat)
        {
            UWPlayerRecordUw2? file = File(session);

            if (file != null)
            {
                if (toLevel == 1)
                    file.SetPlayerLastHit(0);

                session.LevelHacksUw2.Arriving(toLevel, tileX, tileY, file, seat.World);
            }

            session.PlayerState.Vitals?.CapManaOnLevelChange();
            seat.CatchUpSchedules();
        }

        /// <summary>The level's walking theme (GAMEWRAP.C:457, set_random_walking_music(-2); UW2 plan phase 5 part A), and
        /// new_player_pos's npp_func: set_me_inarena after a challenge or a fight's set-up (G6 part 4). The schedules
        /// moved to Built.</summary>
        public void Arrived(UWGameSession session, int toLevel, bool levelChanged, int tileX, int tileY, IUWTravelSeat seat)
        {
            UWPlayerRecordUw2? file = File(session);

            if (levelChanged)
                seat.LevelMusic();

            if (file != null && session.ArenaRulesUw2.Arrive(file))
                UWLog.Info("[Session] In the pits.");
        }

        /// <summary>do_teleport: asleep in the Void, no teleport leads out of its world (G6, the Void).</summary>
        public bool Refuses(UWGameSession session, UWTravelTarget target)
        {
            UWPlayerRecordUw2? file = File(session);

            if (file == null || !file.Void.TeleportRefused(target.Level))
                return false;

            UWLog.Info("[Session] Asleep in the Void: the teleport to level " + target.Level + " does not go.");

            return true;
        }

        /// <summary>do_teleport's jail test (G6 part 3): out of the cell by a teleport is an escape (quest 112 off, 124
        /// on).</summary>
        public void BeforeRoomTest(UWGameSession session, UWTravelTarget target)
        {
            UWPlayerRecordUw2? file = File(session);

            if (file != null && session.DeathRulesUw2.CheckEscape(file, target.Level, target.TileX, target.TileY))
                UWLog.Info("[Session] Out of the jail by a teleport: escaped (quest 124).");
        }

        /// <summary>do_teleport's pits test (G6 part 4): in a fight, a teleport to another level, out of the arena or into
        /// another of its quarters is running away (arena_player_runs).</summary>
        public void Accepted(UWGameSession session, UWTravelTarget target, int fromLevel, IUWTravelSeat seat)
        {
            UWPlayerRecordUw2? file = File(session);
            UWPlayerMotion? motion = session.PlayerState.Motion;

            if (file == null || motion == null || !file.IsInPits)
                return;

            UWTilePos from = UWSessionAvatar.FeetSpotOf(motion).Tile;

            if (!session.ArenaRulesUw2.TeleportRuns(file, target.Level, fromLevel, target.TileX, target.TileY, from.X, from.Y))
                return;

            session.ArenaRulesUw2.PlayerRuns(file, session.World.CurrentLevel, npc =>
            {
                if (npc != null)
                    seat.TalkAfterRun(npc);
            });
            UWLog.Info("[Session] Out of the pit fight by a teleport: running away.");
        }

        private UWPlayerRecordUw2? File(UWGameSession session)
        {
            return session.PlayerState.Record.FileUw2;
        }

        /// <summary>This game's UWTravelFacts.</summary>
        public static readonly UWTravelFacts Facts = new UWTravelFacts(
            nightFades: true,
            blinkRidesNight: true);
    }
}
