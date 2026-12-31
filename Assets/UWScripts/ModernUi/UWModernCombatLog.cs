using System.Globalization;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE COMBAT LOG'S WINDOW IN THE MODERN SCHEME: a window on the kit like the other modern windows, over the view,
    /// opened from the game menu (UWModernGameMenu's Combat log) and closed by its own X. The game menu is its one way in,
    /// it has no key. It is not closed by Escape or the pad's B (it stays open while playing), so it is no link of
    /// UWModernUi's closable chain. Its settings fold away under the button left of the X: the filters and the Background,
    /// the ground's strength in percent (UWUserSettings.CombatLogOpacity, the text stays whole). THE TITLE BAR, ITS BUTTONS,
    /// THE GRIP AND THE SCROLL BAR SHOW ONLY UNDER THE POINTER, so the window stays quiet. It shows only while the combat
    /// log is switched on (UWUserSettings.CombatLog), the modern HUD is shown, the game menu is shut and the interface is
    /// not hidden. The classic scheme has no window on the game screen (its log is the help's Combat tab): a window fits
    /// nowhere on the original's screen.
    ///
    /// ITS TITLE BAR MOVES IT and the grip in its lower right corner sizes it; the place and size are kept in the settings
    /// (UWUserSettings.CombatLogWindow) when the button is let go, and the window stays on the screen when the screen
    /// shrinks. Its clicks need the free pointer (UWModernPointer), as the bags'; with the pointer locked it is only read.
    /// Over it the world takes no click (UWModernUi.IsOverUi). What it draws is UWCombatLogView, the help tab's view.
    /// </summary>
    public sealed class UWModernCombatLog : UWSceneBehaviour
    {
        // ------------------------------------------------- Measures, in UWGuiTheme's layout units

        private const float DefaultWidth = 560f;

        private const float DefaultHeight = 250f;

        /// <summary>The least width: the window may be a narrow strip.</summary>
        private const float MinWidth = 160f;

        private const float MinHeight = 140f;

        private const float TitleHeight = 26f;

        private const float Pad = 8f;

        private const float Grip = 14f;

        private const float Margin = 4f;

        /// <summary>The title bar's square buttons (the settings, the X) and the gap between them.</summary>
        private const float ButtonGap = 4f;

        /// <summary>The Background's step in percent.</summary>
        private const int OpacityStep = 10;

        private UWKitRows _kit;

        private UWCombatLogView _view;

        private bool _open;

        /// <summary>The window's rectangle in layout units; zero until it is first placed.</summary>
        private Rect _window;

        /// <summary>The place and size were changed by a drag not yet kept in the settings.</summary>
        private bool _moved;

        /// <summary>The title bar, its buttons and the grip were drawn last frame (kept while a drag holds the button).</summary>
        private bool _chrome;

        /// <summary>The window stands on the screen this frame.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Its title bar shows this frame (the pointer on the window, or UWRunScript.ShowsCombatLogTitle).</summary>
        internal bool IsTitleShown => IsShown && _chrome;

        /// <summary>Where it stands, in screen pixels with y up (as the pointer reports it).</summary>
        public Rect ScreenRect { get; private set; }

        public bool IsOpen => _open;

        protected override void Entered()
        {
            JoinPointer(UWPointerLayer.CombatLog, Contains);
        }

        private void Awake()
        {
            _view = new UWCombatLogView(() => Scene);
        }

        private void OnDestroy()
        {
            KeepPlace();

            if (_kit != null)
                _kit.Dispose();
        }

        public void Close()
        {
            _open = false;
            KeepPlace();
        }

        /// <summary>Opens it, or closes it when it is open (the game menu's entry).</summary>
        public void Toggle()
        {
            if (_open)
            {
                Close();

                return;
            }

            _open = true;
            _view.OnShown();
        }

        /// <summary>Whether a screen point lies on the window.</summary>
        public bool Contains(Vector2 pointer)
        {
            return IsShown && ScreenRect.Contains(pointer);
        }

        private void LateUpdate()
        {
            bool shown = _open && Modern.OffersCombatLog && Modern.IsShowing && !Modern.IsMenuOpen && !Modern.InterfaceHide.IsHidden;

            if (_kit == null)
            {
                if (!shown)
                    return;

                _kit = new UWKitRows(Scene, transform, UWUiSorting.ModernCombatLog, UWPointerLayer.CombatLog);
            }

            _kit.Begin(shown, false, false, false);
            IsShown = shown;

            if (!shown)
            {
                ScreenRect = default;

                return;
            }

            // Its clicks only with the free pointer.
            _kit.PointerWithheld = !Modern.Pointer.IsFree;

            Place();

            // THE TITLE BAR UNDER THE POINTER ONLY: without the pointer on the window it draws no bar, buttons, grip or scroll
            // bar, and the ground starts below the bar's place, so the lines do not move when the bar comes; a drag keeps it
            // while the button is held.
            float scale = UWGuiTheme.Scale;

            ScreenRect = new Rect(_window.x * scale, Screen.height - (_window.yMax * scale), _window.width * scale, _window.height * scale);

            bool hover = !_kit.PointerWithheld && Input.Pointer.HasMouse && Scene.PointerLayers.Reaches(UWPointerLayer.CombatLog) && ScreenRect.Contains(Input.Pointer.Position);

            _chrome = Scene.Program.Script.ShowsCombatLogTitle || hover || (_chrome && Input.Pointer.LeftHeld);

            float opacity = Settings.CombatLogOpacity / 100f;
            float button = TitleHeight - 6f;
            Rect close = new Rect(_window.xMax - Pad - button, _window.y + 3f, button, button);
            Rect settingsRect = new Rect(close.x - ButtonGap - button, close.y, button, button);
            bool settings = Settings.CombatLogSettingsOpen;

            // The help's see-through ground at the player's strength: the view stays in sight behind the lines.
            _kit.Ground(_chrome ? _window : new Rect(_window.x, _window.y + TitleHeight, _window.width, _window.height - TitleHeight),
                UWWindowGroundEnum.Overlay, opacity);

            if (_chrome)
                Chrome(settingsRect, close, ref settings);

            // After the bar: a drag there moved or sized the window this frame.
            Rect body = new Rect(_window.x + Pad, _window.y + TitleHeight + 4f, _window.width - (2f * Pad),
                _window.height - TitleHeight - 4f - Pad - (Grip / 2f));

            if (settings)
            {
                float used = _view.DrawFilters(_kit, body) + 2f;

                used += BackgroundRow(new Rect(body.x, body.y + used, body.width, _view.RowHeight)) + 6f;
                body.yMin = Mathf.Min(body.yMax, body.y + used);
            }

            _view.DrawLines(_kit, body, Scene, _chrome);

            _kit.End();

            if (_moved && !Input.Pointer.LeftHeld)
                KeepPlace();
        }

        /// <summary>The title bar with its title, the settings' button and the X, the moving and the grip.</summary>
        private void Chrome(Rect settingsRect, Rect close, ref bool settings)
        {
            float opacity = Settings.CombatLogOpacity / 100f;

            Rect titleRect = new Rect(_window.x, _window.y, settingsRect.x - _window.x - ButtonGap, TitleHeight);
            Vector2 max = new Vector2(Mathf.Max(0f, _kit.Width - _window.width), Mathf.Max(0f, UWGuiTheme.ReferenceHeight - _window.height));
            Vector2 at = _kit.Drag(titleRect, _window.position, Vector2.zero, max);

            if (at != _window.position)
            {
                _window.position = at;
                _moved = true;
            }

            Color bar = UWGuiTheme.Panel;

            bar.a *= opacity;
            _kit.Fill(new Rect(_window.x, _window.y, _window.width, TitleHeight), bar);

            UWKitRows.HelpLook titleLook = UWHelpKitFlow.Look(UWHelpLookEnum.SubHeading);

            titleLook.Anchor = TextAnchor.MiddleLeft;
            titleLook.Wraps = false;

            // A narrow window takes the lines' size for its title, so it does not run under the buttons.
            string title = UWText.T("combat.window.title");

            if (_kit.HelpTextWidth(title, titleLook) > titleRect.width - Pad)
                titleLook.Size = _view.TextSize;

            _kit.HelpText(new Rect(_window.x + Pad, _window.y, titleRect.width - Pad, TitleHeight), title, titleLook);

            if (SettingsButton(settingsRect, settings))
            {
                settings = !settings;
                Settings.CombatLogSettingsOpen = settings;
                Settings.Save();
            }

            if (CloseButton(close))
                Close();

            Rect grip = new Rect(_window.xMax - Grip, _window.yMax - Grip, Grip, Grip);
            Vector2 corner = _kit.Drag(grip, grip.position,
                new Vector2(_window.x + MinWidth - Grip, _window.y + MinHeight - Grip),
                new Vector2(_kit.Width - Grip, UWGuiTheme.ReferenceHeight - Grip));

            if (corner != grip.position)
            {
                _window.size = corner + new Vector2(Grip, Grip) - _window.position;
                _moved = true;
            }

            _kit.Fill(new Rect(_window.xMax - Grip + 4f, _window.yMax - 4f, Grip - 6f, 2f), UWGuiTheme.DimText);
            _kit.Fill(new Rect(_window.xMax - 4f, _window.yMax - Grip + 4f, 2f, Grip - 6f), UWGuiTheme.DimText);
        }

        /// <summary>The X: the bold cross on the title bar, lit under the pointer.</summary>
        private bool CloseButton(Rect rect)
        {
            UWKitRows.HelpLook look = UWHelpKitFlow.Look(UWHelpLookEnum.Text);

            look.Size = Mathf.RoundToInt(rect.height * 0.8f);
            look.Bold = true;
            look.Anchor = TextAnchor.MiddleCenter;
            look.Wraps = false;
            look.Rich = false;

            return _kit.HelpButton(rect, "\u00D7", look, Color.clear, UWGuiTheme.ButtonHover, UWGuiTheme.Text);
        }

        /// <summary>The settings' button: three bars, in the accent colour while the settings are unfolded.</summary>
        private bool SettingsButton(Rect rect, bool open)
        {
            UWKitRows.HelpLook look = UWHelpKitFlow.Look(UWHelpLookEnum.Text);
            bool clicked = _kit.HelpButton(rect, string.Empty, look, open ? UWGuiTheme.Hover : Color.clear, UWGuiTheme.ButtonHover,
                UWGuiTheme.Text);
            Color bars = open ? UWGuiTheme.Accent : UWGuiTheme.Text;
            float width = Mathf.Round(rect.width * 0.6f);
            float x = Mathf.Round(rect.x + ((rect.width - width) / 2f));
            float top = Mathf.Round(rect.y + (rect.height / 2f)) - 6f;

            for (int bar = 0; bar < 3; bar++)
                _kit.Fill(new Rect(x, top + (bar * 5f), width, 2f), bars);

            return clicked;
        }

        /// <summary>The Background row: its name, a minus, the percent, a plus; a change is kept at once. Returns its height.</summary>
        private float BackgroundRow(Rect row)
        {
            UWKitRows.HelpLook look = UWHelpKitFlow.Look(UWHelpLookEnum.Text);

            look.Size = _view.TextSize;
            look.Anchor = TextAnchor.MiddleLeft;
            look.Wraps = false;
            look.Rich = false;

            string name = UWText.T("combat.window.background");
            float x = row.x;
            float button = row.height;
            int percent = Settings.CombatLogOpacity;
            int newPercent = percent;

            UWKitRows.HelpLook sign = look;

            sign.Anchor = TextAnchor.MiddleCenter;
            sign.Bold = true;

            float nameWidth = _kit.HelpTextWidth(name, look);
            float valueWidth = _kit.HelpTextWidth("100 %", sign) + 6f;
            float y = row.y;
            float height = row.height;

            _kit.HelpText(new Rect(x, y, nameWidth + 2f, row.height), name, look);
            x += nameWidth + 10f;

            // A narrow window (MinWidth) puts the minus, the percent and the plus under the name.
            if (x + (2f * button) + valueWidth + 8f > row.xMax)
            {
                x = row.x;
                y += row.height + 2f;
                height += row.height + 2f;
            }

            if (_kit.HelpButton(new Rect(x, y, button, button), "-", sign, UWGuiTheme.Panel, UWGuiTheme.ButtonHover, UWGuiTheme.Text))
                newPercent = Mathf.Max(0, percent - OpacityStep);

            x += button + 4f;

            string value = percent.ToString(CultureInfo.InvariantCulture) + " %";

            _kit.HelpText(new Rect(x, y, valueWidth, row.height), value, sign);
            x += valueWidth + 4f;

            if (_kit.HelpButton(new Rect(x, y, button, button), "+", sign, UWGuiTheme.Panel, UWGuiTheme.ButtonHover, UWGuiTheme.Text))
                newPercent = Mathf.Min(100, percent + OpacityStep);

            if (newPercent != percent)
            {
                Settings.CombatLogOpacity = newPercent;
                Settings.Save();
            }

            return height;
        }

        /// <summary>The window's place: the kept one, else lower right above the bags' row; kept on the screen.</summary>
        private void Place()
        {
            if (_window.width <= 0f && !TryRead(Settings.CombatLogWindow, out _window))
                _window = new Rect(_kit.Width - DefaultWidth - 16f, UWGuiTheme.ReferenceHeight - DefaultHeight - 200f, DefaultWidth, DefaultHeight);

            float screenWidth = _kit.Width;
            float screenHeight = UWGuiTheme.ReferenceHeight;

            _window.width = Mathf.Clamp(_window.width, MinWidth, Mathf.Max(MinWidth, screenWidth - (2f * Margin)));
            _window.height = Mathf.Clamp(_window.height, MinHeight, Mathf.Max(MinHeight, screenHeight - (2f * Margin)));
            _window.x = Mathf.Clamp(_window.x, 0f, Mathf.Max(0f, screenWidth - _window.width));
            _window.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, screenHeight - _window.height));
        }

        /// <summary>The place and size into the settings, when a drag changed them.</summary>
        private void KeepPlace()
        {
            if (!_moved)
                return;

            _moved = false;
            Settings.CombatLogWindow = string.Join(" ",
                Mathf.RoundToInt(_window.x).ToString(CultureInfo.InvariantCulture),
                Mathf.RoundToInt(_window.y).ToString(CultureInfo.InvariantCulture),
                Mathf.RoundToInt(_window.width).ToString(CultureInfo.InvariantCulture),
                Mathf.RoundToInt(_window.height).ToString(CultureInfo.InvariantCulture));
            Settings.Save();
        }

        /// <summary>"x y w h" as kept; false for an empty or broken text.</summary>
        private static bool TryRead(string text, out Rect rect)
        {
            rect = default;

            if (string.IsNullOrEmpty(text))
                return false;

            string[] parts = text.Split(' ');
            float[] values = new float[4];

            if (parts.Length != 4)
                return false;

            for (int at = 0; at < 4; at++)
                if (!float.TryParse(parts[at], NumberStyles.Float, CultureInfo.InvariantCulture, out values[at]))
                    return false;

            rect = new Rect(values[0], values[1], values[2], values[3]);

            return rect.width > 0f && rect.height > 0f;
        }
    }
}
