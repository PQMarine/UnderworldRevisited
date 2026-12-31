using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE VIEW ANGLE: the widened view stretches at its edges, so a slider sets the HORIZONTAL angle of the 3D
    /// view as one sees it, 60 to 120 degrees, one for both schemes, kept in UWUserSettings.ViewAngle. At 0, "Original",
    /// every scheme keeps its own: the classic hole and Classic Wide the original's vertical angle
    /// (UWClassicLayout.Frame.HorizontalViewAngle across its 4:3 hole, so a widened hole shows more
    /// to the sides, Hor+), the modern
    /// scheme the camera's own. A set angle is turned into the vertical one Unity's camera takes, from
    /// the view's aspect (UWViewportCamera.Apply).
    /// </summary>
    public static class UWViewAngle
    {
        public const float Min = 60f;

        public const float Max = 120f;

        /// <summary>The angle set, or 0 for the scheme's own.</summary>
        public static float Horizontal(UWUserSettings settings)
        {
            float angle = settings.ViewAngle;

            return angle <= 0f ? 0f : Mathf.Clamp(angle, Min, Max);
        }

        /// <summary>The player chooses an angle (0: the original's), saved at once.</summary>
        public static void Choose(UWUserSettings settings, float angle)
        {
            settings.ViewAngle = angle <= 0f ? 0f : Mathf.Clamp(angle, Min, Max);
            settings.Save();
        }

        /// <summary>The vertical angle for a view of this aspect (width over height, as shown): the one
        /// giving the angle chosen across it (Horizontal), or ownVertical with none (0).</summary>
        public static float Vertical(float aspect, float ownVertical, float chosen)
        {
            if (chosen <= 0f || aspect <= 0f)
                return ownVertical;

            return 2f * Mathf.Atan(Mathf.Tan(chosen * Mathf.Deg2Rad / 2f) / aspect) * Mathf.Rad2Deg;
        }

        /// <summary>The horizontal angle a camera shows right now (for the slider at Original).</summary>
        public static float HorizontalOf(Camera camera)
        {
            if (camera == null)
                return UWClassicLayout.Frame.HorizontalViewAngle;

            return 2f * Mathf.Atan(Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) * camera.aspect) * Mathf.Rad2Deg;
        }
    }
}
