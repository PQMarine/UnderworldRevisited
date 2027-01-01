using System.Collections.Generic;
using UnityEngine;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE HELP'S LISTS ON THE KIT: IUWHelpFlow laid out top to bottom
    /// with UWKitRows' help pieces - the sizes are UWGuiTheme's help
    /// measures, the room is Space, the headings' margins are taken together with their neighbours' (the larger of the two, room given by Space not counted), each line as high as its
    /// text wrapped at the list's width.
    ///
    /// SIZED BY TEXT: a stat row whose label and value do not fit side by side
    /// puts its value on a line of its own below, and a fold-out's text wraps inside its button, so a longer
    /// language (-language pseudo) or a narrow help does not run texts into each other.
    /// </summary>
    public sealed class UWHelpKitFlow : IUWHelpFlow
    {
        private readonly UWKitRows _kit;

        private float _left;

        private float _width;

        private float _y;

        private float _bottom;

        /// <summary>The bottom margin of the last entry that counts for margins (GUILayout collapses the
        /// margins between neighbours to the larger one).</summary>
        private int _lastMargin;

        private bool _first;

        public UWHelpKitFlow(UWKitRows kit)
        {
            _kit = kit;
        }

        /// <summary>The kit's pieces, for a tab's own drawing (the map, the manual, the notes).</summary>
        public UWKitRows Kit => _kit;

        /// <summary>Where the next entry goes.</summary>
        public float Y => _y;

        public float Left => _left;

        public float Width => _width;

        /// <summary>Where the last switch or text area stands on the screen (UWKitRows.OnScreen).</summary>
        public Rect LastInput { get; private set; }

        /// <summary>Starts a list at the top-left corner, width wide; bottom is where the room ends
        /// (for Rest).</summary>
        public void Begin(float left, float top, float width, float bottom)
        {
            _left = left;
            _y = top;
            _width = width;
            _bottom = bottom;
            _lastMargin = 0;
            _first = true;
        }

        // ------------------------------------------------- The looks

        /// <summary>UWGuiTheme.Help's looks as the kit's: Text (15, wrapped, the tags read), DimText (13),
        /// Heading (20, bold, accent) and SubHeading (16, bold, accent).</summary>
        public static UWKitRows.HelpLook Look(UWHelpLookEnum look)
        {
            switch (look)
            {
                case UWHelpLookEnum.Dim:
                    return MakeLook(UWGuiTheme.HelpDimSize, UWGuiTheme.DimText, false);

                case UWHelpLookEnum.Heading:
                    return MakeLook(UWGuiTheme.HelpHeadingSize, UWGuiTheme.Accent, true);

                case UWHelpLookEnum.SubHeading:
                    return MakeLook(UWGuiTheme.HelpSubHeadingSize, UWGuiTheme.Accent, true);

                default:
                    return MakeLook(UWGuiTheme.HelpTextSize, UWGuiTheme.Text, false);
            }
        }

        private static UWKitRows.HelpLook MakeLook(int size, Color colour, bool bold)
        {
            return new UWKitRows.HelpLook { Size = size, Colour = colour, Anchor = TextAnchor.UpperLeft, Wraps = true, Bold = bold, Rich = true };
        }

        /// <summary>A look on one line (the stat rows' Label and Value, Centred).</summary>
        public static UWKitRows.HelpLook OneLine(UWHelpLookEnum look, TextAnchor anchor)
        {
            UWKitRows.HelpLook lineLook = Look(look);

            lineLook.Wraps = false;
            lineLook.Anchor = anchor;

            return lineLook;
        }

        /// <summary>The fold-outs' and the tabs' text (Tab, Foldout): one line, centred.</summary>
        public static UWKitRows.HelpLook ButtonLook(int size)
        {
            return new UWKitRows.HelpLook { Size = size, Colour = UWGuiTheme.Text, Anchor = TextAnchor.MiddleCenter, Rich = true };
        }

        // ------------------------------------------------- Placing

        /// <summary>The next entry's top, by GUILayout's rule: the larger of the last entry's bottom margin
        /// and this one's top margin between them (none above the first); then the entry's height.</summary>
        private float Place(int marginTop, int marginBottom, float height)
        {
            if (_first)
                _first = false;
            else
                _y += Mathf.Max(_lastMargin, marginTop);

            float top = _y;

            _y += height;
            _lastMargin = marginBottom;

            return top;
        }

        /// <summary>A strip of the list height high, for a tab's own pieces (the manual's arrows).</summary>
        public Rect Take(float height)
        {
            return new Rect(_left, Place(0, 0, height), _width, height);
        }

        /// <summary>The room left below the list (GUILayoutUtility.GetRect expanding: the map, the page,
        /// the notes).</summary>
        public Rect Rest()
        {
            float top = Place(0, 0, 0f);

            return new Rect(_left, top, _width, Mathf.Max(0f, _bottom - top));
        }

        // ------------------------------------------------- IUWHelpFlow

        public void Line(string text, UWHelpLookEnum look)
        {
            UWKitRows.HelpLook lineLook = Look(look);
            float height = _kit.HelpTextHeight(text, lineLook, _width);
            bool sub = look == UWHelpLookEnum.SubHeading;
            float top = Place(sub ? UWGuiTheme.HelpSubHeadingMarginTop : 0, sub ? UWGuiTheme.HelpSubHeadingMarginBottom : 0, height);

            _kit.HelpText(new Rect(_left, top, _width, height), text, lineLook);
        }

        /// <summary>GUILayout.Space: room that does not count for the margins.</summary>
        public void Space(float units)
        {
            _y += units;
        }

        public void StatRow(string label, string value)
        {
            UWKitRows.HelpLook labelLook = OneLine(UWHelpLookEnum.Text, TextAnchor.UpperLeft);
            UWKitRows.HelpLook valueLook = OneLine(UWHelpLookEnum.Text, TextAnchor.UpperRight);
            string accentedValue = UWHelpFlowText.Accent(value);
            float line = _kit.HelpTextHeight(label, labelLook, _width);
            bool beside = _kit.HelpTextWidth(label, labelLook) + UWDataImport.UWData.UWRowSizing.Margin
                + _kit.HelpTextWidth(accentedValue, valueLook) <= _width;
            float top = Place(0, 0, beside ? line : 2f * line);

            _kit.HelpText(new Rect(_left, top, _width, line), label, labelLook);
            _kit.HelpText(new Rect(_left, beside ? top : top + line, _width, line), accentedValue, valueLook);
        }

        public bool Fold(string text)
        {
            UWKitRows.HelpLook look = ButtonLook(UWGuiTheme.HelpFoldoutSize);
            float inner = Mathf.Max(1f, _width - (2f * UWGuiTheme.HelpFoldoutPaddingX));

            look.Wraps = _kit.HelpTextWidth(text, look) > inner;

            float height = _kit.HelpTextHeight(text, look, inner) + (2f * UWGuiTheme.HelpFoldoutPaddingY);
            Rect rect = new Rect(_left, Place(0, 0, height), _width, height);

            return _kit.HelpButton(rect, text, look, UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text);
        }

        /// <summary>The title from the left behind its sign, wrapped inside the button before the mark.</summary>
        public bool TitleRow(string title, string mark, bool isOpen, bool isDimmed)
        {
            const float SignWidth = 16f;
            float textLeft = UWGuiTheme.HelpFoldoutPaddingX + SignWidth;
            UWKitRows.HelpLook markLook = OneLine(UWHelpLookEnum.Dim, TextAnchor.MiddleRight);
            float markWidth = mark == null ? 0f : Mathf.Ceil(_kit.HelpTextWidth(mark, markLook)) + UWGuiTheme.HelpFoldoutPaddingX;
            float textWidth = Mathf.Max(1f, _width - textLeft - markWidth - UWGuiTheme.HelpFoldoutPaddingX);
            UWKitRows.HelpLook look = MakeLook(UWGuiTheme.HelpTextSize, isDimmed ? UWGuiTheme.DimText : UWGuiTheme.Accent, true);
            float textHeight = _kit.HelpTextHeight(title, look, textWidth);
            float height = textHeight + (2f * UWGuiTheme.HelpFoldoutPaddingY);
            float top = Place(0, 0, height);
            bool pressed = _kit.HelpButton(new Rect(_left, top, _width, height), string.Empty, ButtonLook(UWGuiTheme.HelpFoldoutSize),
                UWGuiTheme.Panel, UWGuiTheme.Hover, UWGuiTheme.Text);

            _kit.HelpText(new Rect(_left + UWGuiTheme.HelpFoldoutPaddingX, top + UWGuiTheme.HelpFoldoutPaddingY, SignWidth, textHeight),
                isOpen ? "-" : "+", look);
            _kit.HelpText(new Rect(_left + textLeft, top + UWGuiTheme.HelpFoldoutPaddingY, textWidth, textHeight), title, look);

            if (mark != null)
                _kit.HelpText(new Rect(_left + _width - markWidth, top, markWidth - UWGuiTheme.HelpFoldoutPaddingX, height), mark, markLook);

            return pressed;
        }

        /// <summary>The switch takes the click on its box and its text, not on the whole row.</summary>
        public bool Tick(string text, bool value)
        {
            const float Height = 24f;
            float width = Mathf.Min(_width, _kit.ToggleWidth(text, UWGuiTheme.HelpTextSize));

            Rect rect = new Rect(_left, Place(0, 0, Height), width, Height);

            LastInput = _kit.OnScreen(rect);

            return _kit.Toggle(rect, value, text, UWGuiTheme.HelpTextSize);
        }

        public string TextArea(string name, string text, out bool closes)
        {
            const float LeastHeight = 52f;
            UWKitRows.HelpLook look = Look(UWHelpLookEnum.Text);

            // As typed: no tags read.
            look.Rich = false;

            float top = Place(0, 0, 0f);
            string typed = _kit.GrowingTextArea(new Rect(_left, top, _width, LeastHeight), name, text, look, UWGuiTheme.HelpNotesPadding,
                out float height);

            _y += height;
            LastInput = _kit.OnScreen(new Rect(_left, top, _width, height));
            closes = _kit.TabIn(name);

            return typed;
        }

        /// <summary>The warning's ground, frame and text: the same in every theme, so that it stands out from all of
        /// them.</summary>
        private static readonly Color s_warningGround = new Color(0.42f, 0.06f, 0.05f, 1f);

        private static readonly Color s_warningFrame = new Color(0.95f, 0.25f, 0.18f, 1f);

        private static readonly Color s_warningText = new Color(1f, 0.95f, 0.9f, 1f);

        public void Warning(string title, IReadOnlyList<string> lines)
        {
            const float Frame = 2f;
            const float Padding = 12f;
            const float LineGap = 5f;
            float textWidth = Mathf.Max(1f, _width - (2f * Padding));
            UWKitRows.HelpLook titleLook = MakeLook(UWGuiTheme.HelpHeadingSize, s_warningText, true);
            UWKitRows.HelpLook lineLook = MakeLook(UWGuiTheme.HelpTextSize, s_warningText, false);
            float titleHeight = _kit.HelpTextHeight(title, titleLook, textWidth);
            float height = titleHeight + (2f * Padding);

            foreach (string line in lines)
                height += LineGap + _kit.HelpTextHeight(line, lineLook, textWidth);

            Rect box = new Rect(_left, Place(0, 0, height), _width, height);
            float top = box.y + Padding;

            _kit.Fill(box, s_warningFrame);
            _kit.Fill(new Rect(box.x + Frame, box.y + Frame, box.width - (2f * Frame), box.height - (2f * Frame)), s_warningGround);
            _kit.HelpText(new Rect(box.x + Padding, top, textWidth, titleHeight), title, titleLook);
            top += titleHeight;

            foreach (string line in lines)
            {
                float lineHeight = _kit.HelpTextHeight(line, lineLook, textWidth);

                top += LineGap;
                _kit.HelpText(new Rect(box.x + Padding, top, textWidth, lineHeight), line, lineLook);
                top += lineHeight;
            }
        }

        /// <summary>The rune pictures 22 units square, 3 apart (the Icon style's margin), then 8 and the
        /// margin before the text - GUILayout's horizontal row; the row as high as the taller of the two.</summary>
        public bool RuneRow(IReadOnlyList<Texture2D> icons, string text, bool clickable)
        {
            const float Size = UWHelpFlowText.RuneIconSize;
            float pitch = Size + UWGuiTheme.HelpIconMarginRight;
            float textLeft = (icons.Count * pitch) + UWHelpFlowText.RuneTextGap;
            float textWidth = Mathf.Max(1f, _width - textLeft);
            UWKitRows.HelpLook look = Look(UWHelpLookEnum.Text);
            float textHeight = _kit.HelpTextHeight(text, look, textWidth);
            float height = Mathf.Max(Size, textHeight);
            float top = Place(0, 0, height);

            for (int at = 0; at < icons.Count; at++)
            {
                Texture2D icon = icons[at];

                if (icon != null)
                    _kit.Picture(Fit(new Rect(_left + (at * pitch), top, Size, Size), icon), icon);
            }

            _kit.HelpText(new Rect(_left + textLeft, top, textWidth, textHeight), text, look);

            return clickable && _kit.PressedIn(new Rect(_left, top, _width, height));
        }

        public void KeyRow(string keys, string text)
        {
            const float KeyWidth = UWHelpFlowText.ControlsKeyWidth;
            UWKitRows.HelpLook look = Look(UWHelpLookEnum.Text);
            float textWidth = Mathf.Max(1f, _width - KeyWidth);
            float keysHeight = _kit.HelpTextHeight(keys, look, KeyWidth);
            float textHeight = _kit.HelpTextHeight(text, look, textWidth);
            float top = Place(0, 0, Mathf.Max(keysHeight, textHeight));

            _kit.HelpText(new Rect(_left, top, KeyWidth, keysHeight), keys, look);
            _kit.HelpText(new Rect(_left + KeyWidth, top, textWidth, textHeight), text, look);
        }

        /// <summary>The glyphs from the column's left, centred in the row's height; the text beside them
        /// centred on them (TextMiddle, at least a glyph high).</summary>
        public void GlyphRow(IReadOnlyList<Texture2D> glyphs, string text)
        {
            const float KeyWidth = UWHelpFlowText.ControlsKeyWidth;
            const float Glyph = UWHelpFlowText.ControlsGlyphSize;
            UWKitRows.HelpLook look = Look(UWHelpLookEnum.Text);
            float textWidth = Mathf.Max(1f, _width - KeyWidth);
            float height = Mathf.Max(Glyph, _kit.HelpTextHeight(text, look, textWidth));
            float top = Place(0, 0, height);

            for (int at = 0; at < glyphs.Count; at++)
            {
                if (glyphs[at] != null)
                    _kit.Picture(new Rect(_left + (at * Glyph), top + ((height - Glyph) / 2f), Glyph, Glyph), glyphs[at]);
            }

            look.Anchor = TextAnchor.MiddleLeft;
            _kit.HelpText(new Rect(_left + KeyWidth, top, textWidth, height), text, look);
        }

        /// <summary>A picture inside a square as large as it fits keeping its sides (ScaleMode.ScaleToFit).</summary>
        private static Rect Fit(Rect rect, Texture texture)
        {
            if (texture.width <= 0 || texture.height <= 0)
                return rect;

            float scale = Mathf.Min(rect.width / texture.width, rect.height / texture.height);
            float width = texture.width * scale;
            float height = texture.height * scale;

            return new Rect(rect.x + ((rect.width - width) / 2f), rect.y + ((rect.height - height) / 2f), width, height);
        }
    }
}
