using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PICTURE AND THE SOUND OF THE MOTION (cleanup plan 2, phase G step G-f3b, 2026-12-19; D143 (a)): what the session's
	/// motion shows - a flight's picture and its step time, the sounds and effects of a launch, an impact, a landing and a hit,
	/// the splash, the hit report to the shooter. The Unity side's is UWMotionHost; without one the flights fly and strike all
	/// the same.
	/// </summary>
	public interface IUWMotionPresentation
	{
		/// <summary>A flight took a step of its motion (its phase changed): the picture's step time.</summary>
		void FlightStepped(UWFlight pOFlight);

		/// <summary>A flight's picture goes (its flight ended or the level's things went).</summary>
		void EndView(UWFlight pOFlight);

		/// <summary>A new flight's picture.</summary>
		void ShowFlight(UWFlight pOFlight);

		void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows);

		void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord);

		void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord);

		void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds);

		void PlaySoundAtCreature(UWCreatureActor pOActor, int piSound, int piVolume);

		void ShowCreatureHit(UWCreatureActor pOActor, int piPart, int piDamage, int piMissileZ);

		/// <summary>The shooter's report of a spell's hit on a creature (the spell's picture at its body).</summary>
		void ReportCreatureHit(UWFlight pOFlight, UWCreatureActor pOActor);

		/// <summary>The shooter's report of a hit on an object (its picture's place at the hit's height).</summary>
		void ReportObjectHit(UWFlight pOFlight, UWObject pOObject, int piHitZ);

		void PlaySoundAtObject(UWFlight pOFlight, UWObject pOObject, int piSound, int piVolume);

		/// <summary>A sound at an eighth of the level, on its floor (the motion's landing and bounce).</summary>
		void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume);

		/// <summary>A sound at a thing in flight's record.</summary>
		void PlaySoundAtRecord(int piSound, UWMobileRecord pORecord, int piVolume);

		/// <summary>An effect's picture at a record for its length in frames (the homing dart's trail).</summary>
		void ShowEffectAtRecord(int piEffectObjectId, UWMobileRecord pORecord, int piFrames);

		/// <summary>The splash's picture where a thing fell into water (the sound is the core's).</summary>
		void ShowSplash(UWMobileRecord pORecord);
	}

	/// <summary>
	/// WHAT THE MOTION STILL ASKS OF THE SCENE (cleanup plan 2, phase G step G-f3b, D147 (a), 2026-12-19): the rules the session's
	/// motion cannot carry out without Unity's world yet - the level's world for the missiles, taking a thing out of the world
	/// and laying a landed one down (the world edit and the placement, D148 (a)), the second game's plates, the front end's
	/// shooter, the orb, the djinn's oil and bottle, the talisman in the lava. UWMotionHost answers it; the list shrinks in
	/// G-f3c (the world's core) and later steps (the shooter, the orb). Without one the motion skips them.
	/// </summary>
	public interface IUWMotionScene
	{
		/// <summary>The player's missile host as the shooter of his flights (the front end's).</summary>
		object PlayersShooter { get; }

		UWPlayerVitals PlayersVitals { get; }

		/// <summary>The thrown orb rock on the orb (UWItemTargetUse.SmashOrb with the first game's player).</summary>
		bool SmashOrb(UWFlight pOFlight, UWObject pOOrb);

		UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY);

		/// <summary>mob_to_static's do_filanium after a splash (the second game's djinn quest).</summary>
		void OilInWater(UWObject pOObject, int piTileX, int piTileY);

		/// <summary>A talisman in the lava (UWEndgameRules.TalismanInLava with its flame).</summary>
		bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY);
	}

	/// <summary>
	/// THE MOTION CORES ARE THE SESSION'S (cleanup plan 2, phase G step G-f3b, 2026-12-19): the mobile world (the bodies of a
	/// tile, the transient indices, the flights' list, the probes, the queues), the flights' motion, the missiles' rules, the
	/// creatures' motion, their route and traverse - made by the level build once its data is there and kept for the
	/// session (a level's build forgets the flights, which stay in their level's data). Until G-f3b UWMotionHost, a component
	/// of the level object, made and owned them and answered their hosts; it is their picture now (IUWMotionPresentation) and,
	/// until G-f3c, the scene they still ask (IUWMotionScene).
	///
	/// This class answers the four hosts from the session: the level and its index (UWSessionWorld), the game's data, the
	/// player's motion, vitals and defender (UWSessionPlayer), the creatures' actors and bodies, the critter clock, the
	/// random.
	/// </summary>
	public sealed class UWSessionMotion : IUWMobileWorldHost, IUWMotionWorld, IUWMobileObjectHost, IUWMissileWorldHost
	{
		/// <summary>A creature target with no actor's body (the struck creature is gone).</summary>
		private static readonly object NoBody = new object();

		private readonly UWGameSession mOSession;

		private readonly DataImport mOData;

		public UWSessionMotion(UWGameSession pOSession, DataImport pOData)
		{
			mOSession = pOSession;
			mOData = pOData;
			Mobile = new UWMobileWorld(this, this);
			ObjectMotion = new UWMobileObjectMotion(this, this, pOData.CommonObjectProperties);
			Missiles = new UWMissileWorld(this);
			TileRoute = new UWTileRoute();
			TileTraverse = new UWTileTraverse(this, pOData.CommonObjectProperties, TileRoute);
			CreatureMotion = new UWCreatureMotion(this, pOData.CommonObjectProperties);

			// A peaceful creature in the second game's castle walks through the player (UWCreaturePass).
			CreatureMotion.Core.PassesThrough = PassesThrough;
		}

		/// <summary>The picture and the sound; null without them.</summary>
		public IUWMotionPresentation Presentation { get; set; }

		/// <summary>What the motion still asks of the scene (D147 (a)); null without one.</summary>
		public IUWMotionScene Scene { get; set; }

		/// <summary>The data the motion was made with.</summary>
		public DataImport Data => mOData;

		/// <summary>The core's mobile world: bodies, indices, flights, probes, queues.</summary>
		public UWMobileWorld Mobile { get; }

		/// <summary>The flying objects' motion (UWMobileObjectMotion).</summary>
		public UWMobileObjectMotion ObjectMotion { get; }

		/// <summary>The missiles' rules: the launches, the hits, the blast, the walk-in.</summary>
		public UWMissileWorld Missiles { get; }

		/// <summary>The creatures' tile routes (the straight line and the path search of UW.EXE).</summary>
		public UWTileRoute TileRoute { get; }

		public UWTileTraverse TileTraverse { get; }

		/// <summary>The creatures' motion on the same world: UWCreatureActor's RunMotion steps its record on it.</summary>
		public UWCreatureMotion CreatureMotion { get; }

		/// <summary>The pass test for the cores that move the player and the creatures (UWMobileWorld.PassesThrough).</summary>
		public System.Func<int, UWMotionBody, bool> PassesThrough => Mobile.PassesThrough;

		/// <summary>THE ENGINE'S MODERN MOTOR (IUWModernMotor; decision D3, phase C step 8: float by design, every engine keeps
		/// its own, outside the rules): the engine sets how one is made on this world (Unity's UWCharacterMotor, put in by
		/// UWMotionHost when it takes the motion).</summary>
		public System.Func<IUWMotionWorld, UWCommonObjectProperties, IUWModernMotor> ModernMotors { get; set; }

		/// <summary>The modern motor on this world, by the engine's maker; none is an error (the modern scheme needs one).</summary>
		public IUWModernMotor CreateModernMotor(UWCommonObjectProperties pOProperties)
		{
			if (ModernMotors == null)
				throw new System.InvalidOperationException("The session's motion has no maker of the modern motor (UWSessionMotion.ModernMotors).");

			return ModernMotors(this, pOProperties);
		}

		// ------------------------------------------------- The flights at the frame

		/// <summary>A flight took a step: its picture's step time.</summary>
		public void FlightStepped(UWFlight pOFlight)
		{
			Presentation?.FlightStepped(pOFlight);
		}

		private void fEndView(UWFlight pOFlight)
		{
			Presentation?.EndView(pOFlight);
		}

		/// <summary>The flight of this record is over: out of the list, its picture gone.</summary>
		public void EndFlight(UWMobileRecord pORecord)
		{
			Mobile.EndFlight(pORecord, false, fEndView);
		}

		/// <summary>The level is left or built anew: the flights' records stay in that level's InFlight and fly on when the
		/// player comes back (UWMissileWorld.ResumeFlights); their pictures go with the old level's.</summary>
		public void ForgetFlights()
		{
			Mobile.ForgetFlights();
		}

		/// <summary>The level's things in flight wiped with every object (Armageddon): their pictures go too.</summary>
		public void EndAllFlights()
		{
			Mobile.EndAllFlights(fEndView);
		}

		// ------------------------------------------------- IUWMobileWorldHost

		public UWLevel Level => mOSession.World.CurrentLevel;

		public UWGameSession Session => mOSession;

		public UWCommonObjectProperties Properties => mOData.CommonObjectProperties;

		public UWTerrain Terrain => mOData.Terrain;

		private UWPlayerMotion fPlayerMotion => mOSession.PlayerState.Motion;

		/// <summary>The player's body: his motion's params block says where he is; before it none (G-c3).</summary>
		public bool TryGetPlayerBody(out int piTileX, out int piTileY, out UWMotionBody pOBody)
		{
			UWPlayerMotion lOMotion = fPlayerMotion;

			if (lOMotion == null)
			{
				piTileX = -1;
				piTileY = -1;
				pOBody = default;

				return false;
			}

			piTileX = lOMotion.TileX;
			piTileY = lOMotion.TileY;
			pOBody = lOMotion.Body;

			return true;
		}

		/// <summary>The player's eighths (his params block's X and Y &gt;&gt; 5) and feet; false before his motion.</summary>
		public bool TryGetPlayerEighths(out int piX8, out int piY8, out int piFeetZ)
		{
			UWPlayerMotion lOMotion = fPlayerMotion;

			if (lOMotion == null)
			{
				piX8 = 0;
				piY8 = 0;
				piFeetZ = 0;

				return false;
			}

			UWMotionParams p = lOMotion.Params;

			piX8 = p.X >> 5;
			piY8 = p.Y >> 5;
			piFeetZ = lOMotion.FeetZPos;

			return true;
		}

		// ------------------------------------------------- IUWMotionWorld

		public bool TryGetTile(int piTileX, int piTileY, out int piType, out int piFloorNibble, out int piTerrain)
		{
			return Mobile.TryGetTile(piTileX, piTileY, out piType, out piFloorNibble, out piTerrain);
		}

		public void GetBodiesInTile(int piTileX, int piTileY, List<UWMotionBody> pOInto)
		{
			Mobile.GetBodiesInTile(piTileX, piTileY, pOInto);
		}

		/// <summary>The original's rand, 0..0x7FFF, from the session's generator.</summary>
		public int Random()
		{
			return mOSession.Random.Next(UWOriginalRandom.Range);
		}

		/// <summary>A mover walked into something usable: a flying missile strikes it (UWMissileWorld.WalkedInto, do_objhit
		/// as the original), what is no flight is a rune.</summary>
		public void UseOnMover(int piOtherIndex, int piMoverIndex, int piHitTileX, int piHitTileY)
		{
			if (!Missiles.WalkedInto(piOtherIndex, piMoverIndex))
				Mobile.QueueRune(piOtherIndex, piMoverIndex);
		}

		/// <summary>A mover's box met a move trigger: queued for after the motion (UWMobileWorld.TriggerMove).</summary>
		public int TriggerMove(int piMoverIndex, int piOtherIndex, int piHitTileX, int piHitTileY)
		{
			return Mobile.TriggerMove(piMoverIndex, piOtherIndex);
		}

		/// <summary>A flight struck the player, a creature or a lying object (UWMissileWorld.MissileHits).</summary>
		public bool MissileHits(int piMoverIndex, int piOtherIndex, int piMoverTileX, int piMoverTileY)
		{
			return Missiles.MissileHits(piMoverIndex, piOtherIndex);
		}

		/// <summary>
		/// The momentum transfer (seg029_29EE_3, bounce_obj): a creature's actor takes the heading, the speed and the vertical
		/// speed; a thing in flight takes them into its record (it flies on ahead, from its next step on); a lying object is
		/// KNOCKED LOOSE - a flight again with the transferred motion and no gravity bit, out of the world until it rests.
		/// </summary>
		public void PushObject(int piOtherIndex, int piHeading, int piSpeed, int piVz, int piHitTileX, int piHitTileY)
		{
			UWCreatureActor lOActor = UWMobileWorld.IsCreatureIndex(piOtherIndex) ? mOSession.World.Actors.AtIndex(piOtherIndex) : null;

			if (lOActor != null)
			{
				lOActor.Push(piHeading, piSpeed, piVz);

				return;
			}

			UWFlight lOFlight = Mobile.FlightAt(piOtherIndex);

			if (lOFlight != null)
			{
				// The record turns; the picture follows at the flight's next step - while Freeze Time holds it the arrow
				// stays as it is (per user on the original, 2026-10-19).
				UWMobileObjectMotion.Push(lOFlight.Record, piHeading, piSpeed, piVz);

				return;
			}

			UWObject lOObject = UWMobileWorld.IsStaticIndex(piOtherIndex) ? Mobile.StaticObjectAt(piOtherIndex) : null;

			if (lOObject == null)
				return;

			UWMobileRecord lORecord = new UWMobileRecord
			{
				Object = lOObject,
				Index = Mobile.NewFlightIndex(),
				XPos = lOObject.XPos & 7,
				YPos = lOObject.YPos & 7,
				ZPos = lOObject.ZPos & 0x7F,
				Octant = lOObject.Heading & 7,
				Hp = lOObject.Quality & 0x3F
			};

			ObjectMotion.MakeMobile(lORecord, lOObject.TileX, lOObject.TileY);

			// The write-back of the transferred params (ApplyProjectileMotion on the struck record): heading, speed byte,
			// vertical speed field; a static object's gravity is 0.
			UWMobileObjectMotion.Push(lORecord, piHeading, piSpeed, piVz);
			lORecord.GravityBit = false;
			lORecord.StaticHeading = lOObject.Heading & 7;

			// Out of the world through the session's core world (phase G step G-f3c-1; the scene's loader until then, so
			// without a scene nothing was knocked loose).
			if (!mOSession.World.OwnWorld.Remove(lOObject))
				return;

			// The thing comes back to rest as the same object and gets a fresh index then.
			Mobile.ForgetStatic(piOtherIndex);
			Missiles.KnockLoose(lORecord);
		}

		public void PlaySoundAt(int piSound, int piX8, int piY8, int piVolume)
		{
			Presentation?.PlaySoundAt(piSound, piX8, piY8, piVolume);
		}

		// ------------------------------------------------- IUWMobileObjectHost

		/// <summary>The player's feet on his motion (index 1), or a creature's object by its actor (its picture's object until
		/// G-f3b: a creature without a picture now has a spot too).</summary>
		public bool TryGetSourceSpot(int piIndex, out int piX8, out int piY8, out int piZ)
		{
			piX8 = 0;
			piY8 = 0;
			piZ = 0;

			if (piIndex == UWMobileWorld.PlayerIndex)
			{
				UWPlayerMotion lOMotion = fPlayerMotion;

				if (lOMotion == null)
					return false;

				piX8 = (lOMotion.TileX << 3) + (lOMotion.Body.XPos & 7);
				piY8 = (lOMotion.TileY << 3) + (lOMotion.Body.YPos & 7);
				piZ = lOMotion.Body.ZPos;

				return true;
			}

			UWCreatureActor lOActor = UWMobileWorld.IsCreatureIndex(piIndex) ? mOSession.World.Actors.AtIndex(piIndex) : null;
			UWObject lONpc = lOActor != null && lOActor.HasOwnData ? lOActor.Npc : null;

			if (lONpc == null)
				return false;

			piX8 = (lONpc.TileX << 3) + (lONpc.XPos & 7);
			piY8 = (lONpc.TileY << 3) + (lONpc.YPos & 7);
			piZ = lONpc.ZPos;

			return true;
		}

		public int DungeonLevel => mOSession.World.LevelIndex + 1;

		public int ClockPhase => mOSession.CritterClock.Phase;

		public void MoveToTile(UWMobileRecord pORecord, int piOldTileX, int piOldTileY, int piNewTileX, int piNewTileY)
		{
			// A flight is in no tile list; the scans ask the flights themselves.
		}

		/// <summary>The impact or the lava hurts the thing in flight (UWMissileWorld.DamageSelf).</summary>
		public bool DamageSelf(UWMobileRecord pORecord, int piDamage, int piType)
		{
			return Missiles.DamageSelf(pORecord, piDamage, piType);
		}

		public void PlaySoundAtObject(int piSound, UWMobileRecord pORecord, int piVolume)
		{
			Presentation?.PlaySoundAtRecord(piSound, pORecord, piVolume);
		}

		/// <summary>The homing dart's trail (UWHomingDartRules): the picture at the record's place for its length.</summary>
		public void ShowEffectAtObject(int piEffectObjectId, UWMobileRecord pORecord, int piFrames)
		{
			Presentation?.ShowEffectAtRecord(piEffectObjectId, pORecord, piFrames);
		}

		/// <summary>The splash's picture (the core played the water sound at the impact), then mob_to_static's do_filanium (the
		/// djinn quest's oil in the mud, the second game only).</summary>
		public void Splash(UWMobileRecord pORecord)
		{
			if (pORecord == null)
				return;

			Presentation?.ShowSplash(pORecord);
			Scene?.OilInWater(pORecord.Object, pORecord.TileX, pORecord.TileY);
		}

		public bool TalismanBurns(UWMobileRecord pORecord, int piTileX, int piTileY)
		{
			return Scene != null && Scene.TalismanBurns(pORecord, piTileX, piTileY);
		}

		/// <summary>A light source come to rest is put out (UWObjectMechanics.ExtinguishInWorld).</summary>
		public void OnDemoted(UWMobileRecord pORecord)
		{
			UWObjectMechanics.ExtinguishInWorld(pORecord.Object, mOData.Textures);
		}

		/// <summary>DetonateProjectile at rest: the blast on the tile and the explosion's picture (UWMissileWorld.Detonate).</summary>
		public int Detonate(UWMobileRecord pORecord, int piTileX, int piTileY, int piOwner)
		{
			return Missiles.Detonate(pORecord, piTileX, piTileY, piOwner);
		}

		public void Remove(UWMobileRecord pORecord)
		{
			EndFlight(pORecord);
		}

		/// <summary>mob_to_static: the flight ends, the object takes its quality, heading and place and is laid at the head of
		/// its tile's list; in the second game a thing come to rest is an arrival on the plates
		/// (IUWTrapVariant.RestingThingPlateMode).</summary>
		public void PlaceAtRest(UWMobileRecord pORecord, int piOctant, int piQuality)
		{
			Mobile.EndFlight(pORecord, true, fEndView);

			UWObject lOObject = pORecord.Object;
			UWSessionWorld lOWorld = mOSession.World;

			if (lOObject == null)
				return;

			lOObject.Quality = (ushort)(piQuality & 0x3F);
			lOObject.Heading = (ushort)(piOctant & 7);
			lOObject.TileX = pORecord.TileX;
			lOObject.TileY = pORecord.TileY;
			lOObject.XPos = (ushort)pORecord.XPos;
			lOObject.YPos = (ushort)pORecord.YPos;
			lOObject.ZPos = pORecord.ZPos;

			// Laid down through the session's placement once the level is built (phase G step G-f3c-1; the scene's loader
			// until then, so without a scene a thing come to rest stayed out of the lists).
			if (lOWorld.IsLevelBuilt && lOWorld.CurrentLevel != null)
				lOWorld.Placement.PlaceResting(lOObject, pORecord.TileX, pORecord.TileY, UWWorldEdit.Arrival.Landed);

			int liPlateMode = mOSession.Game.Traps.RestingThingPlateMode;

			// The plates under it through the core world (G-f3c-2, D155 (a); this scene's until then): the world's seat
			// makes the trap host, without one nothing fires.
			if (liPlateMode >= 0 && lOWorld.CurrentLevel != null)
				lOWorld.OwnWorld.CheckPlates(pORecord.TileX, pORecord.TileY, pORecord.ZPos, liPlateMode, UWTrapRules.Setter.Thing);
		}

		// ------------------------------------------------- IUWMissileWorldHost

		/// <summary>The session's world for the missiles' rules (UWSessionWorld.LevelWorld, the core world since G-f3c-1; the
		/// scene's UWWorld until then).</summary>
		public IUWWorld World => mOSession.World.LevelWorld;

		DataImport IUWMissileWorldHost.Data => mOData;

		public object PlayersShooter => Scene != null ? Scene.PlayersShooter : null;

		public UWPlayerVitals PlayersVitals => Scene != null ? Scene.PlayersVitals : null;

		/// <summary>THE SESSION'S PLAYER AS A DEFENDER, one answer for the creature's blow and the flight's hit (UWCreatureWorld's
		/// until G-f3b, which forwards here): his motion with his vitals, the status refreshed by the game's player host where it
		/// runs (in noclip the first game's is off: the status of the last frame), his defender, his feet and his body's height
		/// from COMOBJ.DAT (UWGlowingRockRules.PlayerBodyHeightZ).</summary>
		public bool TryGetPlayerDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ)
		{
			UWSessionPlayer lOPlayer = mOSession.PlayerState;
			UWPlayerMotion lOMotion = lOPlayer.Vitals != null ? lOPlayer.Motion : null;

			pIDefender = null;
			piFeetZ = 0;
			piBodyHeightZ = 0;

			if (lOMotion == null)
				return false;

			lOPlayer.Host?.RefreshStatus();

			pIDefender = lOPlayer.Defender;
			piFeetZ = lOMotion.FeetZPos;
			piBodyHeightZ = UWGlowingRockRules.PlayerBodyHeightZ(mOData.CommonObjectProperties);

			return true;
		}

		public void ShowFlight(UWFlight pOFlight)
		{
			Presentation?.ShowFlight(pOFlight);
		}

		public void EndView(UWFlight pOFlight)
		{
			Presentation?.EndView(pOFlight);
		}

		public void PlayLaunchSound(UWFlight pOFlight, int piSound, int piVolume, bool pbFollows)
		{
			Presentation?.PlayLaunchSound(pOFlight, piSound, piVolume, pbFollows);
		}

		public void ShowImpact(UWFlight pOFlight, int piEffectObjectId, float pfSeconds, bool pbAtRecord)
		{
			Presentation?.ShowImpact(pOFlight, piEffectObjectId, pfSeconds, pbAtRecord);
		}

		public void PlaySoundAtFlight(UWFlight pOFlight, int piSound, bool pbAtRecord)
		{
			Presentation?.PlaySoundAtFlight(pOFlight, piSound, pbAtRecord);
		}

		public void ShowSmoke(UWMobileRecord pORecord, int piEffectObjectId, float pfSeconds)
		{
			Presentation?.ShowSmoke(pORecord, piEffectObjectId, pfSeconds);
		}

		/// <summary>The actor's own body.</summary>
		public bool CreatureTakesBlows(UWCreatureActor pOActor)
		{
			return pOActor != null && pOActor.Body != null && pOActor.Body.TakesBlows;
		}

		public UWDamageTarget CreatureTarget(UWCreatureActor pOActor)
		{
			return pOActor != null && pOActor.Body != null ? UWDamageTarget.Creature(pOActor.Index, pOActor.Body) : UWDamageTarget.Creature(0, NoBody);
		}

		public void PlaySoundAtCreature(UWCreatureActor pOActor, int piSound, int piVolume)
		{
			Presentation?.PlaySoundAtCreature(pOActor, piSound, piVolume);
		}

		public void ShowCreatureHit(UWCreatureActor pOActor, int piPart, int piDamage, int piMissileZ)
		{
			Presentation?.ShowCreatureHit(pOActor, piPart, piDamage, piMissileZ);
		}

		public void ReportCreatureHit(UWFlight pOFlight, UWCreatureActor pOActor)
		{
			Presentation?.ReportCreatureHit(pOFlight, pOActor);
		}

		/// <summary>A struck thing's body by the data (UWBodies.Of): none for a creature, which is struck as one.</summary>
		public bool TryGetObjectTarget(UWObject pOObject, out UWDamageTarget pOTarget)
		{
			UWBody lOBody = pOObject != null ? mOSession.World.Bodies.Of(pOObject, null, Level) : null;

			pOTarget = lOBody != null ? UWDamageTarget.ObjectOf(null, lOBody) : default;

			return lOBody != null;
		}

		/// <summary>A door by its kind (UWObjectIds.IsDoor).</summary>
		public bool IsShownDoor(UWObject pOObject)
		{
			return pOObject != null && UWObjectIds.IsDoor(pOObject.ID);
		}

		public void ReportObjectHit(UWFlight pOFlight, UWObject pOObject, int piHitZ)
		{
			Presentation?.ReportObjectHit(pOFlight, pOObject, piHitZ);
		}

		public void PlaySoundAtObject(UWFlight pOFlight, UWObject pOObject, int piSound, int piVolume)
		{
			Presentation?.PlaySoundAtObject(pOFlight, pOObject, piSound, piVolume);
		}

		public bool SmashOrb(UWFlight pOFlight, UWObject pOOrb)
		{
			return Scene != null && Scene.SmashOrb(pOFlight, pOOrb);
		}

		public UWDjinnRulesUw2.BottleOutcome BottleBroken(int piItemId, int piTileX, int piTileY)
		{
			return Scene != null ? Scene.BottleBroken(piItemId, piTileX, piTileY) : UWDjinnRulesUw2.BottleOutcome.NotTheBottle;
		}
	}
}
