using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWFlaskGauge: the flasks' shown levels and bubbling. Pinned: the first pass shows the real level at once, then one
    /// step per slow update (a quarter of a second, the original's in both games) towards it, no bubbling while the
    /// resurrection's fill runs, a bubbling of eleven pictures at levels 1 to 7 only, and the shown fill half a step into its band.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private void CheckFlaskGauge()
        {
            Check.Group("Flask levels (UWFlaskGauge - cleanup step 4.6)");

            UWFlaskGauge gauge = new UWFlaskGauge();

            ExpectInt("flasks: nothing shown before the first pass", gauge.ShownHealthLevel, -1);

            ExpectBool("flasks: the first pass shows the real level at once (a load does not fill up)",
                gauge.Advance(Session.Random, 0.01f, 30, 30, 10, 30, false) && gauge.ShownHealthLevel == UWFlasks.FillLevels
                && gauge.ShownManaLevel == 4, true);

            gauge.Advance(Session.Random, 0.01f, 15, 30, 10, 30, false);
            ExpectInt("flasks: a hit does not jump the level", gauge.ShownHealthLevel, UWFlasks.FillLevels);

            gauge.Advance(Session.Random, UWFlaskAnimation.StepSeconds, 15, 30, 10, 30, false);
            ExpectInt("flasks: one step per slow update (64 ticks)", gauge.ShownHealthLevel, UWFlasks.FillLevels - 1);

            ExpectBool("flasks: a slow update is 64 ticks of the 1/256 s clock (update_screen)", UWFlaskAnimation.StepSeconds == 0.25f, true);

            gauge.Advance(Session.Random, UWFlaskAnimation.StepSeconds * 10f, 15, 30, 10, 30, false);
            ExpectInt("flasks: and it arrives at half", gauge.ShownHealthLevel, 6);

            UWFlaskGauge filling = new UWFlaskGauge();
            bool bubbled = false;

            filling.Advance(Session.Random, 0.01f, 15, 30, 15, 30, true);

            for (int step = 0; step < 400; step++)
            {
                filling.Advance(Session.Random, UWFlaskAnimation.StepSeconds, 15, 30, 15, 30, true);
                bubbled |= filling.HealthBubbleFrame >= 0 || filling.ManaBubbleFrame >= 0;
            }

            ExpectBool("flasks: nothing bubbles while the resurrection fills them", bubbled, false);

            // THE BUBBLES, the original's adjust_flasks (both games): eleven pictures one a step, then the plain
            // level and the bubbling over; nothing at levels 0 and 8 to 12, where it waits.
            UWFlaskAnimation bubbles = new UWFlaskAnimation();
            string frames = "";

            bubbles.Start();

            for (int step = 0; step < 12; step++)
            {
                bubbles.Step(4);
                frames += bubbles.FrameAt(4) + " ";
            }

            Check.Str("flasks: a bubbling shows pictures 1 to 11, then none", frames.Trim(), "1 2 3 4 5 6 7 8 9 10 11 -1");
            ExpectBool("flasks: and it is over", bubbles.IsBubbling, false);

            bubbles.Start();
            bubbles.Step(8);
            ExpectBool("flasks: at level 8 it waits", bubbles.IsBubbling && bubbles.FrameAt(8) == -1, true);
            bubbles.Step(7);
            ExpectInt("flasks: and goes on at level 7", bubbles.FrameAt(7), 1);
            ExpectInt("flasks: a frame shows only at levels 1 to 7", bubbles.FrameAt(0), -1);

            ExpectBool("flasks: the shown fill is half a step into its band",
                UWFlaskGauge.GetShownFill(6) == 6.5f / UWFlasks.FillLevels, true);
        }
    }
}
