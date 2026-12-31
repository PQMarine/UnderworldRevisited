#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>Where the eye stands and looks: its tile and its yaw (16 bits, 0 = +y, 0x4000 = +x).</summary>
    public readonly struct UWSightEye
    {
        public readonly UWTilePos Tile;

        public readonly int Yaw;

        public UWSightEye(UWTilePos tile, int yaw)
        {
            Tile = tile;
            Yaw = yaw;
        }
    }

    /// <summary>
    /// THE SIGHT BAND: what the light's render band draws can be looked at and
    /// addressed, nothing beyond it - the rows ahead of the eye in its quadrant against the viewing distance of the
    /// player's light (SHADES.DAT). Measured on the session: the eye is the motion's tile and camera yaw; a view that
    /// roams away from the body (the roaming sight) hands its own eye.
    ///
    /// In the original, standing on tile 34/15 of level 2 at fine position 1 and looking east at
    /// the wall of the solid tile 38, whose face is drawn on tile 37 and therefore lies three rows ahead, it reads "You see
    /// a rough hewn wall."; one hair further west the player stands on tile 33, the face is the fourth row and the answer is
    /// "You see nothing.". Carrying no light that is light level 0, viewing distance 3 - and with the Taper of Sacrifice
    /// (brightness 3, viewing distance 4) it is exactly one tile more.
    /// </summary>
    public sealed class UWSightBand
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.SightBand).</summary>
        public UWSightBand(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The session's eye: the motion's tile and its camera yaw.</summary>
        public UWSightEye Eye
        {
            get
            {
                UWPlayerMotion? motion = _session.PlayerState.Motion;

                if (motion == null)
                    return new UWSightEye(UWSpot.Nowhere.Tile, 0);

                return new UWSightEye(new UWTilePos(motion.Params.X >> 8, motion.Params.Y >> 8), motion.CameraYaw);
            }
        }

        /// <summary>The rows the light reaches (the shade of the player's light rule level), the render band's full depth
        /// without one.</summary>
        public int ViewingDistance
        {
            get
            {
                UWPlayerLight light = _session.PlayerState.Light;
                UWShades? shades = _session.Data != null ? _session.Data.Shades : null;

                return shades != null && shades.TryGet(light.RuleLevel, out UWShades.Entry shade)
                    ? shade.ViewingDistance : UWExplorationRules.RenderBandMaxDepth;
            }
        }

        /// <summary>The quadrant the yaw looks into: 0 +y, 1 +x, 2 -y, 3 -x (the nearest of the four).</summary>
        public static int QuadrantOf(int yaw)
        {
            return (((yaw & 0xFFFF) + 0x2000) >> 14) & 3;
        }

        /// <summary>Whether target's tile lies within viewingDistance rows ahead of the eye in its quadrant.</summary>
        public static bool Reaches(UWSightEye eye, UWTilePos target, int viewingDistance)
        {
            UWTilePos forward = UWExplorationRules.ForwardOfQuadrant(QuadrantOf(eye.Yaw));
            int row = ((target.X - eye.Tile.X) * forward.X) + ((target.Y - eye.Tile.Y) * forward.Y);

            return row <= viewingDistance;
        }

        /// <summary>The same from the session's eye and light.</summary>
        public bool Reaches(UWTilePos target)
        {
            return Reaches(Eye, target, ViewingDistance);
        }
    }
}
