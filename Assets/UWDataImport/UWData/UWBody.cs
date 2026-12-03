using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT A BLOW LANDS ON (cleanup plan 2, phase D step W8, 2026-12-02): a creature's, a door's, a barrel's or chest's
	/// body - its hit points (UWHealth) and the rules of a blow on it: whether it takes blows at all, the spike in front of
	/// a door, the creature's mind that takes the blow with its attacker, and the events a view or a rule listens to.
	/// Engine-free and owned by the core: a creature's by its actor (UWCreatureActor.Body), a thing's by the session world
	/// (UWBodies, by its object). Until W8 this was the Unity component UWDamageable, which is now its view; the logic is
	/// the same, moved unchanged.
	/// </summary>
	public sealed class UWBody
	{
		private readonly UWHealth mOHealth;

		public UWBody(UWHealth pOHealth)
		{
			mOHealth = pOHealth ?? new UWHealth();
		}

		/// <summary>The engine-free hit points.</summary>
		public UWHealth Health => mOHealth;

		/// <summary>Called when the hit points drop to 0. Doors then burst open, a barrel becomes debris - what happens in
		/// each case is decided by the subscriber, not by this class.</summary>
		public Action<UWBody> Destroyed;

		/// <summary>On every hit, even if it does not kill - a door writes its condition into the data (UWDoor). A creature
		/// hears of its blows through CreatureTakesBlow instead.</summary>
		public Action<UWBody> Damaged;

		/// <summary>
		/// THE CREATURE BEHIND THIS BODY TAKES EACH BLOW WITH ITS ATTACKER (cleanup step 4.8, 2026-10-18): called on every
		/// blow that lands, before Damaged, with what of it reached the body (after the resistances) and who dealt it - a
		/// creature's index, the player's (UWCritterBrain.PlayerIndex) or nobody (UWBlow.Nobody). The actor sets it to its
		/// TakeBlow (DamageNPC: the attacker into byte 0x12, the damage off the record's hit points) - the body subtracts
		/// nothing itself then (see ApplyDamage). Since W8 the actor wires it when it makes its body; UWCritter did until then.
		/// </summary>
		public Action<int, int> CreatureTakesBlow;

		/// <summary>Something in front of the thing that takes the blow before its hit points - the spike of a closed door
		/// (UWDoor.TryDamageSpike, 2026-10-12). Called with the damage as it reaches the thing - after the resistances and
		/// the quality class shift - and its type; true means the blow is used up and the hit points stay. Asked only after
		/// the indestructible test and only with something left of the blow, in damage_object's order (DAMAGE.C: bit 13 and
		/// class 3 leave at once, then the shift, nothing left leaves, then the spike's strength).</summary>
		public Func<int, int, bool> TakesBlowFirst;

		/// <summary>
		/// A BROKEN DOOR STAYS A DOOR (per user on the original, 2026-10-13: a closed broken door bursts open at the next
		/// blow, and it can still be spiked). In the original a door's condition is its quality, and damage_object
		/// (DAMAGE.C) lets every blow that is left after the class shift take it to 0 again and destroy it again. Set by
		/// UWDoor; a creature, barrel or chest stays out of play at 0.
		/// </summary>
		public bool TakesBlowsWhenBroken;

		/// <summary>
		/// A CREATURE'S BODY ASKS ITS DEATH MACHINE (cleanup step 4.12c, 2026-10-19, the user's decision "as the original"):
		/// the actor sets this to its TakesBlows - every blow lands until the creature is removed at frame 3, the dying one
		/// included. Null for a door, a barrel or a chest, which go by their hit points and TakesBlowsWhenBroken.
		/// </summary>
		public Func<bool> TakesBlowsRule;

		/// <summary>Whether a blow can land on this at all: a creature until its death machine removes it (TakesBlowsRule);
		/// a thing when not broken, or broken but still taking blows (TakesBlowsWhenBroken). Not indestructible is asked by
		/// ApplyDamage itself. The one test of the world's blow routing, ApplyDamage and the sites before them.</summary>
		public bool TakesBlows => TakesBlowsRule != null ? TakesBlowsRule() : !mOHealth.IsDestroyed || TakesBlowsWhenBroken;

		/// <summary>The damage type of the last blow that landed - for a Destroyed handler, as remove_object receives the
		/// type (UWContainerDamage: a nightstand under fire smokes).</summary>
		public int LastDamageType { get; private set; }

		/// <summary>Subtracts damage and reports whether the body was destroyed by it - see UWHealth.ApplyDamage.
		/// CreatureTakesBlow and Damaged fire on every blow that lands, Destroyed after them. piAttacker: whom a creature
		/// holds responsible (UWBlow.Attacker); a door, a barrel or a chest keeps none.</summary>
		public bool ApplyDamage(int piDamage, int piDamageType, int piAttacker)
		{
			bool lbBrokenAlready = mOHealth.IsDestroyed;

			// TakesBlows: for a thing broken and not TakesBlowsWhenBroken (the test here until cleanup step 4.12c,
			// 2026-10-19), for a creature removed by its death machine.
			if (mOHealth.IsIndestructible || !TakesBlows)
				return false;

			int liDamage = mOHealth.ScaleDamage(piDamage, piDamageType);

			if (liDamage > 0 && TakesBlowFirst != null && TakesBlowFirst(liDamage, piDamageType))
				return false;

			// Broken already: nothing left after the shift leaves it alone (damage_object returns before anything when
			// the damage is 0). Not a dying creature (cleanup step 4.12c, 2026-10-19): damage_critter runs with 0 too and
			// records the attacker (UnderworldExhumed combat/DAMAGE.C:187-195, critter/AI.C:1458-1513), as on a living one.
			if (lbBrokenAlready && liDamage <= 0 && CreatureTakesBlow == null)
				return false;

			LastDamageType = piDamageType;

			// A CREATURE'S MIND TAKES THE BLOW (cleanup step 4.8, 2026-10-18): DamageNPC subtracts it from the record,
			// which holds the hit points (UWHealth.KeepHitPointsIn), and commits the death or lets a named creature refuse
			// it - MarkDestroyed raises Destroyed then.
			if (CreatureTakesBlow != null)
			{
				CreatureTakesBlow(liDamage, piAttacker);
				Damaged?.Invoke(this);

				return !lbBrokenAlready && mOHealth.IsDestroyed;
			}

			bool lbDestroyed = mOHealth.TakeScaledDamage(liDamage);

			Damaged?.Invoke(this);

			if (lbDestroyed)
				Destroyed?.Invoke(this);

			return lbDestroyed;
		}

		/// <summary>A creature's death is committed (cleanup step 4.8, 2026-10-18): Destroyed fires once, as on the blow
		/// that broke a door.</summary>
		public void MarkDestroyed()
		{
			if (mOHealth.IsDestroyed)
				return;

			mOHealth.MarkDestroyed();
			Destroyed?.Invoke(this);
		}
	}

	/// <summary>
	/// THE THINGS' BODIES OF THE LEVEL IN PLAY (cleanup plan 2, phase D step W8, 2026-12-02): every door, barrel, chest or
	/// other model a blow can wear, by its object, made by the core's rule (Make) when the level build places the thing
	/// and looked up by the world's blow routing (UWWorld's Bodies). A creature's body is its actor's (Of falls back to
	/// UWLevelActors.ActorOf). Emptied with every level build; a thing placed again (the build, a drop) gets a new body,
	/// as the spawner's UWDamageable started anew until W8 - its hit points come from the quality each time.
	/// </summary>
	public sealed class UWBodies
	{
		/// <summary>The bodies under the slot of their thing in the level's list (cleanup plan 2, phase D2 step W13e,
		/// 2026-12-03; a dictionary by the object's reference until then).</summary>
		private readonly UWSlotMap<UWBody> mOBySlot = new UWSlotMap<UWBody>();

		/// <summary>The things holding a body now.</summary>
		public int Count => mOBySlot.Count;

		/// <summary>Of them, those kept by reference: their thing has no slot in the level's list.</summary>
		public int WithoutSlot => mOBySlot.RestCount;

		/// <summary>Whether the thing's body is kept under the slot the thing holds in pOLevel's list now - for the
		/// guard (UWWorld.CheckSlotTables): every lying thing's is.</summary>
		public bool IsKeptBySlot(UWObject pOObject, UWLevel pOLevel)
		{
			return mOBySlot.IsKeptBySlot(pOLevel, pOObject);
		}

		/// <summary>
		/// A THING'S BODY BY THE DATA (the spawner's fAttachHealth until W8): the hit points are the object's QUALITY,
		/// which in the original also carries the displayed condition (broken to massive, string block 5) - at least 1,
		/// quality 0 would be a thing that starts out broken; COMOBJ.DAT's quality type selects the words and its quality
		/// class the shift of every blow; word 0 bit 13 shrugs every blow off as well (UWObjectDamageRules.IsProtected).
		/// THE WEAR GOES INTO THE QUALITY AT ONCE, on every blow that lands, as damage_object does
		/// (UWObjectDamageRules.KeepWear, fixed on main 2026-12-02 in UWContainerDamage, here since): the data holds the
		/// condition the next build makes the hit points from. Written before the views hear of the blow.
		/// </summary>
		public static UWBody Make(UWObject pOObject, UWCommonObjectProperties pOCommon)
		{
			int liQualityType = 0;
			int liQualityClass = 0;

			if (pOObject != null && pOCommon != null && pOCommon.TryGet(pOObject.ID, out UWCommonObjectProperties.Entry lOCommon))
			{
				liQualityType = lOCommon.QualityType;
				liQualityClass = lOCommon.QualityClass;
			}

			int liHealth = pOObject == null || pOObject.Quality < 1 ? 1 : pOObject.Quality;
			UWHealth lOHealth = new UWHealth();

			lOHealth.Initialise(liHealth, 0, liQualityType, 0, 0, -1, liQualityClass);
			lOHealth.IsProtected = pOObject != null && UWObjectDamageRules.IsProtected(pOObject);

			UWBody lOBody = new UWBody(lOHealth);

			if (pOObject != null)
				lOBody.Damaged += pOBody => UWObjectDamageRules.KeepWear(pOObject, pOBody.Health.CurrentHealth, pOBody.Health.InitialHealth);

			return lOBody;
		}

		/// <summary>Makes the thing's body (Make) and keeps it under the thing's slot in pOLevel's list (by reference
		/// when it has none: a thing in flight), in place of one it held before.</summary>
		public UWBody MakeFor(UWObject pOObject, UWCommonObjectProperties pOCommon, UWLevel pOLevel)
		{
			UWBody lOBody = Make(pOObject, pOCommon);

			if (pOObject != null)
			{
				mOBySlot.Set(pOLevel, pOObject, lOBody);
			}

			return lOBody;
		}

		/// <summary>The body of this object of pOLevel: a thing's kept here, else the creature's of its actor (pOActors),
		/// else null.</summary>
		public UWBody Of(UWObject pOObject, UWLevelActors pOActors, UWLevel pOLevel)
		{
			if (pOObject == null)
				return null;

			if (mOBySlot.TryGet(pOLevel, pOObject, out UWBody lOBody))
				return lOBody;

			UWCreatureActor lOActor = pOActors != null ? pOActors.ActorOf(pOObject) : null;

			return lOActor != null ? lOActor.Body : null;
		}

		/// <summary>With every level build: the things of the level left behind hold no body any more.</summary>
		public void Clear()
		{
			mOBySlot.Clear();
		}
	}
}
