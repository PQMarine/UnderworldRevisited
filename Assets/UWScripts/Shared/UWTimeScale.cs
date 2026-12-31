using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// The one owner of Time.timeScale: it follows the program's holds (UWClockHolds, UWSceneObjects.Holds), whoever takes or lets
    /// go of one, also the core's own (the session's black holds the night itself). The world's pictures stand while the set
    /// holds; the screens run on the unscaled clock. Made once by the program's start.
    /// </summary>
    public sealed class UWTimeScale
    {
        private readonly UWClockHolds _holds;

        public UWTimeScale(UWClockHolds holds)
        {
            _holds = holds;
            _holds.Changed += Apply;
        }

        private void Apply()
        {
            Time.timeScale = _holds.IsHeld ? 0f : 1f;
        }
    }
}
