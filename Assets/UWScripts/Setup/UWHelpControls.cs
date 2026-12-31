using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE HELP'S CONTROLS TAB: what the keys and the mouse do, for the scheme in force.
    ///
    ///   - THE MODERN SCHEME in sections - the pointer, moving, acting, combat, magic, the bags and
    ///     the character, the conversation, the map and the rest - each a list of keys and what they
    ///     do. Written from the code as it stands; change it with the scheme.
    ///   - THE CLASSIC SCHEME as the original's mouse in a few lines and the changeable keys with
    ///     their labels (UWKeyBindings).
    ///
    /// The names of changeable keys come from the bindings in force (UWBindingInfo), so a key the player
    /// moved shows where it is now; the fixed ones are written out.
    ///
    /// THE TEXTS come from the text table (UWText, "help.controls.");
    /// single key caps ("W", "F9", "1 ... 0") stay as they are.
    /// </summary>
    public sealed class UWHelpControls
    {
        private readonly UWInput _input;

        public UWHelpControls(UWInput input)
        {
            _input = input;
        }

        /// <summary>One line: the keys, and what they do.</summary>
        public struct Row
        {
            public string Keys;

            public string Text;

            /// <summary>Gamepad glyphs shown in the keys' column instead of Keys (UWGlyphs); Keys is
            /// what stands there if they are missing.</summary>
            public Texture2D[] Glyphs;
        }

        /// <summary>A heading with its lines; Intro is a dim line under the heading, or null.</summary>
        public class Section
        {
            public string Title;

            public string Intro;

            public readonly List<Row> Rows = new List<Row>();

            public Section Add(string keys, string text)
            {
                Rows.Add(new Row { Keys = keys, Text = text });
                return this;
            }

            /// <summary>A row of gamepad glyphs; a missing one leaves the row to its text name.</summary>
            public Section AddPad(string fallback, string text, params Texture2D[] glyphs)
            {
                bool all = glyphs != null && glyphs.Length > 0 && System.Array.TrueForAll(glyphs, glyph => glyph != null);

                Rows.Add(new Row { Keys = fallback, Text = text, Glyphs = all ? glyphs : null });
                return this;
            }
        }

        /// <summary>The sections for the scheme in force - the gamepad's with them, first when the pad
        /// was used last (UWGamepad.IsActive), last otherwise; only with a pad connected.</summary>
        public List<Section> Build(bool modern)
        {
            List<Section> sections = modern ? Modern() : Classic();

            if (!_input.HasPad)
                return sections;

            List<Section> pad = modern ? ModernPad() : ClassicPad();

            if (_input.Pad.IsActive)
            {
                pad.AddRange(sections);
                return pad;
            }

            sections.AddRange(pad);
            return sections;
        }

        /// <summary>The glyph of a gamepad entry's binding as it is now (UWBindingInfo.PadGlyph).</summary>
        private Texture2D Pad(string action, int binding)
        {
            return _input.Names.PadGlyph(action, binding);
        }

        /// <summary>The name of a gamepad entry's button, for a row whose glyph is missing.</summary>
        private string PadName(string action, int binding)
        {
            return _input.Names.PadName(action, binding);
        }

        private string WalkStickName => _input.Pad.SwapsSticks ? UWText.T("help.controls.key.right_stick") : UWText.T("help.controls.key.left_stick");

        private string LookStickName => _input.Pad.SwapsSticks ? UWText.T("help.controls.key.left_stick") : UWText.T("help.controls.key.right_stick");

        private Texture2D WalkStick => UWGlyphs.Tiles(_input.Pad.SwapsSticks ? UWGlyphs.RightStickTile : UWGlyphs.LeftStickTile);

        private Texture2D LookStick => UWGlyphs.Tiles(_input.Pad.SwapsSticks ? UWGlyphs.LeftStickTile : UWGlyphs.RightStickTile);

        /// <summary>THE GAMEPAD IN THE MODERN SCHEME (stage 3 of the gamepad): the
        /// glyphs of the bindings in force, in the chosen button style.</summary>
        private List<Section> ModernPad()
        {
            List<Section> sections = new List<Section>();

            sections.Add(new Section
            {
                Title = UWText.T("help.controls.pad.title"),
                Intro = UWText.T("help.controls.pad.intro")
            }
                .AddPad(WalkStickName, UWText.T("help.controls.pad.walk"), WalkStick)
                .AddPad(LookStickName, UWText.T("help.controls.pad.look_around"), LookStick)
                .AddPad(PadName("ModernUse", 1), UWText.T("help.controls.pad.use"), Pad("ModernUse", 1))
                .AddPad(PadName("ModernLook", 1), UWText.T("help.controls.pad.look"), Pad("ModernLook", 1))
                .AddPad(PadName("PadJump", 0), UWText.T("help.controls.pad.jump"), Pad("PadJump", 0))
                .AddPad(PadName("PadBack", 0), UWText.T("help.controls.pad.back"), Pad("PadBack", 0))
                .AddPad(PadName("ModernAttack", 1), UWText.T("help.controls.pad.attack"), Pad("ModernAttack", 1))
                .AddPad(PadName("ModernReady", 1), UWText.T("help.controls.pad.ready"), Pad("ModernReady", 1))
                .AddPad(PadName("PadCast", 0), UWText.T("help.controls.pad.cast"), Pad("PadCast", 0))
                .AddPad(PadName("PadSlotPrevious", 0) + " " + PadName("PadSlotNext", 0), UWText.T("help.controls.pad.slot_pick"),
                    Pad("PadSlotPrevious", 0), Pad("PadSlotNext", 0))
                .AddPad(PadName("PadSlotUse", 0), UWText.T("help.controls.pad.slot_use"), Pad("PadSlotUse", 0))
                .AddPad(PadName("ToggleInventory", 1), UWText.T("help.controls.pad.character_panel"), Pad("ToggleInventory", 1))
                .AddPad(PadName("ModernHover", 4) + " " + PadName("ModernHover", 5), UWText.T("help.controls.pad.sink_rise"),
                    Pad("ModernHover", 4), Pad("ModernHover", 5))
                .AddPad(PadName("ToggleMap", 1), UWText.T("help.controls.pad.map"), Pad("ToggleMap", 1))
                .AddPad(PadName("Menu", 1), UWText.T("help.controls.pad.menu"), Pad("Menu", 1))
                .AddPad(PadName("PadPointer", 0), UWText.T("help.controls.pad.pointer"), Pad("PadPointer", 0)));

            sections.Add(new Section
            {
                Title = UWText.T("help.controls.pad_pointer.title"),
                Intro = UWText.T("help.controls.pad_pointer.intro")
            }
                .AddPad(LookStickName, UWText.T("help.controls.pad_pointer.move"), LookStick)
                .AddPad(PadName("PadClick", 0) + " " + PadName("PadClick", 1), UWText.T("help.controls.pad_pointer.click"),
                    Pad("PadClick", 0), Pad("PadClick", 1))
                .AddPad(PadName("PadContext", 0) + " " + PadName("PadContext", 1), UWText.T("help.controls.pad.right_button"),
                    Pad("PadContext", 0), Pad("PadContext", 1))
                .AddPad(WalkStickName, UWText.T("help.controls.pad_pointer.scroll"), WalkStick)
                .AddPad(UWText.T("help.controls.key.dpad"), UWText.T("help.controls.pad_pointer.dpad"), UWGlyphs.Tiles(UWGlyphs.DpadVerticalTile)));

            return sections;
        }

        /// <summary>The gamepad in the classic scheme: the sticks drive, the buttons are the mouse's.</summary>
        private List<Section> ClassicPad()
        {
            List<Section> sections = new List<Section>();

            sections.Add(new Section
            {
                Title = UWText.T("help.controls.pad.title"),
                Intro = UWText.T("help.controls.classic_pad.intro")
            }
                .AddPad(WalkStickName, UWText.T("help.controls.classic_pad.walk"), WalkStick)
                .AddPad(LookStickName, UWText.T("help.controls.classic_pad.turn"), LookStick)
                .AddPad(PadName("PadClick", 0) + " " + PadName("PadClick", 1), UWText.T("help.controls.classic_pad.left_button"),
                    Pad("PadClick", 0), Pad("PadClick", 1))
                .AddPad(PadName("PadContext", 0) + " " + PadName("PadContext", 1), UWText.T("help.controls.pad.right_button"),
                    Pad("PadContext", 0), Pad("PadContext", 1))
                .AddPad(PadName("PadJump", 0), UWText.T("help.controls.pad.jump"), Pad("PadJump", 0))
                .AddPad(PadName("ToggleMap", 1), UWText.T("help.controls.pad.map"), Pad("ToggleMap", 1))
                .AddPad(PadName("PadPointer", 0), UWText.T("help.controls.classic_pad.pointer"), Pad("PadPointer", 0))
                .AddPad(WalkStickName, UWText.T("help.controls.classic_pad.scroll"), WalkStick));

            return sections;
        }

        /// <summary>The key of a changeable binding as it is now, or the fallback.</summary>
        private string Key(string action, int binding, string fallback)
        {
            return _input.Names.KeyName(action, binding, fallback);
        }

        private List<Section> Modern()
        {
            string left = Key("CursorDrag", 0, UWText.T("help.controls.key.left_button"));
            string right = Key("Interact", 0, UWText.T("help.controls.key.right_button"));
            string move = Key("Move", 1, "W") + " " + Key("Move", 3, "A") + " " + Key("Move", 2, "S") + " " + Key("Move", 4, "D");
            string look = Key("ModernLook", 0, "Q");
            string bags = Key("ModernBags", 0, "B");
            string panel = Key("ToggleInventory", 0, "C");
            string runes = Key("ModernRunes", 0, "Z");
            string cast = Key("ModernCast", 0, "G");
            string turnKeys = Key("ModernTurn", 1, "-") + " / " + Key("ModernTurn", 2, "-");
            string map = Key("ToggleMap", 0, "M");
            string help = Key("ToggleHelp", 0, "Tab");
            string track = Key("KeyTrack", 0, "F9");
            string camp = Key("KeyCamp", 0, "F10");
            string options = Key("KeyOptions", 0, "F1");
            string scheme = Key("ToggleScheme", 0, "F2");
            string walkSlow = Key("WalkSlow", 0, UWText.T("help.controls.key.left_shift"));
            string use = Key("ModernUse", 0, "E");

            List<Section> sections = new List<Section>();

            sections.Add(new Section
            {
                Title = UWText.T("help.controls.modern.pointer.title"),
                Intro = UWText.T("help.controls.modern.pointer.intro")
            }
                .Add(right, UWText.T("help.controls.modern.pointer.right"))
                .Add(UWText.T("help.controls.modern.pointer.locked"), UWText.F("help.controls.modern.pointer.locked_text", use, look))
                .Add(UWText.T("help.controls.modern.pointer.free"), UWText.F("help.controls.modern.pointer.free_text", use, look)));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.moving.title") }
                .Add(move, UWText.T("help.controls.modern.moving.walk"))
                .Add(walkSlow, UWText.T("help.controls.modern.moving.walk_slow"))
                .Add(Key("EasyModifier", 0, UWText.T("help.controls.key.left_alt")) + " + " + _input.Names.EasyStepKeyNames(true) + " / X",
                    UWText.T("help.controls.modern.moving.easy"))
                .Add(UWText.T("help.controls.key.mouse"), UWText.T("help.controls.modern.moving.mouse"))
                .Add(turnKeys, UWText.T("help.controls.modern.moving.turn_keys"))
                .Add(Key("Jump", 0, UWText.T("help.controls.key.space")), UWText.T("help.controls.modern.moving.jump"))
                .Add(Key("ModernHover", 2, UWText.T("help.controls.key.space")) + " / " + Key("ModernHover", 1, UWText.T("help.controls.key.left_ctrl")),
                    UWText.T("help.controls.modern.moving.hover")));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.acting.title") }
                .Add(UWText.F("help.controls.modern.acting.tap", use), UWText.T("help.controls.modern.acting.tap_text"))
                .Add(UWText.F("help.controls.modern.acting.hold", use), UWText.T("help.controls.modern.acting.hold_text"))
                .Add(look, UWText.T("help.controls.modern.acting.look"))
                .Add(UWText.F("help.controls.modern.acting.free_pointer", left), UWText.T("help.controls.modern.acting.free_pointer_text")));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.combat.title") }
                .Add(Key("ModernReady", 0, "R"), UWText.T("help.controls.modern.combat.ready"))
                .Add(UWText.F("help.controls.modern.combat.held", left), UWText.T("help.controls.modern.combat.held_text"))
                .Add(UWText.T("help.controls.modern.combat.strike"), UWText.T("help.controls.modern.combat.strike_text"))
                .Add(UWText.T("help.controls.modern.combat.bow"), UWText.T("help.controls.modern.combat.bow_text"))
                .Add(UWText.T("help.controls.key.escape"), UWText.T("help.controls.modern.combat.log")));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.magic.title") }
                .Add(runes, UWText.T("help.controls.modern.magic.runes"))
                .Add(cast, UWText.T("help.controls.modern.magic.cast"))
                .Add(UWText.T("help.controls.modern.magic.runes_tab"), UWText.T("help.controls.modern.magic.runes_tab_text"))
                .Add(UWText.T("help.controls.modern.magic.spells_tab"), UWText.T("help.controls.modern.magic.spells_tab_text"))
                .Add(UWText.T("help.controls.modern.magic.targets"), UWText.T("help.controls.modern.magic.targets_text"))
                .Add(UWText.T("help.controls.modern.magic.active"), UWText.T("help.controls.modern.magic.active_text")));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.bags.title") }
                .Add(bags, UWText.T("help.controls.modern.bags.bags"))
                .Add(panel, UWText.T("help.controls.modern.bags.panel"))
                .Add(left, UWText.T("help.controls.modern.bags.left"))
                .Add(UWText.F("help.controls.key.shift_plus", left), UWText.T("help.controls.modern.bags.split"))
                .Add(right, UWText.T("help.controls.modern.bags.right"))
                .Add(UWText.T("help.controls.modern.bags.head"), UWText.T("help.controls.modern.bags.head_text"))
                .Add("1 ... 0", UWText.T("help.controls.modern.bags.action_bar"))
                .Add(UWText.T("help.controls.modern.bags.sleep_track"), UWText.F("help.controls.modern.bags.sleep_track_text", camp, track)));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.conversation.title") }
                .Add("1 ... 9", UWText.T("help.controls.modern.conversation.answer"))
                .Add(UWText.T("help.controls.modern.conversation.trading"), UWText.T("help.controls.modern.conversation.trading_text")));

            sections.Add(new Section { Title = UWText.T("help.controls.modern.rest.title") }
                .Add(map, UWText.T("help.controls.modern.rest.map"))
                .Add(help, UWText.T("help.controls.modern.rest.help"))
                .Add(UWText.T("help.controls.key.escape"), UWText.F("help.controls.modern.rest.escape", options))
                .Add(UWText.T("help.controls.modern.rest.save_keys"), UWText.T("help.controls.modern.rest.save"))
                .Add(UWText.F("help.controls.key.shift_plus", scheme), UWText.T("help.controls.modern.rest.scheme"))
                .Add(Key("ModernHideUi", 0, "H"), UWText.T("help.controls.modern.rest.hide_ui")));

            return sections;
        }

        private List<Section> Classic()
        {
            List<Section> sections = new List<Section>();

            sections.Add(new Section
            {
                Title = UWText.T("help.controls.classic.mouse.title"),
                Intro = UWText.T("help.controls.classic.mouse.intro")
            }
                .Add(Key("CursorDrag", 0, UWText.T("help.controls.key.left_button")), UWText.T("help.controls.classic.mouse.left"))
                .Add(Key("Interact", 0, UWText.T("help.controls.key.right_button")), UWText.T("help.controls.classic.mouse.right"))
                .Add(UWText.F("help.controls.key.shift_plus", Key("ToggleScheme", 0, "F2")), UWText.T("help.controls.classic.mouse.scheme")));

            Section keys = new Section { Title = UWText.T("help.controls.classic.keys.title"), Intro = UWText.T("help.controls.classic.keys.intro") };

            // The modern scheme's keys are left out, the classic ones named without "(classic)"
            // (told by the entry's scheme).
            foreach (UWKeyBindings.Entry entry in UWKeyBindings.Entries)
            {
                if (entry.Scheme == UWKeyBindings.SchemeEnum.Modern)
                    continue;

                keys.Add(_input.Names.Name(entry), _input.Names.PlainLabel(entry));
            }

            sections.Add(keys);

            return sections;
        }
    }
}
