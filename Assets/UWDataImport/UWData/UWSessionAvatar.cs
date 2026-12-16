using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE PLAYER AS THE RULES SEE HIM, FROM THE SESSION (cleanup plan 2 phase E step E2b, 2026-12-04): IUWPlayerAvatar
	/// answered from the session's player (UWSessionPlayer) - the motion core's place, heading and state, the vitals,
	/// the worn status, the inventory - and the level the player is on, with no scene.
	///
	/// WHY: the Unity side's UWPlayerAvatar asked the scene on every call - the movement component for the core, the
	/// camera where there was none - so a rule that needed the player needed a scene, and a headless run (the
	/// self-check, a replay, the trace) had no player. Since step E2 the place and the heading are the core's
	/// (decision D21: the rules see the core's eye - the original's rules take the player object's x, y and heading,
	/// the view is the picture's), since E2a the session holds the objects, since E2c the heading has its one home
	/// in the core; this is the same answers without the scene.
	///
	/// THE RULES' ONE AVATAR SINCE THE SWITCH (2026-12-04): IUWWorld.Player hands this out and the Unity one is gone.
	/// For a commit before it the two stood side by side and the smoke run compared them in every frame (step E2b):
	/// never a difference. What differs from the Unity one is only where there is no motion core - that one answered
	/// from the camera then (noclip, a view before the world), this one has no body.
	///
	/// WHAT IS STILL THE SCENE'S: leaving the combat mode (the drawn weapon is the interface's until E5), handed in
	/// as an action.
	/// </summary>
	public sealed class UWSessionAvatar : IUWPlayerAvatar
	{
		private readonly UWGameSession mOSession;

		private readonly Action mFLeaveCombatMode;

		/// <param name="pOSession">The session whose player this is.</param>
		/// <param name="pFLeaveCombatMode">What ends the combat mode in the game around (null: nothing to end).</param>
		public UWSessionAvatar(UWGameSession pOSession, Action pFLeaveCombatMode)
		{
			mOSession = pOSession;
			mFLeaveCombatMode = pFLeaveCombatMode;
		}

		public UWGameSession Session => mOSession;

		private UWSessionPlayer fPlayer => mOSession.PlayerState;

		private UWPlayerMotion fMotion => mOSession.PlayerState.Motion;

		/// <summary>A body is a motion core: the session's player has one from the first frame of a world on.</summary>
		public bool HasBody => fMotion != null;

		/// <summary>The core's tile and eighth cell at a zpos: the original's x &gt;&gt; 8 and (x &gt;&gt; 5) &amp; 7 of
		/// the player object's place.</summary>
		private static UWSpot fSpot(UWPlayerMotion pOMotion, int piZPos)
		{
			return new UWSpot(new UWTilePos(pOMotion.TileX, pOMotion.TileY), (pOMotion.Params.X >> 5) & 7, (pOMotion.Params.Y >> 5) & 7, piZPos);
		}

		/// <summary>A fine coordinate of the core with its fraction on a horizontal axis of the world's units
		/// (UWUnits' scale, the half tile of the axes, no rounding).</summary>
		private static float fWorldAxis(float pfFine)
		{
			return (pfFine * UWWorldScale.UnitsPerOriginalUnit) - UWWorldScale.TileHalfSize;
		}

		/// <summary>The zpos of the floor under the core's place, clamped to 0..127: the tile's floor, on a slope
		/// its height at the point (UWTileQueries.FloorHeightAt); 0 without a level or outside it.</summary>
		private int fFloorZPos(UWPlayerMotion pOMotion)
		{
			UWLevel lOLevel = mOSession.World.CurrentLevel;

			if (lOLevel == null || lOLevel.TileData == null)
				return 0;

			UWTile lOTile = lOLevel.GetTile(pOMotion.TileX, pOMotion.TileY);

			if (lOTile == null)
				return 0;

			float lfFloor = UWTileQueries.FloorHeightAt(lOTile, fWorldAxis(pOMotion.FineX), fWorldAxis(pOMotion.FineY), pOMotion.TileX, pOMotion.TileY);

			return UWMath.Clamp(UWUnits.WorldToZPos(lfFloor), 0, 127);
		}

		public UWSpot FloorSpot
		{
			get
			{
				UWPlayerMotion lOMotion = fMotion;

				return lOMotion != null ? fSpot(lOMotion, fFloorZPos(lOMotion)) : UWSpot.Nowhere;
			}
		}

		public UWSpot FeetSpot
		{
			get
			{
				UWPlayerMotion lOMotion = fMotion;

				return lOMotion != null ? FeetSpotOf(lOMotion) : UWSpot.Nowhere;
			}
		}

		/// <summary>A motion core's feet as a spot: its tile, its eighth cell and its feet's zpos - what the reach
		/// measures from (UWPlayerReach).</summary>
		public static UWSpot FeetSpotOf(UWPlayerMotion pOMotion)
		{
			return fSpot(pOMotion, pOMotion.FeetZPos);
		}

		public void GetEyePosition(out float pfX, out float pfZ)
		{
			UWPlayerMotion lOMotion = fMotion;

			pfX = lOMotion != null ? fWorldAxis(lOMotion.FineX) : 0f;
			pfZ = lOMotion != null ? fWorldAxis(lOMotion.FineY) : 0f;
		}

		public float ViewYawDegrees
		{
			get
			{
				UWPlayerMotion lOMotion = fMotion;

				return lOMotion != null ? UWUnits.AngleToDegrees(lOMotion.CameraYaw) : 0f;
			}
		}

		public bool IsSwimming
		{
			get
			{
				UWPlayerMotion lOMotion = fMotion;

				return lOMotion != null && lOMotion.CurrentState == UWPlayerMotion.State.Swimming;
			}
		}

		public bool IsOnLava
		{
			get
			{
				UWPlayerMotion lOMotion = fMotion;

				return lOMotion != null && lOMotion.CurrentState == UWPlayerMotion.State.Lava;
			}
		}

		/// <summary>Not airborne, not hovering by Levitate or Fly, and not in water - lava is ground
		/// (UWPlayerMovement.IsWalkingOnGround, which the Unity avatar asks). True without a motion.</summary>
		public bool IsOnGround
		{
			get
			{
				UWPlayerMotion lOMotion = fMotion;

				if (lOMotion == null)
					return true;

				bool lbHovering = lOMotion.CurrentState == UWPlayerMotion.State.Levitating || lOMotion.CurrentState == UWPlayerMotion.State.Flying;

				return !lOMotion.IsAirborne && !lbHovering && !lOMotion.IsInWater;
			}
		}

		public UWInventoryModel Inventory => fPlayer.Inventory;

		public UWPlayerVitals Vitals => fPlayer.Vitals;

		public void LeaveCombatMode()
		{
			if (mFLeaveCombatMode != null)
				mFLeaveCombatMode();
		}

		public int DamageTypeProof
		{
			get
			{
				UWArmourProtection.Status lOStatus = fPlayer.Status;

				return lOStatus != null ? lOStatus.DamageTypeProof : 0;
			}
		}

		public void BounceUp(int piIntensity)
		{
			UWPlayerMotion lOMotion = fMotion;

			if (piIntensity > 0 && lOMotion != null)
				lOMotion.Bounce(piIntensity);
		}

		public bool Jump(int piForce, bool pbStop, int piMinimum)
		{
			UWPlayerMotion lOMotion = fMotion;

			return lOMotion != null && lOMotion.Jump(piForce, pbStop, piMinimum);
		}

		public void FollowFloor(int piOldZPos, int piNewZPos, bool pbSetHeight)
		{
			UWPlayerMotion lOMotion = fMotion;

			if (lOMotion != null)
				lOMotion.FollowFloor(piOldZPos, piNewZPos, pbSetHeight);
		}
	}
}
