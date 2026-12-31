using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SCENE'S FACTS AND THE VIEW'S BLACK ON THE SESSION: the session's black without Unity - the blink's action after one frame shown fully black, its end, the
    /// first game's hard night with the clock held and a blink refused in it, the second game's night with its fades and a
    /// blink riding it, a flash the picture cannot show, the drop at a scene's end - and the world's facts the tick reads
    /// where they are kept (the level and its index, the world built, either game's world running).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckSessionBlack()
        {
            Check.Group("Session black and the scene's facts (G-f3a: the view's black, the world's facts on the session)");

            UWGameSession before = Session;

            try
            {
                CheckBlackBlink();
                CheckBlackNights();
                CheckBlackFlashAndDrop();
                CheckWorldFacts();
            }
            finally
            {
                Session = before;
            }
        }

        /// <summary>The first game's blink at 30 frames a second: 0.6 s, its action after the frame shown fully black at its
        /// middle, its end when it is over; the input held throughout, the clock not.</summary>
        private static void CheckBlackBlink()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionBlack black = session.Black;
            BlackPicture picture = new BlackPicture();
            List<string> seen = new List<string>();
            int actionAt = -1;
            int endAt = -1;
            int frame = 0;

            session.Ports.Black = picture;

            bool taken = black.Blink(() => actionAt = frame, () => endAt = frame);
            bool second = black.Blink(() => { }, null);

            seen.Add("taken " + taken + ", a second " + second + ", busy " + black.IsBusy + ", held " + picture.Held
                + ", clock " + session.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold));

            float beforeAction = -1f;

            for (frame = 1; frame <= 30 && endAt < 0; frame++)
            {
                black.Step(1.0 / 30.0);

                if (actionAt < 0)
                    beforeAction = picture.LastAlpha;
            }

            seen.Add("action at frame " + actionAt + " after alpha " + beforeAction.ToString("0.00") + ", end at frame " + endAt
                + ", blinking " + black.IsBlinking + ", active " + black.IsActive + ", held " + picture.Held
                + ", drawn " + picture.LastUp);

            // A long frame steps the fade at most MaxStep (1/30 s): a level load's frame skips no fade.
            black.Blink(() => { }, null);
            black.Step(1.0);
            seen.Add("after a second's frame alpha " + black.Alpha.ToString("0.00"));
            black.Drop();

            Check.Str("black (G-f3a), the first game's blink: taken once, the action after one frame fully black, the end",
                string.Join("; ", seen),
                "taken True, a second False, busy True, held True, clock False; action at frame 10 after alpha 1.00, end at frame 19, "
                    + "blinking False, active False, held False, drawn False; after a second's frame alpha 0.11");
        }

        /// <summary>The first game's night is hard and refuses a blink; the second game's fades and a blink rides it - its action
        /// at the night's middle, its end with the night's end. The clock is held exactly while a night's black runs. A frame
        /// steps the black at most MaxStep (1/30 s): the first game's one-second night takes 30 frames of a tenth.</summary>
        private static void CheckBlackNights()
        {
            UWGameSession firstSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionBlack black = firstSession.Black;

            black.Night(1f);

            string first = "alpha " + black.Alpha.ToString("0.00") + ", night " + black.IsNight + ", clock " + firstSession.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold)
                + ", busy " + black.IsBusy + ", blink " + black.Blink(() => { }, null);

            int frames = 0;

            while (black.IsActive && frames < 100)
            {
                black.Step(0.1);
                frames++;
            }

            first += ", over after " + frames + " frames, clock " + firstSession.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold);

            UWGameSession secondSession = new UWGameSession(UWGameProfiles.Uw2, 1);

            black = secondSession.Black;
            black.Night(1f);

            string second = "alpha " + black.Alpha.ToString("0.00") + ", busy " + black.IsBusy;
            int action = -1;
            int end = -1;

            frames = 0;
            black.Step(0.1);
            frames++;
            second += ", blink " + black.Blink(() => action = frames, () => end = frames) + ", busy " + black.IsBusy;

            while (black.IsActive && frames < 200)
            {
                frames++;
                black.Step(1.0 / 30.0);
            }

            second += ", action at frame " + action + ", end at " + end + " of " + frames + ", clock " + secondSession.Program.ClockHolds.IsHeldBy(UWClockHolds.NightHold);

            UWGameSession empty = new UWGameSession(UWGameProfiles.Uw2, 1);

            empty.Black.Night(0f);
            second += "; a night of 0 s: its fades, active " + empty.Black.IsActive;
            empty.Black.Drop();

            Check.Str("black (G-f3a), the nights: the first game's hard and busy, a blink refused; the second game's fades, a blink "
                + "rides it", first + " | " + second,
                "alpha 1.00, night True, clock True, busy True, blink False, over after 30 frames, clock False | alpha 0.00, busy False, "
                    + "blink True, busy True, action at frame 26, end at 49 of 49, clock False; a night of 0 s: its fades, active True");
        }

        /// <summary>A flash the picture cannot show is refused; the first game's flash refuses a blink, the second's lies over
        /// one; the scene's end drops a blink and runs its end.</summary>
        private static void CheckBlackFlashAndDrop()
        {
            BlackPicture picture = new BlackPicture { NoPalette = true };

            UWGameSession first = new UWGameSession(UWGameProfiles.Uw1, 1);

            first.Ports.Black = picture;

            first.Black.Flash(0xA8, 0.5f);

            string seen = "no palette: active " + first.Black.IsActive;

            picture.NoPalette = false;
            first.Black.Flash(0xA8, 0.5f);
            seen += "; first game's flash " + first.Black.FlashPalette.ToString("X") + ", drawn " + picture.LastFlash.ToString("X")
                + ", input held " + picture.Held + ", blink " + first.Black.Blink(() => { }, null);

            UWGameSession second = new UWGameSession(UWGameProfiles.Uw2, 1);
            bool ended = false;

            second.Ports.Black = picture;
            second.Black.Flash(0xA8, 0.5f);
            seen += "; second game's blink over the flash " + second.Black.Blink(() => { }, () => ended = true);
            second.Black.Drop();
            seen += ", dropped: end ran " + ended + ", active " + second.Black.IsActive + ", blinking " + second.Black.IsBlinking
                + ", held " + picture.Held;

            picture.CannotShow = true;
            seen += "; nothing shown: blink " + second.Black.Blink(() => { }, null);
            second.Black.Night(1f);
            seen += ", night " + second.Black.IsActive;
            first.Black.Drop();

            Check.Str("black (G-f3a): a flash the picture cannot show, the flashes and a blink, the drop, a picture not up",
                seen,
                "no palette: active False; first game's flash A8, drawn A8, input held False, blink False; second game's blink over the "
                    + "flash True, dropped: end ran True, active False, blinking False, held False; nothing shown: blink False, night False");
        }

        /// <summary>The world's facts the tick reads (D145 (a)): the build's level and index, the first game's world, the second
        /// game's running session, either one running.</summary>
        private static void CheckWorldFacts()
        {
            UWGameSession session = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionWorld world = session.World;
            UWLevel level = new UWLevel(2);
            List<string> seen = new List<string>();

            seen.Add("new: level " + (world.CurrentLevel != null) + " " + world.LevelIndex + ", world " + world.HasWorld + ", running " + world.IsRunning);
            world.EnterLevel(2, level);
            world.HasWorld = true;
            seen.Add("built: level " + (world.CurrentLevel == level) + " " + world.LevelIndex + ", world " + world.HasWorld + ", running " + world.IsRunning);
            world.HasWorld = false;
            world.IsSecondGameRunning = true;
            seen.Add("second game: running " + world.IsRunning);

            Check.Str("world facts (G-f3a): the level with its index, the first game's world, either game running",
                string.Join("; ", seen), "new: level False -1, world False, running False; built: level True 2, world True, running True; "
                    + "second game: running True");
        }

        /// <summary>A picture of the black that records what it was told.</summary>
        private sealed class BlackPicture : IUWBlackPort
        {
            public bool NoPalette;

            public bool CannotShow;

            public bool Held;

            public bool LastUp;

            public float LastAlpha = -1f;

            public int LastFlash = -1;

            public bool CanShow => !CannotShow;

            public bool CanFlash(int paletteIndex)
            {
                return !NoPalette;
            }

            public void Draw(bool blackUp, float blackAlpha, int flashPalette)
            {
                LastUp = blackUp;
                LastAlpha = blackAlpha;
                LastFlash = flashPalette;
            }

            public void HoldInput(bool night)
            {
                Held = true;
            }

            public void ReleaseInput()
            {
                Held = false;
            }
        }
    }
}
