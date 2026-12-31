using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Builds the image atlas of a critter animation (see UWCritterAtlas).
    ///
    /// All pages of the animation are built. Page 0 holds the motions that relate to
    /// the player (combat stance 0x00, the three attacks 0x01 to 0x03, walking towards the
    /// player 0x07, dying 0x0C), page 1 the eight facing directions standing
    /// (0x20 to 0x27) and walking (0x80 to 0x87). Both are needed: a creature that
    /// is not attacking the player does not stand in combat stance in the original, but faces
    /// its own direction.
    /// </summary>
    public static class UWCritterAtlasBuilder
    {
        private const int Padding = 2;

        private const int MaxAtlasSize = 2048;

        /// <summary>With the sprites' xBR (UWSpriteXbr) every piece takes sixteen times the area: the largest first-game
        /// creature, about 150 000 pixels with its padding, needs about 2.4 million then.</summary>
        private const int ScaledMaxAtlasSize = 4096;

        /// <summary>Main palette index 0 is the transparent colour everywhere in the game. This means
        /// the index AFTER the auxiliary palette, not the image index before it.</summary>
        private const byte TransparentIndex = 0;

        /// <summary>No animation has more pages; beyond that the search would only hit nothing.</summary>
        private const int MaxPages = 4;

        /// <param name="spritePasses">The sprites' xBR (UWSpriteXbr, UWLevelArt.SpriteScalePasses): 0 the pictures as
        /// they are.</param>
        public static UWCritterAtlas Build(DataImport data, int animation, int auxPalette, FilterMode filterMode, int spritePasses = 0)
        {
            if (data == null || data.GameData.CritterAnimations == null || !data.GameData.CritterAnimations.IsLoaded)
                return null;

            UWPalette palette = data.GameData.Palettes.GetPalette(0);

            List<Texture2D> pieces = new List<Texture2D>();
            List<Texture2D> indexPieces = new List<Texture2D>();
            List<int> frameOfPiece = new List<int>();

            List<Vector2Int> sizes = new List<Vector2Int>();
            List<Vector2Int> hotspots = new List<Vector2Int>();

            UWCritterAtlas atlas = new UWCritterAtlas();

            for (int pageIndex = 0; pageIndex < MaxPages; pageIndex++)
            {
                UWCritterAnimations.Page page = data.GameData.CritterAnimations.GetPage(animation, pageIndex);

                if (page == null || page.Frames == null || page.Frames.Length == 0)
                    continue;

                byte[] auxTable = GetAuxPalette(page, auxPalette);

                if (auxTable == null)
                    continue;

                // The frame numbers in the segments restart from zero per page - in the atlas
                // the pages lie one after another, hence the offset.
                int frameOffset = sizes.Count;

                for (int frameIndex = 0; frameIndex < page.Frames.Length; frameIndex++)
                {
                    UWCritterAnimations.Frame frame = page.Frames[frameIndex];

                    sizes.Add(frame == null ? Vector2Int.zero : new Vector2Int(frame.Width, frame.Height));
                    hotspots.Add(frame == null ? Vector2Int.zero : new Vector2Int(frame.HotspotX, frame.HotspotY));

                    if (frame == null || frame.Width <= 0 || frame.Height <= 0 || frame.Pixels == null)
                        continue;

                    bool translucent;

                    Texture2D indexPiece;

                    Texture2D piece = CreatePiece(data, frame.Width, frame.Height, frame.Pixels, auxTable, palette,
                        out translucent, out indexPiece);

                    atlas.IsTranslucent |= translucent;
                    atlas.MaxSize = new Vector2Int(Mathf.Max(atlas.MaxSize.x, frame.Width),
                        Mathf.Max(atlas.MaxSize.y, frame.Height));

                    pieces.Add(piece);
                    indexPieces.Add(indexPiece);
                    frameOfPiece.Add(frameOffset + frameIndex);
                }

                AddSlots(atlas, page, frameOffset);
            }

            return Pack(atlas, pieces, indexPieces, frameOfPiece, sizes, hotspots, spritePasses,
                string.Format("UWCritter {0} Palette {1}", animation, auxPalette), filterMode);
        }

        /// <summary>
        /// The second game's creature art: every frame of a critter
        /// map from its pages (UWCritterArtUw2), in one atlas whose image numbers ARE the map's frame
        /// numbers (0 to 255, the numbers CR.AN's sequences name); its slots are sequence x 8 + view, each
        /// the sequence's frames in that view up to its count (byte 7). The pixels go through the page's
        /// palette, as the first game's through its auxiliary palette.
        /// </summary>
        public static UWCritterAtlas BuildUw2(DataImport data, int map, int palette, FilterMode filterMode, int spritePasses = 0)
        {
            UWCritterArtUw2 art = data != null && data.GameData != null ? data.GameData.CritterArtUw2 : null;

            if (art == null || !art.IsLoaded)
                return null;

            UWPalette mainPalette = data.GameData.Palettes.GetPalette(0);
            UWCritterAtlas atlas = new UWCritterAtlas();
            List<Texture2D> pieces = new List<Texture2D>();
            List<Texture2D> indexPieces = new List<Texture2D>();
            List<int> frameOfPiece = new List<int>();
            Vector2Int[] sizes = new Vector2Int[UWCritterArtUw2.FrameNumbers];
            Vector2Int[] hotspots = new Vector2Int[UWCritterArtUw2.FrameNumbers];

            for (int pageIndex = 0; pageIndex < UWCritterArtUw2.PagesPerMap; pageIndex++)
            {
                UWCritterArtUw2.Page page = art.GetPage(map, pageIndex);

                if (page == null)
                    continue;

                byte[] pagePalette = palette >= 0 && palette < page.Palettes.Length ? page.Palettes[palette] : page.Palettes[0];

                foreach (KeyValuePair<int, UWCritterArtUw2.Frame> pair in page.Frames)
                {
                    UWCritterArtUw2.Frame frame = pair.Value;

                    // The frame from the page the renderer takes it from (PageOfFrame), once.
                    if (art.PageOfFrame(map, pair.Key) != pageIndex || frame.Pixels == null || frame.Width <= 0 || frame.Height <= 0)
                        continue;

                    sizes[pair.Key] = new Vector2Int(frame.Width, frame.Height);
                    hotspots[pair.Key] = new Vector2Int(frame.HotspotX, frame.HotspotY);

                    Texture2D piece = CreatePiece(data, frame.Width, frame.Height, frame.Pixels, pagePalette, mainPalette,
                        out bool translucent, out Texture2D indexPiece);

                    atlas.IsTranslucent |= translucent;
                    atlas.MaxSize = new Vector2Int(Mathf.Max(atlas.MaxSize.x, frame.Width), Mathf.Max(atlas.MaxSize.y, frame.Height));

                    pieces.Add(piece);
                    indexPieces.Add(indexPiece);
                    frameOfPiece.Add(pair.Key);
                }
            }

            for (int sequence = 0; sequence < UWCritterArtUw2.SequenceCount; sequence++)
            {
                for (int view = 0; view < UWCritterArtUw2.AngleCount; view++)
                {
                    byte[] steps = art.SequenceBytes(map, sequence, view);
                    int length = Mathf.Min(steps[UWCritterArtUw2.SequenceLengthByte], UWCritterArtUw2.SequenceLengthByte);
                    List<int> frames = new List<int>(length);

                    for (int step = 0; step < length && steps[step] != UWCritterArtUw2.NoPicture; step++)
                        frames.Add(steps[step]);

                    if (frames.Count > 0)
                        atlas.SlotFrames[Uw2Slot(sequence, view)] = frames.ToArray();
                }
            }

            return Pack(atlas, pieces, indexPieces, frameOfPiece, new List<Vector2Int>(sizes), new List<Vector2Int>(hotspots), spritePasses,
                string.Format("UWCritter UW2 map {0} Palette {1}", map, palette), filterMode);
        }

        /// <summary>The atlas slot of a second-game sequence in a view.</summary>
        public static int Uw2Slot(int sequence, int view)
        {
            return (sequence * UWCritterArtUw2.AngleCount) + view;
        }

        /// <summary>Packs the pieces into the atlas's texture and index texture (both games).</summary>
        private static UWCritterAtlas Pack(UWCritterAtlas atlas, List<Texture2D> pieces, List<Texture2D> indexPieces,
            List<int> frameOfPiece, List<Vector2Int> sizes, List<Vector2Int> hotspots, int spritePasses, string name,
            FilterMode filterMode)
        {
            if (pieces.Count == 0)
                return null;

            // The sizes and hotspots stay in the original's pixels, the places are 0..1: a scaled piece changes nothing else.
            UWSpriteXbr.ScalePieces(pieces, indexPieces, spritePasses);

            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.name = name;

            Rect[] rects = texture.PackTextures(pieces.ToArray(), Padding, spritePasses > 0 ? ScaledMaxAtlasSize : MaxAtlasSize, false);

            texture.filterMode = filterMode;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.Apply(false, false);

            atlas.Sizes = sizes.ToArray();
            atlas.Hotspots = hotspots.ToArray();
            atlas.UvRects = new Rect[sizes.Count];

            for (int i = 0; i < frameOfPiece.Count && i < rects.Length; i++)
                atlas.UvRects[frameOfPiece[i]] = rects[i];

            atlas.IndexTexture = UWIndexAtlas.Assemble(texture, indexPieces, rects,
                texture.name + " (Indices)");

            for (int i = 0; i < pieces.Count; i++)
                Object.DestroyImmediate(pieces[i]);

            for (int i = 0; i < indexPieces.Count; i++)
                Object.DestroyImmediate(indexPieces[i]);

            atlas.Texture = texture;

            return atlas;
        }

        /// <summary>
        /// Resolves the slots of a page: the slot points to a segment, the
        /// segment holds up to eight frame numbers, padded with 0xFF.
        /// </summary>
        private static void AddSlots(UWCritterAtlas atlas, UWCritterAnimations.Page page, int frameOffset)
        {
            if (page.SlotSegments == null || page.Segments == null)
                return;

            for (int slot = 0; slot < page.SlotSegments.Length; slot++)
            {
                byte segment = page.SlotSegments[slot];

                if (segment == 0xFF || segment >= page.Segments.Length)
                    continue;

                byte[] frameBytes = page.Segments[segment];

                if (frameBytes == null)
                    continue;

                List<int> frames = new List<int>(frameBytes.Length);

                foreach (byte frame in frameBytes)
                {
                    if (frame == 0xFF)
                        break;

                    frames.Add(frameOffset + frame);
                }

                if (frames.Count == 0)
                    continue;

                atlas.SlotFrames[page.SlotBase + slot] = frames.ToArray();
            }
        }

        /// <summary>
        /// The auxiliary palette of a creature. It selects from the page's palettes; if the
        /// requested one does not exist, the first is taken - better wrong colours than no image.
        /// </summary>
        private static byte[] GetAuxPalette(UWCritterAnimations.Page page, int auxPalette)
        {
            if (page.AuxPalettes == null || page.AuxPalettes.Length == 0)
                return null;

            if (auxPalette >= 0 && auxPalette < page.AuxPalettes.Length && page.AuxPalettes[auxPalette] != null)
                return page.AuxPalettes[auxPalette];

            return page.AuxPalettes[0];
        }

        private static Texture2D CreatePiece(DataImport data, int width, int height, byte[] framePixels, byte[] auxPalette, UWPalette palette, out bool translucent, out Texture2D indexPiece)
        {
            translucent = false;

            Texture2D piece = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[width * height];

            // The same image with the palette index in the red channel and the opacity in the
            // alpha channel - for the palette renderer, in the same pass.
            Color32[] indexPixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                // Row 0 of the source is at the top, Unity starts at the bottom.
                int sourceRow = (height - 1 - y) * width;
                int targetRow = y * width;

                for (int x = 0; x < width; x++)
                {
                    int source = sourceRow + x;

                    if (source >= framePixels.Length)
                        continue;

                    byte index = framePixels[source];

                    // Transparent is NOT image index 0, but the pixel whose
                    // auxiliary palette entry points to main palette index 0. For creatures that
                    // is image index 1: the goblin palette starts with 1, 0, 229, ... -
                    // so index 0 points to main colour 1, and that is black, namely the
                    // outline of the figure. Treating index 0 as transparent would throw away
                    // this outline and punch holes into every creature.
                    int mainIndex = index < auxPalette.Length ? auxPalette[index] : 0;

                    if (mainIndex == TransparentIndex)
                    {
                        pixels[targetRow + x] = new Color32(0, 0, 0, 0);
                        indexPixels[targetRow + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Translucent pixels - exactly the case that uw-formats.txt describes for
                    // creatures (ghosts). See UWTransparencyTables.
                    UWTransparencyTables.FadeTable fade;

                    if (data.GameData.TransparencyTables.TryGetFadeTable(mainIndex, out fade))
                    {
                        UWColor32 blend;
                        float alpha;

                        if (data.GameData.TransparencyTables != null && data.GameData.TransparencyTables.IsLoaded
                            && data.GameData.TransparencyTables.TryGetBlend(fade, palette, out blend, out alpha))
                        {
                            byte alphaByte = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);

                            pixels[targetRow + x] = new Color32(blend.R, blend.G, blend.B, alphaByte);

                            // In the index path there is no blended colour, only palette slots -
                            // the nearest one is taken (see
                            // UWPalette.GetNearestIndex). GREEN carries the table number plus
                            // one, for the palette renderer to apply the real table to the
                            // background (UWBillboardPalette).
                            indexPixels[targetRow + x] = new Color32(
                                palette.GetNearestIndex(blend.R, blend.G, blend.B),
                                (byte)(1 + (int)fade), 0, alphaByte);

                            translucent = true;
                            continue;
                        }
                    }

                    UWColor32 colour = palette.GetUWColor(mainIndex);

                    pixels[targetRow + x] = new Color32(colour.R, colour.G, colour.B, 255);
                    indexPixels[targetRow + x] = new Color32((byte)mainIndex, 0, 0, 255);
                }
            }

            piece.SetPixels32(pixels);
            piece.Apply(false, false);

            // linear = true: this holds an index, not a colour.
            indexPiece = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            indexPiece.SetPixels32(indexPixels);
            indexPiece.Apply(false, false);

            return piece;
        }
    }
}
