namespace UWDataImport.UWData
{
	/// <summary>The aim of a shot handed in by the host: the modern scheme's ray needs the ammunition's speed byte
	/// (UWPlayerRangedRules.Shoot asks it after the ammunition was found, as MissileRelease does).</summary>
	public delegate void UWMissileAimer(int piSpeedByte, out int piHeading, out int piPitch);

	/// <summary>
	/// THE PLAYER'S RANGED COMBAT - bow, crossbow and sling (UW.EXE GetPlayerWeapon's check_ammo, MissileRelease (the
	/// combat variant's), CheckForAmmo_seg022_E78; UnderworldExhumed combat/COMBAT.C). The core's since cleanup plan 2 phase G step G-b5
	/// (2026-12-18); UWPlayerMissiles (Unity) held it until then and still answers the hosts.
	///
	/// WHICH AMMUNITION a launcher takes is told by the launcher itself: its weapon type in the projectile table is the
	/// ammunition number counted from the sling stone - sling 0, crossbow 1, bow 2: stone, bolt, arrow (creatures use the
	/// same mapping). It is looked for anywhere on the player, bags included, in the original's order.
	/// THE SHOT: the ammunition asked at the start (no wind-up without it); at the release the aim, the flight from the
	/// player's feet in the motion core (UWMissileWorld.LaunchFromSessionPlayer) with the missile skill's base damage and
	/// the piece's quality as its life; the piece taken only when the flight could be placed; the twang (bow and crossbow,
	/// the first game also when there was no room).
	/// THE CLASSIC AIM from the pointer in the view window (InitPlayerProjectilesValues / player_settr): the heading the
	/// motion core's view yaw plus 1 + (x - centre) * 5 / 13, the pitch the session's view pitch / 0x300 plus (y - centre)
	/// / 6 - the original's own heading and pitch, not the drawn camera's (D121 (b): the shake and the swimmer's view no
	/// longer move the aim).
	/// </summary>
	public static class UWPlayerRangedRules
	{
		/// <summary>Weapon type of physical projectiles: whatever carries it is ammunition, not a launcher.</summary>
		public const int AmmunitionWeaponType = 0xC0;

		/// <summary>The life of a flight whose piece was not found again (MissileRelease copies the piece's quality).</summary>
		public const int NoPieceLife = 0x3F;

		/// <summary>The aim's centre of the first game's view window (InitPlayerProjectilesValues).</summary>
		public const int ViewCentreX = 0x56;

		/// <summary>The aim's centre of the first game's view window, vertically.</summary>
		public const int ViewCentreY = 0x38;

		/// <summary>Projectile_Pitch is a five bit field with 16 as level. UW.EXE would wrap a value outside it; our look
		/// reaches further up and down than the original's, so a wrap would throw backwards through the floor - clamped.</summary>
		public const int LowestPitch = -16;

		/// <summary>The highest pitch of the field.</summary>
		public const int HighestPitch = 15;

		/// <summary>Which ammunition belongs to the weapon; false if it is no launcher. The projectile table covers 0x10 to
		/// 0x1F: everything in it that is not ammunition itself and names a known ammunition type is a launcher.</summary>
		public static bool TryGetAmmunitionId(DataImport pOData, int piWeaponId, out int piAmmunitionId)
		{
			piAmmunitionId = -1;

			if (pOData == null || pOData.ObjectProperties == null || piWeaponId < UWObjectMechanics.FirstAmmunitionObjectId
				|| piWeaponId > UWObjectMechanics.FirstAmmunitionObjectId + 0xF)
				return false;

			int liType = pOData.ObjectProperties.GetRangedType(piWeaponId);

			if (liType == AmmunitionWeaponType || liType > 0xF)
				return false;

			piAmmunitionId = UWObjectMechanics.FirstAmmunitionObjectId + liType;

			return true;
		}

		/// <summary>The launcher in the main hand and its ammunition id; null when the hand holds none.</summary>
		public static UWObject LauncherInHand(DataImport pOData, UWInventoryModel pOInventory, out int piAmmunitionId)
		{
			piAmmunitionId = -1;

			UWObject lOWeapon = pOInventory != null ? pOInventory.GetEquipped(pOInventory.MainHandSlot) : null;

			return lOWeapon != null && TryGetAmmunitionId(pOData, lOWeapon.ID, out piAmmunitionId) ? lOWeapon : null;
		}

		/// <summary>Matching ammunition anywhere on the player, bags included (UWInventoryModel.FindCarried).</summary>
		public static UWObject FindAmmunition(UWInventoryModel pOInventory, int piAmmunitionId)
		{
			return pOInventory != null ? pOInventory.FindCarried(pOItem => pOItem.ID == piAmmunitionId) : null;
		}

		/// <summary>
		/// THE AMMUNITION ASKED AT THE START OF THE SHOT (GetPlayerWeapon -> check_ammo): a launcher without its ammunition
		/// says so at once and the attack does not begin (per user on the original 2026-10-22). True when the hand holds no
		/// launcher or its ammunition is there.
		/// </summary>
		public static bool CheckAmmunitionToBegin(DataImport pOData, UWInventoryModel pOInventory, IUWMessageSink pISay)
		{
			if (LauncherInHand(pOData, pOInventory, out int liAmmunitionId) == null || FindAmmunition(pOInventory, liAmmunitionId) != null)
				return true;

			if (pISay != null)
				pISay.AddMessage(UWItemMessages.NoAmmunition(pOData, liAmmunitionId));

			return false;
		}

