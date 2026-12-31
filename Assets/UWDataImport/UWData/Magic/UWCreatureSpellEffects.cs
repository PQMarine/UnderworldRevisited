#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// What a spell does to a creature's mind (hit_critter_goal, combat/SPELLS.C of both games): Confusion, Ally, Paralyse,
    /// Cause Fear and the second game's goal spells, each after the resistance check; and the broken orb's grip on Tybal. A
    /// part of UWCreatureActor (SpellEffects). The spells' damage comes as a blow (UWCreatureActor.TakeBlow).
    /// </summary>
    public sealed class UWCreatureSpellEffects
    {
        private readonly UWCreatureActor _actor;

        private readonly ICreatureWorld? _world;

        private readonly UWNpc _npc;

        internal UWCreatureSpellEffects(UWCreatureActor actor, ICreatureWorld? world)
        {
            _actor = actor;
            _world = world;
            _npc = actor.Npc;
        }

        private const int WanderGoal = 2;

        private const int GoalWithdraw = 6;

        private const int GoalParalysed = 7;

        /// <summary>Confusion: goal 2, attitude 1, the player as target - the three fields the
        /// original's spell writes (deviation 39 adopted), after the resistance check
        /// (PassesSpellResistance). No duration.
        ///
        /// THE GOAL THROUGH change_critter_goal, as every mind spell's (uw1 combat/SPELLS.C:366-374 hit_critter_goal, gtarg 1;
        /// sp_charm :379-386 gtarg 0; critter_set_goal AI.C:1397 keeps a guard's goal 4 as the old goal): a guard woken by a hit
        /// goes back to guarding instead of wandering off, and Paralyse replaces its old target.
        ///
        /// A DYING CREATURE TAKES IT TOO: neither game's mind spells ask (uw1 SPELLS.C:366, process_area :471-477; uw2
        /// SPELLS.C:364), so the spell is spent on the one in its death animation and does not hit
        /// the next one behind.</summary>
        public UWTargetSpellRules.Result Confuse()
        {
            return HitCritterGoal(WanderGoal, UWCritterBrain.PlayerIndex, 1, "confusion", "confused");
        }

        /// <summary>
        /// hit_critter_goal, BOTH GAMES' ONE ROUTINE (uw1 combat/SPELLS.C:366-374, uw2 the same): unless
        /// check_res turns one point of magic away (PassesSpellResistance - Spent, the spell gone
        /// without a picture), change_critter_goal with the goal and its target (-1 keeps the target) and, if not -1, the
        /// attitude - Shown, the caller puts the picture. A dying creature takes it too; Missed without a body. The
        /// first game's Confuse, Paralyse and Cause Fear and the second game's Cause Fear, Paralyze and the tym rune
        /// (IUWWorldCreatures.HitGoal) come here.
        /// </summary>
        public UWTargetSpellRules.Result HitCritterGoal(int goal, int gTarg, int attitude, string spell, string? trace = null)
        {
            if (_actor.Health == null)
                return UWTargetSpellRules.Result.Missed;

            if (!PassesSpellResistance(spell))
                return UWTargetSpellRules.Result.Spent;

            _actor.Trace(trace ?? "goal " + goal + " by a spell");
            ApplySpellGoal(goal, gTarg, attitude);

            return UWTargetSpellRules.Result.Shown;
        }

        /// <summary>change_critter_goal (the goal and target, -1 keeps either) and SET_ATTITUDE (-1 keeps it).</summary>
        private void ApplySpellGoal(int goal, int gTarg, int attitude)
        {
            if (goal >= 0)
                _npc.SetNewGoal(goal, gTarg >= 0 ? gTarg : _npc.GTarg);

            if (attitude >= 0)
                _npc.Attitude = attitude;
        }

        /// <summary>
        /// THE RESISTANCE CHECK before Cause Fear, Confusion, Paralyse and Ally (deviation 39): the
        /// original's Ally_seg038_3307_8F8 and the shared routine of the other three ask
        /// ScaleDamageAgainstObject whether one point of MAGIC damage (type 3) gets through
        /// (UWDamageTypes.Scale). Magic resistance 0 - the low two bits of COMOBJ byte 8 - lets
        /// every spell through, 1 turns one in three away, 2 two in three, 3 all. A spell turned
        /// away is spent and does nothing, as in the original, and the caller shows no message - nor
        /// the spell picture (UWTargetSpellRules.Result.Spent).
        /// </summary>
        private bool PassesSpellResistance(string spell)
        {
            if (_actor.Health == null || _actor.Session.DamageTypes.Scale(_actor.Health.Resistances, 1, UWDamageTypes.Magic) != 0)
                return true;

            _actor.Trace("resists the {0} spell", spell);

            return false;
        }

        /// <summary>
        /// ALLY, the spell (Ally_seg038_3307_8F8): unless it is an ally already,
        /// goal 2 with gtarg 0 - wandering, bound to nobody; then byte 0x19 bit 6 and attitude 3.
        /// For good, no duration. From then on it fights for the player the original's way: the
        /// kin alarm sends it at whatever the player strikes, and whoever strikes it is its target
        /// (UWCritterBrain).
        /// </summary>
        public UWTargetSpellRules.Result Befriend()
        {
            // A dying creature too, and the goal through change_critter_goal (see Confuse).
            if (_actor.Health == null)
                return UWTargetSpellRules.Result.Missed;

            if (!PassesSpellResistance("ally"))
                return UWTargetSpellRules.Result.Spent;

            _actor.Trace("befriended");

            if (!_npc.IsAlly)
                _npc.SetNewGoal(WanderGoal, 0);

            _npc.IsAlly = true;
            _npc.Attitude = 3;

            return UWTargetSpellRules.Result.Shown;
        }

        /// <summary>Paralyze: goal 7 (stand still) and attitude 1, after the resistance check
        /// (PassesSpellResistance), without a duration as in the uw1 branch of the reference.
        /// A hit wakes it: the damage reaction sets goal 5.</summary>
        public UWTargetSpellRules.Result Paralyse()
        {
            // A dying creature too, and the goal through change_critter_goal with gtarg 1 (HitCritterGoal).
            return HitCritterGoal(GoalParalysed, UWCritterBrain.PlayerIndex, 1, "paralysis", "paralysed");
        }

        /// <summary>
        /// A spell's change_critter_goal and SET_ATTITUDE (the second game's target spells, UWTargetSpellRulesUw2): the
        /// goal and its target (-1 keeps them), the attitude (-1 keeps it). The resistance and the picture are the rule's.
        /// False for a dead creature.
        /// </summary>
        public bool SetGoalBySpell(int goal, int gTarg, int attitude)
        {
            if (_actor.Health == null || _actor.IsDead)
                return false;

            if (goal >= 0)
                _actor.Trace("goal " + goal + " by a spell");

            ApplySpellGoal(goal, gTarg, attitude);

            return true;
        }

        /// <summary>Cause Fear: goal 6 against the player, without a morale roll.</summary>
        public UWTargetSpellRules.Result Flee()
        {
            // A dying creature too (see Confuse).
            if (_world == null || !_world.HasPlayer)
                return UWTargetSpellRules.Result.Missed;

            return HitCritterGoal(GoalWithdraw, UWCritterBrain.PlayerIndex, -1, "fear", "flees (spell)");
        }

        /// <summary>
        /// The orb is broken: Tybal's hit points are halved plus one and he no longer heals when
        /// the player leaves the level (UWTybalOrbRules.WeakenedHitPoints, word 0x0D bit 9).
        /// </summary>
        public void WeakenByBrokenOrb()
        {
            if (_actor.Health == null || _actor.IsDead)
                return;

            // Into the record, through the health's 1-to-maximum bound.
            _actor.Health.SetCurrentHealth(UWTybalOrbRules.WeakenedHitPoints(_actor.Health.CurrentHealth));
            _npc.NoLevelExitHealing = true;

            _actor.Trace("weakened by the broken orb: {0} hit points", _npc.HitPoints);
        }
    }
}
