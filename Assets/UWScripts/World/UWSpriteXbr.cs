using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE SPRITES' xBR: the
    /// pieces of the creature and object atlases scaled before packing, the colour by UWXbrScaler.ScaleSprite (round
    /// outline, hard edge), the index piece beside it by plain enlargement - so the palette path, which reads only the
    /// indices, draws exactly as without the scaling. Translucent pixels (a shadow, a ghost, the mist) are only enlarged. The atlases
    /// keep their sizes in original pixels (UWObjectAtlas.Entry.Size, UWCritterAtlas.Sizes) and their places as 0..1
    /// rectangles, so a scaled piece needs nothing else.
    /// </summary>
    public static class UWSpriteXbr
    {
        /// <summary>Two passes, 4x, as the textures.</summary>
        public const int Passes = 2;

        /// <summary>Scales pieces from first on, colour and index alike, on every core; the old textures are destroyed.
        /// Translucent pixels are enlarged as they are beside the opaque part's xBR (UWXbrScaler.ScaleSpriteKeepingTranslucent),
        /// so the second game's people with their shadows do not stay pixelated;
        /// a piece without clear pixels has its edges clamped.</summary>
        public static void ScalePieces(List<Texture2D> pieces, List<Texture2D> indexPieces, int passes, int first = 0)
        {
            if (passes <= 0 || pieces == null)
                return;

            int count = pieces.Count;
            uint[][] colour = new uint[count][];
            bool[] solid = new bool[count];
            Color32[][] index = new Color32[count][];
            int[] width = new int[count];
            int[] height = new int[count];

            // Unity's reads on this thread.
            for (int i = first; i < count; i++)
            {
                Texture2D piece = pieces[i];

                if (piece == null || !piece.isReadable)
                    continue;

                Color32[] pixels = piece.GetPixels32();

                colour[i] = new uint[pixels.Length];

                for (int at = 0; at < pixels.Length; at++)
                    colour[i][at] = ((uint)pixels[at].a << 24) | ((uint)pixels[at].b << 16) | ((uint)pixels[at].g << 8)
                        | pixels[at].r;

                solid[i] = NoClear(pixels);
                width[i] = piece.width;
                height[i] = piece.height;

                Texture2D indexPiece = indexPieces != null && i < indexPieces.Count ? indexPieces[i] : null;

                index[i] = indexPiece != null && indexPiece.isReadable ? indexPiece.GetPixels32() : null;
            }

            int scale = 1 << passes;

            System.Threading.Tasks.Parallel.For(first, count, i =>
            {
                if (colour[i] == null)
                    return;

                colour[i] = UWXbrScaler.ScaleSpriteKeepingTranslucent(colour[i], width[i], height[i], passes, solid[i]);

                if (index[i] != null)
                    index[i] = Enlarged(index[i], width[i], height[i], scale);
            });

            for (int i = first; i < count; i++)
            {
                if (colour[i] == null)
                    continue;

                int w = width[i] * scale;
                int h = height[i] * scale;
                Color32[] pixels = new Color32[colour[i].Length];

                for (int at = 0; at < pixels.Length; at++)
                {
                    uint pixel = colour[i][at];

                    pixels[at] = new Color32((byte)pixel, (byte)(pixel >> 8), (byte)(pixel >> 16), (byte)(pixel >> 24));
                }

                pieces[i] = Replaced(pieces[i], w, h, pixels, false);

                if (index[i] != null)
                    indexPieces[i] = Replaced(indexPieces[i], w, h, index[i], true);
            }
        }

        /// <summary>THE WEAPON IN THE HAND: scaled when the sprites'
        /// xBR is taken at the load (UWLevelArt.SpriteScalePasses) and Remastered is the mode - the palette modes
        /// keep the original's pixels, as they do for creatures and things.</summary>
        public static int WeaponPasses(UWSceneObjects scene) =>
            scene.LevelArt.SpriteScalePasses > 0 && scene.Graphics.Mode == UWGraphicsDetail.ModeEnum.Remastered ? scene.LevelArt.SpriteScalePasses : 0;

        /// <summary>A game picture as UWTextureFactory.FromTexture makes it (the colour help applied), scaled passes times; 0
        /// gives FromTexture's own. The scaled one is not followed by the colour help in place - its owner rebuilds on the
        /// colour stamp (UWArtCache), as UWWeaponView does.</summary>
        public static Texture2D FromTexture(UWTexture texture, FilterMode filter, string name, int passes)
        {
            if (passes <= 0)
                return UWTextureFactory.FromTexture(texture, filter, name);

            byte[] rgba = UWUploadPixels.FromTexture(texture, UWColourVision.Filter);
            int scale = 1 << passes;

            return UWTextureFactory.Upload(ScaleRgba(rgba, texture.Width, texture.Height, passes), texture.Width * scale,
                texture.Height * scale, filter, TextureWrapMode.Repeat, name + " (xBR)");
        }

        /// <summary>RGBA bytes (4 per pixel, alpha 0 or 255 or translucent) scaled as the atlas pieces are; the rows in
        /// either order (the rule is the same upside down). passes 0 returns them as they are.</summary>
        public static byte[] ScaleRgba(byte[] rgba, int width, int height, int passes)
        {
            if (passes <= 0 || rgba == null)
                return rgba;

            int count = width * height;
            uint[] source = new uint[count];
            bool solid = true;

            for (int at = 0; at < count; at++)
            {
                int offset = at * 4;

                source[at] = ((uint)rgba[offset + 3] << 24) | ((uint)rgba[offset + 2] << 16) | ((uint)rgba[offset + 1] << 8)
                    | rgba[offset];
                solid &= rgba[offset + 3] != 0;
            }

            uint[] scaled = UWXbrScaler.ScaleSpriteKeepingTranslucent(source, width, height, passes, solid);
            byte[] scaledRgba = new byte[scaled.Length * 4];

            for (int at = 0; at < scaled.Length; at++)
            {
                uint pixel = scaled[at];
                int offset = at * 4;

                scaledRgba[offset] = (byte)pixel;
                scaledRgba[offset + 1] = (byte)(pixel >> 8);
                scaledRgba[offset + 2] = (byte)(pixel >> 16);
                scaledRgba[offset + 3] = (byte)(pixel >> 24);
            }

            return scaledRgba;
        }

        /// <summary>A picture without clear pixels (a door, a model's texture): its edges are clamped, not rounded off.</summary>
        private static bool NoClear(Color32[] pixels)
        {
            foreach (Color32 pixel in pixels)
                if (pixel.a == 0)
                    return false;

            return true;
        }

        private static Color32[] Enlarged(Color32[] pixels, int width, int height, int scale)
        {
            int scaledWidth = width * scale;
            Color32[] enlarged = new Color32[scaledWidth * height * scale];

            for (int y = 0; y < height * scale; y++)
                for (int x = 0; x < scaledWidth; x++)
                    enlarged[y * scaledWidth + x] = pixels[(y / scale) * width + (x / scale)];

            return enlarged;
        }

        /// <summary>A new piece at the scaled size with the old one's name and filter, linear as the index pieces are.</summary>
        private static Texture2D Replaced(Texture2D old, int width, int height, Color32[] pixels, bool linear)
        {
            Texture2D replaced = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);

            replaced.name = old.name;
            replaced.filterMode = old.filterMode;
            replaced.wrapMode = old.wrapMode;
            replaced.SetPixels32(pixels);
            replaced.Apply(false, false);
            Object.DestroyImmediate(old);

            return replaced;
        }
    }
}
