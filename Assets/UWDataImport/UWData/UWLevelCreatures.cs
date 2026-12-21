namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SCENE'S SEAT OF THE CREATURES' WORLD (cleanup plan 2, phase G step G-f3c-2, 2026-12-19; D153 (a)): what the core
	/// creatures' world (UWLevelCreatures) cannot answer itself - the blows' pictures and sounds, the talk, the music, and
	/// the eye of a remote camera. The Unity side's UWCreatureWorld is it, reached through the world's seat
	/// (IUWWorldScene.CreatureScene); without one nothing is shown, nobody talks and the theme is 0.
	/// </summary>
	public interface IUWCreatureScene
	{
		/// <summary>The tile under a remote camera's eye (the crystal ball, a trap's vision) while one looks; false without.</summary>
		bool TryGetRemoteEyeTile(out UWTilePos pOTile);

		/// <summary>A creature's blow on the player: the hit's sound, or the miss at his feet.</summary>
		void ShowBlowOnPlayer(in UWAttackOutcome pOOutcome);

		/// <summary>A creature's blow on a thing with hit points: the flash at the point (moved onto the thing's picture,
		/// D154 (a)) and the hit sound.</summary>
		void ShowBlowOnObject(UWCreatureActor pOAttacker, UWContactPoint pOPoint, int piVolume);

		/// <summary>A creature's blow on the world - a wall, a thing without hit points: the flash, no sound of its own.</summary>
		void ShowBlowOnWorld(UWCreatureActor pOAttacker, UWContactPoint pOPoint);

		/// <summary>Whether a conversation can open now (the front end's).</summary>
		bool CanTalk { get; }

		/// <summary>A creature that comes to talk opens its conversation.</summary>
		void Talk(UWNpc pONpc);

		/// <summary>The music theme playing now.</summary>
		int MusicTheme { get; }

		/// <summary>A fight is on: the combat music's mark.</summary>
		void MarkCombatMusic();
	}

	/// <summary>
	/// WHERE A CREATURE'S BLOW MET SOMETHING (G-f3c-2, D154 (a)): the data's point - absolute eighths and the height - and
	/// the thing struck, null for a wall. The seat moves a thing's point onto its picture's bounds as before; the wall's
	/// spark is find_wall_coll's eighth and height.
	/// </summary>
	public sealed class UWContactPoint
	{
		/// <summary>The thing struck, null for a wall.</summary>
		public readonly UWObject Object;

		/// <summary>The point in absolute eighths (tile * 8 + the eighth).</summary>
		public readonly int X8;

		/// <summary>The point in absolute eighths (tile * 8 + the eighth).</summary>
		public readonly int Y8;

		/// <summary>The point's height in z units.</summary>
		public readonly int ZPos;

		public UWContactPoint(UWObject pOObject, int piX8, int piY8, int piZPos)
		{
			Object = pOObject;
			X8 = piX8;
			Y8 = piY8;
			ZPos = piZPos;
		}

		/// <summary>A thing's own spot.</summary>
		public static UWContactPoint Of(UWObject pOObject)
		{
			return new UWContactPoint(pOObject, (pOObject.TileX << 3) + pOObject.XPos, (pOObject.TileY << 3) + pOObject.YPos, pOObject.ZPos);
		}
	}

	/// <summary>
	/// THE CORE CREATURES' WORLD (cleanup plan 2, phase G step G-f3c-2, 2026-12-19; D153 (a)): ICreatureWorld from the
	/// session alone - its motion, its world edit, its actors, bodies and missiles, its player - made once on the session's
	/// world (UWSessionWorld.Creatures) and handed to every actor at the level build. The melee probe and the bodies are
	/// the core's; the contact's point and name come from the data (D154 (a)), the pictures, the talk and the music go
	/// through the seat (IUWCreatureScene, null in a check). Until this step the one implementation was the Unity class
	/// UWCreatureWorld, one per UWWorld; it is now the seat.
	/// </summary>
	public sealed class UWLevelCreatures : ICreatureWorld
	{
		private readonly UWGameSession mOSession;

		private readonly UWSessionWorld mOWorld;

		public UWLevelCreatures(UWGameSession pOSession, UWSessionWorld pOWorld)
		{
			mOSession = pOSession;
			mOWorld = pOWorld;
		}

		/// <summary>The seat, through the world's (IUWWorldScene.CreatureScene).</summary>
		private IUWCreatureScene fScene => mOWorld.Scene != null ? mOWorld.Scene.CreatureScene : null;

		public IUWWorld World => mOWorld.LevelWorld;

		// ------------------------------------------------- The motion engines

		public UWCreatureMotion Motion => mOWorld.Motion != null ? mOWorld.Motion.CreatureMotion : null;

		public UWTileRoute Route => mOWorld.Motion != null ? mOWorld.Motion.TileRoute : null;

		public UWTileTraverse Traverse => mOWorld.Motion != null ? mOWorld.Motion.TileTraverse : null;

		public bool TryGetStaticObject(int piIndex, out UWObject pOObject)
		{
			pOObject = null;

			if (!UWMobileWorld.IsStaticIndex(piIndex))
				return false;

			pOObject = mOWorld.Motion != null ? mOWorld.Motion.Mobile.StaticObjectAt(piIndex) : null;

			return true;
		}

		/// <summary>The creature's record into the tile it walked on (UWWorldEdit.Move); the loader's wrapper until G-f3c-2.</summary>
		public void MoveObjectData(UWNpc pONpc, int piTileX, int piTileY)
		{
			if (pONpc != null && mOWorld.CurrentLevel != null)
				mOWorld.Edit.Move(pONpc, piTileX, piTileY);
		}

		// ------------------------------------------------- The other creatures

		public UWCreatureActor ActorOf(UWObject pOObject) => mOWorld.Actors.ActorOf(pOObject);

		// ------------------------------------------------- The player

		private UWPlayerMotion fPlayerMotion
		{
			get
			{
				UWSessionPlayer lOPlayer = mOSession != null ? mOSession.PlayerState : null;

				return lOPlayer != null && lOPlayer.Vitals != null ? lOPlayer.Motion : null;
			}
		}

		public bool HasPlayer => fPlayerMotion != null;

		/// <summary>The player's body height in z units for the creatures' sight and reach (UWGlowingRockRules), from the
		/// session's data; the Unity class asked the scene's loader until G-f3c-2.</summary>
		public int PlayerBodyHeightZ => UWGlowingRockRules.PlayerBodyHeightZ(mOWorld.Data != null ? mOWorld.Data.CommonObjectProperties : null);

		public CritterTarget SnapshotPlayer()
		{
			CritterTarget lOTarget = new CritterTarget();
			UWPlayerMotion lOMotion = fPlayerMotion;

			if (lOMotion == null)
				return lOTarget;

			UWSessionPlayer lOPlayer = mOSession.PlayerState;
			UWPlayerVitals lOVitals = lOPlayer.Vitals;

			lOTarget.Exists = true;
			lOTarget.Index = UWCritterBrain.PlayerIndex;
			lOTarget.IsPlayer = true;
			lOTarget.IsCreature = true;
			lOTarget.ItemId = UWCritterBrain.PlayerItemId;
			lOTarget.X = (lOMotion.TileX << 3) | ((lOMotion.Params.X >> 5) & 7);
			lOTarget.Y = (lOMotion.TileY << 3) | ((lOMotion.Params.Y >> 5) & 7);
			lOTarget.ZPos = lOMotion.FeetZPos;
			lOTarget.TileX = lOMotion.TileX;
			lOTarget.TileY = lOMotion.TileY;
			lOTarget.ObjectHeight = PlayerBodyHeightZ;
			lOTarget.FacingEighth = lOMotion.Body.Direction;
			lOTarget.Loudness = lOVitals.Quietness;
			lOTarget.Visibility = lOVitals.Visibility;
			lOTarget.HitPoints = lOVitals.CurrentHP;
			lOTarget.Goal = 0;
			lOTarget.IsAlly = false;
			lOTarget.Kind = 0;
			// The session player's drawn weapon, both games (phase E step E5e; the second game's fight command since G0 of the
			// 2026-11-06 sweep - the idle Interaction always said no, so no creature turned to an armed player, UWCritterBrain).
			lOTarget.WeaponDrawn = lOPlayer.IsWeaponDrawn;

			return lOTarget;
		}

		/// <summary>The tile the creatures are seen from: a remote camera's eye while one looks (the seat's), else the
		/// player's, else off the map.</summary>
		public UWTilePos ViewTile
		{
			get
			{
				IUWCreatureScene lIScene = fScene;

				if (lIScene != null && lIScene.TryGetRemoteEyeTile(out UWTilePos lOEye))
					return lOEye;

				UWPlayerMotion lOMotion = fPlayerMotion;

				return lOMotion != null ? new UWTilePos(lOMotion.TileX, lOMotion.TileY) : new UWTilePos(-100, -100);
			}
		}

		public bool TryGetPlayerAsDefender(out IUWAttackDefender pIDefender, out int piFeetZ, out int piBodyHeightZ)
		{
			// The session's motion answers it for the flights too (G-f3b); its player's motion is made on it.
			if (mOWorld.Motion != null)
				return mOWorld.Motion.TryGetPlayerDefender(out pIDefender, out piFeetZ, out piBodyHeightZ);

			pIDefender = null;
			piFeetZ = 0;
			piBodyHeightZ = 0;

			return false;
		}

		// ------------------------------------------------- Melee

		/// <summary>A thing's name in the log: its id (D154 (a); its picture's name until G-f3c-2).</summary>
		private static string fThingName(UWObject pOObject) => string.Format("object 0x{0:X3}", pOObject.ID);

		private UWBody fThingBody(UWObject pOObject) => pOObject != null ? mOWorld.Bodies.Of(pOObject, null, mOWorld.CurrentLevel) : null;

		/// <summary>
		/// The defender of a creature's blow (CheckForAttackHit): the core's probe (resolve_attack,
		/// UWMobileWorld.FindCreatureBlowTarget) at the ninth of the body - the player, a creature, a wall, or a thing in the
		/// way. AN OBJECT IN THE WAY IS THE DEFENDER (per user, 2026-09-29: a goblin striking at the player through an open
		/// door knocked the door from quality 40 to 33 in the original, ours never touched it). CalculateAttackResults rolls
		/// no check against an object that is not a creature, and AttackerAppliesFinalDamage subtracts armour only for
		/// creatures - the rolled damage, charge and flank go into DamageObject with type 4. One without hit points shows the
		/// impact on it and the miss, as the world does. Its body is the data's (UWBodies, G-a1).
		/// </summary>
		public UWMeleeContact FindMeleeDefender(UWCreatureActor pOAttacker, int piNinth)
		{
			UWSessionMotion lOMotion = mOWorld.CurrentLevel != null ? mOWorld.Motion : null;

			if (pOAttacker == null || lOMotion == null)
				return UWMeleeContact.Nothing;

			lOMotion.Mobile.FindCreatureBlowTarget(pOAttacker, piNinth, out UWObject lOObject, out UWCreatureActor lODefender,
				out bool lbPlayer, out bool lbWall, out int liSparkX8, out int liSparkY8, out int liSparkZ);

			if (lbPlayer)
				return UWMeleeContact.Player();

			if (lODefender != null)
				return UWMeleeContact.OfCreature(lODefender);

			if (lbWall)
				return UWMeleeContact.OfWorld(string.Format("the wall at eighths {0}/{1}", liSparkX8, liSparkY8),
					new UWContactPoint(null, liSparkX8, liSparkY8, liSparkZ));

			if (lOObject == null)
				return UWMeleeContact.Nothing;

			UWBody lOBody = fThingBody(lOObject);
			UWContactPoint lOPoint = UWContactPoint.Of(lOObject);

			if (lOBody != null && lOBody.TakesBlows)
				return UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(null, lOBody), true, fThingName(lOObject), lOPoint);

			return UWMeleeContact.OfWorld(string.Format("object 0x{0:X3} at {1}/{2}", lOObject.ID, lOObject.TileX, lOObject.TileY), lOPoint);
		}

		/// <summary>A door a creature bashes: its body as the defender (the door's spike first, B4).</summary>
		public UWMeleeContact DoorContact(UWObject pODoorData)
		{
			if (pODoorData == null || mOWorld.CurrentLevel == null || !UWObjectIds.IsDoor(pODoorData.ID))
				return UWMeleeContact.Nothing;

			UWBody lOBody = fThingBody(pODoorData);

			if (lOBody == null)
				return UWMeleeContact.Nothing;

			return UWMeleeContact.OfObject(UWDamageTarget.ObjectOf(null, lOBody), lOBody.TakesBlows, fThingName(pODoorData),
				UWContactPoint.Of(pODoorData));
		}

		public void ShowBlowOnPlayer(in UWAttackOutcome pOOutcome)
		{
			fScene?.ShowBlowOnPlayer(pOOutcome);
		}

		public void ShowBlowOnObject(UWCreatureActor pOAttacker, in UWMeleeContact pOContact, int piVolume)
		{
			if (pOContact.Place is UWContactPoint lOPoint)
				fScene?.ShowBlowOnObject(pOAttacker, lOPoint, piVolume);
		}

		public void ShowBlowOnWorld(UWCreatureActor pOAttacker, in UWMeleeContact pOContact)
		{
			if (pOContact.Place is UWContactPoint lOPoint)
				fScene?.ShowBlowOnWorld(pOAttacker, lOPoint);
		}

		// ------------------------------------------------- Missiles

		/// <summary>A creature's missile from the session's missiles (UWMissileWorld.LaunchFromCreature).</summary>
		public bool LaunchMissile(UWCreatureActor pOLauncher, int piObjectId, int piPitch, int piBaseDamage, int piDamageType,
			int piImpactId, int piLaunchSound = UWSoundEffectId.Miss)
		{
			UWMissileWorld lOMissiles = mOWorld.CurrentLevel != null && mOWorld.Motion != null ? mOWorld.Motion.Missiles : null;

			return pOLauncher != null && lOMissiles != null && lOMissiles.LaunchFromCreature(pOLauncher, piObjectId, piPitch,
				piBaseDamage, piDamageType, piImpactId, piLaunchSound) != null;
		}

		// ------------------------------------------------- Talk and music

		public bool CanTalk => fScene != null && fScene.CanTalk;

		public void Talk(UWNpc pONpc)
		{
			fScene?.Talk(pONpc);
		}

		public int MusicTheme => fScene != null ? fScene.MusicTheme : 0;

		public void MarkCombatMusic()
		{
			fScene?.MarkCombatMusic();
		}
	}
}
