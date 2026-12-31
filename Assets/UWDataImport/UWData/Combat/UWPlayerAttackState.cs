#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE PLAYER'S BLOW FROM THE PRESS TO THE HIT FRAME: the press (where it went
    /// down, from the pad or not), the kind of blow and the clicked ninth, the charge counted after
    /// the wind-up (player_attack's play_pow), and what the release keeps for the hit frame - the
    /// charge, the kind and the ninth. The weapon's wind-up, the input and the clock are the Unity
    /// side's; nothing here reads the engine.
    ///
    /// THE KIND OF BLOW is the weapon animation's AttackTypes: Hack the overhead bash (the original
    /// table's bash), Stab, Slash, and Ready for "none chosen yet" - the original table knows exactly the three of UWCombat.
    /// </summary>
    public sealed class UWPlayerAttackState
    {
        /// <summary>The middle ninth, 5 - the slash in the middle column.</summary>
        public const int MiddleNinth = 5;

        /// <summary>Above this height in the view window lies the upper third, below
        /// LowerThirdFraction the lower one. 0 is the bottom.</summary>
        public const float UpperThirdFraction = 2f / 3f;

        public const float LowerThirdFraction = 1f / 3f;

        /// <summary>One charge step after the wind-up, in PIT ticks (256 a second): the default of the rule set's
        /// combat.player.chargeStepTicks. THE ORIGINAL'S 0x10 (uw1 combat/COMBAT.C player_attack, the second game's the
        /// same: the weapon's speed added for every 16 ticks of the game clock, the rest carried), 62.5 ms.</summary>
        public const int ChargeStepTicks = 16;

        /// <summary>The fist's speed, for a weapon table that cannot be read.</summary>
        public const int FallbackChargeSpeed = 15;

        /// <summary>How far the view has to look up or down, in degrees, for a bash or a thrust
        /// (modern scheme).</summary>
        public const float ModernSwingPitch = 12f;

        /// <summary>
        /// Is attack in progress?
        /// </summary>
        public bool IsAttacking { get; set; }

        /// <summary>A strike is running and waiting for its hit frame.</summary>
        public bool BlowPending { get; set; }

        /// <summary>The current right-button press began in the viewport - only such a press charges
        /// the weapon (see UWPlayerAttackController, IUWAttackHost.PressAimed).</summary>
        public bool PressInViewport { get; set; }

        /// <summary>The weapon button's press came from the gamepad's trigger (UWGamepad): it strikes
        /// at the crosshair whatever the mouse pointer lies on.</summary>
        public bool FromPad { get; set; }

        /// <summary>The kind chosen for the running blow; Ready before the first.</summary>
        public AttackTypes Kind { get; private set; } = AttackTypes.Ready;

        /// <summary>The clicked ninth of the view, 1 to 9 from the bottom left (player_attack's swing,
        /// resolve_attack's towhere) - chosen with the attack kind (UWAttackFrameInput.AimBy),
        /// kept for the hit frame like the kind.</summary>
        public int Ninth { get; private set; } = MiddleNinth;

        /// <summary>What the release kept for the hit frame: the charge (0 to 1), the kind and the
        /// ninth. The charge counter is passed on unchanged; the conversion to the weapon's damage
        /// factor only happens on the hit (UWCombat.MapCharge).</summary>
        public float PendingCharge { get; private set; }

        public AttackTypes PendingKind { get; private set; } = AttackTypes.Ready;

        public int PendingNinth { get; private set; } = MiddleNinth;

        /// <summary>The charge of the blow, 0 to 100 - player_attack's play_pow (see StepCharge).</summary>
        public int PlayPow { get; private set; }

        /// <summary>The time gathered towards the next charge step, in fine ticks times 1000 - so a step of whole
        /// milliseconds is a whole number of them; below 0 until the first frame after the wind-up (player_attack's
        /// elapsed of -1).</summary>
        private long _chargeGathered = -1;

        /// <summary>What one charge step adds - the melee table's speed of the weapon in hand.</summary>
        public int ChargeSpeed { get; private set; }

        /// <summary>The charge from 0 (none) to 1 (max): play_pow / 100.</summary>
        public float Charge => PlayPow / (float)UWCombat.FullCharge;

        /// <summary>play_pow 0 and the step clock stopped (player_attack at the swing's start).</summary>
        public void ClearCharge()
        {
            PlayPow = 0;
            _chargeGathered = -1;
        }

        /// <summary>
        /// Begins a strike: the wind-up starts, the charge waits for it (StepCharge, by the
        /// weapon's speed). The kind is chosen before (SetKind, SetColumn).
        /// </summary>
        public void Begin(int chargeSpeed)
        {
            ClearCharge();
            ChargeSpeed = chargeSpeed;
            IsAttacking = true;
        }

        /// <summary>
        /// player_attack's charge while the button is held, once the wind-up is through (the caller
        /// asks the weapon): on the first frame after it the clock starts (elapsed -1 to 0), then
        /// for every stepTicks (combat.player.chargeStepTicks; 0 or less takes the default) the
        /// weapon's speed is added, capped at 100. A launcher never charges.
        ///
        /// THE TIME COMES IN FINE TICKS of the session clock (UWSessionClock.FrameFineTicks, 65536 a second). As the original
        /// (uw1 combat/COMBAT.C player_attack: 'while (elapsed > 0x10)'), a step needs MORE than stepTicks gathered and the
        /// rest is carried.
        /// </summary>
        public void StepCharge(int fineTicks, int stepTicks)
        {
            if (_chargeGathered < 0)
            {
                _chargeGathered = 0;

                return;
            }

            long step = (stepTicks > 0 ? stepTicks : ChargeStepTicks) * (long)UWSessionClock.FineTicksPerTick;

            if (fineTicks > 0)
                _chargeGathered += fineTicks;

            while (_chargeGathered > step)
            {
                PlayPow = Math.Min(UWCombat.FullCharge, PlayPow + ChargeSpeed);
                _chargeGathered -= step;
            }
        }

        /// <summary>
        /// The release keeps the charge, the kind and the ninth for the hit frame. Whether the
        /// release becomes a strike depends solely on the windup: if it has completed, the strike
        /// happens, otherwise it plays backwards and the weapon returns to ready (as in
        /// the original). The minimum charge does NOT decide this - it is the lower
        /// bound of the damage factor.
        /// </summary>
        public void Release(bool windupComplete)
        {
            PendingCharge = Charge;
            PendingKind = Kind;
            PendingNinth = Ninth;
            BlowPending = windupComplete;
        }

        /// <summary>The hit frame has come: true once if a blow was waiting for it.</summary>
        public bool TakePendingBlow()
        {
            if (!BlowPending)
                return false;

            BlowPending = false;

            return true;
        }

        /// <summary>
        /// Forgets a charge and a strike still waiting for its hit frame - whenever the weapon goes
        /// away or comes out (UWSessionCommand).
        /// </summary>
        public void Reset()
        {
            ClearCharge();
            IsAttacking = false;
            BlowPending = false;
        }

        /// <summary>Sets the kind (Hack, Stab, anything else a Slash) and the middle column of the
        /// kind's row; the classic scheme sets the clicked column after (SetColumn).</summary>
        public void SetKind(AttackTypes kind)
        {
            switch (kind)
            {
                case AttackTypes.Hack: Kind = AttackTypes.Hack; break;
                case AttackTypes.Stab: Kind = AttackTypes.Stab; break;
                default: Kind = AttackTypes.Slash; break;
            }

            Ninth = (SwingRow * 3) + 2;
        }

        /// <summary>The clicked column, 0 to 2 from the left, in the kind's row.</summary>
        public void SetColumn(int column)
        {
            Ninth = (SwingRow * 3) + column + 1;
        }

        /// <summary>The row of the ninths for the current kind: 0 the stab (bottom), 1 the slash, 2
        /// the overhead bash (top) - swing_kind of COMBAT.C read backwards.</summary>
        public int SwingRow
        {
            get
            {
                switch (Kind)
                {
                    case AttackTypes.Stab: return 0;
                    case AttackTypes.Slash: return 1;
                    default: return 2;
                }
            }
        }

        /// <summary>The kind by the third of the view the pointer is in, 0 the bottom: upper third
        /// overhead strike, lower third stab, in between the sideways slash.</summary>
        public static AttackTypes KindOfThird(float fraction)
        {
            if (fraction >= UpperThirdFraction)
                return AttackTypes.Hack;

            if (fraction <= LowerThirdFraction)
                return AttackTypes.Stab;

            return AttackTypes.Slash;
        }

        /// <summary>The kind by the view's pitch as the session's player holds it (UWSessionPlayer.ViewPitch, the original's
        /// units, 0x10000 a circle, positive up).</summary>
        public static AttackTypes KindOfViewPitch(int pitch)
        {
            return KindOfPitch(pitch * 360f / UWWorldScale.FullCircleUnits);
        }

        /// <summary>
        /// What one charge step adds for the weapon in hand (player_attack's wd->speed, both games): the melee table's speed,
        /// the fist's for an empty hand or anything that is not a melee weapon (GetPlayerWeapon), FallbackChargeSpeed without
        /// a table. weaponId -1 for an empty hand.
        /// </summary>
        public static int ChargeSpeedOf(UWObjectClassProperties? properties, int weaponId)
        {
            int id = weaponId < 0 || weaponId > UWPlayerCritterRow.MeleeLastId ? UWCombat.FistObjectId : weaponId;

            if (properties == null || !properties.TryGetMeleeWeapon(id, out UWObjectClassProperties.MeleeWeapon melee)
                || melee.AttackSpeed <= 0)
                return FallbackChargeSpeed;

            return melee.AttackSpeed;
        }

        /// <summary>The modern scheme's kind by the view's height: looking up
        /// an overhead bash, down a thrust, straight a slash.</summary>
        public static AttackTypes KindOfPitch(float pitchUp)
        {
            if (pitchUp >= ModernSwingPitch)
                return AttackTypes.Hack;

            if (pitchUp <= -ModernSwingPitch)
                return AttackTypes.Stab;

            return AttackTypes.Slash;
        }

        /// <summary>The column by the third across the view, 0 the left.</summary>
        public static int ColumnOfThird(float across)
        {
            return across >= UpperThirdFraction ? 2 : across <= LowerThirdFraction ? 0 : 1;
        }

        /// <summary>The original table's kind of a blow: the overhead strike (and none chosen) is
        /// the bash attack of the original table.</summary>
        public static UWCombat.AttackKind CombatKindOf(AttackTypes kind)
        {
            switch (kind)
            {
                case AttackTypes.Slash:
                    return UWCombat.AttackKind.Slash;

                case AttackTypes.Stab:
                    return UWCombat.AttackKind.Stab;

                default:
                    // Jab corresponds to the bash attack of the original table.
                    return UWCombat.AttackKind.Bash;
            }
        }
    }
}
