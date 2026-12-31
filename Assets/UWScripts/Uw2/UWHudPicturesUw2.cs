using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.UI;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S CLASSIC PICTURES: the .GR pictures as textures and sprites in palette 0, each made once and released with
    /// the screen, following the colour help; a palette's colour; a line in one of the original's fonts. One for the screen
    /// (UWGameScreenUw2.Pictures), its parts draw from it.
    ///
    /// UW2's pictures are opaque except index 0 where the original draws them transparent: its palette's index 1, the (0, 0, 4)
    /// the first game's art marks transparency with (UWPalette), is a colour here - the eyes' sockets, the bar's shadows.
    /// </summary>
    internal sealed class UWHudPicturesUw2
    {
        internal UWHudPicturesUw2(DataImport data, UWPointer pointer)
        {
            _data = data;
            _pointer = pointer;
        }

        private readonly DataImport _data;

        private readonly UWPointer _pointer;

        /// <summary>The textures made here, released with the screen.</summary>
        private readonly List<Texture2D> _owned = new List<Texture2D>();

        /// <summary>The pictures kept once made (CachedPicture).</summary>
        private readonly Dictionary<int, Sprite> _objectPictures = new Dictionary<int, Sprite>();

        /// <summary>
        /// THE CLASSIC SCREEN'S PICTURES FOLLOW THE COLOUR HELP AT ONCE: the pictures are made once, with the help of that
        /// moment baked in, so a change on the colour page would show only after the game was loaded again. Every picture made
        /// through the help keeps how its bytes are made; when the help changes (UWColourVision.Version) the bytes are made
        /// again into the same texture (UWTextureFactory.Reupload, as the first game's UWGrTextures do), so every sprite on it
        /// shows the new colours without being placed again. The enlarged pointers are copies and are made again when next
        /// asked for (UpdateColours says so).
        /// </summary>
        private readonly List<KeyValuePair<Texture2D, System.Func<byte[]>>> _colourFollowers = new List<KeyValuePair<Texture2D, System.Func<byte[]>>>();

        private int _coloursShown = -1;

        /// <summary>A picture of a .GR file in palette 0: opaque, or with index 0 cleared where the original
        /// draws it transparent (GRLIBL.ASM _5467: colour 0 is skipped).</summary>
        internal Texture2D Picture(UWTexture.TextureTypes type, int index, bool transparent)
        {
            UWTexture picture = _data.GameData.Textures != null ? _data.GameData.Textures.Find(type, index) : null;

            if (!UWTexture.IsUsable(picture))
                return null;

            return PictureOf(picture, transparent, "UW2 " + type + " " + index);
        }

        /// <summary>A picture's texture through the colour help, which it follows (FollowColours).</summary>
        internal Texture2D PictureOf(UWTexture picture, bool transparent, string name)
        {
            return FollowColours(Own(UWTextureFactory.Upload(PictureBytes(picture, transparent), picture.Width, picture.Height, FilterMode.Point,
                TextureWrapMode.Clamp, name)), () => PictureBytes(picture, transparent));
        }

        /// <summary>The picture's pixels as this screen draws them (UWUploadPixels.FromTextureWhole, the conversation's
        /// rule too).</summary>
        private static byte[] PictureBytes(UWTexture picture, bool transparent)
        {
            return UWUploadPixels.FromTextureWhole(picture, UWColourVision.Filter, transparent);
        }

        /// <summary>A picture kept once made: clear in colour 0, except the chain's pictures, which are drawn opaque -
        /// do_panel_frame puts CHAINS.GR with pic_to_screen, which sets Transparency only for 0x101B to 0x101E (uw2
        /// gfx/GRSPIC.C), so each covers the chain before it and the one in the frame.</summary>
        internal Sprite CachedPicture(UWTexture.TextureTypes type, int index)
        {
            int key = ((int)type << 16) | (index & 0xFFFF);

            if (!_objectPictures.TryGetValue(key, out Sprite sprite))
            {
                bool opaque = type == UWTexture.TextureTypes.CHAINS;

                sprite = UWHudKitUw2.WholeSprite(Picture(type, index, !opaque));
                _objectPictures[key] = sprite;
            }

            return sprite;
        }

        internal Texture2D Own(Texture2D texture)
        {
            if (texture != null)
                _owned.Add(texture);

            return texture;
        }

        /// <summary>A picture made through the colour help, made again by bytes when the help changes.</summary>
        internal Texture2D FollowColours(Texture2D texture, System.Func<byte[]> bytes)
        {
            if (texture != null)
                _colourFollowers.Add(new KeyValuePair<Texture2D, System.Func<byte[]>>(texture, bytes));

            return texture;
        }

        /// <summary>Once a frame: the pictures again when the colour help changed. True when they were.</summary>
        internal bool UpdateColours()
        {
            if (_coloursShown == UWColourVision.Version)
                return false;

            bool first = _coloursShown < 0;

            _coloursShown = UWColourVision.Version;

            // Made with this version already.
            if (first)
                return false;

            foreach (KeyValuePair<Texture2D, System.Func<byte[]>> follower in _colourFollowers)
            {
                if (follower.Key == null)
                    continue;

                byte[] rgba = follower.Value();

                if (rgba != null && rgba.Length == follower.Key.width * follower.Key.height * UWUploadPixels.BytesPerPixel)
                    UWTextureFactory.Reupload(follower.Key, rgba);
            }

            return true;
        }

        /// <summary>A colour of palette 0, opaque.</summary>
        internal Color PaletteColour(int index)
        {
            UWPalette palette = _data.GameData.Palettes != null ? _data.GameData.Palettes.GetPalette(0) : null;
            UWColor32 colour = palette != null ? palette.GetUWColor(index) : new UWColor32(0, 0, 0, 255);

            return new Color32(colour.R, colour.G, colour.B, 255);
        }

        internal enum AlignEnum
        {
            Left,
            Centre,
            Right
        }

        /// <summary>A line in one of the original's fonts and a palette colour at a column - its left, its
        /// middle (x - width / 2) or its right end (x - width); hidden for no text.</summary>
        internal void SetText(RawImage image, UWFonts.FontType font, string text, int colour, AlignEnum align, float at)
        {
            UWFont fontData = _data.GameData.Fonts != null ? _data.GameData.Fonts.Get(font) : null;

            if (image == null)
                return;

            if (fontData == null || string.IsNullOrEmpty(text))
            {
                UWTextLabel.Hide(image);

                return;
            }

            UWPalette palette = _data.GameData.Palettes != null ? _data.GameData.Palettes.GetPalette(0) : null;
            UWColor32 rgb = palette != null ? palette.GetUWColor(colour) : new UWColor32(255, 255, 255, 255);
            int width = UWTextRaster.TightWidth(fontData, text);

            RectTransform rect = (RectTransform)image.transform;
            float left = align == AlignEnum.Centre ? at - (width / 2) : align == AlignEnum.Right ? at - width : at;

            rect.anchoredPosition = new Vector2(left, rect.anchoredPosition.y);

            UWTextLabel.Get(image).SetLine(fontData, text, width, new Color32(rgb.R, rgb.G, rgb.B, 255), false, FilterMode.Point);
            UWTextLabel.Get(image).Show();
        }

        /// <summary>The textures go with the screen.</summary>
        internal void Release()
        {
            foreach (Texture2D texture in _owned)
            {
                if (texture != null)
                {
                    // One of them may be the pointer's (the map's quill): UWPointer.ReleasePicture.
                    _pointer.ReleasePicture(texture);
                    Object.Destroy(texture);
                }
            }

            _owned.Clear();
        }
    }
}
