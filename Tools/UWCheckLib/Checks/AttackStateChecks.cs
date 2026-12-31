using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The player's blow from the press to the hit frame as UWPlayerAttackState: the charge after the wind-up
    /// (player_attack's play_pow: the clock starts on the first frame after it, then the weapon's speed per step,
    /// capped at 100), the kind by the third of the view or the view's height, the clicked ninth, what the release
    /// keeps and the reset when the weapon goes away. Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckAttackState()
        {
            Check.Group("Attack state (UWPlayerAttackState - cleanup step 5.14)");

            UWPlayerAttackState state = new UWPlayerAttackState();

            Check.Bool("attack: no kind before the first blow", state.Kind == AttackTypes.Ready, true);
            Check.Int("attack: the middle ninth before the first blow", state.Ninth, UWPlayerAttackState.MiddleNinth);

            // The charge: a dagger's speed 30, the original's steps of 16 ticks, the time in the session clock's fine ticks
            // (256 to a tick).
            state.SetKind(AttackTypes.Slash);
            state.Begin(30);
            Check.Bool("charge: attacking", state.IsAttacking, true);
            Check.Int("charge: nothing at the start", state.PlayPow, 0);
            state.StepCharge(Fine(0.5), 16);
            Check.Int("charge: the first frame after the wind-up only starts the clock", state.PlayPow, 0);
            state.StepCharge(16 * 256, 16);
            Check.Int("charge: sixteen ticks are not yet past a step (the original's elapsed > 0x10)", state.PlayPow, 0);
            state.StepCharge(1, 16);
            Check.Int("charge: one fine tick more adds the speed", state.PlayPow, 30);
            state.StepCharge(Fine(0.3), 16);
            Check.Int("charge: several steps in one frame, capped at 100", state.PlayPow, 100);
            Check.Bool("charge: as a fraction", System.Math.Abs(state.Charge - 1f) < 0.0001f, true);
            state.StepCharge(Fine(1.0), 0);
            Check.Int("charge: a step of 0 takes the default and stays capped", state.PlayPow, 100);
            Check.Int("charge: the default step is the original's 16 ticks", UWPlayerAttackState.ChargeStepTicks, 16);

            // THE SAME CHARGE AT ANY FRAME RATE: a second of frames after the clock's start, a speed of 1 - 65536 fine ticks
            // are sixteen steps of 16 ticks, the last not yet past (fifteen), counted exactly.
            foreach (int fps in new[] { 30, 60, 144 })
            {
                UWPlayerAttackState atRate = new UWPlayerAttackState();

                atRate.Begin(1);
                atRate.StepCharge(0, 16);

                for (int frame = 0; frame < fps; frame++)
                    atRate.StepCharge((int)(((frame + 1L) * 65536 / fps) - ((long)frame * 65536 / fps)), 16);

                Check.Int("charge: a second at " + fps + " frames a second is fifteen steps", atRate.PlayPow, 15);
            }

            UWPlayerAttackState exact = new UWPlayerAttackState();

            exact.Begin(1);
            exact.StepCharge(0, 32);
            exact.StepCharge(8192, 32);
            Check.Int("charge: a step's exact length is not yet past it (32 ticks, 8192 fine ticks)", exact.PlayPow, 0);
            exact.StepCharge(1, 32);
            Check.Int("charge: one fine tick more is", exact.PlayPow, 1);

            // The release keeps the blow for the hit frame.
            state.Release(true);
            Check.Bool("release: the blow waits for its hit frame", state.BlowPending, true);
            Check.Bool("release: the charge kept", System.Math.Abs(state.PendingCharge - 1f) < 0.0001f, true);
            Check.Bool("release: the kind kept", state.PendingKind == AttackTypes.Slash, true);
            Check.Bool("hit frame: takes the blow once", state.TakePendingBlow(), true);
            Check.Bool("hit frame: and not twice", state.TakePendingBlow(), false);
            state.Release(false);
            Check.Bool("release before the wind-up: no blow", state.BlowPending, false);

            // Reset: water mid-strike.
            state.Begin(30);
            state.Release(true);
            state.Reset();
            Check.Bool("reset: no blow waits", state.BlowPending, false);
            Check.Bool("reset: not attacking", state.IsAttacking, false);
            Check.Int("reset: no charge", state.PlayPow, 0);

            // The kind by the thirds and by the view's height.
            Check.Bool("kind: upper third an overhead bash", UWPlayerAttackState.KindOfThird(0.9f) == AttackTypes.Hack, true);
            Check.Bool("kind: lower third a stab", UWPlayerAttackState.KindOfThird(0.1f) == AttackTypes.Stab, true);
            Check.Bool("kind: the middle a slash", UWPlayerAttackState.KindOfThird(0.5f) == AttackTypes.Slash, true);
            Check.Bool("kind: on the upper edge a bash",
                UWPlayerAttackState.KindOfThird(UWPlayerAttackState.UpperThirdFraction) == AttackTypes.Hack, true);
            Check.Bool("kind: looking up 12 degrees a bash", UWPlayerAttackState.KindOfPitch(12f) == AttackTypes.Hack, true);
            Check.Bool("kind: looking down 12 degrees a stab", UWPlayerAttackState.KindOfPitch(-12f) == AttackTypes.Stab, true);
            Check.Bool("kind: straight a slash", UWPlayerAttackState.KindOfPitch(5f) == AttackTypes.Slash, true);

            // The ninths: middle column by kind, the classic scheme's clicked column after.
            state.SetKind(AttackTypes.Stab);
            Check.Int("ninth: stab in the middle column", state.Ninth, 2);
            state.SetKind(AttackTypes.Slash);
            Check.Int("ninth: slash in the middle column", state.Ninth, 5);
            state.SetKind(AttackTypes.Hack);
            Check.Int("ninth: bash in the middle column", state.Ninth, 8);
            state.SetColumn(UWPlayerAttackState.ColumnOfThird(0.9f));
            Check.Int("ninth: bash in the right column", state.Ninth, 9);
            state.SetKind(AttackTypes.Stab);
            state.SetColumn(UWPlayerAttackState.ColumnOfThird(0.1f));
            Check.Int("ninth: stab in the left column", state.Ninth, 1);

            // The original table's kinds.
            Check.Bool("table: bash for the overhead strike",
                UWPlayerAttackState.CombatKindOf(AttackTypes.Hack) == UWCombat.AttackKind.Bash, true);
            Check.Bool("table: bash with no kind",
                UWPlayerAttackState.CombatKindOf(AttackTypes.Ready) == UWCombat.AttackKind.Bash, true);
            Check.Bool("table: stab", UWPlayerAttackState.CombatKindOf(AttackTypes.Stab) == UWCombat.AttackKind.Stab, true);
            Check.Bool("table: slash", UWPlayerAttackState.CombatKindOf(AttackTypes.Slash) == UWCombat.AttackKind.Slash, true);
        }
    }
}
