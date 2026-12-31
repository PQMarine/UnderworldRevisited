#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The creature mind of UW.EXE, engine-free: one creature's update in the order of
    /// NPCInitialProcessing_seg007_2488 (Docs/AI/creature-ai.md 1.4) on its record
    /// (UWNpc), its table row and what the host tells it about the world
    /// (ICritterHost). Everything the original decides on the tile grid is decided here:
    /// perception, temper, the goal state machine, the heading and speed of the next step,
    /// the animation frame, the interval. The physics - the step itself, collisions, doors'
    /// mechanics, the blow's reach scan, projectiles - stays with the host, which applies the
    /// Motion this returns and reports the outcome as a StepResult.
    ///
    /// ORDER OF ONE UPDATE (spec 1.4): Update culls by distance, releases a path an attack
    /// animation made obsolete, then has the host run the PHYSICS of the previous decision
    /// (ICritterHost.RunMotion - the step on the motion core with the values the last goal
    /// routine left in the record), evaluates that step (stuck, drowned), runs the animation
    /// frame machine (a running swing, shot, spell or death ends the update without goal
    /// logic), otherwise NPCBehaviours: kin alarm, damage reaction, target guard, the goal
    /// routine, the turn limiter; then reschedules. So the movement a goal implies happens at
    /// the start of the NEXT due update, as in the original.
    ///
    /// Every rule cites its routine and a line of UW1_asm.asm; the constants live in
    /// UWCritterRules. Where the port keeps a substitute (the path shape, the goal 3 tile
    /// check) the host decides, and this only asks.
    /// </summary>
    public sealed class UWCritterBrain
    {
        /// <summary>
        /// What the body does before the next update: the step along the fine heading with
        /// the momentum of speed * 0x2F over interval * 16 PIT ticks (InitMotionParams
        /// 100347-100380, CalculateMotionTopLevel 41703), the picture (facing, slot, frame),
        /// the pitch of a flier, and when the next update is due. Immutable; the record holds
        /// the same values.
        /// </summary>
        public readonly struct Motion
        {
            /// <summary>False when the creature stands with speed 0 and level pitch
            /// (NeedsToMove_seg007_1798_26D4): no physics this interval.</summary>
            public readonly bool Moves;

            /// <summary>Byte 9, 0..255, 0 = +Y, clockwise, 64 = +X.</summary>
            public readonly int FineHeading;

            /// <summary>Word 2 bits 7-9: the picture's direction.</summary>
            public readonly int FacingEighth;

            /// <summary>Byte 0x13 bits 0-6.</summary>
            public readonly int Speed;

            /// <summary>Momentum times ticks: speed * 0x2F * interval * 16, in the stepper's
            /// sub-units of which 0x2000 make one eighth of a tile (spec 7.2). The absolute
            /// scale is to be confirmed in game; the ratio speed / 20 of the player's full
            /// walk per interval is the robust statement.</summary>
            public readonly int StepSubUnits;

            /// <summary>The same as eighths of a tile.</summary>
            public float StepEighths => StepSubUnits / (float)UWCritterRules.SubUnitsPerEighth;

            /// <summary>Byte 0x14 bits 3-7, 16 level; the vertical component is (pitch - 16) * 64.</summary>
            public readonly int Pitch;

            /// <summary>Byte 0x13 bit 7.</summary>
            public readonly bool Gravity;

            /// <summary>Byte 0x15 bits 0-5: the animation slot.</summary>
            public readonly int Animation;

            /// <summary>Word 0x0B bits 12-15: the frame to show.</summary>
            public readonly int Frame;

            /// <summary>Byte 0x14 bits 0-2: slots until the next update.</summary>
            public readonly int Interval;

            /// <summary>Byte 0x0A bits 0-3 after the reschedule.</summary>
            public readonly int DueSlot;

            /// <summary>The update returned at the distance cull: nothing but DueSlot is new.</summary>
            public readonly bool Culled;

            /// <summary>The object was freed at the end of the death animation; the host must
            /// drop it and never reschedule it.</summary>
            public readonly bool Removed;

            public Motion(UWNpc npc, int animation, bool culled, bool removed)
            {
                Moves = !(npc.IsStanding && npc.Speed == 0 && npc.Pitch == UWCritterRules.FlierPitchLevel);
                FineHeading = npc.FineHeading;
                FacingEighth = npc.FacingEighth;
                Speed = npc.Speed;
                StepSubUnits = npc.Speed * UWCritterRules.MomentumPerSpeedPoint
                    * npc.Interval * UWCritterRules.StepTicksPerInterval;
                Pitch = npc.Pitch;
                Gravity = npc.Gravity;
                Animation = animation;
                Frame = npc.Frame;
                Interval = npc.Interval;
                DueSlot = npc.DueSlot;
                Culled = culled;
                Removed = removed;
            }
        }

        /// <summary>The search results of SearchForGoalTarget_seg007_1798_1CEB.</summary>
        public const int SearchFound = 0;

        public const int SearchLost = 1;

        public const int SearchUnchanged = 2;

        /// <summary>The animation slots the original's routines write (spec 2.1, byte 0x15).</summary>
        public const int AnimCombatIdle = 0x00;

        public const int AnimBash = 0x01;

        public const int AnimMissile = 0x05;

        public const int AnimBackOff = 0x07;

        public const int AnimDying = 0x0C;

        public const int AnimSpell = 0x0D;

        public const int AnimStanding = 0x20;

        public const int AnimWalking = 0x2C;

        /// <summary>The player's object index and item id.</summary>
        public const int PlayerIndex = 1;

        public const int PlayerItemId = UWObjectIds.Adventurer;

        private readonly UWNpc _npc;

        /// <summary>The game's way of holding the animation in the record.</summary>
        private readonly IUWCritterVariant _game;

        private readonly UWObjectClassProperties.Critter _row;

        private readonly int _index;

        /// <summary>The level's random source, clock, kin alarm and path slots.</summary>
        private readonly ICritterServices _services;

        /// <summary>The COMOBJ object height of this creature's kind, for the sight line's eye
        /// height (spec 3.1).</summary>
        private readonly int _ownObjectHeight;

        /// <summary>Byte 1 of the 16 entries of the 16 x 3 ammunition table (OBJECTS.DAT 0x82,
        /// UWObjectProperties' ranged speed), the velocity GetPitchToGTarg divides by.</summary>
        private readonly int[] _missileVelocities;

        public UWNpc Npc => _npc;

        /// <summary>The animation slot the record holds.</summary>
        private int Animation
        {
            get { return _npc.Animation(_game); }
            set { _npc.SetAnimation(_game, value); }
        }

        /// <summary>Its own object height as handed to the constructor (the self-check reads it).</summary>
        public int OwnObjectHeight => _ownObjectHeight;

        /// <summary>
        /// For traces: the goal or target changed (SetNewGoalAndGtarg, ResetGoalAndGtarg, the
        /// reactions) - old goal, new goal, new target. Only the trace listens.
        /// </summary>
        public event Action<int, int, int>? GoalChanged;

        public int Index => _index;

        // ------------------------------------------------- per-update scratch

        private ICritterHost? _host;

        private ICritterHost Host => _host ?? throw new InvalidOperationException("Update names the host.");

        private StepResult _step;

        /// <summary>IsNPCActive_dseg_5c99_2440: the step succeeded (not stuck, not drowning).</summary>
        private bool _active;

        /// <summary>RelatedToMotorCollision_2452, cleared by the flier's door duck.</summary>
        private bool _collided;

        /// <summary>FlyingPitchingRelated_244A: a flier ducked under a door this update.</summary>
        private bool _flierDucked;

        /// <summary>The snapshot of step 7: fine heading, full facing and speed after the physics.</summary>
        private int _fineHeadingBefore;

        private int _fullFacingBefore;

        private int _speedBefore;

        /// <summary>GetDistancesToGTarg_seg007_326B: the target and the vectors to it.</summary>
        private CritterTarget _target;

        private bool _targetFound;

        private int _dx;

        private int _dy;

        private int _tileDist2;

        private int _eighthDist2;

        /// <summary>Guard against the mutual recursion of NPCWanderUpdate and StandStillGoal
        /// running away on a scripted RNG that keeps answering 1.</summary>
        private int _wanderDepth;

        private bool _removed;

        /// <param name="npc">The creature's record.</param>
        /// <param name="game">The game's way of holding the animation in the record.</param>
        /// <param name="row">Its table row.</param>
        /// <param name="index">Its index in the level's master list.</param>
        /// <param name="services">The level's random source, clock, alarm and path slots.</param>
        /// <param name="ownObjectHeight">The COMOBJ object height of its kind.</param>
        /// <param name="missileVelocities">The ammunition table's velocities,
        /// UWObjectProperties.RangedObjectCount entries.</param>
        public UWCritterBrain(UWNpc npc, IUWCritterVariant game, UWObjectClassProperties.Critter row, int index,
            ICritterServices services, int ownObjectHeight, int[] missileVelocities)
        {
            _npc = npc;
            _game = game;
            _row = row;
            _index = index;
            _services = services;
            _ownObjectHeight = ownObjectHeight;
            _missileVelocities = missileVelocities;
        }

        private int Random(int n)
        {
            return n <= 1 ? 0 : _services.Random.Next(n);
        }

        /// <summary>The velocity of entry n of the ammunition table (UWObjectProperties.GetRangedSpeed
        /// takes the object id's low four bits) - GetPitchToGTarg's divisor; the self-check reads it.</summary>
        public int MissileVelocity(int ammoIndex)
        {
            return _missileVelocities[ammoIndex & (UWObjectProperties.RangedObjectCount - 1)];
        }

        private bool IsFlier => _row.IsFlier;

        private int WanderSpeed => _row.WanderSpeed & 0x7F;

        private int PursuitSpeed => _row.MovementSpeed & 0x7F;

        // ------------------------------------------------- the update

        /// <summary>
        /// One creature update (NPCInitialProcessing_seg007_2488, 52586-53399), the physics of
        /// the previous Motion included (RunMotion, step 6). Returns the Motion for the next
        /// interval; Culled and Removed say when it carries nothing.
        /// </summary>
        public Motion Update(ICritterHost host)
        {
            _host = host;
            _step = default(StepResult);
            _removed = false;
            _targetFound = false;
            _wanderDepth = 0;

            // 2. The distance cull (52640-52720, label seg007_1798_25BC): far from the player AND
            // from the view (UWCritterRules.IsFarFromBoth) and not following, the creature is
            // frozen and looked at again half a second later.
            CritterTarget player = host.GetObject(PlayerIndex);

            if (player.Exists && _npc.Goal != 3)
            {
                UWTilePos view = host.ViewTile;

                if (UWCritterRules.IsFarFromBoth(_npc.RecordTileX - player.TileX, _npc.RecordTileY - player.TileY,
                    _npc.RecordTileX - view.X, _npc.RecordTileY - view.Y, _services.Rules.Critter.Sense.FarTilesSquared))
                {
                    _npc.DueSlot = UWCritterClock.FarSlot(_npc.DueSlot);

                    return new Motion(_npc, Animation, true, false);
                }
            }

            // 4. Per-update globals (52787).
            _active = true;
            _flierDucked = false;
            _didMove = false;

            // 5. Path bookkeeping (52800-52825): an animation that is neither walk nor stand
            // drops the path - BEFORE the physics, whose callbacks test the path bit.
            if (Animation != AnimWalking && Animation != AnimStanding && _npc.HasPath)
                ReleasePath();

            // 6. The physics (52702-52990, UWCreatureMotion through the host): the step with the
            // heading, speed and interval the last goal routine left, then what it left behind.
            _step = host.RunMotion();
            _collided = _step.Collided;

            // The step's verdict (seg006_1477_431, 41381-41460): stuck sets interval 1 and
            // clears IsNPCActive; drowning sets the death animation at frame 3.
            if (_step.Stuck)
            {
                _active = false;
                _npc.Interval = UWCritterRules.IntervalStuck;
            }

            // DROWNING (seg006_1477_476, 41417-41460): the land creature's motion callback
            // clears IsNPCActive, spawns the splash and writes byte 0x15 bits 0-5 = 0x0C
            // (41445-41448), word 0x0B bits 12-15 = 3 (41450-41453) and byte 0x14 bits 0-2 = 1
            // (41455-41458) straight into the object. Those writes happen DURING the physics,
            // which is step 6 of the SAME update - so the animation machine of THIS update
            // (step 9) already finds animation 0x0C at frame 3 and removes the creature
            // (53018-53090). NOTHING OF THE DEATH PICTURE IS EVER DRAWN: in the original only
            // the splash shows. We therefore do the
            // bookkeeping here and fall through to the animation machine instead of waiting an
            // interval. Already dying is skipped - a second drowning report must not restart
            // the death.
            // THE HIT POINTS STAY, as in the original: crit_hndlr_walk writes only the sequence 0x0C, frame 3 and rate 1
            // (UnderworldExhumed critter/PATHFIND.C:251-253), no hp. Only a creature of goal 3 or 11 shows it: it skips the animation machine,
            // never reaches the removal and lives on with its hit points and the sequence; a blow
            // to 0 starts no death (Death, crit_die refuses a creature in sequence 0x0C).
            if (_step.Drowned && Animation != AnimDying)
            {
                _active = false;
                Animation = AnimDying;
                _npc.Frame = UWCritterRules.DeathRemovalFrame;
                _npc.Interval = UWCritterRules.IntervalStuck;
                host.OnDrowned();
            }

            // 7. The snapshot after the physics (52900-52985).
            _fineHeadingBefore = _npc.FineHeading;
            _fullFacingBefore = _npc.FullFacing;
            _speedBefore = _npc.Speed;

            // 8, 9. Goals 3 and 11 skip the animation machine (label seg007_1798_2849).
            if (UWCritterRules.SkipsAnimationMachine(_npc.Goal))
                Behaviours();
            else
                AnimationMachine();

            if (_removed)
                return new Motion(_npc, Animation, false, true);

            // 10. Reschedule (53373).
            _npc.DueSlot = UWCritterClock.NextSlot(_npc.DueSlot, _npc.Interval);

            return new Motion(_npc, Animation, false, false);
        }

        /// <summary>The animation frame machine (52990-53355): each attack branch ends the
        /// update without the goal routine.</summary>
        private void AnimationMachine()
        {
            int anim = Animation;
            int frame = _npc.Frame;

            if (anim == AnimDying)
            {
                // Frame 3: SpecialDeathCases(obj, 1), unlink, loot, remains, inventory, free the
                // object (label seg007_1798_2875, 53030-53090).
                if (frame == UWCritterRules.DeathRemovalFrame)
                {
                    Host.OnDeathFinished();
                    _removed = true;

                    return;
                }

                _npc.Frame = (frame + 1) & 0xF;

                return;
            }

            if (anim >= 1 && anim <= 3)
            {
                // Frame 0 against the player starts the combat music (53136-53160); frame 4 is
                // the blow (seg007_1798_29CF, seg007_1798_2A29, 53040-53080). The swing-started
                // event fires here and not in ChooseMeleeAttackToMake, because a swing rolled
                // at 65..100 squared eighths is overwritten by NPC_Goto's walk in the same
                // update (spec 6.5) and only one that reaches this machine is real.
                if (frame == 0)
                {
                    Host.OnSwingStarted(anim - 1);

                    if (_npc.GTarg == PlayerIndex)
                        Host.PlayMusic(_services.Game.Facts.Critter.CombatTheme, true);
                }

                if (frame == UWCritterRules.MeleeHitFrame)
                {
                    ExecuteAttack(anim - 1);
                    Animation = AnimCombatIdle;
                    _npc.Frame = 0;
                    _npc.ChargeIndex = 0;
                }
                else
                    _npc.Frame = (frame + 1) & 0xF;

                return;
            }

            if (anim == AnimSpell && _npc.SpellSlot != 0)
            {
                // Frame 4: pitch to the target, SpellTrapWandCast(table byte 0x29 + slot)
                // (seg007_1798_2AAD, 53276).
                if (frame == UWCritterRules.MeleeHitFrame)
                {
                    GetDistancesToGTarg();

                    int pitch = PitchToTarget(0x1E, false);

                    Host.OnSpellCast(_row.SpellOfSlot(_npc.SpellSlot), pitch);
                    Animation = AnimCombatIdle;
                    _npc.Frame = 0;
                    _npc.SpellSlot = 0;
                }
                else
                    _npc.Frame = (frame + 1) & 0xF;

                return;
            }

            if (anim == AnimMissile)
            {
                // Frame 4: NPCMissileLaunch with the ammunition of table byte 0x20 bits 1-4
                // (seg007_1798_2B63).
                if (frame == UWCritterRules.MeleeHitFrame)
                {
                    GetDistancesToGTarg();

                    int ammo = _row.AmmunitionIndex;
                    int pitch = PitchToTarget(MissileVelocity(ammo), true);

                    Host.OnMissileLaunched(ammo, pitch);
                    Animation = AnimCombatIdle;
                    _npc.Frame = 0;
                }
                else
                    _npc.Frame = (frame + 1) & 0xF;

                return;
            }

            Behaviours();
        }

        /// <summary>NPCExecuteAttack_seg022_15DE at frame 4 (83437): the host runs the reach
        /// scan and the skill check; this hands it the swing type RNG(9), the charge table
        /// value and the flanking bonus of the two facings (CalcFlankingBonus, 81871).</summary>
        private void ExecuteAttack(int attack)
        {
            GetDistancesToGTarg();

            int charge = _services.Rules.Critter.ChargeTable[_npc.ChargeIndex & 0xF];
            int swing = Random(UWCritterRules.SwingTypeRoll);
            int flank = _targetFound
                ? UWCritterRules.GetFlankingBonus(_npc.FacingEighth, _target.FacingEighth)
                : 0;

            Host.OnBlow(_npc.GTarg, attack, charge, swing, flank);
        }

        // ------------------------------------------------- NPCBehaviours_seg007_1798_2C4A (53405-54064)

        private void Behaviours()
        {
            _npc.NewDestination = false;
            _npc.IsStanding = false;

            // GOAL 11, AND IN THE SECOND GAME THE HELD GOAL 15, GO STRAIGHT TO THE GOAL (uw2 AI.C critter_mv: "if (goal ==
            // 0xB || goal == 0xF) goto do_goal"): no footsteps, no alarm, no reaction to the blow - it stays held, the attacker
            // kept for when the hold ends.
            bool held = _npc.Goal == UWTargetSpellRulesUw2.HeldGoal && _services.Game.Facts.Critter.CountsDownHeldGoal;

            if (_npc.Goal != 11 && !held)
            {
                Footsteps();

                // Passive kinds (table byte 0x0A bit 1) skip the alarm and the reaction (53508-53516).
                if (!_row.IsPassive)
                {
                    KinAlarm();
                    DamageReaction();
                }
            }

            SwitchGoals();
            TurnLimiter();
        }

        /// <summary>The footstep sound of a walking creature on odd frames, by the category of
        /// table byte 0x10 (53431-53500).</summary>
        private void Footsteps()
        {
            if (Animation != AnimWalking || (_npc.Frame & 1) == 0)
                return;

            // The game's table (IUWCritterVariant.FootstepSound): the second game's differs.
            int sound = _services.Game.Critter.FootstepSound(_row.FootstepCategory, _npc.Frame);

            if (sound >= 0)
                Host.PlaySound(sound);
        }

        /// <summary>The kin alarm (53514-53600, spec 4.2): same kind or an ally, within the
        /// hearing range in Manhattan tiles, within 0x200 PIT ticks of the player's blow.</summary>
        private void KinAlarm()
        {
            UWCritterAlarm alarm = _services.Alarm;

            bool ally = _npc.IsAlly;
            bool kin = !ally && _index != alarm.Index && _row.GeneralType == alarm.Kind
                && !_npc.AttitudeLocked;

            if (!kin && !ally)
                return;

            if (!alarm.IsFresh(_services.Clock))
                return;

            int manhattan = Math.Abs(_npc.RecordTileX - alarm.TileX) + Math.Abs(_npc.RecordTileY - alarm.TileY);

            if (manhattan >= _row.NoiseRange)
                return;

            _npc.Attitude = UWNpc.AttitudeHostile;
            _npc.TargetConfirmed = true;

            if (_npc.Goal != 6 && _npc.Goal != 9)
            {
                SetNewGoal(5, ally ? alarm.Index : PlayerIndex);
                _npc.SetDestination(alarm.TileX, alarm.TileY, alarm.FloorLevel);
            }
        }

        /// <summary>
        /// The damage reaction (53603-53866, spec 4.3, decision 3): gated on byte 0x12; only
        /// the player's blows and those of or against allies provoke. A far hit that cannot be
        /// answered with magic sets the relentless bit and goal 5 without a roll; the bits 5
        /// and 4 decide the next hits; a close hit rolls the morale check once.
        /// </summary>
        private void DamageReaction()
        {
            int attacker = _npc.Attacker;

            if (attacker == 0)
                return;

            bool react = attacker == PlayerIndex || _npc.IsAlly;

            if (!react)
                react = Host.GetObject(attacker).IsAlly;

            if (!react)
                return;

            if (_npc.GTarg != attacker)
                _npc.GTarg = attacker;

            // A DEAD ATTACKER skips the reaction and KEEPS the attacker and the tally (critter_mv,
            // UnderworldExhumed AI.C: "if (!set_up_target()) goto do_goal", past the two clears):
            // the reaction is tried again next update and the tally grows on until a live attacker
            // is handled.
            if (!GetDistancesToGTarg())
                return;

            if (attacker == PlayerIndex)
            {
                _npc.Attitude = UWNpc.AttitudeHostile;
                _npc.SetDestination(_target.TileX, _target.TileY, _target.FloorLevel);
                _npc.TargetConfirmed = true;
            }

            int goal;

            // Label seg007_1798_2F8C, 53775-53830.
            if (_tileDist2 > _services.Rules.Critter.Follow.NearTilesSquared
                && (!_row.IsCaster || Host.IsMagicBlockedAt(_npc.RecordTileX, _npc.RecordTileY)))
            {
                _npc.Relentless = true;
                goal = 5;
            }
            else if (_npc.Relentless)
                goal = 5;
            else if (_npc.MadeStand)
                goal = 9;
            else
                goal = MoraleCheck() ? 6 : 5;

            SetNewGoal(goal, attacker);
            _npc.Attacker = 0;
            _npc.DamageTaken = 0;
        }

        /// <summary>seg007_1798_3383 (54196-54277): RNG(4) is rolled only when the early exits
        /// did not decide, so the RNG stream stays the original's.</summary>
        private bool MoraleCheck()
        {
            int vitality = _row.Vitality;
            int hp = _npc.HitPoints;
            int morale = _row.Morale;
            int damage = _npc.DamageTaken;
            bool result;

            if (UWCritterRules.MoraleCheckDecided(vitality, hp, damage, out result))
                return result;

            return UWCritterRules.MoraleCheck(vitality, hp, morale, damage, Random(_services.Rules.Critter.Sense.MoraleRoll));
        }

        /// <summary>The goal switch (SwitchGoals_seg007_1798_3247, 54066) with the target
        /// validity guard for goals 3, 5, 6, 9 (53880-53960, 54108).</summary>
        private void SwitchGoals()
        {
            int goal = _npc.Goal;

            if (goal == 3 || goal == 5 || goal == 6 || goal == 9)
            {
                if (!_targetFound && !GetDistancesToGTarg())
                {
                    ResetGoal();

                    return;
                }
            }

            switch (goal)
            {
                case 0:
                case 4:
                case 7:
                    StandStillGoal();
                    break;

                case 1:
                    Goto(_npc.HomeX, _npc.HomeY, Host.FloorLevelAt(_npc.HomeX, _npc.HomeY));
                    break;

                case 2:
                    WanderUpdate();
                    break;

                case 3:
                    Goal3();
                    break;

                case 5:
                    Goal5();
                    break;

                case 6:
                    Goal6();
                    break;

                case 8:
                    Goal8();
                    break;

                case 9:
                    Goal9();
                    break;

                case 10:
                    Goal10();
                    break;

                case 11:
                    Goal11();
                    break;

                case 12:
                    Goal12();
                    break;

                default:
                    // Goals 13-15: interval 7 and nothing else (54050-54056).
                    _npc.Interval = UWCritterRules.IntervalUnknownGoal;

                    // THE SECOND GAME'S HELD GOAL 15 (AI.C case 15, Paralyze): it stands, and its target counts the steps
                    // down to letting go (critter_discard_goal).
                    if (goal == UWTargetSpellRulesUw2.HeldGoal && _services.Game.Facts.Critter.CountsDownHeldGoal)
                    {
                        if (_active)
                            _npc.Speed = 0;

                        if (_npc.GTarg > 0)
                            _npc.GTarg--;
                        else
                            ResetGoal();
                    }

                    break;
            }
        }

        // ------------------------------------------------- goal writers with a trace

        private void SetNewGoal(int goal, int gTarg)
        {
            int old = _npc.Goal;

            _npc.SetNewGoal(goal, gTarg);
            GoalChanged?.Invoke(old, goal, gTarg);
        }

        private void ResetGoal()
        {
            int old = _npc.Goal;

            _npc.ResetGoal();
            GoalChanged?.Invoke(old, _npc.Goal, _npc.GTarg);
        }

        // ------------------------------------------------- GetDistancesToGTarg_seg007_326B (54088-54190)

        /// <summary>The target and the vectors to it in eighths and tiles. False (the
        /// original's 0) when the target does not exist or has no hit points.</summary>
        private bool GetDistancesToGTarg()
        {
            // DEVIATION 63 (see Docs/AI/creature-ai.md): a follower (goal 3) without a target
            // follows the player. The level data of the Void gives the Slasher of Veils goal 3
            // and target 0; GetDistancesToGTarg_seg007_326B does not check it - LookupObjectByIndex
            // returns a null pointer and the original reads its target out of the interrupt
            // table at 0000:0000 - yet in the original he follows the player. We take target 0
            // as the player for a follower instead of as none.
            int target = _npc.GTarg == 0 && _npc.Goal == 3 ? PlayerIndex : _npc.GTarg;

            _target = Host.GetObject(target);
            _targetFound = _target.Exists && _target.HitPoints != 0;

            if (!_targetFound)
                return false;

            _dx = _target.X - _npc.EighthsX;
            _dy = _target.Y - _npc.EighthsY;
            _eighthDist2 = (_dx * _dx) + (_dy * _dy);

            int tx = _target.TileX - _npc.RecordTileX;
            int ty = _target.TileY - _npc.RecordTileY;

            _tileDist2 = (tx * tx) + (ty * ty);

            return true;
        }

        private bool OnTargetTile => _target.TileX == _npc.RecordTileX && _target.TileY == _npc.RecordTileY;

        private int FloorDifference => Math.Abs(_target.FloorLevel - _npc.FloorLevel);

        // ------------------------------------------------- Perception (spec 3)

        /// <summary>
        /// SearchForGoalTarget_seg007_1798_1CEB (51655-51914): heard within hear2 / 4 (strict),
        /// seen within see^2 when the target's eighth is the facing or a neighbour and the
        /// sight line is clear, unchanged within hear2 * 4, else lost. The target's tile goes
        /// out; bit 0 is written on seen and lost only.
        ///
        /// THE TWO NIBBLES the host hands in are the original's row byte 0x1D: loudness low,
        /// visibility high, both from UWPlayerVitals. Complete: the speed
        /// term while moving, the stealth spells on both bases
        /// (ApplyDefenceStealthBonuses_ovr133_65D), the visibility 15 - Sneak / 5, and the
        /// easy-move base of four for an EASY MOVEMENT step - the three arrows
        /// under the compass (UWPlayerVitals.ReportEasyMovementStep). The decay runs as in the
        /// original, one step per eight calls; only the call rate is ours - the original calls it
        /// once per frame of its game loop, whose rate depends on the machine (deviation 24, see
        /// UWPlayerNoise.QuietnessCallTicks: 32 a second on the game's clock).
        ///
        /// THE LIGHT LEVEL does not belong here: it goes from PLAYER.DAT byte 0x63 to the
        /// renderer's shading table and nowhere near this check.
        /// </summary>
        private int SearchForTarget(out int tx, out int ty)
        {
            UWRulesCritter rules = _services.Rules.Critter;

            tx = _target.TileX;
            ty = _target.TileY;

            int dx = _target.TileX - _npc.RecordTileX;
            int dy = _target.TileY - _npc.RecordTileY;
            int d2 = (dx * dx) + (dy * dy);

            int hear = _target.Loudness * _row.NoiseRange / 16;
            int hear2 = hear * hear;

            if (hear2 / rules.Sense.HearingDivisor > d2)
                return SearchFound;

            int see = _target.Visibility * _row.SightRange / 16;

            if (d2 <= see * see)
            {
                if (UWCritterRules.IsFacing(_npc.FacingEighth, dx, dy)
                    && Host.HasLineOfSight(_npc.EighthsX, _npc.EighthsY, _npc.ZPos + _ownObjectHeight,
                        _target.X, _target.Y, _target.ZPos + _target.ObjectHeight))
                {
                    _npc.TargetConfirmed = true;

                    return SearchFound;
                }
            }

            if (hear2 * rules.Sense.LostMultiplier > d2)
                return SearchUnchanged;

            _npc.TargetConfirmed = false;

            return SearchLost;
        }

        /// <summary>TurnTowardsTarget_seg007_1798_1F1A (51920-52010): argument 0 turns the
        /// facing eighth one step the shorter way and reports facing; argument 1 is the fine
        /// turn of shots and spells (seg007_1798_2123).</summary>
        private bool TurnTowardsTarget(bool fine)
        {
            if (fine)
                return FineTurnTowards(_dx, _dy);

            int relative = (UWCritterRules.GetVectorHeading(_dx, _dy) - _npc.FacingEighth + 8) % 8;

            if (relative == 0)
                return true;

            _npc.FacingEighth = (_npc.FacingEighth + (relative <= 4 ? 1 : -1)) & 7;

            return false;
        }

        /// <summary>seg007_1798_2123 (52174-52376): the full facing snaps to the heading of the
        /// vector (FineHeadingOf, the original's table arctangent) when within 0x20 of it (and
        /// reports facing), else turns 0x20 the shorter way. A zero vector counts as facing.</summary>
        private bool FineTurnTowards(int dx, int dy)
        {
            if (dx == 0 && dy == 0)
                return true;

            int current = _npc.FullFacing;
            int wanted = FineHeadingOf(dx, dy);
            int d = (wanted - current) & 0xFF;

            if (d < UWCritterRules.TurnLimitPerUpdate || d > 0x100 - UWCritterRules.TurnLimitPerUpdate)
            {
                _npc.SetFullFacing(wanted);

                return true;
            }

            _npc.SetFullFacing((current + (d < 0x80 ? UWCritterRules.TurnLimitPerUpdate : -UWCritterRules.TurnLimitPerUpdate)) & 0xFF);

            return false;
        }

        /// <summary>
        /// The fine heading of a vector, 0..255 with 0 = +Y and 64 = +X, as seg007_1798_2123
        /// (turn_real_fine, UnderworldExhumed AI.C) computes it: the length by the original's
        /// five-round root (cSqRt, UWVanillaMath.Sqrt), the vector over it as sine (dy) and cosine
        /// (dx) in 1.15 - a component equal to the length, either way, is 0x7FFF or -0x8000 -,
        /// the table arctangent of the two (cAtan2, UWVanillaMath.Atan2), and 0x40 minus its high
        /// byte.  Zero for the zero vector, which the turn takes as faced before asking.
        ///
        /// The high byte is taken before the subtraction, so the heading rounds towards +X from +Y
        /// instead of to the nearest (as Math.Atan2 would): about half of all vectors turn one step further (of those
        /// within the casting range, 7608 of 16128 by one), a few up to six where the root is off,
        /// and the shortest diagonals (1, 1) by a whole eighth - their length comes out as 1, both
        /// components as 1.0, and the arccosine of 1.0 is the x axis.
        ///
        /// The original hands the turn its vector as signed chars but measures the length from the
        /// whole differences; the turn is asked only within eight tiles (crit_magik_attack,
        /// crit_missile_attack), where the two are the same.
        /// </summary>
        public static int FineHeadingOf(int dx, int dy)
        {
            int dist = UWVanillaMath.Sqrt((dx * dx) + (dy * dy));

            if (dist == 0)
                return 0;

            int angle = UWVanillaMath.Atan2(UnitComponent(dy, dist), UnitComponent(dx, dist));

            return (0x40 - (angle >> 8)) & 0xFF;
        }

        /// <summary>One component of the vector over its length in 1.15, as turn_real_fine forms
        /// it: 0x7FFF and -0x8000 when it equals the length, else (value &lt;&lt; 15) / length,
        /// divided towards zero and kept as a 16-bit word.</summary>
        private static int UnitComponent(int value, int dist)
        {
            if (value == dist)
                return 0x7FFF;

            if (-value == dist)
                return -0x8000;

            return (short)(((long)value << 15) / dist);
        }

        /// <summary>ReactToPlayerPresence_seg007_1AF6 (51383-51507) at the end of a wander
        /// step: standing or facing an armed player, it looks at him within 0x90 squared eighths.</summary>
        private void ReactToPlayerPresence()
        {
            CritterTarget player = Host.GetObject(PlayerIndex);

            if (_npc.Speed != 0 && !player.WeaponDrawn)
                return;

            _npc.GTarg = PlayerIndex;

            if (!GetDistancesToGTarg())
                return;

            if (_eighthDist2 >= _services.Rules.Critter.Sense.ReactToPlayerDistanceSquared)
                return;

            int heading = UWCritterRules.GetVectorHeading(_dx, _dy);

            _npc.Speed = 0;
            Animation = AnimStanding;
            _npc.Interval = UWCritterRules.IntervalStanding;

            if (Random(2) != 0)
                _npc.AdvancePhase();

            _npc.SetFacing(heading);
        }

        /// <summary>
        /// MaybeVectorsToPlayer_seg007_1798_181D (50985-51156): a heading is bent away from
        /// the player when he is within the distance (squared compare, strict); the bend itself
        /// is UWCritterRules.BendAwayFromPlayer (crit_avoid_player).
        /// </summary>
        private int MaybeVectorsToPlayer(int heading, int distance)
        {
            CritterTarget player = Host.GetObject(PlayerIndex);

            if (!player.Exists)
                return heading;

            int dx = player.X - _npc.EighthsX;
            int dy = player.Y - _npc.EighthsY;
            int d2 = (dx * dx) + (dy * dy);

            if (distance * distance <= d2)
                return heading;

            int away = ((UWCritterRules.GetVectorHeading(dx, dy) + 4) & 7) << 5;

            return UWCritterRules.BendAwayFromPlayer(heading, away);
        }

        // ------------------------------------------------- Goals 0, 4, 7, 8 (spec 6.1)

        /// <summary>StandStillGoal_seg007_1798_6B0 (48640-48864): a hostile one turns towards
        /// noises and searches with its initiative; then the pose of its goal.</summary>
        private void StandStillGoal()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (!_active)
                return;

            if (_npc.Attitude == UWNpc.AttitudeHostile)
            {
                _npc.GTarg = PlayerIndex;

                if (GetDistancesToGTarg())
                {
                    if (_npc.TargetConfirmed)
                    {
                        SetNewGoal(5, PlayerIndex);

                        return;
                    }

                    if (_npc.HeardSomething)
                    {
                        // Note the two rolls differ: <= for the turn, < for the search (48696, 48713).
                        if (Random(rules.Sense.InitiativeRoll) <= _row.Initiative)
                            TurnTowardsTarget(false);
                        else
                            _npc.HeardSomething = false;
                    }

                    if (Random(rules.Sense.InitiativeRoll) < _row.Initiative)
                    {
                        int tx, ty;
                        int result = SearchForTarget(out tx, out ty);

                        if (result == SearchFound)
                        {
                            _npc.TargetConfirmed = true;
                            _npc.SetDestination(tx, ty, _target.FloorLevel);
                            SetNewGoal(5, PlayerIndex);

                            return;
                        }

                        if (result == SearchUnchanged)
                        {
                            _npc.HeardSomething = true;

                            // Walk over and look (48760-48790).
                            if (Random(rules.Sense.UnchangedCoin) == 0)
                            {
                                Goto(tx, ty, _target.FloorLevel);

                                return;
                            }
                        }
                    }
                }
            }

            // THE POSE OF THE GOAL (crit_guard's tail, UnderworldExhumed AI.C): wander for goal 2,
            // stand for goals 0 and 7, and crit_mill for EVERY OTHER GOAL - not only 4: the wander
            // step's hostile half reaches this routine with goals 1, 3, 5, 8 or 12 too, and
            // crit_mill turns a hostile one into a guard (goal 4).
            switch (_npc.Goal)
            {
                case 2:
                    WanderUpdate();
                    break;

                case 0:
                case 7:
                    StandPose(false);
                    break;

                default:
                    Goal8();
                    break;
            }
        }

        /// <summary>
        /// The stand pose: interval 6, speed 0, animation 0x20, frame++ with probability 1/2
        /// (48130-48214, 48819-48836). THE STANDING BIT (byte 0x15 bit 6, which spares the physics)
        /// only for the wander step's stand (crit_drunkwalk, UnderworldExhumed AI.C): the stand of
        /// a guard (crit_guard, goals 0 and 7), a talker (crit_talk) and a hoverer at home
        /// (crit_hover) leaves it clear, and as Behaviours clears it every update their physics
        /// runs - they fall when the floor under them drops and burn on lava.
        /// </summary>
        private void StandPose(bool standingBit)
        {
            _npc.Interval = UWCritterRules.IntervalStanding;
            _npc.Speed = 0;
            Animation = AnimStanding;

            if (standingBit)
                _npc.IsStanding = true;

            if (Random(2) != 0)
                _npc.AdvancePhase();
        }

        /// <summary>Goal8_seg007_1798_5DF (48522-48634) for goals 4 and 8: hostile becomes 4;
        /// beyond the travel range it walks home, else it wanders.</summary>
        private void Goal8()
        {
            if (!_active)
                return;

            if (_npc.Attitude == UWNpc.AttitudeHostile && _npc.Goal != 4)
            {
                SetNewGoal(4, PlayerIndex);

                return;
            }

            int dx = _npc.HomeX - _npc.RecordTileX;
            int dy = _npc.HomeY - _npc.RecordTileY;
            int range = _row.TravelRange;

            if ((dx * dx) + (dy * dy) > _services.Rules.Critter.Leash.HomeRangeFactor * range * range)
                Goto(_npc.HomeX, _npc.HomeY, Host.FloorLevelAt(_npc.HomeX, _npc.HomeY));
            else
                WanderUpdate();
        }

        // ------------------------------------------------- Goal 2 (spec 6.3)

        /// <summary>NPCWanderUpdate_seg007_1798_1 (47653-48272): stop-and-go by restlessness,
        /// switched only at frame 3; a hostile one runs StandStillGoal on half its updates.</summary>
        private void WanderUpdate()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (_npc.HasPath)
                ReleasePath();

            if (!_active)
            {
                _npc.Interval = UWCritterRules.IntervalStuck;

                return;
            }

            // [47781] The mutual recursion with StandStillGoal is the original's; the depth
            // guard only stops a scripted RNG that never answers 0.
            if (_npc.Attitude == UWNpc.AttitudeHostile && _wanderDepth < 8
                && Random(rules.Wander.HostileStandChance) == 1)
            {
                _wanderDepth++;
                StandStillGoal();

                return;
            }

            if (IsFlier)
            {
                // [47817-47868] HIGH UP BY ITS OWN HEIGHT, not the floor's (crit_drunkwalk,
                // UnderworldExhumed AI.C: myzpos > 0xE), so a bat near the ceiling over a low floor dips.
                int floor = Host.FloorLevelAt(_npc.RecordTileX, _npc.RecordTileY);

                if (_npc.FloorLevel > 14)
                    _npc.Pitch = UWCritterRules.FlierPitchDown + Random(3);
                else if (_npc.FloorLevel < floor + 2)
                    _npc.Pitch = UWCritterRules.FlierPitchLevel + Random(3);
                else
                    _npc.Pitch = UWCritterRules.FlierPitchDown + Random(5);
            }

            int restlessness = _row.Restlessness;

            if (Animation == AnimStanding)
            {
                if (Random(rules.Wander.RestlessnessRoll) < restlessness && _npc.Frame == 3)
                    Animation = AnimWalking;
            }
            else
            {
                // ANY OTHER PICTURE BECOMES THE WALK (crit_drunkwalk, UnderworldExhumed AI.C: "else
                // SET_SEQ(meptr, SEQ_WALK)"): a creature that drops into the wander step from the
                // combat stance (0) or backing off (7) walks off in the walking picture.
                if (!(restlessness >= Random(rules.Wander.RestlessnessRoll)) && _npc.Frame == 3)
                    Animation = AnimStanding;
                else
                    Animation = AnimWalking;
            }

            bool walking = Animation != AnimStanding;

            if (walking)
            {
                // A bump with unchanged heading: a quarter turn, no step, no frame advance
                // (47988-48000).
                if (_collided && !_step.HeadingDeflected)
                {
                    _npc.FineHeading = (_npc.FineHeading
                        + (Random(2) != 0 ? UWCritterRules.QuarterTurn : -UWCritterRules.QuarterTurn)) & 0xFF;
                    _npc.SetFullFacing(_npc.FineHeading);
                    _npc.Speed = 0;

                    return;
                }

                if (Random(rules.Wander.DeflectRoll) < restlessness + rules.Wander.DeflectBonus)
                    _npc.FineHeading = (_npc.FineHeading + Random(2 * UWCritterRules.DeflectionHalfRange)
                        - UWCritterRules.DeflectionHalfRange) & 0xFF;

                if (!_step.HeadingDeflected)
                    _npc.FineHeading = MaybeVectorsToPlayer(_npc.FineHeading, rules.Wander.AvoidPlayerEighths);
            }
            else
            {
                if (Random(rules.Wander.IdleTurnRoll) < restlessness)
                    _npc.FineHeading = (_npc.FineHeading + Random(2 * UWCritterRules.DeflectionHalfRange)
                        - UWCritterRules.DeflectionHalfRange) & 0xFF;
            }

            // THE PICTURE LOOKS WHERE THE FEET GO: every path of the wander step ends at label
            // seg007_1798_2E9 (48144-48182), which writes the fine heading AND the full facing
            // (eighth and residual) from it, deflected or not. Without this the wanderer walks
            // sideways.
            _npc.SetFullFacing(_npc.FineHeading);

            if (!walking)
                StandPose(true);
            else
            {
                // [48233-48249]
                _npc.IsStanding = false;
                _npc.Speed = WanderSpeed;
                _npc.Interval = UWCritterRules.IntervalWalking;
                _npc.AdvancePhase();
            }

            ReactToPlayerPresence();
        }

        // ------------------------------------------------- Goal 3 (spec 6.4)

        /// <summary>seg007_1798_3E4 (48278-48516): the follower swings for show within 2
        /// tiles^2, teleports beyond 64 to four tiles short of the target, walks between.</summary>
        private void Goal3()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (_tileDist2 <= rules.Follow.NearTilesSquared)
            {
                if (!_active)
                    return;

                Animation = AnimBash;
                _npc.AdvancePhase();
                _npc.Speed = 0;
                _npc.SetFacing(UWCritterRules.GetVectorHeading(_dx, _dy));
                _npc.Interval = UWCritterRules.IntervalWalking;

                return;
            }

            if (_tileDist2 > rules.Follow.TeleportTilesSquared)
            {
                // [48458-48471] four tiles short of the target on the line towards the follower. The
                // host puts the record there - tile, eighth 4/4, the tile's height times eight
                // (seg007_1798_3E4, UnderworldExhumed AI.C) - and relinks it. The root is the
                // original's cSqRt (AI.C), five Newton rounds (UWVanillaMath.Sqrt).
                int root = UWVanillaMath.Sqrt(_tileDist2);
                int x = _target.TileX + ((_npc.RecordTileX - _target.TileX) * rules.Follow.TeleportShortTiles / root);
                int y = _target.TileY + ((_npc.RecordTileY - _target.TileY) * rules.Follow.TeleportShortTiles / root);

                Host.Teleport(x, y);

                return;
            }

            if (_active)
                Goto(_target.TileX, _target.TileY, _target.FloorLevel);
        }

        // ------------------------------------------------- Goal 5 (spec 6.5)

        /// <summary>NPC_Goal5_Attack_seg007_1798_891 (48870-49198): melee, missile or magic,
        /// the leash, then AttackGoalSearchForTarget.</summary>
        private void Goal5()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (!_active)
                return;

            int standoff = rules.Spell.StandTiles;

            if (Host.TybalOrbStands && _row.GeneralType == UWCritterRules.OrbMageKind)
                standoff = rules.Spell.OrbMageStandTiles;

            int d2 = _eighthDist2;
            int homeDx = _npc.HomeX - _npc.RecordTileX;
            int homeDy = _npc.HomeY - _npc.RecordTileY;
            int d2Home = (homeDx * homeDx) + (homeDy * homeDy);

            if (_npc.GTarg == PlayerIndex)
                _npc.Attitude = UWNpc.AttitudeHostile;

            bool started = false;

            if ((d2 < rules.Melee.DistanceSquared || OnTargetTile)
                && (FloorDifference < rules.Melee.HeightLevels || IsFlier))
            {
                ChooseMeleeAttack(d2);
            }
            else if (_row.SpellPower > 0)
            {
                if (!TryMagicAttack() && _row.IsCaster)
                    started = StartMagicAttack();
            }
            else if (_row.HasMissileWeapon)
                started = TryMissile();

            if (started)
            {
                // Sight and facing were given: an attack runs, or the creature stands this
                // update (49045-49097).
                int anim = Animation;

                if (anim == AnimMissile || anim == AnimSpell || anim == AnimBash)
                    return;

                Animation = AnimCombatIdle;
                _npc.Interval = UWCritterRules.IntervalWalking;
                _npc.AdvancePhase();
                _npc.Speed = 0;

                return;
            }

            // The leash (49129-49172).
            int range = _row.TravelRange;

            if (d2 > rules.Leash.TargetDistanceSquared && _npc.BackupGoal == 4 && !_npc.Relentless
                && d2Home > rules.Leash.RangeFactor * range * range)
            {
                _npc.TargetConfirmed = false;
                _npc.HeardSomething = false;
                SetNewGoal(4, 0);

                return;
            }

            AttackGoalSearchForTarget(_target.TileX, _target.TileY, _row.IsCaster ? standoff : 1);
        }

        /// <summary>AttackGoalSearchForTarget_seg007_E5D (49597-49843): the 1-in-8 re-search
        /// after a tile change, the stand test of the range, the walk with NPC_Goto and the
        /// reset when the walk went blocked.</summary>
        private void AttackGoalSearchForTarget(int tx, int ty, int range)
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (_npc.DestinationX != tx || _npc.DestinationY != ty)
            {
                if (Random(rules.Sense.ReSearchChance) == 0)
                {
                    int result = SearchForTarget(out tx, out ty);

                    if (result == SearchLost)
                    {
                        _npc.TargetConfirmed = false;
                        _npc.HeardSomething = false;
                        ResetGoal();

                        return;
                    }

                    if (result == SearchUnchanged && Random(rules.Sense.UnchangedCoin) == 0)
                    {
                        _npc.TargetConfirmed = false;
                        _npc.HeardSomething = true;
                        ResetGoal();

                        return;
                    }

                    _npc.SetDestination(tx, ty, _target.FloorLevel);
                }
            }

            // [49715-49735]
            if (_npc.RecordTileX == tx && _npc.RecordTileY == ty && FloorDifference < rules.Melee.HeightLevels)
                return;

            bool move = false;

            // [49740-49775] strict: equality stands.
            if (range > 1 && range * range < _tileDist2)
                move = true;
            else if (range * range * 64 < _eighthDist2)
                move = true;
            else if (range > 1)
                return;
            else if (FloorDifference < rules.Melee.HeightLevels)
                return;
            else
                move = true;

            if (!move)
                return;

            Goto(tx, ty, _target.FloorLevel);

            // [49800-49815]
            if (_npc.Blocked)
            {
                ResetGoal();
                _npc.HeardSomething = false;
            }
        }

        // ------------------------------------------------- Goal 6 (spec 6.6)

        /// <summary>NPCGoal6_seg007_1798_13FA (50483-50979): backs away facing the target when
        /// close, runs when far; the stand roll and a bump close by lead to goal 9. Also called
        /// as a routine from goal 9, where the goal stays 9.</summary>
        private void Goal6()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (!_active)
                return;

            int heading = UWCritterRules.GetVectorHeading(_dx, _dy);
            int dz = _target.ZPos - _npc.ZPos;

            if (IsFlier)
                _npc.Pitch = (_npc.ZPos > 0x6E ? 13 : 15) + Random(5);

            if (_tileDist2 <= rules.Withdraw.NearTilesSquared && Math.Abs(dz) < rules.Withdraw.NearHeight)
            {
                // [50569-50606] the roll comes first, then the bump.
                bool stand = Random(rules.Withdraw.StandRoll) < (_row.Morale >> 3);

                if (stand || (_collided && !_step.HeadingDeflected))
                {
                    _npc.MadeStand = true;
                    SetNewGoal(9, _npc.GTarg);

                    return;
                }

                // [50607-50660] walks away, looks at the target.
                _npc.FineHeading = ((heading + 4) & 7) << 5;
                _npc.SetFacing(heading);
                Animation = AnimBackOff;
                _npc.AdvancePhase();
                _npc.Speed = (WanderSpeed + 1) / 2;

                return;
            }

            if (_collided && !_step.HeadingDeflected)
            {
                // Far and cornered (50661-50700).
                if (_tileDist2 < rules.Withdraw.CorneredTilesSquared)
                {
                    if (_npc.Goal == 9)
                    {
                        _npc.SetFacing(heading);
                        _npc.Speed = 0;
                        Animation = AnimCombatIdle;
                        _npc.Interval = UWCritterRules.IntervalWalking;
                        _npc.AdvancePhase();

                        return;
                    }

                    _npc.MadeStand = true;
                    SetNewGoal(9, _npc.GTarg);

                    return;
                }

                // A quarter turn to either side (label seg007_1798_1692) FROM ITS OWN TRAVEL HEADING
                // (crit_flee, UnderworldExhumed AI.C: meptr->heading >> 5), not from the direction
                // of the pursuer.
                int side = Random(2) != 0 ? 2 : -2;

                _npc.FineHeading = (((((_npc.FineHeading >> 5) + side) & 7) << 5) + Random(32)) & 0xFF;
            }
            else
            {
                // [label seg007_1798_16D2]
                if (TryMagicAttack())
                    return;

                if (Random(rules.Wander.DeflectRoll) < _row.Restlessness + rules.Wander.DeflectBonus)
                    _npc.FineHeading = (_npc.FineHeading + Random(2 * UWCritterRules.DeflectionHalfRange)
                        - UWCritterRules.DeflectionHalfRange) & 0xFF;

                if (!_step.HeadingDeflected)
                    _npc.FineHeading = MaybeVectorsToPlayer(_npc.FineHeading, rules.Withdraw.AvoidPlayerEighths);
            }

            // Both branches meet at label seg007_1798_1758 (50905-50918): the full facing follows
            // the new heading, as in the wander step.
            _npc.SetFullFacing(_npc.FineHeading);

            // [50936-50973]
            _npc.Speed = _tileDist2 < rules.Withdraw.FleeFastTilesSquared ? PursuitSpeed : WanderSpeed;
            Animation = AnimWalking;
            _npc.AdvancePhase();
            _npc.Interval = UWCritterRules.IntervalWalking;
        }

        // ------------------------------------------------- Goal 9 (spec 6.7)

        /// <summary>NPCGoal9_seg007_1798_12C6 (50284-50477): strikes below 0x90 without a floor
        /// test, holds within 2 tiles, else shoots, casts or runs the withdraw routine.</summary>
        private void Goal9()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (!_active)
                return;

            if (_eighthDist2 < rules.Melee.StandReachSquared || OnTargetTile)
            {
                ChooseMeleeAttack(_eighthDist2);

                return;
            }

            if (_tileDist2 > rules.Melee.HoldGroundTilesSquared)
            {
                if (TryMagicAttack())
                    return;

                if (_row.SpellPower > 0)
                    StartMagicAttack();
                else if (_row.HasMissileWeapon)
                    TryMissile();
                else
                    Goal6();

                return;
            }

            // [50379-50451]
            _npc.SetFacing(UWCritterRules.GetVectorHeading(_dx, _dy));
            _npc.Speed = 0;
            Animation = AnimCombatIdle;
            _npc.Interval = UWCritterRules.IntervalWalking;
            _npc.AdvancePhase();
        }

        // ------------------------------------------------- Goal 10 (spec 6.8)

        /// <summary>GoalTalkto_seg007_1798_1937 (51162-51377): faces the player within 0x190
        /// squared eighths and talks within 0x90 when he looks back. No attitude check.</summary>
        private void Goal10()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (!_active)
                return;

            _npc.GTarg = PlayerIndex;

            if (!GetDistancesToGTarg())
            {
                StandPose(false);

                return;
            }

            int tx, ty;
            int result = SearchForTarget(out tx, out ty);

            if (result == SearchLost || _eighthDist2 >= rules.Talk.TurnDistanceSquared)
            {
                StandPose(false);

                return;
            }

            int heading = UWCritterRules.GetVectorHeading(_dx, _dy);

            _npc.SetFacing(heading);
            _npc.FineHeading = heading << 5;
            _npc.Speed = 0;
            Animation = AnimStanding;
            _npc.Interval = UWCritterRules.IntervalStanding;

            if (_eighthDist2 < rules.Talk.DistanceSquared
                && UWCritterRules.IsFacedBy(_target.FacingEighth, _dx, _dy))
                Host.OnTalk();
        }

        // ------------------------------------------------- Goal 11 (spec 6.9)

        /// <summary>Ethereal_seg007_1798_318D (53968-54030): random heading, speed 0 or 1,
        /// random height, standing bit; no reactions.</summary>
        private void Goal11()
        {
            _npc.Interval = UWCritterRules.IntervalWalking;
            _npc.Speed = Random(2);
            _npc.FineHeading = Random(256);
            _npc.Pitch = 15 + Random(3);
            _npc.AdvancePhase();
            _npc.IsStanding = true;
        }

        // ------------------------------------------------- Goal 12 (spec 6.10)

        /// <summary>NPCGoalC_seg007_1798_1BF4 (51513-51649): hostile becomes 4; else walks to
        /// the home post and stands there.</summary>
        private void Goal12()
        {
            if (!_active)
                return;

            if (_npc.Attitude == UWNpc.AttitudeHostile)
            {
                SetNewGoal(4, PlayerIndex);

                return;
            }

            if (_npc.RecordTileX != _npc.HomeX || _npc.RecordTileY != _npc.HomeY)
                Goto(_npc.HomeX, _npc.HomeY, Host.FloorLevelAt(_npc.HomeX, _npc.HomeY));
            else
                StandPose(false);
        }

        // ------------------------------------------------- NPC_Goto_seg006_1477_29A1 (46652-47363, spec 7.1)

        /// <summary>
        /// The walk to a TILE: arrival by tile equality; the collision rules and the blocked
        /// bit; the heading from the straight tile line, the host's path or the wander step
        /// while blocked; then the walk block that writes animation 0x2C, the speed of the
        /// goal and interval 4 unconditionally (label seg006_1477_2FB7).
        /// </summary>
        private void Goto(int x, int y, int z)
        {
            UWRulesCritter rules = _services.Rules.Critter;

            _npc.SetDestination(x, y, z);

            if (_npc.NewDestination)
                ReleasePath();

            // Arrival (46700-46745). HOME (goal 1) BECOMES MILLING AND THE ROUTINE GOES ON
            // (crit_head_for_loc, UnderworldExhumed PATHFIND.C, has no return there): with the
            // straight-line bit the creature heads south (the heading of 0/0) and walks one update,
            // otherwise the line to its own tile is no clear line, the search finds no path, and
            // it wanders blocked. One without control falls into the block below like any other.
            if (_npc.RecordTileX == x && _npc.RecordTileY == y)
            {
                ReleasePath();

                if (_npc.Goal == 1)
                    SetNewGoal(8, 0);
                else if (_active)
                {
                    _npc.Speed = 0;
                    _npc.IsStanding = true;
                    Animation = AnimStanding;

                    return;
                }
            }

            if (!_active)
            {
                _npc.Interval = UWCritterRules.IntervalStuck;

                // Without control the stored path only keeps in step: standing on its square, the
                // next one (crit_head_for_loc's !control block).
                if (OwnsPath && Path.X == _npc.RecordTileX && Path.Y == _npc.RecordTileY)
                    Path.Advance();

                return;
            }

            bool skipStraight = false;

            // The collision rules (46841-46960).
            if (_collided && !_step.HeadingDeflected && !_npc.Blocked)
            {
                if (_step.HitObject)
                {
                    int itemId = _step.HitObjectItemId;

                    if (_step.HitClosedDoor)
                    {
                        Animation = AnimStanding;

                        // The roll comes before the attitude test (46870).
                        bool giveUp = Random(rules.Door.TryChance) == 0;

                        // Whether it tries the door at all is the game's (IUWCritterVariant; the first
                        // game: only a hostile creature).
                        if (giveUp || !_services.Game.Critter.TriesDoor(_npc.Attitude))
                            _npc.Blocked = true;
                        else if (_services.Game.Critter.MayOpenDoorsOn(Host.DungeonLevel))
                            TryOpenDoor(_step.HitObjectIndex, itemId);
                    }
                    else if (_step.HitObjectIsCreature && itemId != PlayerItemId && _npc.Goal == 5
                        && Host.GetObject(_step.HitObjectIndex).Goal == 5)
                    {
                        // Two attackers bumping: nothing (46880-46925).
                    }
                    else if ((itemId >> 4) == 0x14 && (itemId & 0xF) >= 8 && IsFlier)
                    {
                        // An open door and a flier: duck under it (46930).
                        _npc.Pitch = UWCritterRules.FlierPitchDown;
                        _collided = false;
                        _flierDucked = true;
                    }
                    else
                        _npc.Blocked = true;
                }

                if (_collided)
                {
                    ReleasePath();
                    _npc.StraightLineKnown = false;
                    skipStraight = true;
                }
            }

            if (_npc.HasPath)
            {
                // Follow the stored path; at its end the slot goes back (move_along_path returns 0).
                if (!MoveAlongPath())
                    ReleasePath();
            }
            else if (_npc.StraightLineKnown && !_npc.NewDestination)
            {
                HeadStraightTo(x, y);

                if (IsFlier)
                    FlierPitchTowards(x, y);
            }
            else if (_npc.Blocked && !_npc.NewDestination)
            {
                // [47000-47020] one in eight clears the bit; the wander step runs either way.
                if (Random(rules.Wander.BlockedClearChance) == 0)
                    _npc.Blocked = false;

                WanderUpdate();

                return;
            }
            else
            {
                if (!skipStraight && Host.IsStraightLineClear(x, y))
                {
                    // [47030-47050]
                    _npc.StraightLineKnown = true;
                    HeadStraightTo(x, y);
                    _npc.Blocked = false;
                    ReleasePath();
                }
                else
                {
                    // [47060-47261] find_free_path, then flood_path: a free slot first (not taken
                    // yet), the search, and only a found path takes the slot and is followed at
                    // once. With all sixteen slots taken the creature wanders blocked.
                    UWCritterPathSlots slots = _services.PathSlots;
                    int slot;

                    if (slots.TryFindFree(out slot)
                        && Host.TryFindPath(_npc.RecordTileX, _npc.RecordTileY, _npc.FloorLevel, x, y, z,
                            PathBudget(), _pathSquares, _pathJumps))
                    {
                        slots.Take(slot, _index);
                        slots[slot].Store(_pathSquares, _pathJumps);
                        _npc.Blocked = false;
                        _npc.HasPath = true;
                        _npc.PathSlot = slot;
                        MoveAlongPath();
                    }
                    else
                    {
                        _npc.Blocked = true;
                        _npc.StraightLineKnown = false;
                        WanderUpdate();

                        return;
                    }
                }
            }

            // A LEAP ALONG THE PATH skips the walk block (didmove, crit_head_for_loc).
            if (_didMove)
                return;

            // The walk block (label seg006_1477_2FB7, 47293-47355).
            _npc.IsStanding = false;
            Animation = AnimWalking;
            _npc.Speed = _flierDucked ? 0 : (_npc.Goal == 5 ? PursuitSpeed : WanderSpeed);
            _npc.AdvancePhase();
            _npc.Interval = UWCritterRules.IntervalWalking;
        }

        /// <summary>The eight-way heading of the tile difference (46906, 47040): byte 9, the
        /// facing and a cleared residual.</summary>
        private void HeadStraightTo(int x, int y)
        {
            int heading = UWCritterRules.GetVectorHeading(x - _npc.RecordTileX, y - _npc.RecordTileY);

            _npc.FineHeading = heading << 5;
            _npc.SetFacing(heading);
        }

        /// <summary>The squares and jump flags of the last search, before they go into a slot.</summary>
        private readonly List<UWTilePos> _pathSquares = new List<UWTilePos>();

        private readonly List<bool> _pathJumps = new List<bool>();

        /// <summary>Set by a leap along the path: the walk block is skipped (didmove).</summary>
        private bool _didMove;

        /// <summary>The stored path of this creature: its slot (word 0x16 bits 0-3).</summary>
        private UWCritterPath Path => _services.PathSlots[_npc.PathSlot];

        /// <summary>The has-a-path bit names a slot this creature stored itself (see
        /// UWCritterPathSlots.IsOwner: the bit may come from touching a mobile instead).</summary>
        private bool OwnsPath => _npc.HasPath
            && _services.PathSlots.IsOwner(_npc.PathSlot, _index);

        /// <summary>
        /// THE PATH IS LET GO (freepaths |= 1 &lt;&lt; slot; SET_B15_7(meptr, 0)): the has-a-path bit
        /// cleared and the slot back in the pool - the one home for every place the original frees
        /// a path (a new destination, arrival, a collision, a clear straight line, the end of the
        /// path, the wander step, an animation that is neither walk nor stand).
        /// </summary>
        private void ReleasePath()
        {
            if (!_npc.HasPath)
                return;

            if (OwnsPath)
                _services.PathSlots.Free(_npc.PathSlot);

            _npc.HasPath = false;
        }

        /// <summary>
        /// move_along_path (UnderworldExhumed PATHFIND.C): close to the current path square
        /// (UWCritterPath.CloseToSquare) the next one becomes current - false at the end of the
        /// path; then a leap step leaps (JumpAlongPath), any other heads for the square - its
        /// centre on the axis it shares with the square the step comes from, its near edge on the
        /// other - and a flier holds the destination's height.
        /// </summary>
        private bool MoveAlongPath()
        {
            // A bit from touching a mobile names no path of this creature's: it counts as done.
            if (!OwnsPath)
                return false;

            UWCritterPath path = Path;
            int fromX = path.X;
            int fromY = path.Y;

            if (UWCritterPath.CloseToSquare(path.JumpStep, _npc.RecordTileX, _npc.RecordTileY, _npc.FineX, _npc.FineY,
                path.X, path.Y))
            {
                if (!path.Advance())
                    return false;
            }
            else
            {
                fromX = _npc.RecordTileX;
                fromY = _npc.RecordTileY;
            }

            if (path.JumpStep)
                JumpAlongPath(path);
            else
                AimAtPathTile(path.X, path.Y, fromX, fromY);

            return true;
        }

        /// <summary>
        /// THE LEAP OF A PATH STEP (do_that_jump_kinda_thing, UnderworldExhumed PATHFIND.C): the
        /// creature walks to the edge of the current square that faces it (two eighths short of the
        /// tile line); within a Manhattan distance below three of that point it turns towards the
        /// square after and leaps - interval 1, pitch 0x16, speed 11 - and the walk block is
        /// skipped. At the end of a
        /// path, where the original reads past the stored directions, it heads for the square.
        /// </summary>
        private void JumpAlongPath(UWCritterPath path)
        {
            int edgeX = (path.X << 3) - UWCritterRules.HopEdgeInset + HopEdgeOffset(path.X, _npc.RecordTileX);
            int edgeY = (path.Y << 3) - UWCritterRules.HopEdgeInset + HopEdgeOffset(path.Y, _npc.RecordTileY);
            int heading;

            if (Math.Abs(edgeX - _npc.EighthsX) + Math.Abs(edgeY - _npc.EighthsY) < UWCritterRules.HopManhattan
                && path.TryGetSquareAfter(out int toX, out int toY))
            {
                heading = UWCritterRules.GetVectorHeading(toX - _npc.RecordTileX, toY - _npc.RecordTileY);
                _npc.FineHeading = heading << 5;
                _npc.SetFacing(heading);
                _didMove = true;
                _npc.Interval = UWCritterRules.IntervalStuck;
                _npc.Pitch = UWCritterRules.HopPitch;
                _npc.Speed = UWCritterRules.HopSpeed;

                return;
            }

            heading = UWCritterRules.GetVectorHeading(edgeX - _npc.EighthsX, edgeY - _npc.EighthsY);
            _npc.FineHeading = heading << 5;
            _npc.SetFacing(heading);
        }

        /// <summary>do_that_jump_kinda_thing's edge point: + 6 on the axis the creature shares with
        /// the square (its centre), + 11 when the square lies below (its far side, the near edge
        /// seen from the creature), + 0 above.</summary>
        private static int HopEdgeOffset(int pathTile, int ownTile)
        {
            if (pathTile == ownTile)
                return UWCritterRules.HopEdgeCentre;

            return pathTile < ownTile ? UWCritterRules.HopEdgeBelow : 0;
        }

        /// <summary>This creature's path range budget (acceptable_danger, UWCritterRules.GetPathRangeBudget).</summary>
        private int PathBudget()
        {
            return UWCritterRules.GetPathRangeBudget(_npc.Attitude, _row.Vitality, _npc.HitPoints,
                _row.Morale, _npc.ExcludedFromPathBudget, Host.DungeonLevel, _npc.WhoAmI);
        }

        /// <summary>The aim point of a normal path step (46170-46230): tile * 8 + 4 on the axis
        /// where the tile column equals the one the step comes from, + 7 when the path tile lies
        /// below, + 0 when above; the heading by GetVectorHeading of aim minus position. The step
        /// comes from the previous path square once the creature counts as there, else from its
        /// own tile (move_along_path's tilex, tiley).</summary>
        private void AimAtPathTile(int nextX, int nextY, int fromX, int fromY)
        {
            int aimX = (nextX << 3) + AimOffset(nextX, fromX);
            int aimY = (nextY << 3) + AimOffset(nextY, fromY);
            int heading = UWCritterRules.GetVectorHeading(aimX - _npc.EighthsX, aimY - _npc.EighthsY);

            _npc.FineHeading = heading << 5;
            _npc.SetFacing(heading);

            // A FLIER ON A PATH HOLDS THE DESTINATION'S HEIGHT (move_along_path, UnderworldExhumed
            // PATHFIND.C: adjust_height(OBJ_DESTX, OBJ_DESTY)), not the next tile's.
            if (IsFlier)
                FlierPitchTowards(_npc.DestinationX, _npc.DestinationY);
        }

        private static int AimOffset(int pathTile, int ownTile)
        {
            if (pathTile == ownTile)
                return UWCritterRules.PathAimCentre;

            return pathTile < ownTile ? UWCritterRules.PathAimBelow : UWCritterRules.PathAimAbove;
        }

        /// <summary>seg006_1477_3061 (47369-47440): a flier's pitch towards 20 + 8 * the
        /// destination floor, capped at 0x78; skipped in the update it ducked under a door.</summary>
        private void FlierPitchTowards(int x, int y)
        {
            if (_flierDucked)
                return;

            int target = UWCritterRules.FlierTargetHeightBase + (Host.FloorLevelAt(x, y) << 3);

            if (target > UWCritterRules.FlierTargetHeightMax)
                target = UWCritterRules.FlierTargetHeightMax;

            int z = _npc.ZPos;

            if (_step.TouchedCeiling && z < UWCritterRules.FlierTargetHeightMax)
                _npc.Pitch = UWCritterRules.FlierPitchUp;
            else if (z < target - 8)
                _npc.Pitch = UWCritterRules.FlierPitchUp;
            else if (z > UWCritterRules.FlierTargetHeightMax || z > target + 8)
                _npc.Pitch = UWCritterRules.FlierPitchDown;
            else
                _npc.Pitch = 15 + Random(3);
        }

        /// <summary>NPCTryToOpenDoor_seg006_1477_3123 (47474): portcullises never; with door
        /// skill the door is used, a door still closed is picked (RNG(2) != 0) or bashed
        /// (RNG(4) == 0 with RNG(table byte 0x14) damage).</summary>
        private void TryOpenDoor(int doorIndex, int itemId)
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if ((itemId & 7) == 7)
                return;

            int skill = _row.DoorSkill;
            bool open = false;

            if (skill != 0)
                open = Host.UseDoor(doorIndex);

            if (open)
                return;

            if (skill != 0 && Random(rules.Door.LockpickChance) != 0)
                Host.PickDoor(doorIndex, skill);
            else if (Random(rules.Door.BashChance) == 0)
                Host.BashDoor(doorIndex, Random(_row.DoorBashDie));
        }

        // ------------------------------------------------- Combat (spec 8)

        /// <summary>
        /// ChooseMeleeAttackToMake_seg007_1798_AFF (49204-49591): faces the target, the
        /// footwork by distance (back off or side-step below 7 eighths, circle by dexterity up
        /// to 9, walk in beyond), a flier's pitch, and within 10 eighths the 1-in-4 roll that
        /// starts a swing - or raises the charge index.
        /// </summary>
        private void ChooseMeleeAttack(int d2)
        {
            UWRulesCritter rules = _services.Rules.Critter;

            int facing = UWCritterRules.GetVectorHeading(_dx, _dy);

            _npc.SetFacing(facing);
            _npc.FineHeading = facing << 5;
            _npc.IsStanding = false;

            if (d2 < rules.Melee.BackOffDistanceSquared)
            {
                // [49256-49318]
                if (Random(rules.Melee.SideStepChance) == 0)
                {
                    int side = Random(2) != 0 ? 2 : -2;

                    _npc.FineHeading = ((facing + side) & 7) << 5;
                    Animation = AnimCombatIdle;
                    _npc.Speed = WanderSpeed * UWCritterRules.SideStepSpeedNumerator / UWCritterRules.SideStepSpeedDenominator;
                }
                else
                {
                    _npc.FineHeading = ((facing + 4) & 7) << 5;
                    Animation = AnimBackOff;
                    _npc.Speed = UWCritterRules.BackOffSpeed;
                }
            }
            else if (d2 <= rules.Melee.CircleDistanceSquared)
            {
                // [49349-49363]
                if (Random(64) < _row.Dexterity)
                {
                    _npc.FineHeading = Random(8) << 5;
                    Animation = AnimCombatIdle;
                    _npc.Speed = UWCritterRules.CircleSpeed;
                }
                else
                {
                    Animation = AnimCombatIdle;
                    _npc.Speed = 0;
                }
            }
            else
            {
                Animation = AnimWalking;
                _npc.Speed = UWCritterRules.WalkInSpeed;
            }

            if (IsFlier)
            {
                // [label seg007_1798_CD8] the target's zpos + 14 against the own zpos.
                int diff = _target.ZPos + 14 - _npc.ZPos;

                if (diff > 1)
                    _npc.Pitch = UWCritterRules.FlierPitchUp;
                else if (diff < -1)
                    _npc.Pitch = UWCritterRules.FlierPitchDown;
                else
                    _npc.Pitch = 15 + Random(3);
            }

            if (d2 <= rules.Melee.DistanceSquared)
            {
                // [label seg007_1798_D51, 49462]
                if (Random(rules.Melee.StartChance) == 0)
                {
                    int roll = Random(100);
                    int attack = 0;

                    while (attack < 2 && _row.Attacks[attack].Probability <= roll)
                    {
                        roll -= _row.Attacks[attack].Probability;
                        attack++;
                    }

                    Animation = attack + 1;
                    _npc.Interval = UWCritterRules.IntervalWalking;
                    _npc.Frame = 0;
                }
                else
                {
                    if (_npc.ChargeIndex < UWCritterRules.ChargeIndexMax)
                        _npc.ChargeIndex++;

                    _npc.Interval = UWCritterRules.IntervalWalking;
                    _npc.AdvancePhase();
                }
            }
            else
            {
                _npc.Interval = UWCritterRules.IntervalWalking;
                _npc.AdvancePhase();
            }
        }

        /// <summary>TryToDoMagicAttack_seg007_1798_FF2 (49849-49952): the third spell, rolled
        /// without range or sight; not on a no-magic tile, not Tybal while the orb stands.</summary>
        private bool TryMagicAttack()
        {
            if (_row.Spell3 == -1)
                return false;

            if (Random(_services.Rules.Critter.Spell.ThirdRoll) >= _row.SpellPower)
                return false;

            if (Host.IsMagicBlockedAt(_npc.RecordTileX, _npc.RecordTileY))
                return false;

            if (_row.GeneralType == UWCritterRules.OrbMageKind && Host.TybalOrbStands)
                return false;

            _npc.Speed = 0;
            Animation = AnimSpell;
            _npc.SpellSlot = UWCritterRules.SpellSlotThird;
            _npc.Frame = 0;

            return true;
        }

        /// <summary>
        /// DEBUG: starts the cast
        /// sequence of the spell in the slot (1..3) at once, without the roll, the range, the
        /// sight or the facing - as StartMagicAttack does once the roll succeeds. The player
        /// becomes the target when there is none. False when the slot holds no spell.
        /// </summary>
        public bool ForceSpell(int slot)
        {
            int spell = _row.SpellOfSlot(slot);

            // 0xFF is the table's "none"; 0 stands in the slots of the creatures that never
            // cast (the earth golem) and is no spell either.
            if (slot < 1 || slot > 3 || spell == 0xFF || spell == 0)
                return false;

            if (_npc.GTarg == 0)
                _npc.GTarg = PlayerIndex;

            _npc.Speed = 0;
            Animation = AnimSpell;
            _npc.SpellSlot = slot;
            _npc.Frame = 0;

            return true;
        }

        /// <summary>NPCStartMagicAttack_seg007_1798_109F (49958-50169): spells 1 and 2 within 8
        /// tiles with sight and facing; returns true whenever sight and facing were given.</summary>
        private bool StartMagicAttack()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (Host.IsMagicBlockedAt(_npc.RecordTileX, _npc.RecordTileY))
                return false;

            if (_row.GeneralType == UWCritterRules.OrbMageKind && Host.TybalOrbStands)
                return false;

            if (_tileDist2 >= rules.Spell.NearTilesSquared)
                return false;

            if (!HasSightOfTarget())
                return false;

            if (!TurnTowardsTarget(true))
                return false;

            if (Random(rules.Spell.FirstSecondRoll) < _row.SpellPower)
            {
                Animation = AnimSpell;
                _npc.SpellSlot = Random(rules.Spell.PrimaryRoll) < rules.Spell.PrimaryChance ? 1 : 2;
                _npc.Speed = 0;
                _npc.Frame = 0;
            }

            return true;
        }

        /// <summary>seg007_1798_11FB (50175-50278): the missile within 4 tiles with sight and
        /// facing, started by RNG(0xC0) &lt;= dexterity; true whenever sight and facing were given.</summary>
        private bool TryMissile()
        {
            UWRulesCritter rules = _services.Rules.Critter;

            if (_tileDist2 >= rules.Missile.TilesSquared)
                return false;

            if (!HasSightOfTarget())
                return false;

            if (!TurnTowardsTarget(true))
                return false;

            if (Random(rules.Missile.DexterityRoll) <= _row.Dexterity)
            {
                Animation = AnimMissile;
                _npc.Speed = 0;
                _npc.Frame = 0;
            }

            return true;
        }

        private bool HasSightOfTarget()
        {
            return Host.HasLineOfSight(_npc.EighthsX, _npc.EighthsY, _npc.ZPos + _ownObjectHeight,
                _target.X, _target.Y, _target.ZPos + _target.ObjectHeight);
        }

        /// <summary>GetPitchToGTarg_seg007_1798_22C1 (52382): dz * 4 / dist clamped to +-15
        /// (+-15 at distance 0), plus dist * 3 / velocity for a missile's drop. The distance is the
        /// original's cSqRt of the squared one in eighths (UWVanillaMath.Sqrt).</summary>
        private int PitchToTarget(int velocity, bool gravity)
        {
            if (!_targetFound)
                return 0;

            int dz = _target.ZPos - _npc.ZPos;
            int dist = UWVanillaMath.Sqrt(_eighthDist2);

            if (dist == 0)
                return dz > 0 ? 15 : -15;

            int pitch = dz * 4 / dist;

            if (pitch > 15)
                pitch = 15;
            else if (pitch < -15)
                pitch = -15;

            if (gravity && velocity != 0)
                pitch += dist * 3 / velocity;

            return pitch;
        }

        // ------------------------------------------------- The turn limiter (seg007_1798_1FDC, 52016-52168)

        /// <summary>
        /// After the goal routine: the facing turns at most 45 degrees per update towards what
        /// the goal wanted; a deflected heading is kept as the physics left it; a moving
        /// creature whose new heading differs by 45..90 degrees is clamped, by 90 degrees or
        /// more stopped for one update.
        /// </summary>
        private void TurnLimiter()
        {
            int wanted = _npc.FullFacing;
            int before = _fullFacingBefore;
            int diff = (wanted - before) & 0xFF;

            if (diff >= UWCritterRules.TurnLimitPerUpdate && diff <= 0x100 - UWCritterRules.TurnLimitPerUpdate)
                wanted = (before + (diff < 0x80 ? UWCritterRules.TurnLimitPerUpdate : -UWCritterRules.TurnLimitPerUpdate)) & 0xFF;

            _npc.SetFullFacing(wanted);

            if (_step.HeadingDeflected)
            {
                // [52085, label seg007_1798_2116] the physics' heading stands, speed untouched.
                _npc.FineHeading = _fineHeadingBefore;

                return;
            }

            if (_speedBefore <= 1 || _npc.Speed <= 1)
                return;

            int d = (_npc.FineHeading - _fineHeadingBefore) & 0xFF;

            if (d < UWCritterRules.TurnLimitPerUpdate || d > 0x100 - UWCritterRules.TurnLimitPerUpdate)
                return;

            if (d < UWCritterRules.ReversalStopThreshold)
                _npc.FineHeading = (_fineHeadingBefore + UWCritterRules.TurnLimitPerUpdate) & 0xFF;
            else if (d > 0x100 - UWCritterRules.ReversalStopThreshold)
                _npc.FineHeading = (_fineHeadingBefore - UWCritterRules.TurnLimitPerUpdate) & 0xFF;
            else
            {
                // [label seg007_1798_2108] a reversal stops the creature for one update.
                _npc.Speed = 0;
                _npc.FineHeading = _fineHeadingBefore;
            }
        }

        // ------------------------------------------------- DamageNPC_seg007_1798_3622 (54563-54802)

        /// <summary>
        /// What DamageNPC does to the record and the alarm: adds the damage to byte 0x11,
        /// stores the attacker in byte 0x12 (1 the player, a projectile's launcher, 0 none),
        /// writes the kin alarm for the player's blows, kills or subtracts, and switches the
        /// music after a blow by the player. The mind reacts on its next update (the damage
        /// reaction). A miss is a call with 0 damage: it still records the attacker.
        /// </summary>
        public void OnDamaged(ICritterHost host, int attackerIndex, int damage)
        {
            _host = host;

            _npc.DamageTaken = (_npc.DamageTaken + damage) & 0xFF;

            if (attackerIndex != 0)
                _npc.Attacker = attackerIndex;

            if (attackerIndex == PlayerIndex && !_npc.AttitudeLocked)
                _services.Alarm.Record(_index, _row.GeneralType, _npc.RecordTileX, _npc.RecordTileY, _npc.FloorLevel,
                    _services.Clock);

            if (_npc.HitPoints <= damage)
            {
                _npc.HitPoints = 0;

                if (Death())
                {
                    host.OnDeathStarted(attackerIndex == PlayerIndex);

                    return;
                }
            }
            else
                _npc.HitPoints -= damage;

            if (attackerIndex == PlayerIndex)
            {
                int health = _npc.HitPoints * 64 / (_row.Vitality + 1);

                host.PlayMusic(health < UWCritterRules.HurtThemeThreshold
                    ? _services.Game.Facts.Critter.FoeHurtTheme
                    : _services.Game.Facts.Critter.CombatTheme, false);
            }
        }

        /// <summary>Death_seg007_1798_35CB (54504) and ProcessDeath_seg007_1798_3577 (54452):
        /// unless already dying, a whoami lets the script veto; else animation 0x0C, frame 0,
        /// interval 4, hp 0, and the death sound for kinds with table byte 8 &amp; 7 == 1.</summary>
        private bool Death()
        {
            if (Animation == AnimDying)
                return false;

            if (_npc.WhoAmI != 0 && Host.VetoDeath())
                return false;

            Animation = AnimDying;
            _npc.Frame = 0;
            _npc.Interval = UWCritterRules.IntervalWalking;
            _npc.HitPoints = 0;

            int cry = _services.Game.Critter.DeathCry(_row);

            if (cry >= 0)
                Host.PlaySound(cry);

            return true;
        }
    }
}
