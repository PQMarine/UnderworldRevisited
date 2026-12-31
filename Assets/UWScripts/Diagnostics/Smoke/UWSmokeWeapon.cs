using System;
using System.Collections;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE WEAPON IN THE HAND: drawn and put away, the swing with its charge, the aim of a throw and the flight of what was thrown.
    /// </summary>
    internal sealed class UWSmokeWeapon : UWSmokeStep
    {
        public UWSmokeWeapon(UWSmokeRun run) : base(run)
        {
        }

        /// <summary>
        /// THE THROW'S AIM READS THE VIEW'S PITCH TO THE UNIT: the look is swung through every step of the classic look, three
        /// up, four down and back (UWPlayerLook.Swing, the original's steps of 0x400), and at each the aim of a missile from
        /// the middle of the view (UWPlayerThrow.GetMissileAim) has the pitch part the original's division gives: the look's
        /// pitch in its units / 0x300. All within one frame, the view ends where it began.
        /// THE AIM'S HEADING with the body turned to each of the eight eighths is on the eighth (UWHeadings.DegreesToHeadingByte
        /// shifts the 16-bit facing, so south-west reads 160).
        /// </summary>
        internal void ThrowAim()
        {
            UWPlayerLook look = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerLook>() : null;
            Camera camera = Camera.main;

            if (look == null || camera == null)
            {
                Fail("throw aim", "no look or no camera");
                return;
            }

            float start = look.Pitch;
            int[] swings = { 1, 1, 1, -1, -1, -1, -1, -1, -1, -1, 1, 1, 1, 1 };
            int off = 0;
            int lowest = 0;
            int highest = 0;
            string seen = "";
            string offText = "";

            foreach (int swing in swings)
            {
                look.Swing(swing);

                int lookPitch = -Mathf.RoundToInt(look.Pitch * UWWorldScale.FullCircleUnits / 360f);
                int part = AimFromTheMiddle(out _);

                lowest = Mathf.Min(lowest, lookPitch);
                highest = Mathf.Max(highest, lookPitch);
                seen += (seen.Length > 0 ? " " : "") + lookPitch + ":" + part;

                if (part != Mathf.Clamp(lookPitch / 0x300, -16, 15))
                {
                    off++;
                    offText += (offText.Length > 0 ? ", " : "") + "at " + lookPitch + " part " + part + " for " + (lookPitch / 0x300);
                }
            }

            // The aim's heading at the eight eighths, the body turned through the motion core (the aim's yaw) and
            // turned back within the frame.
            UWPlayerMovement body = look.GetComponent<UWPlayerMovement>();
            int cameraYaw = body != null && body.Motion != null ? body.Motion.CameraYaw : 0;
            int motionYaw = body != null && body.Motion != null ? body.Motion.MotionYaw : 0;
            int notOnEighth = 0;
            string headings = "";

            if (body == null || body.Motion == null)
            {
                Fail("throw aim", "no motion core to turn");
                return;
            }

            for (int eighth = 0; eighth < 8; eighth++)
            {
                body.SetHeading(eighth * 0x2000);
                AimFromTheMiddle(out int heading);

                // The middle of the view aims one 256th to the right (1 + (X - 86) * 5 / 13).
                int facing = (heading - 1) & 0xFF;

                headings += (headings.Length > 0 ? " " : "") + facing;

                if (facing != eighth * 32)
                    notOnEighth++;
            }

            body.SetHeading(cameraYaw);
            body.Motion.MotionYaw = motionYaw;

            string text = "the look's pitch and the aim's part at every step: " + seen + "; the aim's heading at the eight eighths " + headings
                + ", " + notOnEighth + " not on the eighth";
            bool back = Mathf.Approximately(look.Pitch, start);

            if (off == 0 && notOnEighth == 0 && back && lowest < 0 && highest > 0)
                Ok("throw aim", text);
            else
                Fail("throw aim", text + (off > 0 ? "; WRONG: " + offText : "") + (back ? "" : "; the view did not come back to where it began")
                    + (lowest < 0 && highest > 0 ? "" : "; the view did not swing both ways"));
        }

        /// <summary>The aim of a missile from the middle of the game's view: its pitch part, and its heading.</summary>
        private int AimFromTheMiddle(out int heading)
        {
            int pitch;

            if (IsUw2)
                UWPlayerThrow.GetMissileAimUw2(Scene.Session, UWClassicLayoutUw2.MissileAim.CentreX, UWClassicLayoutUw2.MissileAim.CentreY, out heading, out pitch);
            else
                UWPlayerThrow.GetMissileAim(Scene.Session, UWPlayerRangedRules.ViewCentreX, UWPlayerRangedRules.ViewCentreY, out heading, out pitch);

            return pitch;
        }

        /// <summary>
        /// SOMETHING FLIES: an arrow launched as an arrow trap launches it (UWMissiles.LaunchFromSpot, nobody's) from the
        /// player's eighth at his feet, along his facing, with the ammunition table's speed - the flight is on the host's list,
        /// ends (it comes to rest or leaves the world) within 10 s, and is off the list then.
        /// </summary>
        internal IEnumerator Flight()
        {
            UWPlayerMovement movement = Scene.PlayerMovement;
            UWSessionMotion motionWorld = Scene.Session.World.Motion;
            UWMissileWorld missiles = motionWorld != null ? motionWorld.Missiles : null;

            if (movement == null || !movement.UsesMotionCore || missiles == null)
            {
                Fail("flight", "no player motion or no missiles");
                yield break;
            }

            const int Arrow = 0x12;

            UWPlayerMotion motion = movement.Motion;
            int x8 = motion.Params.X >> 5;
            int y8 = motion.Params.Y >> 5;
            int heading = (motion.MotionYaw >> 8) & 0xFF;
            int speed = Scene.Data.GameData.ObjectProperties.GetRangedSpeed(Arrow);
            UWFlight flight = missiles.LaunchFromSpot(Arrow, x8 >> 3, y8 >> 3, x8 & 7, y8 & 7, motion.FeetZPos + 8,
                heading, 0, speed, 0, UWDamageTypes.Physical, -1);

            if (flight == null)
            {
                Fail("flight", "the arrow was not launched (no room)");
                yield break;
            }

            int index = flight.Record.Index;
            bool listed = motionWorld.Mobile.FlightAt(index) != null;
            float started = Time.realtimeSinceStartup;

            while (motionWorld.Mobile.FlightAt(index) != null && Time.realtimeSinceStartup - started < 10f)
                yield return null;

            float seconds = Time.realtimeSinceStartup - started;

            if (!listed)
                Fail("flight", "the arrow was launched but is not on the flights' list");
            else if (motionWorld.Mobile.FlightAt(index) != null)
                Fail("flight", "the arrow still flies after 10 s");
            else
                Ok("flight", "an arrow from " + (x8 >> 3) + "/" + (y8 >> 3) + " heading " + heading + " ended after "
                    + seconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s, off the flights' list");
        }

        /// <summary>
        /// THE WEAPON'S DRAW COUNTS THE GAME CLOCK: the weapon is drawn, the game held for more than the draw's whole length -
        /// it must not come up meanwhile - and from the release on it is ready after the draw's ticks of running game time:
        /// half a second in the first game (UWWeaponSwing.DrawPitTicks), three steps of 32 ticks in the second
        /// (adjust_weapon). Then it is put away again.
        /// </summary>
        internal IEnumerator WeaponDraw()
        {
            const string Hold = "smoke weapon draw";

            UWSessionClock clock = Scene.Session.Clock;
            UWGameScreenUw2 screen = IsUw2 ? Uw2.Screen : null;
            UWCharacter character = IsUw2 ? null : Scene.Character;

            if (IsUw2 ? screen == null : character == null)
            {
                Skip("weapon draw", "no screen or no character");
                yield break;
            }

            Func<bool> isReady = () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsReady : character.Weapon.CanAttack;
            Func<bool> away = () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsHidden : !Scene.Controller.IsFightMode && !character.Weapon.CanAttack;
            Action toggle = () =>
            {
                if (IsUw2)
                    Scene.Controller.ToggleFight();
                else
                    Scene.Controller.ToggleFight();
            };
            long expected = IsUw2
                ? UWClassicLayoutUw2.Weapon.DrawSteps * UWClassicLayoutUw2.Weapon.StepPitTicks * (long)UWSessionClock.FineTicksPerTick
                : UWWeaponSwing.DrawPitTicks * (long)UWSessionClock.FineTicksPerTick;

            if (!away() || Scene.Holds.IsHeld)
            {
                Skip("weapon draw", "the weapon is not put away or the clock is held (" + Scene.Holds.HoldsText + ")");
                yield break;
            }

            toggle();

            long from = clock.RunFineTicks;
            int mostFrame = 0;

            yield return null;

            mostFrame = Mathf.Max(mostFrame, clock.FrameFineTicks);

            // THE HOLD: longer than the whole draw in real time.
            bool readyBeforeHold = isReady();

            Scene.Holds.Hold(Hold);
            yield return Stay(1f, "the game held");

            bool readyInHold = isReady();
            long inHold = clock.RunFineTicks - from;

            Scene.Holds.Release(Hold);

            float giveUp = Time.realtimeSinceStartup + 5f;

            while (!isReady() && Time.realtimeSinceStartup < giveUp)
            {
                yield return null;

                mostFrame = Mathf.Max(mostFrame, clock.FrameFineTicks);
            }

            bool ready = isReady();
            long took = clock.RunFineTicks - from;

            // Away again, whatever came of it.
            if (!away())
                toggle();

            giveUp = Time.realtimeSinceStartup + 5f;

            while (!away() && Time.realtimeSinceStartup < giveUp)
                yield return null;

            string text = "ready after " + took + " fine ticks of running game time (the draw is " + expected + ", a frame at most "
                + mostFrame + "), " + inHold + " of them before a hold of a second";

            if (!ready)
                Skip("weapon draw", "the weapon did not come up within five seconds (nothing to draw, or the draw is refused here)");
            else if (readyBeforeHold)
                Skip("weapon draw", "the weapon was up after one frame, before the hold could begin");
            else if (readyInHold)
                Fail("weapon draw", "the weapon came up while the game was held; " + text);
            else if (took < expected - (2L * mostFrame) || took > expected + (2L * mostFrame))
                Fail("weapon draw", text);
            else if (!away())
                Fail("weapon draw", "the weapon was not put away again within five seconds; " + text);
            else if (ClockFree("weapon draw"))
                Ok("weapon draw", text);
        }

        /// <summary>
        /// A BLOW FROM THE BUTTON: the weapon drawn, the attack button scripted through UWRunScript.Attack - pressed
        /// and held past the wind-up into the hold, held there for half a second of game time, let go - and the blow followed
        /// to its hit frame: the hold reached, the charge gathered there, the hold's noise (10), the hit frame's time after the
        /// release, the weapon ready again. A slash into the air before the player; what it hits is not asked here.
        /// </summary>
        internal IEnumerator Swing()
        {
            const string Step = "swing";

            UWSessionClock clock = Scene.Session.Clock;
            UWGameScreenUw2 screen = IsUw2 ? Uw2.Screen : null;
            UWCharacter character = IsUw2 ? null : Scene.Character;
            UWPlayerAttackState state = Scene.Session.PlayerState.Attack;
            UWPlayerVitals vitals = Scene.Session.PlayerState.Vitals;

            if ((IsUw2 ? screen == null : character == null) || state == null || vitals == null)
            {
                Skip(Step, "no screen, no character or no attack");
                yield break;
            }

            Func<bool> ready = () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsReady : character.Weapon.CanAttack;
            Func<bool> away = () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsHidden : !Scene.Controller.IsFightMode && !character.Weapon.CanAttack;
            Func<bool> atHold = () => IsUw2 ? Scene.Session.PlayerState.StepsUw2.IsSwinging && Scene.Session.PlayerState.StepsUw2.SwingFlag == UWClassicLayoutUw2.Weapon.HoldFlag
                : character.Weapon.IsWindupComplete;
            Action toggle = () =>
            {
                if (IsUw2)
                    Scene.Controller.ToggleFight();
                else
                    Scene.Controller.ToggleFight();
            };

            if (!away() || Scene.Holds.IsHeld)
            {
                Skip(Step, "the weapon is not put away or the clock is held (" + Scene.Holds.HoldsText + ")");
                yield break;
            }

            toggle();

            float giveUp = Time.realtimeSinceStartup + 5f;

            while (!ready() && Time.realtimeSinceStartup < giveUp)
                yield return null;

            if (!ready())
            {
                if (!away())
                    toggle();

                Skip(Step, "the weapon did not come up within five seconds");
                yield break;
            }

            UWAttackFrameInput held = new UWAttackFrameInput
            {
                Held = true,
                AimsAtWorld = true,
                PointerAimsAtWorld = true,
                PointerInWorld = true,
                Kind = AttackTypes.Slash,
                Column = UWAttackFrameInput.NoColumn
            };
            UWAttackFrameInput press = held;
            UWAttackFrameInput letGo = held;
            UWAttackFrameInput up = held;

            press.WentDown = true;
            letGo.Held = false;
            letGo.WentUp = true;
            up.Held = false;

            string failed = null;
            long pressTick = clock.RunFineTicks;
            long hold = -1;
            long release = -1;
            long strike = -1;
            int playPow = 0;
            int quietAtHold = -1;
            bool pending = false;

            try
            {
                // The press: one frame down, then held.
                Scene.Program.Script.Attack = press;
                yield return null;

                Scene.Program.Script.Attack = held;

                giveUp = Time.realtimeSinceStartup + 5f;

                while (!atHold() && Time.realtimeSinceStartup < giveUp)
                    yield return null;

                if (!atHold())
                    failed = "the press did not reach the hold within five seconds (attacking " + state.IsAttacking + ")";
                else
                {
                    hold = clock.RunFineTicks;

                    // Half a second of game time in the hold: the charge gathers, the hold is loud.
                    while (clock.RunFineTicks - hold < UWSessionClock.FineTicksPerSecond / 2 && Time.realtimeSinceStartup < giveUp + 5f)
                    {
                        yield return null;

                        quietAtHold = Mathf.Max(quietAtHold, vitals.Noise.Quietness);
                    }

                    playPow = state.PlayPow;

                    // The release: one frame up, then nothing.
                    Scene.Program.Script.Attack = letGo;
                    release = clock.RunFineTicks;
                    yield return null;

                    Scene.Program.Script.Attack = up;
                    pending = state.BlowPending;

                    giveUp = Time.realtimeSinceStartup + 5f;

                    while (state.BlowPending && Time.realtimeSinceStartup < giveUp)
                        yield return null;

                    if (!state.BlowPending)
                        strike = clock.RunFineTicks;

                    while (!ready() && Time.realtimeSinceStartup < giveUp)
                        yield return null;
                }
            }
            finally
            {
                Scene.Program.Script.Attack = null;
            }

            bool readyAgain = ready();

            if (!away())
                toggle();

            giveUp = Time.realtimeSinceStartup + 5f;

            while (!away() && Time.realtimeSinceStartup < giveUp)
                yield return null;

            string text = "the hold " + (hold - pressTick) + " fine ticks after the press, a charge of " + playPow
                + " after half a second there, the noise " + quietAtHold + " in it, the hit frame " + (strike - release)
                + " fine ticks after the release";

            if (failed != null)
                Fail(Step, failed);
            else if (!pending)
                Fail(Step, "the release left no blow waiting for its hit frame; " + text);
            else if (strike < 0)
                Fail(Step, "no hit frame within five seconds of the release; " + text);
            else if (playPow <= 0)
                Fail(Step, "nothing charged in the hold; " + text);
            else if (quietAtHold < UWPlayerNoise.ChargingNoise)
                Fail(Step, "the hold was not loud; " + text);
            else if (!readyAgain)
                Fail(Step, "the weapon was not ready again after the blow; " + text);
            else if (ClockFree(Step))
                Ok(Step, text);
        }
    }
}
