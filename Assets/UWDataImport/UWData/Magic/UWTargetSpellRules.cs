#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// Rules of the first game's class 7 spells cast on a creature (the reference: spellcasting_class_7, uw1 branch), all
    /// five against creatures:
    ///
    ///   1  Cause Fear     the creature flees
    ///   2  Smite Undead   kills undead
    ///   3  Ally           the creature becomes an ally and fights for you
    ///   4  Poison         one hit of poison and magic, 5 to 20
    ///   5  Paralyse       the creature stands still
    ///
    /// Three of them set an AI state on the creature's actor (UWCreatureSpellEffects.Flee, Befriend, Paralyse). The cast itself
    /// is the core's: the creature is found through its actor, not through its picture's components.
    ///
    /// POISON: Poison_seg038_3307_834 shows its
    /// effect picture and hands DamageObject_seg023_35A five dice of four (the dice roll
    /// with count 5 and range 4, so 5 to 20) of damage type 0x13 - poison AND magic. That is
    /// ALL: DamageObject scales the damage against the resistances (ScaleDamageAgainstObject,
    /// see UWDamageTypes.Scale - the magic bits roll against the magic resistance first, then
    /// the poison bit bounces off a poison-proof creature) and passes the rest to the creature
    /// as an ordinary hit. A creature carries NO lasting poison.
    /// </summary>
    public sealed class UWTargetSpellRules
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.TargetSpellRules).</summary>
        public UWTargetSpellRules(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// What a class 7 spell (or Confusion) did to one creature - whether it counts against the
        /// spell's targets and whether the spell picture shows (UnderworldExhumed
        /// SPELLS.C): hit_critter_goal and sp_charm put the picture only when check_res lets the
        /// spell through, yet return 1 either way; sp_poison always puts it; sp_ward_undead never
        /// does and returns 0 for a creature that is not undead.
        /// </summary>
        public enum Result
        {
            /// <summary>Nothing there to take it - the next creature is tried.</summary>
            Missed,

            /// <summary>Used on this creature without a picture: a mind spell resisted, or Smite
            /// Undead.</summary>
            Spent,

            /// <summary>Took, with the spell picture.</summary>
            Shown
        }

        /// <summary>Spell class 7.</summary>
        public const int MajorClass = 7;

        public const int CauseFearSpell = 1;
        public const int SmiteUndeadSpell = 2;
        public const int AllySpell = 3;
        public const int PoisonSpell = 4;
        public const int ParalyseSpell = 5;

        /// <summary>What Smite Undead inflicts: 0xFF, more than any creature can take (SmiteUndead_seg038_3307_7EA).</summary>
        public const int SmiteDamage = 0xFF;

        /// <summary>
        /// Casts a class 7 spell on a creature. Missed if there is nothing there it could affect; Spent or Shown say
        /// whether the spell picture belongs on it.
        ///
        /// A DYING CREATURE TOO, as the original: sp_ward_undead
        /// and sp_poison have no dying test (UnderworldExhumed combat/SPELLS.C:344-361), so Smite Undead and Poison strike
        /// it - the body's one rule (TakesBlows); Cause Fear, Ally and Paralyse take a dying one as well
        /// (UWCreatureSpellEffects.Confuse). The creature is its actor and its body: no picture
        /// is needed.
        /// </summary>
        public Result Cast(int minorClass, UWCreatureActor? actor, IUWWorldBlows blows)
        {
            UWBody? body = actor != null ? actor.Body : null;

            if (actor == null || body == null || !body.TakesBlows)
                return Result.Missed;

            switch (minorClass)
            {
                case CauseFearSpell:
                    return actor.SpellEffects.Flee();

                case SmiteUndeadSpell:
                    // Never a picture (sp_ward_undead).
                    return SmiteUndead(actor, body, blows) ? Result.Spent : Result.Missed;

                case AllySpell:
                    // A real ally (UWCreatureSpellEffects.Befriend, Ally_seg038_3307_8F8).
                    return actor.SpellEffects.Befriend();

                case PoisonSpell:
                    // Always the picture, resisted or not (sp_poison puts it before the damage).
                    Damage(actor, body, blows, UWBlow.TargetSpell(RollPoisonDamage(), PoisonDamageType));

                    return Result.Shown;

                case ParalyseSpell:
                    return actor.SpellEffects.Paralyse();

                default:
                    return Result.Missed;
            }
        }

        /// <summary>
        /// Smite Undead: lethal against undead, without effect against everything else. Whether something is undead is told
        /// by bit 0x80 of the resistance byte (UWDamageTypes.IsUndead); the DAMAGE is then MAGICAL (type 3), not "undead" -
        /// passing the check as the damage type would make an undead creature take nothing (the dread spirit). No lich case in UW1:
        /// SmiteUndead_seg038_3307_7EA asks only the undead bit.
        /// </summary>
        private bool SmiteUndead(UWCreatureActor actor, UWBody body, IUWWorldBlows blows)
        {
            if (!body.Health.IsUndead)
                return false;

            Damage(actor, body, blows, UWBlow.TargetSpell(SmiteDamage, UWDamageTypes.Magic));

            return true;
        }

        /// <summary>The spell's damage on the creature through IUWWorldBlows.Damage, charged to the player (UWBlow.TargetSpell).</summary>
        private void Damage(UWCreatureActor actor, UWBody body, IUWWorldBlows blows, UWBlow blow)
        {
            if (blows != null)
                blows.Damage(UWDamageTarget.Creature(actor.Index, body), blow);
        }

        public const int PoisonDiceCount = 5;

        public const int PoisonDieRange = 4;

        /// <summary>Poison and magic together.</summary>
        public const int PoisonDamageType = UWDamageTypes.Poison | UWDamageTypes.Magic;

        /// <summary>The damage before the resistances, 5 to 20.</summary>
        public int RollPoisonDamage()
        {
            return _session.Random.RollDice(_session.Rules.Magic.Poison.Dice, _session.Rules.Magic.Poison.Sides);
        }
    }
}
