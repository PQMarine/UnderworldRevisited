using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Makes a light burn restlessly: noise on the intensity, and for open fire additionally a
    /// slight jitter of the light position and a sprite self-glow that flickers along.
    ///
    /// The formulas - THE JITTER, the TWO NOISE VALUES layered - are UWFlicker's, shared with the
    /// carried light (UWLighting) and the palette light sources
    /// (UWPaletteEffects); this component applies them to a Light and its renderers.
    /// </summary>
    public class UWLightFlicker : MonoBehaviour
    {
        /// <summary>Unity's noise for UWFlicker's formulas, one cached delegate (no allocation per
        /// frame).</summary>
        public static readonly UWFlicker.Noise2D Perlin = Mathf.PerlinNoise;

        private Light _light;

        private float _baseIntensity;

        private float _amount;

        private float _jitter;

        private float _seed;

        private Vector3 _basePosition;

        private Renderer[] _renderers;

        private float _glow;

        /// <summary>How strongly the sprite's glow flickers along - independent of the light and
        /// much weaker.</summary>
        private float _glowFlicker;

        private MaterialPropertyBlock _block;

        public void Initialise(float baseIntensity, float amount, float jitter,
            Renderer[] renderers, float glow, float glowFlicker)
        {
            _glowFlicker = glowFlicker;
            _light = GetComponent<Light>();
            _baseIntensity = baseIntensity;
            _amount = amount;
            _jitter = jitter;
            _renderers = renderers;
            _glow = glow;
            _seed = Random.Range(0f, 100f);
            _basePosition = transform.localPosition;
        }

        private void Update()
        {
            if (_light == null)
                return;

            float time = Time.time;

            float noise = UWFlicker.PlacedNoise(Perlin, _seed, time);

            _light.intensity = _baseIntensity * UWFlicker.PlacedFactor(_amount, noise);

            if (_jitter > 0f)
            {
                UWFlicker.Jitter(Perlin, _seed, time, _jitter, out float x, out float y, out float z);

                transform.localPosition = _basePosition + new Vector3(x, y, z);
            }

            if (_renderers != null && _glow > 0f)
                SetGlow(_renderers, _glow * UWFlicker.PlacedFactor(_glowFlicker, noise), ref _block);
        }

        /// <summary>A light source's own glow threshold (UWLightSourceTable.Row.GlowThreshold), set once when its light is
        /// made; 0 leaves the material's.</summary>
        public static void SetGlowThreshold(Renderer[] renderers, float threshold, ref MaterialPropertyBlock block)
        {
            if (renderers == null || threshold <= 0f)
                return;

            if (block == null)
                block = new MaterialPropertyBlock();

            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                    continue;

                renderer.GetPropertyBlock(block);
                block.SetFloat(UWShaderIds.GlowThreshold, threshold);
                renderer.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Sets the self-glow on all renderers of an object WITHOUT losing other values of their
        /// property block - critters, for example, keep their current frame in it.
        /// Hence read first, then write.
        /// </summary>
        public static void SetGlow(Renderer[] renderers, float glow, ref MaterialPropertyBlock block)
        {
            if (renderers == null)
                return;

            if (block == null)
                block = new MaterialPropertyBlock();

            for (int at = 0; at < renderers.Length; at++)
            {
                Renderer renderer = renderers[at];

                if (renderer == null)
                    continue;

                renderer.GetPropertyBlock(block);
                block.SetFloat(UWShaderIds.SpriteGlow, glow);
                renderer.SetPropertyBlock(block);
            }
        }
    }
}
