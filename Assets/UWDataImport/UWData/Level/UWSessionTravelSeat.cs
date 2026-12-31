#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE TRAVEL'S SEAT ON THE SESSION: what the request and the move ask of the game's world (IUWTravelSeat) from the
    /// session alone - the level's world, its edit and the schedules' trap host, the capture and the build (UWLevelBuild),
    /// the carried chain, the player's place, heading, setup, ceiling drop and raise (UWSessionStart's placement and the
    /// motion's fall), the schedules' catch-up, the black with the clock held, the arrival search (UWArrivalRules over the
    /// placement's arrival core) and the talk after the arena run; the pictures and the music through the port
    /// (IUWLevelPort).
    /// </summary>
    public sealed class UWSessionTravelSeat : IUWTravelSeat
    {
        private readonly UWGameSession _session;

        /// <summary>player_setup's ceiling for a falling arrival: 1000 in fine z, 125 in zpos.</summary>
        private const int TeleportCeilingZPos = 1000 >> 3;

        /// <summary>zpos to the motion's fine z (zpos * 8, player_setup's units).</summary>
        private const int ZPosToFineShift = 3;

        public UWSessionTravelSeat(UWGameSession session)
        {
            _session = session;
        }

        private UWSessionWorld SessionWorld => _session.World;

        /// <summary>The front end's port, null without one.</summary>
        private IUWLevelPort? Port => _session.Ports.Level;

        private DataImport? Data => SessionWorld.Data;

        // ------------------------------------------------- The arrival

        /// <summary>find_good_x_and_y over the current level (UWArrivalRules): clear is the second pass, which removes
        /// from every tile it tries what UWArrivalRules.IsClearedForArrival names.</summary>
        public bool FindArrivalTile(int tileX, int tileY, bool clear, out int foundX, out int foundY)
        {
            foundX = tileX;
            foundY = tileY;

            UWLevel? level = SessionWorld.CurrentLevel;
            UWWorldPlacement? placement = level != null ? SessionWorld.Placement : null;
            UWMotionCore? arrivalCore = placement != null ? placement.ArrivalCore : null;
            UWCommonObjectProperties? properties = Data != null ? Data.GameData.CommonObjectProperties : null;

            if (level == null || arrivalCore == null)
                return false;

            Action<int, int>? clearTile = null;

            if (clear)
            {
                clearTile = (x, y) =>
                {
                    UWTile? tile = level.GetTile(x, y);

                    if (tile == null)
                        return;

                    foreach (UWObject obj in new List<UWObject>(tile.ObjectsInTile))
                    {
                        if (UWArrivalRules.IsClearedForArrival(obj, properties))
                            SessionWorld.OwnWorld.Objects.Remove(obj);
                    }
                };
            }

            return UWArrivalRules.FindGoodXAndY(tileX, tileY,
                (x, y) =>
                {
                    UWTile? tile = level.GetTile(x, y);

                    return tile != null ? tile.TileType : UWTile.TileTypeEnum.solid;
                },
                (x, y) => UWArrivalRules.AdventurerFits(arrivalCore, level.GetTile(x, y), x, y),
                clearTile, out foundX, out foundY);
        }

        /// <summary>arena_player_runs' talk, through the schedules' trap host (the second game's).</summary>
        public void TalkAfterRun(UWNpc fighter)
        {
            IUWTrapHost? host = Traps;

            if (fighter != null && host != null)
                host.TalkTo(fighter);
        }

        // ------------------------------------------------- The carrying out's rows

        public IUWWorld? World => SessionWorld.LevelWorld;

        public UWWorldEdit Edit => SessionWorld.Edit;

        public IUWTrapHost? Traps
        {
            get
            {
                IUWScheduleHost? host = _session.SchedulesUw2.Host();

                return host != null ? host.Traps : null;
            }
        }

        public bool HasLevel(int level)
        {
            System.Collections.Generic.List<UWLevel?>? levels = Data?.Session.World.Levels;

            return levels != null && level >= 1 && level <= levels.Count && levels[level - 1] != null;
        }

        /// <summary>The level in play into its data before it is left (UWWorldCapture.CaptureLevel).</summary>
        public void CaptureLevel()
        {
            if (SessionWorld.CurrentLevel != null)
                _session.WorldCapture.CaptureLevel(SessionWorld.Queries);
        }

        /// <summary>The level (1-based) built, then the picture's refresh.</summary>
        public void BuildLevel(int level)
        {
            _session.LevelBuild.Build(Data, level - 1);
            Port?.LevelBuilt();
        }

        public IList<UWObject> CarriedChain()
        {
            UWInventoryModel? model = _session.PlayerState.Inventory;

            return model != null ? model.CarriedRoots() : new List<UWObject>();
        }

        public int CarriedObjectCount() => SessionWorld.CarriedObjectCount();

        /// <summary>The tile's centre, as player_setup puts him, also on a tile with a trigger to a teleport (no teleport of the
        /// original data lands on such a tile).</summary>
        public void PlacePlayer(int tileX, int tileY)
        {
            _session.Start.PlaceAtTile(tileX, tileY);
            Port?.PlayerMoved();
        }

        public void SetHeading(int heading)
        {
            _session.Start.Face(heading);
            Port?.PlayerMoved();
        }

        /// <summary>player_setup (UWMobileWorld.PlayerSetUp). The first game follows no plates, there the word waits unread.</summary>
        public void PlayerSetUp()
        {
            UWSessionMotion? motion = SessionWorld.Motion;

            if (motion != null)
                motion.Mobile.PlayerSetUp();
        }

        /// <summary>player_setup with how 0: near the ceiling, 1000 less the player's height in fine z (zpos * 8), when that
        /// is above where he stands.</summary>
        public void DropFromCeiling(int tileX, int tileY)
        {
            if (Data == null
                || !Data.GameData.CommonObjectProperties.TryGet(UWObjectIds.LastCreature, out UWCommonObjectProperties.Entry playerProperties))
                return;

            RaiseAndFall(tileX, tileY, TeleportCeilingZPos - playerProperties.Height);
        }

        /// <summary>The Void's return to a bridge (UWTravelTarget.HasArrivalZPos): at the tile's centre at that height when
        /// it is above the floor there, then falling onto what holds him.</summary>
        public void RaisePlayerTo(int tileX, int tileY, int zPos)
        {
            RaiseAndFall(tileX, tileY, zPos);
        }

        /// <summary>The ceiling drop's and the Void raise's one way: the core puts him at the tile's centre at that
        /// zpos when it is above the floor there, then he falls.</summary>
        private void RaiseAndFall(int tileX, int tileY, int zPos)
        {
            int x = (Clamp(tileX, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;
            int y = (Clamp(tileY, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;
            int high = zPos << ZPosToFineShift;

            if (high <= _session.Start.FloorFineZ(x, y))
                return;

            _session.Start.Place(x, y, high);

            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (motion != null)
                motion.StartFall();

            Port?.PlayerMoved();
        }

        /// <summary>ChangeLevel's Sched_SetAllClocks (the second game's).</summary>
        public void CatchUpSchedules()
        {
            _session.SchedulesUw2.RunAll();
        }

        public void LevelMusic()
        {
            Port?.LevelMusic();
        }

        /// <summary>
        /// The move's black: the view black's blink (UWSessionBlack, one for both games) with the clock held
        /// from the fade's start to its end (UWClockHolds.TravelHold). False when the view is black already: nothing
        /// held.
        /// </summary>
        public bool Black(Action atBlack, Action atEnd)
        {
            Action end = () =>
            {
                _session.Program.ClockHolds.Release(UWClockHolds.TravelHold);
                atEnd.Invoke();
            };

            bool shown = _session.Black.Blink(atBlack, end);

            if (shown)
                _session.Program.ClockHolds.Hold(UWClockHolds.TravelHold);

            return shown;
        }

        /// <summary>Another blink holds the view's black - the move waits (UWSessionBlack.IsBusy).</summary>
        public bool BlackBusy => _session.Black.IsBusy;

        /// <summary>ChangeLevel's clear_fight_state, one for both games, and the use-on mode's end.</summary>
        public void EndFightAndUseOn()
        {
            _session.Attack.Clear();
            Port?.EndUseOn();
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
