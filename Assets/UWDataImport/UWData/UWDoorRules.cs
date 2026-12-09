using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// What a door does when someone operates it - by hand, by a creature, by the door trap, by
	/// gronk_door in a conversation, by a bash that breaks it, by the night. Engine-free since
	/// 2026-10-12 (cleanup step 2.5): until then the decisions sat in Interaction.fTryUseDoor,
	/// UWCritter.UseDoor, UWTriggerSystem (TrySetDoorState, FireDoorTrap), UWDoorDamage and
	/// UWSleep, and each decided a little differently (CLEANUP-PLAN B4, B10, B11). The Unity
	/// UWDoor component asks here and moves the leaf.
	///
	/// THE ORIGINAL HAS THREE ENTRY POINTS, read in UnderworldExhumed obj/USEITEMS.C on 2026-10-12:
	/// OpenDoor, CloseDoor and ToggleDoor. A door at rest is a door object (0x140-0x14F); while it
	/// swings it is the moving door 0x1CF with its direction in its owner field. OpenDoor acts on
	/// a door that is closed or still closing (it turns the swing round), does nothing on one that
	/// is open or opening; CloseDoor the other way round. So every caller decides on WHERE THE
	/// DOOR IS HEADING (IUsableDoor.IsHeadingClosed), not on where the leaf stands right now - the
	/// talking door of level 6 closes itself and opens again in the same breath (per user,
	/// 2026-10-01), and the close trap before Drog's grate (level 1, 15/33) fires again while the
	/// grate is on its way down and must not turn it round (per user, 2026-10-06).
	///
	/// WHAT OPENING DOES BESIDES THE SWING (OpenDoor): a door opened from rest loses its spike
	/// bit and fires its own trigger chain with the open event (checkTrap kind 7) - whoever opens
	/// it, the player, a creature, the trap, gronk_door or the blow that breaks it. A swing turned
	/// round fires nothing. Until 2026-10-12 ours fired the open trigger for the player and the
	/// creatures only (B10).
	/// </summary>
	public static class UWDoorRules
	{
		/// <summary>This much higher stands an open door than a closed one (OpenDoor adds 0x18 to the zpos, CloseDoor
		/// takes it off; UWWorldCapture.CaptureDoor does the same).</summary>
		public const int OpenRaise = 24;

		/// <summary>THE HEIGHT A DOOR IS DRAWN AT (per user 2026-11-22 with pictures: the door on the bridge in the second
		/// game's Ethereal Void, level 67 13/15, was drawn under the bridge): its own zpos, less OpenRaise while its state
		/// bits (UWObject.Flags bits 0-2, ID_FLAGS 0x1E00 bits 9-11) are set - RenderDoor_seg032_2DCA_C56 takes the
		/// object's zpos (dseg 34FC, set by the object loop from word 1) and subtracts 0xC0 (24 in eighths) then. Until
		/// then ours stood every door on its tile's floor, which is the same for all doors of both games but the Void's two
		/// (zpos 96 over the floor 64) and the first game's secret door on level 4 12/51 (zpos 96 at the step up to
		/// 12/50, floor 88).</summary>
		public static int DrawnZPos(UWObject pODoor)
		{
			return System.Math.Max(0, pODoor.ZPos - ((pODoor.Flags & 7) != 0 ? OpenRaise : 0));
		}

		/// <summary>What the door's own "use" decides (UseRect in USEITEMS.C, the door case).</summary>
		public enum UseOutcome
		{
			/// <summary>The leaf moves: a closed door opens, an open one closes, a swing turns round.</summary>
			Toggle,

			/// <summary>A locked door stays shut; the player reads "The door is locked".</summary>
			Locked,

			/// <summary>A spiked door stays shut for a creature.</summary>
			Spiked,

			/// <summary>The modern scheme's convenience: a fitting key in the backpack unlocks and
			/// opens in one step (per user; the classic scheme has no such automatic check).</summary>
			UnlockAndOpen
		}

		/// <summary>
		/// Using a door (UseRect): a door that is not at rest and closed simply moves - closing
		/// needs no key, and a swing is turned round with no questions asked (UseObj on the moving
		/// door 0x1CF). A closed door asks its lock first (checkLock with key 0: locked is locked,
		/// whoever asks), then the spike: "a critter cannot open one whose owner bit 0, the spike,
		/// is set" - THE PLAYER CAN. The spike keeps creatures out, not the player; OpenDoor then
		/// takes the spike bit off. Until 2026-10-12 ours refused the player too, with "The door is
		/// spiked." (the reference's reading; the original prints that line only when looking,
		/// SpecialLook in LOOK.C).
		/// </summary>
		public static UseOutcome Use(bool pbClosedAtRest, bool pbSpiked, bool pbLocked, bool pbByPlayer, bool pbKeyAtHand)
		{
			if (!pbClosedAtRest)
				return UseOutcome.Toggle;

			if (pbLocked)
				return pbByPlayer && pbKeyAtHand ? UseOutcome.UnlockAndOpen : UseOutcome.Locked;

			if (pbSpiked && !pbByPlayer)
				return UseOutcome.Spiked;

			return UseOutcome.Toggle;
		}

		/// <summary>OpenDoor moves the leaf when the door is closed or closing.</summary>
		public static bool OpenActs(bool pbHeadingClosed)
		{
			return pbHeadingClosed;
		}

		/// <summary>CloseDoor moves the leaf when the door is open or opening.</summary>
		public static bool CloseActs(bool pbHeadingClosed)
		{
			return !pbHeadingClosed;
		}

		/// <summary>
		/// ToggleDoor looks at the object id alone: a closed door (0x140-0x147) gets OpenDoor,
		/// anything else CloseDoor - and the moving door 0x1CF is "anything else". So a door at
		/// rest always moves, a swing is turned round only while it is OPENING; a closing door
		/// goes on closing.
		/// </summary>
		public static bool ToggleActs(bool pbHeadingClosed, bool pbMoving)
		{
			return !pbMoving || !pbHeadingClosed;
		}

		/// <summary>
		/// gronk_door (conv/BABLHACK.C): mode 0 open, 1 close, 2 toggle - the three entry points
		/// above, which is why a door still swinging shut is opened by "open" and left alone by
		/// "close" (B10: Gronk and the door trap now decide alike, on the heading). Any other mode
		/// does nothing. Returns whether the leaf is to be set in motion.
		/// </summary>
		public static bool GronkTogglesDoor(int piMode, bool pbHeadingClosed, bool pbMoving)
		{
			switch (piMode)
			{
				case UWConversationSession.GronkDoorOpen: return OpenActs(pbHeadingClosed);
				case UWConversationSession.GronkDoorClose: return CloseActs(pbHeadingClosed);
				case UWConversationSession.GronkDoorToggle: return ToggleActs(pbHeadingClosed, pbMoving);
				default: return false;
			}
		}

		/// <summary>What one firing of the a_door trap does to its door.</summary>
		public struct TrapOutcome
		{
			/// <summary>The lock on the door goes and a copy of the trap's template takes its place
			/// (also when there is no template: the door is then lockless).</summary>
			public bool ReplaceLock;

			/// <summary>The leaf is to be set in motion.</summary>
			public bool Toggle;
		}

		/// <summary>
		/// The a_door trap (TRAP_DOOR in event/TRIGGER.C): on a door AT REST the lock is replaced
		/// first - taken off and a copy of the trap's linked lock put on, the same lock however
		/// often it fires -, then quality 1 opens, 2 closes, 3 toggles and any other quality leaves
		/// the leaf alone. On a MOVING door the lock is not touched; "close" and "toggle" turn an
		/// opening door round, "open" and "toggle" a closing one, nothing else happens. Until
		/// 2026-10-12 ours skipped a moving door altogether, after an IDA reading that missed the
		/// second branch (per the notes of 2026-10-06); the byte-exact decompilation has it.
		/// </summary>
		public static TrapOutcome DoorTrap(int piAction, bool pbHeadingClosed, bool pbMoving)
		{
			TrapOutcome lOOutcome = new TrapOutcome();

			if (pbMoving)
			{
				lOOutcome.Toggle = pbHeadingClosed
					? piAction == UWObjectMechanics.DoorTrapOpenAction || piAction == UWObjectMechanics.DoorTrapToggleAction
					: piAction == UWObjectMechanics.DoorTrapCloseAction || piAction == UWObjectMechanics.DoorTrapToggleAction;

				return lOOutcome;
			}

			lOOutcome.ReplaceLock = true;

			switch (piAction)
			{
				case UWObjectMechanics.DoorTrapOpenAction: lOOutcome.Toggle = OpenActs(pbHeadingClosed); break;
				case UWObjectMechanics.DoorTrapCloseAction: lOOutcome.Toggle = CloseActs(pbHeadingClosed); break;
				case UWObjectMechanics.DoorTrapToggleAction: lOOutcome.Toggle = true; break;
			}

			return lOOutcome;
		}

		/// <summary>
		/// A door that is open AT REST on a tile without the tile's door bit is a candidate for the
		/// night (DoClosingDoors in event/TRIGGER.C walks every door object of the level - a moving
		/// door is an animation object then and is not found - with an id of the open range, the
		/// portcullis 0x14E and the secret door 0x14F included: B11, decided 2026-10-12. Until then
		/// ours closed DoorMover doors only, never a portcullis).
		/// </summary>
		public static bool IsNightCandidate(bool pbOpen, bool pbMoving, bool pbTileHasDoorBit)
		{
			return pbOpen && !pbMoving && !pbTileHasDoorBit;
		}

		/// <summary>The night's roll for one candidate: rand() * 10 / 0x8000 below the chance in
		/// ten (3 for sleep, UWSleepRules). The host draws the roll only for a candidate, so the
		/// random sequence is the same as before 2026-10-12.</summary>
		public static bool NightCloses(bool pbOpen, bool pbMoving, bool pbTileHasDoorBit, int piRoll, int piChanceInTen)
		{
			return IsNightCandidate(pbOpen, pbMoving, pbTileHasDoorBit) && piRoll < piChanceInTen;
		}

		/// <summary>
		/// A door broken by damage (remove_object in combat/DAMAGE.C, the door branch): a closed
		/// one springs open - OpenDoor, with the open event and the spike bit off -, and every lock
		/// goes, open or closed; the door itself stays (its debris is "leave it"). Checked by the
		/// user in the original on 2026-08-27: a broken door opens by itself and is no longer
		/// locked afterwards. Returns whether the leaf is to open.
		/// </summary>
		public static bool BurstOpens(bool pbClosedAtRest)
		{
			return pbClosedAtRest;
		}

		/// <summary>The moving door: a door or portcullis while its leaf moves in the original (moveDoor).</summary>
		public const int MovingDoorId = 0x1CF;

		/// <summary>A moving portcullis rises or sinks this much a frame (do_animobj, animation kind 4).</summary>
		public const int PortcullisFrameRise = 6;

		/// <summary>
		/// THE MOVING DOORS A LEVEL COMES WITH (2026-12-08, a player's report from the second game's Academy: the first
		/// level's gate at 18/31 stood open from the start and no plate or lever worked it): the original's data can hold a
		/// door in the middle of its motion - the moving door 0x1CF with an entry in the level's animation list. The second
		/// game ships one, level 41 (the Academy's first) object 1020 at 18/31: closing, frame 0, 0 frames left. The original's
		/// update_animobj ends such an entry at its first step after the level loaded (EFFECT.C toast_animobj, both games):
		/// the moving door becomes the door it heads for, so the player finds a closed portcullis there. Ours had no moving
		/// door: it built the object as an animation's picture without height or collision, and the door traps found no door
		/// in the tile. Since then every listed moving door ends here when a level is entered (UWLevelLoader before the
		/// build), with the frames it had left played at once - only a save made while a door moved has any. Left out: the
		/// end's sound and its doorway test (a closing door turns round when something stands in the doorway; nothing but a
		/// creature could stand there at the load). The door takes the pictures of its new id (UWLevel.ApplyAppearance): the
		/// load gave the moving door none, and the spawner leaves out an object without one - the first build had the gate
		/// blocking but undrawn (per user 2026-12-08, test 350). Returns how many it ended.
		/// </summary>
		public static int FinishMovingDoors(UWLevel pOLevel)
		{
			if (pOLevel == null || pOLevel.Animations == null)
				return 0;

			int liEnded = 0;

			foreach (UWAnimationOverlay.Entry lOEntry in pOLevel.Animations.Entries.ToArray())
			{
				UWObject lODoor = lOEntry.Object;

				if (lODoor == null || lODoor.ID != MovingDoorId)
					continue;

				FinishMovingDoor(lODoor, lOEntry.Length);
				pOLevel.ApplyAppearance(lODoor);
				pOLevel.Animations.Remove(lODoor);
				liEnded++;
			}

			return liEnded;
		}

		/// <summary>
		/// toast_animobj on a moving door after piFramesLeft more frames (do_animobj: a portcullis moves 6 a frame): its
		/// owner field holds the door's minor class (bits 4-5) and the door it was (bits 0-3), its flag bit 3 says closing.
		/// Closing it becomes the closed door, a door (not a portcullis, low bits 6) 0x18 lower; opening it becomes the open
		/// door. Owner 0, the state flags as the levels' doors carry them (UWWorldCapture's).
		/// </summary>
		public static void FinishMovingDoor(UWObject pODoor, int piFramesLeft)
		{
			if (pODoor == null || pODoor.ID != MovingDoorId)
				return;

			int liMinor = (pODoor.Owner >> 4) & 3;
			int liState = pODoor.Owner & 0xF;
			bool lbClosing = (pODoor.Flags & 8) != 0;
			bool lbPortcullis = (liState & 7) == 6;
			int liZ = pODoor.ZPos;

			if (lbPortcullis && piFramesLeft > 0)
				liZ += (lbClosing ? -PortcullisFrameRise : PortcullisFrameRise) * piFramesLeft;

			if (lbClosing)
			{
				liState &= 7;

				if (!lbPortcullis)
					liZ -= OpenRaise;
			}
			else
				liState |= 8;

			pODoor.ID = (ushort)(UWObjectIds.FirstClosedDoor + liMinor * 16 + liState);
			pODoor.ZPos = System.Math.Clamp(liZ, 0, 127);
			pODoor.Owner = 0;
			pODoor.Flags = (ushort)(lbClosing
				? UWWorldCapture.ClosedDoorFlags
				: (lbPortcullis ? UWWorldCapture.OpenPortcullisFlags : UWWorldCapture.OpenDoorFlags));
		}

		/// <summary>OpenDoor takes the spike bit off a door it opens from rest (owner &amp; 0xFFFE;
		/// the strength bits above it are left as they are, a fresh spike overwrites them anyway).</summary>
		public static void ClearSpike(UWObject pODoor)
		{
			if (pODoor != null)
				pODoor.Owner = (ushort)(pODoor.Owner & 0xFFFE);
		}

		/// <summary>
		/// DAMAGE_OBJECT ON THE RECORD OF A DOOR WITHOUT A BODY (UnderworldExhumed combat/DAMAGE.C,
		/// read 2026-10-18): a door in a wall square, which the spawner builds no picture and so no
		/// UWDamageable for. A blast reaches it since 2026-10-18 (damage_square has no tile test,
		/// cleanup 4.0 follow-up); LEV.ARK has eight such doors without the protection bit, five
		/// secret doors of level 7 among them. damage_object's order: bit 13 or class 3 take
		/// nothing (UWObjectDamageRules.ShrugsOff), the damage is halved once per class, nothing
		/// left takes nothing, a closed door's spike (owner bit 0, strength above 0) takes the blow
		/// (UWItemApplications.TryDamageDoorSpike), else the quality goes down. piDamage has been
		/// through the resistances. True when the door broke - BurstOpenRecord follows.
		/// </summary>
		public static bool WearRecord(UWObject pODoor, int piDamage, int piQualityClass)
		{
			if (pODoor == null || UWObjectDamageRules.ShrugsOff(UWObjectDamageRules.IsProtected(pODoor), piQualityClass))
				return false;

			int liDamage = piDamage >> piQualityClass;

			if (liDamage <= 0)
				return false;

			if (UWItemApplications.TryDamageDoorSpike(pODoor, UWObjectIds.IsClosedDoor(pODoor.ID), liDamage))
				return false;

			bool lbBroken = UWObjectDamageRules.Wear(pODoor.Quality, liDamage, 0, false, out int liQuality);

			pODoor.Quality = (ushort)liQuality;

			return lbBroken;
		}

		/// <summary>
		/// REMOVE_OBJECT ON THE BROKEN RECORD (DAMAGE.C), the data half of UWDoor.BurstOpen for a
		/// door without a body: a closed door opens (OpenDoor, USEITEMS.C: the spike bit off, then
		/// the end state of the swing - the open id and flags, raised by 0x18 - as
		/// UWWorldCapture.CaptureDoor writes it for the movers), and every lock leaves its chain
		/// (remove_lock with all). OpenDoor's open event (checkTrap kind 7) is not fired: none of
		/// the bodiless doors of LEV.ARK has a chain (self-check WallSquares). Returns whether it
		/// opened, for the door's sound.
		/// </summary>
		public static bool BurstOpenRecord(UWLevel pOLevel, UWObject pODoor)
		{
			if (pODoor == null)
				return false;

			bool lbOpens = BurstOpens(UWObjectIds.IsClosedDoor(pODoor.ID));

			if (lbOpens)
			{
				ClearSpike(pODoor);
				UWWorldCapture.CaptureDoor(pOLevel, pODoor, true, true, false, 0, 0, null);
			}

			if (pOLevel != null && !pODoor.HasQuantity)
			{
				pODoor.EnsureContentsLoaded(pOLevel.Masterlist);
				pODoor.Contents.RemoveAll(pOItem => pOItem != null && pOItem.ID == UWObjectMechanics.LockObjectId);
			}

			return lbOpens;
		}

		/// <summary>
		/// The lock a door carries: the first lock object (0x10F) in the door's chain
		/// (checkLock walks the door's link for a MAJOR_SPEC minor 0 item 0xF). UWLockState
		/// resolves it the same way; this is the one place that asks for a door's lock, resolved at
		/// spawn by UWDoor (until 2026-10-12 seven sites resolved it lazily on first use).
		/// </summary>
		public static UWLockState ResolveLock(UWObject pODoor, List<UWObject> pOMasterlist)
		{
			UWLockState lOState = new UWLockState();

			lOState.EnsureResolved(pODoor, pOMasterlist);

			return lOState;
		}

		/// <summary>Every door of a level that carries a lock - for the self-check, which wants a
		/// real one.</summary>
		public static List<UWObject> FindDoorsWithLock(UWLevel pOLevel)
		{
			List<UWObject> lODoors = new List<UWObject>();

			if (pOLevel == null || pOLevel.Masterlist == null)
				return lODoors;

			foreach (UWObject lOObject in pOLevel.Masterlist)
			{
				if (lOObject == null || !UWObjectIds.IsDoor(lOObject.ID))
					continue;

				lOObject.EnsureContentsLoaded(pOLevel.Masterlist);

				if (UWLockRules.FindLoadedLock(lOObject) != null)
					lODoors.Add(lOObject);
			}

			return lODoors;
		}
	}
}
