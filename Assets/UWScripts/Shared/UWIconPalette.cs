using UnderworldRevisited.World;
using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The shared material of the UI icons in the palette renderer.
    ///
    /// The icon textures carry palette indices instead of colours (see UWIconTextureBuilder); only
    /// the shader UW/IconPalette turns them into colours, via the same lookup textures as the
    /// world. Because all icons share the same material, the batching of the
    /// UI does not change.
    ///
    /// ONE material for all: it carries no values of its own apart from the shader. The texture comes
    /// per component from Unity itself (Image and RawImage set it as _MainTex), the
    /// lookup textures come as global shader values from UWShadePalette.ApplyGlobals.
    /// </summary>
    public static class UWIconPalette
    {
        private const string ShaderName = "UW/IconPalette";

        private static Material s_material;

        private static bool s_missing;

        /// <summary>
        /// Attaches the palette material to a UI component.
        ///
        /// Called after every assignment of an icon texture. If the shader is not found,
        /// the component stays on the default material - then you see garbage instead of nothing,
        /// which is more helpful when searching than an empty field.
        /// </summary>
        public static void Apply(Graphic graphic)
        {
            if (graphic == null)
                return;

            Material material = GetMaterial();

            if (material == null)
                return;

            if (graphic.material != material)
                graphic.material = material;
        }

        private static Material s_smoothMaterial;

        /// <summary>
        /// The same with the shader's UW_PIXEL_SMOOTH: for the modern UI, whose free scale is often
        /// no whole number (UWModernUi.PixelScale) - each texel stays a hard square, only the seams
        /// are blended. One shared material as well, so batching stays.
        /// </summary>
        public static void ApplySmooth(Graphic graphic)
        {
            if (graphic == null)
                return;

            if (s_smoothMaterial == null)
            {
                Material sourceMaterial = GetMaterial();

                if (sourceMaterial == null)
                    return;

                s_smoothMaterial = new Material(sourceMaterial);
                s_smoothMaterial.name = "UW Icons (Palette, smooth)";
                s_smoothMaterial.EnableKeyword(UWShaderIds.PixelSmoothKeyword);
            }

            if (graphic.material != s_smoothMaterial)
                graphic.material = s_smoothMaterial;
        }

        private static Material GetMaterial()
        {
            if (s_material != null || s_missing)
                return s_material;

            Shader shader = Shader.Find(ShaderName);

            if (shader == null)
            {
                Debug.LogError("UI: shader " + ShaderName + " not found - icons stay on the default material.");

                s_missing = true;

                return null;
            }

            s_material = new Material(shader);
            s_material.name = "UW Icons (Palette)";

            return s_material;
        }
    }
}
