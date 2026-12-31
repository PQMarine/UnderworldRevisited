using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The shared material of the modern UI's pictures in colour (shader UW/PixelArtUI): the
    /// leather, the slot circles, the shelf, the flasks and the gem, the paperdoll, the map. At the
    /// free scale (UWModernUi.PixelScale) each texel stays a hard square and only the seams between
    /// texels are blended. Icons with palette indices take UWIconPalette.ApplySmooth instead.
    /// </summary>
    public static class UWPixelArtUI
    {
        private const string ShaderName = "UW/PixelArtUI";

        private static Material s_material;

        /// <summary>The same shader for the original's own pictures (ApplyOriginal): _UWFromPalette set.</summary>
        private static Material s_originalMaterial;

        private static readonly int s_fromPalette = Shader.PropertyToID("_UWFromPalette");

        private static bool s_missing;

        /// <summary>
        /// For a picture of the original's own art in palette 0 (the flasks, the power gem, the map): as Apply, and while the
        /// hallucination shows the other palette (UWUiPaletteSwap) its colours follow it as the classic screen's do. The
        /// port's own art (leather, wood, the frames) takes Apply and keeps its colours.
        /// </summary>
        public static void ApplyOriginal(Graphic graphic)
        {
            Apply(graphic);

            if (graphic == null || s_material == null)
                return;

            if (s_originalMaterial == null)
            {
                s_originalMaterial = new Material(s_material);
                s_originalMaterial.name = "UW Pixel art (UI, the original's pictures)";
                s_originalMaterial.SetFloat(s_fromPalette, 1f);
            }

            if (graphic.material != s_originalMaterial)
                graphic.material = s_originalMaterial;
        }

        /// <summary>Attaches the material; without the shader the default stays (point filtered).</summary>
        public static void Apply(Graphic graphic)
        {
            if (graphic == null)
                return;

            if (s_material == null && !s_missing)
            {
                Shader shader = Shader.Find(ShaderName);

                if (shader == null)
                {
                    Debug.LogError("UI: shader " + ShaderName + " not found - the modern UI's pictures stay point filtered.");
                    s_missing = true;
                    return;
                }

                s_material = new Material(shader);
                s_material.name = "UW Pixel art (UI)";
            }

            if (s_material != null && graphic.material != s_material)
                graphic.material = s_material;
        }
    }

    /// <summary>
    /// The shared material of the weapon in the hand (shader UW/WeaponUI; the textures' look, UWTextureLook):
    /// the picture blended by the global _UWSpriteFilter as the sprites in the world are, its outline hard; with the filter off
    /// (the original's pixels, the palette modes) the texel as the texture's own point filter reads it, the default UI's picture.
    /// </summary>
    public static class UWWeaponFilterUI
    {
        private const string ShaderName = "UW/WeaponUI";

        private static Material s_material;

        private static bool s_missing;

        /// <summary>Attaches the material; without the shader the default stays (the original's pixels).</summary>
        public static void Apply(Graphic graphic)
        {
            if (graphic == null)
                return;

            if (s_material == null && !s_missing)
            {
                Shader shader = Shader.Find(ShaderName);

                if (shader == null)
                {
                    Debug.LogError("UI: shader " + ShaderName + " not found - the weapon stays in the original's pixels.");
                    s_missing = true;
                    return;
                }

                s_material = new Material(shader);
                s_material.name = "UW Weapon (UI)";
            }

            if (s_material != null && graphic.material != s_material)
                graphic.material = s_material;
        }
    }
}
