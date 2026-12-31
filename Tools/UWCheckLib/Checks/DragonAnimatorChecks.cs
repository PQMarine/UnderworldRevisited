using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The HUD dragons' frame logic (UWDragonAnimator, apart from UWHudDragons).
    /// Pinned step by step, with the random draws
    /// scripted: the scroll's two passes over frames 2 to 5, the nod's 6,7,8,9,8,9,8,9,8,7,6, the
    /// cover's climb to 13, six held steps and the way back with the head hidden meanwhile, the
    /// right dragon's frames plus 18 and its corner moved by the widened frame, the choice of the
    /// dragon, the ignored duplicate request, the waiting request cutting the scroll short, and the
    /// tail wag that only plays while a dragon's state machine runs (the UW.EXE quirk). The order
    /// of the random draws is pinned by what the scripted generator is asked for.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckDragonAnimator()
        {
            Check.Group("HUD dragons (UWDragonAnimator - cleanup step 5.18)");

            // THE SCROLL on the left dragon: the side drawn as 0, no tail wag (every roll 32767).
            RecordingDragonPictures pictures = new RecordingDragonPictures();
            ScriptedDragonRandom random = new ScriptedDragonRandom();
            UWDragonAnimator animator = new UWDragonAnimator(pictures, 0, random.Next);

            random.Push(0);
            animator.Request(UWDragonAnimator.ScrollAnimation);
            Check.Str("request: with both dragons free the side is drawn, bound 2", string.Join(",", random.Bounds), "2");
            ExpectInt("request: nothing plays before the first step", animator.Current(0), 0);

            random.Bounds.Clear();
            animator.Step();
            Check.Str("step: the flask roll first, then the tail roll, both of 32768", string.Join(",", random.Bounds), "32768,32768");
            Check.Str("scroll: the first step places the overlay at (40, 155) and shows frame 2", pictures.Take(), "P0:40,155 O0:2");
            ExpectInt("scroll: the left dragon plays the scroll", animator.Current(0), UWDragonAnimator.ScrollAnimation);
            ExpectBool("scroll: the overlay is active", animator.IsOverlayActive(0), true);

            string frames = string.Empty;

            for (int step = 0; step < 9; step++)
            {
                animator.Step();
                frames += pictures.Take() + "|";
            }

            Check.Str("scroll: frames 2..5 twice, then hidden, then nothing", frames, "O0:3|O0:4|O0:5|O0:2|O0:3|O0:4|O0:5|X0||");
            ExpectInt("scroll: over, the dragon is free", animator.Current(0), 0);
            ExpectBool("scroll: the overlay is inactive", animator.IsOverlayActive(0), false);

            // A SECOND REQUEST of the same animation while it runs or waits is ignored.
            random.Push(0);
            animator.Request(UWDragonAnimator.ScrollAnimation);
            random.Bounds.Clear();
            animator.Request(UWDragonAnimator.ScrollAnimation);
            Check.Str("request: a waiting scroll ignores a second scroll (no draw)", string.Join(",", random.Bounds), string.Empty);
            animator.Step();
            animator.Request(UWDragonAnimator.ScrollAnimation);
            Check.Str("request: a running scroll ignores a second scroll (no draw)", string.Join(",", random.Bounds), "32768,32768");
            pictures.Take();

            // THE NOD on the right dragon while the left scrolls: the free one is taken without a
            // draw; its frames are the left one's plus 18, its corner the right table entry.
            random.Bounds.Clear();
            animator.Request(UWDragonAnimator.NodAnimation);
            Check.Str("request: with the left dragon busy the right one is taken, no draw", string.Join(",", random.Bounds), string.Empty);
            frames = string.Empty;

            for (int step = 0; step < 12; step++)
            {
                animator.Step();
                frames += pictures.Take() + "|";
            }

            Check.Str("nod: the right dragon's 6,7,8,9,8,9,8,9,8,7,6 plus 18 at (204, 145), beside the left scroll's pass",
                frames,
                "O0:3 P1:204,145 O1:24|O0:4 O1:25|O0:5 O1:26|O0:2 O1:27|O0:3 O1:26|O0:4 O1:27|O0:5 O1:26|X0 O1:27|O1:26|O1:25|O1:24|X1|");
            ExpectBool("nod: both free afterwards", animator.Current(0) == 0 && animator.Current(1) == 0, true);

            // THE COVER on the right dragon of a widened frame (the right pictures 100 columns to the
            // right): the head is hidden first, the climb 28..31, six held steps, back to 28, the
            // head back.
            RecordingDragonPictures widePictures = new RecordingDragonPictures();
            ScriptedDragonRandom wideRandom = new ScriptedDragonRandom();
            UWDragonAnimator wide = new UWDragonAnimator(widePictures, 100, wideRandom.Next);

            wideRandom.Push(1);
            wide.Request(UWDragonAnimator.CoverAnimation);
            frames = string.Empty;

            for (int step = 0; step < 15; step++)
            {
                wide.Step();

                if (step == 0)
                    ExpectBool("cover: the head is hidden while it covers its eyes", wide.IsCovering(1), true);

                frames += widePictures.Take() + "|";
            }

            Check.Str("cover: head hidden, corner (200 + 100, 145), 28..31, six held steps, 30 29 28, head 19 back, hidden",
                frames,
                "H1- P1:300,145 O1:28|O1:29|O1:30|O1:31|||||||O1:30|O1:29|O1:28|H1:19 X1||");
            ExpectBool("cover: over, the head shows again", wide.IsCovering(1), false);

            // A WAITING REQUEST cuts the scroll short: its pass ends, then the next animation. With
            // the left scrolling and the right nodding (both busy, nothing waiting) the side of the
            // cover is drawn; it goes to the left, whose scroll runs its last pass first.
            RecordingDragonPictures cutPictures = new RecordingDragonPictures();
            ScriptedDragonRandom cutRandom = new ScriptedDragonRandom();
            UWDragonAnimator cut = new UWDragonAnimator(cutPictures, 0, cutRandom.Next);

            cutRandom.Push(0);
            cut.Request(UWDragonAnimator.ScrollAnimation);
            cut.Step();
            cut.Step();
            cut.Request(UWDragonAnimator.NodAnimation);
            cut.Step();
            Check.Str("cut: the left scrolls, the right begins its nod", cutPictures.Take(), "P0:40,155 O0:2|O0:3|O0:4 P1:204,145 O1:24".Replace("|", " "));
            cutRandom.Bounds.Clear();
            cutRandom.Push(0);
            cut.Request(UWDragonAnimator.CoverAnimation);
            Check.Str("request: both busy and nothing waiting draws the side", string.Join(",", cutRandom.Bounds), "2");
            frames = string.Empty;

            for (int step = 0; step < 7; step++)
            {
                cut.Step();
                frames += cutPictures.Take() + "|";
            }

            Check.Str("cut: the scroll ends its pass (5, then 2..5), hides, and the cover starts on the left while the nod goes on",
                frames, "O0:5 O1:25|O0:2 O1:26|O0:3 O1:27|O0:4 O1:26|O0:5 O1:27|X0 O1:26|H0- P0:36,145 O0:10 O1:27|");

            // THE TAIL WAG: a roll below 0x666 with its low bit 0 marks the left tail; it only plays
            // while that dragon's state machine runs (the UW.EXE quirk) - nothing moves on a resting
            // dragon, and during a scroll the tail frames come first.
            RecordingDragonPictures tailPictures = new RecordingDragonPictures();
            ScriptedDragonRandom tailRandom = new ScriptedDragonRandom();
            UWDragonAnimator tail = new UWDragonAnimator(tailPictures, 0, tailRandom.Next);

            tailRandom.Push(0, 2);
            tail.Step();
            Check.Str("tail: a resting dragon does not wag, whatever the roll", tailPictures.Take(), string.Empty);

            tailRandom.Push(0);
            tail.Request(UWDragonAnimator.ScrollAnimation);
            tailRandom.Push(0, 2);
            tail.Step();
            Check.Str("tail: with the scroll running the tail's first frame comes before the overlay", tailPictures.Take(), "T0:14 P0:40,155 O0:2");
            frames = string.Empty;

            for (int step = 0; step < 8; step++)
            {
                tail.Step();
                frames += tailPictures.Take() + "|";
            }

            Check.Str("tail: 15,16,17,16,15,14 over the next steps, then rest", frames, "T0:15 O0:3|T0:16 O0:4|T0:17 O0:5|T0:16 O0:2|T0:15 O0:3|T0:14 O0:4|O0:5|X0|");
        }
    }
}
