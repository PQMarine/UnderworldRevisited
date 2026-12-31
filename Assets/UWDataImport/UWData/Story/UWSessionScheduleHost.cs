#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S SCHEDULES' HOST ON THE SESSION: what UWScheduleRulesUw2 asks of the game (IUWScheduleHost) answered
    /// from the session. Made by the session's schedules (UWSessionSchedulesUw2).
    /// </summary>
    public sealed class UWSessionScheduleHost : IUWScheduleHost
    {
        private readonly UWGameSession _session;

        private readonly UWObject? _talkingTo;

        private IUWTrapHost? _traps;

        /// <summary>talkingTo: the partner of the conversation that just ended, whom a kill row spares; null for none.</summary>
        internal UWSessionScheduleHost(UWGameSession session, UWObject? talkingTo)
        {
            _session = session;
            _talkingTo = talkingTo;
        }

        // ------------------------------------------------- IUWScheduleHost

        public UWPlayerRecordUw2? Record => _session.PlayerState.Record.FileUw2;

        public int LevelNumber => _session.World.LevelIndex + 1;

        public IUWWorld? World => _session.World.LevelWorld;

        private IUWWorld BuiltWorld => World ?? throw new InvalidOperationException("The schedules run in a built level.");

        public IUWTrapHost? Traps => _traps ?? (_traps = _session.World.Traps.ForSchedules());

        public UWObjectClassProperties? Properties => _session.World.Data != null ? _session.World.Data.GameData.ObjectClassProperties : null;

        public UWObject? TalkingTo => _talkingTo;

        public int PlayerX8
        {
            get
            {
                UWSpot spot = BuiltWorld.Player.FeetSpot;

                return (spot.Tile.X << 3) + spot.FineX;
            }
        }

        public int PlayerY8
        {
            get
            {
                UWSpot spot = BuiltWorld.Player.FeetSpot;

                return (spot.Tile.Y << 3) + spot.FineY;
            }
        }

        public int PlayerFacingEighth => (UWHeadings.DegreesToHeadingByte(BuiltWorld.Player.ViewYawDegrees) >> 5) & 7;
    }
}
