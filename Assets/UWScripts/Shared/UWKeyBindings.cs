using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The keys and mouse buttons the player may change. A
    /// binding takes a keyboard key or a mouse button, either way round: the two world
    /// buttons may go onto keys, and a key may go onto a mouse button. Only the pointer movement is
    /// fixed. THE GAMEPAD has entries of its own (PadEntries): its binding of the same actions, a gamepad button
    /// each. THE STICKS are no buttons and so no entries: they can be SWAPPED as a whole (for left-handed players -
    /// UWUserSettings.GamepadSwapSticks, ApplyStickSwap).
    ///
    /// WHAT A CHANGED MOUSE BUTTON REACHES: everything in the world runs through these actions
    /// (UWItemDrag, UWModernBags). The interface panels - inventory slots, options panel, map,
    /// conversation - read the physical buttons directly and keep them.
    ///
    /// UWControls builds its action maps in code, so a binding is addressed by map, action and the
    /// index of the binding within the action - for a composite that is the index of its part
    /// (Up/Down/Left/Right). What the player changed is kept as a list of override paths in
    /// UWUserSettings and applied to every live UWControls.
    /// </summary>
    public sealed class UWKeyBindings
    {
        private readonly UWSceneObjects _scene;

        private readonly UWInput _input;

        public UWKeyBindings(UWSceneObjects scene, UWInput input)
        {
            _scene = scene;
            _input = input;
        }

        /// <summary>Which scheme a key belongs to, said after its name: "Turn left (classic)".</summary>
        public enum SchemeEnum
        {
            Both,
            Classic,
            Modern
        }

        /// <summary>One changeable key.</summary>
        public class Entry
        {
            public string Map;
            public string Action;
            public int Binding;

            /// <summary>The name's id in the text table: "keys." for the
            /// keyboard's, "pad.binding." for the gamepad's.</summary>
            public string LabelId;

            public SchemeEnum Scheme;

            /// <summary>Filled into the name where it has a {0} (the action bar's slots).</summary>
            public int Number;

            /// <summary>Filled into the name where it has a {0}, asked anew each time (the easy movement's
            /// modifier names the keys of the steps, which follow the walk keys - decision 18).</summary>
            public System.Func<UWBindingInfo, string> FillWith;

            /// <summary>One of the gamepad's (PadEntries): takes a gamepad button, named by the chosen
            /// style (UWBindingInfo.ButtonName).</summary>
            public bool Gamepad;

            /// <summary>Map, action and binding as it is stored - the first three fields of a line
            /// in the settings.</summary>
            public string Key => Map + "|" + Action + "|" + Binding;

            /// <summary>The key works only with Shift held (Shift+F2, the debug keys with Shift): it
            /// clashes only with another Shift key on the same key (Shift+F2 is not the same key as F2's talk).</summary>
            public bool WithShift;

            /// <summary>One of the debug keys (DebugEntries): greyed and silent while UWUserSettings.DebugKeys
            /// is off.</summary>
            public bool Debug;

            /// <summary>One of the command icons' keys: its built-in key is the running game's (UWCommandKeys).</summary>
            public UWAct? Command;
        }

        private static readonly Entry[] s_entries =
        {
            MakeEntry("Player", "Move", 1, "keys.walk_forward"),
            MakeEntry("Player", "Move", 2, "keys.walk_backward"),
            MakeEntry("Player", "Move", 3, "keys.left"),
            MakeEntry("Player", "Move", 4, "keys.right"),
            MakeEntry("Player", "Turn", 1, "keys.turn_left", SchemeEnum.Classic),
            MakeEntry("Player", "Turn", 2, "keys.turn_right", SchemeEnum.Classic),
            MakeEntry("Player", "ModernTurn", 1, "keys.turn_left", SchemeEnum.Modern),
            MakeEntry("Player", "ModernTurn", 2, "keys.turn_right", SchemeEnum.Modern),
            MakeEntry("Player", "Strafe", 1, "keys.strafe_left", SchemeEnum.Classic),
            MakeEntry("Player", "Strafe", 2, "keys.strafe_right", SchemeEnum.Classic),
            MakeEntry("Player", "Jump", 0, "keys.jump"),
            MakeEntry("Player", "Jump", 1, "keys.jump_second"),
            MakeEntry("Player", "WalkSlow", 0, "keys.walk_slowly", SchemeEnum.Modern),
            Filled(MakeEntry("Player", "EasyModifier", 0, "keys.easy_movement", SchemeEnum.Modern), names => names.EasyStepKeyNames(true)),
            MakeEntry("Player", "HoverHeight", 1, "keys.sink", SchemeEnum.Classic),
            MakeEntry("Player", "HoverHeight", 2, "keys.rise", SchemeEnum.Classic),
            MakeEntry("Player", "ModernHover", 1, "keys.sink", SchemeEnum.Modern),
            MakeEntry("Player", "ModernHover", 2, "keys.rise", SchemeEnum.Modern),
            MakeEntry("Player", "LookDown", 0, "keys.look_down", SchemeEnum.Classic),
            MakeEntry("Player", "LookReset", 0, "keys.look_straight", SchemeEnum.Classic),
            MakeEntry("Player", "LookUp", 0, "keys.look_up", SchemeEnum.Classic),
            MakeEntry("Player", "ToggleInventory", 0, "keys.character_panel", SchemeEnum.Modern),
            MakeEntry("Player", "ModernBags", 0, "keys.bags", SchemeEnum.Modern),
            MakeEntry("Player", "ModernLook", 0, "keys.look", SchemeEnum.Modern),
            MakeEntry("Player", "ModernRunes", 0, "keys.runes", SchemeEnum.Modern),
            MakeEntry("Player", "ModernCast", 0, "keys.cast", SchemeEnum.Modern),
            MakeEntry("Player", "ModernHideUi", 0, "keys.hide_ui", SchemeEnum.Modern),
            MakeEntry("Player", "ModernUse", 0, "keys.use", SchemeEnum.Modern),
            MakeEntry("Player", "ModernReady", 0, "keys.ready", SchemeEnum.Modern),
            MakeEntry("Player", "ModernSlot1", 0, "keys.slot", SchemeEnum.Modern, 1),
            MakeEntry("Player", "ModernSlot2", 0, "keys.slot", SchemeEnum.Modern, 2),
            MakeEntry("Player", "ModernSlot3", 0, "keys.slot", SchemeEnum.Modern, 3),
            MakeEntry("Player", "ModernSlot4", 0, "keys.slot", SchemeEnum.Modern, 4),
            MakeEntry("Player", "ModernSlot5", 0, "keys.slot", SchemeEnum.Modern, 5),
            MakeEntry("Player", "ModernSlot6", 0, "keys.slot", SchemeEnum.Modern, 6),
            MakeEntry("Player", "ModernSlot7", 0, "keys.slot", SchemeEnum.Modern, 7),
            MakeEntry("Player", "ModernSlot8", 0, "keys.slot", SchemeEnum.Modern, 8),
            MakeEntry("Player", "ModernSlot9", 0, "keys.slot", SchemeEnum.Modern, 9),
            MakeEntry("Player", "ModernSlot10", 0, "keys.slot", SchemeEnum.Modern, 10),
            Shift(MakeEntry("Player", "ToggleScheme", 0, "keys.switch_scheme")),
            MakeEntry("Player", "CursorDrag", 0, "keys.cursor_drag"),
            MakeEntry("Player", "Interact", 0, "keys.interact"),
            MakeEntry("Player", "ToggleMap", 0, "keys.map"),
            MakeEntry("Player", "ToggleFont", 0, "keys.font"),
            MakeEntry("Player", "ToggleHelp", 0, "keys.help"),
            Command(UWAct.KeyOptions, "keys.options", SchemeEnum.Both),
            Command(UWAct.KeyTalk, "keys.talk", SchemeEnum.Classic),
            Command(UWAct.KeyGet, "keys.get", SchemeEnum.Classic),
            Command(UWAct.KeyLook, "keys.look_mode", SchemeEnum.Classic),
            Command(UWAct.KeyFight, "keys.fight", SchemeEnum.Classic),
            Command(UWAct.KeyUse, "keys.use_mode", SchemeEnum.Classic),
            MakeEntry("Player", "KeyPanel", 0, "keys.panel", SchemeEnum.Classic),
            MakeEntry("Player", "KeyCast", 0, "keys.cast", SchemeEnum.Classic),
            MakeEntry("Player", "KeyTrack", 0, "keys.track"),
            MakeEntry("Player", "KeyCamp", 0, "keys.camp"),
            MakeEntry("Player", "QuickSave", 0, "keys.quick_save"),
            MakeEntry("Player", "QuickLoad", 0, "keys.quick_load")
        };

        /// <summary>
        /// THE DEBUG KEYS: bindable like every other key, in a section below the keys,
        /// off by default and greyed, a checkbox switches them on. The Debug map's actions, the ones with
        /// Shift by the binding part of their composite (index 2; Shift stays). Silent while
        /// UWUserSettings.DebugKeys is off (UWHotkeyGate.DebugKeysOff); switched on, one whose key an entry
        /// above uses is left empty (ClearClashingDebugKeys).
        /// </summary>
        private static readonly Entry[] s_debugEntries =
        {
            Debug("ToggleOverlay", 2, "keys.debug.display", true),
            Debug("DebugJump", 2, "keys.debug.jump", true),
            Debug("DebugSearch", 2, "keys.debug.spells", true),
            Debug("ToggleSpectator", 0, "keys.debug.noclip", false),
            Debug("NextLevel", 0, "keys.debug.deeper", false),
            Debug("PrevLevel", 0, "keys.debug.up", false),
            Debug("ToggleBrightness", 0, "keys.debug.bright", false),
            Debug("ForceCast", 2, "keys.debug.cast", true),
            Debug("DumpShaderGlobals", 2, "keys.debug.renderer", true)
        };

        /// <summary>The gamepad's (UWGamepad): the index is that of the gamepad binding in UWControls -
        /// for ModernHover the parts of its second composite.</summary>
        private static readonly Entry[] s_padEntries =
        {
            PadEntry("ModernUse", 1, "pad.binding.use"),
            PadEntry("ModernLook", 1, "pad.binding.look"),
            PadEntry("PadBack", 0, "pad.binding.back"),
            PadEntry("PadJump", 0, "pad.binding.jump"),
            PadEntry("ToggleInventory", 1, "pad.binding.character_panel"),
            PadEntry("ModernAttack", 1, "pad.binding.attack"),
            PadEntry("ModernReady", 1, "pad.binding.ready"),
            PadEntry("PadCast", 0, "pad.binding.cast"),
            PadEntry("PadSlotPrevious", 0, "pad.binding.slot_previous"),
            PadEntry("PadSlotNext", 0, "pad.binding.slot_next"),
            PadEntry("PadSlotUse", 0, "pad.binding.slot_use"),
            PadEntry("ToggleMap", 1, "pad.binding.map"),
            PadEntry("ModernHover", 4, "pad.binding.sink"),
            PadEntry("ModernHover", 5, "pad.binding.rise"),
            PadEntry("Menu", 1, "pad.binding.menu"),
            PadEntry("ModernHideUi", 1, "pad.binding.hide_ui"),
            PadEntry("ToggleHelp", 1, "pad.binding.help"),
            PadEntry("PadPointer", 0, "pad.binding.pointer"),
            PadEntry("PadClick", 0, "pad.binding.click"),
            PadEntry("PadClick", 1, "pad.binding.click_second"),
            PadEntry("PadContext", 0, "pad.binding.context"),
            PadEntry("PadContext", 1, "pad.binding.context_second"),
            PadEntry("QuickSave", 1, "pad.binding.quick_save"),
            PadEntry("QuickLoad", 1, "pad.binding.quick_load")
        };

        private static Entry MakeEntry(string map, string action, int binding, string labelId,
            SchemeEnum scheme = SchemeEnum.Both, int number = 0)
        {
            return new Entry { Map = map, Action = action, Binding = binding, LabelId = labelId, Scheme = scheme, Number = number };
        }

        private static Entry Command(UWAct act, string labelId, SchemeEnum scheme)
        {
            Entry entry = MakeEntry("Player", UWActionTable.NameOf(act), 0, labelId, scheme);

            entry.Command = act;

            return entry;
        }

        private static Entry Shift(Entry entry)
        {
            entry.WithShift = true;

            return entry;
        }

        private static Entry Debug(string action, int binding, string labelId, bool shift)
        {
            return new Entry { Map = "Debug", Action = action, Binding = binding, LabelId = labelId, WithShift = shift, Debug = true };
        }

        private static Entry Filled(Entry entry, System.Func<UWBindingInfo, string> fillWith)
        {
            entry.FillWith = fillWith;

            return entry;
        }

        private static Entry PadEntry(string action, int binding, string labelId)
        {
            return new Entry { Map = "Player", Action = action, Binding = binding, LabelId = labelId, Gamepad = true };
        }

        /// <summary>The keyboard and mouse entries.</summary>
        public static IReadOnlyList<Entry> Entries => s_entries;

        /// <summary>The gamepad's entries.</summary>
        public static IReadOnlyList<Entry> PadEntries => s_padEntries;

        /// <summary>The debug keys' entries (the Controls window's last section).</summary>
        public static IReadOnlyList<Entry> DebugEntries => s_debugEntries;

        // Which key an entry has in force and what it is called: UWBindingInfo.Path and Name.

        private const string LeftStickPress = "<Gamepad>/leftStickPress";

        private const string RightStickPress = "<Gamepad>/rightStickPress";

        /// <summary>The key or button an entry has while the player has not changed it: path, the one UWControls binds - but a
        /// command's is the running game's in the scheme in force (UWCommandKeys), and a gamepad stick's press follows the
        /// stick swap.</summary>
        internal string BuiltInPath(Entry entry, string path)
        {
            if (entry.Command.HasValue)
                return "<Keyboard>/f" + _scene.Installation.Game.CommandKeys.KeyOf(entry.Command.Value, _scene.IsModernScheme);

            return entry.Gamepad ? SwappedPress(path) : path;
        }

        /// <summary>With the sticks swapped, a stick's press goes with its stick - for the buttons the
        /// player has not changed.</summary>
        private string SwappedPress(string path)
        {
            if (!_scene.Settings.GamepadSwapSticks)
                return path;

            if (path == LeftStickPress)
                return RightStickPress;

            if (path == RightStickPress)
                return LeftStickPress;

            return path;
        }

        /// <summary>Which other entry already uses this key, or null: on the gamepad the same button; on
        /// the keyboard the same key with Shift alike (WithShift), the debug keys counted while they are
        /// switched on.</summary>
        public Entry FindConflict(Entry entry, string path)
        {
            foreach (Entry other in entry.Gamepad ? (IEnumerable<Entry>)s_padEntries : KeyboardEntries(_scene.Settings.DebugKeys))
            {
                if (other == entry || (!entry.Gamepad && other.WithShift != entry.WithShift))
                    continue;

                if (SamePath(_input.Names.Path(other), path))
                    return other;
            }

            return null;
        }

        private static bool SamePath(string one, string other)
        {
            return !string.IsNullOrEmpty(one) && string.Equals(one, other, System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The keyboard's entries, the debug keys after them when debug.</summary>
        private static IEnumerable<Entry> KeyboardEntries(bool debug)
        {
            foreach (Entry entry in s_entries)
                yield return entry;

            if (!debug)
                yield break;

            foreach (Entry entry in s_debugEntries)
                yield return entry;
        }

        /// <summary>
        /// THE DEBUG KEYS SWITCHED ON: a debug key whose key in force an entry above
        /// uses, with Shift alike, is left empty - its line holds no path, so it has no binding and shows
        /// "-" until the player gives it one. The names of those emptied wait for the Controls window's
        /// notice (TakeClearedNotice). Called by the setting's change (UWUserSettings).
        /// </summary>
        public void ClearClashingDebugKeys()
        {
            List<string> cleared = new List<string>();

            foreach (Entry debug in s_debugEntries)
            {
                string path = _input.Names.Path(debug);

                foreach (Entry entry in s_entries)
                {
                    if (entry.WithShift != debug.WithShift || !SamePath(_input.Names.Path(entry), path))
                        continue;

                    string prefix = debug.Key + "|";

                    _scene.Settings.KeyBindings.RemoveAll(line => line != null && line.StartsWith(prefix));
                    _scene.Settings.KeyBindings.Add(prefix);
                    cleared.Add(_input.Names.Label(debug));
                    break;
                }
            }

            if (cleared.Count == 0)
                return;

            _clearedNotice = string.Join(", ", cleared);

            _scene.Settings.Save();
            _input.ApplyKeyBindings();
        }

        /// <summary>A setting the keys hang on was changed (UWUserSettingsPort).</summary>
        public void Follow(UWSettingDef setting)
        {
            if (setting != UWUserSettingsTable.DebugKeys)
                _input.ApplyKeyBindings();
            else if (_scene.Settings.DebugKeys)
                // Switched on, a debug key on a key the other entries use is emptied.
                ClearClashingDebugKeys();
        }

        private string _clearedNotice;

        /// <summary>The names of the debug keys the last switching on left empty, once; null for none.</summary>
        public string TakeClearedNotice()
        {
            string notice = _clearedNotice;

            _clearedNotice = null;

            return notice;
        }

        /// <summary>
        /// THE PLAYER'S KEY FOR AN ENTRY. A keyboard entry given its built-in key is unchanged again and keeps no line: a line
        /// counts in both games, and a command's built-in key is each game's own (UWCommandKeys). A gamepad button keeps its
        /// line, which holds it where it is when the sticks are swapped.
        /// </summary>
        public void Set(Entry entry, string path)
        {
            List<string> lines = _scene.Settings.KeyBindings;
            string prefix = entry.Key + "|";

            lines.RemoveAll(line => line != null && line.StartsWith(prefix));

            if (entry.Gamepad || !SamePath(_input.Names.Path(entry), path))
                lines.Add(prefix + path);

            _scene.Settings.Save();

            _input.ApplyKeyBindings();
            _input.Mouse.Forget();
        }

        /// <summary>
        /// AN ENTRY LEFT EMPTY (a right-click on the key's button in the Controls
        /// window): its line holds no path, so it has no binding and shows "-", as the debug keys left
        /// empty (ClearClashingDebugKeys). An entry whose built-in key is none already (the modern turn
        /// keys) loses its line instead, so it does not count as changed.
        /// </summary>
        public void Clear(Entry entry)
        {
            List<string> lines = _scene.Settings.KeyBindings;
            string prefix = entry.Key + "|";

            lines.RemoveAll(line => line != null && line.StartsWith(prefix));

            if (!string.IsNullOrEmpty(_input.Names.Path(entry)))
                lines.Add(prefix);

            _scene.Settings.Save();

            _input.ApplyKeyBindings();
            _input.Mouse.Forget();
        }

        /// <summary>The keyboard and mouse back to the built-in keys, the debug keys with them - the
        /// gamepad's stay.</summary>
        public void ResetAll()
        {
            Reset(KeyboardEntries(true));
        }

        /// <summary>The gamepad back to the built-in buttons - the keys stay.</summary>
        public void ResetGamepad()
        {
            Reset(s_padEntries);
        }

        private void Reset(IEnumerable<Entry> entries)
        {
            foreach (Entry entry in entries)
            {
                string prefix = entry.Key + "|";

                _scene.Settings.KeyBindings.RemoveAll(line => line != null && line.StartsWith(prefix));
            }

            _scene.Settings.Save();

            _input.ApplyKeyBindings();
            _input.Mouse.Forget();
        }

        public bool HasChanges => HasChangesIn(KeyboardEntries(true));

        public bool HasGamepadChanges => HasChangesIn(s_padEntries);

        private bool HasChangesIn(IEnumerable<Entry> entries)
        {
            foreach (Entry entry in entries)
            {
                if (FindOverride(entry.Key) != null)
                    return true;
            }

            return false;
        }

        /// <summary>Puts the player's keys onto the maps of one UWControls. Called when it is built
        /// and after every change.</summary>
        public void ApplyTo(UWControls controls)
        {
            if (controls == null)
                return;

            foreach (Entry entry in AllEntries())
            {
                InputAction action = FindAction(controls, entry);

                if (action == null || entry.Binding >= action.bindings.Count)
                    continue;

                string customPath = FindOverride(entry.Key);

                // An action has to be disabled while its bindings change.
                bool wasEnabled = action.enabled;

                if (wasEnabled)
                    action.Disable();

                // AN EMPTY PATH IS NOT "DEFAULT" BUT "NO BINDING": applying "" to every unchanged entry
                // would switch the whole control off, and "Back to default" would leave nothing working at all.
                // Without an override the override has to be REMOVED.
                // An unchanged entry may have another built-in key than the one bound (BuiltInPath).
                string builtIn = action.bindings[entry.Binding].path;

                if (customPath == null && BuiltInPath(entry, builtIn) != builtIn)
                    customPath = BuiltInPath(entry, builtIn);

                if (customPath == null)
                    action.RemoveBindingOverride(entry.Binding);
                else
                    action.ApplyBindingOverride(entry.Binding, customPath);

                if (wasEnabled)
                    action.Enable();
            }

            ApplyEasySteps(controls, _scene.IsModernScheme);
            ApplyStickSwap(controls);
        }

        /// <summary>
        /// THE KEYS THAT HANG ON THE GAME AND THE SCHEME: the commands' (UWCommandKeys) and the easy steps'. Called when the
        /// start has chosen its game (UWSceneStart) and when the scheme changes (UWControlScheme.Apply).
        /// </summary>
        public void ApplySchemeKeys(UWControls controls, bool modern)
        {
            foreach (Entry entry in s_entries)
            {
                InputAction action = entry.Command.HasValue ? FindAction(controls, entry) : null;

                if (action == null)
                    continue;

                string path = _input.Names.Path(entry);

                PutOverride(action, entry.Binding, path != action.bindings[entry.Binding].path ? path : null);
            }

            ApplyEasySteps(controls, modern);
        }

        /// <summary>A binding's override, null for none. Changed only when it differs from what it holds - a change has to
        /// switch the action off and on, which drops a press already held.</summary>
        private static void PutOverride(InputAction action, int binding, string customPath)
        {
            if (action.bindings[binding].overridePath == customPath)
                return;

            bool wasEnabled = action.enabled;

            if (wasEnabled)
                action.Disable();

            if (customPath == null)
                action.RemoveBindingOverride(binding);
            else
                action.ApplyBindingOverride(binding, customPath);

            if (wasEnabled)
                action.Enable();
        }

        /// <summary>
        /// THE EASY STEPS FOLLOW THE WALK AND TURN KEYS (UWEasyMovement.FollowedKeys): each step's action (EasyForward,
        /// EasyBack, EasyTurnLeft, EasyTurnRight) gets the key in force of the walk or turn binding it belongs to in the scheme
        /// modern, as an override of its one binding - none where that key is its built-in one, so with
        /// the built-in keys nothing changes. Shift (classic) or EasyModifier (modern) is still asked for
        /// in UWPlayerInput. EasyWalkForward (X) keeps its own key.
        ///
        /// The steps have no entries of their own, so a line for them in an old settings.json
        /// ("Player|EasyForward|0|...") is not applied: it stays in the file as it
        /// is and does nothing. An override that is there already stays (PutOverride). Called with
        /// the bindings (ApplyTo) and with the scheme's keys (ApplySchemeKeys).
        /// </summary>
        public void ApplyEasySteps(UWControls controls, bool modern)
        {
            if (controls == null)
                return;

            foreach (UWEasyMovement.FollowedKey followed in UWEasyMovement.FollowedKeys)
            {
                InputAction action = controls.FindAction("Player", followed.EasyAction);

                if (action == null || action.bindings.Count == 0)
                    continue;

                string path = _input.Names.EasyStepPath(followed, modern);

                PutOverride(action, 0, path != null && path != action.bindings[0].path ? path : null);
            }
        }

        private const string LeftStick = "<Gamepad>/leftStick";

        private const string RightStick = "<Gamepad>/rightStick";

        /// <summary>
        /// The sticks swapped or back: Move's stick binding and LookStick's trade their paths. Every
        /// reader follows the actions - the modern walk and look, the classic turn, strafe and tilt
        /// (UWPlayerInput.ClassicTurn, UWPlayerLook) -, so nothing else needs to know.
        /// </summary>
        private void ApplyStickSwap(UWControls controls)
        {
            bool swap = _scene.Settings.GamepadSwapSticks;

            // THE DEADZONE GOES WITH THE PHYSICAL STICK, swapped or not - the drift sits in the stick.
            // The sticks' own deadzone is off for it (UWGamepad).
            OverrideStick(controls.FindAction("Player", "Move"), LeftStick, swap ? RightStick : null,
                swap ? _scene.Settings.RightStickDeadzone : _scene.Settings.LeftStickDeadzone);
            OverrideStick(controls.FindAction("Player", "LookStick"), RightStick, swap ? LeftStick : null,
                swap ? _scene.Settings.LeftStickDeadzone : _scene.Settings.RightStickDeadzone);
        }

        /// <summary>The upper end of the sticks' deflection as the Input System has it.</summary>
        private const float StickDeadzoneMax = 0.925f;

        /// <summary>The binding with the built-in path gets the other stick (or keeps its own) and the
        /// stick's deadzone. Written in the invariant culture - a German one would write a comma.</summary>
        private static void OverrideStick(InputAction action, string builtIn, string customPath, float deadzone)
        {
            string processors = "stickDeadzone(min="
                + Mathf.Max(0.0001f, deadzone).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
                + ",max=" + StickDeadzoneMax.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")";

            if (action == null)
                return;

            for (int at = 0; at < action.bindings.Count; at++)
            {
                if (action.bindings[at].path != builtIn)
                    continue;

                bool wasEnabled = action.enabled;

                if (wasEnabled)
                    action.Disable();

                action.ApplyBindingOverride(at, new InputBinding { overridePath = customPath, overrideProcessors = processors });

                if (wasEnabled)
                    action.Enable();

                return;
            }
        }

        private static IEnumerable<Entry> AllEntries()
        {
            foreach (Entry entry in s_entries)
                yield return entry;

            foreach (Entry entry in s_debugEntries)
                yield return entry;

            foreach (Entry entry in s_padEntries)
                yield return entry;
        }

        private static InputAction FindAction(UWControls controls, Entry entry)
        {
            return controls == null ? null : controls.FindAction(entry.Map, entry.Action);
        }

        /// <summary>The player's own path for a stored key ("Map|Action|Binding"), or null.</summary>
        internal string FindOverride(string key)
        {
            string prefix = key + "|";

            foreach (string line in _scene.Settings.KeyBindings)
            {
                if (line != null && line.StartsWith(prefix))
                    return line.Substring(prefix.Length);
            }

            return null;
        }

        /// <summary>
        /// Waits for the next key or mouse button and hands its path over. Escape cancels, and so does a button of the
        /// gamepad, whose pointer clicks nothing during the wait: without a keyboard at hand nothing else would end it.
        /// The sticks and the pointer itself do not count.
        ///
        /// A mouse button in the first quarter second does not count: that is still the click that
        /// started the listening.
        /// </summary>
        public void Listen(System.Action<string> done)
        {
            ListenFrom(Time.unscaledTime, HoldKeysUntil(done));
        }

        /// <summary>
        /// THE WAIT HOLDS THE KEYS: while the Controls window waits for a key or a button, and in the frame the wait
        /// ended, the press is the wait's - otherwise the Escape that cancels it would close the modern game menu with
        /// the window, and the key that became the binding would fire its old hotkey. The input layers (UWInputLayer.
        /// Rebind) and every hotkey site (UWHotkeyPort, the Rebinding gate) ask this. The wait reads
        /// its press in the input update, before any Update of the same frame.
        /// </summary>
        public bool HoldsKeys => _listening || _listenEndedFrame == Time.frameCount;

        /// <summary>The wait ended in this frame: the press that ended it clicks nothing in the window (UWKitRows), or the left
        /// button just bound would press the row under the pointer and start the wait again.</summary>
        public bool WaitJustEnded => !_listening && _listenEndedFrame == Time.frameCount;

        private bool _listening;

        private int _listenEndedFrame = -1;

        /// <summary>Marks the wait begun, and ended when done is called.</summary>
        private System.Action<string> HoldKeysUntil(System.Action<string> done)
        {
            _listening = true;

            return path =>
            {
                _listening = false;
                _listenEndedFrame = Time.frameCount;
                done(path);
            };
        }

        /// <summary>
        /// Waits for the next gamepad button and hands its path over ("&lt;Gamepad&gt;/buttonSouth",
        /// "&lt;Gamepad&gt;/dpad/up"). Escape on the keyboard cancels; the sticks' directions do not
        /// count (the sticks are fixed), nor do keys and mouse buttons.
        /// </summary>
        public void ListenGamepad(System.Action<string> done)
        {
            AwaitGamepadButton(HoldKeysUntil(done));
        }

        private static void AwaitGamepadButton(System.Action<string> done)
        {
            InputSystem.onAnyButtonPress.CallOnce(control =>
            {
                if (control.device is Keyboard && control.name == "escape")
                {
                    done(null);
                    return;
                }

                if (control.device is Gamepad && !(control.parent is UnityEngine.InputSystem.Controls.StickControl))
                {
                    done("<Gamepad>" + control.path.Substring(control.device.path.Length));
                    return;
                }

                AwaitGamepadButton(done);
            });
        }

        private static void ListenFrom(float since, System.Action<string> done)
        {
            InputSystem.onAnyButtonPress.CallOnce(control =>
            {
                if (control.device is Keyboard)
                {
                    if (control.name == "escape")
                        done(null);
                    else
                        done("<Keyboard>/" + control.name);

                    return;
                }

                if (control.device is Mouse && Time.unscaledTime - since > 0.25f)
                {
                    done("<Mouse>/" + control.name);

                    return;
                }

                if (control.device is Gamepad && !(control.parent is UnityEngine.InputSystem.Controls.StickControl))
                {
                    done(null);

                    return;
                }

                ListenFrom(since, done);
            });
        }
    }
}
