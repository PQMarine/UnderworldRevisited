using System;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE CREATURE'S GAME SIDE MADE BY THE CORE (cleanup plan 2, phase D step W4, 2026-12-01): which creature of the level
	/// gets a body and a brain, its body's hit points, and the actor itself - what the spawner decided and built while it
	/// attached the pictures (UWObjectSpawner.fAttachCritterHealth and fAttachCritterBrainUw2) until then. The view is
	/// attached afterwards (UWCreatureActor.AttachView); the rules here are the spawner's, unchanged:
	///
	///   - a creature with a row of the creature table and a vitality above 0 gets them (the void creatures of the first
	///     game's level 9, with none, drift as pictures: UWVoidCreature);
	///   - its hit points are the record's, the table's vitality where the record holds 0; the body's maximum is the larger
	///     of the two; the armour is the row's body part (byte 0), the defence the row's;
	///   - the resistances are COMOBJ's in the first game and none in the second (as the second game's body was set up in
	///     UW2 plan phase 4).
	/// </summary>
	public static class UWCreatureMaking
	{
		/// <summary>The creature-table row that gives this object a body and a brain: a row with a vitality above 0; false
		/// for no row, no vitality, or no table.</summary>
		public static bool TryGetRow(UWObjectClassProperties pOClasses, int piObjectId, out UWObjectClassProperties.Critter pORow)
		{
			pORow = default;

			return pOClasses != null && pOClasses.TryGetCritter(piObjectId, out pORow) && pORow.Vitality > 0;
		}

		/// <summary>The body's hit points of a creature with this row (see the class).</summary>
		public static UWHealth MakeHealth(int piObjectId, UWNpc pONpc, UWObjectClassProperties.Critter pORow,
			UWCommonObjectProperties pOCommon, UWGame peGame)
		{
			int liHitPoints = pONpc != null && pONpc.HitPoints > 0 ? pONpc.HitPoints : pORow.Vitality;
			int liResistances = 0;

			if (UWGameProfiles.Of(peGame).Critter.ResistancesFromCommonTable && pOCommon != null && pOCommon.TryGet(piObjectId, out UWCommonObjectProperties.Entry lOCommon))
				liResistances = lOCommon.Resistances;

			UWHealth lOHealth = new UWHealth();

			lOHealth.Initialise(Math.Max((int)pORow.Vitality, liHitPoints), pORow.ArmourOfPart(UWArmourProtection.PartBody), 0,
				pORow.DefensePower, liResistances, liHitPoints);

			return lOHealth;
		}

		/// <summary>The actor of a creature with this row, its body made, no view yet (AttachView). pONpc may be null - a
		/// creature's object that carries no creature data gets the scratch record, as the spawner gave it.</summary>
		public static UWCreatureActor Make(int piObjectId, UWNpc pONpc, UWObjectClassProperties.Critter pORow,
			UWCommonObjectProperties pOCommon, UWGame peGame, ICreatureWorld pIWorld, ICritterServices pIServices)
		{
			return new UWCreatureActor(pONpc, pORow, true, pIWorld, null, MakeHealth(piObjectId, pONpc, pORow, pOCommon, peGame),
				pIServices);
		}
	}
}
