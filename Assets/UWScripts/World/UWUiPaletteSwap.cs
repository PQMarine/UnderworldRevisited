using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The hallucination's other palette on the interface too (UWHallucinationState.PaletteEffect):
    /// the original swaps the VGA palette, and the whole screen changes - panels, paperdoll, flasks,
    /// the message scroll. The icons drawn through UW/IconPalette follow the palette by themselves.
    ///
    /// While the effect runs, every interface Graphic still on the default UI material gets the
    /// material of UW/UIPaletteSwap, which paints each of its colours in the hallucination's palette;
    /// what appears meanwhile (a new line in the scroll, the icon on the pointer) is picked up by a
    /// scan four times a second. When the effect ends, every Graphic gets its material back. The
    /// icons on UW/IconPalette follow the colour table by themselves and are left alone, and so do the
    /// modern interface's pictures of the original (the flasks, the power gem, the minimap; UW/PixelArtUI
    /// through UWPixelArtUI.ApplyOriginal and the global _UWUiHallucination).
    /// </summary>
    public static class UWUiPaletteSwap
    {
        private const string ShaderName = "UW/UIPaletteSwap";

        private const string DefaultShaderName = "UI/Default";

        private const float ScanSeconds = 0.25f;

        private static Material s_material;

        /// <summary>What each swapped Graphic had set before: null for the default material.</summary>
        private static readonly Dictionary<Graphic, Material> s_originals = new Dictionary<Graphic, Material>();

        private static float s_nextScan;

        /// <summary>Called every frame by UWRenderPathHost, in both render paths.</summary>
        public static void Follow(bool active)
        {
            // The modern interface's pictures of the original (UW/PixelArtUI with _UWFromPalette, UWPixelArtUI.ApplyOriginal)
            // follow by this switch in their shader; the swap below only takes the default UI material.
            UWShaderGlobals.SetFloat(UWShaderIds.UiHallucination, active ? 1f : 0f);

            if (!active)
            {
                Restore();

                return;
            }

            if (Time.unscaledTime < s_nextScan)
                return;

            s_nextScan = Time.unscaledTime + ScanSeconds;

            if (s_material == null)
            {
                Shader shader = Shader.Find(ShaderName);

                if (shader == null)
                    return;

                s_material = new Material(shader) { name = "UW Interface (hallucination palette)" };
            }

            foreach (Graphic graphic in Object.FindObjectsByType<Graphic>(FindObjectsInactive.Exclude))
            {
                if (graphic == null || s_originals.ContainsKey(graphic))
                    continue;

                Material current = graphic.material;

                if (current == null || current.shader == null || current.shader.name != DefaultShaderName)
                    continue;

                s_originals[graphic] = current == graphic.defaultMaterial ? null : current;
                graphic.material = s_material;
            }
        }

        private static void Restore()
        {
            if (s_originals.Count == 0)
                return;

            foreach (KeyValuePair<Graphic, Material> pair in s_originals)
            {
                if (pair.Key != null)
                    pair.Key.material = pair.Value;
            }

            s_originals.Clear();
            s_nextScan = 0f;
        }
    }
}
