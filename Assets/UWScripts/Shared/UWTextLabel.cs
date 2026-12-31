using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A text field that shows either the original font or a modern one.
    ///
    /// The original font is a texture (UWFontRenderer) held in a RawImage. For
    /// the modern font the same RawImage gets a child with a Unity Text that fills the
    /// area and shows the same lines in the same colours - just at
    /// screen resolution. Exactly one of the two is always visible. The choice applies to all
    /// fields at once (key F, see UWGameUI) and persists in settings.json (UWUserSettings). Reading
    /// the original font is tiring.
    ///
    /// THE LINES STAY THOSE OF THE ORIGINAL: wrapping still uses the metrics of
    /// font5x6p, and the modern font gets exactly the line spacing of the original font.
    /// That way line count, paging and click areas match in both fonts, and
    /// the modern font, which runs narrower, has room in every line.
    ///
    /// THE MODERN FONT IS LEXEND EXA (SIL Open Font License, see THIRD_PARTY_NOTICES.md): Unity's
    /// built-in font filled only about two thirds of a line the original font fills. Measured on a
    /// sample sentence against font5x6p (whose glyph widths already hold the gap, CharacterSpacing 0),
    /// both squeezed alike by the 4:3 frame: at the capital height of the original (5 of its 6 rows)
    /// Lexend Exa runs to 99 percent of the original's line length, the built-in font to about 70.
    /// So its size follows the capital height, not the line pitch (ModernSizePerPitch); the lines
    /// keep the original's pitch. Lexend Tera ran a fifth too wide.
    ///
    /// Every place that draws text calls SetText or SetLine with what it shows, and Hide to
    /// hide it - not RawImage.enabled, otherwise the switching would get mixed up.
    ///
    /// THE LABEL ASKS UWTextTextures FOR ITS PICTURE: it holds its text through a slot, compares
    /// each request with it and only asks the service when the text changed; it never destroys a
    /// texture, the service owns them, and it gives its text back when it goes.
    /// </summary>
    public class UWTextLabel : MonoBehaviour
    {
        private const string PrefsKey = "UWModernFont";

        /// <summary>Font size per unit of the original line pitch: font5x6p's capitals take 5 of
        /// its 6 rows, Lexend's capitals 0.7 of its size, so 5 / 6 / 0.7 = 1.19 - at the pitch of 6
        /// that is size 7.</summary>
        private const float ModernSizePerPitch = 5f / 6f / 0.7f;

        /// <summary>
        /// How much of its size one line of Lexend Exa inks from the top of an ascender to the bottom
        /// of a descender: 'l' reaches 740, 'g' and 'y' down to -230, of 1000 units (glyph boxes read
        /// from the font file). A line must not ink more than the original's pitch, or
        /// the descenders of one line run into the next line's ascenders (at size 7 on the pitch of 6
        /// the letters of neighbouring lines touch, and the [MORE] under the last line sticks out of
        /// the box). So the size is also held to pitch / 0.97 - 6 at the pitch of 6.
        /// </summary>
        private const float ModernInkPerSize = 0.97f;

        /// <summary>Line pitch per font size: what Unity uses for a value of 1,
        /// measured once.</summary>
        private static readonly Dictionary<int, float> s_linePitch = new Dictionary<int, float>();

        /// <summary>Modern font instead of the original font, for all fields.</summary>
        public static bool UseModernFont { get; private set; }

        /// <summary>Takes the font from the settings: with the language at the program's start, and when the settings were
        /// replaced.</summary>
        public static void Follow(UWUserSettings settings)
        {
            UseModernFont = settings.ModernFont;
        }

        /// <summary>The player chooses the font, saved at once.</summary>
        public static void ChooseModernFont(UWUserSettings settings, bool modern)
        {
            UseModernFont = modern;

            if (settings.ModernFont != modern)
            {
                settings.ModernFont = modern;
                settings.Save();
            }
        }

        private RawImage _image;
        private Text _text;
        private bool _shown;
        private bool _appliedModern;

        /// <summary>
        /// A FIELD ON A CANVAS OF SCREEN PIXELS (the modern scheme's Classic preset follows the font
        /// key F as the classic screen does; its message scroll lies on the modern HUD's canvas): the
        /// original's pixels it is shown at, down (UnitScale) and across
        /// (UnitScale times UnitAspect, the original's pixel proportion). The modern font is set at the
        /// size it has on the classic screen times UnitScale, so it is drawn sharp at that size, and
        /// squeezed across by UnitAspect as the classic frame squeezes it. 1 and 1 on the classic
        /// screen, whose canvas counts the original's pixels.
        /// </summary>
        public float UnitScale = 1f;

        public float UnitAspect = 1f;

        /// <summary>The original font whatever the font key says: the modern scheme's original pieces
        /// outside the Classic preset (UWModernScroll).</summary>
        public bool OriginalOnly;

        /// <summary>The modern font is shown now: the key's choice, unless the field keeps the original - which
        /// it does not in a language whose classic texts want the modern font (FollowLanguage).</summary>
        private bool UsesModernFont => UseModernFont && (!OriginalOnly || s_languageWantsModern);

        /// <summary>Which language last switched the font to modern by its rule (FollowLanguage).</summary>
        private const string LanguagePrefsKey = "UWModernFontLanguage";

        private static bool s_languageWantsModern;

        /// <summary>The language's CJK characters bold in the modern font (grammar.rule.classic.bold).</summary>
        private static bool s_languageBoldCjk;

        /// <summary>
        /// THE LANGUAGE'S CHOICE OF FONT (grammar.rule.classic.font modern; called by
        /// UWLanguage.Apply): an ideograph in the original font's six rows is not readable (the made-up
        /// Japanese xj in the game), so such a language switches the classic texts to
        /// the modern font ONCE, when it is chosen - the key F still switches back, and a restart keeps the
        /// player's choice (the language that did it is remembered; choosing another language forgets it, so
        /// choosing this one again switches again). The original pieces of the modern scheme (OriginalOnly)
        /// follow the key F then too.
        /// </summary>
        public static void FollowLanguage(UWUserSettings settings, string code, bool wantsModern, bool boldCjk)
        {
            s_languageWantsModern = wantsModern;
            s_languageBoldCjk = boldCjk;

            AdoptPrefs(settings);
            Follow(settings);

            string done = settings.ModernFontLanguage ?? string.Empty;

            if (!wantsModern)
            {
                if (done.Length > 0)
                {
                    settings.ModernFontLanguage = string.Empty;
                    settings.Save();
                }

                return;
            }

            if (done == code)
                return;

            settings.ModernFontLanguage = code;
            ChooseModernFont(settings, true);
            settings.Save();
        }

        /// <summary>
        /// The two notes Unity's PlayerPrefs held earlier (the registry on Windows) taken into
        /// settings.json once and deleted there (for the portable folder, UWUserFolder).
        /// </summary>
        private static void AdoptPrefs(UWUserSettings settings)
        {
            if (!PlayerPrefs.HasKey(PrefsKey) && !PlayerPrefs.HasKey(LanguagePrefsKey))
                return;

            if (PlayerPrefs.HasKey(PrefsKey))
                settings.ModernFont = PlayerPrefs.GetInt(PrefsKey, 0) != 0;

            if (PlayerPrefs.HasKey(LanguagePrefsKey))
                settings.ModernFontLanguage = PlayerPrefs.GetString(LanguagePrefsKey, string.Empty);

            settings.Save();
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.DeleteKey(LanguagePrefsKey);
            PlayerPrefs.Save();
        }

        /// <summary>The field for a RawImage - created the first time.</summary>
        public static UWTextLabel Get(RawImage image)
        {
            if (image == null)
                return null;

            UWTextLabel label = image.GetComponent<UWTextLabel>();

            if (label == null)
            {
                label = image.gameObject.AddComponent<UWTextLabel>();
                label._image = image;
            }

            return label;
        }

        /// <summary>Hides the field for a RawImage, if there is one.</summary>
        public static void Hide(RawImage image)
        {
            if (image == null)
                return;

            UWTextLabel label = image.GetComponent<UWTextLabel>();

            if (label != null)
                label.Hide();
            else
                image.enabled = false;
        }

        /// <summary>Whether the field is currently showing something - in whichever font.</summary>
        public bool IsShown
        {
            get { return _shown; }
        }

        /// <summary>The text shown, held from UWTextTextures.</summary>
        private readonly UWTextTextures.Slot _slot = new UWTextTextures.Slot();

        /// <summary>The modern font's settings of the last Set - a text set again unchanged with the
        /// same settings is only shown again (the weight and the stack counts are set every frame).</summary>
        private FontStyle _styleSet;

        private float _raiseSet;

        private float _shiftSet;

        private float _scaleSet = 1f;

        private float _aspectSet = 1f;

        /// <summary>One line in one colour each per request, reused - SetLine allocates nothing.</summary>
        private readonly string[] _oneLine = new string[1];

        private readonly Color32[] _oneColour = new Color32[1];

        /// <summary>
        /// Shows lines in the original font (pictured by UWTextTextures) and the same lines in the
        /// modern one. colours is the colour code table (Codes: \digit switches, across lines) or
        /// one colour per line (PerLine), see UWTextRaster; cursor adds the blinking input box behind
        /// the last line - as a "_" in the modern font. extraRaise moves the modern font up by so many
        /// canvas units on top of the measured capital gap, shiftRight to the right. Nothing to draw
        /// hides the field.
        /// </summary>
        public void SetText(UWFont font, IReadOnlyList<string> lines, int width, Color32[] colours,
            UWTextRaster.ColoursEnum colourMode, bool centred, FilterMode filter, bool cursor = false,
            FontStyle style = FontStyle.Normal, float extraRaise = ModernExtraRaise, float shiftRight = 0f)
        {
            UWTextTextures.Handle handle = _slot.Set(font, lines, width, colours, colourMode, centred, filter, cursor,
                out bool changed);

            if (handle == null)
            {
                Hide();
                return;
            }

            if (!changed && _image != null && _image.texture == handle.Texture && _styleSet == style
                && _raiseSet == extraRaise && _shiftSet == shiftRight && _scaleSet == UnitScale && _aspectSet == UnitAspect)
            {
                Show();
                return;
            }

            List<string> modernLines = new List<string>(handle.Lines);

            // The modern font gets the input box as a character.
            if (cursor)
                modernLines[modernLines.Count - 1] += "_";

            Set(font, handle.Texture, modernLines, handle.LineColours, centred, style, extraRaise, shiftRight);
        }

        /// <summary>One line in one colour (see SetText).</summary>
        public void SetLine(UWFont font, string text, int width, Color32 colour, bool centred, FilterMode filter,
            FontStyle style = FontStyle.Normal, float extraRaise = ModernExtraRaise, float shiftRight = 0f)
        {
            if (string.IsNullOrEmpty(text))
            {
                Hide();
                return;
            }

            _oneLine[0] = text;
            _oneColour[0] = colour;

            SetText(font, _oneLine, width, _oneColour, UWTextRaster.ColoursEnum.Codes, centred, filter, false, style,
                extraRaise, shiftRight);
        }

        /// <summary>The picture of the text shown (its size is the field's), or null.</summary>
        public Texture2D Picture => _slot.Current?.Texture;

        private void OnDestroy()
        {
            _slot.Release();
        }

        /// <summary>
        /// Shows lines. texture is the fully drawn original font (the RawImage
        /// gets it and its size), lines are the same lines for the modern font,
        /// colours their colours - one per line, or a single one for all. extraRaise moves the
        /// modern font up by so many canvas units on top of the measured capital gap, shiftRight
        /// to the right.
        /// </summary>
        private void Set(UWFont font, Texture2D texture, List<string> lines, List<Color32> colours,
            bool centred, FontStyle style, float extraRaise, float shiftRight)
        {
            _styleSet = style;
            _raiseSet = extraRaise;
            _shiftSet = shiftRight;
            _scaleSet = UnitScale;
            _aspectSet = UnitAspect;

            float scale = UnitScale > 0f ? UnitScale : 1f;
            float aspect = UnitAspect > 0f ? UnitAspect : 1f;

            if (_image == null)
                _image = GetComponent<RawImage>();

            if (texture == null || lines == null || lines.Count == 0)
            {
                Hide();
                return;
            }

            _image.texture = texture;
            ((RectTransform)_image.transform).sizeDelta = new Vector2(texture.width * scale * aspect, texture.height * scale);

            EnsureText();

            int pitch = font != null ? font.Height + UWFontRenderer.LineSpacing : 6;
            int size = Mathf.Max(1, Mathf.Min(Mathf.Min(Mathf.RoundToInt(pitch * ModernSizePerPitch),
                Mathf.FloorToInt(pitch / ModernInkPerSize)), GetWidthLimitedSize(font, _text)));

            _text.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * scale));
            _text.fontStyle = style;
            _text.alignment = centred ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            _text.lineSpacing = GetLineSpacing(_text, pitch * scale);
            _text.text = BuildRichText(lines, colours);

            // THE CAPITALS START WHERE THE ORIGINAL'S DO: Unity puts the first line under the font's
            // full ascender, which in Lexend leaves a third of the size empty above the capitals. The
            // text moves up by that gap minus the original's own blank rows above its capitals.
            float shift = GetCapitalTopGap(_text) - ((GetOriginalCapitalTop(font) - extraRaise) * scale);
            RectTransform textRect = (RectTransform)_text.transform;

            // Squeezed across from the field's left edge (UnitAspect); as wide as the field before it.
            textRect.pivot = aspect != 1f ? new Vector2(0f, 1f) : new Vector2(0.5f, 0.5f);
            textRect.localScale = new Vector3(aspect, 1f, 1f);
            textRect.offsetMin = new Vector2(shiftRight * scale * aspect, shift);
            textRect.offsetMax = new Vector2((shiftRight * scale * aspect) + ((1f / aspect) - 1f) * texture.width * scale * aspect, shift);

            _shown = true;
            Apply();
        }

        /// <summary>The correction on top of the measured capital gap, judged by eye in canvas units
        /// (on the message scroll): the text lines sit best half a unit LOWER, the [MORE] marker
        /// half a unit HIGHER (MoreMarkerRaise) - one value for both left either the lines too high
        /// or the marker too low.</summary>
        public const float ModernExtraRaise = -0.5f;

        public const float MoreMarkerRaise = 0.5f;

        private static TextGenerator s_capitalProbe;

        /// <summary>The scale the capital gap is measured at - see GetCapitalTopGap.</summary>
        private const float CapitalProbeScale = 16f;

        /// <summary>How far below the top of its area the modern font draws the top of a capital,
        /// in canvas units - asked of Unity's own text generator with the field's settings.</summary>
        private static float GetCapitalTopGap(Text text)
        {
            if (s_capitalProbe == null)
                s_capitalProbe = new TextGenerator();

            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(1000f, 1000f));

            settings.pivot = new Vector2(0f, 1f);
            settings.textAnchor = TextAnchor.UpperLeft;
            settings.richText = false;

            // A FIXED, FINE SCALE: the canvas' own factor is not settled on the first frames, and at
            // a factor near 1 the generator rounds a 7 point glyph to whole pixels - so the first
            // measurement of a field would differ from every later one.
            settings.scaleFactor = CapitalProbeScale;
            settings.generationExtents = new Vector2(1000f, 1000f) * CapitalProbeScale;

            if (!s_capitalProbe.PopulateWithErrors("H", settings, text.gameObject))
                return 0f;

            IList<UIVertex> vertices = s_capitalProbe.verts;

            if (vertices.Count == 0)
                return 0f;

            float top = float.MinValue;

            foreach (UIVertex vertex in vertices)
                top = Mathf.Max(top, vertex.position.y);

            // The generator works in screen pixels; the Text divides by the same factor.
            float scale = settings.scaleFactor > 0f ? settings.scaleFactor : 1f;

            return Mathf.Max(0f, -top / scale);
        }

        /// <summary>A sentence both fonts are measured on for the width limit.</summary>
        private const string WidthSample = "The quick brown fox jumps over the lazy dog. Welcome to the Stygian Abyss, Avatar!";

        /// <summary>The size the width is measured at - see GetWidthLimitedSize.</summary>
        private const int WidthProbeSize = 100;

        /// <summary>Per original font: the largest modern size whose line is no longer than the
        /// original's, or int.MaxValue where the font cannot be measured.</summary>
        private static readonly Dictionary<UWFont, int> s_widthLimitedSize = new Dictionary<UWFont, int>();

        /// <summary>
        /// THE MODERN LINE NO WIDER THAN THE ORIGINAL'S. The size from the capital height
        /// (ModernSizePerPitch) was measured on font5x6p, where Lexend at that size fills 99 percent
        /// of the line. FONTBIG (cutscenes, main menu, map) is narrower for its height - 626 units
        /// for the sample against 370 of font5x6p at more than twice the capital height (11 rows
        /// against 5) - so the same rule would draw its lines about half again as long as the
        /// original's, past the wrapping that still follows the original's metrics. The width rule
        /// gives the size at which the sample sentence is exactly as long in both fonts; the smaller
        /// of the two sizes is used, so font5x6p keeps its size 7.
        ///
        /// Fonts without all glyphs of the sample (FONT4X5P, FONTBUTN: digits and capitals only)
        /// cannot be measured this way and keep the height rule.
        /// </summary>
        private static int GetWidthLimitedSize(UWFont font, Text text)
        {
            if (font == null || !font.IsLoaded)
                return int.MaxValue;

            if (s_widthLimitedSize.TryGetValue(font, out int cached))
                return cached;

            int size = int.MaxValue;
            bool complete = true;

            foreach (char letter in WidthSample)
            {
                if (letter != ' ' && (!font.TryGetGlyph(letter, out UWFont.Glyph glyph) || glyph.Width <= 0))
                {
                    complete = false;
                    break;
                }
            }

            if (complete)
            {
                int original = font.MeasureText(WidthSample, 0, UWFontRenderer.CharacterSpacing);

                TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(100000f, 1000f));

                settings.fontSize = WidthProbeSize;
                settings.fontStyle = FontStyle.Normal;
                settings.richText = false;
                settings.scaleFactor = 1f;

                float modern = new TextGenerator().GetPreferredWidth(WidthSample, settings);

                if (original > 0 && modern > 0f)
                    size = Mathf.RoundToInt(WidthProbeSize * original / modern);

                // Once per font.
                Debug.Log("UWTextLabel: modern font for a " + font.Height + " row font limited to size "
                    + size + " by width (sample " + original + " original, " + modern.ToString("0")
                    + " modern at " + WidthProbeSize + ").");
            }

            s_widthLimitedSize[font] = size;

            return size;
        }

        /// <summary>The blank rows above a capital in the original font (the first row of 'H'
        /// that holds a pixel).</summary>
        private static int GetOriginalCapitalTop(UWFont font)
        {
            if (font == null || !font.TryGetGlyph('H', out UWFont.Glyph glyph)
                || glyph.Pixels == null || glyph.Width <= 0)
                return 0;

            for (int row = 0; row < font.Height; row++)
            {
                for (int column = 0; column < glyph.Width; column++)
                {
                    int at = (row * glyph.Width) + column;

                    if (at < glyph.Pixels.Length && glyph.Pixels[at] != 0)
                        return row;
                }
            }

            return 0;
        }

        public void Hide()
        {
            _shown = false;
            Apply();
        }

        /// <summary>Shows again whatever was last set.</summary>
        public void Show()
        {
            if (_image == null)
                _image = GetComponent<RawImage>();

            if (_image == null || _image.texture == null)
                return;

            _shown = true;
            Apply();
        }

        private void LateUpdate()
        {
            if (_shown && _appliedModern != UsesModernFont)
                Apply();
        }

        private void Apply()
        {
            if (_image == null)
                _image = GetComponent<RawImage>();

            bool modern = UsesModernFont;

            _appliedModern = modern;

            if (_image != null)
                _image.enabled = _shown && !modern;

            if (_text != null)
                _text.enabled = _shown && modern;
        }

        private void EnsureText()
        {
            if (_text != null)
                return;

            GameObject fontObject = new GameObject("Modern Font", typeof(RectTransform), typeof(Text));
            fontObject.transform.SetParent(transform, false);

            // The whole area of the RawImage - that way position and lines match.
            RectTransform rect = (RectTransform)fontObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _text = fontObject.GetComponent<Text>();
            // The modern font, and the interface font if it is missing.
            _text.font = UWInterfaceFont.ModernOrInterface;
            _text.supportRichText = true;
            _text.horizontalOverflow = HorizontalWrapMode.Overflow;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            _text.raycastTarget = false;
            _text.color = Color.white;
            _text.enabled = false;
        }

        /// <summary>
        /// The line spacing at which a line of the modern font becomes exactly as tall as
        /// one of the original font. Measured rather than estimated: Unity itself says how tall
        /// one and how tall two lines are at spacing 1.
        /// </summary>
        private static float GetLineSpacing(Text text, float pitch)
        {
            float natural;

            if (!s_linePitch.TryGetValue(text.fontSize, out natural))
            {
                string shownText = text.text;
                float spacing = text.lineSpacing;

                text.lineSpacing = 1f;
                text.text = "Ag";
                float one = text.preferredHeight;
                text.text = "Ag\nAg";
                float two = text.preferredHeight;

                text.text = shownText;
                text.lineSpacing = spacing;

                natural = two - one;

                if (natural <= 0f)
                    natural = text.fontSize;

                s_linePitch[text.fontSize] = natural;
            }

            return pitch / natural;
        }

        /// <summary>The colour codes of the game texts (see UWFont.IsColourCode) do not belong in
        /// the modern font; their colour comes per line from colours.</summary>
        private static string StripColourCodes(string text)
        {
            if (text.IndexOf('\\') < 0)
                return text;

            System.Text.StringBuilder clean = new System.Text.StringBuilder(text.Length);

            for (int at = 0; at < text.Length; at++)
            {
                if (UWFont.IsColourCode(text, at))
                {
                    at++;
                    continue;
                }

                clean.Append(text[at]);
            }

            return clean.ToString();
        }

        private static string BuildRichText(List<string> lines, List<Color32> colours)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                if (lineIndex > 0)
                    text.Append('\n');

                Color32 colour = colours == null || colours.Count == 0
                    ? new Color32(255, 255, 255, 255)
                    : colours[lineIndex < colours.Count ? lineIndex : colours.Count - 1];

                // Unity Text treats angle brackets as markup; they do not occur in the game
                // text, but the names of save games could contain some (UWRichText.Escape, the one
                // rule for every rich text).
                // A LINE BREAK INSIDE A LINE draws nothing in the original font, which has no glyph for
                // it, but Unity breaks the line there - an extra line that would push [MORE] out of the
                // box (for example Ketchaval's "the Gray tribe.\n Years ago,"). The lines
                // are already wrapped, so it goes.
                string line = UWRichText.Escape(StripColourCodes(lines[lineIndex] ?? string.Empty).Replace("\r", string.Empty)
                    .Replace("\n", string.Empty));

                text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGBA(colour)).Append('>')
                    .Append(s_languageBoldCjk ? BoldCjk(line) : line).Append("</color>");
            }

            return text.ToString();
        }

        /// <summary>
        /// THE CJK CHARACTERS BOLD (grammar.rule.classic.bold): each run of Chinese, Japanese or
        /// Korean characters in a bold tag, the rest as it is - Unity takes the bold face of the installed
        /// font that draws them, or thickens the regular one. A regular CJK face fades on the original's
        /// stone at character creation (the made-up xj); Lexend Exa's digits beside
        /// it are heavy enough. The line is escaped already, so the tags are the only markup in it.
        /// </summary>
        private static string BoldCjk(string line)
        {
            System.Text.StringBuilder text = null;
            bool inCjk = false;

            for (int at = 0; at < line.Length; at++)
            {
                bool cjk = UWLanguageFont.IsCjk(line[at]);

                if (cjk != inCjk)
                {
                    text = text ?? new System.Text.StringBuilder(line.Substring(0, at));
                    text.Append(cjk ? "<b>" : "</b>");
                    inCjk = cjk;
                }

                text?.Append(line[at]);
            }

            if (text == null)
                return line;

            if (inCjk)
                text.Append("</b>");

            return text.ToString();
        }
    }
}
