using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE GROUND UNDER THE SESSION'S PLAYER (cleanup plan 2 phase E step E4-9, 2026-12-07): the rule half of what
	/// UWPlayerTerrain ran in its Update until then - whether the player swims or stands on lava, the swim counter with its
	/// record and its check, the lava's rolls, the second game's footsteps and strokes (make_noise), the automap's tile and
	/// the original's render band with its exploration experience. All of it from the motion core's place and heading
	/// (D21): the tile and the band read the core's tile, fine position and camera yaw, not the transform and the camera,
	/// which the picture draws between two steps (Original with Even) and the swimmer's view jitters. Where the games
	/// part, the game's IUWTerrainVariant answers (phase E2 step E9c; a branch on the game here until then).
	///
	/// WHAT STAYS UNITY'S (UWPlayerTerrain): the view - the swimmer's dip and sway, the head and levitation bob, the roll -
	/// the water's rushing, and what the events below ask for: the second game's fight mode put away on entering water,
	/// the noise's sound, the scroll's line when the djinn's mud bakes.
	/// </summary>
	public sealed class UWSessionTerrain
	{
		/// <summary>The swim counter and the lava's rolls.</summary>
		public UWPlayerTerrainRules Rules { get; } = new UWPlayerTerrainRules();

		/// <summary>The core's contact is water and no Water Walk holds the player on top (UWPlayerMotion.IsInWater).</summary>
		public bool IsSwimming { get; private set; }

		/// <summary>The core's contact is lava.</summary>
		public bool IsOnLava { get; private set; }

		/// <summary>PLAYER.DAT 0xB9 (the second game's 0x307): the view's dip, the missiles' launch height, the save.</summary>
		public int SwimCounter => Rules.SwimCounter;

		/// <summary>Entering the water puts the weapon away where the game does (IUWTerrainVariant.EnteringWaterPutsWeaponAway:
		/// the second game's water_set, punt_fightmode).</summary>
		public event Action SwimmingStarted;

		/// <summary>make_noise chose a sound, in both games since phase E2 step E9d: the effect and its volume.</summary>
		public event Action<int, int> NoiseDue;

		/// <summary>How many sounds make_noise chose on this session (footsteps and strokes) - for the smoke's 'walk' and 'turn'
		/// (phase E2 step E9-0; the first game's were UWPlayerFootsteps.StepsHeard until E9d).</summary>
		public int NoisesMade { get; private set; }

		/// <summary>The second game's lava baked the djinn's oily mud on (xclock step 3 to 4): the scroll's line
		/// (UWPlayerRecordUw2.MudBakesString).</summary>
		public event Action MudBakedUw2;

		/// <summary>The record the swim counter was last taken from (a load starts it again from its save) and is written
		/// into, either game's.</summary>
		private UWPlayerFile mOSwimCountFile;

		/// <summary>The world's running time at the last step, in PIT ticks (UWWorldScheduler.RunTicks).</summary>
		private long mlLastRunTicks;

		/// <summary>The footsteps and swim strokes (make_noise), both games.</summary>
		private readonly UWPlayerNoiseRules mONoise = new UWPlayerNoiseRules();

		/// <summary>make_noise at the original's 20 calls a second on the session clock.</summary>
		private readonly UWRatePacer mONoisePacer = new UWRatePacer(UWPlayerNoiseRules.CallsPerSecond);

		/// <summary>At most this many noise calls a frame: a long frame makes a few, not a burst.</summary>
		private const int MostNoiseCalls = 4;

		/// <summary>The original's sweep, kept between steps for its buffers.</summary>
		private readonly UWRenderSweep mOSweep = new UWRenderSweep();

		private int miLastBandX = -1;

		private int miLastBandY = -1;

		private int miLastBandHeading = -1;

		private int miLastBandLight = -1;

		/// <summary>The tile entered last; while the player stays on it, the automap has nothing to do.</summary>
		private int miLastAutomapX = -1;

		private int miLastAutomapY = -1;

		/// <summary>The second game's player_newsq: the level and tile index it looked at last.</summary>
		private UWLevel mOLastTileLevel;

		private int miLastTile = -1;

		/// <summary>How many times the band swept (the memo skips a sweep for the same place, heading and light).</summary>
		public int Sweeps { get; private set; }

		/// <summary>The level's tiles changed (a lever, a change terrain trap): the band runs again at the next step even
		/// where the player stands still, as the original's does every frame.</summary>
		public void InvalidateBand()
		{
			miLastBandX = -1;
		}

		/// <summary>
		/// ONE STEP: the contact, the swim counter, the second game's fight mode on entering water, the lava, the noise
		/// (both games since E9d), the automap and the band - in the order the component ran them.
		/// </summary>
		public void Step(UWGameSession pOSession, IUWTickHost pIHost)
		{
			IUWTerrainVariant lIGame = pOSession.Game.Terrain;
			UWSessionPlayer lOPlayer = pOSession.PlayerState;
			UWPlayerMotion lOMotion = lOPlayer.Motion;
			IUWWorld lIWorld = pIHost != null ? pIHost.World : null;
			bool lbWasSwimming = IsSwimming;

			// The core decides (2026-10-06, per user: on a water slope one stood on its upper edge and did not swim): water
			// (2) swims, lava (4) burns, whatever the height on the slope; the water's edge (0x20) does not.
			IsSwimming = lOMotion != null && lOMotion.IsInWater;
			IsOnLava = lOMotion != null && lOMotion.Params.Contact == UWMotionTables.ContactLava;

			fSwimCounter(lOPlayer.Record, lIGame);

			if (lIGame.EnteringWaterPutsWeaponAway && IsSwimming && !lbWasSwimming)
				SwimmingStarted?.Invoke();

			fLava(pOSession, lIWorld, lIGame);

			for (int liCalls = mONoisePacer.Take(pOSession.Clock.FrameFineTicks, MostNoiseCalls); liCalls > 0; liCalls--)
				NoiseCall(pOSession, false);

			fAutomap(pOSession, pIHost, lIWorld, lIGame);
		}

		// ------------------------------------------------- The swim counter

		/// <summary>The counter follows the swimming state and lives in the record, either game's (phase E step E11a-3; one
		/// way since phase E2 step E9c): a record new to the session gives the counter its value where the game takes it from
		/// there (IUWTerrainVariant.SwimCountFromRecord), else 0.</summary>
		private void fSwimCounter(UWPlayerStore pORecord, IUWTerrainVariant pIGame)
		{
			UWPlayerFile lOFile = pORecord.File;

			if (lOFile != mOSwimCountFile)
			{
				mOSwimCountFile = lOFile;
				Rules.LoadSwimCounter(lOFile != null && pIGame.SwimCountFromRecord(pORecord) ? UWPlayerRecord.SwimCount(lOFile) : 0);
			}

			Rules.UpdateSwimming(IsSwimming);

			if (mOSwimCountFile != null)
				UWPlayerRecord.SetSwimCount(mOSwimCountFile, SwimCounter);
		}

		/// <summary>
		/// THE SWIM CHECK on the player tick (PLAYTIME.C duration_check: after the regeneration, before the minute block;
		/// the vitals' SwimCheckDue): the Swimming skill against the game's load (IUWTerrainVariant.SwimLoad) and the
		/// drowning (UWDamageRequest.Drowning: the blue flash, untyped) through the world's damage to the player in both
		/// games (D49, phase E2 step E9c; the first game's went straight to the damage pipeline until then).
		/// </summary>
		public void RunSwimCheck(UWGameSession pOSession, IUWWorld pIWorld)
		{
			UWSessionPlayer lOPlayer = pOSession.PlayerState;
			UWPlayerVitals lOVitals = lOPlayer.Vitals;

			if (lOVitals == null)
				return;

			int liLoad = pOSession.Game.Terrain.SwimLoad(lOPlayer, pIWorld);

			if (liLoad < 0)
				return;

			int liDrowning = Rules.SwimCheck(lOVitals.GetSkill(UWPlayerData.Skill.Swimming), liLoad);

			if (mOSwimCountFile != null)
				UWPlayerRecord.SetSwimCount(mOSwimCountFile, SwimCounter);

			if (liDrowning > 0 && pIWorld != null)
				pIWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Drowning(liDrowning)));
		}

		// ------------------------------------------------- The lava

		/// <summary>
		/// THE LAVA on the world's running time (UWWorldScheduler.RunTicks; it stands still wherever the game clock holds):
		/// UWPlayerTerrainRules.TickLava rolls every vitals.lava.rollTicks with one chance in vitals.lava.chanceInN; each hit
		/// is vitals.lava.damage of plain fire (UWDamageRequest.Lava) - Flameproof wards it off, the first game's dragon skin
		/// boots keep the roll from coming at all (IUWMotionVariant.LavaSpares). Each hit goes through the world's damage
		/// to the player in both games (D49, phase E2 step E9c; the first game's went straight to the damage pipeline until
		/// then), then the game's AfterLavaHit (the second game's djinn mud).
		/// </summary>
		private void fLava(UWGameSession pOSession, IUWWorld pIWorld, IUWTerrainVariant pIGame)
		{
			long llNow = pOSession.Schedule.RunTicks;

			// A new game or a loaded one starts its clock again: no time has passed.
			int liTicks = llNow >= mlLastRunTicks ? (int)Math.Min(int.MaxValue, llNow - mlLastRunTicks) : 0;

			mlLastRunTicks = llNow;

			UWSessionPlayer lOPlayer = pOSession.PlayerState;

			if (lOPlayer.Vitals == null)
				return;

			UWRulesVitals.LavaRules lORules = UWRules.Current.Vitals.Lava;

			// The chance as a float first: 1f / 5 is the 0.2f the settings asset held, to the bit.
			float lfChance = 1f / lORules.ChanceInN;
			bool lbBoots = lOPlayer.Status != null && lOPlayer.Status.HasDragonSkinBoots;
			int liHits = Rules.TickLava(liTicks, IsOnLava, lbBoots, lORules.RollTicks, lfChance);

			for (int liHit = 0; liHit < liHits && pIWorld != null; liHit++)
			{
				pIWorld.Damage(UWDamageTarget.ThePlayer, UWBlow.ToPlayer(UWDamageRequest.Lava(lORules.Damage)));

				if (pIGame.AfterLavaHit(lOPlayer.Record))
					MudBakedUw2?.Invoke();
			}
		}

		// ------------------------------------------------- The noise

		/// <summary>
		/// ONE CALL OF make_noise (UWPlayerNoiseRules, both games since phase E2 step E9d): the contact's surface bits, the
		/// ice, the air, and the speed - the session movement's Momentum, the distance the motion core's place really
		/// travelled in the last step (D48). pbEasy is an easy-movement step's footstep at once (from the movement). A chosen
		/// sound goes out as NoiseDue.
		/// </summary>
		public void NoiseCall(UWGameSession pOSession, bool pbEasy)
		{
			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

			if (lOMotion == null)
				return;

			int liSurface = lOMotion.SurfaceBits;
			int liIce = (liSurface & 4) != 0 ? (lOMotion.Frictionless ? 2 : 1) : 0;
			int liSpeed = pOSession.Movement.Momentum;
			int liSound = mONoise.Call(pOSession.Game.Terrain, IsSwimming, (liSurface & 8) != 0, lOMotion.IsAirborne, liIce, liSpeed,
				pOSession.Schedule.Now, pbEasy, out int liVolume);

			if (liSound >= 0)
			{
				NoisesMade++;
				NoiseDue?.Invoke(liSound, liVolume);
			}
		}

		// ------------------------------------------------- The automap and the band

		/// <summary>
		/// THE TILE THE PLAYER STANDS ON, and nothing more, into the automap (the original reveals in the dark only the tiles
		/// walked on; what a light adds comes out of the band) - the second game's only with its automap on, after its
		/// player_newsq looked at the tile. The first game's Void keeps its map empty and counts no exploration experience
		/// (the original checks DungeonLevel 9, see UWExplorationRules). Then the band.
		/// </summary>
		private void fAutomap(UWGameSession pOSession, IUWTickHost pIHost, IUWWorld pIWorld, IUWTerrainVariant pIGame)
		{
			UWLevel lOLevel = pIWorld != null ? pIWorld.Level : null;
			UWPlayerMotion lOMotion = pOSession.PlayerState.Motion;

			if (lOLevel == null || lOMotion == null)
				return;

			if (!pIGame.MapsLevel(pOSession.Rules, pIHost.LevelIndex))
				return;

			UWPlayerFile lOFileUw2 = pOSession.PlayerState.Record.FileUw2;
			int liTileX = lOMotion.TileX;
			int liTileY = lOMotion.TileY;

			fEnterTileUw2(lOFileUw2, lOLevel, liTileX, liTileY);

			if (liTileX != miLastAutomapX || liTileY != miLastAutomapY)
			{
				miLastAutomapX = liTileX;
				miLastAutomapY = liTileY;

				if (UWAutomapStateUw2.IsOn(lOFileUw2))
					fMarkVisited(pIWorld, lOLevel, liTileX, liTileY);
			}

			fBand(pOSession, pIHost, pIWorld, lOLevel, lOMotion);
		}

		/// <summary>player_newsq: the second game's automap looks at each new tile (UWAutomapStateUw2.EnterTile).</summary>
		private void fEnterTileUw2(UWPlayerFile pOFile, UWLevel pOLevel, int piTileX, int piTileY)
		{
			if (pOFile == null || pOLevel.AutomapTiles == null)
				return;

			UWTilePos lOAt = new UWTilePos(piTileX, piTileY);

			if (!lOAt.IsOnMap || (pOLevel == mOLastTileLevel && lOAt.Index == miLastTile))
				return;

			bool lbNewLevel = pOLevel != mOLastTileLevel;
			bool lbWasOn = UWAutomapStateUw2.IsOn(pOFile);

			mOLastTileLevel = pOLevel;
			miLastTile = lOAt.Index;
			UWAutomapStateUw2.EnterTile(pOFile, pOLevel.AutomapTiles[lOAt.Index]);

			if (lbNewLevel || lbWasOn != UWAutomapStateUw2.IsOn(pOFile))
				UWLog.Info(string.Format("[Session] Automap {0} on level {1}, tile {2}/{3}, its byte 0x{4:X2}.", UWAutomapStateUw2.IsOn(pOFile) ? "on" : "off",
					pOLevel.LevelNumber, lOAt.X, lOAt.Y, pOLevel.AutomapTiles[lOAt.Index]));
		}

		/// <summary>
		/// The tile band the original renderer passes over every frame, and the exploration experience from it (the rules
		/// are UWExplorationRules' and UWRenderSweep's): the player's place in the original's units and the view's heading,
		/// both the motion core's (the original's camera is put at the player object), the light level, and the
		/// memo that skips a sweep for the same place, heading and light - the original sweeps every frame, but a repeated
		/// sweep changes nothing. The light is part of the memo: lighting a torch on the spot discovers the ring around.
		/// </summary>
		private void fBand(UWGameSession pOSession, IUWTickHost pIHost, IUWWorld pIWorld, UWLevel pOLevel, UWPlayerMotion pOMotion)
		{
			DataImport lOData = pIWorld.Data;

			if (lOData == null || !pIHost.IsWorldRunning)
				return;

			UWSessionPlayer lOPlayer = pOSession.PlayerState;
			int liX = pOMotion.Params.X;
			int liY = pOMotion.Params.Y;
			int liHeading = pOMotion.CameraYaw & 0xFFFF;
			int liLight = lOPlayer.Light != null ? lOPlayer.Light.RuleLevel : -1;

			if (liX == miLastBandX && liY == miLastBandY && liHeading == miLastBandHeading && liLight == miLastBandLight)
				return;

			miLastBandX = liX;
			miLastBandY = liY;
			miLastBandHeading = liHeading;
			miLastBandLight = liLight;
			Sweeps++;

			// The table WITH the doubled distance - the one seg031_4AB writes into the renderer's grid, see
			// UWExplorationRules.EvaluateSweep.
			UWShades lOShades = lOData.Shades;
			byte[] lyShadeTable = lOShades != null && liLight >= 0 ? lOShades.GetShadeTable(liLight, true) : null;

			mOSweep.Run(pOLevel, liX, liY, liHeading, lyShadeTable);

			int liCounter = UWExplorationRules.EvaluateSweep(pOLevel, mOSweep,
				(piTileX, piTileY) => MapDisplayType(pIWorld, pOLevel.GetTile(piTileX, piTileY)),
				UWAutomapStateUw2.IsOn(lOPlayer.Record.FileUw2));

			UWPlayerVitals lOVitals = lOPlayer.Vitals;

			if (lOVitals == null)
				return;

			int liDungeonLevel = pIHost.LevelIndex + 1;
			int liWeight = pOSession.Game.Player.ExplorationWeight(liDungeonLevel);
			int liExperience = UWExplorationRules.GetExperience(liCounter, liWeight, lOVitals.Level);

			if (liExperience > 0)
				lOVitals.ChangeExperience(liExperience, liDungeonLevel);
		}

		/// <summary>Marks an open tile as discovered; true if it was not discovered before.</summary>
		private static bool fMarkVisited(IUWWorld pIWorld, UWLevel pOLevel, int piTileX, int piTileY)
		{
			UWTile lOTile = pOLevel.GetTile(piTileX, piTileY);

			if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid)
				return false;

			return pOLevel.MarkTileVisited(piTileX, piTileY, MapDisplayType(pIWorld, lOTile));
		}

		/// <summary>
		/// How the tile is drawn on the map: the terrain of its floor (water, lava) and the marker of what lies on it
		/// (bridge, door, stair) together, as the automap byte holds them - seg017_1FDD_DBC takes the terrain from the floor
		/// texture and ORs in the marker the object renderer set. The second game: the floor texture's terrain class itself,
		/// ice (3) among them (TxmTerr &amp; 0xC0, uw2 3d/GRIDDB.C:542).
		/// </summary>
		public static int MapDisplayType(IUWWorld pIWorld, UWTile pOTile)
		{
			if (pOTile == null || pIWorld == null)
				return UWLevel.MapDisplayClear;

			UWTileQueries lOTiles = pIWorld.Tiles;
			int liTerrain = lOTiles.IsWaterTile(pOTile) ? UWLevel.MapDisplayWater
				: lOTiles.IsLavaTile(pOTile) ? UWLevel.MapDisplayLava
				: UWLevel.MapDisplayClear;

			DataImport lOData = pIWorld.Data;
			UWTerrainUw2 lOUw2 = lOData != null && lOData.Terrain != null ? lOData.Terrain.Uw2 : null;

			if (lOUw2 != null)
				liTerrain = lOUw2.Class(pOTile.TextureFloor);

			int liMarker = fHasBridge(pOTile) ? UWLevel.MapDisplayBridgeMarker
				: pOTile.HasDoor ? UWLevel.MapDisplayDoor
				: lOTiles.HasStairMarker(pOTile) ? UWLevel.MapDisplayStair
				: UWLevel.MapDisplayClear;

			return liMarker | liTerrain;
		}

		/// <summary>From this texture value on a bridge carries a floor texture (see fHasBridge).</summary>
		private const int BridgeFloorTextureFlags = 2;

		/// <summary>
		/// ONLY A VISIBLE BRIDGE WITH A BRIDGE TEXTURE (per user, 2026-09-29: the plate over the Wine of Compassion - a bridge
		/// with flags 2, textured like the floor - is plain floor on the map). A texture value of 2 and more takes a floor
		/// texture (UWLevel.load_object_list), so the plate looks like floor and the map draws it so. The reference
		/// (visionlos.cs, the renderer's automap marks) asks for an invisible bit clear and a value up to 2; 2 is taken as
		/// floor here, after the user's account of the original.
		/// </summary>
		private static bool fHasBridge(UWTile pOTile)
		{
			if (pOTile.ObjectsInTile == null)
				return false;

			foreach (UWObject lOObject in pOTile.ObjectsInTile)
			{
				if (lOObject != null && lOObject.ID == UWObjectMechanics.BridgeObjectId && !lOObject.IsHidden
					&& lOObject.Flags < BridgeFloorTextureFlags)
					return true;
			}

			return false;
		}
	}
}
