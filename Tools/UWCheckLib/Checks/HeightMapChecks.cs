using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// REMASTERED'S RELIEF FROM THE JOINTS (UWHeightMap): the faint joints of the second game (the
    /// castle's bricks). A made-up wall of bricks 32 pixels wide and 8 high, its upright joints dark and two pixels wide, its level joints
    /// faint: at MortarContrast only the upright ones are found and each column of bricks is one "stone"; with faint
    /// joints asked for the search goes on until the bricks come apart. The first game's call is the plain one.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckHeightMap()
        {
            Check.Group("Remastered relief: joints (UWHeightMap)");

            int size = UWHeightMap.Size;
            float[] luminance = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float value = 0.6f;

                    if ((y % 8) == 0)
                        value = 0.48f;

                    if ((x % 32) < 2)
                        value = 0.35f;

                    luminance[(y * size) + x] = value;
                }
            }

            UWHeightMap.Result plain = UWHeightMap.Build(luminance, null);
            UWHeightMap.Result first = UWHeightMap.Build(luminance, null, false);
            UWHeightMap.Result faint = UWHeightMap.Build(luminance, null, true);

            Check.Bool("relief: the plain call is the first game's (no faint joints)",
                UWHeightMap.LargestStoneShare(plain.Mortar) == UWHeightMap.LargestStoneShare(first.Mortar), true);
            Check.Bool("relief: at the plain contrast a column of bricks is one stone (over the limit)",
                first.HasMortar && UWHeightMap.LargestStoneShare(first.Mortar) > UWHeightMap.FaintJointStoneLimit, true);
            Check.Bool("relief: with faint joints the bricks come apart (each under the limit)",
                faint.HasMortar && UWHeightMap.LargestStoneShare(faint.Mortar) <= UWHeightMap.FaintJointStoneLimit, true);
            Check.Bool("relief: ... a level joint is a joint then",
                faint.Mortar[(8 * size) + 16] && !first.Mortar[(8 * size) + 16], true);

            // A wall with light joints (LightJointWallsUw2, the second game's 143): the made-up wall turned round - light
            // joints, a dark brick among the bricks - finds the joints and leaves the dark brick a stone.
            float[] lightWall = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float value = (x >= 4 && x < 28 && y >= 2 && y < 7) ? 0.15f : 0.4f;

                    if ((y % 8) == 0 || (x % 32) < 2)
                        value = 0.7f;

                    lightWall[(y * size) + x] = value;
                }
            }

            UWHeightMap.Result dark = UWHeightMap.Build(lightWall, null, true, false);
            UWHeightMap.Result light = UWHeightMap.Build(lightWall, null, true, true);

            Check.Bool("relief: with dark joints looked for, the light lines are no joints", dark.Mortar[(8 * size) + 16], false);
            Check.Bool("relief: with light joints, the light lines are the joints and the dark brick is a stone",
                light.HasMortar && light.Mortar[(8 * size) + 16] && !light.Mortar[(4 * size) + 10], true);
            Check.Str("relief: the second game's walls with light joints", string.Join(",", UWHeightMap.LightJointWallsUw2), "143");
        }
    }
}
