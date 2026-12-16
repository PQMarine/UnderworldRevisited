using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE PICTURE'S MEASURED SPEED for the head bob and the weapon's jitter. Out of UWPlayerMovement
/// in cleanup step 4.7 (2026-10-18), a plain part the movement owns and drives in its LateUpdate.
/// The first game's footsteps and the momentum the rules read were here too until cleanup plan 2
/// phase E2 step E9d (D48): they are the core's now - the session movement's Momentum from the
/// motion core's place per step, make_noise in UWSessionTerrain for both games.
/// </summary>
public sealed class UWPlayerFootsteps
{
    /// <summary>
    /// How fast the character REALLY moved over the ground in the last frame - measured from
    /// the position, not the wanted velocity, so that walking into a wall counts as standing.
    /// For the head bob and the weapon's jitter (UWHeadBobRules). The original uses its motion
    /// speed there, which it does not clear against a north or east wall - a slip of its own we
    /// do not copy (per user, 2026-09-23).
    /// </summary>
    public float ActualHorizontalSpeed { get; private set; }

    /// <summary>
    /// ActualHorizontalSpeed smoothed over about a tenth of a second - what the head bob and the
    /// weapon read. Measured from frame to frame the speed wobbles with the physics steps, and
    /// the bob's factor wobbled with it; the user saw the view grow shakier than with the
    /// wanted velocity (2026-09-23). The original's motion speed changes smoothly.
    /// </summary>
    public float SmoothedHorizontalSpeed { get; private set; }

    /// <summary>The time constant of that smoothing, in seconds.</summary>
    private const float SpeedSmoothingSeconds = 0.1f;

    private Vector3 mOLastFramePosition;

    private bool mbHasLastFramePosition;

    /// <summary>Measures ActualHorizontalSpeed after the frame's move. A jump in position
    /// (teleport, level change) reads as one fast frame; the readers clamp it.</summary>
    public void MeasureSpeed(Vector3 pOPosition, float pfNormalForwardSpeed)
    {
        Vector3 lOPosition = pOPosition;

        if (mbHasLastFramePosition && Time.deltaTime > 0f)
        {
            Vector3 lOMoved = lOPosition - mOLastFramePosition;
            lOMoved.y = 0f;

            ActualHorizontalSpeed = lOMoved.magnitude / Time.deltaTime;
        }
        else if (Time.deltaTime > 0f)
            ActualHorizontalSpeed = 0f;

        mOLastFramePosition = lOPosition;
        mbHasLastFramePosition = true;

        if (Time.deltaTime > 0f)
        {
            // A jump in position (teleport, level change) must not kick the smoothed value.
            float lfRaw = Mathf.Min(ActualHorizontalSpeed, pfNormalForwardSpeed * 2f);

            SmoothedHorizontalSpeed = Mathf.Lerp(SmoothedHorizontalSpeed, lfRaw,
                1f - Mathf.Exp(-Time.deltaTime / SpeedSmoothingSeconds));
        }
    }
}
