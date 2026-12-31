using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S POINTER IN ITS MENUS: CURSORS.GR 0, the game's own pointer, drawn
    /// transparent and scaled by whole steps as the game screen draws its pointers (UWPointerCursorUw2), with the
    /// hotspot in the middle as there. The main menu applies it every frame while the second game's menu, its save list or
    /// its creation is shown; UWPointer then shows it instead of the provisional system arrow. One for the program
    /// (UWSceneUw2.MenuPointer): the picture may still be the pointer's when the menu's scene goes. It keeps the installation's
    /// data it was drawn from, no session.
    /// </summary>
    public sealed class UWMenuPointerUw2
    {
        /// <summary>CURSORS.GR's plain pointer (UWGameScreenUw2: 0 the pointer, 1 to 8 the arrows).</summary>
        private const int PointerPicture = 0;

        private readonly UWPointer _pointer;

        private Texture2D _scaled;

        private UWGameData _data;

        private int _scale;

        private int _colourVersion = -1;

        public UWMenuPointerUw2(UWPointer pointer)
        {
            _pointer = pointer;
        }

        /// <summary>The frame the picture was last applied: UWPointer keeps the system arrow away while it is fresh.</summary>
        private int _appliedFrame = -100;

        /// <summary>The menu's pointer was applied this frame or the last.</summary>
        public bool IsActive => Time.frameCount - _appliedFrame <= 1;

        /// <summary>The second game's pointer on the screen, built anew when the data, the scale or the colour help changed.</summary>
        public void Apply(DataImport data)
        {
            if (data == null)
                return;

            int scale = Mathf.Max(1, Mathf.FloorToInt(UWUiFit.Scale));

            if (_scaled == null || _data != data.GameData || _scale != scale || _colourVersion != UWColourVision.Version)
            {
                Clear();
                _data = data.GameData;
                _scale = scale;
                _colourVersion = UWColourVision.Version;
                _scaled = Build(data, scale);
            }

            if (_scaled == null)
                return;

            _appliedFrame = Time.frameCount;
            _pointer.SetPicture(_scaled, new Vector2(_scaled.width * 0.5f, _scaled.height * 0.5f));
        }

        private static Texture2D Build(DataImport data, int scale)
        {
            UWTexture picture = data.GameData.Textures != null ? data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.CURSORS, PointerPicture) : null;

            if (!UWTexture.IsUsable(picture))
                return null;

            byte[] rgba = UWUploadPixels.FromTexture(picture, UWColourVision.Filter);
            byte[] indices = picture.PaletteIndices;
            int width = picture.Width;
            int height = picture.Height;
            Color32[] to = new Color32[width * scale * height * scale];

            // The source rows come bottom-up (UWUploadPixels); index 0 is clear, as the game screen draws its pointers.
            for (int y = 0; y < height * scale; y++)
            {
                int row = y / scale;

                for (int x = 0; x < width * scale; x++)
                {
                    int column = x / scale;
                    int at = ((row * width) + column) * UWUploadPixels.BytesPerPixel;
                    int index = ((height - 1 - row) * width) + column;
                    bool clear = index < indices.Length && indices[index] == 0;

                    to[(y * width * scale) + x] = new Color32(rgba[at], rgba[at + 1], rgba[at + 2], clear ? (byte)0 : (byte)255);
                }
            }

            return UWTextureFactory.FromColours(to, width * scale, height * scale, FilterMode.Point, TextureWrapMode.Clamp,
                "UW2 menu pointer");
        }

        /// <summary>The picture goes, and the data it was drawn from.</summary>
        public void Clear()
        {
            _data = null;

            if (_scaled == null)
                return;

            _pointer.ReleasePicture(_scaled);
            Object.Destroy(_scaled);
            _scaled = null;
        }
    }
}
