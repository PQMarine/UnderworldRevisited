using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The Unity side of one creature: the body, its picture and the registry the driver
    /// walks, around the engine-free UWCreatureActor.
    ///
    /// NOTHING HERE DECIDES. The brain (Assets/UWDataImport/UWData/Creatures/UWCritterBrain.cs) runs
    /// NPCInitialProcessing_seg007_2488 of UW.EXE on the creature's record (UWNpc, its
    /// 27-byte mobile object record) and returns a Motion: heading, speed, facing,
    /// animation slot and frame, the pitch of a flier and when it is next due on the level's
    /// 16-slot clock (UWGameSession.CritterClock). The actor (UWCreatureActor) holds the ICritterHost the brain
    /// asks about the world and raises its events to (UWCreatureHost), and makes the creature's decisions around the
    /// mind; what it cannot answer from the data it asks the session's UWLevelCreatures. This class
    ///
    ///   - is the actor's ICreatureView: it moves the body to the record's spot and interpolates the
    ///     picture between two due updates so a walking creature does not jump every quarter second
    ///     (Docs/AI/brain-and-host.md section 3), shows the Motion on the animator, plays the sounds
    ///     and effects at the body, commits the death on its UWDamageable and keeps the trace;
    ///   - keeps the registry UWCritterDriver walks once per frame (Active) and the index lookup;
    ///   - gives the rest of the port its actor (Actor), which answers for the creature itself.
    ///
    /// The contract between the two halves is Docs/AI/brain-and-host.md; the rules behind the
    /// brain are Docs/AI/creature-ai.md. Everything the brain owns in the record (section 6
    /// of the contract) is never written here or in the actor, with the two exceptions the contract
    /// names: the position after a step and the goal a conversation or spell script sets.
    /// </summary>
    [RequireComponent(typeof(UWDamageable))]
    public class UWCritter : MonoBehaviour, ICreatureView
    {
        /// <summary>What the animation slot of the brain's Motion amounts to, for the callers
        /// that still ask (UWDebugOverlay). Kept as an adapter over the record: Pursuing and
        /// Wandering are the walking animation 0x2C in and out of goal 5, Attacking a swing, a
        /// shot or a spell, Ready the combat idle 0, Idle everything else.</summary>
        public enum StateEnum
        {
            Idle,
            Pursuing,
            Attacking,
            Ready,
            Wandering
        }

        /// <summary>Which attack picture is running; the animator reads the Motion's slot directly, so this only serves the
        /// F1 overlay.</summary>
        public enum AttackKindEnum
        {
            Melee,
            Ranged,
            Magic
        }

        // ------------------------------------------------- Constants

        public const int GoalAttack = UWNpc.GoalAttack;

        /// <summary>Goal 9, holding its ground; the brain writes animation 0 for it itself.</summary>
        public const int GoalDistanceAttack = 9;

        /// <summary>The player's object index and item id as the brain names them.</summary>
        internal const int PlayerIndex = UWCritterBrain.PlayerIndex;

        /// <summary>Fallback height in case a creature has no collider from which its centre could
        /// be read.</summary>
        private const float FallbackEyeHeight = 20f;

        /// <summary>The original's timer ticks per second (spec 1.1; UWPlayerTick is the home).</summary>
        public const float PitTicksPerSecond = UWPlayerTick.PitTicksPerSecond;

        /// <summary>The splash of a drowning creature: the class-7 object with offset 6
        /// (seg006_1477_476, asm line 41433 "push 6"), which is 0x1C6 "a_splash". The id and the
        /// evidence are in UWObjectMechanics.SplashEffectObjectId, because an object falling into
        /// the water uses the same one.</summary>
        private const int SplashEffectObjectId = UWObjectMechanics.SplashEffectObjectId;

        /// <summary>How long a blow's impact flash, blood splat or hit flash shows - on a creature
        /// here, on an object or the world in UWCreaturePort.</summary>
        public const float BlowEffectSeconds = 0.6f;

        // ------------------------------------------------- Components and data

        private UWDamageable _damageable;
        private UWSceneObjects _scene;

        private UWGameSession Session => _scene.Session;

        /// <summary>The creature itself, engine-free: record, row,
        /// index, mind, and the decisions around the mind. Null until Initialise.</summary>
        private UWCreatureActor _actor;

        /// <summary>The creature this component shows; null before Initialise.</summary>
        public UWCreatureActor Actor => _actor;

        /// <summary>The record, null before Initialise.</summary>
        public UWNpc Npc => _actor != null ? _actor.Npc : null;

        /// <summary>The animation slot the record holds.</summary>
        private int Animation => _actor.Animation;

        // ------------------------------------------------- The body

        /// <summary>The LOGICAL position: where the body is after the last applied step. The
        /// transform shows the picture, which catches up over the interval (section 3 of the
        /// contract). Every probe, distance and record write uses this one.</summary>
        private Vector3 _body;

        private Vector3 _pictureFrom;

        private float _pictureStart;

        private float _pictureSeconds;

        // ------------------------------------------------- Damage bookkeeping

        /// <summary>This creature's index in the level's mobile list - who it is to everyone
        /// else's damage attribution.</summary>
        public int Index => _actor != null ? _actor.Index : 0;

        /// <summary>The hit points this creature takes blows on - the body a damage site hands to
        /// IUWWorldBlows.Damage (UWWorld.TargetOf). Damage that nobody dealt (the lava, a damage trap, the
        /// Rune of Warding) is UWBlow.Trap, Lava or Ward.</summary>
        public UWDamageable Damageable => _damageable;

        // ------------------------------------------------- Trace

        private readonly string[] _trace = new string[TraceLength];

        private int _traceNext;

        private const int TraceLength = 8;

        private string _lastEvent = "";

        // ------------------------------------------------- Public adapters

        /// <summary>What the Motion's animation amounts to - see StateEnum.</summary>
        public StateEnum State
        {
            get
            {
                if (Npc == null || IsDead)
                    return StateEnum.Idle;

                switch (Animation)
                {
                    case UWCritterBrain.AnimWalking:
                        return Npc.Goal == GoalAttack ? StateEnum.Pursuing : StateEnum.Wandering;

                    case UWCritterBrain.AnimBackOff:
                        return StateEnum.Wandering;

                    case UWCritterBrain.AnimCombatIdle:
                        return StateEnum.Ready;

                    case UWCritterBrain.AnimMissile:
                    case UWCritterBrain.AnimSpell:
                        return StateEnum.Attacking;

                    default:
                        return Animation >= 1 && Animation <= 3 ? StateEnum.Attacking : StateEnum.Idle;
                }
            }
        }

        /// <summary>Facing in degrees around the vertical axis, same counting as the heading of the
        /// object data (0 = along the positive Z axis): the record's facing eighth times 45. Only
        /// the eighth counts for the picture (adding the fine value made the Slasher stand skewed);
        /// the fine part belongs to the turn limiter.</summary>
        public float FacingDegrees => UWHeadings.EighthToDegrees(Npc != null ? Npc.FacingEighth : 0);

        /// <summary>The facing eighth of the object data, 0 north, clockwise.</summary>
        public int FacingEighth => Npc != null ? Npc.FacingEighth : 0;

        /// <summary>
        /// The animation and frame the record holds right now. The ANIMATOR IS ADDED AFTER this
        /// creature (UWObjectSpawner), so it cannot be told during Initialise; it asks here
        /// instead, and a creature loaded in the middle of a fight shows its saved picture from
        /// the first frame rather than a standing one.
        /// </summary>
        public bool TryGetStoredPicture(out int animation, out int frame)
        {
            animation = _actor != null ? Animation : -1;
            frame = Npc != null ? Npc.Frame : 0;

            return animation >= 0;
        }

        /// <summary>The logical position of the body (the picture may still be catching up): the
        /// record's spot as a world point - for the view, the effects and the remains. The record is
        /// the position (UWWorldCapture.CaptureLevel).</summary>
        public Vector3 BodyPosition => _body;

        public AttackKindEnum AttackKind
        {
            get
            {
                if (Npc == null)
                    return AttackKindEnum.Melee;

                if (Animation == UWCritterBrain.AnimMissile)
                    return AttackKindEnum.Ranged;

                return Animation == UWCritterBrain.AnimSpell ? AttackKindEnum.Magic : AttackKindEnum.Melee;
            }
        }

        /// <summary>The brain, for tools that want to look at the record (F1 overlay).</summary>
        public UWCritterBrain Brain => _actor != null ? _actor.Brain : null;

        // ------------------------------------------------- Setup

        /// <summary>
        /// THE VIEW OF AN ACTOR MADE BEFORE IT: the actor the core made
        /// (UWCreatureMaking, its body's hit points already in the UWDamageable through Use) takes this component as its
        /// picture, and the component sets up as Initialise does after making the actor itself.
        /// </summary>
        public void Attach(UWCreatureActor actor, UWSceneObjects scene)
        {
            _scene = scene;
            _actor = actor;
            _actor.AttachView(this);

            UWNpc npc = actor.HasOwnData ? actor.Npc : null;

            // THE ACTOR IS IN THE WORLD ALREADY: the level build or the placing joined it; the view does not join or leave it.

            // THE RECORD IS THE POSITION: the
            // body stands at the record's eighth and zpos, as the original draws it, and the motion
            // core moves the record. A creature without data keeps the spot the spawner gave it.
            // A WATER CREATURE LIES IN THE WATER, not on it: a water tile's floor height is the
            // water LEVEL - the player swims at it - so UWSettings.SwimmerHeightOffset lowers the
            // body; the animator lifts the picture back by the same.
            Vector3 at = npc != null ? BodyFromRecord() : transform.position;

            transform.position = at;
            _body = at;
            _pictureFrom = at;
            _pictureSeconds = 0f;

            // The record's hit points, the creature saved while dying (its body committed by the actor's
            // death machine, through MarkDestroyed) and the record as the body's only store: see the UWCreatureActor
            // constructor.
            // THE VIEW SHOWS THE ACTOR'S BODY: the actor wires the blow to its mind (CreatureTakesBlow) and the rule below
            // (TakesBlowsRule).
            if (_damageable != null)
            {
                // Blows land on a dying creature: its record stays in the tile list until frame 3
                // (Obj_Rem in critter_ai), the blow finds it and damage_critter runs - crit_die only
                // refuses a second death. The brain does the same (Death); the body has to let the
                // blow through (hit effect and red eyes in the original).
                // As in the original the body asks the actor's death machine (UWCreatureActor.TakesBlows): every blow until
                // the removal at frame 3, its damage too - the world's routing asks the same (UWWorld's CreatureTakesBlows).
                _damageable.Use(_actor.Body);
            }

            // The saved animation and frame are shown by UWCritterAnimator.Initialise, which
            // UWObjectSpawner attaches after this component and which asks TryGetStoredPicture.

            Trace("initialised: goal {0} gtarg {1} attitude {2} slot {3} interval {4} anim 0x{5:X2} facing {6} (+{7}) heading {8}",
                Npc.Goal, Npc.GTarg, Npc.Attitude, Npc.DueSlot, Npc.Interval,
                Animation, Npc.FacingEighth, Npc.FacingResidual, Npc.FineHeading);
        }

        private void Awake()
        {
            _damageable = GetComponent<UWDamageable>();
        }

        /// <summary>The picture goes: the actor shows the core's view again and stays in the world.</summary>
        private void OnDestroy()
        {
            if (_actor != null)
                _actor.DetachView(this);
        }

        /// <summary>The picture between two due updates: the transform moves from where the
        /// previous step left it to the new logical position over the interval's duration
        /// (deviation 17, interpolation). The decision, the frame and the
        /// record change only at the update.</summary>
        private void Update()
        {
            if (_pictureSeconds <= 0f || Session.PlayerState.IsTimeFrozen)
                return;

            float fraction = (Time.time - _pictureStart) / _pictureSeconds;

            if (fraction >= 1f)
            {
                transform.position = _body;
                _pictureSeconds = 0f;
                ShowHeldMotion();

                return;
            }

            transform.position = Vector3.Lerp(_pictureFrom, _body, fraction);
        }

        // ------------------------------------------------- The loop (contract section 1)

        /// <summary>Called by UWCritterDriver once per frame after the level clock advanced: the
        /// actor runs the creature's due updates (UWCreatureActor.RunDueUpdates) and this view shows
        /// each Motion.</summary>
        public void RunDueUpdates(UWCritterClock clock)
        {
            if (_actor != null)
                _actor.RunDueUpdates(clock);
        }

        /// <summary>
        /// After an update: the picture's facing and frame. The animator shows exactly the Motion's
        /// slot and frame until the next update (deviation 20) - with one exception.
        ///
        /// THE LAST STEP OF A WALK GLIDES WITH THE WALKING PICTURE (else creatures moving away seem to
        /// slide). The update moves the body FIRST, with the speed the last update left - the walk's -
        /// and the picture glides over that step (deviation 17); only then the mind decides to stand
        /// (wandering creatures do so all the time) or to get ready, and its standing picture would come
        /// at once: a quarter of a second of a standing picture gliding along. The original has no
        /// glide - the body jumps at the update and shows the new picture there - so no moving
        /// standing picture ever appears in it. So while the body still glides a walking step, the
        /// walk goes on one frame, and the standing (or combat-ready) picture follows when the glide
        /// ends (ShowHeldMotion).
        /// </summary>
        public void ShowMotion(UWCritterBrain.Motion motion)
        {
            if (motion.Culled)
                return;

            UWCritterAnimator animator = GetComponent<UWCritterAnimator>();

            if (animator == null)
                return;

            bool glidingAWalk = _pictureSeconds > 0f && _shownAnimation == UWCritterBrain.AnimWalking
                && (motion.Animation == UWCritterBrain.AnimStanding || motion.Animation == UWCritterBrain.AnimCombatIdle);

            if (glidingAWalk)
            {
                _heldMotion = true;
                _heldAnimation = motion.Animation;
                _heldFrame = motion.Frame;
                _shownFrame = (_shownFrame + 1) & 3;
                animator.ShowMotion(UWCritterBrain.AnimWalking, _shownFrame);

                return;
            }

            _heldMotion = false;
            _shownAnimation = motion.Animation;
            _shownFrame = motion.Frame;
            animator.ShowMotion(motion.Animation, motion.Frame);
        }

        /// <summary>The picture the last update decided, once the walking step it waited for has
        /// glided to its end - see ShowMotion.</summary>
        private void ShowHeldMotion()
        {
            if (!_heldMotion)
                return;

            _heldMotion = false;
            _shownAnimation = _heldAnimation;
            _shownFrame = _heldFrame;

            UWCritterAnimator animator = GetComponent<UWCritterAnimator>();

            if (animator != null)
                animator.ShowMotion(_heldAnimation, _heldFrame);
        }

        /// <summary>What the animator shows (the walk while a step still glides, see ShowMotion),
        /// and the decided picture waiting for the glide's end.</summary>
        private int _shownAnimation = -1;

        private int _shownFrame;

        private bool _heldMotion;

        private int _heldAnimation;

        private int _heldFrame;

        // ------------------------------------------------- The body (contract section 3)

        /// <summary>The body at the record's eighth and height - the picture glides there from
        /// where it is over the interval that has just elapsed (deviation 17, interpolation).
        /// After every step on the motion core (UWCreatureMovement.RunMotion).</summary>
        public void PlaceBody(int interval)
        {
            Vector3 at = BodyFromRecord();

            if ((at - _body).sqrMagnitude < 0.0001f)
            {
                _body = at;
                transform.position = _body;
                _pictureSeconds = 0f;

                return;
            }

            _pictureFrom = transform.position;
            _pictureStart = Time.time;
            _pictureSeconds = GetIntervalSeconds(interval);
            _body = at;
        }

        /// <summary>The body at the record's position at once, picture included (a teleport, the
        /// sleep ambush).</summary>
        public void SetBodyNow()
        {
            _body = BodyFromRecord();
            transform.position = _body;
            _pictureSeconds = 0f;
            ShowHeldMotion();
        }

        /// <summary>The record's z went with its floor (UWTrapEffects.MoveCreaturesWithFloor): the picture by the difference,
        /// where it glides - as the trap host's own walk over the views did.</summary>
        public void FollowFloor(int oldZPos, int newZPos)
        {
            transform.position += Vector3.up * (UWUnits.ZPosToWorld(newZPos) - UWUnits.ZPosToWorld(oldZPos));
        }

        /// <summary>The world point of the record: the centre of its eighth, its zpos, a swimmer
        /// lowered by its offset.</summary>
        private Vector3 BodyFromRecord()
        {
            return new Vector3(
                UWUnits.SubTileToWorldAxis(Npc.RecordTileX, Npc.FineX),
                UWUnits.ZPosToWorld(Npc.ZPos) + GetSwimmerOffset(),
                UWUnits.SubTileToWorldAxis(Npc.RecordTileY, Npc.FineY));
        }

        /// <summary>The seconds one interval of slots lasts: 16 PIT ticks per slot at 256 per
        /// second, twice as long while the player's Speed halves the world's slot advances.</summary>
        private float GetIntervalSeconds(int interval)
        {
            float seconds = Mathf.Max(1, interval) * UWCritterRules.SlotPitTicks / PitTicksPerSecond;

            return Session.PlayerHasSpeed ? seconds * 2f : seconds;
        }

        /// <summary>A world direction as the original's 16-bit heading (0 = +Z north, 0x4000 = +X
        /// east) - for the player's shove (UWPlayerMovement).</summary>
        public static int DirectionToHeading(Vector3 direction)
        {
            return Mathf.RoundToInt(Mathf.Atan2(direction.x, direction.z) / (2f * Mathf.PI) * 0x10000) & 0xFFFF;
        }

        /// <summary>How deep a WATER creature lies below the water level, in world units - see
        /// the placement in Initialise. Zero for everyone else.</summary>
        private float GetSwimmerOffset()
        {
            if (_actor == null || !_actor.IsSwimming)
                return 0f;

            UWSettings settings = _scene.Tuning;

            return settings != null ? settings.SwimmerHeightOffset : 0f;
        }

        /// <summary>Where the creature looks from and shoots from: the centre of its body, not its
        /// feet - otherwise every floor step blocks the view.</summary>
        public Vector3 EyePosition
        {
            get
            {
                UWPickTarget shape = GetComponent<UWPickTarget>();

                return shape != null && shape.HasShape
                    ? new Vector3(_body.x, shape.WorldBounds.center.y, _body.z)
                    : _body + (Vector3.up * FallbackEyeHeight);
            }
        }

        // ------------------------------------------------- ICreatureView: the blow, the death

        /// <summary>This creature as the target of a blow, with its UWDamageable.</summary>
        public UWDamageTarget DamageTarget => UWWorld.TargetOf(this, _damageable);

        /// <summary>This creature as the engine-free searches see it (UWWorld.RefOf).</summary>
        public UWCreatureRef Ref => UWWorld.RefOf(this);

        /// <summary>The body counts as destroyed from now on (UWDamageable.MarkDestroyed raises
        /// Destroyed once) - only the actor's death machine commits a death.</summary>
        public void MarkDestroyed()
        {
            if (_damageable != null)
                _damageable.MarkDestroyed();
        }

        /// <summary>LoadSoundAtCoordinate at the creature: the numbers are the original's, which
        /// UWAudioService plays directly (footsteps 1, 2, 5, 0x0D, 0x0E, 0x17; death 6).</summary>
        public void PlaySound(int sound)
        {
            _scene.Audio.PlayEffectAt(sound, _body);
        }

        /// <summary>Nothing in reach, or the world in the way: sound 0x0A at the attacker (label
        /// C34, CombatMissImpactSound(0)).</summary>
        public void PlayMissSound()
        {
            _scene.Audio.PlayEffectAt(UWSoundEffectId.Miss, _body);
        }

        /// <summary>Sound 4 at this defender with the pre-armour value on a hit; blocked: 7 or 8 at
        /// it - the armour kind read from the ATTACKER's row, as do_miss does
        /// (UWCritterCombat.GetBlockedSound, through UWAttackResolution).</summary>
        public void PlayStruckSound(in UWAttackOutcome outcome)
        {
            // The second game asks the player's last swing whoever struck (do_damage's player_weapon, OtherHitSound).
            if (outcome.Hit)
                _scene.Audio.PlayEffectAt(Session.Game.Combat.OtherHitSound(Session.PlayerState.LastWeaponKind), _body, outcome.HitVolume);
            else
                _scene.Audio.PlayEffectAt(outcome.BlockedSound, _body);
        }

        /// <summary>
        /// The aftermath of a damaging hit on this creature (AttackerAppliesFinalDamage labels
        /// B49-C17): table byte 8 bits 3-4 nonzero the blood splat (class 7 offset 0), else the
        /// impact flash (offset 0x0B), at HitZ[part] eighths of the body height above the feet.
        /// The original starts the animation at frame min(3, damage / 4); the port's effects
        /// play whole (the blood is shown without a start frame), so a heavier blow shows the same splat.
        ///
        /// WHERE IT SITS (do_damage, UnderworldExhumed combat/COMBAT.C): a part whose
        /// armour byte is 0xFF moves the effect to part 0's height, the body (hitloc &amp;= 4); a
        /// missile's part (4 and up) puts it at the missile's own middle (hitz, missile_thwack),
        /// missileZ in zpos.
        /// </summary>
        public void ShowHitEffect(int part, int damage, int missileZ)
        {
            if (_scene == null || _actor == null || !_actor.HasStats)
                return;

            float height = GetHitEffectHeight(part, missileZ);

            _scene.Effects.Show(UWCritterCombat.GetHitEffectObjectId(_actor.Stats),
                _body + (Vector3.up * height), BlowEffectSeconds);
        }

        /// <summary>The height of the blood or flash above this creature's feet, in world units:
        /// HitZ of the part (a part without armour of its own the body's) in eighths of the body, or
        /// a missile's own height missileZ (zpos) for a missile's part - see ShowHitEffect.</summary>
        public float GetHitEffectHeight(int part, int missileZ = 0)
        {
            if (_actor == null || !_actor.HasStats)
                return 0f;

            int radius;
            int height;
            _actor.GetOwnSize(out radius, out height);

            int effectPart = UWCritterCombat.GetEffectPart(_actor.Stats, part);

            if (effectPart >= UWCritterCombat.MissilePartOffset)
                return missileZ > 0 ? (missileZ - Npc.ZPos) * UWWorldScale.ZPosStep : 0f;

            return height * UWWorldScale.ZPosStep * UWCritterCombat.GetHitZ(effectPart) / 8f;
        }

        /// <summary>
        /// The blood or the flash of a hit that did NOT come from this creature's own melee -
        /// an arrow, a thrown rock, a bolt. The original runs the same AttackerAppliesFinalDamage
        /// for a missile (MissileAttackHit_seg022_14BF, label 158B), so the effect is the
        /// creature's own (row byte 8 bits 3-4) at the height of the part hit. The part is the one PickMissilePart
        /// picked for the armour; a missile's hitz is its z
        /// plus half its height (missile_thwack), missileZ.
        /// </summary>
        public void ShowMissileHitEffect(int part, int damage, int missileZ)
        {
            ShowHitEffect(part, damage, missileZ);
        }

        /// <summary>
        /// A land creature ended its step in deep water (UWCreatureActor's OnDrowned): the ONE splash
        /// at its position, and sound 0, the game's water sound - the branch itself calls no
        /// LoadSoundAtCoordinate, so the number is not in the disassembly; the original plays a splash,
        /// and sound 0 is the one the player's own step into water plays
        /// (UWPlayerTerrain).
        /// </summary>
        public void ShowDrowning()
        {
            _scene.Audio.PlayEffectAt(UWSoundEffectId.Water, _body);

            _scene.Effects.Show(SplashEffectObjectId, _body, UWEffectPictures.SplashSeconds);
        }

        /// <summary>Frame 3 of animation 0x0C, after the actor's death machine committed the death and
        /// applied a named creature's: the body goes, once. UWCritterRemains leaves the remains and the
        /// loot and frees the object.</summary>
        public void CompleteDeath()
        {
            // The remains go where the creature LOGICALLY stands, not where its picture happens
            // to have got to - the picture lags behind by up to one interval (ApplyMotion), and
            // for a creature that drowned one interval ago that is the difference between the
            // water tile and the bank. UWCritterRemains reads transform.position.
            transform.position = _body;
            _pictureSeconds = 0f;

            UWCritterRemains remains = GetComponent<UWCritterRemains>();

            if (remains != null)
                remains.CompleteDeath();
            else
                Destroy(gameObject);
        }

        // ------------------------------------------------- What the port asks of the creature (the actor's)

        /// <summary>Its death is committed - it may still be falling (the actor's death machine,
        /// UWCreatureActor.IsDead); the body's flag for a creature never initialised.</summary>
        public bool IsDead => _actor != null ? _actor.IsDead : _damageable != null && _damageable.IsDestroyed;

        // ------------------------------------------------- Trace of the decisions

        /// <summary>A line of the trace, while UWSettings.CritterTrace is on.</summary>
        public void Trace(string format, params object[] arguments)
        {
            UWSettings settings = _scene.Tuning;

            if (settings == null || !settings.CritterTrace)
                return;

            // The message is formatted FIRST and the time put in front afterwards - putting the
            // time in as an extra argument would shift every placeholder by one.
            string text = arguments == null || arguments.Length == 0
                ? format
                : string.Format(format, arguments);

            _trace[_traceNext] = string.Format("{0:F1}s {1}", Time.time, text);
            _traceNext = (_traceNext + 1) % TraceLength;
        }

        /// <summary>An event of the brain: the last one shows in the overlay line, all of them in
        /// the trace.</summary>
        public void Event(string format, params object[] arguments)
        {
            _lastEvent = arguments == null || arguments.Length == 0 ? format : string.Format(format, arguments);
            Trace(_lastEvent);
        }

        /// <summary>
        /// The creature as the F1 panel shows it (UWDebugOverlay): the record's and the actor's numbers through
        /// the engine-free view (UWDebugCreature.FillRecord: goal, target, slot and interval, animation
        /// and frame, the temper bits, the kin alarm), and the scene's part here - the index, the body's
        /// height and the floor under it, the picture's slot and frame, the last event and the trace.
        /// </summary>
        public void FillDebug(UWDataImport.UWData.UWDebugCreature view)
        {
            UWGameSession session = Session;
            UWCritterClock clock = session.CritterClock;

            view.FillRecord(Npc, _actor, session.CritterAlarm, clock != null ? clock.Clock : 0, clock != null ? clock.Phase : 0);

            if (view.HasRecord)
            {
                UWCritterAnimator animator = GetComponent<UWCritterAnimator>();
                UWTile tile = GetTileAt(_body);

                view.Index = Index;
                view.BodyY = _body.y;
                view.TileFloor = tile == null ? -1 : tile.FloorHeight;
                view.PictureSlot = animator == null ? -1 : animator.CurrentSlot;
                view.PictureFrame = animator == null ? -1 : animator.CurrentFrameInSegment;
                view.LastEvent = _lastEvent;
            }

            // The trace, oldest line first. Empty while tracing is off.
            for (int at = 0; at < TraceLength; at++)
            {
                string line = _trace[(_traceNext + at) % TraceLength];

                if (!string.IsNullOrEmpty(line))
                    view.Trace.Add(line);
            }
        }

        private UWTile GetTileAt(Vector3 worldPosition)
        {
            UWTilePos tile = UWTileQueries.WorldToTile(worldPosition.x, worldPosition.z);

            UWLevel level = _scene.Level;

            return level != null && level.TileData != null ? level.GetTile(tile.X, tile.Y) : null;
        }
    }
}
