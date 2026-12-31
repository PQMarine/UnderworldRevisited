using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// A SIGN CENTRED BY ITS INK: for the elements with a small circle - the minimap's + and -, the bags' numbers - a
    /// control that puts the sign exactly in the middle, whatever the font. A Text centres its line box, and every font
    /// lays its glyphs into the line its own way - a descenders' row, a spacing column, padding -, so a lone sign in a
    /// circle sits a little off, differently per font. This effect, on the Text, measures the glyphs the text
    /// generator drew and moves them so their middle lies on the rect's middle, in whole pixels. The
    /// generator's glyphs, not the mesh: the outline and shadow copies come before it and would pull
    /// the middle aside. For the original font the glyph quads are its lit pixels only (UWUiFonts),
    /// for a TrueType font Unity's quads with the same padding on every side.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class UWCentredGlyph : BaseMeshEffect
    {
        private Text _text;

        public override void ModifyMesh(VertexHelper helper)
        {
            if (!IsActive() || helper.currentVertCount == 0)
                return;

            if (_text == null)
                _text = GetComponent<Text>();

            TextGenerator generator = _text != null ? _text.cachedTextGenerator : null;

            if (generator == null || generator.vertexCount == 0)
                return;

            float unit = _text.pixelsPerUnit > 0f ? 1f / _text.pixelsPerUnit : 1f;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);

            foreach (UIVertex vertex in generator.verts)
            {
                Vector2 at = vertex.position * unit;

                min = Vector2.Min(min, at);
                max = Vector2.Max(max, at);
            }

            if (min.x > max.x)
                return;

            Vector2 shift = _text.rectTransform.rect.center - ((min + max) * 0.5f);

            // Whole pixels; a tie (odd ink in an even rect) goes left and down - rounded to the right a
            // 5-pixel "3" sits half a pixel right of its ring.
            shift = new Vector2(Mathf.Floor(shift.x + 0.49f), Mathf.Floor(shift.y + 0.49f));

            if (shift == Vector2.zero)
                return;

            UIVertex shifted = new UIVertex();

            for (int at = 0; at < helper.currentVertCount; at++)
            {
                helper.PopulateUIVertex(ref shifted, at);
                shifted.position += (Vector3)shift;
                helper.SetUIVertex(shifted, at);
            }
        }
    }
}
