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
	/// Three of them set an AI state on the creature's actor (UWCreatureActor.Flee, Befriend, Paralyse). The cast itself
	/// is the core's since cleanup plan 2 phase G step G-b1 (2026-12-17; until then UWTargetSpell on the Unity side,
	/// which found the creature through its picture's components).
	///
	/// POISON, read 2026-09-24 (Todo.md section 0b, row 4): Poison_seg038_3307_834 shows its
	/// effect picture and hands DamageObject_seg023_35A five dice of four (the dice roll
	/// with count 5 and range 4, so 5 to 20) of damage type 0x13 - poison AND magic. That is
	/// ALL: DamageObject scales the damage against the resistances (ScaleDamageAgainstObject,
	/// see UWDamageTypes.Scale - the magic bits roll against the magic resistance first, then
	/// the poison bit bounces off a poison-proof creature) and passes the rest to the creature
	/// as an ordinary hit. A creature carries NO lasting poison; the audit had assumed it did.
	/// Until 2026-09-24 ours dealt a flat 10 of pure poison, so the magic resistance was never
	/// asked.
	/// </summary>
	public static class UWTargetSpellRules
	{
		/// <summary>
		/// What a class 7 spell (or Confusion) did to one creature - whether it counts against the
		/// spell's targets and whether the spell picture shows (read 2026-10-12, UnderworldExhumed
		/// SPELLS.C): hit_critter_goal and sp_charm put the picture only when check_res lets the
		/// spell through, yet return 1 either way; sp_poison always puts it; sp_ward_undead never
		/// does and returns 0 for a creature that is not undead. Until 2026-10-12 ours showed the
		/// picture on a resisted mind spell and on Smite Undead.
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
		/// A DYING CREATURE TOO (cleanup step 4.12c, 2026-10-19, the user's decision "as the original"): sp_ward_undead
		/// and sp_poison have no dying test (UnderworldExhumed combat/SPELLS.C:344-361), so Smite Undead and Poison strike
		/// it - the body's one rule (UWBody.TakesBlows); Cause Fear, Ally and Paralyse take a dying one as well since cleanup
		/// plan 2, K13 (2026-11-28; UWCreatureActor.Confuse). The creature is its actor and its body (G-b1: no picture
		/// needed any more).
		/// </summary>
		public static Result Cast(int piMinorClass, UWCreatureActor pOActor, IUWWorld pIWorld)
		{
			UWBody lOBody = pOActor != null ? pOActor.Body : null;

			if (lOBody == null || !lOBody.TakesBlows)
				return Result.Missed;

			switch (piMinorClass)
			{
				case CauseFearSpell:
					return pOActor.Flee();

				case SmiteUndeadSpell:
					// Never a picture (sp_ward_undead).
					return fSmiteUndead(pOActor, lOBody, pIWorld) ? Result.Spent : Result.Missed;

				case AllySpell:
					// A real ally since 2026-09-23 (UWCreatureActor.Befriend, Ally_seg038_3307_8F8).
					return pOActor.Befriend();

				case PoisonSpell:
					// Always the picture, resisted or not (sp_poison puts it before the damage).
					fDamage(pOActor, lOBody, pIWorld, UWBlow.TargetSpell(RollPoisonDamage(), PoisonDamageType));

					return Result.Shown;

				case ParalyseSpell:
					return pOActor.Paralyse();

				default:
					return Result.Missed;
			}
		}

		/// <summary>
		/// Smite Undead: lethal against undead, without effect against everything else. Whether something is undead is told
		/// by bit 0x80 of the resistance byte (UWDamageTypes.IsUndead); the DAMAGE is then MAGICAL (type 3), not "undead" -
		/// passing the check as the damage type made an undead creature take nothing (the dread spirit, per user
		/// 2026-09-07). No lich case in UW1 (checked 2026-09-24): SmiteUndead_seg038_3307_7EA asks only the undead bit.
		/// </summary>
		private static bool fSmiteUndead(UWCreatureActor pOActor, UWBody pOBody, IUWWorld pIWorld)
		{
			if (pOBody.Health == null || !pOBody.Health.IsUndead)
				return false;

			fDamage(pOActor, pOBody, pIWorld, UWBlow.TargetSpell(SmiteDamage, UWDamageTypes.Magic));

			return true;
		}

		/// <summary>The spell's damage on the creature through IUWWorld.Damage, charged to the player (UWBlow.TargetSpell).</summary>
		private static void fDamage(UWCreatureActor pOActor, UWBody pOBody, IUWWorld pIWorld, UWBlow pOBlow)
		{
			if (pIWorld != null)
				pIWorld.Damage(UWDamageTarget.Creature(pOActor.Index, pOBody), pOBlow);
		}

		public const int PoisonDiceCount = 5;

		public const int PoisonDieRange = 4;

		/// <summary>Poison and magic together.</summary>
		public const int PoisonDamageType = UWDamageTypes.Poison | UWDamageTypes.Magic;

		/// <summary>The damage before the resistances, 5 to 20.</summary>
		public static int RollPoisonDamage()
		{
			return UWRandom.RollDice(UWRules.Current.Magic.Poison.Dice, UWRules.Current.Magic.Poison.Sides);
		}
	}
}
