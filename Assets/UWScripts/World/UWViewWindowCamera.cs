using UnderworldRevisited.Shared;
using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE VIEW WINDOW ON THE CAMERA, BOTH GAMES (used by the first game's UWViewportCamera.Apply
    /// and the second game's UWGameScreenUw2.RunLateLoop): the camera's area in screen pixels, its aspect and
    /// its vertical angle for the three cases - the classic screen's window (the CRT's pixel proportion: the area's own
    /// aspect corrected by the pixel factor), Classic Wide's area (its own aspect) and the whole screen - and the original's
    /// projection centre as a shift of the projection. Each game hands its window, its angle and its centre, and the angle the player
    /// chose (UWViewAngle.Horizontal).
    /// </summary>
    public static class UWViewWindowCamera
    {
        /// <summary>The classic screen's window: the area, then the aspect of the CRT's pixels (UWClassicScreen
        /// .VgaPixelAspectCorrection over the pixel factor factor - at 4:3 the window is shown at the CRT's proportion
        /// already, and 1 corrects by 5/6) and the vertical angle angle at that aspect. ResetAspect BEFORE reading: a manual
        /// aspect persists across frames, and the correction would add up frame by frame.</summary>
        public static void ShowClassic(Camera camera, Rect pixels, float factor, float angle, float chosen)
        {
            SetArea(camera, pixels);
            camera.ResetAspect();

            float aspect = camera.aspect * UWClassicScreen.VgaPixelAspectCorrection / factor;

            camera.aspect = aspect;
            camera.fieldOfView = UWViewAngle.Vertical(aspect, angle, chosen);
        }

        /// <summary>An area shown at the CRT's proportion already (Classic Wide, UWModernClassicArea.CameraRect): its own
        /// aspect, the vertical angle angle.</summary>
        public static void ShowArea(Camera camera, Rect pixels, float angle, float chosen)
        {
            SetArea(camera, pixels);
            camera.ResetAspect();
            camera.fieldOfView = UWViewAngle.Vertical(camera.aspect, angle, chosen);
        }

        /// <summary>The whole screen at the modern view's angle.</summary>
        public static void ShowWhole(Camera camera, float angle, float chosen)
        {
            camera.rect = new Rect(0f, 0f, 1f, 1f);
            camera.ResetAspect();
            camera.fieldOfView = UWViewAngle.Vertical(camera.aspect, angle, chosen);
        }

        /// <summary>
        /// THE ORIGINAL'S PROJECTION CENTRE instead of the area's middle: an off-centre projection, the content moved by
        /// right of columns columns and down of rows rows (OpenGL convention: ndc = p * pos / -z - p[i, 2]). The second
        /// game moves it down only (right 0).
        /// </summary>
        public static void ShiftCentre(Camera camera, float right, float down, int columns, int rows)
        {
            Matrix4x4 projection = camera.projectionMatrix;

            projection[0, 2] -= 2f * right / columns;
            projection[1, 2] += 2f * down / rows;
            camera.projectionMatrix = projection;
        }

        /// <summary>The camera's rectangle from screen pixels (origin bottom left).</summary>
        private static void SetArea(Camera camera, Rect pixels)
        {
            camera.rect = new Rect(pixels.x / Screen.width, pixels.y / Screen.height, pixels.width / Screen.width, pixels.height / Screen.height);
        }
    }
}
