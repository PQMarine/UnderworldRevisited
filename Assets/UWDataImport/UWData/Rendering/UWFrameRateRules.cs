#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// VERTICAL SYNC AND THE FRAME LIMIT: the display settings games usually offer. With vertical
    /// sync the game draws as many pictures as the monitor shows - the default, as the quality level's vSyncCount 1 always
    /// had it. Without it a limit keeps the game from drawing hundreds of pictures a second for nothing (a laptop's fan and
    /// battery); 0 is no limit. The game's rules run on the game clock, not on pictures, so neither changes play. The engine
    /// side (UWDisplayMode.ApplyFrameRate) hands the two numbers to Unity.
    /// </summary>
    public static class UWFrameRateRules
    {
        /// <summary>The limits offered, pictures a second; 0 = none.</summary>
        public static readonly int[] Limits = { 30, 60, 120, 144, 0 };

        /// <summary>The limit until one is chosen.</summary>
        public const int DefaultLimit = 144;

        /// <summary>The choice a limit is, the default's for one not offered.</summary>
        public static int IndexOf(int limit)
        {
            int at = System.Array.IndexOf(Limits, limit);

            return at >= 0 ? at : System.Array.IndexOf(Limits, DefaultLimit);
        }

        /// <summary>What the engine is told: vertical sync every frame or never, and the frames a second it aims for (-1 =
        /// the platform's own, which vertical sync overrides anyway).</summary>
        public static void Target(bool vSync, int limit, out int vSyncCount, out int targetFrameRate)
        {
            vSyncCount = vSync ? 1 : 0;
            targetFrameRate = !vSync && limit > 0 ? limit : -1;
        }
    }
}