		/// <summary>
		/// THE SHOT ON THE RELEASE. False when the hand holds no launcher - the caller strikes instead; true otherwise, shot or
		/// not (nobody strikes with a bow in hand). Without ammunition the line; else the aim, the flight, the piece taken
		/// when the flight was placed, "You need more space to fire that weapon." with the game's sound when it was not, and
		/// the twang.
		/// </summary>
		/// <param name="pOShooter">Whom the flight reports to (the host's missile host).</param>
		public static bool Shoot(DataImport pOData, UWInventoryModel pOInventory, UWPlayerVitals pOVitals, UWMissileWorld pOMissiles,
			IUWPresentation pIShow, IUWMessageSink pISay, UWMissileAimer pOAim, object pOShooter)
		{
			UWObject lOWeapon = LauncherInHand(pOData, pOInventory, out int liAmmunitionId);

			if (lOWeapon == null)
				return false;

			UWObject lOAmmunition = FindAmmunition(pOInventory, liAmmunitionId);

			if (lOAmmunition == null)
			{
				if (pISay != null)
					pISay.AddMessage(UWItemMessages.NoAmmunition(pOData, liAmmunitionId));

				return true;
			}

			IUWCombatVariant lICombat = UWGameSession.Current.Game.Combat;
			bool lbFired = fLaunch(pOData, pOVitals, pOMissiles, pIShow, pISay, pOAim, pOShooter, liAmmunitionId, lOAmmunition, lOWeapon.ID,
				lICombat);

			// MissileRelease: the piece is taken only when the missile could be placed; blocked, it stays in the pack.
			if (lbFired)
				pOInventory.TryConsumeOne(lOAmmunition);

			if (lICombat.Twangs(lOWeapon.ID, lbFired) && pIShow != null)
				pIShow.PlaySoundAtPlayer(UWSoundEffectId.BowTwang);

			return true;
		}

		/// <summary>One piece fired: false when there is no room in front of the player. A missile hit always counts with
		/// charge 0x80 however far the bow was drawn; the flight carries the base, its dice are rolled at the hit.</summary>
		private static bool fLaunch(DataImport pOData, UWPlayerVitals pOVitals, UWMissileWorld pOMissiles, IUWPresentation pIShow,
			IUWMessageSink pISay, UWMissileAimer pOAim, object pOShooter, int piAmmunitionId, UWObject pOAmmunition, int piLauncherId,
			IUWCombatVariant pICombat)
		{
			if (pOMissiles == null)
				return false;

			int liSpeedByte = pOData.ObjectProperties.GetRangedSpeed(piAmmunitionId);
			int liHeading = 0;
			int liPitch = 0;

			if (pOAim != null)
				pOAim(liSpeedByte, out liHeading, out liPitch);

			int liSkill = pOVitals != null ? pOVitals.GetSkill(UWPlayerData.Skill.Missile) : 0;
			UWFlight lOFlight = pOMissiles.LaunchFromSessionPlayer(null, piAmmunitionId, liHeading, liPitch, liSpeedByte,
				UWPlayerAttack.GetMissileBaseDamage(pOData, piAmmunitionId, liSkill), UWDamageTypes.Missile, -1, pOShooter,
				pOAmmunition != null ? pOAmmunition.Quality : NoPieceLife, pICombat.ShotSound(piLauncherId));

			if (lOFlight != null)
				return true;

			if (pICombat.NoRoomSound != UWAttackResolution.NoSound && pIShow != null)
				pIShow.PlaySoundAtPlayer(pICombat.NoRoomSound);

			if (pISay != null)
				pISay.AddGeneralMessage(pICombat.NoRoomToFireString);

			return false;
		}

		/// <summary>
		/// THE CLASSIC AIM from a pointer at piX/piY of a view window centred at piCentreX/piCentreY: heading 1 + ((x - cx) *
		/// 5) / 13 in 256ths beside the view's (idiv's truncation towards zero, clockwise positive), pitch the view's / 0x300
		/// plus (y - cy) / 6 (positive up), clamped to the five bit field.
		/// </summary>
		/// <param name="piViewYaw">The view's yaw in the original's 16 bit units (UWPlayerMotion.CameraYaw).</param>
		/// <param name="piViewPitch">The view's pitch in the original's 16 bit units, positive up (UWSessionPlayer.ViewPitch).</param>
		public static void AimFromPointer(int piX, int piY, int piCentreX, int piCentreY, int piViewYaw, int piViewPitch,
			out int piHeading, out int piPitch)
		{
			int liAside = 1 + (((piX - piCentreX) * 5) / 0xD);

			piPitch = UWMath.Clamp((piViewPitch / 0x300) + ((piY - piCentreY) / 6), LowestPitch, HighestPitch);
			piHeading = ((((piViewYaw & 0xFFFF) >> 8) & 0xFF) + liAside + 0x100) & 0xFF;
		}

		/// <summary>AimFromPointer with the session player's view: the motion core's yaw and the look's pitch (D121 (b)).
		/// Straight ahead and level without a session player.</summary>
		public static void AimOfSessionPlayer(int piX, int piY, int piCentreX, int piCentreY, out int piHeading, out int piPitch)
		{
			UWSessionPlayer lOPlayer = UWSessionPlayer.Current;
			UWPlayerMotion lOMotion = lOPlayer != null ? lOPlayer.Motion : null;

			AimFromPointer(piX, piY, piCentreX, piCentreY, lOMotion != null ? lOMotion.CameraYaw : 0, lOPlayer != null ? lOPlayer.ViewPitch : 0,
				out piHeading, out piPitch);
		}
	}
}
