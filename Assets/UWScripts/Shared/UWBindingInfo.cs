using System.Collections.Generic;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHICH KEY OR BUTTON AN ACTION HAS, AND WHAT IT IS CALLED: the one place that answers it, for the Controls
    /// window and its gamepad tab (UWSetupMenu), the help's Controls tab (UWHelpControls), the pad's hint strip, the
    /// crosshair's and the action bar's pad hints (PadGlyph), the letter grid's hint line, the world's
    /// mouse buttons (UWMouseButtons) and the easy steps (UWKeyBindings.ApplyTo).
    ///
    /// What a key is CALLED: a keyboard key or mouse button by the Input System's readable path without the device, a key
    /// bound by its character ("#(f)") without the quotes; a gamepad control by the chosen style's mark or name
    /// (UWGamepad.ButtonStyle), anything else by its readable path. Which binding is IN FORCE: the player's override from
    /// the settings (UWKeyBindings), else the built-in one of UWControls, a gamepad stick's press following the stick
    /// swap. The table of the changeable bindings, their storing and their applying are UWKeyBindings'.
    /// </summary>
    public sealed class UWBindingInfo
    {
        private readonly UWInput _input;

        public UWBindingInfo(UWInput input)
        {
            _input = input;
        }

        /// <summary>A gamepad path's prefix, as UWKeyBindings stores it.</summary>
        public const string PadPrefix = "<Gamepad>/";

        /// <summary>The gamepad's controls by their place on the pad (the Input System's names): the one
        /// list that the names below and the pictures of UWGlyphs are in the order of.</summary>
        private static readonly string[] s_padControls =
        {
            "buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder",
            "leftTrigger", "rightTrigger", "leftStickPress", "rightStickPress", "start", "select",
            "dpad/up", "dpad/down", "dpad/left", "dpad/right"
        };

        /// <summary>The names per style (UWGamepad.ButtonStyleEnum) in the order of the controls, as TEXT,
        /// not pictures (the PlayStation symbols are Sony's mark): the printed marks (A, LB, L1, ZL, +) as
        /// they are, a name in words as its id in the text table (PadNameIdPrefix). Nintendo's face buttons
        /// are swapped against the place: its south button is B.</summary>
        private static readonly string[][] s_padNames =
        {
            new[] { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "LS", "RS", "pad.button.menu", "pad.button.view",
                "pad.button.dpad_up", "pad.button.dpad_down", "pad.button.dpad_left", "pad.button.dpad_right" },
            new[] { "pad.button.cross", "pad.button.circle", "pad.button.square", "pad.button.triangle", "L1", "R1", "L2", "R2", "L3", "R3",
                "pad.button.options", "pad.button.share",
                "pad.button.dpad_up", "pad.button.dpad_down", "pad.button.dpad_left", "pad.button.dpad_right" },
            new[] { "B", "A", "Y", "X", "L", "R", "ZL", "ZR", "pad.button.left_stick", "pad.button.right_stick", "+", "-",
                "pad.button.dpad_up", "pad.button.dpad_down", "pad.button.dpad_left", "pad.button.dpad_right" },
            new[] { "A", "B", "X", "Y", "L1", "R1", "L2", "R2", "L3", "R3", "pad.button.menu", "pad.button.view",
                "pad.button.dpad_up", "pad.button.dpad_down", "pad.button.dpad_left", "pad.button.dpad_right" }
        };

        private const string PadNameIdPrefix = "pad.button.";

        /// <summary>The place of a gamepad path's control in the list of controls by place
        /// ("&lt;Gamepad&gt;/buttonSouth" is 0), -1 for none of them.</summary>
        public static int PadControlIndex(string path)
        {
            if (string.IsNullOrEmpty(path))
                return -1;

            string control = path.StartsWith(PadPrefix) ? path.Substring(PadPrefix.Length) : path;

            return System.Array.IndexOf(s_padControls, control);
        }

        /// <summary>The number of controls by place (UWGlyphs' tables have one picture for each).</summary>
        public static int PadControlCount => s_padControls.Length;

        // ------------------------------------------------- The entries

        /// <summary>The changeable keyboard and mouse binding of an action (UWKeyBindings.Entries), or null.</summary>
        public static UWKeyBindings.Entry Find(string action, int binding)
        {
            return FindIn(UWKeyBindings.Entries, action, binding);
        }

        /// <summary>The changeable gamepad binding of an action (UWKeyBindings.PadEntries), or null.</summary>
        public static UWKeyBindings.Entry FindPad(string action, int binding)
        {
            return FindIn(UWKeyBindings.PadEntries, action, binding);
        }

        private static UWKeyBindings.Entry FindIn(IReadOnlyList<UWKeyBindings.Entry> entries, string action, int binding)
        {
            foreach (UWKeyBindings.Entry entry in entries)
            {
                if (entry.Action == action && entry.Binding == binding)
                    return entry;
            }

            return null;
        }

        // ------------------------------------------------- Paths

        /// <summary>The path in force: the player's own if there is one, otherwise the built-in one from
        /// UWControls (a gamepad stick's press following the stick swap); null where there is neither.</summary>
        public string Path(UWKeyBindings.Entry entry)
        {
            if (entry == null)
                return null;

            string ownPath = _input.Bindings.FindOverride(entry.Key);

            if (ownPath != null)
                return ownPath;

            UWControls controls = _input.AnyControls;
            InputAction action = controls == null ? null : controls.FindAction(entry.Map, entry.Action);

            if (action == null || entry.Binding >= action.bindings.Count)
                return null;

            string builtIn = action.bindings[entry.Binding].path;

            return entry.Gamepad ? _input.Bindings.SwappedPress(builtIn) : builtIn;
        }

        /// <summary>The path in force of a gamepad entry, or null.</summary>
        public string PadPath(string action, int binding)
        {
            UWKeyBindings.Entry entry = FindPad(action, binding);

            return entry != null ? Path(entry) : null;
        }

        /// <summary>The path in force of the Player map's first changeable keyboard and mouse entry of an
        /// action - fallback without one, or where it has no path (the world's mouse buttons).</summary>
        public string PathOr(string action, string fallback)
        {
            foreach (UWKeyBindings.Entry entry in UWKeyBindings.Entries)
            {
                if (entry.Action != action || entry.Map != "Player")
                    continue;

                string path = Path(entry);

                return string.IsNullOrEmpty(path) ? fallback : path;
            }

            return fallback;
        }

        // ------------------------------------------------- The easy steps (decision 18)

        /// <summary>The walk or turn entry an easy step takes its key from in the scheme modern
        /// (UWEasyMovement.FollowedKeys), or null.</summary>
        public static UWKeyBindings.Entry EasyStepSource(UWEasyMovement.FollowedKey followed, bool modern)
        {
            if (followed == null)
                return null;

            return modern ? Find(followed.ModernAction, followed.ModernBinding) : Find(followed.ClassicAction, followed.ClassicBinding);
        }

        /// <summary>The key in force an easy step lies on in the scheme modern: its walk or turn key's.</summary>
        public string EasyStepPath(UWEasyMovement.FollowedKey followed, bool modern)
        {
            UWKeyBindings.Entry source = EasyStepSource(followed, modern);

            return source != null ? Path(source) : null;
        }

        /// <summary>The easy steps' keys as the help and the Controls window name them, forward, turn
        /// left, back and turn right - "W A S D" with the built-in keys; X, the step with a key of its
        /// own, the callers add.</summary>
        public string EasyStepKeyNames(bool modern)
        {
            return EasyStepName("EasyForward", modern, "W") + " " + EasyStepName("EasyTurnLeft", modern, "A")
                + " " + EasyStepName("EasyBack", modern, "S") + " " + EasyStepName("EasyTurnRight", modern, "D");
        }

        private string EasyStepName(string easyAction, bool modern, string fallback)
        {
            foreach (UWEasyMovement.FollowedKey followed in UWEasyMovement.FollowedKeys)
            {
                if (followed.EasyAction != easyAction)
                    continue;

                UWKeyBindings.Entry source = EasyStepSource(followed, modern);

                return source != null ? KeyName(source.Action, source.Binding, fallback) : fallback;
            }

            return fallback;
        }

        // ------------------------------------------------- Names

        /// <summary>The entry's name without the scheme: the help's classic key list, which shows only the
        /// classic ones.</summary>
        public string PlainLabel(UWKeyBindings.Entry entry)
        {
            return entry.FillWith != null ? UWText.F(entry.LabelId, entry.FillWith(this))
                : entry.Number > 0 ? UWText.F(entry.LabelId, entry.Number) : UWText.T(entry.LabelId);
        }

        /// <summary>The entry's name as the Controls dialog lists it, with its scheme after it.</summary>
        public string Label(UWKeyBindings.Entry entry)
        {
            return entry.Scheme == UWKeyBindings.SchemeEnum.Both ? PlainLabel(entry)
                : UWText.F(entry.Scheme == UWKeyBindings.SchemeEnum.Classic ? "keys.scheme.classic" : "keys.scheme.modern", PlainLabel(entry));
        }

        /// <summary>What the key of an entry is called on screen, e.g. "W", "Page Up" or "A" (the pad's
        /// south button in the Xbox style); "-" for a keyboard entry without a path.</summary>
        public string Name(UWKeyBindings.Entry entry)
        {
            string path = Path(entry);

            if (entry != null && entry.Gamepad)
                return ButtonName(path);

            if (string.IsNullOrEmpty(path))
                return "-";

            // THE NAME KEPT BY ITS PATH (GitHub issue 17): ToHumanReadableString cost the Controls
            // window's keyboard tab 12 of its 15 ms a frame, 77 keys named anew every frame. A new binding is
            // a new path; any device change - a keyboard layout among them, which names the keys bound by
            // character - empties the store.
            if (_keyNames.TryGetValue(path, out string kept))
                return kept;

            string name = HumanName(path);

            _keyNames[path] = name;

            return name;
        }

        private readonly Dictionary<string, string> _keyNames = new Dictionary<string, string>();

        /// <summary>From now on a device change empties the store (UWInput.Start).</summary>
        public void Start()
        {
            InputSystem.onDeviceChange += DeviceChanged;
        }

        public void Stop()
        {
            InputSystem.onDeviceChange -= DeviceChanged;
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            _keyNames.Clear();
        }

        /// <summary>A keyboard or mouse path's name as the Input System gives it, without the device.</summary>
        private static string HumanName(string path)
        {
            string name = InputControlPath.ToHumanReadableString(path,
                InputControlPath.HumanReadableStringOptions.OmitDevice);

            if (string.IsNullOrEmpty(name))
                return path;

            // A key bound by the character it types ("#(f)", the built-in letters, so they follow the
            // keyboard layout) reads 'F' with quotes - a key the player bound reads F, as the quotes
            // looked odd in the Controls tab.
            if (name.Length > 2 && name[0] == '\'' && name[name.Length - 1] == '\'')
                name = name.Substring(1, name.Length - 2).ToUpperInvariant();

            return name;
        }

        /// <summary>The name of an action's changeable keyboard or mouse binding as it is now, or
        /// fallback - without such an entry, or where it has no key.</summary>
        public string KeyName(string action, int binding, string fallback)
        {
            UWKeyBindings.Entry entry = Find(action, binding);

            if (entry == null)
                return fallback;

            string name = Name(entry);

            return string.IsNullOrEmpty(name) || name == "-" ? fallback : name;
        }

        /// <summary>The name of a gamepad entry's button as it is bound now, "-" without the entry.</summary>
        public string PadName(string action, int binding)
        {
            UWKeyBindings.Entry entry = FindPad(action, binding);

            return entry != null ? Name(entry) : "-";
        }

        /// <summary>A binding path's button name in the chosen style ("&lt;Gamepad&gt;/buttonSouth" is A,
        /// Cross or B); a control not on the list by its readable path, "-" for no path.</summary>
        public string ButtonName(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "-";

            int at = PadControlIndex(path);

            if (at >= 0)
            {
                string mark = s_padNames[(int)_input.Pad.ButtonStyle][at];

                return mark.StartsWith(PadNameIdPrefix) ? UWText.T(mark) : mark;
            }

            string name = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);

            return string.IsNullOrEmpty(name) ? path : name;
        }

        /// <summary>A binding path's picture in the chosen style, null for a control without one.</summary>
        public UnityEngine.Texture2D ButtonGlyph(string path)
        {
            return UWGlyphs.ForPath(path, _input.Pad.ButtonStyle);
        }

        /// <summary>The picture of a gamepad entry's button as it is bound now.</summary>
        public UnityEngine.Texture2D PadGlyph(string action, int binding)
        {
            return ButtonGlyph(PadPath(action, binding));
        }
    }
}
