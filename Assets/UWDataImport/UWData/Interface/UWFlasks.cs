#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    public class UWFlasks
    {
        /// <summary>
        /// How many fill steps a flask has: TWELVE (UnderworldExhumed PANELS.C set_screen_frame
        /// sets the goal to value * 12 / maximum, at most 12, and set_flask and adjust_flasks draw
        /// the pictures base + 0 to base + 11). FLASKS.GR carries a thirteenth fill picture per
        /// colour that the original never draws.
        /// </summary>
        public const int FillLevels = 12;

        /// <summary>The fill step for a value and its maximum, in whole numbers as
        /// set_screen_frame computes it: value * 12 / maximum, 0 to 12, 0 without a maximum.</summary>
        public static int GetLevel(int value, int maximum)
        {
            if (maximum <= 0 || value <= 0)
                return 0;

            return Math.Min(FillLevels, (value * FillLevels) / maximum);
        }

        public enum FlaskTypeEnum
        {
            Red,
            Blue,
            Green
        }

        private UWTexture _empty;

        private List<UWTexture> _red;

        private List<UWTexture> _redAnimation;

        private List<UWTexture> _blue;

        private List<UWTexture> _blueAnimation;

        private List<UWTexture> _green;

        private List<UWTexture> _greenAnimation;

        private readonly int _flaskTextureLength;

        private readonly int[] _offetMultipliers = new int[13]
        {
            1, 1, 1, 2, 2, 1, 2, 2, 3, 2,
            2, 2, 2
        };

        public UWFlasks(UWTextures textures)
        {
            List<UWTexture> texturesByType = textures.GetTexturesByType(UWTexture.TextureTypes.FLASKS);
            _empty = texturesByType[75];
            _flaskTextureLength = _empty.Width * _empty.Height;
            _red = texturesByType.GetRange(0, 13);
            _redAnimation = texturesByType.GetRange(13, 12);
            _blue = texturesByType.GetRange(25, 13);
            _blueAnimation = texturesByType.GetRange(38, 12);
            _green = texturesByType.GetRange(50, 13);
            _greenAnimation = texturesByType.GetRange(63, 12);
        }

        /// <summary>
        /// The dark colour of the hatching that marks poison (hatch) - the poisoned flask is
        /// otherwise only told apart by its colour, which is exactly the case a red-green
        /// deficiency cannot see. Index 1 is the black of the interface.
        /// </summary>
        public const byte HatchColour = 1;

        /// <summary>Every third diagonal of the liquid is darkened.</summary>
        public const int HatchSpacing = 3;

        /// <summary>The bubbling pictures of a colour follow right behind its thirteen fill
        /// pictures (of which only twelve are drawn, see FillLevels).</summary>
        private const int BubbleOffset = 13;

        /// <summary>bubbleFrame: the bubbling picture over the top of the liquid, or -1 (see
        /// UWFlaskAnimation).</summary>
        public UWTexture GetFlask(FlaskTypeEnum flaskType, float fillStatus, bool hatch = false,
            int bubbleFrame = -1)
        {
            List<UWTexture> list = flaskType == FlaskTypeEnum.Red ? _red : flaskType == FlaskTypeEnum.Blue ? _blue : _green;
            // Clamped to the twelve fill steps (FillLevels): vitality or mana above the maximum (the
            // original lowers the maximum on a level-up and leaves the current value, so a save can
            // hold 113 of 90) would index past them into the bubbles and beyond.
            int num = Math.Max(0, Math.Min(FillLevels, (int)(fillStatus * FillLevels)));
            int topStart = -1;
            int num2 = 3 * _empty.Width;
            UWTexture texture = new UWTexture(_empty);
            for (int i = 0; i < num; i++)
            {
                int start = _flaskTextureLength - num2 - list[i].Width * list[i].Height;

                texture.ReplaceIndices(start, list[i].PaletteIndices);

                if (hatch)
                    Hatch(texture, start, list[i].PaletteIndices.Length);

                topStart = start;
                num2 += _offetMultipliers[i] * _empty.Width;
            }

            // The bubbles sit on the topmost slice, as in the reference (uimanager_flasks).
            if (bubbleFrame >= 0 && bubbleFrame < UWFlaskAnimation.FrameCount && topStart >= 0)
            {
                List<UWTexture> bubbles = flaskType == FlaskTypeEnum.Red
                    ? _redAnimation : (flaskType == FlaskTypeEnum.Blue ? _blueAnimation : _greenAnimation);

                if (bubbleFrame < bubbles.Count)
                    Blend(texture, topStart, bubbles[bubbleFrame].PaletteIndices, hatch);
            }

            return texture;
        }

        /// <summary>
        /// Copies a bubbling picture over the liquid.
        ///
        /// ONLY WHERE LIQUID IS: the pictures are full rectangles and carry the glass edges of the
        /// level they were drawn for, so pasting one whole would put glass and black over the bulb at
        /// other levels. A pixel counts as liquid when the flask differs there from the empty one.
        /// </summary>
        private void Blend(UWTexture flask, int start, byte[] pixels, bool hatch)
        {
            for (int at = 0; at < pixels.Length; at++)
            {
                int pixel = start + at;

                if (pixel < 0 || pixel >= flask.PaletteIndices.Length || pixels[at] == 0)
                    continue;

                if (pixel < _empty.PaletteIndices.Length
                    && flask.PaletteIndices[pixel] == _empty.PaletteIndices[pixel])
                    continue;

                flask.PaletteIndices[pixel] = pixels[at];
            }

            if (hatch)
                Hatch(flask, start, pixels.Length);
        }

        /// <summary>Diagonal stripes over a piece of liquid just put in. Only over pixels that
        /// really carry liquid - the pictures are rectangular and have transparent corners.</summary>
        private void Hatch(UWTexture flask, int start, int length)
        {
            int width = _empty.Width;

            for (int at = 0; at < length; at++)
            {
                int pixel = start + at;

                if (pixel < 0 || pixel >= flask.PaletteIndices.Length)
                    continue;

                if (flask.PaletteIndices[pixel] == 0)
                    continue;

                int x = pixel % width;
                int y = pixel / width;

                if ((x + y) % HatchSpacing == 0)
                    flask.PaletteIndices[pixel] = HatchColour;
            }
        }
    }
}
