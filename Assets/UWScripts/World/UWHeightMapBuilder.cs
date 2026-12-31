using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Unity side of the relief heights for the Remastered render mode: turns the pixels of a
    /// texture slice into brightness values and hands them to UWHeightMap, where the joint
    /// detection lives engine-free.
    /// </summary>
    public static class UWHeightMapBuilder
    {
        /// <param name="indices">The palette indices of the same pixels (see
        /// UWTextureArrayBuilder.GetSliceIndices), for detecting water and lava. May be null.</param>
        /// <param name="game">Whose textures these are.</param>
        /// <param name="wall">The wall texture's number (its slice), -1 for a floor: the second game's walls without dark
        /// joints have them looked for as the lighter (UWHeightMap.LightJointWallsUw2).</param>
        public static UWHeightMap.Result Build(Color32[] pixels, byte[] indices, UWGame game, int wall = -1)
        {
            int count = UWHeightMap.Size * UWHeightMap.Size;
            float[] luminance = new float[count];

            for (int i = 0; i < count && i < pixels.Length; i++)
                luminance[i] = ((pixels[i].r * 0.299f) + (pixels[i].g * 0.587f) + (pixels[i].b * 0.114f)) / 255f;

            // The second game's joints are fainter (UWHeightMap.FaintJointStoneLimit).
            bool isUw2 = game == UWGame.Uw2;
            bool lightJoints = isUw2 && wall >= 0 && System.Array.IndexOf(UWHeightMap.LightJointWallsUw2, wall) >= 0;

            return UWHeightMap.Build(luminance, indices, isUw2, lightJoints);
        }
    }
}
