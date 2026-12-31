using System.Collections.Generic;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE INPUT LATCHES, RECORDED (UWPressOwners, UWInputContexts.PadPointerTakes, UWPressHold); whose the pad's press is
    /// among the windows is InputLayers' group. The expected answers were written from each latch's own test read off its
    /// readers:
    ///   - UWGamepadPointer.Takes: which reader leaves a pad press to the pointer - per reader with the
    ///     default pad bindings of UWControls, and when the pointer has its
    ///     buttons (ClicksActive, its rule from ComputeDriving);
    ///   - UWPressHold: the press the switch took is held for its frame only.
    /// Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The default gamepad bindings of the readers that ask UWGamepadPointer.Takes, and of
        /// the pointer's own buttons (UWControls.BuildPlayerMap).</summary>
        private static readonly string[] s_padPointerButtons =
        {
            "<Gamepad>/buttonSouth", "<Gamepad>/rightTrigger", "<Gamepad>/buttonWest", "<Gamepad>/leftTrigger"
        };

        private static void CheckPressOwners()
        {
            Check.Group("Press owners (the input latches recorded and replaced - cleanup step 7.8)");

            // ------------------------------------------------- Takes: the PadPointer context

            // When the pointer has its buttons (UWGamepadPointer.ComputeDriving, Refresh).
            PadPointerCase("game, nothing on", false, false, false, false, false, false, false, true, true, "-");
            PadPointerCase("modern, R3 on", false, false, false, false, true, false, false, true, true, "drives, PadPointer");
            PadPointerCase("modern, pointer freed (mouse)", false, false, false, false, false, true, false, true, true, "drives, PadPointer");
            PadPointerCase("modern, a window holds the world", false, false, false, false, false, false, true, true, true, "drives, PadPointer");
            PadPointerCase("classic, stick turns the view", false, false, false, false, false, false, false, true, false, "PadPointer");
            PadPointerCase("classic, R3 on", false, false, false, false, true, false, false, true, false, "drives, PadPointer");
            PadPointerCase("no scheme (menus)", false, false, false, false, false, false, true, false, false, "drives, PadPointer");
            PadPointerCase("modern look holds the pointer", true, false, false, false, true, true, true, true, true, "-");
            PadPointerCase("letter grid up", false, true, false, false, true, true, true, true, false, "-");
            PadPointerCase("classic count prompt", false, false, true, false, false, false, false, true, false, "-");
            PadPointerCase("classic yes/no on the pad", false, false, false, true, false, false, false, true, false, "-");

            // Which reader leaves which pad press to the pointer, in the PadPointer context.
            TakesCase("A: the modern use (UWModernWorldInput)", "<Gamepad>/buttonSouth", true);
            TakesCase("X: the modern look (UWModernWorldInput)", "<Gamepad>/buttonWest", true);
            TakesCase("RT: the pad's draw and strike (UWModernWorldInput, UWAttackPortUw1)", "<Gamepad>/rightTrigger", true);
            TakesCase("LT: the cast tap and hold (UWModernRunePanel)", "<Gamepad>/leftTrigger", true);
            TakesCase("LB: the bar's previous slot (UWModernActionBar)", "<Gamepad>/leftShoulder", false);
            TakesCase("RB: the bar's next slot (UWModernActionBar)", "<Gamepad>/rightShoulder", false);
            TakesCase("d-pad up: the bar's slot used (UWModernActionBar)", "<Gamepad>/dpad/up", false);
            TakesCase("d-pad down: the panel tap and hold (UWModernBags)", "<Gamepad>/dpad/down", false);
            TakesCase("View tapped: the map (UWHotkeys, gate PadPointerTakes)", "<Gamepad>/select", false);

            Check.Bool("Takes: out of the context nothing is taken",
                UWInputContexts.PadPointerTakes(UWInputContext.World, true, true), false);
            Check.Bool("Takes: a key or the mouse on the same action is never taken",
                UWInputContexts.PadPointerTakes(UWInputContext.World | UWInputContext.PadPointer, false, true), false);

            // ------------------------------------------------- The press hold

            UWPressHold hold = new UWPressHold();

            Check.Bool("hold: nothing held at first", hold.Holds(UWAct.Interact, 10), false);
            hold.Hold(UWAct.Interact, 10);
            Check.Bool("hold: the switching press is held in its frame", hold.Holds(UWAct.Interact, 10), true);
            Check.Bool("hold: only that act's press", hold.Holds(UWAct.CursorDrag, 10), false);
            Check.Bool("hold: not in the next frame", hold.Holds(UWAct.Interact, 11), false);
            hold.Hold(UWAct.CursorDrag, 12);
            Check.Bool("hold: a new frame forgets the old holds", hold.Holds(UWAct.Interact, 12), false);
        }

        /// <summary>One situation of the pad's pointer: "drives" when it drives, "PadPointer" when the
        /// context holds, "-" for neither.</summary>
        private static void PadPointerCase(string name, bool lookLocked, bool letterGrid, bool askingCount, bool yesNoOnPad,
            bool on, bool modernFree, bool heldByWindow, bool scheme, bool modern, string expected)
        {
            bool drives = UWPressOwners.PadPointerDrives(lookLocked, letterGrid, askingCount, yesNoOnPad, on, modernFree,
                heldByWindow, out bool free);
            UWInputContext context = UWPressOwners.PadPointerContext(drives, free, scheme, modern);
            List<string> parts = new List<string>();

            if (drives)
                parts.Add("drives");

            if (context == UWInputContext.PadPointer)
                parts.Add("PadPointer");

            Check.Str("pad pointer: " + name, parts.Count == 0 ? "-" : string.Join(", ", parts), expected);
        }

        private static void TakesCase(string name, string padPath, bool expected)
        {
            bool pointerButton = System.Array.IndexOf(s_padPointerButtons, padPath) >= 0;

            Check.Bool("Takes: " + name,
                UWInputContexts.PadPointerTakes(UWInputContext.World | UWInputContext.PadPointer, true, pointerButton), expected);
        }
    }
}
