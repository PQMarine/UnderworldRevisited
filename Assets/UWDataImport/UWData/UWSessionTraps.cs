using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SCENE'S PART OF A TRAP'S FIRING (cleanup plan 2, phase G step G-f4b, 2026-12-20): the pictures, the sounds, the
	/// camera, the player's own spell, the trap's sleep and the talk. The rules of a firing are the session's
	/// (UWSessionTraps); the Unity side's trigger system answers this, the self-check has none and then nothing is shown.
	/// Until G-f4b the scene's UWTriggerSystem made the whole host of every firing over the level loader.
	/// </summary>
	public interface IUWTrapScene
	{
		/// <summary>The lines through the first game's interaction (its scroll and its windows); silent without one.</summary>
		IUWPresentation ChannelLines { get; }

		/// <summary>A test switch on the scene: every create-object trap fires, whatever its chance.</summary>
		bool AlwaysFireCreateObjectTraps { get; }

		/// <summary>The core stepped a lever or flipped a button in its record (G-c1): its picture shows the record.</summary>
		void WallControlMoved(UWObject pOControl);

		/// <summary>The level's geometry built again after a terrain change.</summary>
		void RebuildGeometry();

		/// <summary>An object's picture moved with its new height.</summary>
		void ObjectHeightChanged(UWObject pOObject, int piOldZPos);

		/// <summary>The pictures of objects a trap put into a square.</summary>
		void SpawnPendingObjectsInTile(int piTileX, int piTileY);

		/// <summary>The sound of a trap's missile at its spot (UWTrapLaunch.Sound, at least 0).</summary>
		void MissileSound(UWObject pOFrom, UWTrapLaunch pOLaunch);

		/// <summary>The player's own spell by class (the icons after it).</summary>
		bool CastOnPlayer(int piMajorClass, int piMinorClass);

		/// <summary>crystal_ball's view of a square, lit, the light back before pOEnded.</summary>
		bool ShowVision(UWObject pOTrap, int piTileX, int piTileY, Action pOEnded);

		/// <summary>The second game's sleep set off by a trap.</summary>
		void SleepByTrap(bool pbBedroll, bool pbBed);

		/// <summary>A conversation begun through the first game's interaction.</summary>
		bool BeginConversation(int piSlot);

		/// <summary>A talk with the creature of these data: through the first game's interaction when pbThroughChannel,
		/// the second game's screen otherwise.</summary>
		bool TalkTo(UWObject pONpcData, bool pbThroughChannel);

		/// <summary>The rune spells' host of the late triggers (the second game's runes; null in the first game).</summary>
		IUWSpellHost RuneSpells { get; }

		/// <summary>The square a remote eye looks from while one runs (the late triggers ask it); Nowhere otherwise.</summary>
		UWTilePos RoamingEyeTile { get; }
	}

	/// <summary>
	/// THE TRAPS' HOSTS ARE THE SESSION'S (cleanup plan 2, phase G step G-f4b, 2026-12-20): every host a firing of the trap
	/// rules sees - set off by the player's hand, by a creature, by a thing in flight, by the schedules, by the respawn -
	/// is made here from the session's world, its lines going to the first game's interaction, to the second game's scroll
	/// or nowhere; the scene adds the pictures and sounds (IUWTrapScene). Until G-f4b the scene's UWTriggerSystem made all of
	/// them over the level loader (UWTrapHost, TrapHosts, the late trigger host, the setter's and the schedules' hosts) and
	/// the front ends chose the mover's host.
	///
	/// PER FIRING: each host carries the channel and the one who set it off; this object keeps none of it.
	/// </summary>
	public sealed class UWSessionTraps
	{
		private readonly UWGameSession mOSession;

		public UWSessionTraps(UWGameSession pOSession)
		{
			mOSession = pOSession;
		}

		private IUWWorldScene fScene => mOSession.World.Scene;

		private IUWTrapScene fTrapScene => fScene != null ? fScene.TrapScene : null;

		/// <summary>Whether a host can be made: the session has a world (a scene seat until G-f4c-1, the loader until
		/// G-f4b). Without a scene a host fires with silent lines and no pictures.</summary>
		private bool fHasWorld => mOSession.World.LevelWorld != null;

		/// <summary>The hosts a game's entries ask for: through the first game's interaction, or into the second game's
		/// scroll as by a setter. Null without a world.</summary>
		public IUWTrapHosts Hosts => fHasWorld ? new TrapHosts(this) : null;

		/// <summary>A firing through the first game's interaction (its lines and its talk), by the player or by the
		/// creature or thing given.</summary>
		public IUWTrapHost ThroughChannel(UWCreatureActor pOActor = null, int piThing = 0)
		{
			return new UWSessionTrapHost(mOSession, fChannelLines(), true, pOActor, piThing, null);
		}

		/// <summary>A silent firing (the respawn's): no lines, no talk.</summary>
		public IUWTrapHost Silent()
		{
			return new UWSessionTrapHost(mOSession, fSilentLines(), false, null, 0, null);
		}

		/// <summary>A firing of the second game by a setter the caller names (a door opened by a creature, the plates, the
		/// schedules' nobody), its lines to the scroll (silent without a scene); null without a world.</summary>
		public IUWTrapHost IntoScroll(UWTrapRules.Setter peSetter)
		{
			return fHasWorld
				? new UWSessionTrapHost(mOSession, fScrollLines(), false, null, 0,
					new UWTrapFiring(peSetter == UWTrapRules.Setter.Creature, peSetter == UWTrapRules.Setter.Thing))
				: null;
		}

		/// <summary>A firing into the scroll by the creature or the thing given; null without a world.</summary>
		public IUWTrapHost IntoScroll(UWCreatureActor pOActor, int piThing)
		{
			return fHasWorld ? new UWSessionTrapHost(mOSession, fScrollLines(), false, pOActor, piThing, null) : null;
		}

		/// <summary>A move's host, each game's way: the first game's lines through the interaction, the second game's to
		/// its scroll (the front ends' MoverTrapHost until G-f4b).</summary>
		public IUWTrapHost ForMover(UWCreatureActor pOActor, int piThing)
		{
			return mOSession.Game.Game == UWGame.Uw2 ? IntoScroll(pOActor, piThing) : ThroughChannel(pOActor, piThing);
		}

		/// <summary>The trap host the second game's schedules fire their triggers through: nobody as the setter
		/// (UseTrigger(0L, 0L, ...), G6 part 1).</summary>
		public IUWTrapHost ForSchedules() => IntoScroll(UWTrapRules.Setter.Thing);

		/// <summary>The late triggers' hosts (the runes, the second game's plates and timers, the move triggers); null
		/// without a world.</summary>
		public IUWLateTriggerHost LateTriggers => fHasWorld ? new LateTriggerHost(this) : null;

		/// <summary>A creation trap fired by the respawn, silent, by the game's rules (IUWTrapVariant.FireTrapInTile).</summary>
		public bool FireRespawnTrap(UWObject pOTrap, int piTileX, int piTileY)
		{
			return fHasWorld && mOSession.Game.Traps.FireTrapInTile(pOTrap, piTileX, piTileY, Silent());
		}

		private IUWPresentation fChannelLines()
		{
			IUWTrapScene lIScene = fTrapScene;

			return lIScene != null ? lIScene.ChannelLines : fSceneless() ?? fSilentLines();
		}

		private IUWPresentation fScrollLines()
		{
			return fScene != null ? fScene.ScrollPresentation : fSceneless() ?? fSilentLines();
		}

		private IUWPresentation fSilentLines()
		{
			return UWSilentPresentation.Of(fScene != null ? fScene.Presentation : fSceneless());
		}

		/// <summary>The lines without a scene (UWSessionWorld.Lines, G-f4c-2): null while a scene is seated or none is set.</summary>
		private IUWPresentation fSceneless()
		{
			return fScene == null && mOSession != null ? mOSession.World.Lines : null;
		}

		/// <summary>The hosts a game's entries ask for (IUWTrapHosts).</summary>
		private sealed class TrapHosts : IUWTrapHosts
		{
			private readonly UWSessionTraps mOTraps;

			public TrapHosts(UWSessionTraps pOTraps)
			{
				mOTraps = pOTraps;
			}

			public IUWTrapHost ThroughInteraction() => mOTraps.ThroughChannel();

			public IUWTrapHost IntoScroll(UWTrapRules.Setter peSetter) => mOTraps.IntoScroll(peSetter);
		}

		/// <summary>The late triggers' hosts (IUWLateTriggerHost, phase E step E4-8).</summary>
		private sealed class LateTriggerHost : IUWLateTriggerHost
		{
			private readonly UWSessionTraps mOTraps;

			public LateTriggerHost(UWSessionTraps pOTraps)
			{
				mOTraps = pOTraps;
			}

			public IUWSpellHost RuneSpells => mOTraps.fTrapScene != null ? mOTraps.fTrapScene.RuneSpells : null;

			/// <summary>The player's own move triggers: each game's mover host, no creature and no thing as the setter.</summary>
			public IUWTrapHost PlayerMoves() => mOTraps.ForMover(null, 0);

			public IUWTrapHost ByPlayer() => mOTraps.IntoScroll(UWTrapRules.Setter.Player);

			public IUWTrapHost ByCreature(UWCreatureActor pOActor) => pOActor != null ? mOTraps.IntoScroll(pOActor, 0) : null;

			public IUWTrapHost ByMover(UWCreatureActor pOActor, int piThing) => mOTraps.ForMover(pOActor, piThing);

			public UWTilePos RoamingEyeTile => mOTraps.fTrapScene != null ? mOTraps.fTrapScene.RoamingEyeTile : UWSpot.Nowhere.Tile;
		}
	}

	/// <summary>
	/// What one firing of the trap rules sees of the game (cleanup plan 2 G-f4b; UWTriggerSystem.UWTrapHost until then): the
	/// session's world with this firing's presentation, who set it off and, for the rune of warding and the damage trap,
	/// the creature or thing that did; the pictures and the sounds through the scene (IUWTrapScene, none in a check).
	/// </summary>
	public sealed class UWSessionTrapHost : IUWTrapHost
	{
		private readonly UWGameSession mOSession;

		/// <summary>The world with this firing's presentation; null without a level.</summary>
		private readonly IUWWorld mOWorld;

		/// <summary>The lines and the talk go through the first game's interaction.</summary>
		private readonly bool mbThroughChannel;

		/// <summary>The creature that set it off: its actor.</summary>
		private readonly UWCreatureActor mOTriggeringActor;

		private readonly int miTriggeringThing;

		/// <summary>Who set it off when the host was made for a setter rather than a creature or a thing (null: from those).</summary>
		private readonly UWTrapFiring? mOFiring;

		public UWSessionTrapHost(UWGameSession pOSession, IUWPresentation pOPresentation, bool pbThroughChannel,
			UWCreatureActor pOTriggeringActor, int piTriggeringThing, UWTrapFiring? pOFiring)
		{
			mOSession = pOSession;
			mbThroughChannel = pbThroughChannel;
			mOTriggeringActor = pOTriggeringActor;
			miTriggeringThing = piTriggeringThing;
			mOFiring = pOFiring;
			mOWorld = UWScopedWorld.With(pOSession != null ? pOSession.World.LevelWorld : null, pOPresentation);
		}

		private IUWTrapScene fScene => mOSession != null && mOSession.World.Scene != null ? mOSession.World.Scene.TrapScene : null;

		public IUWWorld World => mOWorld;

		public UWTrapFiring Firing => mOFiring ?? new UWTrapFiring(mOTriggeringActor != null, miTriggeringThing != 0, fSetterSpot(),
			mOTriggeringActor != null ? mOTriggeringActor.Index : 0);

		/// <summary>The triggering creature's record spot (tile, fine x and y, zpos); Nowhere for a thing or the player.</summary>
		private UWSpot fSetterSpot()
		{
			UWCritterRecord lORecord = mOTriggeringActor != null ? mOTriggeringActor.Record : null;

			return lORecord != null ? new UWSpot(new UWTilePos(lORecord.TileX, lORecord.TileY), lORecord.FineX, lORecord.FineY, lORecord.ZPos)
				: UWSpot.Nowhere;
		}

		public bool AlwaysFireCreateObjectTraps => fScene != null && fScene.AlwaysFireCreateObjectTraps;

		// ------------------------------------------------- Switches and levers

		public void WallControlMoved(UWObject pOControl)
		{
			if (pOControl != null)
				fScene?.WallControlMoved(pOControl);
		}

		// ------------------------------------------------- The terrain change

		public void RebuildGeometry()
		{
			fScene?.RebuildGeometry();
		}

		public void OnObjectHeightChanged(UWObject pOObject, int piOldZPos)
		{
			if (pOObject != null)
				fScene?.ObjectHeightChanged(pOObject, piOldZPos);
		}

		public void SpawnPendingObjectsInTile(int piTileX, int piTileY)
		{
			fScene?.SpawnPendingObjectsInTile(piTileX, piTileY);
		}

		// ------------------------------------------------- The one who set it off

		/// <summary>A damage trap set off by a thing in flight: destroyed if the hit wears it out, untouched otherwise
		/// (through IUWWorld.Damage since cleanup step 3.3, 2026-10-17).</summary>
		public void StrikeTriggeringThing(int piDamage)
		{
			if (miTriggeringThing == 0 || mOWorld == null)
				return;

			mOWorld.Damage(UWDamageTarget.InFlight(miTriggeringThing), UWBlow.Trap(piDamage, UWDamageTypes.Physical));
		}

		// ------------------------------------------------- Traps that are engine work

		/// <summary>A trap's missile on the core's values (UWTrapEffects, E9b): the flight from the spot
		/// (UWMissileWorld.LaunchFromSpot, nobody's), the game's sound at the spot when there is one (and a scene: the
		/// flight without one since G-f4c-1).</summary>
		public bool LaunchMissile(UWObject pOFrom, UWTrapLaunch pOLaunch)
		{
			if (mOSession == null || pOFrom == null)
				return false;

			UWSessionMotion lOMotion = mOSession.World.Motion;
			UWMissileWorld lOMissiles = lOMotion != null ? lOMotion.Missiles : null;
			UWFlight lOFlight = lOMissiles != null ? lOMissiles.LaunchFromSpot(pOLaunch.ItemId, pOLaunch.TileX, pOLaunch.TileY,
				pOLaunch.XPos, pOLaunch.YPos, pOLaunch.ZPos, pOLaunch.Heading, pOLaunch.Pitch, pOLaunch.SpeedByte,
				pOLaunch.BaseDamage, pOLaunch.DamageType, pOLaunch.ImpactId) : null;

			if (lOFlight == null)
				return false;

			if (pOLaunch.Sound >= 0)
				fScene?.MissileSound(pOFrom, pOLaunch);

			return true;
		}

		public bool CastOnPlayer(int piMajorClass, int piMinorClass)
		{
			return fScene != null && fScene.CastOnPlayer(piMajorClass, piMinorClass);
		}

		public bool ShowVision(UWObject pOTrap, int piTileX, int piTileY, Action pOEnded)
		{
			return fScene != null && fScene.ShowVision(pOTrap, piTileX, piTileY, pOEnded);
		}

		/// <summary>The schedule host of the second game's session (UWSessionScheduleHost.For), null otherwise.</summary>
		public IUWScheduleHost Schedules => UWSessionScheduleHost.For(mOSession);

		public void SleepByTrap(bool pbBedroll, bool pbBed)
		{
			fScene?.SleepByTrap(pbBedroll, pbBed);
		}

		// ------------------------------------------------- Through this firing's channel

		public bool BeginConversation(int piSlot)
		{
			return mbThroughChannel && fScene != null && fScene.BeginConversation(piSlot);
		}

		/// <summary>The second game's session talks through its own screen: the first game's interaction is not there,
		/// and a trap's talk never opened (per user, 2026-11-17, test 68.2: the pit fighter did not speak when the player
		/// ran from the fight).</summary>
		public bool TalkTo(UWObject pONpcData)
		{
			return fScene != null && fScene.TalkTo(pONpcData, mbThroughChannel);
		}

		public void FlagEndGame(int piMode)
		{
			mOSession.FlagEndGame(piMode);
		}
	}
}
