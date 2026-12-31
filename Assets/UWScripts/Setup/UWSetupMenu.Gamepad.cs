using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.InputSystem;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE CONTROLS DIALOG'S GAMEPAD TAB: the button names (Xbox, PlayStation, Nintendo - chosen, never detected,
    /// UWBindingInfo.ButtonName), the right stick's look speed and the gamepad's functions, each on a
    /// button of the player's choice (UWKeyBindings.PadEntries). The sticks are no buttons: they can
    /// be swapped, and the look reversed up and down (wanted above all by left-handed players).
    /// </summary>
    public partial class UWSetupMenu
    {
        /// <summary>The Controls dialog shows the gamepad's tab.</summary>
        private bool _controlsGamepadTab;

        private Vector2 _gamepadScroll;

        /// <summary>A choice row of the wide dialogs (the button names here, the palette presets): the
        /// label 220 wide, the choices from 230 over the row less 230.</summary>
        private static readonly UWChoiceColumns s_wideChoiceColumns = new UWChoiceColumns(0f, 220f, 230f, 230f);

        /// <summary>A deadzone row: the label 220 wide, the slider from 230 over the row less 470, the
        /// arrows 230 and the value with the stick's deflection 165 from the right edge.</summary>
        private static readonly UWSliderColumns s_deadzoneColumns = new UWSliderColumns(0f, 220f, 230f, 470f, 230f, 165f, 165f);

        private string PadButtonName(UWKeyBindings.Entry entry)
        {
            return _listeningFor == entry ? UWText.T("setup.gamepad.press_button") : Input.Names.Name(entry);
        }

        private float _gamepadContent;

        private void DrawGamepadTab(Rect dialog, float left, float inner, float top)
        {
            Rect view = new Rect(left, top, inner, dialog.yMax - 90f - top);
            const float RowHeight = 36f;
            float width = view.width - TabScrollBar;

            _gamepadScroll = _passRows.BeginScroll(view, _gamepadScroll, new Rect(0f, 0f, width, Mathf.Max(view.height, _gamepadContent)));

            // The hint, the button names, the stick's speed, the sticks, the hints and the deadzones
            // (BuildGamepadPage), then the gamepad's functions, all in the tab's one view.
            float rowTop = _passPages.Draw(_gamepadPage, 0f, 0f, width);

            foreach (UWKeyBindings.Entry entry in UWKeyBindings.PadEntries)
            {
                // The button's glyph in the chosen style left of its name (UWGlyphs).
                Texture2D glyph = Input.Names.ButtonGlyph(Input.Names.Path(entry));
                string button = PadButtonName(entry);
                float height = _passRows.RebindHeight(width, Input.Names.Label(entry), button, true, RowHeight);

                if (_passRows.Rebind(new Rect(0f, rowTop, width, height), Input.Names.Label(entry), button, glyph, true, out bool clear)
                    && _listeningFor == null)
                    ListenForPad(entry);
                else if (clear)
                    ClearBinding(entry);

                rowTop += height;
            }

            _gamepadContent = rowTop;
            _passRows.EndScroll();

            _passRows.Info(new Rect(left, dialog.yMax - 82f, inner, 22f), _bindingNotice, UWRowInfoEnum.Dim);

            float buttonTop = dialog.yMax - 46f;

            _passRows.Enabled = Input.Bindings.HasGamepadChanges && _listeningFor == null;

            // As wide as its text on the kit.
            string resetText = UWText.T("setup.controls.back_to_default");

            if (_passRows.Action(new Rect(left, buttonTop, _passRows.FitWidth(resetText, 180f), 30f), resetText))
            {
                Input.Bindings.ResetGamepad();
                _bindingNotice = string.Empty;
            }

            _passRows.Enabled = true;

            if (_passRows.Done(dialog))
            {
                _openDialog = DialogEnum.None;
                _listeningFor = null;
            }
        }

        /// <summary>A deadzone row: the slider in steps of one per cent (the setting's step), the
        /// arrows, the value and the stick's deflection now ("no pad" without one). A change is stored,
        /// saved and the bindings put anew (UWUserSettingsPort.Changed).</summary>
        private UWSetupRow DeadzoneRow(UWFloatSettingDef def, bool left)
        {
            return new UWSetupRow
            {
                Kind = UWSetupRow.KindEnum.Slider, Id = def.LabelId, Def = def, SliderColumns = s_deadzoneColumns, Advance = 30f,
                FormatWith = value => Mathf.RoundToInt(value * 100f) + " %  (" + StickNow(left) + ")"
            };
        }

        /// <summary>The stick's deflection right now, or "no pad".</summary>
        private string StickNow(bool left)
        {
            Gamepad pad = Input.PadDevice;
            float now = pad != null ? (left ? pad.leftStick.ReadValue() : pad.rightStick.ReadValue()).magnitude : -1f;

            return now < 0f ? UWText.T("setup.gamepad.no_pad") : UWText.F("setup.gamepad.stick_now", Mathf.RoundToInt(now * 100f));
        }

        /// <summary>Waits for the next gamepad button; Escape keeps the old one. A button already used
        /// elsewhere is accepted, with a note saying where it also sits.</summary>
        private void ListenForPad(UWKeyBindings.Entry entry)
        {
            _listeningFor = entry;
            _bindingNotice = string.Empty;

            Input.Bindings.ListenGamepad(path =>
            {
                _listeningFor = null;

                if (path == null)
                    return;

                UWKeyBindings.Entry conflict = Input.Bindings.FindConflict(entry, path);

                Input.Bindings.Set(entry, path);

                _bindingNotice = conflict != null
                    ? UWText.F("setup.gamepad.conflict_button", Input.Names.Label(conflict))

                    : string.Empty;
            });
        }
    }
}
