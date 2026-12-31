#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GAME'S START ON THE SESSION: after the session began, the level the save names built (UWLevelBuild), the save's kin
    /// alarm back, the player on the saved spot over the floor with the saved heading, the carried things arrived in the
    /// level, and the player's vitals and inventory made. The scene's start calls it by the game (IUWSaveVariant.Start), then
    /// the front end makes its components and draws what it made. Every placement here is the motion core's in the original's units.
    /// </summary>
    public sealed class UWSessionStart
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.Start).</summary>
        public UWSessionStart(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// THE FIRST GAME'S START: the level the record names, a save's or a new character's (the first), and his spot on it; a
        /// save whose record cannot be read or names no level begins where a new game does. The level is built; a save's kin
        /// alarm comes back, as RestoreGame calls set_creatures_from_saved_game after GetLevel; the
        /// carried things take their slots in this level in the order of their chain (RestoreGame, UWCarriedSlots) - then room
        /// for them if the level is full. Last the vitals begin, the inventory is made (the vitals take their numbers once it
        /// is the session's: seeding the active spells runs the status pass, which reads it) and loaded, handedness too, a new
        /// character's as well. False when the level is missing.
        /// </summary>
        public bool StartFirstGame(DataImport data)
        {
            UWPlayerRecordUw1? player = _session.PlayerState.Record.FileUw1;
            bool isSave = data.Session.World.IsSavegame;
            bool hasSpot = player != null && player.Level >= 1 && player.Level <= data.Session.World.Levels?.Count;
            int level = hasSpot && player != null ? player.Level - 1 : 0;

            _session.World.HasWorld = true;

            if (!_session.LevelBuild.Build(data, level))
                return false;

            // The level build cleared the kin alarm; a save brings its own back, its height from the floor of the victim's tile.
            if (isSave && hasSpot && player != null)
            {
                UWTile? tile = _session.World.CurrentLevel?.GetTile(player.AlarmTileX, player.AlarmTileY);

                _session.CritterAlarm.RestoreFrom(player, _session.CritterClock.Clock, tile != null ? tile.FloorHeight >> 4 : 0);
            }

            UWInventoryWorkspace? workspace = player != null ? UWInventoryWorkspace.Read(player) : null;

            workspace?.AssignPictures(data.GameData.Textures);

            UWRulesStory.StartRules newGame = _session.Rules.Story.Start;

            if (hasSpot && player != null)
            {
                // The new character exactly like a loaded one: via its tile (32/2) and the tile floor.
                PlaceAtSavedSpot(player.PositionX, player.PositionY, player.ZPosition >> ZPosToFineShift);
                Face(player.Heading);
            }
            else
            {
                PlaceAtTile(newGame.TileX, newGame.TileY);
                Face(0);
            }

            if ((isSave || hasSpot) && player != null && workspace != null)
            {
                List<UWObject?> carried = new List<UWObject?>(workspace.Equipment);

                carried.AddRange(workspace.Backpack);

                _session.World.Edit?.ArriveInLevel(workspace.Chain, UWObjectLimitRules.CountObjects(carried),
                    hasSpot ? player.TileX : newGame.TileX, hasSpot ? player.TileY : newGame.TileY);

                // RestorePlayerInv ends with FixPlayerEquips - a worn curse strikes on arrival (the player host's pass).
                _session.PlayerState.Host?.RequestStatusPass();
            }

            UWSessionPlayer sessionPlayer = _session.PlayerState;
            UWPlayerVitals vitals = sessionPlayer.BeginFirstGame(data);
            UWSessionWorld world = _session.World;
            UWInventoryModel inventory = sessionPlayer.MakeInventory(() => world.Data, () => world.CurrentLevel);

            vitals.Initialise(data, UWPlayerVitals.StartValues.Default);

            // Handedness applies to a new character too, so a left-hander does not fight with the right hand.
            if (player != null)
                inventory.IsLeftHanded = player.IsLeftHanded;

            // Equipment and backpack from the save game; without one the inventory stays empty.
            if (isSave && player != null && workspace != null)
                inventory.LoadFromSlots(player.IsLeftHanded, workspace.Equipment, workspace.Backpack, player.Weight);

            return true;
        }

        /// <summary>
        /// A CHARACTER JUST MADE IN THE SESSION: his PLAYER.DAT as the game's creation begins it (IUWPlayerVariant.NewCharacter)
        /// is the session's record. The session must hold a world begun without a save.
        /// </summary>
        public void NewCharacter(UWNewCharacter character)
        {
            _session.PlayerState.Record.Replace(_session.Game.Player.NewCharacter(character), true);
        }

        /// <summary>
        /// THE SECOND GAME'S START: the level the record names, else the new game's; the level built; from a save the heading
        /// and the saved spot, else the new game's tile and heading (player_setup); the arena's runtime flags (npp_func,
        /// running_away) belong to the session that set them; the inventory made from the record (UWSessionInventoryUw2). False
        /// when the level is missing.
        /// </summary>
        public bool StartSecondGame(DataImport data)
        {
            _session.ArenaRulesUw2.InArenaOnArrival = false;
            _session.ArenaRulesUw2.RunningAway = false;

            // The second game's world runs (as the first game's HasWorld above), before the scene's setup, which reads it too: the
            // terrain's band sweeps only then.
            _session.World.IsSecondGameRunning = true;

            UWPlayerRecordUw2? player = _session.PlayerState.Record.FileUw2;
            int savedLevel = player != null ? player.Level - 1 : -1;
            List<UWLevel?>? levels = data.Session.World.Levels;
            int level = levels != null && savedLevel >= 0 && savedLevel < levels.Count && levels[savedLevel] != null
                ? savedLevel : UWGameProfileUw2.NewGameLevel - 1;

            if (!_session.LevelBuild.Build(data, level))
                return false;

            if (player != null && savedLevel == level)
            {
                Face(player.Heading);

                // saved_z holds zpos times eight, as the first game's does.
                PlaceAtSavedSpot(player.PositionX, player.PositionY,
                    player.ZPosition >> ZPosToFineShift);
            }
            else
            {
                Face(UWGameProfileUw2.NewGameHeading);
                PlaceAtTile(UWGameProfileUw2.NewGameTileX, UWGameProfileUw2.NewGameTileY);
            }

            _session.InventoryUw2.Load(data, null);

            return true;
        }

        /// <summary>zpos to the motion's fine z (zpos * 8, player_setup's units).</summary>
        private const int ZPosToFineShift = 3;

        /// <summary>
        /// Places the character where the save game has it: tile in the upper byte, position within
        /// the tile in the lower byte, 256 steps per tile, as the save writes it (UWSessionSave).
        ///
        /// The fine position is kept, not dropped to the TILE CENTRE: the original stands at the far edge of the tile when the
        /// save says so (SAVE4 level 1, 15/36 at fine 130/251, in front of Drog). A new character carries 0x80, the centre.
        ///
        /// AT THE SAVED HEIGHT when that lies above the floor under the centre: the original stands the player on the
        /// HIGHEST floor under the four corners of the footprint (the motion core's tile heights, UWMotionCore), so one saved an
        /// eighth of a tile before a step stands ON it, at height 13 over a floor of 12 (shrine on level 3, 28/44). Taking the
        /// floor under the centre would put the eye a whole step lower, and the capsule into the riser.
        ///
        /// ANY HEIGHT ABOVE THE FLOOR counts: the original sets PN.z from saved_z as it is (uw2 game/PLAYDATA.C
        /// read_player_data), whatever is below - a bridge carries the player, nothing lets him fall (saved on a bridge in the
        /// second game). Below the floor the floor still wins.
        /// </summary>
        public void PlaceAtSavedSpot(int positionX, int positionY, int zPosition)
        {
            int tileX = Clamp(positionX >> 8, 0, UWWorldScale.TilesPerAxis - 1);
            int tileY = Clamp(positionY >> 8, 0, UWWorldScale.TilesPerAxis - 1);

            int x = (tileX << 8) | (positionX & 0xFF);
            int y = (tileY << 8) | (positionY & 0xFF);

            Place(x, y, Math.Max(zPosition << ZPosToFineShift, FloorFineZ(x, y)));
        }

        /// <summary>The player in the tile's centre on its floor, as player_setup puts him (a new game, a level's arrival).</summary>
        public void PlaceAtTile(int tileX, int tileY)
        {
            int x = (Clamp(tileX, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;
            int y = (Clamp(tileY, 0, UWWorldScale.TilesPerAxis - 1) << 8) + 0x80;

            Place(x, y, FloorFineZ(x, y));
        }

        /// <summary>The floor at a point in the original's units as fine z - from the tile data, interpolated on slopes
        /// (UWTileQueries.FloorHeightAt, the motion core's floor).</summary>
        public int FloorFineZ(int x, int y)
        {
            UWTileQueries queries = _session.World.Queries;

            return queries != null
                ? UWUnits.WorldHeightToOriginal(queries.FloorHeightAt(UWUnits.OriginalToWorldAxis(x), UWUnits.OriginalToWorldAxis(y)))
                : 0;
        }

        /// <summary>
        /// THE PLACEMENT (the session player's): the feet's spot onto the motion, or waiting for the build; the motion's
        /// step time reset and the picture's interpolation states snapped onto it (UWPlayerMovement.PlaceAt only draws it).
        /// </summary>
        public void Place(int x, int y, int fineZ)
        {
            _session.PlayerState.PlaceAt(x, y, fineZ);

            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (motion == null)
                return;

            _session.Movement.Stepper.ResetTime();
            _session.Movement.Snap(motion);
        }

        /// <summary>The player faces angle, the original's 16-bit heading (0 north): the motion's two yaws and the picture's
        /// state before the step.</summary>
        public void Face(int angle)
        {
            angle &= 0xFFFF;
            _session.PlayerState.SetHeading(angle);

            if (_session.PlayerState.Motion != null)
                _session.Movement.SetPrevYaw(angle);
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
