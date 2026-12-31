using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The game's own pointer, engine-free (UWPointerMotion) - the move by
    /// the mouse's counts times the Pointer speed (1 = one count per screen pixel, no acceleration), held
    /// in the window and in the classic walk's view window; the capture starting at the system pointer;
    /// the release with its warp, kept until the system pointer arrives or the platform refuses it; the
    /// focus's click taken out (UWFocusClick); and the setting's range (UWUserSettingsTable.PointerSpeed).
    /// Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void ExpectAt(string name, UWPointerMotion motion, float x, float y)
        {
            Check.Near(name + ": x", motion.X, x, 0.0001);
            Check.Near(name + ": y", motion.Y, y, 0.0001);
        }

        private static void CheckPointerMotion()
        {
            Check.Group("Pointer of our own (UWPointerMotion, UWFocusClick - cleanup 7.7B)");

            UWPointerMotion motion = new UWPointerMotion();

            // The capture starts where the system pointer stands.
            motion.Capture(400f, 300f, 1920f, 1080f);
            Check.Bool("captured", motion.IsCaptured, true);
            ExpectAt("the capture starts at the system pointer", motion, 400f, 300f);

            // One count per pixel at 1, a quarter at 0.25, four at 4; no acceleration (a fast move is the
            // sum of slow ones).
            motion.Move(10f, -5f, 1f, 1920f, 1080f);
            ExpectAt("speed 1: a count is a pixel", motion, 410f, 295f);
            motion.Move(8f, 4f, 0.25f, 1920f, 1080f);
            ExpectAt("speed 0.25: four counts a pixel", motion, 412f, 296f);
            motion.Move(-3f, 2f, 4f, 1920f, 1080f);
            ExpectAt("speed 4: a count is four pixels", motion, 400f, 304f);
            motion.Move(100f, 0f, 1f, 1920f, 1080f);
            motion.Move(-100f, 0f, 1f, 1920f, 1080f);
            ExpectAt("no acceleration: there and back again is where it was", motion, 400f, 304f);

            // Held in the window: 0 to width - 1, 0 to height - 1.
            motion.Move(-5000f, -5000f, 1f, 1920f, 1080f);
            ExpectAt("held at the bottom-left corner", motion, 0f, 0f);
            motion.Move(9000f, 9000f, 1f, 1920f, 1080f);
            ExpectAt("held at the top-right corner", motion, 1919f, 1079f);
            motion.Place(2500f, 500f, 1280f, 720f);
            ExpectAt("placed outside a smaller window: held in it", motion, 1279f, 500f);

            // The classic walk's view window holds it, borders included.
            motion.Place(100f, 100f, 1920f, 1080f);
            Check.Bool("inside the view window it stays", motion.Clamp(50f, 50f, 300f, 200f), false);
            ExpectAt("... where it was", motion, 100f, 100f);
            motion.Move(500f, -80f, 1f, 1920f, 1080f);
            Check.Bool("past the view window's corner it is held", motion.Clamp(50f, 50f, 300f, 200f), true);
            ExpectAt("... on its border", motion, 300f, 50f);

            // The release warps the system pointer to ours, and ours stays until it is there.
            motion.Release(true);
            Check.Bool("released", motion.IsCaptured, false);
            Check.Bool("the warp is on its way", motion.IsWarpPending, true);
            motion.FollowSystem(960f, 540f);
            ExpectAt("the system still reports the middle: ours stays", motion, 300f, 50f);
            motion.FollowSystem(301f, 51f);
            Check.Bool("arrived within two pixels: the warp is done", motion.IsWarpPending, false);
            ExpectAt("... and the system's position counts", motion, 301f, 51f);
            motion.FollowSystem(700f, 20f);
            ExpectAt("free, it follows the system pointer", motion, 700f, 20f);

            // A warp the platform refuses (Wayland, XWayland): the system's position after WarpFrames frames.
            motion.Capture(700f, 20f, 1920f, 1080f);
            motion.Release(true);

            for (int frame = 1; frame < UWPointerMotion.WarpFrames; frame++)
                motion.FollowSystem(5f, 5f);

            ExpectAt("refused: ours holds for WarpFrames - 1 frames", motion, 700f, 20f);
            motion.FollowSystem(5f, 5f);
            Check.Bool("refused: the warp is given up", motion.IsWarpPending, false);
            ExpectAt("... and the system's position counts", motion, 5f, 5f);

            // Lost with the focus: no warp, the system's position at once.
            motion.Capture(5f, 5f, 1920f, 1080f);
            motion.Release(false);
            Check.Bool("released with the focus: no warp waited for", motion.IsWarpPending, false);
            motion.FollowSystem(900f, 900f);
            ExpectAt("... the system's position at once", motion, 900f, 900f);

            // The click that gives the focus back.
            UWFocusClick focus = new UWFocusClick();

            Check.Bool("no focus change: nothing watched", focus.IsWatching, false);
            Check.Bool("no focus change: a press goes through", focus.Swallows(true, 10.0), false);

            focus.FocusGained();
            Check.Bool("focus back, before the first frame: a press is the focus's click", focus.Swallows(true, 50.0), true);
            Check.Bool("... held: still taken out", focus.Swallows(true, 99.0), true);
            Check.Bool("... every button up: passes, the click is over", focus.Swallows(false, 99.1), false);
            Check.Bool("... and the next press is the player's", focus.Swallows(true, 99.2), false);
            Check.Bool("... nothing watched any more", focus.IsWatching, false);

            focus.FocusGained();
            focus.Tick(20.0);
            Check.Bool("a press within the window after the first frame is the focus's", focus.Swallows(true, 20.0 + UWFocusClick.WindowSeconds - 0.01), true);
            focus.Swallows(false, 20.5);

            focus.FocusGained();
            focus.Tick(30.0);
            Check.Bool("a mouse moved without a button does not end the window", focus.Swallows(false, 30.1), false);
            Check.Bool("... a press after it within the window is still the focus's", focus.Swallows(true, 30.2), true);
            focus.Swallows(false, 30.3);

            focus.FocusGained();
            focus.Tick(40.0);
            focus.Tick(40.0 + UWFocusClick.WindowSeconds + 0.01);
            Check.Bool("past the window: nothing watched", focus.IsWatching, false);
            Check.Bool("... a press is the player's", focus.Swallows(true, 40.5), false);

            focus.FocusGained();
            focus.FocusLost();
            Check.Bool("the focus lost again: nothing watched", focus.IsWatching, false);

            // The setting: 0.25 to 4, 1 when missing or not positive, in five per cent steps.
            UWFloatSettingDef def = UWUserSettingsTable.PointerSpeed;
            UWUserData data = new UWUserData();

            Check.Near("a new file reads 1", def.Read(data), 1.0, 0.0);
            data.PointerSpeed = 0f;
            Check.Near("0 reads 1", def.Read(data), 1.0, 0.0);
            data.PointerSpeed = 0.1f;
            Check.Near("0.1 reads the least, 0.25", def.Read(data), 0.25, 0.0);
            data.PointerSpeed = 9f;
            Check.Near("9 reads the most, 4", def.Read(data), 4.0, 0.0);
            def.Write(data, 6f);
            Check.Near("written within the range", data.PointerSpeed, 4.0, 0.0);
            Check.Near("the step: five per cent", def.Step, 0.05, 0.000001);
            Check.Str("the row's label", def.LabelId, "setting.PointerSpeed");
            Check.Str("the row's hint", def.HintId, "setting.PointerSpeed.hint");
        }
    }
}
