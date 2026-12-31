using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw2
{
    /// <summary>
    /// THE SECOND GAME'S VIEW CAMERA (UW1's is UWViewportCamera): its area, aspect and angle, set anew each late frame. On the
    /// classic screen the window place_3d_view gives the view, at the original's angle - the first game's zoom, 74.7 degrees from
    /// top to bottom, about 91 across; in Classic Wide the frame's window, widened; else the whole window at the scene camera's
    /// angle. With the Graphics menu's view angle when one is set (UWViewAngle). Where a screen point stands in the view is asked
    /// here too.
    /// </summary>
    public sealed class UWViewportCameraUw2
    {
        public UWViewportCameraUw2(UWGameScreenUw2 screen, Camera camera)
        {
            _screen = screen;
            Camera = camera;
            _modernFov = camera.fieldOfView;
        }

        private readonly UWGameScreenUw2 _screen;

        /// <summary>The camera of the view window.</summary>
        public Camera Camera { get; }

        /// <summary>The classic view: the window on the screen in pixels, the CRT's pixel proportion.</summary>
        internal void ShowClassic(Rect window, float factor)
        {
            // The projection follows the field of view again; the shift to the original's centre comes below.
            Camera.ResetProjectionMatrix();

            // The aspect of the CRT's pixels, not the window's (UWViewWindowCamera.ShowClassic, the first game's too).
            UWViewWindowCamera.ShowClassic(Camera, window, factor, OriginalVerticalAngle, UWViewAngle.Horizontal(_screen.Scene.Settings));
            ToProjectionCentre(UWClassicLayoutUw2.Frame.ViewWindowTop, UWClassicLayoutUw2.Frame.ViewWindowHeight);
        }

        /// <summary>
        /// The modern view. CLASSIC WIDE: the camera in the frame's view window, widened, at the original's vertical angle over
        /// the window's rows - the hole is shown at the CRT's proportion already, so the area's own aspect; the projection's
        /// centre is the window's middle, as the classic screen has it (UWModernClassicArea.ViewCentre). Else the whole screen
        /// at the modern view's angle.
        /// </summary>
        internal void ShowModern()
        {
            UWModernUi modern = _screen.Scene.Modern;

            Camera.ResetProjectionMatrix();

            if (modern.Layout.IsClassic)
            {
                UWViewWindowCamera.ShowArea(Camera, modern.ClassicArea.CameraRect, OriginalVerticalAngle, UWViewAngle.Horizontal(_screen.Scene.Settings));
                ToProjectionCentre(UWClassicLayoutUw2.Frame.ViewWindowTop, UWClassicLayoutUw2.Frame.ViewWindowHeight);
            }
            else
            {
                UWViewWindowCamera.ShowWhole(Camera, _modernFov, UWViewAngle.Horizontal(_screen.Scene.Settings));
            }
        }

        /// <summary>The scene camera's own vertical angle, the modern view's (UWViewportCamera's _defaultFov).</summary>
        private readonly float _modernFov;

        /// <summary>How high in the view a point stands, 0 the bottom.</summary>
        public float ViewHeightOf(Vector2 screen)
        {
            return Camera != null ? Mathf.InverseLerp(Camera.pixelRect.yMin, Camera.pixelRect.yMax, screen.y) : 0.5f;
        }

        /// <summary>How far across the view a point stands, 0 the left.</summary>
        public float ViewAcrossOf(Vector2 screen)
        {
            return Camera != null ? Mathf.InverseLerp(Camera.pixelRect.xMin, Camera.pixelRect.xMax, screen.x) : 0.5f;
        }

        /// <summary>A point in player_settr's window (UWClassicLayoutUw2.MissileAim): Y from the bottom.</summary>
        public void PointerInMissileWindow(Vector2 screen, out int x, out int y)
        {
            x = Mathf.Clamp(Mathf.FloorToInt(ViewAcrossOf(screen) * UWClassicLayoutUw2.Frame.ViewWindowWidth), 0, UWClassicLayoutUw2.MissileAim.MaxX);
            y = Mathf.Clamp(Mathf.FloorToInt(ViewHeightOf(screen) * UWClassicLayoutUw2.Frame.ViewWindowHeight)
                + UWClassicLayoutUw2.MissileAim.RowsUnderView, 0, UWClassicLayoutUw2.MissileAim.MaxY);
        }

        /// <summary>
        /// THE ORIGINAL'S PROJECTION CENTRE (UWClassicLayoutUw2.Frame.ProjectionCentreRow) instead of the camera area's middle,
        /// as the first game's view (UWViewportCamera.ToProjectionCentre): the content moved down by the difference in rows
        /// (OpenGL convention: ndc = p * pos / -z - p[i, 2]). Across, the area's middle is the original's centre already (biasx
        /// = (right + left + 1) / 2 over the 0xD0 columns, the area widened on both sides alike).
        /// </summary>
        private void ToProjectionCentre(int top, int rows)
        {
            float down = UWClassicLayoutUw2.Frame.ProjectionCentreRow - (top + (rows * 0.5f));
            UWViewWindowCamera.ShiftCentre(Camera, 0f, down, UWClassicLayoutUw2.Frame.ViewWindowWidth + UWClassicWide.Extra, rows);
        }

        /// <summary>The original's angle from the view's top to its bottom edge, in degrees (74.7).</summary>
        private static float OriginalVerticalAngle => 2f * Mathf.Atan(UWClassicLayoutUw2.Frame.VerticalViewTangent) * Mathf.Rad2Deg;
    }
}
