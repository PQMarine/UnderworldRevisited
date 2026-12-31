using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Packs the object graphics from OBJECTS.GR, DOORS.GR, TMOBJ.GR and TMFLAT.GR into one
    /// shared texture.
    /// </summary>
    public static class UWObjectAtlasBuilder
    {
        /// <summary>Border between the graphics so that nothing bleeds in when filtering.</summary>
        private const int Padding = 2;

        private const int MaxAtlasSize = 4096;

        /// <summary>Edge length of the 256 palette colour swatches (UWObjectAtlas.PaletteSwatchSource).
        /// Larger than 1x1 so that nothing bleeds in from the neighbouring pixel even with
        /// bilinear filtering, in case TextureFilterMode is ever not Point.</summary>
        private const int PaletteSwatchSize = 4;

        /// <summary>
        /// Palette index for pure black. NOT zero: index 0 is (0,0,4), i.e. the
        /// transparency marker (see UWPalette). Black is at 1.
        ///
        /// Needed where the colour path writes literal black instead of a
        /// palette colour - for doors, whose border and joints are black.
        /// </summary>
        private const byte BlackPaletteIndex = 1;

        /// <summary>Palette index for white (252,252,252). For the reference swatch of the
        /// Gouraud faces.</summary>
        private const byte WhitePaletteIndexInPalette = 11;

        /// <param name="spritePasses">The sprites' xBR (UWSpriteXbr, UWLevelArt.SpriteScalePasses): 0 the pictures as
        /// they are. Every piece but the palette swatches; the entries keep their sizes in the original's pixels.</param>
        public static UWObjectAtlas Build(DataImport data, FilterMode filterMode = FilterMode.Point, int spritePasses = 0)
        {
            // The cache is valid per data set - discard it on rebuild.
            s_blendCache = null;

            List<Texture2D> pieces = new List<Texture2D>();
            List<Texture2D> indexPieces = new List<Texture2D>();
            List<UWObjectAtlas.Entry> entries = new List<UWObjectAtlas.Entry>();

            for (int s = 0; s < UWObjectAtlas.PackedSources.Length; s++)
            {
                UWTexture.TextureTypes source = UWObjectAtlas.PackedSources[s];
                List<UWTexture> textures = GetTextures(data, source);

                if (textures == null)
                    continue;

                for (int i = 0; i < textures.Count; i++)
                {
                    UWTexture texture = textures[i];

                    if (texture == null)
                        continue;

                    Vector2Int opaqueMin;
                    Vector2Int opaqueSize;

                    bool translucent;

                    Texture2D indexPiece;

                    Texture2D piece = CreatePiece(data, texture, source, out opaqueMin, out opaqueSize, out translucent, out indexPiece);

                    Vector2Int solidPixel = FindSolidPixel(piece);

                    UWObjectAtlas.Entry entry = new UWObjectAtlas.Entry();
                    entry.Source = (int)source;
                    entry.Index = texture.Index;
                    entry.Size = new Vector2Int(piece.width, piece.height);
                    entry.OpaqueMin = opaqueMin;
                    entry.OpaqueSize = opaqueSize;
                    entry.SolidPixel = solidPixel;
                    entry.IsTranslucent = translucent;

                    pieces.Add(piece);
                    indexPieces.Add(indexPiece);
                    entries.Add(entry);
                }
            }

            UWSpriteXbr.ScalePieces(pieces, indexPieces, spritePasses);

            AddPaletteSwatches(data, pieces, indexPieces, entries);

            Texture2D atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            atlas.name = "UWObjectAtlas";

            Rect[] rects = atlas.PackTextures(pieces.ToArray(), Padding, MaxAtlasSize, false);

            UWObjectAtlas result = ScriptableObject.CreateInstance<UWObjectAtlas>();
            result.name = "UWObjectAtlas";

            UWObjectAtlas.Entry[] final = entries.ToArray();

            for (int i = 0; i < final.Length && i < rects.Length; i++)
                final[i].UvRect = rects[i];

            result.Entries = final;

            atlas.filterMode = filterMode;
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.Apply(false, false);

            result.IndexAtlas = UWIndexAtlas.Assemble(atlas, indexPieces, rects,
                "UWObjectAtlas (indices)");

            for (int i = 0; i < pieces.Count; i++)
                Object.DestroyImmediate(pieces[i]);

            for (int i = 0; i < indexPieces.Count; i++)
                Object.DestroyImmediate(indexPieces[i]);

            result.Atlas = atlas;

            return result;
        }

        /// <summary>
        /// Also packs all 256 entries of the main palette (palette 0, the same one the object
        /// graphics already use) into the atlas as single-colour swatches. Needed for the
        /// single-colour faces of the baked-in 3D models (shrine/ankh, boulder, ...), which
        /// show a real palette colour in the original instead of a pixel from a sprite
        /// graphic - see UW3DModelImport (colour records from UW.EXE).
        /// </summary>
        private static void AddPaletteSwatches(DataImport data, List<Texture2D> pieces, List<Texture2D> indexPieces, List<UWObjectAtlas.Entry> entries)
        {
            UWPalette palette = data.GameData.Palettes.GetPalette(0);

            for (int p = 0; p < 256; p++)
            {
                UWColor32 color = palette.GetUWColor(p);
                AddSwatch(pieces, indexPieces, entries, p, new Color32(color.R, color.G, color.B, 255), (byte)p);
            }

            // Neutral white swatch beyond the 256 real palette colours (index
            // UWObjectAtlas.WhitePaletteIndex) - reference pixel for Gouraud faces (see
            // UWObjectSpawner.Spawn3DModel): they carry their actual colour (mapped via
            // LIGHT.DAT) as vertex colour instead of as UV, because two different
            // palette swatches per triangle would otherwise need a UV linearly interpolated
            // between them - it would run straight through the atlas and let completely unrelated
            // neighbouring graphics show through. With a constant white UV the
            // multiplication with the vertex colour yields exactly its value, without any UV interpolation.
            // The palette renderer does not use this swatch for solid faces: it reads the raw palette
            // index and the vertex darkness from the second UV set. The swatch is the brightest palette
            // index so that a face on the plain path never turns black.
            AddSwatch(pieces, indexPieces, entries, UWObjectAtlas.WhitePaletteIndex, new Color32(255, 255, 255, 255), WhitePaletteIndexInPalette);
        }

        private static void AddSwatch(List<Texture2D> pieces, List<Texture2D> indexPieces, List<UWObjectAtlas.Entry> entries, int index, Color32 color, byte paletteIndex)
        {
            Texture2D swatch = new Texture2D(PaletteSwatchSize, PaletteSwatchSize, TextureFormat.RGBA32, false);
            Color32[] swatchPixels = new Color32[PaletteSwatchSize * PaletteSwatchSize];

            for (int i = 0; i < swatchPixels.Length; i++)
                swatchPixels[i] = color;

            swatch.SetPixels32(swatchPixels);
            swatch.Apply(false, false);

            Texture2D indexSwatch = new Texture2D(PaletteSwatchSize, PaletteSwatchSize, TextureFormat.RGBA32, false, true);
            Color32[] indexPixels = new Color32[PaletteSwatchSize * PaletteSwatchSize];
            Color32 indexPixel = new Color32(paletteIndex, 0, 0, 255);

            for (int i = 0; i < indexPixels.Length; i++)
                indexPixels[i] = indexPixel;

            indexSwatch.SetPixels32(indexPixels);
            indexSwatch.Apply(false, false);

            UWObjectAtlas.Entry entry = new UWObjectAtlas.Entry();
            entry.Source = UWObjectAtlas.PaletteSwatchSource;
            entry.Index = index;
            entry.Size = new Vector2Int(PaletteSwatchSize, PaletteSwatchSize);
            entry.OpaqueMin = Vector2Int.zero;
            entry.OpaqueSize = entry.Size;
            entry.SolidPixel = Vector2Int.zero;

            pieces.Add(swatch);
            indexPieces.Add(indexSwatch);
            entries.Add(entry);
        }

        private static List<UWTexture> GetTextures(DataImport data, UWTexture.TextureTypes source)
        {
            try
            {
                return data.GameData.Textures.GetTexturesByType(source);
            }
            catch
            {
                Debug.LogWarning("UWObjectAtlas: texture source " + source + " not available.");
                return null;
            }
        }

        /// <summary>
        /// The index in the main palette. For 4-bit graphics PaletteIndices holds the
        /// 4-bit value, which only points to the main palette via the auxiliary palette - and only
        /// there can a transparency trigger be recognised.
        /// </summary>
        private static int GetMainPaletteIndex(byte[] indices, int source, UWAuxPalette auxPalette)
        {
            if (indices == null || source < 0 || source >= indices.Length)
                return -1;

            if (auxPalette == null)
                return indices[source];

            return auxPalette.GetMainPaletteIndex(indices[source]);
        }

        /// <summary>Overlay colour and opacity of a lookup table, computed once per
        /// table (see UWTransparencyTables.TryGetBlend).</summary>
        private static bool TryGetBlend(DataImport data, UWTransparencyTables.FadeTable table, out UWColor32 colour, out float alpha)
        {
            colour = default(UWColor32);
            alpha = 0f;

            if (data == null || data.GameData.TransparencyTables == null || !data.GameData.TransparencyTables.IsLoaded)
                return false;

            int tableKey = (int)table;

            if (s_blendCache == null)
                s_blendCache = new Dictionary<int, KeyValuePair<UWColor32, float>>();

            KeyValuePair<UWColor32, float> cached;

            if (s_blendCache.TryGetValue(tableKey, out cached))
            {
                colour = cached.Key;
                alpha = cached.Value;

                return alpha > 0f;
            }

            UWColor32 fitColour;
            float fitAlpha;

            bool ok = data.GameData.TransparencyTables.TryGetBlend(table, data.GameData.Palettes.GetPalette(0), out fitColour, out fitAlpha);

            if (!ok)
                fitAlpha = 0f;

            s_blendCache[tableKey] = new KeyValuePair<UWColor32, float>(fitColour, fitAlpha);

            colour = fitColour;
            alpha = fitAlpha;

            return ok;
        }

        /// <summary>Overlay colour and opacity per lookup table - the least-squares fit
        /// runs over 256 entries and should not be repeated per pixel.</summary>
        private static Dictionary<int, KeyValuePair<UWColor32, float>> s_blendCache;

        /// <summary>
        /// Sources in which palette index 0 does not mean transparency but
        /// black colour. Door textures have a black border and black joints
        /// between the planks; rendered as transparent, you can see through the door.
        /// </summary>
        private static bool IsSolidSource(UWTexture.TextureTypes source)
        {
            return source == UWTexture.TextureTypes.DOORS;
        }

        /// <summary>
        /// Sources whose graphics are stored mirrored. For doors the hinges
        /// would otherwise be on the side where the door does not pivot at all.
        /// </summary>
        private static bool IsMirroredSource(UWTexture.TextureTypes source)
        {
            return source == UWTexture.TextureTypes.DOORS;
        }

        /// <summary>
        /// Converts a graphic into a Texture2D and measures its extent at the same time.
        ///
        /// The rows are flipped because row 0 of the source is at the top, while Unity
        /// starts at the bottom.
        ///
        /// The measured outline comes from the pixels with an index other than 0 and is
        /// then expanded by one pixel - for doors the black border still belongs
        /// to the door leaf. This turns 51 measured rows into the 52
        /// units the door is actually tall.
        /// </summary>
        private static Texture2D CreatePiece(DataImport data, UWTexture texture, UWTexture.TextureTypes source, out Vector2Int opaqueMin, out Vector2Int opaqueSize, out bool translucent, out Texture2D indexPiece)
        {
            translucent = false;

            int width = Mathf.Max(1, texture.Width);
            int height = Mathf.Max(1, texture.Height);

            bool solid = IsSolidSource(source);
            bool mirrored = IsMirroredSource(source);

            Texture2D piece = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[width * height];

            // The same image once more, but with the palette index in the red channel and the
            // opacity in the alpha channel - for the palette renderer. Both are created in the
            // same pass so that the decoding runs only once.
            Color32[] indexPixels = new Color32[width * height];

            UWColor32[] colors = null;
            byte[] indices = null;

            try
            {
                colors = texture.GetUWColor32();
                indices = texture.PaletteIndices;
            }
            catch
            {
                colors = null;
            }

            // Translucent pixels: in the original, certain palette indices do not overwrite the
            // background but tint it (XFER.DAT, see
            // UWTransparencyTables). The mist cloud consists exclusively of such
            // pixels - without this handling it becomes a dark red blob, because the
            // trigger index is then read as an ordinary palette colour.
            UWAuxPalette auxPalette = null;

            if (data != null && texture.AuxPaletteIndex != 255)
            {
                try
                {
                    auxPalette = data.GameData.Palettes.GetAuxPalette(texture.AuxPaletteIndex);
                }
                catch
                {
                    auxPalette = null;
                }
            }

            int minX = width;
            int maxX = -1;
            int minY = height;
            int maxY = -1;

            if (colors != null)
            {
                for (int y = 0; y < height; y++)
                {
                    int sourceRow = (height - 1 - y) * width;
                    int targetRow = y * width;

                    for (int x = 0; x < width; x++)
                    {
                        int sourceIndex = sourceRow + (mirrored ? width - 1 - x : x);

                        if (sourceIndex >= colors.Length)
                            continue;

                        bool indexZero = indices != null && sourceIndex < indices.Length && indices[sourceIndex] == 0;

                        if (!indexZero)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }

                        if (indexZero)
                        {
                            pixels[targetRow + x] = solid
                                ? new Color32(0, 0, 0, 255)
                                : new Color32(0, 0, 0, 0);

                            // Black is index 1, not 0 - zero carries the
                            // transparency marker (see BlackPaletteIndex).
                            indexPixels[targetRow + x] = solid
                                ? new Color32(BlackPaletteIndex, 0, 0, 255)
                                : new Color32(0, 0, 0, 0);

                            continue;
                        }

                        int mainIndex = GetMainPaletteIndex(indices, sourceIndex, auxPalette);

                        UWTransparencyTables.FadeTable fade;

                        if (data.GameData.TransparencyTables.TryGetFadeTable(mainIndex, out fade))
                        {
                            UWColor32 blendColour;
                            float alpha;

                            if (TryGetBlend(data, fade, out blendColour, out alpha))
                            {
                                byte alphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);

                                pixels[targetRow + x] = new Color32(blendColour.R, blendColour.G,
                                    blendColour.B, alphaByte);

                                // The index path has no blended colour - there are only
                                // palette slots. The nearest one is taken so that
                                // it looks as before. This is an approximation: the
                                // original computes the blend on what is already in the
                                // image (XFER.DAT), and would land on a different slot
                                // depending on the background. GREEN carries the table
                                // number plus one: the palette renderer applies the table
                                // to the real background itself (UWBillboardPalette);
                                // red and alpha remain its fallback.
                                indexPixels[targetRow + x] = new Color32(
                                    data.GameData.Palettes.GetPalette(0).GetNearestIndex(
                                        blendColour.R, blendColour.G, blendColour.B),
                                    (byte)(1 + (int)fade), 0, alphaByte);

                                translucent = true;
                                continue;
                            }
                        }

                        UWColor32 color = colors[sourceIndex];
                        pixels[targetRow + x] = new Color32(color.R, color.G, color.B, 255);

                        indexPixels[targetRow + x] = new Color32(
                            (byte)Mathf.Clamp(mainIndex, 0, 255), 0, 0, 255);
                    }
                }
            }

            piece.SetPixels32(pixels);
            piece.Apply(false, false);

            // linear = true: this holds an index, not a colour.
            indexPiece = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            indexPiece.SetPixels32(indexPixels);
            indexPiece.Apply(false, false);

            if (maxX < 0)
            {
                opaqueMin = Vector2Int.zero;
                opaqueSize = new Vector2Int(width, height);
                return piece;
            }

            // Expand by one pixel so that the black border is included.
            minX = Mathf.Max(0, minX - 1);
            minY = Mathf.Max(0, minY - 1);
            maxX = Mathf.Min(width - 1, maxX + 1);
            maxY = Mathf.Min(height - 1, maxY + 1);

            opaqueMin = new Vector2Int(minX, minY);
            opaqueSize = new Vector2Int(maxX - minX + 1, maxY - minY + 1);

            return piece;
        }

        /// <summary>
        /// Finds a pixel with the most frequent colour of the graphic. Faces that are meant
        /// to be single-coloured get all their corners placed on exactly this pixel.
        /// </summary>
        private static Vector2Int FindSolidPixel(Texture2D piece)
        {
            Color32[] pixels = piece.GetPixels32();

            Dictionary<int, int> counts = new Dictionary<int, int>();

            int bestKey = -1;
            int bestCount = 0;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];

                if (pixel.a == 0)
                    continue;

                int key = (pixel.r << 16) | (pixel.g << 8) | pixel.b;

                int count;
                counts.TryGetValue(key, out count);
                count++;
                counts[key] = count;

                if (count > bestCount)
                {
                    bestCount = count;
                    bestKey = key;
                }
            }

            if (bestKey < 0)
                return Vector2Int.zero;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];

                if (pixel.a == 0)
                    continue;

                if (((pixel.r << 16) | (pixel.g << 8) | pixel.b) == bestKey)
                    return new Vector2Int(i % piece.width, i / piece.width);
            }

            return Vector2Int.zero;
        }
    }
}
