using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN HUD'S MESSAGES: above the flasks the
    /// last messages (IUWModernMessages), as many as the box has lines (UWModernLayout.MessageLines), colour codes
    /// turned into colours, [MORE] while the game waits for a page - or the original's scroll in
    /// their place (UWModernScroll), which draws and places itself. The box's dark back gives way to
    /// the part's generated back (UWModernPartBacks) where one is chosen.
    /// </summary>
    public class UWModernMessageBox : UWModernPart
    {
        private Image _messageBack;

        private Text _messages;

        /// <summary>The original's scroll (UWModernLayout.IsScrollShown), the HUD's.</summary>
        private readonly UWModernScroll _scroll;

        /// <summary>The least brightness a message colour keeps on the dark leather.</summary>
        private const float MessageColourLuma = 140f;

        /// <summary>The dark back's own alpha, faded with the newest line (GitHub issue 18).</summary>
        private const float BackAlpha = 0.55f;

        public UWModernMessageBox(UWModernHud hud, UWModernScroll scroll) : base(hud)
        {
            _scroll = scroll;
        }

        /// <summary>
        /// A TEXT WRAPPED AS THE BOX SHOWS IT: the box draws in its own font and wraps at its
        /// own width, so a page of lines wrapped in the pixel font would grow in it. Each paragraph (a line break of the text) laid
        /// out by the box's text at the box's width, cut into the rows it makes. Null without a box laid out yet.
        /// </summary>
        public System.Collections.Generic.List<string> WrapForBox(string text)
        {
            Text messageText = _messages;

            if (messageText == null || messageText.font == null || string.IsNullOrEmpty(text))
                return null;

            float width = ((RectTransform)messageText.transform).rect.width;

            if (width <= 1f)
                return null;

            System.Collections.Generic.List<string> lines = new System.Collections.Generic.List<string>();
            TextGenerationSettings settings = messageText.GetGenerationSettings(new Vector2(width, 0f));
            TextGenerator generator = new TextGenerator();

            settings.horizontalOverflow = HorizontalWrapMode.Wrap;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.richText = false;

            foreach (string paragraph in text.Replace("\r", string.Empty).Split('\n'))
            {
                if (paragraph.Length == 0)
                {
                    lines.Add(string.Empty);

                    continue;
                }

                generator.Populate(paragraph, settings);

                System.Collections.Generic.IList<UILineInfo> infos = generator.lines;

                for (int at = 0; at < infos.Count; at++)
                {
                    int start = Mathf.Clamp(infos[at].startCharIdx, 0, paragraph.Length);
                    int end = at + 1 < infos.Count ? Mathf.Clamp(infos[at + 1].startCharIdx, start, paragraph.Length) : paragraph.Length;

                    lines.Add(paragraph.Substring(start, end - start).TrimEnd());
                }
            }

            return lines;
        }

        /// <summary>Where the message box starts above the flasks (screen pixels from the bottom) -
        /// the rune panel (UWModernRunePanel) reaches down to here at most.</summary>
        public float LeftColumnBottom => _leftColumnBottom;

        private float _leftColumnBottom;

        /// <summary>The box's dark back is on (it has text, or the layout is edited).</summary>
        public bool IsBoxShown => _messageBack.enabled;

        /// <summary>The part's generated back lies in the dark box's place (UWModernPartBacks).</summary>
        public void HideBox()
        {
            _messageBack.enabled = false;
        }

        public override void Build(Transform root)
        {
            _messageBack = UWUiKit.CreateImage(root, "Message back", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Color(0.05f, 0.05f, 0.06f, BackAlpha));
            _messages = UWUiKit.CreateText(root, "Messages", new Vector2(0f, 0f), new Vector2(0f, 0f), TextAnchor.LowerLeft, UWModernPalette.HudText, UWUiKit.HudText);
        }

        /// <summary>The box's size and place at the UI's scale, and where the left column starts.</summary>
        public override void OnPixelScale(float pixelScale)
        {
            base.OnPixelScale(pixelScale);

            float scale = pixelScale;
            float margin = 6f * scale;
            int fontSize = FontSize;

            _messages.fontSize = fontSize;

            float messageWidth = Mathf.Min(Screen.width * 0.45f, fontSize * 36f);
            float messageHeight = fontSize * 1.35f * Modern.Layout.MessageLines + (2f * margin);
            float flaskRow = ((UWModernVitals.ShelfMargin + 42) * scale) + (fontSize * 1.5f) + margin;

            _leftColumnBottom = flaskRow;

            ((RectTransform)_messageBack.transform).anchoredPosition = new Vector2(margin, flaskRow);
            ((RectTransform)_messageBack.transform).sizeDelta = new Vector2(messageWidth, messageHeight);
            ((RectTransform)_messages.transform).anchoredPosition = new Vector2(2f * margin, flaskRow + margin);
            ((RectTransform)_messages.transform).sizeDelta = new Vector2(messageWidth - (2f * margin), messageHeight - (2f * margin));
        }

        protected override void UpdateFrame()
        {
            UpdateMessages();
            PlaceMessages();
        }

        /// <summary>The message box moves right of the rune panel while the panel covers it.</summary>
        private void PlaceMessages()
        {
            if (Modern.Layout.IsScrollShown)
                return;

            // Its own size and place (UWModernLayout); by default above the shelf, right of the rune
            // panel while that covers it.
            float scale = Modern.Layout.Scale(UWModernLayout.ElementEnum.Messages);
            float margin = 6f * _pixelScale * scale;
            int fontSize = Mathf.Max(9, Mathf.RoundToInt(FontSize * scale));
            float width = Mathf.Min(Screen.width * 0.45f, fontSize * 36f);
            float height = (fontSize * 1.35f * Modern.Layout.MessageLines) + (2f * margin);

            // As tall as its text needs at least - long lines wrap, and the font's lines are taller
            // than 1.35 of its size (else the text stands out over the box's top).
            _messages.fontSize = fontSize;
            ((RectTransform)_messages.transform).sizeDelta = new Vector2(width - (2f * margin), 10f);
            height = Mathf.Max(height, Mathf.Ceil(_messages.preferredHeight) + (2f * margin));

            float x = 6f * _pixelScale;
            float y = _leftColumnBottom;
            RectTransform back = (RectTransform)_messageBack.transform;
            RectTransform text = (RectTransform)_messages.transform;
            UWModernRunePanel runes = Modern.Runes;

            if (runes != null && runes.ScreenRect.width > 0f && !Modern.Layout.IsPlaced(UWModernLayout.ElementEnum.Messages))
            {
                Rect panel = runes.ScreenRect;

                if (panel.yMin < y + height && panel.yMax > y && panel.xMax > x)
                    x = Mathf.Round(panel.xMax + x);
            }

            Rect placed = PlaceAndReport(UWModernLayout.ElementEnum.Messages, new Rect(x, y, width, height));

            _messages.fontSize = fontSize;
            back.anchoredPosition = placed.position;
            back.sizeDelta = placed.size;
            text.anchoredPosition = placed.position + new Vector2(margin, margin);
            text.sizeDelta = placed.size - new Vector2(2f * margin, 2f * margin);

            // While the layout is edited the box shows, empty or not.
            if (Modern.Layout.IsEditing)
                _messageBack.enabled = true;
        }

        /// <summary>
        /// The last messages, as many as the box has lines (UWModernLayout.MessageLines). THE FADE (GitHub
        /// issue 18; the layout editor's "Fade out", UWUserSettings.ModernMessageFade): each line fades
        /// out that many seconds after it was written (UWMessageLogModel.LineAlpha), a gone line leaves the box,
        /// and the dark back fades with the newest. Nothing fades while the game waits for a page or while the
        /// layout is edited; typed input (a mantra, "Move how many?") keeps its own line while it runs, the older
        /// lines fade on. The modern mantra is typed in this box. The original's scroll never fades.
        /// </summary>
        private void UpdateMessages()
        {
            // The original's scroll instead, when switched on: it draws and places itself.
            if (_scroll != null && Modern.Layout.IsScrollShown)
            {
                _messages.enabled = false;
                _messageBack.enabled = false;
                _scroll.Update(Session.Messages, _pixelScale, new Vector2(6f * _pixelScale, _leftColumnBottom));
                return;
            }

            if (_scroll != null)
                _scroll.Hide();

            _messages.enabled = true;

            IUWModernMessages said = Session.Messages;
            System.Collections.Generic.IReadOnlyList<string> lines = said.Lines;
            System.Collections.Generic.IReadOnlyList<float> times = said.LineTimes;
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            int colour = 0;
            int fade = said.IsWaitingForPage || Modern.Layout.IsEditing ? 0 : _hud.Scene.Settings.ModernMessageFade;
            int prompt = said.PromptLine;
            float now = said.Now;
            float newest = 0f;
            bool any = false;

            // The list keeps more for the tall scroll; the box shows the newest of its lines.
            int first = lines != null ? Mathf.Max(0, lines.Count - Modern.Layout.MessageLines) : 0;

            for (int at = first; lines != null && at < lines.Count; at++)
            {
                float alpha = at != prompt && times != null && at < times.Count
                    ? UWMessageLogModel.LineAlpha(now - times[at], fade) : 1f;

                // The colour codes run on through a faded line, as through a shown one.
                if (alpha <= 0f)
                {
                    colour = UWMessageLogModel.ColourCodeAfter(lines[at], colour);
                    continue;
                }

                if (any)
                    text.Append('\n');

                any = true;
                newest = alpha;
                AppendColoured(text, UWFontRenderer.CleanText(lines[at]), ref colour, alpha);
            }

            // The input box at the one rate of both schemes (UWMessageLogModel.IsCursorOn).
            if (said.ShowsPromptCursor && UWMessageLogModel.IsCursorOn(said.Now))
                text.Append('_');

            if (said.IsWaitingForPage)
                text.Append("  ").Append(UWMessageLogModel.MoreMarkerText);

            _messages.text = text.ToString();
            _messageBack.enabled = text.Length > 0;

            Color back = _messageBack.color;

            back.a = BackAlpha * (any ? newest : 1f);
            _messageBack.color = back;
        }

        /// <summary>
        /// THE GAME'S COLOUR CODES in the messages ("\6Save Game Succeeded.\0"): a backslash and a digit switch the colour
        /// until the next code, across
        /// lines as in the original (UWTextRaster); the codes are never shown. The
        /// colours are the classic message box's (UWMessageLogModel.ColourIndices), 0 the modern
        /// text colour - on the dark leather the darker ones are lightened towards white until they
        /// read (Readable). Codes beyond the table leave the colour as it is.
        /// </summary>
        private void AppendColoured(System.Text.StringBuilder text, string line, ref int colour, float alpha)
        {
            // A fading line: the plain text colour with the line's alpha around it, every code's colour too.
            bool faded = alpha < 1f;

            if (faded)
            {
                Color plain = UWModernPalette.HudText;

                plain.a *= alpha;
                text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(plain)).Append('>');
            }

            bool open = OpenColour(text, colour, alpha);

            for (int at = 0; at < line.Length; at++)
            {
                if (!UWFont.IsColourCode(line, at))
                {
                    text.Append(line[at]);
                    continue;
                }

                int code = line[at + 1] - '0';

                at++;

                if (code >= UWMessageLogModel.ColourCodeCount || code == colour)
                    continue;

                if (open)
                    text.Append("</color>");

                colour = code;
                open = OpenColour(text, colour, alpha);
            }

            if (open)
                text.Append("</color>");

            if (faded)
                text.Append("</color>");
        }

        private bool OpenColour(System.Text.StringBuilder text, int colour, float alpha)
        {
            DataImport data = Session != null ? Session.Data : null;

            if (colour <= 0 || data == null || data.GameData.Palettes == null)
                return false;

            // The running game's log colours (the second game's own since UW2 plan stage U6 step 2b).
            int[] indices = UWMessageLogModel.ColourIndicesOf(data.GameData.Textures != null ? data.GameData.Textures.Game : UWGame.Uw1);

            if (colour >= indices.Length)
                return false;

            Color32 readableColour = Readable(UWScreenUi.GetColour(data.GameData.Palettes, 0, indices[colour]));

            if (alpha < 1f)
            {
                readableColour.a = (byte)Mathf.RoundToInt(readableColour.a * alpha);
                text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(readableColour)).Append('>');
            }
            else
                text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(readableColour)).Append('>');

            return true;
        }

        /// <summary>A colour lightened towards white until its brightness is MessageColourLuma (the
        /// classic red 91 becomes a soft red, the green 142 stays; the black of code 2 a grey).</summary>
        private static Color32 Readable(Color32 colour)
        {
            float luma = (0.299f * colour.r) + (0.587f * colour.g) + (0.114f * colour.b);

            if (luma >= MessageColourLuma)
                return colour;

            float towardsWhite = (MessageColourLuma - luma) / (255f - luma);

            return Color32.Lerp(colour, new Color32(255, 255, 255, 255), towardsWhite);
        }
    }
}
