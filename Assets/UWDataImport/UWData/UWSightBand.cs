namespace UWDataImport.UWData
{
	/// <summary>Where the eye stands and looks: its tile and its yaw (16 bits, 0 = +y, 0x4000 = +x).</summary>
	public readonly struct UWSightEye
	{
		public readonly UWTilePos Tile;

		public readonly int Yaw;

		public UWSightEye(UWTilePos pOTile, int piYaw)
		{
			Tile = pOTile;
			Yaw = piYaw;
		}
	}

	/// <summary>
	/// THE SIGHT BAND (cleanup plan 2 G-f3e-2, decided with G-f3e): what the light's render band draws can be looked at and
	/// addressed, nothing beyond it - the rows ahead of the eye in its quadrant against the viewing distance of the
	/// player's light (SHADES.DAT). Measured on the session: the eye is the motion's tile and camera yaw; a view that
	/// roams away from the body (the roaming sight) hands its own eye. Until this step Interaction.IsInSightBand measured
	/// from the camera's transform.
	///
	/// MEASURED (per user in the original, save 4, level 2): standing on tile 34/15 at fine position 1 and looking east at
	/// the wall of the solid tile 38, whose face is drawn on tile 37 and therefore lies three rows ahead, it reads "You see
	/// a rough hewn wall."; one hair further west the player stands on tile 33, the face is the fourth row and the answer is
	/// "You see nothing.". Carrying no light that is light level 0, viewing distance 3 - and with the Taper of Sacrifice
	/// (brightness 3, viewing distance 4) it is exactly one tile more.
	/// </summary>
	public static class UWSightBand
	{
		/// <summary>The session's eye: the motion's tile and its camera yaw.</summary>
		public static UWSightEye EyeOf(UWGameSession pOSession)
		{
			UWPlayerMotion lOMotion = pOSession != null ? pOSession.PlayerState.Motion : null;

			if (lOMotion == null)
				return new UWSightEye(UWSpot.Nowhere.Tile, 0);

			return new UWSightEye(new UWTilePos(lOMotion.Params.X >> 8, lOMotion.Params.Y >> 8), lOMotion.CameraYaw);
		}

		/// <summary>The rows the light reaches (the shade of the player's light rule level), the render band's full depth
		/// without one.</summary>
		public static int ViewingDistance(UWGameSession pOSession)
		{
			UWPlayerLight lOLight = pOSession != null ? pOSession.PlayerState.Light : null;
			UWShades lOShades = pOSession != null && pOSession.Data != null ? pOSession.Data.Shades : null;

			return lOLight != null && lOShades != null && lOShades.TryGet(lOLight.RuleLevel, out UWShades.Entry lOShade)
				? lOShade.ViewingDistance : UWExplorationRules.RenderBandMaxDepth;
		}

		/// <summary>The quadrant the yaw looks into: 0 +y, 1 +x, 2 -y, 3 -x (the nearest of the four).</summary>
		public static int QuadrantOf(int piYaw)
		{
			return (((piYaw & 0xFFFF) + 0x2000) >> 14) & 3;
		}

		/// <summary>Whether pOTarget's tile lies within piViewingDistance rows ahead of the eye in its quadrant.</summary>
		public static bool Reaches(UWSightEye pOEye, UWTilePos pOTarget, int piViewingDistance)
		{
			UWTilePos lOForward = UWExplorationRules.ForwardOfQuadrant(QuadrantOf(pOEye.Yaw));
			int liRow = ((pOTarget.X - pOEye.Tile.X) * lOForward.X) + ((pOTarget.Y - pOEye.Tile.Y) * lOForward.Y);

			return liRow <= piViewingDistance;
		}

		/// <summary>The same from the session's eye and light.</summary>
		public static bool Reaches(UWGameSession pOSession, UWTilePos pOTarget)
		{
			return Reaches(EyeOf(pOSession), pOTarget, ViewingDistance(pOSession));
		}
	}
}
