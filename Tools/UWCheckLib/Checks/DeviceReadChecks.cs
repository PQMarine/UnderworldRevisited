using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE DEVICE LINT: the input funnel. Unity's devices
    /// (Keyboard.current, Mouse.current, Gamepad.current and the other .current devices, and the old Input class's
    /// GetKey, GetMouseButton, mousePosition, anyKey and their kin) are read only by the funnel itself (UWInput,
    /// UWPointer), the nine wrappers (UWMouseButtons, UWGamepad, UWInputFrame, UWTextEntry, UWTypedKeys,
    /// UWPageInput, UWKitKeyNav, UWPadEntryStepper, UWLetterGrid) and the two debug tools (UWDebugTools,
    /// UWCinematicCamera). Every other script in Assets asks UWInput (Keyboard, PadDevice, HasKeyboard, HasPad,
    /// AnyKeyPressed, AnyKeyHeld, Shift, Alt, Ctrl) or UWPointer (the mouse). A read anywhere else fails;
    /// a listed file that reads no device any more fails too, so the list stays exact. Comments and strings are left out.
    /// No pin file: the rule is the list.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static readonly Regex s_deviceRead = new Regex(
            @"\b(Keyboard|Mouse|Gamepad|Joystick|Pen|Touchscreen|Pointer)\s*\.\s*current\b"
            + @"|(?<![\w.])Input\s*\.\s*(GetKey|GetKeyDown|GetKeyUp|GetMouseButton|GetMouseButtonDown|GetMouseButtonUp|mousePosition"
            + @"|mouseScrollDelta|anyKey|anyKeyDown|GetButton|GetButtonDown|GetButtonUp|GetAxis|GetAxisRaw|inputString)\b",
            RegexOptions.Compiled);

        /// <summary>The files that may read Unity's devices.</summary>
        private static readonly string[] s_deviceReadFiles =
        {
            "UWInput.cs", "UWPointer.cs",
            "UWGamepad.cs", "UWInputFrame.cs", "UWTextEntry.cs", "UWTypedKeys.cs",
            "UWPageInput.cs", "UWKitKeyNav.cs", "UWPadEntryStepper.cs", "UWLetterGrid.cs",
            "UWDebugTools.cs", "UWCinematicCamera.cs",
        };

        private static void CheckDeviceReads(CheckContext context)
        {
            Check.Group("Device lint (Unity's keyboard, mouse and pad read only by the input funnel, its wrappers and two debug tools)");

            string root = CheckContext.ProjectRoot;
            string assets = root != null ? Path.Combine(root, "Assets") : null;

            if (assets == null || !Directory.Exists(assets))
            {
                Check.Pass("device reads", "no source tree here, nothing to check");

                return;
            }

            string[] files = Directory.GetFiles(assets, "*.cs", SearchOption.AllDirectories);
            SortedDictionary<string, int> allowed = new SortedDictionary<string, int>(StringComparer.Ordinal);
            List<string> outside = new List<string>();

            Array.Sort(files, StringComparer.Ordinal);

            foreach (string path in files)
            {
                int reads = s_deviceRead.Matches(LintStripCommentsAndStrings(File.ReadAllText(path))).Count;
                string name = Path.GetFileName(path);

                if (Array.IndexOf(s_deviceReadFiles, name) >= 0)
                    allowed[name] = (allowed.TryGetValue(name, out int had) ? had : 0) + reads;
                else if (reads > 0)
                    outside.Add(Path.GetRelativePath(root, path).Replace('\\', '/') + " (" + reads + ")");
            }

            Check.Pass("device reads: script files read", files.Length.ToString());

            foreach (string named in s_deviceReadFiles)
            {
                if (!allowed.TryGetValue(named, out int reads))
                    Check.Fail("device reads: " + named, "is on the lint's list but not in Assets");
                else if (reads == 0)
                    Check.Fail("device reads: " + named, "is on the lint's list but reads no device any more - take it off");
                else
                    Check.Pass("device reads: " + named, reads + " read(s), allowed");
            }

            if (outside.Count > 0)
                Check.Fail("device reads outside the funnel", string.Join(", ", outside) + " - ask UWInput or UWPointer");
            else
                Check.Pass("device reads outside the funnel", "none");
        }
    }
}
