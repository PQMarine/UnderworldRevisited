using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// WHEN A HELD BUTTON BECOMES A DRAG, on the classic screen as the original measures it: mouse_dragged (uw1 and
    /// uw2 ui/MOUSE.C) moves its own pointer inside the 320 x 200 picture and calls it a drag once |dx| + |dy| is above 6
    /// of those pixels (UWClickRules.IsDrag); both games have this "dead zone". An original pixel here is UWUiFit.Scale
    /// screen pixels tall and that times the pixel factor wide, so on a large window the zone is several times what six
    /// screen pixels are. The modern scheme has no such picture and keeps its six screen pixels.
    /// </summary>
    public static class UWDragDistance
    {
        /// <summary>The modern scheme's threshold in screen pixels.</summary>
        public const float ModernPixels = 6f;

        /// <summary>Whether the pointer has gone far enough from where the button went down to drag.</summary>
        public static bool Crossed(Vector2 from, Vector2 to, bool isModernScheme)
        {
            if (isModernScheme)
                return Vector2.Distance(from, to) >= ModernPixels;

            float row = Mathf.Max(0.0001f, UWUiFit.Scale);
            float column = Mathf.Max(0.0001f, row * UWClassicScreen.HorizontalPixelFactor);

            return UWClickRules.IsDrag((to.x - from.x) / column, (to.y - from.y) / row);
        }
    }
}
