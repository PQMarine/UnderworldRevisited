#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>The aim of a shot handed in by the host: the modern scheme's ray needs the ammunition's speed byte
    /// (UWPlayerRangedRules.Shoot asks it after the ammunition was found, as MissileRelease does).</summary>
    public delegate void UWMissileAimer(int speedByte, out int heading, out int pitch);

    /// <summary>
    /// THE PLAYER'S RANGED COMBAT - bow, crossbow and sling (UW.EXE GetPlayerWeapon's check_ammo, MissileRelease (the
    /// combat variant's), CheckForAmmo_seg022_E78; UnderworldExhumed combat/COMBAT.C).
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
    /// / 6 - the original's own heading and pitch, not the drawn camera's: the shake and the swimmer's view do not move the aim.
    /// </summary>
    public sealed class UWPlayerRangedRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.PlayerRangedRules).</summary>
        public UWPlayerRangedRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>Weapon type of physical projectiles: whatever carries it is ammunition, not a launcher.</summary>
        public const int AmmunitionWeaponType = 0xC0;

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
        public bool TryGetAmmunitionId(int weaponId, out int ammunitionId)
        {
            ammunitionId = -1;

            if (_session.Data == null || weaponId < UWObjectMechanics.FirstAmmunitionObjectId
                || weaponId > UWObjectMechanics.FirstAmmunitionObjectId + 0xF)
                return false;

            int type = _session.Data.ObjectProperties.GetRangedType(weaponId);

            if (type == AmmunitionWeaponType || type > 0xF)
                return false;

            ammunitionId = UWObjectMechanics.FirstAmmunitionObjectId + type;

            return true;
        }

        /// <summary>The launcher in the main hand and its ammunition id; null when the hand holds none.</summary>
        public UWObject? LauncherInHand(UWInventoryModel? inventory, out int ammunitionId)
        {
            ammunitionId = -1;

            UWObject? weapon = inventory != null ? inventory.GetEquipped(inventory.MainHandSlot) : null;

            return weapon != null && TryGetAmmunitionId(weapon.ID, out ammunitionId) ? weapon : null;
        }

        /// <summary>Matching ammunition anywhere on the player, bags included (UWInventoryModel.FindCarried).</summary>
        public UWObject? FindAmmunition(UWInventoryModel? inventory, int ammunitionId)
        {
            return inventory != null ? inventory.FindCarried(item => item.ID == ammunitionId) : null;
        }

        /// <summary>
        /// THE AMMUNITION ASKED AT THE START OF THE SHOT (GetPlayerWeapon -> check_ammo): a launcher without its ammunition
        /// says so at once and the attack does not begin, as in the original. True when the hand holds no
        /// launcher or its ammunition is there.
        /// </summary>
        public bool CheckAmmunitionToBegin(UWInventoryModel? inventory, IUWMessageSink say)
        {
            if (LauncherInHand(inventory, out int ammunitionId) == null || FindAmmunition(inventory, ammunitionId) != null)
                return true;

            say.AddMessage(_session.Texts.Items.NoAmmunition(ammunitionId));

            return false;
        }

        /// <summary>
        /// THE SHOT ON THE RELEASE. False when the hand holds no launcher - the caller strikes instead; true otherwise, shot or
        /// not (nobody strikes with a bow in hand). Without ammunition the line; else the aim, the flight, the piece taken
        /// when the flight was placed, "You need more space to fire that weapon." with the game's sound when it was not, and
        /// the twang.
        /// </summary>
        public bool Shoot(UWInventoryModel? inventory, UWPlayerVitals? vitals, UWMissileWorld? missiles,
            IUWPresentation? show, IUWMessageSink say, UWMissileAimer aim)
        {
            UWObject? weapon = LauncherInHand(inventory, out int ammunitionId);

            if (weapon == null)
                return false;

            UWObject? ammunition = FindAmmunition(inventory, ammunitionId);

            if (ammunition == null)
            {
                say.AddMessage(_session.Texts.Items.NoAmmunition(ammunitionId));

                return true;
            }

            IUWCombatVariant combat = _session.Game.Combat;
            UWCombatFacts combatFacts = _session.Game.Facts.Combat;
            bool fired = Launch(vitals, missiles, show, say, aim, ammunitionId, ammunition, weapon.ID,
                combat, combatFacts);

            // MissileRelease: the piece is taken only when the missile could be placed; blocked, it stays in the pack.
            if (fired)
                inventory?.TryConsumeOne(ammunition);

            if (combat.Twangs(weapon.ID, fired) && show != null)
                show.PlaySoundAtPlayer(UWSoundEffectId.BowTwang);

            return true;
        }

        /// <summary>One piece fired: false when there is no room in front of the player. A missile hit always counts with
        /// charge 0x80 however far the bow was drawn; the flight carries the base, its dice are rolled at the hit.</summary>
        private bool Launch(UWPlayerVitals? vitals, UWMissileWorld? missiles, IUWPresentation? show,
            IUWMessageSink say, UWMissileAimer aim, int ammunitionId, UWObject ammunition, int launcherId,
            IUWCombatVariant combat, UWCombatFacts combatFacts)
        {
            UWGameData? data = _session.Data;

            if (missiles == null || data == null)
                return false;

            int speedByte = data.ObjectProperties.GetRangedSpeed(ammunitionId);
            int heading = 0;
            int pitch = 0;

            aim(speedByte, out heading, out pitch);

            int skill = vitals != null ? vitals.Skills.GetSkill(UWSkill.Missile) : 0;
            UWFlight? flight = missiles.LaunchFromSessionPlayer(null, ammunitionId, heading, pitch, speedByte,
                _session.PlayerAttack.GetMissileBaseDamage(ammunitionId, skill), UWDamageTypes.Missile, -1,
                ammunition.Quality, combat.ShotSound(launcherId));

            if (flight != null)
                return true;

            if (combatFacts.NoRoomSound != UWAttackResolution.NoSound && show != null)
                show.PlaySoundAtPlayer(combatFacts.NoRoomSound);

            say.AddGeneralMessage(combatFacts.NoRoomToFireString);

            return false;
        }

        /// <summary>
        /// THE CLASSIC AIM from a pointer at x/y of a view window centred at centreX/centreY: heading 1 + ((x - cx) *
        /// 5) / 13 in 256ths beside the view's (idiv's truncation towards zero, clockwise positive), pitch the view's / 0x300
        /// plus (y - cy) / 6 (positive up), clamped to the five bit field.
        /// </summary>
        /// <param name="viewYaw">The view's yaw in the original's 16 bit units (UWPlayerMotion.CameraYaw).</param>
        /// <param name="viewPitch">The view's pitch in the original's 16 bit units, positive up (UWSessionPlayer.ViewPitch).</param>
        public static void AimFromPointer(int x, int y, int centreX, int centreY, int viewYaw, int viewPitch,
            out int heading, out int pitch)
        {
            int aside = 1 + (((x - centreX) * 5) / 0xD);

            pitch = UWMath.Clamp((viewPitch / 0x300) + ((y - centreY) / 6), LowestPitch, HighestPitch);
            heading = ((((viewYaw & 0xFFFF) >> 8) & 0xFF) + aside + 0x100) & 0xFF;
        }

        /// <summary>AimFromPointer with the session player's view: the motion core's yaw and the look's pitch (D121 (b)).
        /// Straight ahead and level without a session player.</summary>
        public void AimOfSessionPlayer(int x, int y, int centreX, int centreY, out int heading, out int pitch)
        {
            UWSessionPlayer player = _session.PlayerState;
            UWPlayerMotion? motion = player != null ? player.Motion : null;

            AimFromPointer(x, y, centreX, centreY, motion != null ? motion.CameraYaw : 0, player != null ? player.ViewPitch : 0,
                out heading, out pitch);
        }
    }
}
