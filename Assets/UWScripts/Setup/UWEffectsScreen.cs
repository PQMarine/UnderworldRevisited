using System;
using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// THE REMASTERED EFFECTS WINDOW: every Remastered effect on its own, the
    /// viewer's own values of the detail level Custom (UWGraphicsDetail.LevelEnum.VeryHigh). Changes
    /// apply at once: the values go to UWGraphicsDetail.CustomValues and from there into the settings,
    /// which the Remastered renderer reads every frame; the grime along the walls and its colour are the
    /// setting both render modes share (UWUserSettings). Closing it saves both.
    ///
    /// A WINDOW OF THE SETUP BAR ON THE KIT: drawn by the setup bar's kit drawer (UWSetupMenu, DialogEnum.RemasteredEffects)
    /// in the theme in force like the bar's other windows: the title row with "All:", On, Off and Done, the rows below in a
    /// scrolled area (the rows scroll when there are more than fit), the label and value columns sized by their text, F10
    /// and the arrows stepping through it with the bar, the pad's pointer pressing and dragging as the mouse. The window can
    /// be dragged by its title row. The bar opens it from the Graphics window's "Remastered effects..." and from the classic
    /// options' Very High (UWOpenScreens.OpenEffectsWindow); the classic options keep no screen of their own. Escape, the
    /// pad's B and Start close it first (UWInputLayer.SetupEffects).
    ///
    /// THE ROWS: the Row list below is the table - label, kind, range, reading and writing, ALL ON / OFF - and the window
    /// draws it as a setup page (UWSetupPage, built once from it) through the bar's page drawer: a Slider row a slider with
    /// its value in two decimals (three below 0.5), a Steps row a slider in whole steps, a Toggle row a switch, the
    /// tonemapping and the grime's colour a row of choices. UWEffectsRowsCheck holds it against the picture's record
    /// (Describe).
    /// </summary>
    public sealed class UWEffectsScreen
    {
        private UWInput Input => _menu.Scene.Input;

        private enum KindEnum
        {
            Toggle,
            Slider,
            Steps,
            Tonemapping,
            GrimeTone,
            LightTone,
            TextureLook
        }

        private class Row
        {
            /// <summary>The text id of its label (read when the page is built).</summary>
            public string LabelId;
            public KindEnum Kind;
            public float Min;
            public float Max;
            public Func<UWGraphicsDetail.EffectValues, float> Get;
            public Action<UWGraphicsDetail.EffectValues, float> Set;

            /// <summary>For a row outside the effect values (the grime): what ALL ON and ALL OFF set
            /// (NaN: they leave it).</summary>
            public float AllOn = float.NaN;
            public float AllOff = float.NaN;

            /// <summary>Does nothing in Palette colours (no highlights, nothing mixes colours afterwards):
            /// greyed there.</summary>
            public bool RemasteredOnly;
        }

        private readonly List<Row> _rows = new List<Row>();

        /// <summary>The page the window draws, a row for each of _rows in the same order; built anew when
        /// the language changes (its labels and choices are taken when it is built).</summary>
        private UWSetupPage _page;

        /// <summary>The language _page was built in (UWText.LanguageVersion).</summary>
        private int _pageLanguage;

        /// <summary>The values the rows read and write: the viewer's own (Describe swaps in its probe).</summary>
        private Func<UWGraphicsDetail.EffectValues> _values;

        public bool IsOpen { get; private set; }

        /// <summary>The menu whose window this is; null for the record alone (Describe).</summary>
        private readonly UWSetupMenu _menu;

        private readonly UWUserSettings _settings;

        public UWEffectsScreen(UWSetupMenu menu, UWUserSettings settings)
        {
            _menu = menu;
            _values = () => _menu.Scene.Graphics.CustomValues;
            _settings = settings;

            AddToggle("effects.torch_and_fire_lights", v => v.TorchLights, (v, b) => v.TorchLights = b);
            AddToggle("effects.torch_shadows", v => v.TorchShadows, (v, b) => v.TorchShadows = b);
            AddRow("effects.shadow_brightness", KindEnum.Slider, 0f, 1f, v => v.ShadowBrightness, (v, f) => v.ShadowBrightness = f);
            AddRow("effects.shadows_at_once", KindEnum.Steps, 0f, 8f, v => v.MaxShadowLights, (v, f) => v.MaxShadowLights = Mathf.RoundToInt(f));
            AddToggle("effects.lava_lights", v => v.LavaLights, (v, b) => v.LavaLights = b);
            AddRow("effects.light_brightness", KindEnum.Slider, 0f, 3f, v => v.LightBrightness, (v, f) => v.LightBrightness = f);
            AddRow("effects.relief", KindEnum.Slider, 0f, 4f, v => v.NormalStrength, (v, f) => v.NormalStrength = f);
            AddRow("effects.shine", KindEnum.Slider, 0f, 2f, v => v.SpecularStrength, (v, f) => v.SpecularStrength = f);
            _rows[_rows.Count - 1].RemasteredOnly = true;
            AddRow("effects.wall_depth", KindEnum.Slider, 0f, 0.2f, v => v.ParallaxDepth, (v, f) => v.ParallaxDepth = f);
            AddRow("effects.relief_shadows", KindEnum.Slider, 0f, 1f, v => v.SelfShadow, (v, f) => v.SelfShadow = f);
            AddRow("effects.dark_joints", KindEnum.Slider, 0f, 1f, v => v.Cavity, (v, f) => v.Cavity = f);
            AddRow("effects.lava_glow", KindEnum.Slider, 0f, 4f, v => v.EmissiveStrength, (v, f) => v.EmissiveStrength = f);
            AddRow("effects.bloom", KindEnum.Slider, 0f, 3f, v => v.BloomIntensity, (v, f) => v.BloomIntensity = f);
            _rows[_rows.Count - 1].RemasteredOnly = true;
            AddToggle("effects.ambient_occlusion", v => v.AmbientOcclusion, (v, b) => v.AmbientOcclusion = b);
            AddRow("effects.tonemapping", KindEnum.Tonemapping, 0f, 2f, v => (float)v.Tonemapping,
                (v, f) => v.Tonemapping = (UWSettings.RemasterTonemappingEnum)Mathf.RoundToInt(f));
            _rows[_rows.Count - 1].RemasteredOnly = true;
            AddRow("effects.sprite_glow", KindEnum.Slider, 0f, 3f, v => v.SpriteGlow, (v, f) => v.SpriteGlow = f);
            AddRow("effects.fire_flicker", KindEnum.Slider, 0f, 0.8f, v => v.FireFlicker, (v, f) => v.FireFlicker = f);
            AddRow("effects.sparks", KindEnum.Slider, 0f, 3f, v => v.FireSparks, (v, f) => v.FireSparks = f);
            AddRow("effects.smoke", KindEnum.Slider, 0f, 1f, v => v.FireSmoke, (v, f) => v.FireSmoke = f);
            AddRow("effects.dust", KindEnum.Slider, 0f, 3f, v => v.Dust, (v, f) => v.Dust = f);
            AddRow("effects.ground_shadows", KindEnum.Slider, 0f, 1f, v => v.GroundShadow, (v, f) => v.GroundShadow = f);

            // THE GRIME, shared with the palette path (UWGrime.hlsl): its setting lives in the user's
            // settings, not in the effect values; saved when the window closes.
            AddRow("effects.grime_along_the_walls", KindEnum.Slider, 0f, UWPaletteEffects.MaxGrime,
                v => _settings.PaletteGrime, (v, f) => _settings.PaletteGrime = Mathf.Round(f * 2f) / 2f);
            _rows[_rows.Count - 1].AllOn = 3f;
            _rows[_rows.Count - 1].AllOff = 0f;
            AddRow("effects.grime_colour", KindEnum.GrimeTone, 0f, UWGrimeTint.ToneCount - 1,
                v => _settings.PaletteGrimeTone, (v, f) => _settings.PaletteGrimeTone = Mathf.RoundToInt(f));

            // THE LIGHT: the viewer's own like the grime, kept apart from the presets.
            AddRow("effects.ambient_light", KindEnum.Slider, 0f, 3f,
                v => _settings.AmbientLight, (v, f) => _settings.AmbientLight = f);

            // THE ICE'S RELIEF: the second game's ice textures' depth on its own, the viewer's like the light;
            // 0 to 100 % (more does not look good), in Remastered and Palette colours alike (the same shader).
            AddRow("effects.ice_relief", KindEnum.Slider, 0f, 1f,
                v => _settings.IceRelief, (v, f) => _settings.IceRelief = f);
            // THE TEXTURES' LOOK: one row of choices for walls, things, creatures and the weapon alike (UWTextureLook); the
            // viewer's own like the light, kept apart from the presets and from ALL ON / OFF; applied at once
            // (UWLevelMaterials.ApplyTextureLook), the xBR of things and creatures from the next load on. Remastered only: the
            // palette path draws the original's pixels.
            AddRow("effects.textures", KindEnum.TextureLook, 0f, UWTextureLook.Last,
                v => (float)_settings.TextureLook, (v, f) => SetTextureLook(Mathf.RoundToInt(f)));
            _rows[_rows.Count - 1].RemasteredOnly = true;
            AddRow("effects.light_colour", KindEnum.LightTone, 0f, UWLightColour.ToneWhite,
                v => _settings.LightTone, (v, f) => _settings.LightTone = Mathf.RoundToInt(f));
            _rows[_rows.Count - 1].RemasteredOnly = true;

            _page = BuildPage();
            _pageLanguage = UWText.LanguageVersion;
        }

        private void SetTextureLook(int look)
        {
            _settings.TextureLook = UWTextureLook.Of(look);

            if (_menu != null)
                _menu.Scene.Materials.ApplyTextureLook();
        }

        private void AddRow(string labelId, KindEnum kind, float min, float max,
            Func<UWGraphicsDetail.EffectValues, float> get, Action<UWGraphicsDetail.EffectValues, float> set)
        {
            _rows.Add(new Row { LabelId = labelId, Kind = kind, Min = min, Max = max, Get = get, Set = set });
        }

        private void AddToggle(string labelId, Func<UWGraphicsDetail.EffectValues, bool> get,
            Action<UWGraphicsDetail.EffectValues, bool> set)
        {
            AddRow(labelId, KindEnum.Toggle, 0f, 1f, v => get(v) ? 1f : 0f, (v, f) => set(v, f >= 0.5f));
        }

        // ------------------------------------------------- The rows as a page

        /// <summary>A row's height and the step down to the next: 22 rows fit under the title row on the 720
        /// lines with the window under the bar.</summary>
        private const float RowHeight = 26f;

        private const float RowAdvance = 27f;

        /// <summary>A slider row: the label 200 wide, the slider from 210 over the row less 300, the value in
        /// the last 80; no arrows (as the palette effects' rows). The label and value columns grow by their
        /// text (UWSetupPageDrawer).</summary>
        private static readonly UWSliderColumns s_sliderColumns = new UWSliderColumns(0f, 200f, 210f, 300f, 0f, 80f, 80f);

        /// <summary>A choice row: the label 200 wide, the choices from 210 to the row's right edge.</summary>
        private static readonly UWChoiceColumns s_choiceColumns = new UWChoiceColumns(0f, 200f, 210f, 210f);

        private static readonly Func<float, string> s_whole = value => Mathf.RoundToInt(value).ToString();

        private static readonly Func<float, string> s_twoDecimals =
            value => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        private static readonly Func<float, string> s_threeDecimals =
            value => value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// The table as a setup page, one row each in the same order. What a row of the picture did, the
        /// page's row does: a slider row sets the value along its bar - unsnapped, the whole steps rounded
        /// (the bar's Steps), the grime in half steps (its writing rounds so, the slider snaps alike) - and
        /// writes only a value that moved; a switch flips; a choice sets its value (the picture stepped
        /// round them by clicks). Each change goes through the row's own writing and then
        /// UWGraphicsDetail.ApplyCustom, as the picture's Changed did.
        /// </summary>
        private UWSetupPage BuildPage()
        {
            UWSetupPage page = new UWSetupPage("effects");

            foreach (Row row in _rows)
            {
                Row thisRow = row;
                UWSetupRow pageRow = new UWSetupRow { Id = "effects.row", Text = UWText.T(row.LabelId), Height = RowHeight, Advance = RowAdvance, OnChange = Changed };

                if (row.RemasteredOnly)
                    pageRow.EnabledWhen = () => _menu.Scene.Graphics.Mode != UWGraphicsDetail.ModeEnum.PaletteColours;

                switch (row.Kind)
                {
                    case KindEnum.Toggle:
                        pageRow.Kind = UWSetupRow.KindEnum.Toggle;
                        pageRow.GetOn = () => thisRow.Get(_values()) >= 0.5f;
                        pageRow.SetOn = on => thisRow.Set(_values(), on ? 1f : 0f);
                        break;

                    case KindEnum.Tonemapping:
                    case KindEnum.GrimeTone:
                    case KindEnum.LightTone:
                    case KindEnum.TextureLook:
                        pageRow.Kind = UWSetupRow.KindEnum.ChoiceRow;
                        pageRow.ChoiceColumns = s_choiceColumns;
                        pageRow.Choices = new string[(int)row.Max + 1];

                        for (int at = 0; at < pageRow.Choices.Length; at++)
                            pageRow.Choices[at] = ValueText(row, at);

                        pageRow.GetIndex = () => Mathf.RoundToInt(thisRow.Get(_values()));
                        pageRow.Choose = value => thisRow.Set(_values(), value);
                        break;

                    default:
                        pageRow.Kind = UWSetupRow.KindEnum.Slider;
                        pageRow.SliderColumns = s_sliderColumns;
                        pageRow.Min = row.Min;
                        pageRow.Max = row.Max;
                        pageRow.Step = row.Kind == KindEnum.Steps ? 1f : (float.IsNaN(row.AllOn) ? 0f : 0.5f);
                        pageRow.FormatWith = row.Kind == KindEnum.Steps ? s_whole : (row.Max < 0.5f ? s_threeDecimals : s_twoDecimals);
                        pageRow.Get = () => thisRow.Get(_values());
                        pageRow.Set = value => thisRow.Set(_values(), value);
                        break;
                }

                page.Add(pageRow);
            }

            return page;
        }

        private void Changed()
        {
            // The record alone (Describe) has no picture to change.
            if (_menu != null)
                _menu.Scene.Graphics.ApplyCustom();
        }

        /// <summary>A row's value as the picture wrote it: the switch's On and Off, the choices' names.</summary>
        private static string ValueText(Row row, float value)
        {
            switch (row.Kind)
            {
                case KindEnum.Toggle:
                    return value >= 0.5f ? UWText.T("effects.on") : UWText.T("effects.off");

                case KindEnum.Tonemapping:
                    return TonemappingName(Mathf.RoundToInt(value));

                case KindEnum.GrimeTone:
                    return ToneName(Mathf.RoundToInt(value));

                case KindEnum.LightTone:
                    return LightToneName(Mathf.RoundToInt(value));

                case KindEnum.TextureLook:
                    return TextureLookName(Mathf.RoundToInt(value));

                case KindEnum.Steps:
                    return s_whole(value);

                default:
                    return row.Max < 0.5f ? s_threeDecimals(value) : s_twoDecimals(value);
            }
        }

        private static string ToneName(int value)
        {
            switch (value)
            {
                case 1: return UWText.T("effects.tone.dirt");
                case 2: return UWText.T("effects.tone.moss");
                case 3: return UWText.T("effects.tone.soot");
                default: return UWText.T("effects.tone.none");
            }
        }

        private static string LightToneName(int value)
        {
            switch (value)
            {
                case UWLightColour.ToneCool: return UWText.T("effects.light.cool");
                case UWLightColour.ToneWhite: return UWText.T("effects.light.white");
                default: return UWText.T("effects.light.warm");
            }
        }

        private static string TextureLookName(int value)
        {
            switch (UWTextureLook.Of(value))
            {
                case UWTextureLookEnum.Smooth: return UWText.T("effects.textures.smooth");
                case UWTextureLookEnum.Xbr: return UWText.T("effects.textures.xbr");
                default: return UWText.T("effects.textures.pixels");
            }
        }

        private static string TonemappingName(int value)
        {
            switch (value)
            {
                case 1: return UWText.T("effects.tonemapping.neutral");
                case 2: return "ACES";
                default: return UWText.T("effects.tonemapping.off");
            }
        }

        /// <summary>ALL ON (the shipped values) or ALL OFF (MEDIUM's): every row from the preset, the grime
        /// to its own values, its colour left as it is.</summary>
        private void All(bool on, UWGraphicsDetail.EffectValues values, UWGraphicsDetail.EffectValues shipped)
        {
            UWGraphicsDetail.EffectValues preset = on ? shipped : shipped.AllOff();

            foreach (Row row in _rows)
            {
                float own = on ? row.AllOn : row.AllOff;

                if (!float.IsNaN(own))
                    row.Set(values, own);
                else if (row.Kind != KindEnum.GrimeTone && row.Kind != KindEnum.LightTone && row.Kind != KindEnum.TextureLook)
                    row.Set(values, row.Get(preset));
            }
        }

        // ------------------------------------------------- Open and close

        /// <summary>The press that opened the window (the classic options act on the press) is not one of
        /// its own: its pieces take no pointer until the button is up again.</summary>
        private bool _waitRelease;

        public void Open()
        {
            if (!IsOpen)
                _scroll = Vector2.zero;

            IsOpen = true;
            _waitRelease = true;
        }

        /// <summary>Saves the values and the grime's setting (the values took effect on every change).</summary>
        public void Close()
        {
            if (!IsOpen)
                return;

            IsOpen = false;

            _menu.Scene.Graphics.Save();
            _settings.Save();
        }

        // ------------------------------------------------- The window

        /// <summary>The window's width as laid out; more where its texts need it.</summary>
        private const float WindowWidth = 600f;

        /// <summary>The title row's height: the drag handle, and where the rows start below the top.</summary>
        private const float TitleRow = 44f;

        private const float RowsTop = 50f;

        private const float BottomMargin = 16f;

        /// <summary>The window keeps at least the title row and two rows when it is dragged down.</summary>
        private const float MinHeight = RowsTop + (2f * RowAdvance) + BottomMargin;

        /// <summary>On and Off as wide as laid out, more for a longer text.</summary>
        private const float ButtonWidth = 70f;

        /// <summary>The window's top-left corner, kept while the program runs.</summary>
        private Vector2 At
        {
            get => _menu.Scene.Screens.EffectsWindowAt;
            set => _menu.Scene.Screens.EffectsWindowAt = value;
        }

        private Vector2 _scroll;

        /// <summary>
        /// The window on the bar's kit drawer, after the bar (UWSetupMenu.DrawOpenDialog): the title row -
        /// the title, then "All:" with On and Off, Done at the right edge -, the rows below it in a scrolled
        /// area. Dragged by its title row left of "All:", kept on the screen under the bar (top); as tall
        /// as its rows need, shorter where the screen ends below it - then the rows scroll (the wheel, the
        /// bar at the right). Returns true when Done was pressed.
        /// </summary>
        public bool Draw(UWKitRows rows, UWSetupPageDrawer pages, float screenWidth, float top)
        {
            // The opening press: withheld until the button is up (it may lie over a row of the window).
            if (_waitRelease && !Input.Pointer.LeftHeld && !Input.Pointer.LeftReleased)
                _waitRelease = false;

            rows.PointerWithheld = _waitRelease;

            // A language switched while the game runs: the rows' texts anew.
            if (_pageLanguage != UWText.LanguageVersion)
            {
                _pageLanguage = UWText.LanguageVersion;
                _page = BuildPage();
            }

            UWGraphicsDetail.EffectValues values = _values();
            string title = UWText.T(_menu.Scene.Graphics.Mode == UWGraphicsDetail.ModeEnum.PaletteColours ? "effects.title.colours" : "effects.title");
            string all = UWText.T("effects.all");
            string on = UWText.T("effects.on");
            string off = UWText.T("effects.off");
            string done = UWText.T("setup.done");
            float titleWidth = rows.TextWidth(title, UWRowInfoEnum.Heading);
            float allWidth = rows.LabelWidth(all);
            float onWidth = rows.FitWidth(on, ButtonWidth);
            float offWidth = rows.FitWidth(off, ButtonWidth);
            float doneWidth = rows.FitWidth(done, 110f);

            // As wide as laid out, or as the rows (20 left, 36 right: the scroll bar) or the title row need.
            float header = 20f + titleWidth + 30f + allWidth + 8f + onWidth + 6f + offWidth + 20f + doneWidth + 20f;
            float width = Mathf.Min(Mathf.Max(WindowWidth, Mathf.Max(pages.InnerNeeded(_page) + 56f, header)), screenWidth - 40f);
            float content = ContentHeight();
            float wanted = RowsTop + content + BottomMargin;

            if (float.IsNaN(At.x))
                At = new Vector2((screenWidth - width) / 2f, top + 8f);

            Vector2 max = new Vector2(Mathf.Max(0f, screenWidth - width), Mathf.Max(top, UWGuiTheme.ReferenceHeight - 8f - MinHeight));

            At = new Vector2(Mathf.Clamp(At.x, 0f, max.x), Mathf.Clamp(At.y, top, max.y));

            // The title row's pieces from the window's left edge: Done 20 from the right, Off 20 before it,
            // On 6 before that, "All:" 8 before On.
            float doneAt = width - 20f - doneWidth;
            float offAt = doneAt - 20f - offWidth;
            float onAt = offAt - 6f - onWidth;
            float allAt = onAt - 8f - allWidth;

            // Moved while the left button holds the title row left of "All:", kept on the screen.
            At = rows.Drag(new Rect(At.x, At.y, Mathf.Max(0f, allAt - 10f), TitleRow), At, new Vector2(0f, top), max);

            float height = Mathf.Clamp(wanted, MinHeight, UWGuiTheme.ReferenceHeight - 8f - At.y);
            Rect dialog = new Rect(At.x, At.y, width, height);
            float titleTop = dialog.y + 14f;
            bool donePressed = false;

            rows.Frame(dialog);
            rows.Title(new Rect(dialog.x + 20f, titleTop, titleWidth + 10f, 26f), title);

            if (values != null)
            {
                rows.Label(new Rect(dialog.x + allAt, titleTop, allWidth + 4f, 26f), all);

                if (rows.Action(new Rect(dialog.x + onAt, titleTop - 2f, onWidth, 30f), on))
                    PressAll(true, values);

                if (rows.Action(new Rect(dialog.x + offAt, titleTop - 2f, offWidth, 30f), off))
                    PressAll(false, values);
            }

            if (rows.Action(new Rect(dialog.x + doneAt, titleTop - 2f, doneWidth, 30f), done))
                donePressed = true;

            if (values != null)
            {
                Rect view = new Rect(dialog.x, dialog.y + RowsTop, dialog.width, dialog.height - RowsTop - BottomMargin);

                _scroll = rows.BeginScroll(view, _scroll, new Rect(0f, 0f, view.width - 20f, Mathf.Max(view.height, content)));

                // The rows in the view's own coordinates, 20 from its left edge, clear of the scroll bar.
                pages.Draw(_page, 20f, 0f, dialog.width - 56f);

                rows.EndScroll();
            }

            rows.PointerWithheld = false;

            return donePressed;
        }

        /// <summary>The rows' height: each its step down (none is a hint or drawn by itself).</summary>
        private float ContentHeight()
        {
            float height = 0f;

            foreach (UWSetupRow row in _page.Rows)
                height += row.Advance;

            return height;
        }

        private void PressAll(bool on, UWGraphicsDetail.EffectValues values)
        {
            UWGraphicsDetail.EffectValues shipped = _menu.Scene.Graphics.ShippedValues;

            if (shipped == null)
                return;

            All(on, values, shipped);
            Changed();
        }

        // ------------------------------------------------- The record

        /// <summary>
        /// THE ROWS AS A RECORD, the oracle of the window's rows (UWEffectsRowsCheck): per row its label, kind and range, the
        /// text shown and the value and field a change leaves - a slider set at the fractions 0, 1, 33, 44 and 89 of 89 (the
        /// original picture's bar pixels) as the kit's slider sets it (snapped by the row's step, written when it moved), a
        /// switch pressed twice, a choice row stepped round to the next choice - and ALL ON and ALL OFF, on
        /// shipped and the settings given (the check brings its own; nothing is saved).
        /// </summary>
        public static string Describe(UWGraphicsDetail.EffectValues shipped, UWUserSettings settings)
        {
            UWEffectsScreen screen = new UWEffectsScreen(null, settings);
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            UWGraphicsDetail.EffectValues values = null;

            screen._values = () => values;

            for (int rowIndex = 0; rowIndex < screen._rows.Count; rowIndex++)
            {
                Row row = screen._rows[rowIndex];
                UWSetupRow pageRow = screen._page.Rows[rowIndex];

                values = shipped.Copy();

                text.Append(pageRow.Text).Append(" | ").Append(KindName(pageRow)).Append(" | ")
                    .Append(Number(pageRow.Kind == UWSetupRow.KindEnum.Slider ? pageRow.Min : 0f)).Append(" to ")
                    .Append(Number(pageRow.Kind == UWSetupRow.KindEnum.Slider ? pageRow.Max
                        : (pageRow.Kind == UWSetupRow.KindEnum.Toggle ? 1f : pageRow.Choices.Length - 1)))
                    .Append('\n');

                switch (pageRow.Kind)
                {
                    case UWSetupRow.KindEnum.Slider:
                        foreach (int pixel in s_describePixels)
                        {
                            string valuesBefore = screen.DescribeValues(values);
                            float before = pageRow.Get();
                            float after = pageRow.Min + (pixel / 89f * (pageRow.Max - pageRow.Min));

                            if (pageRow.Step > 0f)
                                after = Mathf.Round(after / pageRow.Step) * pageRow.Step;

                            if (UWSetupPageDrawer.IsChanged(pageRow.Format, before, after))
                            {
                                pageRow.Set(after);
                                pageRow.OnChange();
                            }

                            screen.DescribeChange(text, "  bar " + pixel + "/89", valuesBefore, values, pageRow.FormatWith(pageRow.Get()));
                        }

                        break;

                    case UWSetupRow.KindEnum.Toggle:
                        for (int press = 0; press < 2; press++)
                        {
                            string before = screen.DescribeValues(values);

                            pageRow.SetOn(!pageRow.GetOn());
                            pageRow.OnChange();
                            screen.DescribeChange(text, "  press", before, values, ValueText(row, pageRow.GetOn() ? 1f : 0f));
                        }

                        break;

                    default:
                        for (int press = 0; press < pageRow.Choices.Length; press++)
                        {
                            string before = screen.DescribeValues(values);

                            pageRow.Choose((pageRow.GetIndex() + 1) % pageRow.Choices.Length);
                            pageRow.OnChange();
                            screen.DescribeChange(text, "  press", before, values, pageRow.Choices[pageRow.GetIndex()]);
                        }

                        break;
                }
            }

            // ALL ON from everything off (and the two rows ALL OFF leaves moved), ALL OFF from the shipped.
            foreach (bool on in new[] { true, false })
            {
                values = on ? shipped.AllOff() : shipped.Copy();

                if (on)
                {
                    values.MaxShadowLights = 1;
                    values.LightBrightness = 2.5f;
                }

                string before = screen.DescribeValues(values);

                screen.All(on, values, shipped);
                screen.DescribeChange(text, on ? "All on" : "All off", before, values, null);
            }

            return text.ToString();
        }

        /// <summary>The fractions of 89 the record sets the sliders at (the picture's bar pixels).</summary>
        private static readonly int[] s_describePixels = { 0, 1, 33, 44, 89 };

        /// <summary>The kind as the record names it (the picture's kinds: whole steps by the row's step 1).</summary>
        private static string KindName(UWSetupRow row)
        {
            switch (row.Kind)
            {
                case UWSetupRow.KindEnum.Toggle: return "switch";
                case UWSetupRow.KindEnum.Slider: return row.Step == 1f ? "whole steps" : "slider";
                default: return "choices";
            }
        }

        private static string Number(float value)
        {
            return value.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The values a row can change, as "name=value" in field order, the grime's two settings
        /// last.</summary>
        private string DescribeValues(UWGraphicsDetail.EffectValues values)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();

            foreach (System.Reflection.FieldInfo field in typeof(UWGraphicsDetail.EffectValues).GetFields())
            {
                object value = field.GetValue(values);

                text.Append(field.Name).Append('=').Append(value is float floatValue ? Number(floatValue) : value.ToString()).Append(';');
            }

            text.Append("PaletteGrime=").Append(Number(_settings.PaletteGrime)).Append(';');
            text.Append("PaletteGrimeTone=").Append(_settings.PaletteGrimeTone).Append(';');
            text.Append("AmbientLight=").Append(Number(_settings.AmbientLight)).Append(';');
            text.Append("LightTone=").Append(_settings.LightTone).Append(';');

            return text.ToString();
        }

        /// <summary>One line of the record: what changed against before, and the text shown.</summary>
        private void DescribeChange(System.Text.StringBuilder text, string what, string before,
            UWGraphicsDetail.EffectValues values, string shown)
        {
            string[] beforeParts = before.Split(';');
            string[] after = DescribeValues(values).Split(';');
            List<string> changed = new List<string>();

            for (int at = 0; at < after.Length && at < beforeParts.Length; at++)
            {
                if (after[at] != beforeParts[at])
                    changed.Add(after[at]);
            }

            text.Append(what).Append(" -> ").Append(changed.Count == 0 ? "no change" : string.Join(", ", changed));

            if (shown != null)
                text.Append(" | shows \"").Append(shown).Append('"');

            text.Append('\n');
        }
    }
}
