#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER AS THE RULES SEE HIM, FROM THE SESSION: IUWPlayerAvatar
    /// answered from the session's player (UWSessionPlayer) - the motion core's place, heading and state, the vitals,
    /// the worn status, the inventory - and the level the player is on, with no scene.
    ///
    /// WHY: a rule that needs the player must not need a scene, so that a headless run (the
    /// self-check, a replay, the trace) has a player. The place and the heading are the core's: the rules see the core's
    /// eye, as the original's rules take the player object's x, y and heading and the view is the picture's. Where there is
    /// no motion core (noclip, a view before the world) this avatar has no body.
    ///
    /// IUWWorld.Player hands this out.
    ///
    /// WHAT IS STILL THE SCENE'S: leaving the combat mode (the drawn weapon belongs to the interface), handed in as
    /// an action.
    /// </summary>
    public sealed class UWSessionAvatar : IUWPlayerAvatar
    {
        private readonly UWGameSession _session;

        private readonly Action _leaveCombatMode;

        /// <param name="session">The session whose player this is.</param>
        /// <param name="leaveCombatMode">What ends the combat mode in the game around (null: nothing to end).</param>
        public UWSessionAvatar(UWGameSession session, Action leaveCombatMode)
        {
            _session = session;
            _leaveCombatMode = leaveCombatMode;
        }

        public UWGameSession Session => _session;

        private UWSessionPlayer Player => _session.PlayerState;

        private UWPlayerMotion? Motion => _session.PlayerState.Motion;

        /// <summary>A body is a motion core: the session's player has one from the first frame of a world on.</summary>
        public bool HasBody => Motion != null;

        /// <summary>The core's tile and eighth cell at a zpos: the original's x &gt;&gt; 8 and (x &gt;&gt; 5) &amp; 7 of
        /// the player object's place.</summary>
        private static UWSpot Spot(UWPlayerMotion motion, int zPos)
        {
            return new UWSpot(new UWTilePos(motion.TileX, motion.TileY), (motion.Params.X >> 5) & 7, (motion.Params.Y >> 5) & 7, zPos);
        }

        /// <summary>A fine coordinate of the core with its fraction on a horizontal axis of the world's units
        /// (UWUnits' scale, the half tile of the axes, no rounding).</summary>
        private static float WorldAxis(float fine)
        {
            return (fine * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
        }

        /// <summary>The zpos of the floor under the core's place, clamped to 0..127: the tile's floor, on a slope
        /// its height at the point (UWTileQueries.FloorHeightAt); 0 without a level or outside it.</summary>
        private int FloorZPos(UWPlayerMotion motion)
        {
            UWLevel? level = _session.World.CurrentLevel;

            if (level == null)
                return 0;

            UWTile? tile = level.GetTile(motion.TileX, motion.TileY);

            if (tile == null)
                return 0;

            float floor = UWTileQueries.FloorHeightAt(tile, WorldAxis(motion.FineX), WorldAxis(motion.FineY), motion.TileX, motion.TileY);

            return UWMath.Clamp(UWUnits.WorldToZPos(floor), 0, 127);
        }

        public UWSpot FloorSpot
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                return motion != null ? Spot(motion, FloorZPos(motion)) : UWSpot.Nowhere;
            }
        }

        public UWSpot FeetSpot
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                return motion != null ? FeetSpotOf(motion) : UWSpot.Nowhere;
            }
        }

        /// <summary>A motion core's feet as a spot: its tile, its eighth cell and its feet's zpos - what the reach
        /// measures from (UWPlayerReach).</summary>
        public static UWSpot FeetSpotOf(UWPlayerMotion motion)
        {
            return Spot(motion, motion.FeetZPos);
        }

        public void GetEyePosition(out float x, out float z)
        {
            UWPlayerMotion? motion = Motion;

            x = motion != null ? WorldAxis(motion.FineX) : 0f;
            z = motion != null ? WorldAxis(motion.FineY) : 0f;
        }

        public float ViewYawDegrees
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                return motion != null ? UWUnits.AngleToDegrees(motion.CameraYaw) : 0f;
            }
        }

        public bool IsSwimming
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                return motion != null && motion.CurrentState == UWPlayerMotion.State.Swimming;
            }
        }

        public bool IsOnLava
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                return motion != null && motion.CurrentState == UWPlayerMotion.State.Lava;
            }
        }

        /// <summary>Not airborne, not hovering by Levitate or Fly, and not in water - lava is ground
        /// (UWPlayerMovement.IsWalkingOnGround, which the Unity avatar asks). True without a motion.</summary>
        public bool IsOnGround
        {
            get
            {
                UWPlayerMotion? motion = Motion;

                if (motion == null)
                    return true;

                bool hovering = motion.CurrentState == UWPlayerMotion.State.Levitating || motion.CurrentState == UWPlayerMotion.State.Flying;

                return !motion.IsAirborne && !hovering && !motion.IsInWater;
            }
        }

        public UWInventoryModel? Inventory => Player.Inventory;

        public UWPlayerVitals? Vitals => Player.Vitals;

        public void LeaveCombatMode()
        {
            if (_leaveCombatMode != null)
                _leaveCombatMode();
        }

        public int DamageTypeProof
        {
            get
            {
                UWArmourProtection.Status? status = Player.Status;

                return status != null ? status.DamageTypeProof : 0;
            }
        }

        public void BounceUp(int intensity)
        {
            UWPlayerMotion? motion = Motion;

            if (intensity > 0 && motion != null)
                motion.Bounce(intensity);
        }

        public bool Jump(int force, bool stop, int minimum)
        {
            UWPlayerMotion? motion = Motion;

            return motion != null && motion.Jump(force, stop, minimum);
        }

        public void FollowFloor(int oldZPos, int newZPos, bool setHeight)
        {
            UWPlayerMotion? motion = Motion;

            if (motion != null)
                motion.FollowFloor(oldZPos, newZPos, setHeight);
        }
    }
}
