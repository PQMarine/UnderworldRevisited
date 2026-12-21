using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// WHAT IS LEFT OF A SLAIN CREATURE, in the original's order (cleanup plan 2, phase G step G-b3, 2026-12-17; the order
	/// lived in the Unity component UWCritterRemains until then, which now hands in the creature and destroys its picture).
	///
	/// critter_ai's dying branch at frame 3 of the death (UnderworldExhumed critter/AI.C:1140-1144, the order since cleanup
	/// step 4.12b, 2026-10-19, the user's decision "as the original"):
	/// 1. the creature leaves its tile list (Obj_Rem), its slot back - THE DATA STAYED WHILE IT FELL, so a save in between
	///    keeps it dying with its loot (audit round 2, A25);
	/// 2. generate_inventory (obj/TREASURE.C:202-216) rolls the loot INTO its chain, each piece at the head
	///    (UWCritterLoot.AddToChain) - unless trading already rolled it (NPCLootSpawned);
	/// 3. build_corpse (critter/PATHFIND.C:146-167): the blood 0xD8 + n at the head of the tile's list on the creature's own
	///    spot when its table says so, then the corpse roll (always drawn, before the level's corpse-always rule) and the
	///    corpse 0xC0 + n put down within 4 eighths, its owner the kind (UWCritterCombat.GetCorpseOwner);
	/// 4. drop_some_objects (TREASURE.C:83-86): ONE pass over the whole chain, loot first, within 6 eighths (UWSpillRules.Spill).
	///
	/// WHERE: the creature's record - its eighth and its height (the G-a3 precedent, DropAtCreature) -, its tile or the
	/// nearest open one (UWCreatureActor.RemainsTile). Until G-b3 the centre was the picture's logical body (UWCritter
	/// .BodyPosition), the same eighth but raised by the swimmer's offset of the settings for a creature in water; the
	/// original knows only the record's height.
	///
	/// A DROWNED creature takes this path like any other (deviation 43): what lands in deep water sinks there, the water's
	/// doing, not the death's. The death sound is the brain's.
	/// </summary>
	public static class UWCreatureRemains
	{
		/// <summary>
		/// The creature's death completed (frame 3): out of the level data, the loot, the blood and the corpse, the spill.
		/// pORecord is the creature's own record (null without one: the object's fields); pOStats null: only out of the
		/// data. pOUnseen hears of every invisible thing the spill put down (its picture is hidden; UWSpillRules.Spill).
		/// </summary>
		public static void Leave(UWWorldPlacement pOPlacement, DataImport pOData, UWNpc pONpc, UWCritterRecord pORecord,
			UWObjectClassProperties.Critter? pOStats, Action<UWObject> pOUnseen)
		{
			if (pOPlacement == null || pONpc == null)
				return;

			pOPlacement.Edit.Forget(pONpc);

			UWLevel lOLevel = pOPlacement.Level;

			if (!pOStats.HasValue || lOLevel == null)
				return;

			int liX8 = pORecord != null ? pORecord.X : (pONpc.TileX << 3) + (pONpc.XPos & 7);
			int liY8 = pORecord != null ? pORecord.Y : (pONpc.TileY << 3) + (pONpc.YPos & 7);
			int liZ = pORecord != null ? pORecord.ZPos : pONpc.ZPos;
			UWTilePos lOTile = UWCreatureActor.RemainsTile(lOLevel, new UWTilePos(liX8 >> 3, liY8 >> 3));

			if (pOData != null)
			{
				pONpc.EnsureContentsLoaded(lOLevel.Masterlist);
				fGenerateInventory(pOPlacement, pOData, lOLevel, pONpc, pOStats.Value);
			}

			fBuildCorpse(pOPlacement, lOLevel, pONpc, pOStats.Value, liX8, liY8, liZ, lOTile);

			if (pOData != null)
				UWSpillRules.Spill(pOPlacement, pONpc, UWSpillRules.Partition(pONpc.Contents,
					UWGameSession.Current.Game.Objects.LocksFreedOnSpill), liX8, liY8, UWUnits.ZPosToWorld(liZ), lOTile, false, pOUnseen);
		}

		/// <summary>generate_inventory: the loot rolled into the chain, once (trading rolls it earlier and marks it).</summary>
		private static void fGenerateInventory(UWWorldPlacement pOPlacement, DataImport pOData, UWLevel pOLevel, UWNpc pONpc,
			UWObjectClassProperties.Critter pOStats)
		{
			if (pONpc.NPCLootSpawned)
				return;

			pONpc.NPCLootSpawned = true;

			List<UWCritterLoot.Drop> lODrops = UWCritterLoot.Generate(pOStats, pOData.CommonObjectProperties, pOLevel.LevelNumber,
				pOData.ObjectProperties);
			List<UWObject> lOLoot = new List<UWObject>();

			foreach (UWCritterLoot.Drop lODrop in lODrops)
				lOLoot.Add(pOPlacement.BuildObject(lODrop.ObjectId, lODrop.Quantity, lODrop.Quality));

			UWCritterLoot.AddToChain(pONpc.Contents, lOLoot);
		}

		/// <summary>build_corpse: the blood Obj_Added at the head of the tile's list on the creature's spot (the floor at that
		/// point), then the corpse roll and, kept, the corpse around the spot (near_mob_put_at).</summary>
		private static void fBuildCorpse(UWWorldPlacement pOPlacement, UWLevel pOLevel, UWNpc pONpc, UWObjectClassProperties.Critter pOStats,
			int piX8, int piY8, int piZ, UWTilePos pOTile)
		{
			int liBlood = UWGameSession.Current.Game.Critter.BloodObject(pOStats.BloodIndex);
			float lfWorldX = UWUnits.EighthsToWorldAxis(piX8);
			float lfWorldZ = UWUnits.EighthsToWorldAxis(piY8);

			if (liBlood >= 0)
			{
				UWObject lOBlood = pOPlacement.PrepareNew(liBlood, pOTile.X, pOTile.Y, 0, -1, null);

				if (lOBlood != null)
					pOPlacement.PlaceAtFloor(lOBlood, pOTile.X, pOTile.Y, UWTileQueries.WorldToSubTile(lfWorldX, pOTile.X),
						UWTileQueries.WorldToSubTile(lfWorldZ, pOTile.Y), pOPlacement.FloorZPosAtPoint(pOTile.X, pOTile.Y, lfWorldX, lfWorldZ),
						UWWorldEdit.Arrival.Created);
			}

			bool lbRolled = UWCritterCombat.ShouldDropCorpse(pOStats.CorpseIndex, UWRandom.Next(UWRules.Current.Critter.Corpse.Roll));

			if (!lbRolled && !(pOStats.CorpseIndex > 0 && UWGameSession.Current.Game.Critter.CorpseAlways(pOLevel.LevelNumber)))
				return;

			pOPlacement.ScatterNewAround(UWCritterCombat.GetCorpseObjectId(pOStats.CorpseIndex), 0, -1, piX8, piY8,
				UWUnits.ZPosToWorld(piZ), UWScatterRules.RemainsRadius, pOTile, UWCritterCombat.GetCorpseOwner(pONpc.ID));
		}
	}
}
