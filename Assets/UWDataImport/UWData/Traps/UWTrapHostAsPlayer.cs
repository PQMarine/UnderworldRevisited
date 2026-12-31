#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// A firing's host with the PLAYER as the one who set it off, whoever moved: check_pplate sets a plate off
    /// with UseTrigger(ThePlayer, ...) whether the player, a creature or a thing pressed it. Everything else is the host's.
    /// </summary>
    public sealed class UWTrapHostAsPlayer : IUWTrapHost
    {
        private readonly IUWTrapHost _inner;

        private readonly UWTrapFiring _firing;

        public UWTrapHostAsPlayer(IUWTrapHost inner)
            : this(inner, UWTrapFiring.ByPlayer)
        {
        }

        /// <summary>With another setter: nobody (a thing's firing, ByThing) for the hacks that act as by no one -
        /// switch_flip_hack's checkTrap(0L, ...).</summary>
        public UWTrapHostAsPlayer(IUWTrapHost inner, UWTrapFiring firing)
        {
            _inner = inner;
            _firing = firing;
        }

        /// <summary>The square of the plate whose firing this is (check_pplate's TriggerChainTileData), which the q*bert
        /// hack reads; null for other firings.</summary>
        public UWTile? PlateTile { get; set; }

        public IUWWorld World => _inner.World;

        public UWTrapFiring Firing => _firing;

        public bool AlwaysFireCreateObjectTraps => _inner.AlwaysFireCreateObjectTraps;

        public void WallControlMoved(UWObject control) => _inner.WallControlMoved(control);

        public void RebuildGeometry() => _inner.RebuildGeometry();

        public void OnObjectHeightChanged(UWObject obj, int oldZPos) => _inner.OnObjectHeightChanged(obj, oldZPos);

        public void SpawnPendingObjectsInTile(int tileX, int tileY) => _inner.SpawnPendingObjectsInTile(tileX, tileY);

        // The player is struck as the one who set it off: the creature or thing that pressed the plate is not.
        public void StrikeTriggeringThing(int damage)
        {
        }

        public bool LaunchMissile(UWObject from, UWTrapLaunch launch) => _inner.LaunchMissile(from, launch);

        public bool CastOnPlayer(int majorClass, int minorClass) => _inner.CastOnPlayer(majorClass, minorClass);

        public bool ShowVision(UWObject trap, int tileX, int tileY, System.Action ended)
            => _inner.ShowVision(trap, tileX, tileY, ended);

        public void SleepByTrap(bool bedroll, bool bed) => _inner.SleepByTrap(bedroll, bed);

        public IUWScheduleHost? Schedules => _inner.Schedules;

        public bool BeginConversation(int slot) => _inner.BeginConversation(slot);

        public bool TalkTo(UWObject npcData) => _inner.TalkTo(npcData);

        public void FlagEndGame(int mode) => _inner.FlagEndGame(mode);
    }
}
