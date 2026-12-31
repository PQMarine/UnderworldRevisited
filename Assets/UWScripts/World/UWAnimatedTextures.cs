using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Animates lava and water on walls and floors.
    ///
    /// The original does not animate textures for this, but the palette itself: certain
    /// colour ranges cycle through palette 0, and every texture that uses these colours moves
    /// along with them (uw-formats.txt 3.1.4, see UWPaletteRotation). Because our textures
    /// sit in the Texture2DArray with final colours, the same effect is achieved here like this: the
    /// affected textures are prepared in all rotation steps
    /// (UWTextureArrayBuilder.BuildAnimatedSlices), and per step only the matching
    /// image is copied into the slice.
    ///
    /// The number of steps per second is not stored anywhere in the data - see UWSettings.
    /// </summary>
    public class UWAnimatedTextures : UWSceneBehaviour
    {
        private Texture2DArray _array;
        private List<UWTextureArrayBuilder.AnimatedSlice> _slices;
        private float _stepsPerSecond;
        private int _step = -1;
        private bool _canCopyOnGpu;

        /// <summary>
        /// False on the palette path (UWPaletteRenderPath.SetSideEffects): it rotates the colours in the shader and never
        /// reads the colour array, but its Palette effects read the same normal array, whose water still has to move - so
        /// the animator stays on there and copies only the relief.
        /// </summary>
        public bool CopiesColours = true;

        public void Initialise(Texture2DArray array, List<UWTextureArrayBuilder.AnimatedSlice> slices, float stepsPerSecond)
        {
            _array = array;
            _slices = slices;
            _stepsPerSecond = stepsPerSecond;

            // Copying a Texture2D into a slice of a Texture2DArray counts as a copy between
            // different texture types. Where the graphics card cannot do that, it takes the
            // slower route via SetPixels32 and Apply.
            _canCopyOnGpu = (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes) != 0;

            _step = -1;
        }

        private void Update()
        {
            if (_array == null || _slices == null || _slices.Count == 0 || _stepsPerSecond <= 0f)
                return;

            // The palette rotation's clock, shared with the palette path (UWFlicker.RotationStep).
            int step = UWDataImport.UWData.UWFlicker.RotationStep(Time.time, _stepsPerSecond);

            if (step == _step)
                return;

            _step = step;

            // Without mipmap recalculation (in CopyStates): the rotation only swaps colours within a narrow range, the
            // difference is not visible at a distance, and an Apply with mipmaps over the whole array per step would be
            // disproportionately expensive.
            if (CopiesColours)
                CopyStates(_array, _slices, step);

            CopyStates(Scene.TextureCache.NormalArray, Scene.TextureCache.AnimatedNormals, step);
        }

        /// <summary>
        /// THE WATER'S RELIEF AT THE SAME STEP (its shadows move with the colours): the
        /// normal array in force (UWTextureCache, shared by Remastered and the Palette effects) takes the step's normal map of
        /// each moving water slice, as the colours above.
        /// </summary>
        private void CopyStates(Texture2DArray array, List<UWTextureArrayBuilder.AnimatedSlice> slices, int step)
        {
            if (array == null || slices == null || slices.Count == 0)
                return;

            bool needsApply = false;

            foreach (UWTextureArrayBuilder.AnimatedSlice slice in slices)
            {
                if (slice.States == null || slice.States.Length == 0 || slice.Slice >= array.depth)
                    continue;

                Texture2D state = slice.States[((step % slice.States.Length) + slice.States.Length) % slice.States.Length];

                if (state == null)
                    continue;

                if (_canCopyOnGpu)
                {
                    Graphics.CopyTexture(state, 0, array, slice.Slice);
                    continue;
                }

                array.SetPixels32(state.GetPixels32(), slice.Slice);
                needsApply = true;
            }

            if (needsApply)
                array.Apply(false, false);
        }
    }
}
