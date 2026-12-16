using UnityEngine;

/// <summary>
/// THE VIEW WINDOW ON THE CAMERA, BOTH GAMES (cleanup plan 2 phase F step F-e8; the first game's UWViewportCamera.Apply
/// and the second game's UWGameScreenUw2.fRunLateLoop each wrote it): the camera's area in screen pixels, its aspect and
/// its vertical angle for the three cases - the classic screen's window (the CRT's pixel proportion: the area's own
/// aspect corrected by the pixel factor), Classic Wide's area (its own aspect) and the whole screen - and the original's
/// projection centre as a shift of the projection. Each game hands its window, its angle and its centre.
/// </summary>
public static class UWViewWindowCamera
{
    /// <summary>The classic screen's window: the area, then the aspect of the CRT's pixels (UWClassicScreen
    /// .VgaPixelAspectCorrection over the pixel factor pfFactor - at 4:3 the window is shown at the CRT's proportion
    /// already, and 1 corrects by 5/6) and the vertical angle pfAngle at that aspect. ResetAspect BEFORE reading: a manual
    /// aspect persists across frames, and the correction would add up frame by frame.</summary>
    public static void ShowClassic(Camera pOCamera, Rect pOPixels, float pfFactor, float pfAngle)
    {
        fSetArea(pOCamera, pOPixels);
        pOCamera.ResetAspect();

        float lfAspect = pOCamera.aspect * UWClassicScreen.VgaPixelAspectCorrection / pfFactor;

        pOCamera.aspect = lfAspect;
        pOCamera.fieldOfView = UWViewAngle.Vertical(lfAspect, pfAngle);
    }

    /// <summary>An area shown at the CRT's proportion already (Classic Wide, UWModernClassicFrame.CameraRect): its own
    /// aspect, the vertical angle pfAngle.</summary>
    public static void ShowArea(Camera pOCamera, Rect pOPixels, float pfAngle)
    {
        fSetArea(pOCamera, pOPixels);
        pOCamera.ResetAspect();
        pOCamera.fieldOfView = UWViewAngle.Vertical(pOCamera.aspect, pfAngle);
    }

    /// <summary>The whole screen at the modern view's angle.</summary>
    public static void ShowWhole(Camera pOCamera, float pfAngle)
    {
        pOCamera.rect = new Rect(0f, 0f, 1f, 1f);
        pOCamera.ResetAspect();
        pOCamera.fieldOfView = UWViewAngle.Vertical(pOCamera.aspect, pfAngle);
    }

    /// <summary>
    /// THE ORIGINAL'S PROJECTION CENTRE instead of the area's middle: an off-centre projection, the content moved by
    /// pfRight of piColumns columns and pfDown of piRows rows (OpenGL convention: ndc = p * pos / -z - p[i, 2]). The second
    /// game moves it down only (pfRight 0).
    /// </summary>
    public static void ShiftCentre(Camera pOCamera, float pfRight, float pfDown, int piColumns, int piRows)
    {
        Matrix4x4 lOProjection = pOCamera.projectionMatrix;

        lOProjection[0, 2] -= 2f * pfRight / piColumns;
        lOProjection[1, 2] += 2f * pfDown / piRows;
        pOCamera.projectionMatrix = lOProjection;
    }

    /// <summary>The camera's rectangle from screen pixels (origin bottom left).</summary>
    private static void fSetArea(Camera pOCamera, Rect pOPixels)
    {
        pOCamera.rect = new Rect(pOPixels.x / Screen.width, pOPixels.y / Screen.height, pOPixels.width / Screen.width, pOPixels.height / Screen.height);
    }
}
