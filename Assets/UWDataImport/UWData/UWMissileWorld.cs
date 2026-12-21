using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// What the missiles' rules ask of the engine (cleanup plan 2, phase D step W7): the world (the data, the session, the
	/// blows, the blast), the mobile world and its motion, and the view - the flight's picture, the sounds and pictures of a
	/// hit, and the bodies a hit lands on until they are the core's (W8). Positions stay the host's: the core names the flight,
	/// the creature or the object, the host knows where its picture is.
	/// </summary>
	public interface IUWMissileWorldHost
	{
		/// <summary>The running world: the data, the blows (Damage), the blast (StrikeTile), the presentation. Null without a
		/// level.</summary>
		IUWWorld World { get; }

		/// <summary>The running game (UWGameSession.Current).</summary>
		UWGameSession Session { get; }

		/// <summary>The loaded installation; null before it is loaded.</summary>
		DataImport Data { get; }

		/// <summary>The mobile world: the flights' list, the indices, the bodies.</summary>
		UWMobileWorld Mobile { get; }

		/// <summary>The flying objects' motion; null before the level's data is there.</summary>
		UWMobileObjectMotion ObjectMotion { get; }

		/// <summary>The original's rand, 0..0x7FFF.</summary>
		int Random();

		/// <summary>The creatures' clock phase (0..15), 0 without a clock.</summary>
		int ClockPhase { get; }

		// ------------------------------------------------- The player

		/// <summary>Who the player is as a shooter (his flights report to it), null without one.</summary>
		object PlayersShooter { get; }

		/// <summary>The player's skills (the Missile skill of a flight read from the level data), null without them.</summary>
		UWPlayerVitals PlayersVitals { get; }

		/// <summary>The player as the defender of a missile, his feet's zpos and his body's height; false without a player.</summary>
		bool TryGetPlayerDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ);

		// ------------------------------------------------- The flight's picture

		/// <summary>The picture of a new flight at its record (View set where it has one). A notice since phase G step G-a2
		/// (2026-12-17): the flight exists in the core whether a picture comes or not (UWMobileWorld.HasRoomForFlight
		/// decides); until then no picture meant no flight.</summary>
		void ShowFlight(UWFlight pOFlight);

		/// <summary>A shown flight's picture goes.</summary>
		void EndView(UWFlight pOFlight);

		/// <summary>The launch sound at the flight's start; pbFollows: it follows the picture while it plays.</summary>
		void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows);

		/// <summary>The impact picture of a flight for its length, two units above the place: the picture's place (a strike)
		/// or the record's (the blast, pbAtRecord).</summary>
		void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord);

		/// <summary>A sound at the same place as ShowImpact's.</summary>
		void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord);

		/// <summary>put_effect's smoke over a thing in flight destroyed, at its record, raised as an animated picture is.</summary>
		void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds);

		// ------------------------------------------------- A creature struck

		/// <summary>The creature's body takes blows (a dying one too, a destroyed one not); false without a body.</summary>
		bool CreatureTakesBlows(UWCreatureActor pOActor);

		/// <summary>The creature with its body as the target of a blow.</summary>
		UWDamageTarget CreatureTarget(UWCreatureActor pOActor);

		/// <summary>A sound at the creature's body.</summary>
		void PlaySoundAtCreature(UWCreatureActor pOActor, int piSound, int piVolume);

		/// <summary>The creature's blood or flash at the part struck (its hitz the missile's middle).</summary>
		void ShowCreatureHit(UWCreatureActor pOActor, int piPart, int piDamage, int piMissileZ);

		/// <summary>The player's hit on a creature reported to his shooter (the eyes).</summary>
		void ReportCreatureHit(UWFlight pOFlight, UWCreatureActor pOActor);

		// ------------------------------------------------- An object struck

		/// <summary>The object's body as the target of a blow; false when it has none.</summary>
		bool TryGetObjectTarget(UWObject pOObject, out UWDamageTarget pOTarget);

		/// <summary>The object is shown as a door.</summary>
		bool IsShownDoor(UWObject pOObject);

		/// <summary>The hit on an object reported to the flight's shooter, its flash at piHitZ.</summary>
		void ReportObjectHit(UWFlight pOFlight, UWObject pOObject, int piHitZ);

		/// <summary>A sound at the struck object (at the flight's picture when the object has none).</summary>
		void PlaySoundAtObject(UWFlight pOFlight, UWObject pOObject, int piSound, int piVolume);

		/// <summary>The orb rock thrown at Tybal's orb by the player: true when the orb is smashed.</summary>
		bool SmashOrb(UWFlight pOFlight, UWObject pOOrb);

		/// <summary>The second game's djinn bottle broken (remove_object's own branch) in this tile.</summary>
		UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY);
	}

	/// <summary>
	/// THE MISSILES, THE CORE'S (cleanup plan 2, phase D step W7, 2026-12-02; UWMissiles since cleanup step 3.5, 2026-10-17,
	/// split out of UWProjectileWorld). The launches - the player's shot, throw and spell, a creature's missile, a trap's bolt,
	/// the magic satellite, the quake's boulder, a thing dealt from above - and a thing knocked loose; the things in flight of
	/// the level data flying on; a damage trap's strike on a thing in flight and the debris flying on; the hits on a creature,
	/// the player and an object (MissileAttackHit_seg022_14BF, missile_thwack -> do_damage), the detonation's blast and the
	/// impact; a creature or the player walking into a missile; and what the motion core hands its host about a flight (a
	/// meeting, a hit, its own wear, the detonation). The motion is UWMobileObjectMotion's on the records of UWMobileWorld; the
	/// numbers of a hit are UWMissileHitRules'; the one place a missile's damage lands is fApplyMissileDamage. The pictures,
	/// sounds and bodies are the host's (IUWMissileWorldHost), and the aim and the launch spot are passed in.
	/// </summary>
	public sealed class UWMissileWorld
	{
		/// <summary>The boulder of the quake: on sub-position 3/3 of its tile, just below the ceiling
		/// (QuakeSpell_seg038_3307_1211).</summary>
		public const int BoulderSpawnZPos = 0x6E;

		public const int BoulderSubTile = 3;

		/// <summary>How long a missile's impact picture stays: mts_doanim starts the explosion and the lightning's splash with
		/// the length 4, which lasts five ticks (UWExplosionRules.LengthToSeconds) - 1.25 s; ours held 0.7 s until 2026-10-13.</summary>
		public static readonly float ImpactSeconds = UWExplosionRules.LengthToSeconds(UWExplosionRules.ExplosionLengthTicks);

		private readonly IUWMissileWorldHost mIHost;

		public UWMissileWorld(IUWMissileWorldHost pIHost)
		{
			mIHost = pIHost;
		}

		private UWMobileWorld fMobile => mIHost.Mobile;

		private UWCommonObjectProperties.Entry fEntry(int piItemId) => mIHost.Mobile.Entry(piItemId);

		// ------------------------------------------------- The launches

		/// <summary>
		/// The player's missile: a shot, a throw (pOItem is the thrown thing itself) or a spell projectile, from his feet
		/// (pOFeet: the eighths and zpos the host measured), at an absolute heading and a pitch (UWPlayerThrow.GetMissileAim),
		/// with the speed byte of the ammunition table (0x0F for a throw). Null when there is no room in front of the player.
		/// piHp is the item's quality for a thrown thing or an arrow, 0x3F for a spell; piSwimCounter the player's.
		/// </summary>
		public UWFlight LaunchFromPlayer(UWObject pOItem, int piItemId, UWSpot pOFeet, int piSwimCounter, int piHeading, int piPitch,
			int piSpeedByte, int piBaseDamage, int piDamageType, int piImpactId, object pOShooter, int piHp,
			int piLaunchSound = UWSoundEffectId.Miss)
		{
			if (mIHost.ObjectMotion == null)
				return null;

			UWCommonObjectProperties.Entry lOPlayer = fEntry(UWObjectMechanics.AdventurerObjectId);

			UWMobileObjectMotion.Launcher lOLauncher = new UWMobileObjectMotion.Launcher
			{
				Index = 1,
				IsCreature = true,
				IsPlayer = true,
				TileX = pOFeet.Tile.X,
				TileY = pOFeet.Tile.Y,
				XPos = pOFeet.FineX,
				YPos = pOFeet.FineY,
				ZPos = pOFeet.ZPos,
				Octant = (piHeading >> 5) & 7,
				FineHeadingBits = piHeading & 0x1F,
				Height = lOPlayer.Height,
				Radius = lOPlayer.Radius,
				SwimCounter = piSwimCounter
			};

			return fLaunch(pOItem, piItemId, lOLauncher, 0, piPitch, piSpeedByte, piBaseDamage, piDamageType, piImpactId,
				pOShooter, null, piHp, piLaunchSound);
		}

		/// <summary>
		/// The session player's missile (shot, throw, spell projectile): LaunchFromPlayer from the feet of the player's motion
		/// core and the session's swim counter - the player object's own place, as the original's launches read it. Since
		/// cleanup plan 2 phase G step G-b1 (2026-12-17, decision D121 (b)); until then the Unity side measured the feet from
		/// the main camera's body, which is drawn between two motion ticks. Null without a session player.
		/// </summary>
		public UWFlight LaunchFromSessionPlayer(UWObject pOItem, int piItemId, int piHeading, int piPitch, int piSpeedByte,
			int piBaseDamage, int piDamageType, int piImpactId, object pOShooter, int piHp, int piLaunchSound = UWSoundEffectId.Miss)
		{
			UWSessionPlayer lOPlayer = UWSessionPlayer.Current;
			UWPlayerMotion lOMotion = lOPlayer != null ? lOPlayer.Motion : null;

			if (lOMotion == null)
				return null;

			UWSessionTerrain lOTerrain = UWGameSession.Current != null ? UWGameSession.Current.Terrain : null;

			return LaunchFromPlayer(pOItem, piItemId, FeetOf(lOMotion), lOTerrain != null ? lOTerrain.SwimCounter : 0, piHeading,
				piPitch, piSpeedByte, piBaseDamage, piDamageType, piImpactId, pOShooter, piHp, piLaunchSound);
		}

		/// <summary>The player's feet as a spot: the motion's fine position (256 to a tile) in eighths and its coarse height
		/// (UWPlayerMotion.FeetZPos, what phys_affect_player writes into the player object).</summary>
		public static UWSpot FeetOf(UWPlayerMotion pOMotion)
		{
			return UWSpot.FromEighths(pOMotion.Params.X >> 5, pOMotion.Params.Y >> 5, pOMotion.FeetZPos);
		}

		/// <summary>A creature's missile or spell projectile along its facing, at the pitch of its aim (GetPitchToGTarg). Null
		/// when the start has no room - the original makes no missile then.</summary>
		public UWFlight LaunchFromCreature(UWCreatureActor pOActor, int piItemId, int piPitch, int piBaseDamage, int piDamageType,
			int piImpactId, int piLaunchSound = UWSoundEffectId.Miss)
		{
			if (pOActor == null || pOActor.Record == null || mIHost.ObjectMotion == null)
				return null;

			UWCritterRecord lORecord = pOActor.Record;
			UWCommonObjectProperties.Entry lOOwn = fEntry(lORecord.ItemId);

			UWMobileObjectMotion.Launcher lOLauncher = new UWMobileObjectMotion.Launcher
			{
				Index = pOActor.Index,
				IsCreature = true,
				TileX = lORecord.TileX,
				TileY = lORecord.TileY,
				XPos = lORecord.FineX,
				YPos = lORecord.FineY,
				ZPos = lORecord.ZPos,
				Octant = lORecord.FacingEighth & 7,
				FineHeadingBits = lORecord.FullFacing & 0x1F,
				Height = lOOwn.Height,
				Radius = lOOwn.Radius
			};

			return fLaunch(null, piItemId, lOLauncher, 0, piPitch, fSpeedByte(piItemId), piBaseDamage, piDamageType, piImpactId,
				null, pOActor, 0x3F, piLaunchSound);
		}

		/// <summary>A missile from a spot without a body of its own - the arrow trap, the spell trap: launched at the spot
		/// itself, no height offset, no placement test (a launcher of height 0).
		/// NOBODY'S (2026-10-19, the user's decision "as the original"): missile_fire gives a missile from a source that is no
		/// creature the owner 0 (UnderworldExhumed combat/MISSILE.C:245-300), so its hit is charged to nobody - no experience,
		/// no kin alarm, no music for a creature it strikes, no report to the eyes, no impact sound of the player's. Until then
		/// the traps handed the Interaction in, and the flight counted as the player's.</summary>
		public UWFlight LaunchFromSpot(int piItemId, int piTileX, int piTileY, int piXPos, int piYPos, int piZPos, int piHeading,
			int piPitch, int piSpeedByte, int piBaseDamage, int piDamageType, int piImpactId)
		{
			if (mIHost.ObjectMotion == null)
				return null;

			UWMobileObjectMotion.Launcher lOLauncher = new UWMobileObjectMotion.Launcher
			{
				Index = 0,
				TileX = piTileX,
				TileY = piTileY,
				XPos = piXPos,
				YPos = piYPos,
				ZPos = piZPos,
				Octant = (piHeading >> 5) & 7,
				FineHeadingBits = piHeading & 0x1F,
				Height = 0,
				Radius = 0
			};

			return fLaunch(null, piItemId, lOLauncher, 0, piPitch, piSpeedByte, piBaseDamage, piDamageType, piImpactId, null, null,
				0x3F);
		}

		/// <summary>
		/// THE MAGIC SATELLITE (creat_spell's case 6, part E3): made at the spot (eighths, zpos) with its heading, speed, 63 hit
		/// points, level, and its caster as the source (Owner, last_hit) - no launch placement and no launch sound, as CreateObj
		/// and mob_init make it. Its hit is the ammunition table's, charged to the caster (pOShooter for the player). Null when
		/// it could not be made.
		/// </summary>
		public UWFlight LaunchSatellite(int piX8, int piY8, int piZ, int piHeading, int piSpeedByte, int piOwner, object pOShooter)
		{
			DataImport lOData = mIHost.Data;

			if (mIHost.ObjectMotion == null || lOData == null || lOData.ObjectProperties == null)
				return null;

			UWMobileObjectMotion.Launcher lOLauncher = new UWMobileObjectMotion.Launcher
			{
				Index = piOwner,
				IsCreature = true,
				TileX = (piX8 >> 3) & 0x3F,
				TileY = (piY8 >> 3) & 0x3F,
				XPos = piX8 & 7,
				YPos = piY8 & 7,
				ZPos = piZ & 0x7F,
				Octant = (piHeading >> 5) & 7,
				FineHeadingBits = piHeading & 0x1F,
				Height = 0,
				Radius = 0
			};

			int liItem = UWSatelliteRulesUw2.ItemId;
			UWMobileRecord lORecord = new UWMobileRecord
			{
				Object = fNewObject(liItem),
				Index = fMobile.NewFlightIndex()
			};

			if (!mIHost.ObjectMotion.TryLaunch(lORecord, lOLauncher, true, 0, 0, piSpeedByte))
				return null;

			lORecord.Hp = 0x3F;
			lORecord.Period = 2;
			lORecord.StaticHeading = lORecord.Octant;

			return fSpawnFlight(lORecord, lOData.ObjectProperties.GetRangedDamage(liItem),
				UWRunicMagic.GetProjectileDamageType(liItem, lOData.ObjectProperties), UWRunicMagic.GetProjectileImpactId(liItem),
				pOShooter, null, false);
		}

		/// <summary>The ammunition table's speed byte of a missile.</summary>
		private int fSpeedByte(int piItemId)
		{
			DataImport lOData = mIHost.Data;

			return lOData != null && lOData.ObjectProperties != null ? lOData.ObjectProperties.GetRangedSpeed(piItemId) : 0;
		}

		/// <summary>A missile made for the flight (an arrow shot, a spell, a trap's bolt): CreateObj's fresh object
		/// (UWObjectFactory: the stack rule, quality 40 - until 2026-10-12 a missile made here had quality 0) with its picture -
		/// the spawner bails out silently for one without (per user, 2026-10-05: shot arrows vanished where they fell).</summary>
		private UWObject fNewObject(int piItemId)
		{
			DataImport lOData = mIHost.Data;
			UWObject lOObject = UWObjectFactory.Create(piItemId, lOData != null ? lOData.CommonObjectProperties : null);

			if (lOData != null)
				UWObjectAppearance.Apply(lOObject, lOData.Textures, null);

			return lOObject;
		}

		private UWFlight fLaunch(UWObject pOItem, int piItemId, UWMobileObjectMotion.Launcher pOLauncher, int piMissileHeading,
			int piPitch, int piSpeedByte, int piBaseDamage, int piDamageType, int piImpactId, object pOShooter,
			UWCreatureActor pOLaunchingActor, int piHp, int piLaunchSound = UWSoundEffectId.Miss)
		{
			UWMobileRecord lORecord = new UWMobileRecord
			{
				Object = pOItem ?? fNewObject(piItemId),
				Index = fMobile.NewFlightIndex()
			};

			if (!mIHost.ObjectMotion.TryLaunch(lORecord, pOLauncher, true, piMissileHeading, piPitch, piSpeedByte))
				return null;

			lORecord.Hp = piHp;

			// The thing lies in its launch direction when it comes to rest (per user, 2026-09-07: arrows and bolts lie in the
			// facing).
			lORecord.StaticHeading = lORecord.Octant;

			return fSpawnFlight(lORecord, piBaseDamage, piDamageType, piImpactId, pOShooter, pOLaunchingActor,
				piLaunchSound: piLaunchSound);
		}

		/// <summary>The quake's boulder: a piece of debris with a random small speed and schedule
		/// (QuakeSpell_seg038_3307_1211), falling from just below the ceiling.</summary>
		public UWFlight DropBoulder(int piItemId, int piTileX, int piTileY)
		{
			if (mIHost.ObjectMotion == null)
				return null;

			UWMobileRecord lORecord = new UWMobileRecord
			{
				Object = fNewObject(piItemId),
				Index = fMobile.NewFlightIndex(),
				TileX = piTileX,
				TileY = piTileY,
				XPos = BoulderSubTile,
				YPos = BoulderSubTile,
				ZPos = BoulderSpawnZPos,
				FineX = (piTileX << 8) + (BoulderSubTile << 5) + 0xF,
				FineY = (piTileY << 8) + (BoulderSubTile << 5) + 0xF,
				FineZ = BoulderSpawnZPos << 3,
				HeadingByte = mIHost.Random() & 0xFF,
				SpeedByte = (mIHost.Random() & 3) + 2,
				GravityBit = !fEntry(piItemId).IsWeightless,
				VzField = 16,
				Period = (mIHost.Random() % 3) + 1,
				Phase = (mIHost.ClockPhase + (mIHost.Random() & 3)) & 0xF,
				Hp = 0x3F
			};

			lORecord.Octant = lORecord.HeadingByte >> 5;
			lORecord.StaticHeading = lORecord.Octant;

			return fSpawnFlight(lORecord, UWAttackResolution.NoMissileDamage, UWDamageTypes.Physical, -1, null, null);
		}

		/// <summary>
		/// obj_deal of a thing put high in a square (uw2 motion/OBJPHYS.C:504; the vending machine's sale, G4 rest part 3b, per
		/// user 2026-11-16: in the original it falls from above): the object as given, at its own fine position and zpos,
		/// becomes mobile without speed and falls on the motion core, as the boulder from the ceiling does.
		/// </summary>
		public UWFlight DropThing(UWObject pOObject, int piTileX, int piTileY)
		{
			if (mIHost.ObjectMotion == null || pOObject == null)
				return null;

			DataImport lOData = mIHost.Data;

			if (lOData != null)
				UWObjectAppearance.Apply(pOObject, lOData.Textures, null);

			UWMobileRecord lORecord = new UWMobileRecord
			{
				Object = pOObject,
				Index = fMobile.NewFlightIndex(),
				TileX = piTileX,
				TileY = piTileY,
				XPos = pOObject.XPos,
				YPos = pOObject.YPos,
				ZPos = pOObject.ZPos,
				FineX = (piTileX << 8) + (pOObject.XPos << 5) + 0xF,
				FineY = (piTileY << 8) + (pOObject.YPos << 5) + 0xF,
				FineZ = pOObject.ZPos << 3,
				HeadingByte = 0,
				SpeedByte = 0,
				GravityBit = !fEntry(pOObject.ID).IsWeightless,
				VzField = 16,
				Period = 1,
				Phase = mIHost.ClockPhase & 0xF,
				Hp = 0x3F
			};

			lORecord.Octant = 0;
			lORecord.StaticHeading = 0;

			return fSpawnFlight(lORecord, UWAttackResolution.NoMissileDamage, UWDamageTypes.Physical, -1, null, null, false);
		}

		/// <summary>A lying object knocked loose by a collision (PushObject): its record, already made mobile, flies as a thrown
		/// thing does - no damage, no launch sound.</summary>
		public UWFlight KnockLoose(UWMobileRecord pORecord)
		{
			return fSpawnFlight(pORecord, UWAttackResolution.NoMissileDamage, UWDamageTypes.Physical, -1, null, null, false);
		}

		/// <summary>
		/// THE THINGS IN FLIGHT OF THE LEVEL DATA FLY ON (2026-10-19): on building a level - a loaded save, a level entered
		/// again - every record of UWLevel.InFlight becomes a flight of the motion core from the record as it stands, as
		/// move_mobile steps the original's mobile non-creatures after a load like any other (UnderworldExhumed critter/
		/// AI.C:1539-1567, PATHFIND.C:174-198, OBJPHYS.C:211-360; see UWMobileRecordCodec). No launch: no sound, no placement
		/// test. Its hit takes the base, the type and the attacker from the item and the owner byte (fBaseDamage), so a loaded
		/// arrow of the player's is still his (experience, alarm, the music). Freeze Time holds it as any flight (the clock
		/// drops the units), and it flies on when the freeze ends. Per user on the original, 2026-10-19: arrows shot during
		/// Freeze Time, saved and loaded in ours hung in the air for good and one pointed the wrong way - ours made lying
		/// objects of them.
		/// </summary>
		public void ResumeFlights(UWLevel pOLevel)
		{
			if (pOLevel == null || pOLevel.InFlight.Count == 0 || mIHost.ObjectMotion == null)
				return;

			DataImport lOData = mIHost.Data;

			foreach (UWMobileRecord lORecord in new List<UWMobileRecord>(pOLevel.InFlight))
			{
				if (lORecord == null || lORecord.Object == null)
					continue;

				int liItemId = lORecord.ItemId;
				bool lbPlayers = lORecord.Owner == UWMissileHitRules.PlayerOwner;
				int liType = UWMissileHitRules.HurtsWhatItHits(liItemId)
					? UWPlayerAttack.GetMissileDamageType(lOData, liItemId)
					: UWDamageTypes.Physical;

				lORecord.Index = fMobile.NewFlightIndex();

				fSpawnFlight(lORecord, UWAttackResolution.NoMissileDamage, liType, UWRunicMagic.GetProjectileImpactId(liItemId),
					lbPlayers ? mIHost.PlayersShooter : null,
					lORecord.Owner > UWMissileHitRules.PlayerOwner ? fMobile.ActorAt(lORecord.Owner) : null,
					false, true);
			}
		}

		private UWFlight fSpawnFlight(UWMobileRecord pORecord, int piBaseDamage, int piDamageType, int piImpactId, object pOShooter,
			UWCreatureActor pOLaunchingActor, bool pbLaunchSound = true, bool pbFromLevelData = false,
			int piLaunchSound = UWSoundEffectId.Miss)
		{
			// A new flight needs room (a tile that is not solid, a mobile slot); one read from the level data flies on as it
			// is (G-a2, 2026-12-17).
			if (!pbFromLevelData && !fMobile.HasRoomForFlight(pORecord, fCollectGarbage))
				return null;

			UWFlight lOFlight = new UWFlight(pORecord, piBaseDamage, piDamageType, piImpactId, pOShooter, pOLaunchingActor,
				pbFromLevelData);

			mIHost.ShowFlight(lOFlight);
			fMobile.AddFlight(lOFlight);

			// A contact at the start does not strike (HitPlayerWalkingIn, 2026-10-19).
			lOFlight.TouchingPlayer = fMobile.InPlayerReach(pORecord);

			// The launch sound of every missile (PrepareProjectileObject, effect 0x0A; the second game's throw has its own); a
			// thing knocked loose makes none. The second game's launch 0x0A follows the missile while it plays
			// (play_effect_on_mobile_src, uw2 MISSILE.C:145); its spell's 0x28 and the throw's 0x1C stay where they began
			// (play_effect_on_mobile).
			if (pbLaunchSound)
				mIHost.PlayLaunchSound(lOFlight, piLaunchSound, mIHost.Session != null
					? mIHost.Session.Game.Combat.MissileLaunchVolume(piLaunchSound, pORecord.ItemId) : 0,
					piLaunchSound == UWSoundEffectId.Miss);

			return lOFlight;
		}

		/// <summary>Obj_GarbageCollect for a flight's slot: the world's tidying of far things (UWWorldEdit.CollectGarbage);
		/// none without a world.</summary>
		private int fCollectGarbage(int piRange, int piLimit)
		{
			IUWWorld lIWorld = mIHost.World;

			return lIWorld != null ? lIWorld.CollectGarbage(piRange, piLimit) : 0;
		}

		/// <summary>The flight of this record is over: out of the list, its picture gone.</summary>
		private void fEndFlight(UWMobileRecord pORecord)
		{
			fMobile.EndFlight(pORecord, false, mIHost.EndView);
		}

		// ------------------------------------------------- What the motion core hands its host about a flight

		/// <summary>A magic satellite meets its own source: missile_newhit clears its collided bit and strikes nothing
		/// (UWSatelliteRulesUw2).</summary>
		private bool fIsOwnSatellite(UWFlight pOFlight, int piOtherIndex)
		{
			if (pOFlight == null || pOFlight.Record == null || pOFlight.Record.ItemId != UWSatelliteRulesUw2.ItemId
				|| mIHost.Session == null || !mIHost.Session.Game.Combat.HasSatellites || pOFlight.Record.Owner != piOtherIndex)
				return false;

			pOFlight.Record.CollidedWithMobile = false;

			return true;
		}

		/// <summary>
		/// IUWMotionWorld.MissileHits: the flight piMoverIndex struck the player, a creature or a lying object - true when what
		/// it struck is gone (the orb).
		/// </summary>
		public bool MissileHits(int piMoverIndex, int piOtherIndex)
		{
			UWFlight lOFlight = fMobile.FlightAt(piMoverIndex);

			if (lOFlight == null || fIsOwnSatellite(lOFlight, piOtherIndex))
				return false;

			if (piOtherIndex == UWMobileWorld.PlayerIndex)
				return StrikePlayer(lOFlight);

			UWCreatureActor lOActor = fMobile.ActorAt(piOtherIndex);

			if (lOActor != null)
				return StrikeCreature(lOFlight, lOActor);

			UWObject lOObject = fMobile.StaticObjectAt(piOtherIndex);

			if (lOObject != null)
				return StrikeObject(lOFlight, lOObject);

			return false;
		}

		/// <summary>
		/// IUWMotionWorld.UseOnMover for a flight: A CREATURE OR THE PLAYER WALKING INTO A FLYING MISSILE is struck by it
		/// (2026-10-19, the user's decision "as the original"): do_objhit uses the usable missile on the mover, UseObj runs
		/// missile_newhit with the mover as what it hit (UnderworldExhumed motion/OBJPHYS.C:141-200, obj/USEITEMS.C:90-92),
		/// charged to the missile's owner. Then the core hands the mover's momentum to a missile with mass (bounce_obj,
		/// OBJPHYS.C:69-95, speed 0xEB; the host's PushObject), so it flies on ahead and does not strike the same creature on
		/// every step. False when piOtherIndex is no flight - then it is the host's (a rune).
		/// </summary>
		public bool WalkedInto(int piOtherIndex, int piMoverIndex)
		{
			UWFlight lOFlight = fMobile.FlightAt(piOtherIndex);

			if (lOFlight == null)
				return false;

			if (fIsOwnSatellite(lOFlight, piMoverIndex))
				return true;

			if (piMoverIndex == UWMobileWorld.PlayerIndex)
			{
				HitPlayerWalkingIn(lOFlight);

				return true;
			}

			UWCreatureActor lOActor = fMobile.ActorAt(piMoverIndex);

			if (lOActor != null)
				HitCreatureWalkingIn(lOFlight, lOActor);

			return true;
		}

		/// <summary>
		/// IUWMobileObjectHost.DamageSelf: the impact or the lava hurts the thing in flight (damage_item, OBJPHYS.C:305-321):
		/// the resistances, the protection of word 0 bit 13 (damage_object's OBJ_DOORDIR test; ignored until 2026-11-07), the
		/// quality class. Destroyed, it becomes debris that flies on, or is gone (BecomeDebrisInFlight; until 2026-11-07 it was
		/// always gone). The core writes the hp of before the step back afterwards.
		/// </summary>
		public bool DamageSelf(UWMobileRecord pORecord, int piDamage, int piType)
		{
			UWCommonObjectProperties.Entry lOEntry = fEntry(pORecord.ItemId);
			int liType = piType == 8 ? UWDamageTypes.PlainFire : UWDamageTypes.None;
			int liScaled = UWDamageTypes.Scale(lOEntry.Resistances, piDamage, liType);
			bool lbProtected = pORecord.Object != null && pORecord.Object.DoorDirection;

			if (!UWObjectDamageRules.Wear(pORecord.Hp, liScaled, lOEntry.QualityClass, lbProtected, out int liNewHp))
			{
				pORecord.Hp = liNewHp;

				return false;
			}

			pORecord.Hp = 0;

			UWFlight lOFlight = fMobile.FlightAt(pORecord.Index);

			if (lOFlight == null)
			{
				fEndFlight(pORecord);

				return true;
			}

			return BecomeDebrisInFlight(lOFlight, liType);
		}

		/// <summary>IUWMobileObjectHost.Detonate - DetonateProjectile at rest: the blast on the tile and the explosion's
		/// picture.</summary>
		public int Detonate(UWMobileRecord pORecord, int piTileX, int piTileY, int piOwner)
		{
			UWFlight lOFlight = fMobile.FlightAt(pORecord.Index);

			if (lOFlight != null)
				ApplyBlast(lOFlight, piTileX, piTileY, piOwner);

			return 0;
		}

		// ------------------------------------------------- A damage trap strikes a thing in flight

		/// <summary>
		/// A damage trap struck a thing in flight that set it off (DamageTrap_ovr107_CB2 -> DamageObject, type 4). In the
		/// original the damage comes off the flying record's byte 8 inside the motion step, and ApplyProjectileMotion writes the
		/// hp it loaded before the step back over it at the end - so the wear is undone (per user on the original, 2026-10-06:
		/// a wand thrown ten times over the level 3 needles kept its quality 40). Only a hit that DESTROYS has an effect, as
		/// DamageObjectAndDoors then hands it to DamageObject_Debris: the thing becomes a pile of debris. So here: word 0 bit 13
		/// protects, the resistances of COMOBJ byte 8 scale it, the quality class halves it (UWObjectDamageRules.Wear) - and
		/// only when that reaches 0 the thing becomes debris that flies on. A container is left alone (the original spills it,
		/// EmptyContainer; a thrown bag with its things is not destroyed here), and so is a thing that came to rest in the same
		/// frame. The type is the damage trap's 4, handed in by the blow since cleanup step 3.3 (2026-10-17: IUWWorld.Damage on
		/// UWDamageTarget.InFlight).
		/// </summary>
		public void StrikeThing(int piIndex, int piDamage, int piDamageType)
		{
			UWFlight lOFlight = fMobile.FlightAt(piIndex);

			if (lOFlight == null || lOFlight.Record == null || piDamage <= 0)
				return;

			UWMobileRecord lORecord = lOFlight.Record;

			if (UWObjectDamageRules.SpillsWhenDestroyed(lORecord.ItemId))
				return;

			UWCommonObjectProperties.Entry lOEntry = fEntry(lORecord.ItemId);
			int liScaled = UWDamageTypes.Scale(lOEntry.Resistances, piDamage, piDamageType);
			bool lbProtected = lORecord.Object != null && lORecord.Object.DoorDirection;

			if (!UWObjectDamageRules.Wear(lORecord.Hp, liScaled, lOEntry.QualityClass, lbProtected, out int _))
				return;

			BecomeDebrisInFlight(lOFlight, piDamageType);
		}

		/// <summary>
		/// A THING IN FLIGHT DESTROYED - by a damage trap (StrikeThing) or by its own impact on a wall or the floor, or the lava
		/// under it (DamageSelf; OBJPHYS.C:305-321 hands both to damage_item, and remove_object takes a mobile record like any
		/// other). Returns true when it is gone, false when it flies on as debris.
		///
		/// THE DEBRIS FLIES ON (per user on the original, 2026-10-06: "the debris flies on with the same momentum").
		/// DamageObject_Debris_seg023_D6 (READ the same evening), for a thing that is no door, chest, barrel or container:
		/// unless word 0 bit 15 (a quantity) is set, the chain behind its link - contents, enchantment - is cleared
		/// (ClearObjectChain); then the id bits 0-8 become the debris, its flags and every other field stay; only a STATIC
		/// object goes through PlacedObjectCollison, a flying one moves on as it was, and the routine answers "not gone". So
		/// the same object gets the new id, the record keeps its place, heading, speed, vertical speed and hp (its quality at
		/// rest), and the picture is made anew. FIRE (the lava) takes a pile of debris away and puts up the smoke one time in
		/// four over anything else (UWObjectDamageRules.DecideRemains). A potion or scroll keeps its spell in the pile - the
		/// exploit of UWObjectDamageRules.DebrisLosesSpellApplied, dropped under that deviation.
		///
		/// A bag, box or pouch is left alone, as StrikeThing has done since 2026-10-06 (the original spills it or the culling
		/// test spares it, UWObjectDamageRules.DestroyedBagIsSpared; neither is built for a thing in flight), and so is a chest
		/// or a barrel (spilled by UseCont in the original). Until 2026-11-07 a thing its own impact destroyed was simply gone,
		/// contents and all: a thrown potion vanished where the original leaves the pile.
		/// </summary>
		public bool BecomeDebrisInFlight(UWFlight pOFlight, int piDamageType)
		{
			if (pOFlight == null || pOFlight.Record == null)
				return false;

			UWMobileRecord lORecord = pOFlight.Record;

			if (UWObjectDamageRules.SpillsWhenDestroyed(lORecord.ItemId) || UWObjectDamageRules.IsUsedWhenDestroyed(lORecord.ItemId))
				return false;

			// The second game's djinn bottle (remove_object's own branch): absorbed it is gone, otherwise plain debris.
			UWDjinnRulesUw2.BottleOutcome leBottle = mIHost.BottleBroken(lORecord.ItemId, lORecord.TileX, lORecord.TileY);
			UWObjectDamageRules.Remains lORemains = leBottle == UWDjinnRulesUw2.BottleOutcome.Absorbed ? UWObjectDamageRules.Remains.Gone
				: leBottle != UWDjinnRulesUw2.BottleOutcome.NotTheBottle ? UWObjectDamageRules.Remains.Debris
				: UWObjectDamageRules.DecideRemains(lORecord.ItemId, piDamageType);

			fEndFlight(lORecord);

			DataImport lOData = mIHost.Data;

			if (lORemains == UWObjectDamageRules.Remains.Gone || lOData == null)
				return true;

			// put_effect(obj, 8, ...): the smoke where the thing is, placed like the blast's (UWTileBlast.fDestroy).
			if (lORemains == UWObjectDamageRules.Remains.DebrisWithSmoke)
				mIHost.ShowSmoke(lORecord, UWObjectDamageRules.SmokeObjectId, UWObjectDamageRules.RollSmokeSeconds());

			// The game's debris (UW1: 0xD5 or 0xD6; UW2: debris_type by the thing and the damage type). StrikeThing rolled UW1's
			// two until 2026-11-07.
			int liDebris = mIHost.Session.Game.Combat.DebrisOf(lORecord.ItemId, piDamageType, lOData);
			UWObject lOObject = lORecord.Object;

			if (lOObject == null)
				lORecord.Object = fNewObject(liDebris);
			else
			{
				if (!lOObject.HasQuantity)
				{
					lOObject.Link = 0;

					if (lOObject.Contents != null)
						lOObject.Contents.Clear();
				}

				lOObject.ID = (ushort)liDebris;

				UWObjectDamageRules.DropCarriedSpell(lOObject, lOData.CommonObjectProperties);
				UWObjectAppearance.Apply(lOObject, lOData.Textures, null);
			}

			// The debris's hit points: the first game writes the hp of before the step back (the motion core does it after the
			// impact), the second keeps remove_object's 0x28 (DAMAGE.C:178-180).
			if (!mIHost.Session.Game.Motion.ImpactWearUndone)
				lORecord.Hp = mIHost.Session.Game.Combat.DebrisQuality;

			fSpawnFlight(lORecord, pOFlight.BaseDamage, pOFlight.DamageType, pOFlight.ImpactId, pOFlight.Shooter, pOFlight.Launcher,
				false, pOFlight.FromLevelData);

			return false;
		}

		// ------------------------------------------------- The hits (MissileAttackHit_seg022_14BF)

		/// <summary>Who the hit is charged to: the owner byte, as damage_critter takes it from last_hit
		/// (UWMissileHitRules.AttackerOf): 1 the player, a creature's index, 0 nobody - a trap's. For a flight read from the
		/// level data since 2026-10-19; for every flight since the same day (the user's decision "as the original": a trap's
		/// missile was charged to the player until then, the launching creature or the player otherwise - what the launch
		/// writes into the byte).</summary>
		private static int fAttackerIndex(UWFlight pOFlight)
		{
			return UWMissileHitRules.AttackerOf(pOFlight.Record.Owner);
		}

		/// <summary>The base the hit rolls: the launch's, or for a flight read from the level data the record's
		/// (UWPlayerAttack.GetMissileHitBaseDamage, missile_newhit at the hit, with the player's Missile skill for his own).</summary>
		private int fBaseDamage(UWFlight pOFlight)
		{
			if (!pOFlight.FromLevelData)
				return pOFlight.BaseDamage;

			UWPlayerVitals lOVitals = mIHost.PlayersVitals;

			return UWPlayerAttack.GetMissileHitBaseDamage(mIHost.Data, pOFlight.Record.ItemId, pOFlight.Record.Owner,
				lOVitals != null ? lOVitals.GetSkill(UWPlayerData.Skill.Missile) : 0);
		}

		/// <summary>The missile's COMOBJ height, the top of its box over its z.</summary>
		private int fHeight(UWFlight pOFlight)
		{
			return fEntry(pOFlight.Record.ItemId).Height;
		}

		/// <summary>
		/// THE MISSILE'S DAMAGE ON ITS TARGET: the one place a missile hurts what it struck - a creature's or an object's body,
		/// or the player (cleanup step 3.5, 2026-10-17). The armour is already off (UWAttackResolution.Missile; the player's and
		/// the easy halving are the damage pipeline's); the callers keep their order around it. World.Damage with a missile's
		/// blow (since step 3.3), which charges the launcher to a struck creature with the damage (cleanup step 4.8). The
		/// outcome's blow (UWAttackOutcome.Blow) since cleanup step 4.9b (2026-10-18).
		/// </summary>
		private void fApplyMissileDamage(UWDamageTarget pOTarget, in UWAttackOutcome pOOutcome)
		{
			IUWWorld lIWorld = mIHost.World;

			if (lIWorld != null)
				lIWorld.Damage(pOTarget, pOOutcome.Blow);
		}

		/// <summary>The missile's hit on a defender as a blow's (missile_thwack -> do_damage): UWAttackResolution.Missile with the
		/// flight's base, type and launcher - the dice ROLLED HERE, at the hit, after the part was picked, as do_damage rolls
		/// them (since cleanup step 4.9b, 2026-10-18, by the user's decision to follow the original; at the launch until then).</summary>
		private UWAttackOutcome fResolveHit(UWFlight pOFlight, IUWAttackDefender pIDefender, int piPart, int piTargetObjectId = -1)
		{
			return UWAttackResolution.Missile(fBaseDamage(pOFlight), pOFlight.DamageType, fAttackerIndex(pOFlight), pIDefender, piPart,
				pOFlight.Record.Owner, piTargetObjectId);
		}

		/// <summary>The missile strikes a creature: the target's armour of the part hit, the hit effect, the eyes for the
		/// player's own. The creature stays (false).</summary>
		public bool StrikeCreature(UWFlight pOFlight, UWCreatureActor pOActor)
		{
			if (!UWMissileHitRules.HurtsWhatItHits(pOFlight.Record.ItemId) || !fDamageCreature(pOFlight, pOActor))
				return false;

			// missile_newhit's loner bit after a creature: a homing dart ends with its next step (UWHomingDartRules).
			pOFlight.Record.Loner = true;

			if (!UWMissileHitRules.Detonates(pOFlight.Record.ItemId))
				fShowImpact(pOFlight, false);

			return false;
		}

		/// <summary>
		/// A CREATURE WALKS INTO A MISSILE (2026-10-19, the user's decision "as the original"): its own motion step meets a
		/// flying or hanging missile, and do_objhit uses the usable missile on the creature as the mover - UseObj runs
		/// missile_newhit with the creature as what it hit (UnderworldExhumed motion/OBJPHYS.C:141-200, obj/USEITEMS.C:90-92,
		/// OBJPHYS.C:102-132), the same hit as the missile's own (missile_thwack -> do_damage): the part, the dice of the base,
		/// the armour, the two sounds, the trace, charged to the missile's owner byte (AttackerOf - the player's arrow gives him
		/// the experience of a kill and sets off the kin alarm). On every step that meets it, as the core's marking allows - a
		/// creature is not stopped by the mobile mark (UWMotionCore.CollideObjects). The missile flies on (bounce_obj, the
		/// host's PushObject), so no impact picture here, as for the player walking into one (HitPlayerWalkingIn). Until then
		/// the creature passed through it unhurt.
		/// </summary>
		public void HitCreatureWalkingIn(UWFlight pOFlight, UWCreatureActor pOActor)
		{
			if (pOFlight == null || pOFlight.Record == null
				|| !UWMissileHitRules.HurtsWhoWalksIntoIt(pOFlight.Record.ItemId, fEntry(pOFlight.Record.ItemId).UsedWhenThrown))
				return;

			fDamageCreature(pOFlight, pOActor);
		}

		/// <summary>The missile's hit on a creature without the impact picture - StrikeCreature's and HitCreatureWalkingIn's.
		/// False when nothing was struck (no creature, or a body that takes no blows).</summary>
		private bool fDamageCreature(UWFlight pOFlight, UWCreatureActor pOActor)
		{
			// A DYING CREATURE IS STRUCK TOO (cleanup step 4.12c, 2026-10-19, the user's decision "as the original"): the
			// missile's collision finds it in its tile list until frame 3 and missile_thwack has no dying test (UnderworldExhumed
			// combat/COMBAT.C:756-779, critter/AI.C:1135-1140) - the sounds, the damage and the trace as on a living one. The
			// body's one rule (UWDamageable.TakesBlows); until then a destroyed body was passed over here.
			if (pOActor == null || !mIHost.CreatureTakesBlows(pOActor))
				return false;

			int liBottom = pOFlight.Record.ZPos;
			int liTop = pOFlight.Record.ZPos + fHeight(pOFlight);

			// THE PART PICKED ONCE (missile_thwack, UnderworldExhumed combat/COMBAT.C:772): its armour (the creature as the
			// defender of UWAttackResolution.Missile) and the blood's height both take it - since cleanup step 4.9b (2026-10-18,
			// by the user's decision to follow the original); until then the armour and the effect each picked their own.
			int liPart = pOActor.PickMissilePart(liBottom, liTop);
			UWAttackOutcome lOOutcome = fResolveHit(pOFlight, pOActor, liPart);

			// TWO HIT SOUNDS (2026-10-12; ours played none): missile_thwack plays effect 4 on the struck mobile, then do_damage
			// plays it again louder by the damage before the armour (UnderworldExhumed combat/COMBAT.C).
			mIHost.PlaySoundAtCreature(pOActor, UWSoundEffectId.HitCritter, 0);

			if (mIHost.Session.Game.Combat.MissileDamageSounds)
				mIHost.PlaySoundAtCreature(pOActor, UWSoundEffectId.HitCritter, lOOutcome.HitVolume);

			fApplyMissileDamage(mIHost.CreatureTarget(pOActor), lOOutcome);

			// NO TRACE WHEN THE ARMOUR SWALLOWS IT: do_damage (COMBAT.C) returns before the blood or the flash when the damage
			// after the armour is 0, as the blows already do here. A resistance does not count: it is asked later, in
			// damage_item, so a ghost struck by acid still flashes (per user's question, 2026-10-13). Ours showed it always until
			// then. (UWAttackOutcome.LeavesTrace, the rule of UWMissileHitRules.LeavesTrace.)
			if (lOOutcome.LeavesTrace)
				mIHost.ShowCreatureHit(pOActor, liPart, lOOutcome.Damage, (liBottom + liTop) / 2);

			if (pOFlight.PlayersOwn && pOFlight.Shooter != null && lOOutcome.LeavesTrace)
				mIHost.ReportCreatureHit(pOFlight, pOActor);

			return true;
		}

		/// <summary>The missile strikes the player: less the armour of the part hit and halved on the easy difficulty, whoever
		/// fired it (see fDamagePlayer).</summary>
		public bool StrikePlayer(UWFlight pOFlight)
		{
			if (!UWMissileHitRules.HurtsWhatItHits(pOFlight.Record.ItemId))
				return false;

			fDamagePlayer(pOFlight);
			pOFlight.LastPlayerHitTick = mIHost.Session.Schedule.Now;

			// The player is a creature too (missile_newhit's loner bit).
			pOFlight.Record.Loner = true;

			if (!UWMissileHitRules.Detonates(pOFlight.Record.ItemId))
				fShowImpact(pOFlight, false);

			return false;
		}

		private void fDamagePlayer(UWFlight pOFlight)
		{
			if (!mIHost.TryGetPlayerDefender(out IUWAttackDefender lIDefender, out int liFeetZ, out int liBodyHeightZ))
				return;

			// EVERY MISSILE HIT ON THE PLAYER goes missile_newhit -> missile_thwack -> do_damage (UnderworldExhumed
			// motion/OBJPHYS.C, combat/COMBAT.C): the armour of the part hit comes off (the player is Creature[63] there) and the
			// easy difficulty halves what is left, whoever fired it and whatever its type. Until 2026-10-12 ours halved only a
			// creature's arrow, bolt or stone - a mage's fireball or lightning bolt hit an easy player in full - and the player's
			// own rebounding missile skipped armour and halving.
			int liPart = UWMissileHitRules.PickPlayerBodyPart(liFeetZ, liBodyHeightZ, pOFlight.Record.ZPos, fHeight(pOFlight));

			// THE HIT AS A BLOW'S (missile_thwack -> do_damage): UWAttackResolution.Missile with the player as the defender
			// (cleanup step 4.9, 2026-10-18) - no check; the dice of the flight's base rolled here, after the part (since cleanup
			// step 4.9b, the same day; at the launch until then); the volume from the damage before the armour.
			UWAttackOutcome lOOutcome = fResolveHit(pOFlight, lIDefender, liPart);

			// Effect 3 twice: missile_thwack's, then do_damage's louder by the damage before the armour (COMBAT.C; ours played
			// the first alone until 2026-10-12).
			IUWPresentation lIPresentation = mIHost.World != null ? mIHost.World.Presentation : null;

			if (lIPresentation != null)
			{
				lIPresentation.PlaySoundAtPlayer(UWSoundEffectId.HitPlayer);
				lIPresentation.PlaySoundAtPlayer(UWSoundEffectId.HitPlayer, lOOutcome.HitVolume);
			}

			// THE REST IS THE DAMAGE PIPELINE'S since cleanup step 4.2 (2026-10-17; the request is UWDamageRequest.Missile): the
			// armour of the part and the easy halving (nothing left, nothing further); A CREATURE'S MISSILE starts the combat
			// music like its blow - damage_critter (critter/AI.C) finds the shooter in the missile's last_hit and picks
			// MUSIC_DANGER or MUSIC_COMBAT for the player, damage or not (2026-10-12; ours played nothing); THE PLAYER'S OWN
			// (last_hit 1) gets MUSIC_FOE_HURT or MUSIC_COMBAT, a trap's (last_hit 0) none - by the record's owner byte,
			// UWMissileHitRules.MusicFor (per user on the original, 2026-10-19: his own frozen arrow started the music); every
			// missile shakes the view (COMBAT.C missile_thwack -> do_damage, C5, 2026-10-12; a trap's too since 2026-10-19 - its
			// fromwho is its last_hit 0, not -1), the shake's level taken before the easy halving. (The outcome's blow carries
			// UWDamageRequest.Missile.)
			fApplyMissileDamage(UWDamageTarget.ThePlayer, lOOutcome);
		}

		/// <summary>The missile strikes a lying or standing object - a door, a chest: its damage whole, the flash and the sound
		/// every struck object gets. The orb rock smashes Tybal's orb; true then, the orb is gone. THE HIT AS A BLOW'S on a thing
		/// since cleanup step 4.9b (2026-10-18; UWAttackResolution.Missile, UWAttackResolution.ObjectDefender): no part, no
		/// armour - do_damage subtracts armour for creatures only, and the body of a thing holds 0, which ours subtracted until
		/// then.</summary>
		public bool StrikeObject(UWFlight pOFlight, UWObject pOObject)
		{
			if (pOObject == null || mIHost.World == null)
				return false;

			if (UWMissileHitRules.IsOrbRock(pOFlight.Record.ItemId))
				return UWMissileHitRules.SmashesOrb(pOFlight.Record.ItemId, pOObject.ID) && mIHost.SmashOrb(pOFlight, pOObject);

			if (!UWMissileHitRules.HurtsWhatItHits(pOFlight.Record.ItemId))
				return false;

			UWAttackOutcome lOOutcome = fResolveHit(pOFlight, UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart, pOObject.ID);

			if (mIHost.TryGetObjectTarget(pOObject, out UWDamageTarget lOTarget))
				fApplyMissileDamage(lOTarget, lOOutcome);

			// A struck object always flashes and sounds (effect 4 at the object), armour or not.
			// THE FLASH AT THE MISSILE'S HEIGHT: missile_thwack sets hitz to the missile's z plus half its height and do_damage
			// puts the flash there - for a door no lower than its own z + 2 (COMBAT.C). Ours put it at the object's own position
			// until 2026-10-13 (per user).
			int liHitZ = UWMissileHitRules.ObjectFlashZ(pOFlight.Record.ZPos, fHeight(pOFlight), mIHost.IsShownDoor(pOObject),
				pOObject.ZPos);

			if (pOFlight.Shooter != null)
				mIHost.ReportObjectHit(pOFlight, pOObject, liHitZ);

			// Only do_damage's sound for a static object (missile_thwack plays its own for the player and a mobile), louder by
			// the damage before the armour (since 2026-10-12).
			if (mIHost.Session.Game.Combat.MissileDamageSounds)
				mIHost.PlaySoundAtObject(pOFlight, pOObject, UWSoundEffectId.HitCritter, lOOutcome.HitVolume);

			if (!UWMissileHitRules.Detonates(pOFlight.Record.ItemId))
				fShowImpact(pOFlight, false);

			return false;
		}

		// ------------------------------------------------- The blast and the impact

		/// <summary>DetonateProjectile at rest: the blast of a detonating missile on the tile, its picture and its sound.</summary>
		public void ApplyBlast(UWFlight pOFlight, int piTileX, int piTileY, int piOwner)
		{
			IUWWorld lIWorld = mIHost.World;

			if (lIWorld == null)
				return;

			if (UWObjectDamageRules.TryGetBlast(pOFlight.Record.ItemId, out int liCount, out int liRange, out int liType))
			{
				int liAttacker = piOwner == 1 ? UWCritterBrain.PlayerIndex : piOwner > 1 ? piOwner : UWBlow.NoBlastAttacker;

				lIWorld.StrikeTile(new UWTilePos(piTileX, piTileY), liCount, liRange, liType, liAttacker);
			}

			fShowImpact(pOFlight, true);
		}

		/// <summary>The impact picture of a missile that has one - at the flight's picture after a strike, at its record after
		/// the blast - and the player's own impact sound (SpawnImpactAnimo_seg022_2D2 plays effect 7 only for the player's).</summary>
		private void fShowImpact(UWFlight pOFlight, bool pbAtRecord)
		{
			if (mIHost.World == null || pOFlight.ImpactId < 0)
				return;

			mIHost.ShowImpact(pOFlight, pOFlight.ImpactId, ImpactSeconds, pbAtRecord);

			// THE FIREBALL'S FLAMES: mts_doanim turns the fireball into the explosion and adds fireball_effect's three to five
			// flames around it, in the struck tile (per user on the original, 2026-10-13: the impact is several animated parts;
			// ours showed the one).
			if (pOFlight.ImpactId == UWExplosionRules.ExplosionObjectId && pOFlight.Record != null)
			{
				UWMobileRecord lORecord = pOFlight.Record;
				IUWPresentation lIPresentation = mIHost.World.Presentation;

				foreach (UWExplosionRules.Flame lOFlame in UWExplosionRules.ScatterFlames(pOFlight.ImpactId,
					lORecord.XPos & 7, lORecord.YPos & 7, lORecord.ZPos))
				{
					if (lIPresentation != null)
						lIPresentation.ShowEffect(lOFlame.ObjectId, new UWSpot(new UWTilePos(lORecord.TileX, lORecord.TileY),
							lOFlame.FineX, lOFlame.FineY, lOFlame.ZPos), UWExplosionRules.LengthToSeconds(lOFlame.LengthTicks),
							lOFlame.StartFrame);
				}
			}

			// The game's own (IUWCombatVariant.OwnMissileImpactSound): the first game's effect 7, the second none.
			int liSound = mIHost.Session != null ? mIHost.Session.Game.Combat.OwnMissileImpactSound : UWSoundEffectId.SpellImpact;

			if (pOFlight.PlayersOwn && liSound != UWAttackResolution.NoSound)
				mIHost.PlaySoundAtFlight(pOFlight, liSound, pbAtRecord);
		}

		// ------------------------------------------------- The player walking into a missile

		/// <summary>
		/// The player can still walk into his own missile from behind (per user on the original, 2026-09-05: damage, and it
		/// flies on). SINCE 2026-10-19 (the user's decision "as the original") THE CORE'S MEETING STRIKES: his motion step meets
		/// the missile, do_objhit uses it on him (WalkedInto, here) and bounce_obj pushes it on in his heading at the speed
		/// 0xEB, with no vertical speed - his record's mass is 0 (PN.mass is never set; UnderworldExhumed motion/
		/// OBJPHYS.C:69-95, PLAYMOVE.C:391-397) - so it flies on ahead of him (the host's PushObject). A missile of no mass
		/// (fireball, lightning, acid, magic missile) is not pushed.
		///
		/// What counts is the TOUCH: EVERY MEETING STRIKES, at the fixed rate UWMissileHitRules.WalkInHitIntervalTicks (since
		/// 2026-10-19 evening: per user on the original, pressing against his frozen arrow hurt again and again, and fast -
		/// do_objhit runs on every motion step). Without the freeze the push sends the missile off after the first hit, which
		/// is the once-per-touch the user saw on 2026-09-05. The bounce is the core's: the collision stops or deflects him. The
		/// touch begins with the core's meeting and ends when he is out of reach (UWMobileWorld.UpdatePlayerTouch,
		/// UWMissileHitRules.InTouchReach).
		///
		/// ALSO WHILE IT HANGS IN FREEZE TIME (2026-10-19): per user on the original, walking into his own arrow shot during
		/// Freeze Time hurt him (UnderworldExhumed motion/OBJPHYS.C:139-200 -> obj/USEITEMS.C:90-92 missile_newhit), however
		/// far it has flown. What keeps the launch itself from counting is the contact at the start (TouchingPlayer, set when
		/// the flight begins): only a touch that begins later strikes.
		///
		/// ANY MISSILE, NOT ONLY HIS OWN (2026-10-19, the user's decision "as the original"): do_objhit uses every usable
		/// missile (COMOBJ byte 6 bit 1, 0x10-0x17) the player's motion meets on him, whoever fired it
		/// (UWMissileHitRules.HurtsWhoWalksIntoIt). The hit is charged to its owner (UWMissileHitRules.AttackerOf), and the
		/// music follows the owner byte (UWMissileHitRules.MusicFor).
		/// </summary>
		public void HitPlayerWalkingIn(UWFlight pOFlight)
		{
			if (pOFlight == null || pOFlight.Record == null
				|| !UWMissileHitRules.HurtsWhoWalksIntoIt(pOFlight.Record.ItemId, fEntry(pOFlight.Record.ItemId).UsedWhenThrown))
				return;

			// The contact at the launch does not strike; every later meeting does, at the fixed rate.
			if (pOFlight.TouchingPlayer)
				return;

			long llNow = mIHost.Session.Schedule.Now;

			if (!UWMissileHitRules.WalkInHitDue(llNow, pOFlight.LastPlayerHitTick))
				return;

			fDamagePlayer(pOFlight);
			pOFlight.LastPlayerHitTick = llNow;
		}
	}
}
