#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE DEATH OF A CREATURE IS ONE STATE MACHINE HERE: Alive, Dying, Removed (UWCreatureDeathState). Every step of a death
    /// goes through it: the brain's DamageNPC death (OnDeathStarted) with its experience, a named creature's refusal
    /// (VetoDeath), the drowning (OnDrowned), the creature saved while dying (TakeUpRecord), and
    /// the end at frame 3 (OnDeathFinished) with the special death, the remains and the loot - once,
    /// on the creature's own updates, whether it is near, far or under Freeze Time. A part of UWCreatureActor (Death).
    /// </summary>
    public sealed class UWCreatureDeath
    {
        // THE DEATH OF A CREATURE, AS THE ORIGINAL RUNS IT (UnderworldExhumed critter/AI.C), in one
        // place:
        //
        //   Alive   - damage_critter takes the hit points to 0 and crit_die asks a named creature
        //             first (go_into_dying_sequence: death_check(obj, 0), UWSpecialDeaths.Stage.Dying);
        //             a refusal keeps it Alive with 0 hit points (the golem until his script sets 125).
        //   Dying   - sequence 0x0C from frame 0 at rate 4 (the brain's Death), shown at once (OnDeathStarted -
        //             under Freeze Time too), the experience for the
        //             player's kill (player_killed_a), the body committed (destroyed); the blows
        //             still land until frame 3 (the record stays in its tile list; a creature's blow too,
        //             UWCreatureMelee; their damage reaches the record - tally, attacker, alarm,
        //             music - TakesBlows), and a save keeps it with 0 hit
        //             points and the sequence (UWWorldCapture). A creature saved so starts here
        //             (TakeUpRecord).
        //   Removed - critter_ai's dying branch at frame 3 (AI.C:1135-1145): death_check(obj, 1),
        //             Obj_Rem, the loot, the corpse and the spill (the view's CompleteDeath, which
        //             hands them to UWCritterRemains), Obj_Free. Once; nothing runs any more.
        //
        // A drowning goes from Alive straight to Removed in one update (crit_hndlr_walk writes
        // sequence 0x0C at frame 3, PATHFIND.C, and critter_ai removes it in the same update):
        // the splash, then the commit and the end. Its hit points stay as they were (crit_hndlr_walk
        // writes no hp). A creature of
        // goal 3 or 11 that drowns never reaches frame 3 (below): it stays Alive with its hit points
        // and sequence 0x0C, as in the original, is saved so, loads so (not as one saved while
        // dying, which needs 0 hit points), and a blow to 0 starts no death (crit_die refuses a
        // creature in sequence 0x0C, the brain's Death).
        //
        // THE END COMES ONLY ON THE CREATURE'S OWN UPDATES, as in the original: a dying creature far
        // from the player and the view (the brain's distance cull, critter_ai's first test) or under
        // Freeze Time (no updates at all) stays Dying until its updates run again, and then ends with
        // its special death, remains and loot. Tybal or Garamon killed far away or frozen
        // keep their story consequences.
        //
        // Goals 3 and 11 never reach frame 3: the body stays as it is, moving on with the death
        // pictures (UWCritterRules.SkipsAnimationMachine), and nothing but frame 3 removes a body.

        private readonly UWCreatureActor _actor;

        private readonly ICreatureWorld? _world;

        private readonly UWNpc _npc;

        internal UWCreatureDeath(UWCreatureActor actor, ICreatureWorld? world)
        {
            _actor = actor;
            _world = world;
            _npc = actor.Npc;
        }

        /// <summary>Where it stands - the one state of the machine.</summary>
        public UWCreatureDeathState State { get; private set; }

        /// <summary>It was saved while dying: it starts in Dying, its body destroyed (TakeUpRecord).</summary>
        public bool IsLoadedDying { get; private set; }

        /// <summary>
        /// The machine starts where the record stands (the actor's constructor, once the body is there).
        /// A creature SAVED WHILE DYING (animation 0x0C, hp 0) loads dead: its hit points stay 0 and
        /// the body counts as destroyed, without a second death, so one that never finishes dying
        /// cannot be killed again for a second share of experience.
        /// It goes on dying: the body committed at once, without experience, a sound or a second death, and the brain counts on
        /// from the saved frame to the removal.
        /// </summary>
        internal void TakeUpRecord()
        {
            IsLoadedDying = _actor.HasOwnData && _npc.HitPoints == 0 && _actor.Animation == UWCritterBrain.AnimDying;

            if (IsLoadedDying)
                CommitDeath("loaded dying");
        }

        /// <summary>
        /// A land creature ended its step in deep water (seg006_1477_476, asm lines 41417-41460):
        /// the class-7 object with offset 6 (0x1C6 "a_splash") at its position.
        ///
        /// THE ONE SPLASH OF A DROWNING IS THIS ONE, the creature itself. The death removal that
        /// follows drops loot and remains as after any other death; what lands on the water tile
        /// is removed SILENTLY there (UWWorldEdit.Place), so exactly one splash is seen
        /// although the goblin leaves nothing behind. Only an object
        /// that FALLS into water splashes on landing.
        ///
        /// The sound: the branch itself calls no LoadSoundAtCoordinate, so the number is not in
        /// the disassembly. Sound 0 is the game's water sound - the one the player's own step into
        /// water plays (UWPlayerTerrain). Both are the
        /// view's (UWCritter.ShowDrowning).
        ///
        /// The machine stays where it is: the brain's animation machine ends the death in the same
        /// update (OnDeathFinished), which commits the body first.
        /// </summary>
        internal void OnDrowned()
        {
            _actor.Event("drowned");
            _actor.View.ShowDrowning();
        }

        /// <summary>
        /// Death began in the brain (animation 0x0C, frame 0, interval 4): the experience for a
        /// kill by the player (AwardKillEXP; the formula lives in UWExperience), and the
        /// UWDamageable marked destroyed - so the rest of the port sees the creature as destroyed. The dragon nod comes with the
        /// kill experience (UWCharacter.OnKillRewarded).
        ///
        /// Alive to Dying, once: crit_die starts no second death for one already dying (the brain's
        /// Death refuses it too), so a second share of experience is impossible.
        /// </summary>
        internal void OnDeathStarted(bool byPlayer)
        {
            if (State != UWCreatureDeathState.Alive)
            {
                _actor.Trace("death started again while {0}: ignored", State);

                return;
            }

            _actor.Event("dying{0}", byPlayer ? " by the player" : "");

            IUWWorld? world = _actor.World;
            UWPlayerVitals? vitals = byPlayer && _actor.HasStats && _world != null && _world.HasPlayer && world != null
                ? world.Player.Vitals
                : null;

            int experience = vitals != null && world != null ? vitals.Skills.AwardKillExperience(_actor.Stats, _npc.IsStrong, world.LevelIndex + 1) : -1;

            // The combat log: the death and the experience into the line of the blow.
            _actor.Session.CombatLog.Recording?.CreatureDied(_actor, byPlayer, experience);

            CommitDeath(null);

            // THE FIRST DEATH PICTURE AT ONCE: go_into_dying_sequence writes sequence 0x0C frame 0 into the record
            // (UnderworldExhumed critter/AI.C:1424-1425) and the renderer draws the record's sequence
            // and frame, whether critter_ai runs or not - a creature killed under Freeze Time shows its
            // first death picture at once and keeps it until the freeze ends. The
            // record is unchanged and no draw is made: the view only shows what the brain wrote.
            _actor.View.ShowMotion(new UWCritterBrain.Motion(_npc, _actor.Animation, false, false));
        }

        /// <summary>
        /// SpecialDeathCases(obj, 0) for a creature with a whoami - the moment at which the
        /// original lets a named creature refuse its own death (UWSpecialDeaths). Only two do: the nameless 0x0B and the metal golem, who both talk instead
        /// of dying. A refusal leaves the machine Alive.
        /// </summary>
        internal bool VetoDeath()
        {
            int whoami = _npc.WhoAmI;

            if (!HasSpecialDeath(whoami))
                return false;

            // The world and the creature itself ask it.
            // A refused death must not kill the body: the golem must not fall to dust
            // after his conversation. The body is destroyed only when the death is committed
            // (UWHealth.MarkDestroyed), not when its hit points reach 0, so the golem lives on with
            // his record's 0, as in the original, until his script sets 125.
            // The game's own rules decide it: the second game's death_check goes through its variant.
            bool refused = !SpecialDeath(UWSpecialDeaths.Stage.Dying, out Action? afterTalk);

            if (refused)
                _actor.Event("death refused (whoami {0})", whoami);

            AfterConversation(afterTalk);

            return refused;
        }

        /// <summary>The game's special death at this stage (IUWCritterVariant.ApplySpecialDeath).</summary>
        private bool SpecialDeath(UWSpecialDeaths.Stage stage, out Action? afterTalk)
        {
            return _actor.Session.Game.Critter.ApplySpecialDeath(_actor.Session, _actor.View.Ref, stage, _actor.World, out afterTalk);
        }

        /// <summary>What the original does after its modal TalkTo comes back, once our conversation is over.</summary>
        private void AfterConversation(Action? action)
        {
            if (action != null)
                _actor.Session.Schedule.AfterConversation(action);
        }

        /// <summary>
        /// SpecialDeathCases(obj, 1): what follows a named creature's death. The original asks
        /// this from NPCInitialProcessing, that is when a dead one is next processed; we ask it
        /// the moment the death is committed, which is the same creature in the same state.
        /// (The decompilation shows the moment exactly: critter_ai's dying branch asks
        /// death_check(obj, 1) at frame 3, right before Obj_Rem, AI.C:1137 - the update in which
        /// OnDeathFinished runs.)
        /// </summary>
        private Action? ApplySpecialDeath()
        {
            int whoami = _npc.WhoAmI;

            if (!HasSpecialDeath(whoami))
                return null;

            SpecialDeath(UWSpecialDeaths.Stage.Dead, out Action? afterTalk);

            return afterTalk;
        }

        private bool HasSpecialDeath(int whoami)
        {
            return _actor.Session.Game.Critter.HasSpecialDeath(whoami);
        }

        /// <summary>
        /// Frame 3 of animation 0x0C: the body goes, ONCE (Dying, or Alive after a drowning, to
        /// Removed). The special death first, then the view's CompleteDeath: UWCritterRemains leaves
        /// the remains and the loot and frees the object. The only way a creature's body leaves the
        /// level by its death.
        /// </summary>
        internal void OnDeathFinished()
        {
            if (State == UWCreatureDeathState.Removed)
            {
                _actor.Trace("death finished again: ignored");

                return;
            }

            _actor.Event("death finished");

            // A drowned creature reaches the end without a start: its body is committed here, without
            // experience (crit_hndlr_walk passes no damage_critter) and with its hit points as they
            // were.
            if (State == UWCreatureDeathState.Alive)
                CommitDeath("at the end");

            State = UWCreatureDeathState.Removed;

            // SpecialDeathCases with mode 1 - what follows a named creature death. The original
            // asks it from NPCInitialProcessing, when a dead one is next processed; the moment the
            // body goes is the closest one we have (see ApplySpecialDeath).
            Action? afterTalk = ApplySpecialDeath();

            // A TALK AT THE END (the second game's Patterson, stop_and_talk in death_check's mode 1): the original's
            // TalkTo is modal and the body goes when it comes back, so ours keeps the body until the conversation is
            // over, then runs what follows the talk and lets it go (G6 part 2).
            if (afterTalk != null)
            {
                _actor.Event("death held for a conversation");
                AfterConversation(() =>
                {
                    afterTalk();
                    CompleteDeath();
                });

                return;
            }

            CompleteDeath();
        }

        /// <summary>
        /// The body goes (Obj_Rem at frame 3): the remains by the view (its UWCritterRemains, or the core's without a picture)
        /// and the actor leaves its list at once.
        /// </summary>
        private void CompleteDeath()
        {
            _actor.View.CompleteDeath();

            if (_actor.Joined != null)
                _actor.Joined.Leave(_actor);
        }

        /// <summary>Alive to Dying: the body counts as destroyed from now on (the view's
        /// MarkDestroyed, UWDamageable raising Destroyed once). why names a commit that is no
        /// DamageNPC death for the trace (a load, a drowning); null for none.</summary>
        private void CommitDeath(string? why)
        {
            State = UWCreatureDeathState.Dying;

            if (why != null)
                _actor.Trace("death committed {0}", why);

            // Without a picture (a creature saved while dying, made before its view; one never drawn) the core's view marks the
            // actor's own body as the view's UWDamageable would do it (no one listens to a creature body's Destroyed).
            _actor.View.MarkDestroyed();
        }

        /// <summary>instant_kill (uw2 WORLDEV.C:1703): hit points 0, the dying sequence at its last frame, and
        /// the death completed at once (OnDeathFinished: death_check mode 1, corpse and belongings, the body gone) - no death picture
        /// drawn; death_check mode 0 first.
        /// False when it is dead or dying already.</summary>
        public bool KillOutright()
        {
            if (_actor.IsDead || _actor.Animation == UWCritterBrain.AnimDying)
                return false;

            // instant_kill asks death_check with mode 0 too and does not listen (G6 part 2); mode 1 comes when the body goes.
            if (HasSpecialDeath(_npc.WhoAmI))
            {
                SpecialDeath(UWSpecialDeaths.Stage.Dying, out Action? afterTalk);
                AfterConversation(afterTalk);
            }

            _npc.HitPoints = 0;
            _actor.Animation = UWCritterBrain.AnimDying;
            _npc.Frame = UWCritterRules.DeathRemovalFrame;
            _npc.Interval = UWCritterRules.IntervalStuck;
            _actor.Trace("killed outright by a schedule");

            // AT ONCE, as instant_kill does: death_check mode 1, the corpse and the belongings, the body gone. Otherwise
            // the level's time passing would heal the dying ones back when the player leaves the level at once
            // (Killorn's crash on level 17: in the original the level stands empty).
            CommitDeath("by instant_kill");
            OnDeathFinished();

            return true;
        }
    }

    /// <summary>
    /// Where a creature's death stands - the states of the death machine
    /// (UWCreatureDeath, after critter_ai and crit_die of UnderworldExhumed
    /// critter/AI.C).
    /// </summary>
    public enum UWCreatureDeathState
    {
        /// <summary>Living - with 0 hit points too, when a named creature refused its death.</summary>
        Alive,

        /// <summary>The death is committed and sequence 0x0C counts to frame 3 on the creature's own
        /// updates; the body is destroyed, blows still land, a save keeps it with 0 hit points.</summary>
        Dying,

        /// <summary>Frame 3 came: the special death, the remains and the loot are done, the body is
        /// gone.</summary>
        Removed
    }
}
