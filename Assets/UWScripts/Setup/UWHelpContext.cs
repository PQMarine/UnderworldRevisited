using UnityEngine;

namespace UnderworldRevisited.Setup
{
    /// <summary>
    /// WHAT THE HELP WINDOW HANDS ITS TABS IN ONE PASS: the scale of the layout
    /// area (for the tabs that place a picture on whole screen pixels) and the clip at the sliding frame's
    /// edge.
    /// </summary>
    public sealed class UWHelpContext
    {
        /// <summary>The window, for the notes' Tab that closes it.</summary>
        public UWHelpWindow Window { get; }

        /// <summary>Scale of the layout area, in the scaled GUI units.</summary>
        public float Scale { get; internal set; } = 1f;

        /// <summary>The left edge in screen pixels the help is cut off at - the sliding frame's
        /// right edge beside the classic frame (UWHelpWindow.LateUpdate).</summary>
        public float ClipPixels { get; internal set; }

        public UWHelpContext(UWHelpWindow window)
        {
            Window = window;
        }
    }
}
