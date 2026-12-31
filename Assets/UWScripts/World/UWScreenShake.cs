using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The shaking of the screen - in the original an additional angle on yaw, pitch and roll of the
    /// player camera (the reference: motion_player.WalkOnSurfaceType, its section Seg35_B88, and
    /// playerdatcamera.PositionPlayerCamera lines 161-166).
    ///
    /// TWO CHANNELS that add up, counted in rounds by UWShakeRounds (the original's
    /// own rule, PLAYMOVE.C):
    ///
    ///   0x20  the small shake  strength = counter / 8, at most 3
    ///   0x40  the large shake  strength = counter / 10, at most 8
    ///
    /// If only one of the two is running, the other stands at ONE instead of zero. The round in
    /// which a counter runs out sees it wrapped to 255 - every shake ends with a strong jolt, and a
    /// hit of level 0 is that jolt alone.
    ///
    /// (0x80 exists only in uw2; SetScreenShake bails out before it for uw1.)
    ///
    /// WHAT IT IS CALLED FOR IN uw1 - the five callers of SetScreenShake_seg034_2F89_B6A - and which
    /// of those we have:
    ///
    ///   Hit on the player         channel 0x20, duration damage level times five   WE HAVE IT
    ///                             (a blow or a missile only, UWPlayerVitals.TellCombatShake)
    ///   Drunkenness               channel 0x40, duration 10 + intoxication/6       WE HAVE IT
    ///   Tremor (spell)            channel 0x40, duration 0x28                      WE HAVE IT
    ///   The Ethereal Void         EtherealVoidSpecialEffects_seg008_150            WE HAVE IT (UWVoidRules)
    ///   Earthquake trap           channel 0x40, duration 0x1E                      WE HAVE IT, no reachable instance in uw1
    ///
    /// The shaker is therefore built as a separate component, not as part of combat: every
    /// caller hooks in with one line.
    /// </summary>
    [DefaultExecutionOrder(UWUpdateOrder.Shake)]
    public sealed class UWScreenShake : UWSceneBehaviour
    {
        /// <summary>The small channel - in the original bit 0x20 of the tile state.</summary>
        public const int SmallChannel = 0;

        /// <summary>The large channel - in the original bit 0x40.</summary>
        public const int LargeChannel = 1;

        // How often the counter goes down. Once per tick each running channel counts down by one,
        // and the duration is given in ticks - so the tick alone decides how long
        // a shake lasts in seconds. It has no influence on the STRENGTH, which is computed
        // from the counter value.
        //
        // TWENTY PER SECOND, MEASURED AGAINST THE ORIGINAL: a melee hit shakes very briefly there,
        // about a quarter of a second. A hit of damage level one
        // has duration five, which at twenty ticks makes exactly these 0.25 seconds.
        //
        // The reference ticks its main loop at 0.097659 seconds, i.e. 10.24 times per second -
        // that would make it half a second, twice as long. But its own source code describes
        // this tick as an estimate from breakpoints, and the observation wins.
        // THE TICK RATE is the core's (UWShakeRounds.RoundsPerSecond, on the session clock).

        /// <summary>
        /// The three amplitudes per strength level, in original angle units - as given in the
        /// reference:
        ///
        ///   Yaw    strength * (random &amp; 0xFF  - 128)   i.e. +-128
        ///   Pitch  strength * (random &amp; 0x7F  -  64)   i.e. +-64
        ///   Roll   strength * (random &amp; 0x1FF - 256)   i.e. +-256
        ///
        /// A full circle is 65536 units (see UWViewpoint), so one strength level gives
        /// at most 0.70 degrees yaw, 0.35 degrees pitch and 1.41 degrees roll. At the highest
        /// strength - both channels full, 11 together - that is 7.7, 3.9 and 15.5 degrees.
        ///
        /// ROLL IS DRAWN, and YAW CERTAINLY NOT: with the fireball
        /// of an elemental the view direction does not change in the original. That rules out
        /// precisely the axis the walking direction depends on.
        ///
        /// PITCH IS STILL OPEN. For an ordinary hit it would be 0.7 degrees - that
        /// is not visible. On the large channel drunkenness stays below strength three; only Tremor
        /// or Mind Blast go higher, and pitch has not been checked against the original with those.
        /// That is why pitch is a switch rather than a decision - see _applyPitch.
        /// </summary>
        private const int YawAmplitude = 128;

        private const int PitchAmplitude = 64;

        private const int RollAmplitude = 256;

        /// <summary>
        /// Whether the screen also PITCHES while shaking. Off, as it is unresolved so far - see the
        /// amplitudes above. Testing needs a strong shake: the large channel with
        /// a duration of thirty or more, which together with the idle small channel gives strength
        /// four or more, i.e. well over one degree of pitch (Tremor, 0x28, gives five).
        /// </summary>
        [SerializeField]
        [Tooltip("Does the screen pitch while shaking? Not confirmed in the original - turn on for testing.")]
        private bool _applyPitch;

        /// <summary>The two channels' counters and the original's round: the session player's, stepped on the
        /// session clock; this component draws their strength. Null without a session.</summary>
        private UWShakeRounds Rounds => Scene.Session.PlayerState.Shake;

        /// <summary>The additional angle we added in the last frame - exactly this one
        /// is subtracted again. See LateUpdate.</summary>
        private Vector3 _appliedEuler;

        /// <summary>The angles we left on the camera: an axis that still holds them is ours to take
        /// back; one another script has set anew since (the terrain's roll, the look's pitch, each
        /// set absolutely) is clean already and stays.</summary>
        private Vector3 _writtenEuler;

        private bool _applied;

        /// <summary>Is a shake currently running?</summary>
        public bool IsShaking
        {
            get { return Rounds != null && Rounds.IsShaking; }
        }

        /// <summary>Finds the shaker on the player camera or attaches one.</summary>
        public static UWScreenShake Ensure(UWSceneObjects scene)
        {
            UWScreenShake found = FindAnyObjectByType<UWScreenShake>();

            if (found != null)
                return found;

            Camera camera = Camera.main;

            return camera != null ? scene.Add<UWScreenShake>(camera.gameObject) : null;
        }

        /// <summary>
        /// Triggers the shake. THE NEW VALUE OVERWRITES THE CHANNEL'S COUNTER, as the original's
        /// set_effect does (UnderworldExhumed PLAYMOVE.C) - a later small hit shortens a running
        /// shake, and a duration of zero ends it.
        /// </summary>
        public void Shake(int channel, int duration)
        {
            if (channel < 0 || channel > LargeChannel)
                return;

            // set_effect: also 0 starts the channel - its last round is the jolt.
            Rounds?.Start(channel == SmallChannel ? UWShakeRounds.CombatChannel : UWShakeRounds.TremorChannel,
                Mathf.Max(0, duration));
        }

        /// <summary>
        /// LATE, so the additional angle is not overwritten again in the same frame: the
        /// camera's pitch angle is set by UWPlayerLook in Update.
        ///
        /// EXACTLY WHAT WE ADDED IS TAKEN BACK - component by component on the
        /// Euler angles, at the start of the next frame.
        ///
        /// Remembering the whole rotation from before and restoring it, but only if nobody else had
        /// touched it since, does not work:
        /// UWPlayerTerrain reads the camera rotation, changes ONLY the roll angle and writes it
        /// back (in its LateUpdate). To the comparison that looks like a foreign writer,
        /// the restore would be skipped - and the shake angle would stay, frame by
        /// frame a bit more. It would be visible in the yaw: the walking direction would drift
        /// permanently.
        ///
        /// Subtracting component by component is independent of that, because here each writer only
        /// touches ITS axis - UWPlayerLook the pitch, UWPlayerTerrain the roll, the yaw sits
        /// on the body anyway. And because the amplitudes are small, the arithmetic on the
        /// Euler angles is clean here.
        /// </summary>
        private void LateUpdate()
        {
            Scene.Program.MarkStage("UWScreenShake.LateUpdate");

            if (_applied)
            {
                Vector3 now = transform.localEulerAngles;

                now.x = TakeBack(now.x, _writtenEuler.x, _appliedEuler.x);
                now.y = TakeBack(now.y, _writtenEuler.y, _appliedEuler.y);
                now.z = TakeBack(now.z, _writtenEuler.z, _appliedEuler.z);
                transform.localEulerAngles = now;

                _appliedEuler = Vector3.zero;
                _applied = false;
            }

            int strength = Rounds != null ? Rounds.Strength : 0;

            if (strength <= 0)
                return;

            // ROLL always, PITCH only on request, YAW never - see RollAmplitude and
            // _applyPitch.
            _appliedEuler = new Vector3(
                _applyPitch ? GetAngle(strength, PitchAmplitude) : 0f,
                0f,
                GetAngle(strength, RollAmplitude));

            transform.localEulerAngles = transform.localEulerAngles + _appliedEuler;
            _writtenEuler = transform.localEulerAngles;

            _applied = true;
        }

        /// <summary>Takes our offset back from an axis that still holds what we wrote; an axis
        /// another script has set anew keeps its value.</summary>
        private static float TakeBack(float now, float written, float offset)
        {
            return Mathf.Abs(Mathf.DeltaAngle(now, written)) < 0.0001f ? now - offset : now;
        }

        /// <summary>One deflection in degrees: strength times a random value in the axis range,
        /// converted from original angle units.</summary>
        private static float GetAngle(int strength, int amplitude)
        {
            int units = strength * Random.Range(-amplitude, amplitude);

            return units * 360f / UWWorldScale.FullCircleUnits;
        }
    }
}
