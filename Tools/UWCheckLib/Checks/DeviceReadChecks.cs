using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE DEVICE LINT (cleanup plan 2 step F-h, 2026-12-14, D74 (a)): the input funnel. Unity's devices
    /// (Keyboard.current, Mouse.current, Gamepad.current and the other .current devices, and the old Input class's
    /// GetKey, GetMouseButton, mousePosition, anyKey and their kin) are read only by the funnel itself (UWInput,
    /// UWControls, UWPointer), the nine wrappers (UWMouseButtons, UWGamepad, UWBack, UWTextEntry, UWTypedKeys,
    /// UWPageInput, UWKitKeyNav, UWPadEntryStepper, UWLetterGrid) and the two debug tools (UWDebugTools,
    /// UWCinematicCamera). The survey of 2026-12-13 counted UWKeyBindings as a tenth: it reads no device. Every other script in Assets asks UWInput (Keyboard, Pad, HasKeyboard, HasPad,
    /// AnyKeyPressed, AnyKeyHeld), UWControls (Shift, Alt, Ctrl) or UWPointer (the mouse). A read anywhere else fails;
    /// a listed file that reads no device any more fails too, so the list stays exact. Comments and strings are left out.
    /// No pin file: the rule is the list.
    /// </summary>
    public static partial class SelfChecks
    {
        private static readonly Regex msDeviceRead = new Regex(
            @"\b(Keyboard|Mouse|Gamepad|Joystick|Pen|Touchscreen|Pointer)\s*\.\s*current\b"
            + @"|(?<![\w.])Input\s*\.\s*(GetKey|GetKeyDown|GetKeyUp|GetMouseButton|GetMouseButtonDown|GetMouseButtonUp|mousePosition"
            + @"|mouseScrollDelta|anyKey|anyKeyDown|GetButton|GetButtonDown|GetButtonUp|GetAxis|GetAxisRaw|inputString)\b",
            RegexOptions.Compiled);

        /// <summary>The files that may read Unity's devices.</summary>
        private static readonly string[] msDeviceReadFiles =
        {
            "UWInput.cs", "UWControls.cs", "UWPointer.cs",
            "UWMouseButtons.cs", "UWGamepad.cs", "UWBack.cs", "UWTextEntry.cs", "UWTypedKeys.cs",
            "UWPageInput.cs", "UWKitKeyNav.cs", "UWPadEntryStepper.cs", "UWLetterGrid.cs",
            "UWDebugTools.cs", "UWCinematicCamera.cs",
        };

        private static void fCheckDeviceReads(CheckContext pOContext)
        {
            Check.Group("Device lint (Unity's keyboard, mouse and pad read only by the input funnel, its wrappers and two debug tools)");

            string lsRoot = CheckContext.ProjectRoot;
            string lsAssets = lsRoot != null ? Path.Combine(lsRoot, "Assets") : null;

            if (lsAssets == null || !Directory.Exists(lsAssets))
            {
                Check.Pass("device reads", "no source tree here, nothing to check");

                return;
            }

            string[] lsFiles = Directory.GetFiles(lsAssets, "*.cs", SearchOption.AllDirectories);
            SortedDictionary<string, int> lOAllowed = new SortedDictionary<string, int>(StringComparer.Ordinal);
            List<string> lOOutside = new List<string>();

            Array.Sort(lsFiles, StringComparer.Ordinal);

            foreach (string lsPath in lsFiles)
            {
                int liReads = msDeviceRead.Matches(fLintStripCommentsAndStrings(File.ReadAllText(lsPath))).Count;
                string lsName = Path.GetFileName(lsPath);

                if (Array.IndexOf(msDeviceReadFiles, lsName) >= 0)
                    lOAllowed[lsName] = (lOAllowed.TryGetValue(lsName, out int liHad) ? liHad : 0) + liReads;
                else if (liReads > 0)
                    lOOutside.Add(Path.GetRelativePath(lsRoot, lsPath).Replace('\\', '/') + " (" + liReads + ")");
            }

            Check.Pass("device reads: script files read", lsFiles.Length.ToString());

            foreach (string lsNamed in msDeviceReadFiles)
            {
                if (!lOAllowed.TryGetValue(lsNamed, out int liReads))
                    Check.Fail("device reads: " + lsNamed, "is on the lint's list but not in Assets");
                else if (liReads == 0)
                    Check.Fail("device reads: " + lsNamed, "is on the lint's list but reads no device any more - take it off");
                else
                    Check.Pass("device reads: " + lsNamed, liReads + " read(s), allowed");
            }

            if (lOOutside.Count > 0)
                Check.Fail("device reads outside the funnel", string.Join(", ", lOOutside) + " - ask UWInput, UWControls or UWPointer");
            else
                Check.Pass("device reads outside the funnel", "none");
        }
    }
}
