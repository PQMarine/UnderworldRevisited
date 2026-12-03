using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// Spell class 7 - the spells that go onto a clicked target (the reference:
/// spellcasting_class_7, uw1 branch). In uw1 there are five, all against creatures:
///
///   1  Cause Fear     the creature flees
///   2  Smite Undead   kills undead
///   3  Ally           the creature becomes an ally and fights for you
///   4  Poison         one hit of poison and magic, 5 to 20
///   5  Paralyse       the creature stands still
///
/// THREE OF THEM SET AN AI STATE - goal, attitude and for Ally the ally bit of the creature's
/// record, see the methods on UWCritter.
/// </summary>
public static class UWTargetSpell
{
    /// <summary>Spell class 7.</summary>
    public const int MajorClass = 7;

    private const int CauseFearSpell = 1;
    private const int SmiteUndeadSpell = 2;
    private const int AllySpell = 3;
    private const int PoisonSpell = 4;
    private const int ParalyseSpell = 5;

    /// <summary>
    /// What Smite Undead inflicts: 0xFF, more than any creature can take
    /// (SmiteUndead_seg038_3307_7EA).
    /// </summary>
    private const int SmiteDamage = 0xFF;

    /// <summary>
    /// Casts a class 7 spell on a target. Missed if there is nothing there it could affect;
    /// Spent or Shown say whether the spell picture belongs on it (UWTargetSpellRules.Result).
    /// </summary>
    public static UWTargetSpellRules.Result Cast(int piMinorClass, UWEntityInfo pOTarget)
    {
        return pOTarget != null ? Cast(piMinorClass, pOTarget.GetComponentInParent<UWCritter>()) : UWTargetSpellRules.Result.Missed;
    }

    /// <summary>The same on the creature itself - the world's way since it is handed the creature's index (cleanup plan 2
    /// phase D2 step W13d, 2026-12-03); the body is the creature's own (UWCritter.Damageable, on its object, which the
    /// search upward from the picture found).</summary>
    public static UWTargetSpellRules.Result Cast(int piMinorClass, UWCritter pOCreature)
    {
        if (pOCreature == null)
            return UWTargetSpellRules.Result.Missed;

        UWCritter lOCritter = pOCreature;
        UWDamageable lODamageable = pOCreature.Damageable;

        // ALL FIVE TARGET CREATURES. The reference checks major class 1 for this, i.e.
        // NPC; for us that is the critter component.
        // A DYING CREATURE TOO (cleanup step 4.12c, 2026-10-19, the user's decision "as the
        // original"): sp_ward_undead and sp_poison have no dying test (UnderworldExhumed
        // combat/SPELLS.C:344-361), so Smite Undead and Poison strike it - the body's one rule
        // (UWDamageable.TakesBlows); until then a destroyed body was missed here. Cause Fear, Ally
        // and Paralyse take a dying one as well since cleanup plan 2, K13 (2026-11-28; UWCreatureActor.Confuse).
        if (lOCritter == null || lODamageable == null || !lODamageable.TakesBlows)
            return UWTargetSpellRules.Result.Missed;

        switch (piMinorClass)
        {
            case CauseFearSpell:
                return lOCritter.Flee();

            case SmiteUndeadSpell:
                // Never a picture (sp_ward_undead).
                return fSmiteUndead(lOCritter, lODamageable) ? UWTargetSpellRules.Result.Spent : UWTargetSpellRules.Result.Missed;

            case AllySpell:
                // A real ally since 2026-09-23 (UWCritter.Befriend, Ally_seg038_3307_8F8).
                return lOCritter.Befriend();

            case PoisonSpell:
                // Always the picture, resisted or not (sp_poison puts it before the damage).
                fPoison(lOCritter, lODamageable);

                return UWTargetSpellRules.Result.Shown;

            case ParalyseSpell:
                return lOCritter.Paralyse();

            default:
                return UWTargetSpellRules.Result.Missed;
        }
    }

    /// <summary>
    /// Smite Undead: lethal against undead, without effect against everything else.
    ///
    /// Whether something is undead is told by bit 0x80 in the resistance byte from COMOBJ.DAT (see
    /// UWDamageTypes). The DAMAGE however is then MAGICAL, not "undead": the reference
    /// uses the 0x80 only for the check and then strikes with damage type 3.
    ///
    /// THAT IS EXACTLY WHERE THE BUG WAS. I had passed the check as the damage type - and
    /// because a set resistance bit means "bounces off", of all things the undead creature took
    /// no damage. It showed on the dread spirit (per user, 2026-09-07): it carries
    /// 0x90, so it is undead AND poison-proof - but not immune to magic, the blow now
    /// goes fully through.
    ///
    /// NO LICH CASE, and that is right for UW1 (checked 2026-09-24): SmiteUndead_seg038_3307_7EA
    /// asks only the undead bit (ScaleDamageAgainstObject with type 0x80) and then deals 0xFF of
    /// type 3; UW1 has no lich at all, the name is in none of its strings (per user, liches are
    /// UW2's). The reference's half-life-force case belongs to UW2.
    ///
    /// The blow lands through the world since cleanup step 3.3 (2026-10-17, fDamage).
    /// </summary>
    private static bool fSmiteUndead(UWCritter pOCritter, UWDamageable pODamageable)
    {
        if (!pODamageable.IsUndead)
            return false;

        fDamage(pOCritter, pODamageable, UWBlow.TargetSpell(SmiteDamage, UWDamageTypes.Magic));

        return true;
    }

    /// <summary>Poison: one hit of 5 to 20, poison and magic together - see
    /// UWTargetSpellRules. The resistances are asked by UWDamageTypes.Scale.</summary>
    private static bool fPoison(UWCritter pOCritter, UWDamageable pODamageable)
    {
        fDamage(pOCritter, pODamageable,
            UWBlow.TargetSpell(UWTargetSpellRules.RollPoisonDamage(), UWTargetSpellRules.PoisonDamageType));

        return true;
    }

    /// <summary>The spell's damage on the creature through IUWWorld.Damage (cleanup step 3.3,
    /// 2026-10-17). Charged to the player (UWBlow.TargetSpell), as its damage event did by default
    /// when this called UWDamageable.ApplyDamage itself.</summary>
    private static void fDamage(UWCritter pOCritter, UWDamageable pODamageable, UWBlow pOBlow)
    {
        UWWorld lOWorld = UWScene.World;

        if (lOWorld != null)
            lOWorld.Damage(UWWorld.TargetOf(pOCritter, pODamageable), pOBlow);
    }
}
