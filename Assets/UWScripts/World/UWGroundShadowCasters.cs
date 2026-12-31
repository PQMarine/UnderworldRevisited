using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The Unity side of the ONE ground-shadow rule (UWGroundShadowRule): whether a world entity casts a blob and how wide it is, asked by the Remastered
    /// blobs (UWRemasterGroundShadows) and the palette path's ground shadows (UWPaletteEffects).
    /// What the rule needs from Unity is here - in flight (UWProjectileFlight), standing as a sprite
    /// (the billboard shaders), the body's box (UWPickTarget); the decision and the numbers are the rule's.
    /// </summary>
    public static class UWGroundShadowCasters
    {
        public const string BillboardShaderName = "UW/Billboard";

        /// <summary>The palette path's twin of the billboard shader (UWPaletteRenderPath swaps the
        /// materials).</summary>
        public const string BillboardPaletteShaderName = "UW/BillboardPalette";

        /// <summary>
        /// Whether the entity casts a ground blob, and its width in plan view. The palette path also
        /// takes sprites on the palette shader; the Remastered blobs take UW/Billboard only, exactly
        /// as each path did before the step.
        /// </summary>
        public static bool TryGetWidth(UWGameSession session, UWEntityInfo entity, bool paletteSprites, out float width)
        {
            width = 0f;

            if (entity == null || entity.ObjectData == null)
                return false;

            if (!session.GroundShadowRule.Casts(entity.ObjectData.ID, entity.GetComponent<UWProjectileFlight>() != null))
                return false;

            MeshRenderer renderer = entity.GetComponent<MeshRenderer>();
            Shader shader = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.shader : null;

            if (shader == null)
                return false;

            string shaderName = shader.name;

            if (shaderName != BillboardShaderName && !(paletteSprites && shaderName == BillboardPaletteShaderName))
                return false;

            UWPickTarget shape = entity.GetComponent<UWPickTarget>();

            width = shape != null && shape.IsBox
                ? UWGroundShadowRule.Width(true, shape.BoxSize.x, shape.BoxSize.z)
                : UWGroundShadowRule.Width(false, 0f, 0f);

            return true;
        }
    }
}
