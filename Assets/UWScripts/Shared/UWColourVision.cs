using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The colour help of the menu bar: the setting, and where it
    /// takes hold.
    ///
    /// TWO WAYS, because the interface and the world get their colours from different places:
    ///
    ///   INTERFACE AND PALETTE RENDERER go through the palette. The colour table
    ///   (UWTextureFactory.ColourTable) and the pictures of the menu screens
    ///   (UWScreenUi.BuildTexture) are put through the filter while they are built, so paper doll,
    ///   flasks, inventory, map and the classic 3D view all follow.
    ///
    ///   THE REMASTERED WORLD is lit by URP and does not use the palette. There the render
    ///   pipeline's own channel mixer does the same matrix (UWRemasterRenderPath) - the interface
    ///   above it is already handled by the palette, so nothing is filtered twice.
    ///
    /// Version counts every change; whoever caches colours (the colour table) rebuilds when it
    /// differs.
    /// </summary>
    public static class UWColourVision
    {
        private static readonly UWColourFilter s_filter = new UWColourFilter();

        public static int Version { get; private set; }

        public static UWColourFilter Filter => s_filter;

        public static UWColourFilter.ModeEnum Mode
        {
            get { return Filter.Mode; }
        }

        public static bool IsActive => Filter.IsActive;

        /// <summary>Brightness and contrast as the settings keep them (1 = unchanged).</summary>
        public static float Brightness => Filter.Brightness;

        public static float Contrast => Filter.Contrast;

        /// <summary>Takes the colour help from the settings: at the program's start and when the player changed it.</summary>
        public static void Follow(UWUserSettings settings)
        {
            s_filter.Set((UWColourFilter.ModeEnum)settings.ColourMode, settings.ColourStrength, settings.ColourBrightness, settings.ColourContrast);

            Version++;

            // The game's pictures made once by their owners follow at once (UWTextureFactory).
            UWTextureFactory.FollowColourHelp();
        }

        /// <summary>One colour through the filter - for everything built from the palette.</summary>
        public static Color32 Apply(Color32 colour)
        {
            if (!s_filter.IsActive)
                return colour;

            byte red = colour.r;
            byte green = colour.g;
            byte blue = colour.b;

            s_filter.Apply(ref red, ref green, ref blue);

            return new Color32(red, green, blue, colour.a);
        }
    }
}
