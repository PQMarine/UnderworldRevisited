#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// A creature's blows (the original's critter_attack and do_attack, combat/COMBAT.C): what the blow meets, its outcome and
    /// what follows on the player, another creature or a thing. A part of UWCreatureActor (Melee), which is itself the
    /// defender of a blow on it (IUWAttackDefender).
    /// </summary>
    public sealed class UWCreatureMelee
    {
        private readonly UWCreatureActor _actor;

        private readonly ICreatureWorld? _world;

        private readonly UWNpc _npc;

        internal UWCreatureMelee(UWCreatureActor actor, ICreatureWorld? world)
        {
            _actor = actor;
            _world = world;
            _npc = actor.Npc;
        }

        /// <summary>Which of the three melee attacks is running or ran last: zero the bash, one the
        /// slash, two the thrust - animation slot minus one.</summary>
        public int AttackIndex { get; internal set; }

        internal void OnSwingStarted(int attack)
        {
            AttackIndex = Math.Clamp(attack, 0, 2);
            _actor.Event("swing {0} started", attack);
        }

        /// <summary>
        /// The blow at frame 4 - NPCExecuteAttack_seg022_15DE (83437), spec 8.3. The reach scan
        /// of CheckForAttackHit_seg022_466 (80356) is a collision scan from the attacker along
        /// its facing over 2 + 3 = 5 eighths with radius 2 + 1 = 3, and the NEAREST collision is
        /// the defender - not necessarily the goal target. The world's FindMeleeDefender runs it on
        /// the core (resolve_attack, UWMobileWorld.FindCreatureBlowTarget) at the third of the body
        /// swingType - AI.C's one rand() % 9 - picks, and the same ninth picks the part: the player, a
        /// creature, or something of the world. Nothing in reach is a plain miss with sound 0x0A at the
        /// attacker (label C34); a wall in the way gets the impact animation as well
        /// (SpawnImpactAnimo). The arithmetic - score, skill check, critical, dice, charge, flank,
        /// armour, difficulty - is UWAttackResolution's. Creature against creature is refused for
        /// the same ally bit (labels DBB-E19). A miss with 0 damage still reaches the defender's
        /// OnDamaged, so it remembers the attacker.
        /// </summary>
        internal void OnBlow(int attack, int charge, int swingType, int flank)
        {
            AttackIndex = Math.Clamp(attack, 0, 2);

            UWMeleeContact contact = _world != null ? _world.FindMeleeDefender(_actor, swingType) : UWMeleeContact.Nothing;

            switch (contact.Kind)
            {
                // A DOOR NEARER THAN THE BODY THE PROBE MET IS THE DEFENDER, and
                // AN OBJECT IN THE WAY IS THE DEFENDER - see
                // UWLevelCreatures.FindMeleeDefender.
                case UWMeleeContactKind.Object:
                    StrikeObject(contact, attack, charge, flank);

                    return;

                case UWMeleeContactKind.Nothing:
                    _actor.Event("blow {0}: nothing in reach", attack);
                    _actor.View.PlayMissSound();

                    return;

                case UWMeleeContactKind.Player:
                    StrikePlayer(attack, charge, flank, swingType);

                    return;

                case UWMeleeContactKind.Creature when contact.Creature != null:
                    StrikeCreature(contact.Creature, attack, charge, flank, swingType);

                    return;
            }

            // The world is in the way: the impact on it, then the miss (CheckForAttackHit's wall
            // branch and CombatMissImpactSound(0)). The lurker in the water striking at the bank
            // shows the same flash as the player's blow on a barrel.
            _actor.Event("blow {0}: hits the world at {1}", attack, contact.Name ?? string.Empty);
            _world?.ShowBlowOnWorld(_actor, contact);
            _actor.View.PlayMissSound();
        }

        /// <summary>
        /// A blow on an object that is no creature - a door, a chest, a barrel: no check
        /// (CalculateAttackResults_seg022_230E_6B9 rolls none against an object) and no armour
        /// (AttackerAppliesFinalDamage_seg022_8A5 subtracts it only for creatures); the rolled
        /// damage, charge and flank go into DamageObject with type 4. A door without hit points
        /// (the portcullis) takes the blow and nothing happens to it. The numbers are
        /// UWAttackResolution's, a thing as the defender. The impact
        /// and the sound are the world's (UWLevelCreatures.ShowBlowOnObject).
        /// </summary>
        private void StrikeObject(in UWMeleeContact contact, int attack, int charge, int flank)
        {
            UWAttackOutcome outcome = _actor.Session.AttackResolution.Resolve(GetAttacker(attack, charge, flank),
                UWAttackResolution.ObjectDefender, UWAttackResolution.NoPart,
                contact.Target.Object != null ? contact.Target.Object.ID : -1);

            _actor.Event("blow {0}: hits {1} for {2}", attack, contact.Name ?? "an object", outcome.Rolled);

            _world?.ShowBlowOnObject(_actor, contact, outcome.HitVolume);

            if (contact.TakesBlows)
                _actor.Damage(contact.Target, outcome.Blow);
        }

        /// <summary>The score and the base damage of this attack (NPCExecuteAttack labels
        /// 1629-1679): the table's to-hit and damage bytes of attack i, half the signed byte
        /// 0x11 and a fifth of byte 5, the strong individual's 7 + RNG(6) and 4 + RNG(12) - with the
        /// charge, the flank, this creature's index and its row's kinds and poison as one attacker for
        /// UWAttackResolution (CreatureAttacker).</summary>
        private UWAttackerStats GetAttacker(int attack, int charge, int flank)
        {
            return _actor.Session.AttackResolution.CreatureAttacker(_actor.Stats, _actor.HasStats, attack, _actor.HasStats && _npc.IsStrong, _actor.Index,
                charge, flank);
        }

        /// <summary>This creature's blow on a body - the player or another creature - whose feet and
        /// top (zpos) are given: the ninth, the strong bonus, the part, the check, in the original's
        /// order (UWAttackResolution.CreatureBlow).</summary>
        private UWAttackOutcome StrikeBody(int attack, int charge, int flank, int ninth, int ownHeight, IUWAttackDefender defender,
            int defenderFeet, int defenderTop, out UWAttackerStats attacker)
        {
            return _actor.Session.AttackResolution.CreatureBlow(_actor.Stats, _actor.HasStats, attack, _actor.HasStats && _npc.IsStrong, _actor.Index,
                charge, flank, _npc.ZPos, ownHeight, ninth, defender, defenderFeet, defenderTop, out attacker);
        }

        /// <summary>
        /// The blow against the player, in the original's order (CalculateAttackResults 80688,
        /// AttackerAppliesFinalDamage 81050): the part from the heights, the enchantment
        /// protection of that part off the score, the skill check against his defence with
        /// the flank bonus; a critical doubles the base 1 in 2 and flashes red (0xB8); the dice,
        /// the charge over 128 plus the flank; the hit sound with THAT value; his armour of the
        /// part; half on the easy difficulty; then the damage, the shake (in the vitals) and
        /// the poison. A miss is DamageObject with 0 on the player, i.e. nothing.
        /// </summary>
        private void StrikePlayer(int attack, int charge, int flank, int ninth)
        {
            if (_world == null || !_world.TryGetPlayerAsDefender(out IUWAttackDefender? playerBody, out int playerFeet, out int playerHeight))
                return;

            _actor.GetOwnSize(out int ownRadius, out int ownHeight);

            // THE PART FROM THE BLOW'S PROBE, a random third of this body (critter_attack's wsize 2
            // and the ninth rand() % 9 from AI.C, into resolve_attack and pickloc). A whole-body
            // probe would send tall creatures' blows at the head far less often than the original does.
            //
            // THE CHECK, THE CRITICAL AND THE DICE are UWAttackResolution's, the player's defence and protection of the part
            // UWPlayerDefender's: the check value is his row byte 0x12,
            // his protection of the part comes off the score; a critical doubles the base 1 in 2 and
            // wears the piece of the part (UWPlayerDefender.OnCriticalHit) before the dice.
            //
            // IN THE ORIGINAL'S ORDER: the ninth, the strong creature's bonus, the part, the check
            // (UWAttackResolution.CreatureBlow).
            UWAttackOutcome outcome = StrikeBody(attack, charge, flank, ninth, ownHeight, playerBody, playerFeet,
                playerFeet + playerHeight, out UWAttackerStats attacker);
            int part = outcome.Part;

            if (!outcome.Hit)
            {
                _actor.Event("blow {0} {1} (score {2} + flank {3} vs defence {4})", attack,
                    outcome.Result == UWSkillCheck.ResultEnum.CriticalFailure ? "missed badly" : "missed",
                    attacker.Score, flank, playerBody.Defence);

                // Blocked: 7 or 8 at the player, by this creature's weapon kind and the piece he wears
                // on the struck part (UWCritterCombat.GetBlockedSound, through UWAttackResolution).
                _world.ShowBlowOnPlayer(outcome);

                // A MISS STILL STARTS THE COMBAT MUSIC: do_attack hands the player damage_item with
                // 0 (COMBAT.C), and damage_critter picks MUSIC_DANGER or MUSIC_COMBAT for the player
                // whenever the attacker is known (critter/AI.C).
                // It goes through the world as the miss's request (UWDamageRequest.CreatureMiss);
                // a hit carries the outcome's blow.
                _actor.Damage(UWDamageTarget.ThePlayer, outcome.Blow);

                return;
            }

            // THE RED FLASH (0xB8) comes with the damage request (UWDamagePipeline.CreatureBlow).

            // Sound 3 at the avatar, volume damage * 4 - before the armour, so an absorbed blow
            // still sounds (label 938).
            _world.ShowBlowOnPlayer(outcome);

            _actor.Event("blow {0} {1} part {2} for {3} before the armour (charge {4}, flank {5})", attack,
                outcome.Critical ? "critical" : "hit", part, outcome.Rolled, charge, flank);

            // A BLOW IS BLUNT DAMAGE: DamageObject with type 4 (label A3D). The armour of the part, half
            // on the easy difficulty, the combat shake from the damage before the Easy halving,
            // the critical's flash and the combat music - all in the damage pipeline
            // (UWDamagePipeline.CreatureBlow, which the outcome's blow carries).
            _actor.Damage(UWDamageTarget.ThePlayer, outcome.Blow);

            TryPoisonPlayer(attacker, outcome);
        }

        /// <summary>
        /// The blow against another creature: refused for the same ally bit (ExecuteAttack
        /// labels DBB-E19), else the same path as against the player without enchantment
        /// protection, flash, difficulty or poison: the skill check against its row byte 0x12,
        /// the dice, the charge and flank, sound 4 at the object with the pre-armour value, the
        /// armour of the part with the strong defender's 5/3, then DamageObject charged to this
        /// creature's index - with 0 on a miss, so the defender still records the attacker. A
        /// damaging hit leaves the blood splat or the flash at HitZ of the part (labels B49-C17).
        ///
        /// A DYING CREATURE IS STRUCK TOO, as the original: do_attack, resolve_attack, set_hitobj and critter_attack
        /// (UnderworldExhumed combat/COMBAT.C:133-184, 232-272, 491-507, 788-812) have no test for a
        /// dying target, whose record stays in its tile list until frame 3 (critter/AI.C:1140) - the
        /// check, the sound, the damage call and the blood or flash as on a living one;
        /// damage_critter's crit_die starts no second death (AI.C:1438, the brain's Death). Only
        /// a body that is gone (Removed) takes nothing (TakesBlows). The damage call itself ends in the
        /// world's routing, and damage_critter's part runs on the dying one too (TakesBlows).
        /// </summary>
        private void StrikeCreature(UWCreatureActor other, int attack, int charge, int flank, int ninth)
        {
            if (other == null || other.Health == null || !other.TakesBlows)
                return;

            int targetIndex = other.Index;

            // The same side is spared (UWAttackResolution.SparesSameSide, do_attack).
            if (UWAttackResolution.SparesSameSide(false, UWDefenderKind.Creature, _npc.IsAlly, other.Npc.IsAlly))
            {
                _actor.Event("blow {0} refused: same side as {1}", attack, targetIndex);

                return;
            }

            _actor.GetOwnSize(out int ownRadius, out int ownHeight);

            // THE PART BEFORE THE CHECK, as the original's resolve_attack picks it before frp_check:
            // the blow's probe, a random third of this
            // body (as in StrikePlayer), the strong creature's bonus, the part, then the
            // check (UWAttackResolution.CreatureBlow). A hit: the critical, the dice, the charge and the
            // flank, then the armour of the part with the strong defender's 5/3 (other as
            // IUWAttackDefender).
            other.GetOwnSize(out int otherRadius, out int otherHeight);

            UWAttackOutcome outcome = StrikeBody(attack, charge, flank, ninth, ownHeight, other, other.Npc.ZPos,
                other.Npc.ZPos + otherHeight, out _);
            int part = outcome.Part;
            UWSkillCheck.ResultEnum result = outcome.Result;

            // Sound 4 at the defender on a hit; blocked: 7 or 8 at the defender - the armour kind read
            // from THIS creature's row, as do_miss does (UWCritterCombat.GetBlockedSound, through
            // UWAttackResolution).
            other.View.PlayStruckSound(outcome);

            _actor.Event("blow {0} at creature {1}: {2} part {3} for {4}", attack, targetIndex, result, part, outcome.Damage);

            // Charged to this creature (UWBlow.CreatureBlow), 0 on a miss.
            _actor.Damage(other.View.DamageTarget, outcome.Blow);

            if (outcome.LeavesTrace)
                other.View.ShowHitEffect(part, outcome.Damage, 0);
        }

        /// <summary>
        /// The poison of a hit on the player (NPCExecuteAttack labels 16A4-16EC, deviation 48):
        /// after ExecuteAttack returned 1 - a hit, even one the armour swallowed - his poison
        /// nibble must be below the row's byte 0x0F and a Poison Resistance must not scale a
        /// test damage of type 0x10 to zero; then the nibble becomes byte 0x0F &amp; 0xF. No
        /// roll, no armour hurdle. (UWAttackResolution.PoisonNibble, with the row's byte in the attacker.)
        /// </summary>
        private void TryPoisonPlayer(in UWAttackerStats attacker, in UWAttackOutcome outcome)
        {
            IUWPlayerAvatar? player = _actor.World != null ? _actor.World.Player : null;
            UWPlayerVitals? vitals = player != null ? player.Vitals : null;

            if (player == null || vitals == null)
                return;

            int nibble = _actor.Session.AttackResolution.PoisonNibble(attacker, outcome, vitals.Poison, player.DamageTypeProof);

            if (nibble < 0)
                return;

            _actor.Event("poisons the player with {0}", nibble);
            vitals.ApplyPoison(nibble);
        }
    }
}
