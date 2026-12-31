using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE WEAPON PICTURE'S SWAY WITH THE MOVEMENT: the original's jitter of the weapon while walking (UWHeadBobRules), rolled
    /// and drawn here for the classic frame (UWGameUI.Update) and the modern weapon view
    /// (UWModernWeaponView) alike - one state, asked once a frame by whichever view shows the weapon. The second game's
    /// screens have one of their own (jiggle_weapon is the same in both
    /// games, uw2 ui/PANELS.C:587, called from do_fbuf_bms).
    /// </summary>
    public sealed class UWWeaponSway
    {
        public UWWeaponSway(UWGameUI ui)
            : this(ui, () => ui._character != null && ui._character.Weapon.CanAttack)
        {
        }

        /// <summary>swaying: whether the weapon stands ready (the original's get_wfr sets the offset to 0 in every
        /// other step - drawing, sheathing, swinging).</summary>
        public UWWeaponSway(UWSceneBehaviour owner, System.Func<bool> swaying)
        {
            _owner = owner;
            _swaying = swaying;
        }

        private readonly UWSceneBehaviour _owner;

        private readonly System.Func<bool> _swaying;

        /// <summary>The weapon's jitter: the rolled offset and the drawn one - the same under
        /// Original, the drawn one gliding after the rolled one under Smooth.</summary>
        private float _weaponJitterTarget;

        private float _weaponJitter;

        private float _weaponJitterRollTimer;

        /// <summary>
        /// The weapon's jitter while moving, in pixels of the 320x200 frame, always to the left -
        /// the original's rule (UWHeadBobRules: the level from the speed, 0 to 4 or 0 to 9 pixels,
        /// kept above 85 per cent, 0 while swinging). Its own three-way switch
        /// (UWUserSettings.WeaponJitterMode): Original rolls twenty times a second and
        /// jumps - the original as at twenty frames a second; Smooth rolls six times a second,
        /// glides and is scaled by its strength slider; Off draws the weapon still. Both are the
        /// same at every frame rate of ours.
        /// </summary>
        internal float Offset()
        {
            UWPlayerMovement movement = _owner.Scene.PlayerMovement;
            UWHeadBobRules.ModeEnum mode = _owner.Scene.Settings.WeaponJitterMode;

            if (mode == UWHeadBobRules.ModeEnum.Off || movement == null || _swaying == null || !_swaying())
            {
                _weaponJitterTarget = 0f;
                _weaponJitter = 0f;
                _weaponJitterRollTimer = 0f;
                return 0f;
            }

            bool smooth = mode == UWHeadBobRules.ModeEnum.Smooth;
            float rolls = smooth ? UWHeadBobRules.WeaponSmoothRollsPerSecond : UWHeadBobRules.WeaponRollsPerSecond;

            _weaponJitterRollTimer -= Time.deltaTime;

            if (_weaponJitterRollTimer <= 0f)
            {
                _weaponJitterRollTimer += 1f / rolls;

                if (_weaponJitterRollTimer < 0f)
                    _weaponJitterRollTimer = 0f;

                float fraction = movement.NormalForwardSpeed > 0f && movement.IsWalkingOnGround
                    ? movement.SmoothedHorizontalSpeed / movement.NormalForwardSpeed
                    : 0f;

                if (fraction < UWHeadBobRules.StandingFraction)
                    fraction = 0f;

                int range = UWHeadBobRules.GetWeaponJitterRange(UWHeadBobRules.GetWeaponJitterLevel(fraction));

                if (range == 0)
                    _weaponJitterTarget = 0f;
                else if (range > 0)
                    _weaponJitterTarget = -_owner.Scene.Session.PresentationRandom.Next(range) * (smooth ? _owner.Scene.Settings.WeaponJitterStrength : 1f);
            }

            _weaponJitter = smooth
                ? Mathf.Lerp(_weaponJitter, _weaponJitterTarget,
                    1f - Mathf.Exp(-UWHeadBobRules.WeaponSmoothGlidePerSecond * Time.deltaTime))
                : _weaponJitterTarget;

            return _weaponJitter;
        }
    }
}
