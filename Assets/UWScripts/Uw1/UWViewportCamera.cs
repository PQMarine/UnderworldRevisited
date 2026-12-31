using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Uw1
{
    /// <summary>
    /// THE VIEW CAMERA'S RECTANGLE, ASPECT AND FIELD OF VIEW: where on the screen the world is rendered and at what angle, set anew
    /// every frame by UWGameUI.Update, BEFORE the screen shake - UWScreenShake runs last in
    /// LateUpdate (UWUpdateOrder.Shake) and stays the last writer of the camera's rotation; nothing
    /// here touches it.
    ///
    ///   - THE CLASSIC SCHEME: the hole in the frame (UWClassicScreen's game area, the original's
    ///     view window of 172 x 113 at 52/19 widened to the hole's 176 x 121 - UWClassicLayout.Frame)
    ///     at the CRT's pixel proportion, the original's own vertical angle over the hole's rows;
    ///   - CLASSIC WIDE (UWModernClassicFrame): the widened hole, the same vertical angle;
    ///   - THE MODERN SCHEME: the whole screen with the camera's own angle from the Inspector.
    ///   The Graphics menu's view angle (UWViewAngle) overrides each scheme's own, at Original it is
    ///   that scheme's.
    /// </summary>
    public sealed class UWViewportCamera
    {
        public UWViewportCamera(UWGameUI ui)
        {
            _ui = ui;
        }

        private readonly UWGameUI _ui;

        private UWModernUi Modern => _ui.Scene.Modern;

        private Camera _camera;

        private float _defaultFov;

        /// <summary>The camera the UI drives - UWGameUI sits on the same GameObject as Camera.main
        /// (see UWFrontEndUw1.InitialiseUi). _defaultFov remembers the Modern value set in the
        /// Inspector, before the original scheme overwrites it (see Apply).</summary>
        internal void Attach(Camera camera)
        {
            _camera = camera;

            if (_camera != null)
                _defaultFov = _camera.fieldOfView;
        }

        /// <summary>
        /// Original scheme: the camera renders only into the small 3D viewport
        /// (Camera.rect, normalised to Screen.width/height) instead of onto the full screen with
        /// the UI simply on top - exactly as in the original, which likewise rendered only this window.
        /// A simple "full screen + UI laid over it" shows in the hole only
        /// the narrow central cutout of the full camera FOV, so near floor objects
        /// (e.g. a skull directly in front of the feet) stay invisible, although in the original they
        /// are visible at the same position. Modern: full area, the camera's own FOV.
        ///
        /// THE ANGLE IS THE ORIGINAL'S (UWClassicLayout.Frame.ViewZoom and the
        /// entries around it): the tangent of the half angle at the top edge of its 113-row window
        /// is its zoom, 0.7629 (74.7 degrees over those rows); the camera's area has
        /// WindowHoleHeight rows, so the tangent is scaled by that ratio and the focal length per
        /// row stays the original's. Unity's Camera.fieldOfView is vertical, the horizontal angle
        /// follows from the aspect (at the corrected one about 89 degrees across our 176 columns,
        /// the original's 88.1 across its 172).
        ///
        /// What counts here is NOT the real (square) pixel aspect ratio of the 176x121 hole,
        /// but one emulated via UWClassicScreen.VgaPixelAspectCorrection: classic 320x200 VGA mode
        /// had, on the 4:3 CRT monitor the original was designed for, NO
        /// square pixels (320x200 raw = 8:5 = 1.6, but displayed at 4:3 = 1.333 -> each
        /// pixel row effectively 20% taller than wide, pixel aspect ratio 5:6). The original rendering (and the
        /// uncorrected DOSBox screenshot it is compared against) is therefore itself slightly
        /// squashed vertically - no combination of FOV/camera height could fix that, because the
        /// aspect ratio problem is a different source of error than position/view angle.
        /// Camera.aspect is therefore deliberately overwritten with the corrected value (only for the
        /// projection - Camera.rect stays exactly the real pixel hole), Modern has to lift the override
        /// again via ResetAspect().
        /// </summary>
        internal void Apply(bool originalScheme)
        {
            if (_camera == null || Screen.width <= 0 || Screen.height <= 0)
                return;

            // The projection follows the field of view again; the classic view shifts it below.
            _camera.ResetProjectionMatrix();

            if (!originalScheme)
            {
                // CLASSIC WIDE (UWModernClassicFrame): the classic scheme's area, widened. The hole is
                // shown at the CRT's proportion already, so its raw aspect needs no correction; the
                // vertical field of view is the original's over the area's rows, so a wider hole
                // shows more to the sides and the same up and down.
                if (Modern.Layout.IsClassic)
                {
                    // The view angle set in the Graphics menu, if any (UWViewAngle; UWViewWindowCamera).
                    UWViewWindowCamera.ShowArea(_camera, Modern.ClassicArea.CameraRect,
                        OriginalVerticalFov(UWHudArt.ClassicWideCameraBottom - UWHudArt.ClassicWideCameraTop), UWViewAngle.Horizontal(_ui.Scene.Settings));

                    // The original's projection centre, as the classic screen has it (at 4:3 the picture
                    // stands two rows lower than with the hole's middle).
                    ToProjectionCentre(Modern.ClassicArea.Extra);
                    return;
                }

                UWViewWindowCamera.ShowWhole(_camera, _defaultFov, UWViewAngle.Horizontal(_ui.Scene.Settings));
                return;
            }

            UWClassicScreen screen = _ui.ClassicScreen;

            // The hole, at the CRT's proportion (UWViewWindowCamera.ShowClassic: ResetAspect before reading, the general
            // form for every factor in between, as the help window blends it). The vertical field of view is the
            // original's over the hole's rows: a hole widened by UWClassicWide shows more to the sides, the same up and down.
            UWViewWindowCamera.ShowClassic(_camera, new Rect(screen.GameAreaLeft, screen.GameAreaBottom,
                screen.GameAreaRight - screen.GameAreaLeft, screen.GameAreaTop - screen.GameAreaBottom),
                UWClassicScreen.HorizontalPixelFactor, OriginalVerticalFov(UWClassicLayout.Frame.WindowHoleHeight),
                UWViewAngle.Horizontal(_ui.Scene.Settings));

            ToProjectionCentre(UWClassicWide.Extra);
        }

        /// <summary>
        /// THE ORIGINAL'S PROJECTION CENTRE (UWClassicLayout.Frame.ProjectionCentreColumn/Row) instead of
        /// the hole's middle: an off-centre projection, the content moved by the difference in the
        /// hole's columns and rows (OpenGL convention: ndc = p * pos / -z - p[i, 2]). The camera's
        /// area is the classic screen's, widened by extra columns (UWClassicWide, or the modern
        /// scheme's Classic preset, UWModernClassicFrame).
        /// </summary>
        private void ToProjectionCentre(int extra)
        {
            int columns = UWClassicLayout.Frame.WindowHoleWidth + extra;
            int rows = UWClassicLayout.Frame.WindowHoleHeight;
            float holeColumn = UWClassicLayout.Frame.WindowHoleLeft + (columns * 0.5f);
            float holeRow = UWClassicLayout.Frame.WindowHoleTop + (rows * 0.5f);
            float right = UWClassicLayout.Frame.ProjectionCentreColumn + (extra * 0.5f) - holeColumn;
            float down = UWClassicLayout.Frame.ProjectionCentreRow - holeRow;

            UWViewWindowCamera.ShiftCentre(_camera, right, down, columns, rows);
        }

        /// <summary>The original's vertical angle for a camera area of this many original rows: its
        /// tangent at the top edge of the 113-row window (UWClassicLayout.Frame.VerticalViewTangent)
        /// scaled by the rows, so one row subtends what it does in the original.</summary>
        private static float OriginalVerticalFov(int rows)
        {
            float tangent = UWClassicLayout.Frame.VerticalViewTangent * rows / UWClassicLayout.Frame.ViewWindowHeight;

            return 2f * Mathf.Atan(tangent) * Mathf.Rad2Deg;
        }
    }
}
