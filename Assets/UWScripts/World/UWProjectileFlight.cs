using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// ONE FLYING OBJECT - a thrown thing, an arrow, a spell missile, a trap's bolt, the quake's
    /// boulder. Its motion
    /// is the original's: a mobile record (UWMobileRecord) stepped by the engine-free core every
    /// clock unit (UWSessionMotion). This component shows it - the picture glides from the
    /// last step's position to the new one over the step's interval, as a creature's does - and
    /// carries the flight's data for its hits: the damage and its type, the impact picture, who
    /// launched it.
    ///
    /// What a hit does in the game - the damage of a missile, the strike on the player, the
    /// smashing of Tybal's orb, the impact picture, the detonation's blast - and the player walking
    /// into a missile is UWMissiles', the hit maths are UWMissileHitRules', and the rules are the
    /// core's UWMissileWorld; the touch test is the session's step
    /// (UWGameSession.StepFlightTouch), which the first flight's Update in a frame runs.
    ///
    /// THE FLIGHT'S DATA IS THE CORE'S: UWFlight holds the record and what its
    /// hits need; the properties below read it through.
    /// </summary>
    public class UWProjectileFlight : UWSceneBehaviour, IUWTickLoop
    {
        /// <summary>The flight itself, the core's; null before Begin.</summary>
        public UWFlight Flight { get; private set; }

        public UWMobileRecord Record => Flight != null ? Flight.Record : null;

        /// <summary>The missile's damage before its dice - the base the hit rolls
        /// (UWAttackResolution.Missile, missile_thwack -> do_damage) or UWAttackResolution.NoMissileDamage - and its
        /// type.</summary>
        public int BaseDamage => Flight.BaseDamage;

        public int DamageType => Flight.DamageType;

        /// <summary>What a hit or the detonation shows, or -1 (UWRunicMagic.GetProjectileImpactId).</summary>
        public int ImpactId => Flight.ImpactId;

        /// <summary>The creature that launched it (the view of the flight's launching actor), or null for the player's and the
        /// traps'.</summary>
        public UWCritter Launcher => Flight.Launcher != null ? Flight.Launcher.View as UWCritter : null;

        /// <summary>The player's own - the player's impact sound, the hits reported to the eyes: the record's
        /// owner byte (last_hit) is the player's index, 1. ONE RULE BY THE OWNER BYTE, as the original: a trap's
        /// missile is nobody's, its owner 0 (missile_fire, UnderworldExhumed combat/MISSILE.C:245-300).</summary>
        public bool PlayersOwn => Flight != null && Flight.PlayersOwn;

        /// <summary>Read from the level data - a save, a level entered again (UWMissiles.ResumeFlights):
        /// nothing of its launch is known but the record, so its hit takes the base, the
        /// type and the attacker from the record's item and owner byte, as missile_newhit does
        /// (UnderworldExhumed motion/OBJPHYS.C:102-132).</summary>
        public bool FromLevelData => Flight.FromLevelData;

        /// <summary>The player touched it at the launch: that contact does not strike until the player is out
        /// of reach (UWMissiles.UpdatePlayerTouch).</summary>
        public bool TouchingPlayer
        {
            get => Flight.TouchingPlayer;
            set => Flight.TouchingPlayer = value;
        }

        /// <summary>The game clock (PIT ticks) of this missile's last hit on the player, -1 for none:
        /// a walk-in strikes again only after UWMissileHitRules.WalkInHitIntervalTicks.</summary>
        public long LastPlayerHitTick
        {
            get => Flight.LastPlayerHitTick;
            set => Flight.LastPlayerHitTick = value;
        }

        private Vector3 _from;

        private Vector3 _to;

        private float _since;

        private float _interval;

        private int _shownHeading = -1;

        private bool _isModel;

        private bool _ended;

        /// <summary>The picture of a flight the core made (UWMissileWorld, through UWMotionPort.ShowFlight): it becomes its View.</summary>
        public void Begin(UWFlight flight)
        {
            Flight = flight;
            Flight.View = this;

            _from = transform.position;
            _to = _from;
            _interval = StepSeconds(false);

            UWEntityInfo info = GetComponent<UWEntityInfo>();

            _isModel = info != null && info.IsModel;

            // A flying thing has no body of its own: the core tests its path itself.
            foreach (UWPickTarget pick in GetComponentsInChildren<UWPickTarget>())
                pick.Met = false;

            Face();
        }

        /// <summary>The record was stepped: the picture glides to the new position over the step's
        /// interval (the period in clock units of 62.5 ms, twice that under Speed).</summary>
        public void OnStepped(bool playerHasSpeed)
        {
            _from = transform.position;
            _to = UWMotionPort.WorldPosition(Record);
            _since = 0f;
            _interval = StepSeconds(playerHasSpeed);

            Face();
        }

        private float StepSeconds(bool playerHasSpeed)
        {
            float seconds = (Record.Period & 7) * UWCritterRules.SlotPitTicks / UWCritter.PitTicksPerSecond;

            return playerHasSpeed ? seconds * 2f : seconds;
        }

        /// <summary>An arrow's model points along its heading - the record's heading byte, also for a
        /// flight read from the level data and while Freeze Time holds it; a picture faces the camera by itself.</summary>
        private void Face()
        {
            if (!_isModel || Record.HeadingByte == _shownHeading)
                return;

            _shownHeading = Record.HeadingByte;
            transform.rotation = Quaternion.LookRotation(UWViewpoint.HeadingByteToDirection(Record.HeadingByte));
        }

        /// <summary>The game tick runs this loop's stages.</summary>
        private void Start()
        {
            Scene.Stages.Join(this, UWTickStage.Flights);
        }

        /// <summary>The flights' stage of the game tick: the touch at the launch is the session's step,
        /// once a frame while a flight is shown.</summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return !_ended;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
        }

        /// <summary>The picture glides between the steps.</summary>
        private void Update()
        {
            if (_ended)
                return;

            _since += Time.deltaTime;

            float t = _interval > 0f ? Mathf.Clamp01(_since / _interval) : 1f;

            transform.position = Vector3.Lerp(_from, _to, t);

        }

        /// <summary>The flight is over: the picture goes.</summary>
        public void End()
        {
            _ended = true;
            Destroy(gameObject);
        }
    }
}
