using System.Collections.Generic;
using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Assembles the matching index atlas for a packed colour atlas - red channel the
    /// palette index, alpha channel the opacity. For the palette renderer, see
    /// UWShadePalette.
    ///
    /// THE SAME PACKING PASS. The index pieces are placed at exactly the spots the
    /// packing pass found for the colour pieces. That way the same UV rectangles apply to
    /// both atlases, and switching the render path is a pure texture swap - no
    /// recomputing of UVs, no risk that a second packing pass arranges things differently.
    ///
    /// Shared by the object and creature atlas, because both need the same
    /// procedure.
    /// </summary>
    public static class UWIndexAtlas
    {
        /// <summary>
        /// Builds the index atlas. packed is the fully packed colour atlas, rects are
        /// its UV rectangles in the same order as indexPieces.
        ///
        /// LINEAR, not sRGB, and point filtered - otherwise the index turns into a
        /// gamma-corrected in-between colour.
        /// </summary>
        public static Texture2D Assemble(Texture2D packed, List<Texture2D> indexPieces,
            Rect[] rects, string name)
        {
            if (packed == null || indexPieces == null || rects == null)
                return null;

            Texture2D atlas = new Texture2D(packed.width, packed.height,
                TextureFormat.RGBA32, false, true);

            atlas.name = name;
            atlas.filterMode = FilterMode.Point;
            atlas.wrapMode = TextureWrapMode.Clamp;

            // Empty space between the graphics stays transparent.
            atlas.SetPixels32(new Color32[packed.width * packed.height]);

            bool warned = false;

            for (int at = 0; at < indexPieces.Count && at < rects.Length; at++)
            {
                Texture2D piece = indexPieces[at];

                if (piece == null)
                    continue;

                int width = Mathf.RoundToInt(rects[at].width * packed.width);
                int height = Mathf.RoundToInt(rects[at].height * packed.height);

                // If the set does not fit into the permitted size, PackTextures shrinks
                // the pieces. Then the mapping no longer matches, and flying blind would be
                // worse than an empty area.
                if (width != piece.width || height != piece.height)
                {
                    if (!warned)
                    {
                        Debug.LogWarning(name
                            + ": packing pass shrank graphics - index atlas stays empty at these spots.");

                        warned = true;
                    }

                    continue;
                }

                atlas.SetPixels32(Mathf.RoundToInt(rects[at].x * packed.width),
                    Mathf.RoundToInt(rects[at].y * packed.height),
                    width, height, piece.GetPixels32());
            }

            atlas.Apply(false, false);

            return atlas;
        }
    }
}
