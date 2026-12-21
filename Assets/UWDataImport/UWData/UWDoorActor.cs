using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>What a door needs of the engine's side (cleanup plan 2, phase D step W9): the level in play, the traps it
	/// sets off and the doorway test of the motion core.</summary>
	public interface IUWDoorHost
	{
		/// <summary>The level in play: the lock's master list, the capture.</summary>
		UWLevel Level { get; }

		UWGameSession Session { get; }

		/// <summary>The second game's door trap at a use (UWTriggerSystem.SetOff by the mode's kind, at the door's tile).</summary>
		void CheckDoorTrap(UWObject pODoor, int piMode, UWTrapRules.Setter peSetter);

		/// <summary>The first game's an_open trigger (UWTrapRules.TryFireOpenTrigger).</summary>
		void FireOpenTrigger(UWObject pODoor, UWTrapRules.Setter peOpener);

		/// <summary>check_door: the closed door would not fit where it stands (UWMobileWorld.ClosedDoorBlocked).</summary>
		bool ClosedDoorBlocked(UWObject pODoor);
	}

	/// <summary>
	/// A DOOR OR A PORTCULLIS OF THE LEVEL IN PLAY (cleanup plan 2, phase D step W9, 2026-12-02): its object, the leaf's
	/// motion (UWDoorMotion), its lock, its body (UWBodies) and the original's ways to move it - the Unity component UWDoor
	/// until then, which is now its view, moved unchanged. Made by the level build with the door's views and kept by the
	/// session world (UWDoorActors).
	///
	/// Since 2026-10-12 (cleanup step 2.5) in place of UWDoorLock plus UWDoorDamage: the lock is resolved ONCE, instead of
	/// at seven sites on first use; every change of the door - leaf, lock, hit points - goes into the level data through
	/// the ONE WriteStateToData (the write-through rule, per user 2026-10-05: everything game-visible goes into the data
	/// the moment it changes, not at the save - doors bit twice before, 2026-09-11 and 2026-10-05); and everyone who
	/// operates a door - the player, a creature, the door trap, gronk_door, the blow that breaks it, the night - calls
	/// Toggle, Open, Close, ReplaceLock or BurstOpen and lets UWDoorRules decide what the original would do. The rules
	/// reach it as an IUWDoor through IUWWorld.Doors (cleanup step 3.6, 2026-10-17).
	/// </summary>
	public sealed class UWDoorActor : IUWDoor
	{
		private readonly IUWDoorHost mIHost;

		private UWLockState mOLock;

		private bool mbWriting;

		/// <summary>Made at the level build: the body's blows wired (burst open, the condition written, the spike first,
		/// a broken door stays a door), then the leaf begun where the data has it - open by its id (0x148-0x14F).</summary>
		public UWDoorActor(UWObject pOData, UWDoorMotion pOMotion, UWBody pOBody, IUWDoorHost pIHost)
		{
			Data = pOData;
			Motion = pOMotion;
			Body = pOBody;
			mIHost = pIHost;

			if (Body != null)
			{
				Body.Destroyed += pOBroken => BurstOpen();
				Body.Damaged += pOHit => WriteStateToData();
				Body.TakesBlowFirst = (piDamage, piDamageType) => TryDamageSpike(piDamage);

				// A BROKEN DOOR STAYS A DOOR (per user on the original, 2026-10-13): a closed broken door bursts open at
				// the next blow, and it can still be spiked (see UWBody.TakesBlowsWhenBroken).
				Body.TakesBlowsWhenBroken = true;
			}

			// THE DATA FOLLOWS THE LEAF (2026-10-05, found when goblins walked through a door the player had closed): the
			// motion core reads the door from the level data - an open door's object is lifted 24 above the floor and is no
			// obstacle, a closed one stands in the way - so every state change goes into the object at once.
			Motion.ClosedChanged += WriteStateToData;
			Motion.Begin(pOData != null && UWObjectIds.IsOpenDoor(pOData.ID));
		}

		/// <summary>The door object in the level data.</summary>
		public UWObject Data { get; }

		/// <summary>The session world's doors that keep it (UWDoorActors.Add); null on its own.</summary>
		public UWDoorActors Registry { get; internal set; }

		/// <summary>quick_time of the second game (IUWDoors.Quiet): its views play no sound now.</summary>
		public bool IsQuiet => Registry != null && Registry.Quiet;

		/// <summary>The leaf's motion; its views show it.</summary>
		public UWDoorMotion Motion { get; }

		/// <summary>Its body (the session world's, UWBodies): a door's condition is its quality.</summary>
		public UWBody Body { get; }

		/// <summary>The engine-free lock state, resolved from the level's master list on first use; never null.</summary>
		public UWLockState LockState
		{
			get
			{
				fEnsureLock();

				return mOLock;
			}
		}

		private void fEnsureLock()
		{
			if (mOLock != null && mOLock.IsResolved)
				return;

			UWLevel lOLevel = mIHost != null ? mIHost.Level : null;
			List<UWObject> lOMasterlist = lOLevel != null ? lOLevel.Masterlist : null;

			if (mOLock == null)
			{
				mOLock = new UWLockState();
				mOLock.Changed += WriteStateToData;
			}

			mOLock.EnsureResolved(Data, lOMasterlist);
		}

		public bool HasLock => LockState.HasLock;

		public bool IsLocked => LockState.IsLocked;

		public int LockId => LockState.LockId;

		public bool IsClosed => Motion.IsClosed;

		public bool IsMoving => Motion.IsMoving;

		public bool IsHeadingClosed => Motion.IsHeadingClosed;

		public bool IsSpiked => Data != null && UWObjectMechanics.IsDoorSpiked(Data);

		/// <summary>
		/// Sets the leaf in motion, whatever the lock says: a closed door opens, an open one closes, a swing is turned
		/// round - the same entry point a click uses. The caller has asked UWDoorRules whether the door is to move at all.
		///
		/// A door opened FROM REST loses its spike bit and offers its own trigger chain the open event, whoever opened it
		/// (OpenDoor in USEITEMS.C: the trap, gronk_door and the breaking blow go through it as the player and the
		/// creatures do - B10, 2026-10-12; a swing turned round fires nothing). Whether the trigger takes it depends on the
		/// opener (UWTrapRules.MaySetOff). An an_open trigger hangs in the door's chain and fires only on OPENING, so the
		/// decision is taken before the leaf moves.
		///
		/// THE SECOND GAME'S DOOR TRIGGERS (OpenDoor, CloseDoor, changeDoor - uw2 obj/USEITEMS.C; G3 part H4): opening sets
		/// off the door's chain with mode 8, closing with 9, by whoever moved it; a door turned round in its swing does so
		/// by its new way, as by nobody. The mode is the game's (IUWTrapVariant.DoorTriggerMode; the first game's doors set
		/// off nothing).
		/// </summary>
		public void Toggle(UWTrapRules.Setter peOpener)
		{
			bool lbOpensFromRest = Motion.IsClosed;
			bool lbWasMoving = Motion.IsMoving;
			bool lbWasHeadingClosed = Motion.IsHeadingClosed;

			Motion.Use();

			int liMode = mIHost.Session.Game.Traps.DoorTriggerMode(lbWasHeadingClosed);

			if (liMode >= 0 && Data != null)
				mIHost.CheckDoorTrap(Data, liMode, lbWasMoving ? UWTrapRules.Setter.Thing : peOpener);

			if (!lbOpensFromRest)
				return;

			UWDoorRules.ClearSpike(Data);

			if (!mIHost.Session.Game.Traps.OpenTriggerOnDoorOpen)
				return;

			mIHost.FireOpenTrigger(Data, peOpener);
		}

		/// <summary>OpenDoor: moves the leaf when the door is closed or closing.</summary>
		public void Open(UWTrapRules.Setter peOpener)
		{
			if (UWDoorRules.OpenActs(IsHeadingClosed))
				Toggle(peOpener);
		}

		/// <summary>CloseDoor: moves the leaf when the door is open or opening.</summary>
		public void Close()
		{
			if (UWDoorRules.CloseActs(IsHeadingClosed))
				Toggle(UWTrapRules.Setter.Thing);
		}

		public void Unlock()
		{
			LockState.Unlock();
		}

		public void RemoveLock()
		{
			LockState.RemoveLock();
		}

		/// <summary>
		/// The door trap's lock side (UWDoorRules.DoorTrap): the lock on the door is taken off and a copy of the template
		/// the trap links to is put on - the same lock however often it fires. Until 2026-10-06 a lock was removed when
		/// there was one and the template applied when there was none, which a repeated close trap turned into locked,
		/// unlocked, locked. Without a template the door is lockless afterwards.
		/// </summary>
		public void ReplaceLock(UWObject pOTemplate)
		{
			UWLockState lOLock = LockState;

			if (lOLock.HasLock)
				lOLock.RemoveLock();

			lOLock.ApplyLock(pOTemplate);
		}

		/// <summary>
		/// What happens to a door when you bash it in (UWDoorRules.BurstOpens, the original's remove_object). Checked by
		/// user in the original (2026-08-27): at "broken" it opens by itself AND is no longer locked afterwards.
		/// </summary>
		public void BurstOpen()
		{
			// damage_object passes the attacker to OpenDoor; the body does not keep it. Every open trigger of UW1 answers
			// the player and a thing alike (UWTrapRules.TryFireOpenTrigger), so only a creature breaking such a door would
			// differ.
			if (UWDoorRules.BurstOpens(IsClosed))
				Toggle(UWTrapRules.Setter.Thing);

			RemoveLock();
		}

		/// <summary>
		/// Takes durability off the spike of a spiked, closed door (UWItemApplications.TryDamageDoorSpike). True if the blow
		/// is used up by that - then the door itself takes nothing. Every blow on the door's body passes here first
		/// (UWBody.TakesBlowFirst), so a creature's bash, a missile, a blast and a spell meet the spike as the player's melee
		/// does (B4, 2026-10-12; damage_object in DAMAGE.C redirects the damage on a closed spiked door to the spike's
		/// strength), after the quality class shift and never from a protected or class 3 door.
		/// </summary>
		public bool TryDamageSpike(int piDamage)
		{
			return Data != null && UWItemApplications.TryDamageDoorSpike(Data, IsClosed, piDamage);
		}

		/// <summary>check_door for the closing leaf: the closed door would not fit where it stands.</summary>
		public bool ClosedLeafBlocked()
		{
			return Data != null && mIHost != null && mIHost.ClosedDoorBlocked(Data);
		}

		/// <summary>One step of the door clock: the leaf's next frame, blocked by anything check_door finds in the doorway -
		/// the player among it, as one of the world's bodies (UWMobileWorld.ClosedDoorBlocked). Until phase D2 W11a
		/// (2026-12-02) the view asked PhysX for the player as well, a box round the door's spot against the player's
		/// capsule; that box lay inside what check_door finds.</summary>
		public void Step()
		{
			Motion.Step(ClosedLeafBlocked);
		}

		/// <summary>
		/// THE DATA FOLLOWS THE DOOR: the open state (once the leaf has begun; before, the data's own), the condition from
		/// the hit points and the lock, all through UWWorldCapture.CaptureDoor. Raised by the leaf on every change of
		/// IsClosed, by the lock on every change, by every blow, and by the world's capture (UWWorldCapture.CaptureLevel) before a save or a level change. The
		/// capture itself locks and unlocks the state while it copies a trap's template, hence the guard.
		/// </summary>
		public void WriteStateToData()
		{
			if (mbWriting || Data == null)
				return;

			fEnsureLock();

			bool lbStateKnown = Motion.HasBegun;

			mbWriting = true;

			try
			{
				UWWorldCapture.CaptureDoor(mIHost != null ? mIHost.Level : null, Data, lbStateKnown, lbStateKnown && !Motion.IsClosed,
					Body != null, Body != null ? Body.Health.CurrentHealth : 0, Body != null ? Body.Health.InitialHealth : 0, mOLock);
			}
			finally
			{
				mbWriting = false;
			}
		}
	}

	/// <summary>
	/// THE DOORS OF THE LEVEL IN PLAY (cleanup plan 2, phase D step W9, 2026-12-02): every door actor the level build made,
	/// in that order, and the one of a door object - IUWDoors, which UWWorld answered from the UWDoor components until then.
	/// Emptied with every level build.
	///
	/// THE DOOR CLOCK (W9b, decision D6): the original steps every moving door at once, on one grid of GAME_TIME, once per
	/// 0x40 units (check_physics, UnderworldExhumed uw1 motion/PLAYMOVE.C:324-357). The engine passes the world's time
	/// (Advance; a held clock passes none - a conversation, the options, a prompt, a menu); every 0x40 PIT ticks crossed
	/// is one step of every moving door, in the build's order, and the pictures glide in between. The time comes in
	/// fine ticks from the session's clock (UWSessionClock.FrameFineTicks; cleanup plan 2 phase E step E1d, 2026-12-04 -
	/// the engine's scaled seconds until then), so the glide is even at any frame rate.
	/// </summary>
	public sealed class UWDoorActors : IUWDoors
	{
		private readonly List<IUWDoor> mOAll = new List<IUWDoor>();

		private readonly List<UWDoorActor> mOActors = new List<UWDoorActor>();

		/// <summary>The PIT ticks since the door clock's last step, 0 to 0x40.</summary>
		private double mdPhase;

		public IReadOnlyList<IUWDoor> All => mOAll;

		public bool Quiet { get; set; }

		/// <summary>The PIT ticks since the last step (for the checks).</summary>
		public double Phase => mdPhase;

		/// <summary>Every fine tick handed in so far (Advance) - for a check against the clock.</summary>
		public long Fed { get; private set; }

		public void Add(UWDoorActor pODoor)
		{
			if (pODoor == null)
				return;

			mOAll.Add(pODoor);
			mOActors.Add(pODoor);
			pODoor.Registry = this;
		}

		/// <summary>The world's time passes by piFineTicks (256 to a PIT tick): a step of every moving door at every 0x40
		/// PIT ticks crossed, the pictures gliding up to each.</summary>
		public void Advance(int piFineTicks)
		{
			if (piFineTicks <= 0)
				return;

			Fed += piFineTicks;

			double ldLeft = piFineTicks / (double)UWMotionParams.FineTicksPerTick;

			while (ldLeft > 0d)
			{
				double ldTake = Math.Min(ldLeft, UWDoorMotion.StepPitTicks - mdPhase);

				for (int liAt = 0; liAt < mOActors.Count; liAt++)
					mOActors[liAt].Motion.Glide(ldTake);

				ldLeft -= ldTake;
				mdPhase += ldTake;

				if (mdPhase >= UWDoorMotion.StepPitTicks)
				{
					mdPhase = 0d;
					fStepAll();
				}
			}
		}

		public void RunFrames(int piFrames)
		{
			for (int liFrame = 0; liFrame < piFrames; liFrame++)
				fStepAll();

			for (int liAt = 0; liAt < mOActors.Count; liAt++)
				mOActors[liAt].Motion.ShowAtFrame();
		}

		/// <summary>update_animobj(1): every moving door one step, over a copy (a door that shuts writes into the data).</summary>
		private void fStepAll()
		{
			UWDoorActor[] lOActors = mOActors.ToArray();

			for (int liAt = 0; liAt < lOActors.Length; liAt++)
				if (lOActors[liAt].Motion.IsMoving)
					lOActors[liAt].Step();
		}

		/// <summary>The bodies and the host the door actors are made with (kept by BuildFrom for the doors placed later).</summary>
		private UWBodies mOBodies;

		private IUWDoorHost mIHost;

		/// <summary>
		/// THE LEVEL BUILD MAKES THE DOORS (cleanup plan 2, phase G step G-f1c, 2026-12-18): the list is emptied and every door,
		/// secret door and portcullis object of the level gets its actor, in the build's walk (the tiles row by row, the solid
		/// ones left out, each tile's list in order - the order the spawner drew them in), its body the session's
		/// (UWBodies), before any picture. The pictures bind to them (ActorOf). Until G-f1c the spawner made each while it drew
		/// it, and a door it drew no picture for had none. Returns how many.
		/// </summary>
		public int BuildFrom(UWLevel pOLevel, UWBodies pOBodies, IUWDoorHost pIHost)
		{
			Clear();

			mOBodies = pOBodies;
			mIHost = pIHost;

			if (pOLevel == null)
				return 0;

			for (int liY = 0; liY < UWWorldScale.TilesPerAxis; liY++)
			{
				for (int liX = 0; liX < UWWorldScale.TilesPerAxis; liX++)
				{
					UWTile lOTile = pOLevel.GetTile(liX, liY);

					if (lOTile == null || lOTile.TileType == UWTile.TileTypeEnum.solid || lOTile.ObjectsInTile == null)
						continue;

					foreach (UWObject lOObject in lOTile.ObjectsInTile)
						Arrive(lOObject, pOLevel);
				}
			}

			return mOActors.Count;
		}

		/// <summary>A door object came into the level (the build, UWWorldEdit's placing): its actor, unless it has one. Null for
		/// an object that is no door.</summary>
		public UWDoorActor Arrive(UWObject pOObject, UWLevel pOLevel)
		{
			if (pOObject == null || pOObject.GetCategory() != UWObject.ObjectCategoryEnum.Doors)
				return null;

			UWDoorActor lOActor = ActorOf(pOObject);

			if (lOActor != null)
				return lOActor;

			UWDoorMotion lOMotion = UWObjectIds.IsPortcullis(pOObject.ID) ? UWDoorMotion.Portcullis() : UWDoorMotion.Door();

			lOActor = new UWDoorActor(pOObject, lOMotion, mOBodies != null ? mOBodies.Of(pOObject, null, pOLevel) : null, mIHost);
			Add(lOActor);

			return lOActor;
		}

		/// <summary>The actor of this door object; null when it has none.</summary>
		public UWDoorActor ActorOf(UWObject pODoorData)
		{
			if (pODoorData == null)
				return null;

			for (int liAt = 0; liAt < mOActors.Count; liAt++)
				if (mOActors[liAt].Data == pODoorData)
					return mOActors[liAt];

			return null;
		}

		/// <summary>The door of this door object; null when it has none.</summary>
		public IUWDoor Find(UWObject pODoorData)
		{
			if (pODoorData == null)
				return null;

			for (int liAt = 0; liAt < mOAll.Count; liAt++)
				if (mOAll[liAt].Data == pODoorData)
					return mOAll[liAt];

			return null;
		}

		/// <summary>With every level build. The clock's grid goes on.</summary>
		public void Clear()
		{
			foreach (UWDoorActor lODoor in mOActors)
				lODoor.Registry = null;

			mOAll.Clear();
			mOActors.Clear();
			Quiet = false;
		}
	}
}
