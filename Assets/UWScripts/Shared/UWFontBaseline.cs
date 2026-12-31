using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// EVERY TEXT ON THE MODERN FONT'S LINE, WHATEVER ITS FONT. Each font lays its
    /// glyphs into the line its own way, so the same text in another font would sit a little higher or lower
    /// in its rect - and the parts' places are tuned to the modern font. UWUiFonts gives this effect to
    /// every text of the modern interface; while a text shows another font than its modern one
    /// (Reference), it moves the glyphs up or down so that THE CAPITALS stand where the modern
    /// font's would in the same rect: the same middle for a middle anchor, the same top for an upper,
    /// the same baseline for a lower one. Measured once per font, size, anchor and rect height on an
    /// "H" - never on the text itself, which would make a line jump with its letters ("bag" against
    /// "Pack"). Whole pixels, a tie going down. A lone sign in a disc is centred by its ink instead
    /// (UWCentredGlyph); the horizontal place stays the generator's.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class UWFontBaseline : BaseMeshEffect
    {
        /// <summary>The font the part chose for the text - the line every other font is put on.</summary>
        public Font Reference;

        private Text _text;

        private static readonly Dictionary<(Font, Font, int, int, int, float), float> s_shifts = new Dictionary<(Font, Font, int, int, int, float), float>();

        private static readonly TextGenerator s_generator = new TextGenerator();

        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive() || helper.currentVertCount == 0 || Reference == null)
                return;

            if (_text == null)
                _text = GetComponent<Text>();

            if (_text == null || _text.font == null || _text.font == Reference)
                return;

            float shift = Shift(_text);

            if (shift == 0f)
                return;

            UIVertex vertex = new UIVertex();

            for (int at = 0; at < helper.currentVertCount; at++)
            {
                helper.PopulateUIVertex(ref vertex, at);
                vertex.position.y += shift;
                helper.SetUIVertex(vertex, at);
            }
        }

        private float Shift(Text text)
        {
            Rect rect = text.rectTransform.rect;
            (Font, Font, int, int, int, float) key = (text.font, Reference, text.fontSize, (int)text.alignment, Mathf.RoundToInt(rect.height),
                text.lineSpacing);

            if (s_shifts.TryGetValue(key, out float cached))
                return cached;

            TextGenerationSettings settings = text.GetGenerationSettings(rect.size);

            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            settings.richText = false;

            if (!Capitals(settings, text.font, out float bottom, out float top)
                || !Capitals(settings, Reference, out float referenceBottom, out float referenceTop))
            {
                s_shifts[key] = 0f;
                return 0f;
            }

            float shift;

            switch (text.alignment)
            {
                case TextAnchor.UpperLeft:
                case TextAnchor.UpperCenter:
                case TextAnchor.UpperRight:
                    shift = referenceTop - top;
                    break;

                case TextAnchor.LowerLeft:
                case TextAnchor.LowerCenter:
                case TextAnchor.LowerRight:
                    shift = referenceBottom - bottom;
                    break;

                default:
                    shift = ((referenceBottom + referenceTop) - (bottom + top)) * 0.5f;
                    break;
            }

            shift = Mathf.Floor(shift + 0.49f);
            s_shifts[key] = shift;

            return shift;
        }

        /// <summary>Where an "H" in this font stands in the rect: its bottom (the baseline) and top.</summary>
        private static bool Capitals(TextGenerationSettings settings, Font font, out float bottom, out float top)
        {
            bottom = 0f;
            top = 0f;
            settings.font = font;

            if (!s_generator.PopulateWithErrors("H", settings, null) || s_generator.vertexCount < 4)
                return false;

            bottom = float.MaxValue;
            top = float.MinValue;

            foreach (UIVertex vertex in s_generator.verts)
            {
                bottom = Mathf.Min(bottom, vertex.position.y);
                top = Mathf.Max(top, vertex.position.y);
            }

            // A TrueType font's glyph quads carry a pixel of padding all round; the original font's are
            // its lit pixels exactly (UWUiFonts).
            if (font.dynamic)
            {
                bottom += 1f;
                top -= 1f;
            }

            return top > bottom;
        }
    }
}
