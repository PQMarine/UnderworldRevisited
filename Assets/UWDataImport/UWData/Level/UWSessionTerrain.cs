#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE GROUND UNDER THE SESSION'S PLAYER (the rule half of what UWPlayerTerrain runs in its Update): whether the player
    /// swims or stands on lava, the swim counter with its record and its check, the lava's rolls, the second game's
    /// footsteps and strokes (make_noise), the automap's tile and the original's render band with its exploration
    /// experience. All of it from the motion core's place and heading: the tile and the band read the core's tile, fine
    /// position and camera yaw, not the transform and the camera, which the picture draws between two steps (Original with
    /// Even) and the swimmer's view jitters. Where the games part, the game's IUWTerrainVariant answers.
    ///
    /// WHAT STAYS UNITY'S (UWPlayerTerrain): the view - the swimmer's dip and sway, the head and levitation bob, the roll -
    /// the water's rushing, and what the events below ask for: the second game's fight mode put away on entering water,
    /// the noise's sound, the scroll's line when the djinn's mud bakes.
    /// </summary>
    public sealed class UWSessionTerrain
    {
        private readonly UWGameSession _session;

        /// <summary>The ground under the player of one session.</summary>
        public UWSessionTerrain(UWGameSession session)
        {
            _session = session;
            Rules = new UWPlayerTerrainRules(session);
        }

        /// <summary>The swim counter and the lava's rolls.</summary>
        public UWPlayerTerrainRules Rules { get; }

        /// <summary>The core's contact is water and no Water Walk holds the player on top (UWPlayerMotion.IsInWater).</summary>
        public bool IsSwimming { get; private set; }

        /// <summary>The core's contact is lava.</summary>
        public bool IsOnLava { get; private set; }

        /// <summary>PLAYER.DAT 0xB9 (the second game's 0x307): the view's dip, the missiles' launch height, the save.</summary>
        public int SwimCounter => Rules.SwimCounter;

        /// <summary>make_noise chose a sound, in both games: the effect and its volume.</summary>
        public event Action<int, int>? NoiseDue;

        /// <summary>How many sounds make_noise chose on this session (footsteps and strokes) - for the smoke's 'walk' and
        /// 'turn'.</summary>
        public int NoisesMade { get; private set; }

        /// <summary>The second game's lava baked the djinn's oily mud on (xclock step 3 to 4): the scroll's line
        /// (UWPlayerRecordUw2.MudBakesString).</summary>
        public event Action? MudBakedUw2;

        /// <summary>The record the swim counter was last taken from (a load starts it again from its save) and is written
        /// into, either game's.</summary>
        private UWPlayerFile? _swimCountFile;

        /// <summary>The world's running time at the last step, in PIT ticks (UWWorldScheduler.RunTicks).</summary>
        private long _lastRunTicks;

        /// <summary>The footsteps and swim strokes (make_noise), both games.</summary>
        private readonly UWPlayerNoiseRules _noise = new UWPlayerNoiseRules();

        /// <summary>make_noise at the original's 20 calls a second on the session clock.</summary>
        private readonly UWRatePacer _noisePacer = new UWRatePacer(UWPlayerNoiseRules.CallsPerSecond);

        /// <summary>At most this many noise calls a frame: a long frame makes a few, not a burst.</summary>
        private const int MostNoiseCalls = 4;

        /// <summary>The original's sweep, kept between steps for its buffers.</summary>
        private readonly UWRenderSweep _sweep = new UWRenderSweep();

        private int _lastBandX = -1;

        private int _lastBandY = -1;

        private int _lastBandHeading = -1;

        private int _lastBandLight = -1;

        /// <summary>The tile entered last; while the player stays on it, the automap has nothing to do.</summary>
        private int _lastAutomapX = -1;

        private int _lastAutomapY = -1;

        /// <summary>The second game's player_newsq: the level and tile index it looked at last.</summary>
        private UWLevel? _lastTileLevel;

        private int _lastTile = -1;

        /// <summary>How many times the band swept (the memo skips a sweep for the same place, heading and light).</summary>
        public int Sweeps { get; private set; }

        /// <summary>The level's tiles changed (a lever, a change terrain trap): the band runs again at the next step even
        /// where the player stands still, as the original's does every frame.</summary>
        public void InvalidateBand()
        {
            _lastBandX = -1;
        }

        /// <summary>
        /// ONE STEP: the contact, the swim counter, the weapon put away on entering water, the lava, the noise
        /// (both games), the automap and the band - in the order the component ran them.
        /// </summary>
        public void Step()
        {
            IUWTerrainVariant game = _session.Game.Terrain;
            UWSessionPlayer player = _session.PlayerState;
            UWPlayerMotion? motion = player.Motion;
            IUWWorld? world = _session.World.LevelWorld;
            bool wasSwimming = IsSwimming;

            // The core decides: water (2) swims, lava (4) burns, whatever the height on the slope; the water's edge (0x20) does not.
            IsSwimming = motion != null && motion.IsInWater;
            IsOnLava = motion != null && motion.Params.Contact == UWMotionTables.ContactLava;

            UpdateSwimCounter(player.Record, game);

            // water_set's punt_fightmode in both games (motion/PHYSICS.C): entering the water puts the weapon away (the second
            // game's through an event to its controller).
            if (IsSwimming && !wasSwimming)
                _session.Command.PuntFight();

            Lava(world != null ? world.Blows : null, game);

            for (int calls = _noisePacer.Take(_session.Clock.FrameFineTicks, MostNoiseCalls); calls > 0; calls--)
                NoiseCall(false);

            Automap(world, game);
        }

        // ------------------------------------------------- The swim counter

        /// <summary>The counter follows the swimming state and lives in the record, either game's: a record new to the session
        /// gives the counter its value where the game takes it from there (IUWTerrainVariant.SwimCountFromRecord), else 0.</summary>
        private void UpdateSwimCounter(UWPlayerStore record, IUWTerrainVariant game)
        {
            UWPlayerFile? file = record.File;

            if (file != _swimCountFile)
            {
                _swimCountFile = file;
                Rules.LoadSwimCounter(file != null && game.SwimCountFromRecord(record) ? file.SwimCount : 0);
            }

            Rules.UpdateSwimming(IsSwimming);

            if (_swimCountFile != null)
                _swimCountFile.SetSwimCount(SwimCounter);
        }

        /// <summary>
        /// THE SWIM CHECK on the player tick (PLAYTIME.C duration_check: after the regeneration, before the minute block;
        /// the vitals' SwimCheckDue): the Swimming skill against the game's load (IUWTerrainVariant.SwimLoad) and the
        /// drowning (UWDamageRequest.Drowning: the blue flash, untyped) through the world's damage to the player in both
        /// games.
        /// </summary>
        public void RunSwimCheck(IUWWorld? world)
        {
            UWSessionPlayer player = _session.PlayerState;
            UWPlayerVitals? vitals = player.Vitals;

            if (vitals == null)
                return;

            int load = _session.Game.Terrain.SwimLoad(player, world != null ? world.Data : null);

            if (load < 0)
                return;

            int drowning = Rules.SwimCheck(vitals.Skills.GetSkill(UWSkill.Swimming), load);

            if (_swimCountFile != null)
                _swimCountFile.SetSwimCount(SwimCounter);

            if (drowning > 0 && world != null)
                world.Blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Drowning(drowning)));
        }

        // ------------------------------------------------- The lava

        /// <summary>
        /// THE LAVA on the world's running time (UWWorldScheduler.RunTicks; it stands still wherever the game clock holds):
        /// UWPlayerTerrainRules.TickLava rolls every vitals.lava.rollTicks with one chance in vitals.lava.chanceInN; each hit
        /// is vitals.lava.damage of plain fire (UWDamageRequest.Lava) - Flameproof wards it off, the first game's dragon skin
        /// boots keep the roll from coming at all (IUWMotionVariant.LavaSpares). Each hit goes through the world's damage
        /// to the player in both games, then the game's AfterLavaHit (the second game's djinn mud).
        /// </summary>
        private void Lava(IUWWorldBlows? blows, IUWTerrainVariant game)
        {
            long now = _session.Schedule.RunTicks;

            // A new game or a loaded one starts its clock again: no time has passed.
            int ticks = now >= _lastRunTicks ? (int)Math.Min(int.MaxValue, now - _lastRunTicks) : 0;

            _lastRunTicks = now;

            UWSessionPlayer player = _session.PlayerState;

            if (player.Vitals == null)
                return;

            UWRulesVitals.LavaRules rules = _session.Rules.Vitals.Lava;

            // The chance as a float first: 1f / 5 is the 0.2f the settings asset held, to the bit.
            float chance = 1f / rules.ChanceInN;
            bool boots = player.Status != null && player.Status.HasDragonSkinBoots;
            int hits = Rules.TickLava(ticks, IsOnLava, boots, rules.RollTicks, chance);

            for (int hit = 0; hit < hits && blows != null; hit++)
            {
                blows.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Lava(rules.Damage)));

                if (game.AfterLavaHit(player.Record))
                    MudBakedUw2?.Invoke();
            }
        }

        // ------------------------------------------------- The noise

        /// <summary>
        /// ONE CALL OF make_noise (UWPlayerNoiseRules, both games): the contact's surface bits, the ice, the air, and the
        /// speed - the session movement's Momentum, the distance the motion core's place really travelled in the last step.
        /// easy is an easy-movement step's footstep at once (from the movement). A chosen sound goes out as NoiseDue.
        /// </summary>
        public void NoiseCall(bool easy)
        {
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (motion == null)
                return;

            int surface = motion.SurfaceBits;
            int ice = (surface & 4) != 0 ? (motion.Frictionless ? 2 : 1) : 0;
            int speed = _session.Movement.Momentum;
            int sound = _noise.Call(_session.Game.Facts.Terrain, IsSwimming, (surface & 8) != 0, motion.IsAirborne, ice, speed,
                _session.Schedule.Now, easy, out int volume);

            if (sound >= 0)
            {
                NoisesMade++;
                NoiseDue?.Invoke(sound, volume);
            }
        }

        // ------------------------------------------------- The automap and the band

        /// <summary>
        /// THE TILE THE PLAYER STANDS ON, and nothing more, into the automap (the original reveals in the dark only the tiles
        /// walked on; what a light adds comes out of the band) - the second game's only with its automap on, after its
        /// player_newsq looked at the tile. The first game's Void keeps its map empty and counts no exploration experience
        /// (the original checks DungeonLevel 9, see UWExplorationRules). Then the band.
        /// </summary>
        private void Automap(IUWWorld? world, IUWTerrainVariant game)
        {
            UWLevel? level = world != null ? world.Level : null;
            UWPlayerMotion? motion = _session.PlayerState.Motion;

            if (world == null || level == null || motion == null)
                return;

            if (!game.MapsLevel(_session.Rules, _session.World.LevelIndex))
                return;

            UWPlayerRecordUw2? fileUw2 = _session.PlayerState.Record.FileUw2;
            int tileX = motion.TileX;
            int tileY = motion.TileY;

            EnterTileUw2(fileUw2, level, tileX, tileY);

            if (tileX != _lastAutomapX || tileY != _lastAutomapY)
            {
                _lastAutomapX = tileX;
                _lastAutomapY = tileY;

                if (fileUw2?.Automap.IsOn != false)
                    MarkVisited(world, level, tileX, tileY);
            }

            Band(world, level, motion);
        }

        /// <summary>player_newsq: the second game's automap looks at each new tile (UWAutomapStateUw2.EnterTile).</summary>
        private void EnterTileUw2(UWPlayerRecordUw2? file, UWLevel level, int tileX, int tileY)
        {
            if (file == null || level.AutomapTiles == null)
                return;

            UWTilePos at = new UWTilePos(tileX, tileY);

            if (!at.IsOnMap || (level == _lastTileLevel && at.Index == _lastTile))
                return;

            bool newLevel = level != _lastTileLevel;
            bool wasOn = file.Automap.IsOn;

            _lastTileLevel = level;
            _lastTile = at.Index;
            file.Automap.EnterTile(level.AutomapTiles[at.Index]);

            if (newLevel || wasOn != file.Automap.IsOn)
                UWLog.Info(string.Format("[Session] Automap {0} on level {1}, tile {2}/{3}, its byte 0x{4:X2}.", file.Automap.IsOn ? "on" : "off",
                    level.LevelNumber, at.X, at.Y, level.AutomapTiles[at.Index]));
        }

        /// <summary>
        /// The tile band the original renderer passes over every frame, and the exploration experience from it (the rules
        /// are UWExplorationRules' and UWRenderSweep's): the player's place in the original's units and the view's heading,
        /// both the motion core's (the original's camera is put at the player object), the light level, and the
        /// memo that skips a sweep for the same place, heading and light - the original sweeps every frame, but a repeated
        /// sweep changes nothing. The light is part of the memo: lighting a torch on the spot discovers the ring around.
        /// </summary>
        private void Band(IUWWorld world, UWLevel level, UWPlayerMotion motion)
        {
            DataImport? data = world.Data;

            if (data == null || !_session.World.IsRunning)
                return;

            UWSessionPlayer player = _session.PlayerState;
            int x = motion.Params.X;
            int y = motion.Params.Y;
            int heading = motion.CameraYaw & 0xFFFF;
            int light = player.Light.RuleLevel;

            if (x == _lastBandX && y == _lastBandY && heading == _lastBandHeading && light == _lastBandLight)
                return;

            _lastBandX = x;
            _lastBandY = y;
            _lastBandHeading = heading;
            _lastBandLight = light;
            Sweeps++;

            // The table WITH the doubled distance - the one seg031_4AB writes into the renderer's grid, see
            // UWExplorationRules.EvaluateSweep.
            UWShades shades = data.GameData.Shades;
            byte[]? shadeTable = light >= 0 ? shades.GetShadeTable(light, true) : null;

            _sweep.Run(level, x, y, heading, shadeTable);

            int counter = UWExplorationRules.EvaluateSweep(level, _sweep,
                (tileX, tileY) => MapDisplayType(world, level.GetTile(tileX, tileY)),
                player.Record.FileUw2?.Automap.IsOn != false);

            UWPlayerVitals? vitals = player.Vitals;

            if (vitals == null)
                return;

            int dungeonLevel = _session.World.LevelIndex + 1;
            int weight = _session.Game.Player.ExplorationWeight(dungeonLevel);
            int experience = UWExplorationRules.GetExperience(counter, weight, vitals.Skills.Level);

            if (experience > 0)
                vitals.Skills.ChangeExperience(experience, dungeonLevel);
        }

        /// <summary>Marks an open tile as discovered; true if it was not discovered before.</summary>
        private bool MarkVisited(IUWWorld world, UWLevel level, int tileX, int tileY)
        {
            UWTile? tile = level.GetTile(tileX, tileY);

            if (tile == null || tile.TileType == UWTile.TileTypeEnum.solid)
                return false;

            return level.MarkTileVisited(tileX, tileY, MapDisplayType(world, tile));
        }

        /// <summary>
        /// How the tile is drawn on the map: the terrain of its floor (water, lava) and the marker of what lies on it
        /// (bridge, door, stair) together, as the automap byte holds them - seg017_1FDD_DBC takes the terrain from the floor
        /// texture and ORs in the marker the object renderer set. The second game: the floor texture's terrain class itself,
        /// ice (3) among them (TxmTerr &amp; 0xC0, uw2 3d/GRIDDB.C:542).
        /// </summary>
        public int MapDisplayType(IUWWorld world, UWTile? tile)
        {
            if (tile == null)
                return UWLevel.MapDisplayClear;

            UWTileQueries tiles = world.Tiles;
            int terrain = tiles.IsWaterTile(tile) ? UWLevel.MapDisplayWater
                : tiles.IsLavaTile(tile) ? UWLevel.MapDisplayLava
                : UWLevel.MapDisplayClear;

            DataImport? data = world.Data;
            UWTerrainUw2? uw2 = data != null ? data.GameData.Terrain.Uw2 : null;

            if (uw2 != null)
                terrain = uw2.Class(tile.TextureFloor);

            int marker = HasBridge(tile) ? UWLevel.MapDisplayBridgeMarker
                : tile.HasDoor ? UWLevel.MapDisplayDoor
                : tiles.HasStairMarker(tile) ? UWLevel.MapDisplayStair
                : UWLevel.MapDisplayClear;

            return marker | terrain;
        }

        /// <summary>From this texture value on a bridge carries a floor texture (see HasBridge).</summary>
        private const int BridgeFloorTextureFlags = 2;

        /// <summary>
        /// ONLY A VISIBLE BRIDGE WITH A BRIDGE TEXTURE counts as a bridge on the map (the plate over the Wine of Compassion - a
        /// bridge with flags 2, textured like the floor - is plain floor). A texture value of 2 and more takes a floor
        /// texture (UWLevel.load_object_list), so the plate looks like floor and the map draws it so. The reference
        /// (visionlos.cs, the renderer's automap marks) asks for an invisible bit clear and a value up to 2; 2 is taken as
        /// floor here, because the original draws such a plate as floor.
        /// </summary>
        private static bool HasBridge(UWTile tile)
        {
            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj != null && obj.ID == UWObjectMechanics.BridgeObjectId && !obj.IsHidden
                    && obj.Flags < BridgeFloorTextureFlags)
                    return true;
            }

            return false;
        }
    }
}
