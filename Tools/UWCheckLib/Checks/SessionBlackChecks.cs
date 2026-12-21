using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE SCENE'S FACTS AND THE VIEW'S BLACK ON THE SESSION (cleanup plan 2, phase G step G-f3a, 2026-12-18; D144 (a), D145
    /// (a), D146 (a)): the session's black without Unity - the blink's action after one frame shown fully black, its end, the
    /// first game's hard night with the clock held and a blink refused in it, the second game's night with its fades and a
    /// blink riding it, a flash the picture cannot show, the drop at a scene's end - and the world's facts the tick reads
    /// where they are kept (the level and its index, the world built, either game's world running).
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckSessionBlack()
        {
            Check.Group("Session black and the scene's facts (G-f3a: the view's black, the world's facts on the session)");

            UWGameSession lOBefore = UWGameSession.Current;
            IUWBlackPresentation lIPictureBefore = UWProgramRun.Current.BlackPresentation;

            try
            {
                fCheckBlackBlink();
                fCheckBlackNights();
                fCheckBlackFlashAndDrop();
                fCheckWorldFacts();
            }
            finally
            {
                UWProgramRun.Current.BlackPresentation = lIPictureBefore;
                UWClockHolds.Release(UWClockHolds.NightHold);
                UWGameSession.MakeCurrent(lOBefore);
            }
        }

        /// <summary>The first game's blink at 30 frames a second: 0.6 s, its action after the frame shown fully black at its
        /// middle, its end when it is over; the input held throughout, the clock not.</summary>
        private static void fCheckBlackBlink()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionBlack lOBlack = lOSession.Black;
            BlackPicture lOPicture = new BlackPicture();
            List<string> lOSeen = new List<string>();
            int liActionAt = -1;
            int liEndAt = -1;
            int liFrame = 0;

            UWProgramRun.Current.BlackPresentation = lOPicture;

            bool lbTaken = lOBlack.Blink(() => liActionAt = liFrame, () => liEndAt = liFrame);
            bool lbSecond = lOBlack.Blink(() => { }, null);

            lOSeen.Add("taken " + lbTaken + ", a second " + lbSecond + ", busy " + lOBlack.IsBusy + ", held " + lOPicture.Held
                + ", clock " + UWClockHolds.IsHeldBy(UWClockHolds.NightHold));

            float lfBeforeAction = -1f;

            for (liFrame = 1; liFrame <= 30 && liEndAt < 0; liFrame++)
            {
                lOBlack.Step(1.0 / 30.0);

                if (liActionAt < 0)
                    lfBeforeAction = lOPicture.LastAlpha;
            }

            lOSeen.Add("action at frame " + liActionAt + " after alpha " + lfBeforeAction.ToString("0.00") + ", end at frame " + liEndAt
                + ", blinking " + lOBlack.IsBlinking + ", active " + lOBlack.IsActive + ", held " + lOPicture.Held
                + ", drawn " + lOPicture.LastUp);

            // A long frame steps the fade at most MaxStep (1/30 s): a level load's frame skips no fade.
            lOBlack.Blink(() => { }, null);
            lOBlack.Step(1.0);
            lOSeen.Add("after a second's frame alpha " + lOBlack.Alpha.ToString("0.00"));
            lOBlack.Drop();

            Check.Str("black (G-f3a), the first game's blink: taken once, the action after one frame fully black, the end",
                string.Join("; ", lOSeen),
                "taken True, a second False, busy True, held True, clock False; action at frame 10 after alpha 1.00, end at frame 19, "
                    + "blinking False, active False, held False, drawn False; after a second's frame alpha 0.11");
        }

        /// <summary>The first game's night is hard and refuses a blink; the second game's fades and a blink rides it - its action
        /// at the night's middle, its end with the night's end. The clock is held exactly while a night's black runs. A frame
        /// steps the black at most MaxStep (1/30 s): the first game's one-second night takes 30 frames of a tenth.</summary>
        private static void fCheckBlackNights()
        {
            UWProgramRun.Current.BlackPresentation = null;

            UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionBlack lOBlack = lOFirst.Black;

            lOBlack.Night(1f);

            string lsFirst = "alpha " + lOBlack.Alpha.ToString("0.00") + ", night " + lOBlack.IsNight + ", clock " + UWClockHolds.IsHeldBy(UWClockHolds.NightHold)
                + ", busy " + lOBlack.IsBusy + ", blink " + lOBlack.Blink(() => { }, null);

            int liFrames = 0;

            while (lOBlack.IsActive && liFrames < 100)
            {
                lOBlack.Step(0.1);
                liFrames++;
            }

            lsFirst += ", over after " + liFrames + " frames, clock " + UWClockHolds.IsHeldBy(UWClockHolds.NightHold);

            UWGameSession lOSecond = new UWGameSession(UWGameProfiles.Uw2, 1);

            lOBlack = lOSecond.Black;
            lOBlack.Night(1f);

            string lsSecond = "alpha " + lOBlack.Alpha.ToString("0.00") + ", busy " + lOBlack.IsBusy;
            int liAction = -1;
            int liEnd = -1;

            liFrames = 0;
            lOBlack.Step(0.1);
            liFrames++;
            lsSecond += ", blink " + lOBlack.Blink(() => liAction = liFrames, () => liEnd = liFrames) + ", busy " + lOBlack.IsBusy;

            while (lOBlack.IsActive && liFrames < 200)
            {
                liFrames++;
                lOBlack.Step(1.0 / 30.0);
            }

            lsSecond += ", action at frame " + liAction + ", end at " + liEnd + " of " + liFrames + ", clock " + UWClockHolds.IsHeldBy(UWClockHolds.NightHold);

            UWGameSession lOEmpty = new UWGameSession(UWGameProfiles.Uw2, 1);

            lOEmpty.Black.Night(0f);
            lsSecond += "; a night of 0 s: its fades, active " + lOEmpty.Black.IsActive;
            lOEmpty.Black.Drop();

            Check.Str("black (G-f3a), the nights: the first game's hard and busy, a blink refused; the second game's fades, a blink "
                + "rides it", lsFirst + " | " + lsSecond,
                "alpha 1.00, night True, clock True, busy True, blink False, over after 30 frames, clock False | alpha 0.00, busy False, "
                    + "blink True, busy True, action at frame 26, end at 49 of 49, clock False; a night of 0 s: its fades, active True");
        }

        /// <summary>A flash the picture cannot show is refused; the first game's flash refuses a blink, the second's lies over
        /// one; the scene's end drops a blink and runs its end.</summary>
        private static void fCheckBlackFlashAndDrop()
        {
            BlackPicture lOPicture = new BlackPicture { NoPalette = true };

            UWProgramRun.Current.BlackPresentation = lOPicture;

            UWGameSession lOFirst = new UWGameSession(UWGameProfiles.Uw1, 1);

            lOFirst.Black.Flash(0xA8, 0.5f);

            string lsSeen = "no palette: active " + lOFirst.Black.IsActive;

            lOPicture.NoPalette = false;
            lOFirst.Black.Flash(0xA8, 0.5f);
            lsSeen += "; first game's flash " + lOFirst.Black.FlashPalette.ToString("X") + ", drawn " + lOPicture.LastFlash.ToString("X")
                + ", input held " + lOPicture.Held + ", blink " + lOFirst.Black.Blink(() => { }, null);

            UWGameSession lOSecond = new UWGameSession(UWGameProfiles.Uw2, 1);
            bool lbEnded = false;

            lOSecond.Black.Flash(0xA8, 0.5f);
            lsSeen += "; second game's blink over the flash " + lOSecond.Black.Blink(() => { }, () => lbEnded = true);
            lOSecond.Black.Drop();
            lsSeen += ", dropped: end ran " + lbEnded + ", active " + lOSecond.Black.IsActive + ", blinking " + lOSecond.Black.IsBlinking
                + ", held " + lOPicture.Held;

            lOPicture.CannotShow = true;
            lsSeen += "; nothing shown: blink " + lOSecond.Black.Blink(() => { }, null);
            lOSecond.Black.Night(1f);
            lsSeen += ", night " + lOSecond.Black.IsActive;
            lOFirst.Black.Drop();

            Check.Str("black (G-f3a): a flash the picture cannot show, the flashes and a blink, the drop, a picture not up",
                lsSeen,
                "no palette: active False; first game's flash A8, drawn A8, input held False, blink False; second game's blink over the "
                    + "flash True, dropped: end ran True, active False, blinking False, held False; nothing shown: blink False, night False");
        }

        /// <summary>The world's facts the tick reads (D145 (a)): the build's level and index, the first game's world, the second
        /// game's running session, either one running.</summary>
        private static void fCheckWorldFacts()
        {
            UWGameSession lOSession = new UWGameSession(UWGameProfiles.Uw1, 1);
            UWSessionWorld lOWorld = lOSession.World;
            UWLevel lOLevel = new UWLevel(2);
            List<string> lOSeen = new List<string>();

            lOSeen.Add("new: level " + (lOWorld.CurrentLevel != null) + " " + lOWorld.LevelIndex + ", world " + lOWorld.HasWorld + ", running " + lOWorld.IsRunning);
            lOWorld.EnterLevel(2, lOLevel);
            lOWorld.HasWorld = true;
            lOSeen.Add("built: level " + (lOWorld.CurrentLevel == lOLevel) + " " + lOWorld.LevelIndex + ", world " + lOWorld.HasWorld + ", running " + lOWorld.IsRunning);
            lOWorld.HasWorld = false;
            lOWorld.IsSecondGameRunning = true;
            lOSeen.Add("second game: running " + lOWorld.IsRunning);

            Check.Str("world facts (G-f3a): the level with its index, the first game's world, either game running",
                string.Join("; ", lOSeen), "new: level False -1, world False, running False; built: level True 2, world True, running True; "
                    + "second game: running True");
        }

        /// <summary>A picture of the black that records what it was told.</summary>
        private sealed class BlackPicture : IUWBlackPresentation
        {
            public bool NoPalette;

            public bool CannotShow;

            public bool Held;

            public bool LastUp;

            public float LastAlpha = -1f;

            public int LastFlash = -1;

            public bool CanShow => !CannotShow;

            public bool CanFlash(int piPaletteIndex)
            {
                return !NoPalette;
            }

            public void Draw(bool pbBlackUp, float pfBlackAlpha, int piFlashPalette)
            {
                LastUp = pbBlackUp;
                LastAlpha = pfBlackAlpha;
                LastFlash = piFlashPalette;
            }

            public void HoldInput(bool pbNight)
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
