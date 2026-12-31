#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PORT OF THE LEVEL: the pictures of its build, called at the build's points where picture work is done
    /// (UWLevelBuild), and of a level change after it - the picture's refresh, the player drawn in his place, the music, the
    /// use-on mode's end (UWSessionTravelSeat). Without a port the level is built and entered all the same.
    /// </summary>
    public interface IUWLevelPort
    {
        /// <summary>The level is entered: the old level's pictures go.</summary>
        void Entered();

        /// <summary>The level's creatures, bodies and doors are made: the geometry and the pictures, bound to what the core made.</summary>
        void Draw();

        /// <summary>A level change's build is done: the render path's refresh (its material swap remembers the level number).</summary>
        void LevelBuilt();

        /// <summary>The body drawn where the session's motion stands and faces, after a placement or a turn.</summary>
        void PlayerMoved();

        /// <summary>The level's load as the music hears it (IUWMusicDirector.LevelChanged).</summary>
        void LevelMusic();

        /// <summary>The world's first walking theme as the night begins and a walking theme by chance on waking (the second
        /// game's, UWSleepFacts.WakingWalkingThemes).</summary>
        void NightMusic();

        /// <summary>The use-on mode's end where one waits (UWPlayerUseOn).</summary>
        void EndUseOn();
    }

    /// <summary>
    /// THE LEVEL BUILD: the original's full refresh of a level (editchng(0x7FFE): the
    /// game's start, ChangeLevel) on the session - the victory check flagged, the creatures' alarm reset, the level entered,
    /// the motion cores made, the flights of the level left forgotten, the automap ensured, the doors in mid-motion
    /// finished, the maze navigation followed, the level built (the player's motion, the creatures in the build's walk, the
    /// bodies, the doors), the pictures drawn, the level cleared after Armageddon (the record's bit, both games), the level's
    /// flights resumed.
    /// </summary>
    public sealed class UWLevelBuild
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.LevelBuild).</summary>
        public UWLevelBuild(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The level index (zero-based) of the session's data built; false when there is no such level.</summary>
        public bool Build(DataImport? data, int index)
        {
            List<UWLevel?>? levels = data?.Session.World.Levels;

            if (data == null || levels == null || index < 0 || index >= levels.Count)
                return false;

            UWLevel? level = levels[index];

            if (level == null)
                return false;

            UWSessionWorld world = _session.World;
            IUWLevelPort? port = _session.Ports.Level;

            // A world's build is the original's full refresh: the victory check runs at the next frame's start.
            _session.FlagVictoryCheck();
            _session.ResetCritterServices();

            // The carried objects take their numbers from this level (UWCarriedSlots); the world's edit, placement and core
            // world are made from the level with the data.
            world.EnterLevel(index, level, data);
            port?.Entered();

            // The flights of the level left stay in its data (UWLevel.InFlight) and are not stepped any more.
            UWSessionMotion motion = world.MakeMotion(data);

            motion.ForgetFlights();

            // Entering means: the level has an automap (UWLevel.EnsureAutomap).
            level.EnsureAutomap();

            // A door the level data holds in the middle of its motion ends as the original's first animation step ends it (the
            // second game's Academy, level 41, ships a closing portcullis so).
            level.FinishMovingDoors();

            // Before the bodies, which take the bit from their things.
            _session.QuestThingGuard.ProtectIn(level);

            // Before the pictures, so that the recoloured tiles are drawn right away.
            world.FollowMazeNavigation();

            // THE LEVEL IS THE CORE'S: the build is a fact of the session's world, and the creatures, the things' bodies
            // and the doors are made from the level data before any picture.
            world.IsLevelBuilt = true;
            MakePlayerMotion(data, motion);
            world.Actors.BuildFrom(level, data.GameData.ObjectClassProperties, data.GameData.CommonObjectProperties,
                data.GameData.Profile.Game, world.Creatures, _session);
            world.Bodies.MakeAllFor(level, data.GameData.CommonObjectProperties);
            world.Doors.BuildFrom(level, world.Bodies, world.DoorHost);

            port?.Draw();

            // After Armageddon every level is empty, even one never entered: cleared after the build, when the tile lists are
            // complete. The record's bit in both games.
            if (_session.PlayerState.Record.File?.IsArmageddon == true)
                WipeLevel();

            // The things in flight of the level data fly on - a save's, or the ones left in the air.
            motion.Missiles.ResumeFlights(level);

            return true;
        }

        /// <summary>
        /// The level before or after the one in play built, for the debug keys' look around: the level left is captured and
        /// the player stays where he is. The second game's world has places without a level: on in the same direction to the
        /// next that has one, around the end. False when there is no level.
        /// </summary>
        public bool BuildNext(DataImport? data, int direction)
        {
            UWSessionWorld world = _session.World;
            List<UWLevel?>? levels = world.Levels;

            if (data == null || levels == null || levels.Count == 0 || world.CurrentLevel == null)
                return false;

            int from = world.LevelIndex;
            int count = levels.Count;
            int step = direction < 0 ? -1 : 1;
            int index = from;

            do
                index = (index + step + count) % count;
            while (levels[index] == null && index != from);

            _session.WorldCapture.CaptureLevel(world.Queries);
            _session.PlayerState.Record.FileUw2?.Automap.ChangeLevel(from + 1, index + 1);

            return Build(data, index);
        }

        /// <summary>Everything of the level gone (Armageddon): the flights end, the tile lists and their slots are emptied
        /// (UWWorldEdit.WipeAll); the pictures follow the edit's LevelCleared.</summary>
        public void WipeLevel()
        {
            UWSessionMotion? motion = _session.World.Motion;

            if (motion != null)
                motion.EndAllFlights();

            UWWorldEdit edit = _session.World.Edit;

            if (edit != null)
                edit.WipeAll();
        }

        /// <summary>
        /// THE PLAYER'S MOTION BY THE BUILD: the session's player gets its motion on the level's motion world (a level
        /// change on the same world keeps it), with the walk through peaceful people (UWCreaturePass) and the second game's
        /// floor terrain words for the ice and the currents (UWPlayerMotion.TerrainWordAt).
        /// </summary>
        private void MakePlayerMotion(DataImport data, UWSessionMotion motion)
        {
            UWSessionPlayer player = _session.PlayerState;

            if (!player.MakeMotion(motion, data.GameData.CommonObjectProperties))
                return;

            UWPlayerMotion? playerMotion = player.Motion;

            if (playerMotion == null)
                return;

            playerMotion.PassesThrough = motion.PassesThrough;

            UWTerrainUw2? uw2 = data.GameData.Terrain.Uw2;

            if (uw2 != null)
            {
                UWSessionWorld world = _session.World;

                playerMotion.TerrainWordAt = (x, y) =>
                {
                    UWTile? tile = world.CurrentLevel != null ? world.CurrentLevel.GetTile(x, y) : null;

                    return tile != null ? uw2.Word(tile.TextureFloor) : 0;
                };
            }
        }
    }
}
