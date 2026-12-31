#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SAVE ON THE SESSION: the place from the player's motion, the world's runtime state captured into the level data
    /// (UWWorldCapture), then the game's writer (IUWSaveVariant) - the first game's PLAYER.DAT with the moment of the vitals,
    /// the inventory and the scene's parts (UWSavegameStore), the second game's record with its vitals and inventory
    /// (UWSaveCodec). The sound
    /// and music switches belong to the save in the original: the caller hands its options in. Null when it went well, else
    /// what failed.
    /// </summary>
    public sealed class UWSessionSave
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.Save).</summary>
        public UWSessionSave(UWGameSession session)
        {
            _session = session;
        }

        public const string NoGameMessage = "No game to save.";

        public const string NoLevelMessage = "No level loaded.";

        public string? Write(string target, string description, bool soundEnabled, bool musicEnabled)
        {
            return Write(target, description, soundEnabled, musicEnabled, out _);
        }

        /// <summary>The save; movedModernSpot: the modern place was moved to the nearest one the original accepts (for the
        /// caller's log).</summary>
        public string? Write(string target, string description, bool soundEnabled, bool musicEnabled,
            out bool movedModernSpot)
        {
            movedModernSpot = false;

            UWSessionWorld world = _session.World;
            DataImport? data = world.Data;

            if (world.CurrentLevel == null || data == null)
                return NoLevelMessage;

            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (motion == null)
                return NoGameMessage;

            int x = motion.Params.X;
            int y = motion.Params.Y;
            int z = motion.Params.Z;

            // MODERN'S PLACE AS THE ORIGINAL ACCEPTS IT: the round body may stand where the original's
            // square box reaches into rock, and the original would load the player stuck there (UWPlayerMotion.OriginalSpot).
            // Only the file gets the nearest such place; the player stays.
            if (motion.Modern && motion.OriginalSpot(out int spotX, out int spotY, out int spotZ)
                && (spotX != (x & 0xFFFF) || spotY != (y & 0xFFFF)))
            {
                movedModernSpot = true;
                x = spotX;
                y = spotY;
                z = spotZ;
            }

            int level = world.LevelIndex;
            int heading = motion.CameraYaw;
            IUWSaveVariant save = data.GameData.Profile.Save;
            string? refusal = save.Refusal(target);

            if (refusal != null)
                return refusal;

            // Creatures, doors, locks and switches have their runtime state outside the data - put them into it first.
            _session.WorldCapture.CaptureLevel(world.Queries);

            return save.Write(_session, data, target, new UWSaveSpot(level, x, y, z, heading), soundEnabled, musicEnabled,
                description);
        }
    }
}
