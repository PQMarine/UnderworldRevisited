using System.Collections;
using System.IO;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Diagnostics
{
    /// <summary>
    /// THE PLAYER ON HIS FEET: easy steps, the hop, the turn, and the heading a load brings back.
    /// </summary>
    internal sealed class UWSmokeWalk : UWSmokeStep
    {
        public UWSmokeWalk(UWSmokeRun run) : base(run)
        {
        }

        internal IEnumerator Walk()
        {
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;

            if (movement == null)
            {
                Fail("walk", "no player movement");
                yield break;
            }

            Vector3 before = Camera.main.transform.position;
            int steps = 0;

            // THE GAME CLOCK over the walk: the scheduler's clock and the creatures' are fed in two places and must move by
            // the same ticks, the easy steps' 0x40 included.
            UWGameSession session = Scene.Session;
            long now = session.Schedule.Now;
            long run = session.Schedule.RunTicks;
            long creatures = session.CritterClock.Clock;

            // THE PLAYER TICK counts the frames' game time: what it was handed over the walk is what the frames gave the
            // clock, without the easy steps.
            long tickFed = PlayerTickFed();

            // THE SAVED GAME TIME (PLAYER.DAT 0xCE; the second game's record) is the original's very game clock: it runs
            // with the session clock, the frames' ticks and the easy steps' 0x40 alike.
            long saved = SavedGameTime();

            // THE MOTION AND THE DOORS take the frame's time in fine ticks from the clock. The doors take theirs first in the
            // game tick, before this coroutine's turn, as the motion does.
            long fine = session.Clock.RunFineTicks;
            long motionFed = Scene.Session.Movement.Stepper.Fed;
            long doorsFed = session.World.Doors is UWDoorActors doorsBefore ? doorsBefore.Fed : -1;

            int[] commands = { UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnRight,
                UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnRight, UWEasyMovement.CommandTurnRight,
                UWEasyMovement.CommandStepForward, UWEasyMovement.CommandStepForward, UWEasyMovement.CommandTurnLeft,
                UWEasyMovement.CommandStepForward };

            // THE FOOTSTEPS: an easy step or turn sounds a step at once on foot (make_noise with easy, both games);
            // make_noise is in the core for both games.
            int heardBefore = StepsHeard();

            foreach (int command in commands)
            {
                float until = Time.realtimeSinceStartup + 2f;

                while (!movement.TryEasyMovement(command) && Time.realtimeSinceStartup < until)
                    yield return null;

                if (Time.realtimeSinceStartup < until)
                    steps++;

                yield return Frames();
            }

            yield return Settled();

            float moved = Vector3.Distance(before, Camera.main.transform.position);

            if (steps > 0)
                Ok("walk", steps + " of " + commands.Length + " easy steps and turns taken, " + moved.ToString("F2") + " units moved");
            else
                Fail("walk", "no easy step or turn was taken");

            int heard = StepsHeard() - heardBefore;
            string heardText = heard + " footsteps heard over the walk for " + steps + " easy steps and turns taken";

            if (steps == 0 || heard > 0)
                Ok("footsteps", heardText);
            else
                Fail("footsteps", heardText + ": none");

            long game = session.Schedule.Now - now;
            long frames = session.Schedule.RunTicks - run;
            long beside = session.CritterClock.Clock - creatures;
            long stepTicks = game - frames;
            string clock = game + " ticks of game clock over the walk, " + frames + " from the frames and " + stepTicks + " from "
                + (stepTicks / UWWorldScheduler.EasyStepTicks) + " easy steps; the creatures' clock moved " + beside;

            if (Scene.Session == session && game == beside && stepTicks % UWWorldScheduler.EasyStepTicks == 0
                && (steps == 0 || stepTicks > 0))
                Ok("game clock", clock);
            else
                Fail("game clock", clock);

            long tick = PlayerTickFed() - tickFed;
            string tickText = tick + " ticks handed to the player tick over the walk, the frames gave the clock " + frames;

            if (tickFed >= 0 && tick == frames && frames > 0)
                Ok("player tick", tickText);
            else
                Fail("player tick", tickText);

            // Measured before step E1c: the first game 512 of 1959 (the frames' share came with the player tick), the second
            // game 0 of 1067 (its easy steps were lost too).
            long savedMoved = SavedGameTime() - saved;
            string savedText = "the saved game time moved " + savedMoved + " over the walk, the game clock " + game + " (" + frames
                + " from the frames, " + stepTicks + " from the easy steps)";

            if (saved >= 0 && savedMoved == game && game > 0)
                Ok("saved time", savedText);
            else
                Fail("saved time", savedText);

            long fineRan = session.Clock.RunFineTicks - fine;
            long motionGot = Scene.Session.Movement.Stepper.Fed - motionFed;
            long doorsGot = session.World.Doors is UWDoorActors doorsAfter && doorsFed >= 0 ? doorsAfter.Fed - doorsFed : -1;
            string fineText = "the clock gave " + fineRan + " fine ticks over the walk, the motion was handed " + motionGot + ", the doors "
                + doorsGot;

            if (fineRan > 0 && motionGot == fineRan && doorsGot == fineRan)
                Ok("motion and door time", fineText);
            else
                Fail("motion and door time", fineText);
        }

        /// <summary>
        /// A HOP on the spot: the motion's jump with no way made, as the second game's jump trap gives it
        /// (IUWPlayerAvatar.Jump), so that the run has frames off the ground - the walk has none - for the comparison of the
        /// two avatars and of what the rules see of the player. Counted in frames, no clock of its own.
        /// </summary>
        internal IEnumerator Hop()
        {
            IUWWorld world = Scene.World != null ? Scene.Session.World.OwnWorld : null;

            if (world == null || !world.Player.HasBody)
            {
                Fail("hop", "no body to hop with");
                yield break;
            }

            const int Force = 8;
            const int MostFrames = 900;
            UWSpot before = world.Player.FeetSpot;
            bool jumped = world.Player.Jump(Force, true, 0);
            int off = 0;
            int frames = 0;
            int highest = before.ZPos;

            do
            {
                yield return null;

                frames++;

                if (!world.Player.IsOnGround)
                    off++;

                highest = Mathf.Max(highest, world.Player.FeetSpot.ZPos);
            }
            while (frames < MostFrames && (off == 0 || !world.Player.IsOnGround));

            UWSpot after = world.Player.FeetSpot;
            string text = "a jump of force " + Force + " on the spot: " + off + " frames off the ground of " + frames + ", the feet from zpos "
                + before.ZPos + " up to " + highest + " and back to " + after.ZPos + " on " + after.EighthsX + "/" + after.EighthsY
                + " (from " + before.EighthsX + "/" + before.EighthsY + ")";

            if (jumped && off > 0 && world.Player.IsOnGround && after.ZPos == before.ZPos)
                Ok("hop", text);
            else
                Fail("hop", text + (jumped ? "" : "; the motion took no jump"));
        }

        /// <summary>
        /// THE HEADING AFTER A LOAD: the motion core's heading is the save's to the unit - the start sets it in the core
        /// (UWPlayerMovement.SetHeading) - and the body is drawn with it. savedWith: the core's heading when the run itself
        /// saved, -1 for a save that is not the run's own.
        /// </summary>
        internal void HeadingAfterLoad(string step, int savedWith)
        {
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;
            UWGameSession session = Scene.Session;
            int saved = session.PlayerState.Record.File?.Heading ?? -1;

            if (movement == null || !movement.UsesMotionCore || saved < 0)
            {
                Fail(step, "no body with a motion core, or no heading in the save");
                return;
            }

            int core = movement.Motion.CameraYaw;
            int drawn = UWHeadings.DegreesToAngleUnits(movement.transform.eulerAngles.y);
            string text = "the save's heading " + saved + ", the core's " + core + ", the body drawn with " + drawn
                + (savedWith >= 0 ? "; saved with the core's at " + savedWith : "");

            if (core == saved && drawn == saved && (savedWith < 0 || savedWith == saved))
                Ok(step, text);
            else
                Fail(step, text);
        }

        /// <summary>The core's heading, the avatar's and the drawn body's, in the original's units.</summary>
        private static string Headings(IUWWorld world, UWPlayerMovement movement)
        {
            return "core " + movement.Motion.CameraYaw + ", avatar " + UWHeadings.DegreesToAngleUnits(world.Player.ViewYawDegrees) + ", drawn "
                + UWHeadings.DegreesToAngleUnits(movement.transform.eulerAngles.y);
        }

        private static bool HeadingsAre(IUWWorld world, UWPlayerMovement movement, int yaw)
        {
            return movement.Motion.CameraYaw == yaw && UWHeadings.DegreesToAngleUnits(world.Player.ViewYawDegrees) == yaw
                && UWHeadings.DegreesToAngleUnits(movement.transform.eulerAngles.y) == yaw;
        }

        /// <summary>
        /// THE TURN AND THE TILT. THE TURN: the look's turn (UWPlayerMovement.TurnBy) is in the motion core at once, the
        /// avatar answers it and the body is drawn with it; it stays as it is over the next frames - nobody reads a heading
        /// back from the transform and adds it again; the start's heading (SetHeading) then sets the old one to the unit.
        /// THE TILT: the look's pitch swung up and down by the original's steps (UWPlayerLook.Swing) is the session's
        /// player's at once (UWSessionPlayer.ViewPitch) and comes back to where it began. Beside it a MEASURE, no check: what
        /// the throw reads from the camera for the same pitch. Counted in frames, no clock of its own.
        /// </summary>
        internal IEnumerator Turn()
        {
            IUWWorld world = Scene.World != null ? Scene.Session.World.OwnWorld : null;
            UWPlayerMovement movement = Scene.Player != null ? Scene.Player.GetComponent<UWPlayerMovement>() : null;

            if (world == null || movement == null || !movement.UsesMotionCore)
            {
                Fail("turn", "no body with a motion core to turn");
                yield break;
            }

            const float Degrees = 30f;
            int before = movement.Motion.CameraYaw;
            int turned = (before + Mathf.RoundToInt(Degrees * UWWorldScale.FullCircleUnits / 360f)) & 0xFFFF;

            int heardBefore = StepsHeard();

            movement.TurnBy(Degrees);

            bool atOnce = HeadingsAre(world, movement, turned);
            string atOnceText = Headings(world, movement);

            for (int frame = 0; frame < 3; frame++)
                yield return null;

            bool stays = HeadingsAre(world, movement, turned);
            string later = Headings(world, movement);

            movement.SetHeading(before);

            bool back = HeadingsAre(world, movement, before);

            yield return null;

            back &= HeadingsAre(world, movement, before);

            // Turning on the spot makes no footsteps.
            int heardTurning = StepsHeard() - heardBefore;
            string text = "from " + before + " by " + Degrees + " degrees to " + turned + ": at once " + atOnceText + "; three frames later " + later
                + "; set back: " + Headings(world, movement) + "; " + heardTurning + " footsteps heard";

            if (heardTurning > 0)
                Fail("turn", text + "; turning on the spot made footsteps");
            else if (atOnce && stays && back)
                Ok("turn", text);
            else
                Fail("turn", text + (atOnce ? "" : "; not everywhere at once") + (stays ? "" : "; it did not stay (or the mouse turned the view)")
                    + (back ? "" : "; the set heading is not the old one"));

            // THE TILT.
            UWPlayerLook look = movement.GetComponent<UWPlayerLook>();
            Camera camera = Camera.main;

            if (look == null || camera == null)
            {
                Fail("tilt", "no look or no camera");
                yield break;
            }

            UWSessionPlayer state = Scene.Session.PlayerState;
            int start = state.ViewPitch;
            int[] swings = { 1, 1, 1, -1, -1, -1, -1, -1, -1, -1, 1, 1, 1, 1 };
            bool held = true;
            int highest = start;
            int lowest = start;
            int most = 0;
            int parts = 0;
            string seen = "";
            string partsText = "";

            foreach (int swing in swings)
            {
                look.Swing(swing);

                int lookPitch = state.ViewPitch;
                int cameraPitch = CameraPitch(camera.transform);

                held &= lookPitch == UWPlayerLook.PitchToOriginal(look.Pitch);
                highest = Mathf.Max(highest, lookPitch);
                lowest = Mathf.Min(lowest, lookPitch);
                most = Mathf.Max(most, Mathf.Abs(lookPitch - cameraPitch));
                seen += (seen.Length > 0 ? " " : "") + lookPitch;

                if ((lookPitch / 0x300) != (cameraPitch / 0x300))
                {
                    parts++;
                    partsText += (partsText.Length > 0 ? ", " : "") + "at " + lookPitch + " the camera gives " + cameraPitch + " (part " + (lookPitch / 0x300) + " against "
                        + (cameraPitch / 0x300) + ")";
                }
            }

            string tilt = "the look's pitch from " + start + " through " + seen + "; MEASURE: the camera as the throw reads it is at most " + most
                + " units off the look's, the throw's part (a 0x300th) differs at " + parts + " of " + swings.Length + " pitches"
                + (partsText.Length > 0 ? " - " + partsText : "");

            if (held && state.ViewPitch == start && highest > start && lowest < start)
                Ok("tilt", tilt);
            else
                Fail("tilt", tilt + (held ? "" : "; the session's player did not have the look's pitch at once")
                    + (state.ViewPitch == start ? "" : "; it did not come back to where it began") + (highest > start && lowest < start ? "" : "; it did not swing both ways"));
        }

        /// <summary>The PIT ticks handed to the game's player tick so far (-1: no player).</summary>
        private long PlayerTickFed()
        {
            UWPlayerHost host = Scene.Session.PlayerState.Host;

            return (IsUw2 || Scene.Character != null) && host != null ? host.TicksFed : -1;
        }
    }
}
