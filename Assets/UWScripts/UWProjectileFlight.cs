using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// ONE FLYING OBJECT - a thrown thing, an arrow, a spell missile, a trap's bolt, the quake's
/// boulder (stage 1 of the motion rework, 2026-10-05, in place of UWSpellProjectile). Its motion
/// is the original's: a mobile record (UWMobileRecord) stepped by the engine-free core every
/// clock unit through UWMotionHost. This component shows it - the picture glides from the
/// last step's position to the new one over the step's interval, as a creature's does - and
/// carries the flight's data for its hits: the damage and its type, the impact picture, who
/// launched it.
///
/// What a hit does in the game - the damage of a missile, the strike on the player, the
/// smashing of Tybal's orb, the impact picture, the detonation's blast - and the player walking
/// into a missile went to UWMissiles in cleanup step 3.5 (2026-10-17), the hit maths to
/// UWMissileHitRules, the rules into the core's UWMissileWorld in phase D step W7 (2026-12-02);
/// the touch test is the session's step (UWGameSession.StepFlightTouch, phase E step E4-7, 2026-12-07), which the
/// first flight's Update in a frame runs.
///
/// THE FLIGHT'S DATA IS THE CORE'S (cleanup plan 2, phase D step W5, 2026-12-02): UWFlight holds the record and what its
/// hits need; the properties below read it through, so the readers stay as they were.
/// </summary>
public class UWProjectileFlight : MonoBehaviour, IUWTickLoop
{
    /// <summary>The flight itself, the core's; null before Begin.</summary>
    public UWFlight Flight { get; private set; }

    public UWMobileRecord Record => Flight != null ? Flight.Record : null;

    /// <summary>The missile's damage before its dice - the base the hit rolls
    /// (UWAttackResolution.Missile, missile_thwack -> do_damage; since cleanup step 4.9b,
    /// 2026-10-18, the rolled damage until then) or UWAttackResolution.NoMissileDamage - and its
    /// type.</summary>
    public int BaseDamage => Flight.BaseDamage;

    public int DamageType => Flight.DamageType;

    /// <summary>What a hit or the detonation shows, or -1 (UWRunicMagic.GetProjectileImpactId).</summary>
    public int ImpactId => Flight.ImpactId;

    /// <summary>Who shot it, null for a creature's and a trap's.</summary>
    public IUWMissileHost Shooter => Flight.Shooter as IUWMissileHost;

    /// <summary>The creature that launched it (the view of the flight's launching actor), or null for the player's and the
    /// traps'.</summary>
    public UWCritter Launcher => Flight.Launcher != null ? Flight.Launcher.View as UWCritter : null;

    /// <summary>The player's own - his impact sound, his hits reported to the eyes: the record's
    /// owner byte (last_hit) is his index, 1. ONE RULE BY THE OWNER BYTE since 2026-10-19 (the
    /// user's decision "as the original"): a trap's missile is nobody's, its owner 0 (missile_fire,
    /// UnderworldExhumed combat/MISSILE.C:245-300); until then a flight launched with the
    /// Interaction counted as the player's, and the traps passed it.</summary>
    public bool PlayersOwn => Flight != null && Flight.PlayersOwn;

    /// <summary>Read from the level data - a save, a level entered again (UWMissiles.ResumeFlights,
    /// 2026-10-19): nothing of its launch is known but the record, so its hit takes the base, the
    /// type and the attacker from the record's item and owner byte, as missile_newhit does
    /// (UnderworldExhumed motion/OBJPHYS.C:102-132).</summary>
    public bool FromLevelData => Flight.FromLevelData;

    /// <summary>The player touched it at the launch: that contact does not strike until he is out
    /// of reach (UWMissiles.UpdatePlayerTouch) - the first stretch of flight the test waited for
    /// until 2026-10-19 never came while Freeze Time held the missile.</summary>
    public bool TouchingPlayer
    {
        get => Flight.TouchingPlayer;
        set => Flight.TouchingPlayer = value;
    }

    /// <summary>The game clock (PIT ticks) of this missile's last hit on the player, -1 for none:
    /// a walk-in strikes again only after UWMissileHitRules.WalkInHitIntervalTicks (2026-10-19).</summary>
    public long LastPlayerHitTick
    {
        get => Flight.LastPlayerHitTick;
        set => Flight.LastPlayerHitTick = value;
    }

    private Vector3 mOFrom;

    private Vector3 mOTo;

    private float mfSince;

    private float mfInterval;

    private int miShownHeading = -1;

    private bool mbIsModel;

    private bool mbEnded;

    /// <summary>The picture of a flight the core made (UWMissileWorld, through UWMissiles.ShowFlight): it becomes its View.</summary>
    public void Begin(UWMissiles pOMissiles, UWFlight pOFlight)
    {
        Flight = pOFlight;
        Flight.View = this;

        mOFrom = transform.position;
        mOTo = mOFrom;
        mfInterval = fStepSeconds(false);

        UWEntityInfo lOInfo = GetComponent<UWEntityInfo>();

        mbIsModel = lOInfo != null && lOInfo.IsModel;

        // A flying thing has no body of its own: the core tests its path itself.
        foreach (UWPickTarget lOPick in GetComponentsInChildren<UWPickTarget>())
            lOPick.Met = false;

        fFace();
    }

    /// <summary>The record was stepped: the picture glides to the new position over the step's
    /// interval (the period in clock units of 62.5 ms, twice that under Speed).</summary>
    public void OnStepped(bool pbPlayerHasSpeed)
    {
        mOFrom = transform.position;
        mOTo = UWMotionHost.WorldPosition(Record);
        mfSince = 0f;
        mfInterval = fStepSeconds(pbPlayerHasSpeed);

        fFace();
    }

    private float fStepSeconds(bool pbPlayerHasSpeed)
    {
        float lfSeconds = (Record.Period & 7) * UWCritterRules.SlotPitTicks / UWCritter.PitTicksPerSecond;

        return pbPlayerHasSpeed ? lfSeconds * 2f : lfSeconds;
    }

    /// <summary>An arrow's model points along its heading - the record's heading byte, also for a
    /// flight read from the level data and while Freeze Time holds it (2026-10-19; such a record
    /// was a lying arrow in its static octant until then); a picture faces the camera by itself.</summary>
    private void fFace()
    {
        if (!mbIsModel || Record.HeadingByte == miShownHeading)
            return;

        miShownHeading = Record.HeadingByte;
        transform.rotation = Quaternion.LookRotation(UWViewpoint.HeadingByteToDirection(Record.HeadingByte));
    }

    /// <summary>The game tick runs this loop's stages (phase E step E4-11).</summary>
    private void Start()
    {
        UWTickStages.Join(this, UWTickStage.Flights);
    }

    /// <summary>The flights' stage of the game tick (phase E step E4-11): the touch at the launch is the session's step,
    /// once a frame while a flight is shown (E4-7).</summary>
    bool IUWTickLoop.BeforeRule(UWTickStage peStage)
    {
        return !mbEnded;
    }

    void IUWTickLoop.AfterRule(UWTickStage peStage, bool pbResult)
    {
    }

    /// <summary>The picture glides between the steps.</summary>
    private void Update()
    {
        if (mbEnded)
            return;

        mfSince += Time.deltaTime;

        float lfT = mfInterval > 0f ? Mathf.Clamp01(mfSince / mfInterval) : 1f;

        transform.position = Vector3.Lerp(mOFrom, mOTo, lfT);

    }

    /// <summary>The flight is over: the picture goes.</summary>
    public void End()
    {
        mbEnded = true;
        Destroy(gameObject);
    }
}
