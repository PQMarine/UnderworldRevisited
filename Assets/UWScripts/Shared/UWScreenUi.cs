using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// Building blocks for the original's full screens - main menu (UWMainMenu) and
    /// character creation (UWCharacterCreationScreen).
    ///
    /// Both sit on their own canvas with the reference resolution 320x200 in the centre,
    /// behind it a black area across the whole screen (the images are 4:3, the
    /// screen usually is not). The images come with their REAL colours from the respective
    /// palette - OPSCR.BYT with palette 2, CHARGEN.BYT and CHRBTNS.GR with palette 3 - not
    /// through the palette shader of the game UI (UWIconPalette), which always looks up
    /// palette 0 and would colour these images wrongly.
    /// </summary>
    public static class UWScreenUi
    {
        public const int ScreenWidth = UWClassicLayout.Screen.Width;

        public const int ScreenHeight = UWClassicLayout.Screen.Height;

        /// <summary>Canvas with a black backdrop and the 320x200 frame in the centre.</summary>
        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder, out RectTransform frame)
        {
            // Fitted whole into the window, bars over and under it when narrow (UWUiFit).
            Canvas canvas = UWUiKit.CreateClassicCanvas(parent, name, sortingOrder);

            UWUiKit.CreateBackdrop(canvas.transform, "Backdrop", Color.black);
            frame = UWUiKit.CreateClassicFrame(canvas.transform, "Frame");

            return canvas;
        }

        public static void Place(RawImage image, int left, int top)
        {
            ((RectTransform)image.transform).anchoredPosition = new Vector2(left, -top);
        }

        /// <summary>Shows a texture at original size.</summary>
        public static void SetTexture(RawImage image, Texture2D texture)
        {
            if (image == null)
                return;

            if (texture == null)
            {
                image.enabled = false;
                return;
            }

            image.texture = texture;
            ((RectTransform)image.transform).sizeDelta = new Vector2(texture.width, texture.height);
            image.enabled = true;
        }

        /// <summary>
        /// An image from the game data with the colours of its own palette.
        ///
        /// zeroTransparent: colour index 0 becomes transparent. In CHRBTNS.GR index 0 is two things -
        /// the black outline of the buttons (opaque) and the empty background of the focus frames,
        /// bodies and faces (transparent).
        /// Which applies is therefore decided by the caller per image.
        ///
        /// transparentIndex: an extra palette index that becomes transparent - the flask
        /// pictures, for instance, are full rectangles with the panel stone (index 3) around them and
        /// have to be cut out to stand on their own.
        /// </summary>
        public static Texture2D BuildTexture(UWTexture source, FilterMode filter, bool zeroTransparent = false,
            int transparentIndex = -1)
        {
            if (source == null || !source.HasPixels)
                return null;

            UWColor32[] colours = source.GetUWColor32();
            byte[] indices = zeroTransparent || transparentIndex >= 0 ? source.GetMainPaletteIndices() : null;
            int width = source.Width;
            int height = source.Height;

            Color32[] pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int pixelIndex = (y * width) + x;

                    if (pixelIndex >= colours.Length)
                        continue;

                    UWColor32 colour = colours[pixelIndex];

                    bool transparent = indices != null && pixelIndex < indices.Length
                        && ((zeroTransparent && indices[pixelIndex] == 0) || indices[pixelIndex] == transparentIndex);

                    byte alpha = transparent ? (byte)0 : colour.A;

                    // Unity counts rows from the bottom.
                    // The menu screens are built as colours, not as palette indices - the colour help
                    // has to be applied here as well (see UWColourVision).
                    pixels[((height - 1 - y) * width) + x] =
                        UWColourVision.Apply(new Color32(colour.R, colour.G, colour.B, alpha));
                }
            }

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "UWScreenUi.cs:145";
            texture.filterMode = filter;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply();

            return texture;
        }

        /// <summary>An image from a GR or BYT file, or null if it is missing.</summary>
        public static Texture2D BuildTexture(UWTextures textures, UWTexture.TextureTypes type, int index, FilterMode filter,
            bool zeroTransparent = false)
        {
            if (textures == null)
                return null;

            UWTexture source;

            try
            {
                source = textures.GetTextureByType(type, index);
            }
            catch
            {
                return null;
            }

            return BuildTexture(source, filter, zeroTransparent);
        }

        /// <summary>
        /// An object's picture as pic_to_screen draws it in the second game: only the picture's own colour 0 is
        /// clear. Its black edge is another colour of the picture that the auxiliary palette maps to main colour
        /// 0, so going by the main palette, as above, would take the edge away.
        /// </summary>
        public static Texture2D BuildObjectPicture(UWTextures textures, int id)
        {
            return BuildPicture(textures, UWTexture.TextureTypes.OBJECTS, id);
        }

        /// <summary>A picture of the second game with only its own colour 0 clear, as BuildObjectPicture: going by
        /// the main palette would take a flask's liquid its dark colours.</summary>
        public static Texture2D BuildPicture(UWTextures textures, UWTexture.TextureTypes type, int id)
        {
            UWTexture source;

            try
            {
                source = textures != null ? textures.GetTextureByType(type, id) : null;
            }
            catch
            {
                return null;
            }

            if (!UWTexture.IsUsable(source))
                return null;

            byte[] rgba = UWUploadPixels.FromTexture(source, UWColourVision.Filter);
            byte[] indices = source.PaletteIndices;
            int width = source.Width;
            int height = source.Height;

            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int index = (row * width) + column;
                    bool clear = index < indices.Length && indices[index] == 0;

                    rgba[((((height - 1 - row) * width) + column) * UWUploadPixels.BytesPerPixel) + 3] = clear ? (byte)0 : (byte)255;
                }
            }

            return UWTextureFactory.Upload(rgba, width, height, FilterMode.Point, TextureWrapMode.Clamp, "UW2 picture " + id);
        }

        /// <summary>A palette colour as a Unity colour.</summary>
        public static Color32 GetColour(UWPalettes palettes, int palette, int index)
        {
            if (palettes == null)
                return new Color32(255, 255, 255, 255);

            UWPalette paletteTable = palettes.GetPalette(palette);

            if (paletteTable == null)
                return new Color32(255, 255, 255, 255);

            UWColor32 colour = paletteTable.GetUWColor(index);

            return new Color32(colour.R, colour.G, colour.B, 255);
        }

        /// <summary>
        /// Shows text in an original font, or optionally in the modern one (see UWTextLabel).
        /// The field's old text goes back to UWTextTextures.
        /// </summary>
        public static void SetText(RawImage image, UWFont font, List<string> lines, Color32 colour,
            int width, bool centred)
        {
            if (image == null)
                return;

            if (font == null || lines == null || lines.Count == 0)
            {
                UWTextLabel.Hide(image);
                return;
            }

            UWTextLabel.Get(image).SetText(font, lines, width, new[] { colour }, UWTextRaster.ColoursEnum.Codes, centred,
                FilterMode.Point);
        }

        public static void SetText(RawImage image, UWFont font, string text, Color32 colour, int width, bool centred)
        {
            SetText(image, font, string.IsNullOrEmpty(text) ? null : new List<string> { text }, colour, width, centred);
        }

        /// <summary>A shown image's rectangle on the screen (pixels, bottom-left origin) - these
        /// screens are overlay canvases, so the world corners are screen pixels - or an empty rect.</summary>
        public static Rect ScreenRectOf(Graphic image)
        {
            if (image == null || !image.gameObject.activeInHierarchy)
                return Rect.zero;

            Vector3[] corners = new Vector3[4];

            ((RectTransform)image.transform).GetWorldCorners(corners);

            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
