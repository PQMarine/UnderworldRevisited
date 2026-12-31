using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PICTURE'S MEASURED SPEED for the head bob and the weapon's jitter: a plain part the movement owns and drives in
    /// its LateUpdate. The first game's footsteps and the momentum the rules read are the core's: the session movement's
    /// Momentum from the motion core's place per step, make_noise in UWSessionTerrain for both games.
    /// </summary>
    public sealed class UWPlayerFootsteps
    {
        /// <summary>
        /// How fast the character REALLY moved over the ground in the last frame - measured from
        /// the position, not the wanted velocity, so that walking into a wall counts as standing.
        /// For the head bob and the weapon's jitter (UWHeadBobRules). The original uses its motion
        /// speed there, which it does not clear against a north or east wall - a slip of its own we
        /// do not copy.
        /// </summary>
        public float ActualHorizontalSpeed { get; private set; }

        /// <summary>
        /// ActualHorizontalSpeed smoothed over about a tenth of a second - what the head bob and the
        /// weapon read. Measured from frame to frame the speed wobbles with the physics steps, and
        /// the bob's factor would wobble with it and make the view shaky. The original's motion speed changes smoothly.
        /// </summary>
        public float SmoothedHorizontalSpeed { get; private set; }

        /// <summary>The time constant of that smoothing, in seconds.</summary>
        private const float SpeedSmoothingSeconds = 0.1f;

        private Vector3 _lastFramePosition;

        private bool _hasLastFramePosition;

        /// <summary>Measures ActualHorizontalSpeed after the frame's move. A jump in position
        /// (teleport, level change) reads as one fast frame; the readers clamp it.</summary>
        public void MeasureSpeed(Vector3 position, float normalForwardSpeed)
        {
            Vector3 current = position;

            if (_hasLastFramePosition && Time.deltaTime > 0f)
            {
                Vector3 moved = current - _lastFramePosition;
                moved.y = 0f;

                ActualHorizontalSpeed = moved.magnitude / Time.deltaTime;
            }
            else if (Time.deltaTime > 0f)
                ActualHorizontalSpeed = 0f;

            _lastFramePosition = current;
            _hasLastFramePosition = true;

            if (Time.deltaTime > 0f)
            {
                // A jump in position (teleport, level change) must not kick the smoothed value.
                float raw = Mathf.Min(ActualHorizontalSpeed, normalForwardSpeed * 2f);

                SmoothedHorizontalSpeed = Mathf.Lerp(SmoothedHorizontalSpeed, raw,
                    1f - Mathf.Exp(-Time.deltaTime / SpeedSmoothingSeconds));
            }
        }
    }
}
