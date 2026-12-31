#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE DOORS' HOST ON THE SESSION: the session's level, the door's trap and open trigger set off through the game's SetOff with the
    /// trap hosts of the scene's world seat (none without a picture: then nothing goes off), the motion's closed-door test.
    /// </summary>
    public sealed class UWSessionDoorHost : IUWDoorHost
    {
        private readonly UWGameSession _session;

        public UWSessionDoorHost(UWGameSession session)
        {
            _session = session;
        }

        public UWLevel? Level => _session.World.CurrentLevel;

        public UWGameSession Session => _session;

        public void CheckDoorTrap(UWObject door, int mode, UWTrapRules.Setter setter)
        {
            SetOff(UWTrapVariantUw2.KindOfDoorMode(mode), door, setter);
        }

        public void FireOpenTrigger(UWObject door, UWTrapRules.Setter opener)
        {
            SetOff(UWTriggerKind.Open, door, opener);
        }

        public bool ClosedDoorBlocked(UWObject door)
        {
            UWSessionMotion? motion = _session.World.Motion;

            return motion != null && motion.Mobile.ClosedDoorBlocked(door);
        }

        /// <summary>The one entry of a trigger set off (IUWTrapVariant.SetOff), through the seat's trap hosts.</summary>
        private void SetOff(UWTriggerKind kind, UWObject door, UWTrapRules.Setter setter)
        {
            IUWTrapHosts? hosts = _session.World.Traps.Hosts;

            if (hosts != null)
                _session.Game.Traps.SetOff(_session, kind, door, -1, -1, setter, 0, hosts);
        }
    }
}
