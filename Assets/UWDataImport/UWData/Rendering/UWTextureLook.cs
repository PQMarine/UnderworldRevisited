#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE TEXTURES' LOOK IN REMASTERED: one choice for everything the Remastered world draws from
    /// the game's pictures - walls, floors and ceilings, the pictures on the walls, doors and the models' textures, things,
    /// creatures and the weapon in the hand.
    ///
    /// Pixels: the original's pixels. Smooth: bilinear on the original's texels - the walls' colour array
    /// bilinear, the sprites and the weapon blended by the shaders; the outline of a cut-out picture stays hard (only the
    /// inside is smoothed). xBR: the
    /// pictures scaled to four times their size by the pixel-art scaler, hard (UWXbrScaler, UWSpriteXbr). The palette modes
    /// keep the original's pixels whatever is chosen.
    ///
    /// Smooth is plain bilinear (FilterMode.Bilinear, see Filter), and xBR gets no filter after the scaling.
    /// </summary>
    public enum UWTextureLookEnum
    {
        Pixels = 0,
        Smooth = 1,
        Xbr = 2
    }

    public static class UWTextureLook
    {
        /// <summary>The last of the choices (UWUserSettingsTable.TextureLook).</summary>
        public const int Last = (int)UWTextureLookEnum.Xbr;

        /// <summary>The filter after any scaling (the shaders' _UWSpriteFilter and the walls' array).</summary>
        public enum FilterEnum
        {
            None = 0,
            Smooth = 1
        }

        /// <summary>A stored number as a look; anything else reads Pixels.</summary>
        public static UWTextureLookEnum Of(int value)
        {
            return value < 0 || value > Last ? UWTextureLookEnum.Pixels : (UWTextureLookEnum)value;
        }

        /// <summary>Whether the pictures are scaled by xBR first.</summary>
        public static bool ScalesByXbr(UWTextureLookEnum look)
        {
            return look == UWTextureLookEnum.Xbr;
        }

        /// <summary>The filter the look draws with.</summary>
        public static FilterEnum Filter(UWTextureLookEnum look)
        {
            return look == UWTextureLookEnum.Smooth ? FilterEnum.Smooth : FilterEnum.None;
        }

        /// <summary>What a settings file without the choice reads (0.23.0's two switches): xBR where either was on.</summary>
        public static int FromXbrSwitches(bool textures, bool sprites)
        {
            return (int)(textures || sprites ? UWTextureLookEnum.Xbr : UWTextureLookEnum.Pixels);
        }
    }
}
