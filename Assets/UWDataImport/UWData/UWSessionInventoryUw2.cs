using System.Collections.Generic;

namespace UWDataImport.UWData
{
	/// <summary>
	/// THE SECOND GAME'S INVENTORY FROM THE RECORD AND BACK (cleanup plan 2 phase G step G-f4a, 2026-12-20; the session
	/// controller's FollowRecord and WriteInventoryInto until then): the workspace read, the inventory made for the session's
	/// player and loaded from it, the carried things given their numbers in the level (RESTOREPLAYERINV, E8e, D46), the
	/// carried light applied; and the inventory written into the record for a save.
	/// </summary>
	public static class UWSessionInventoryUw2
	{
		/// <summary>
		/// The inventory of the session's second-game record made (at the start, and when the record is replaced within the
		/// session: pOReplaced, whose numbers go back to the level first). Null without a record.
		/// </summary>
		public static UWInventoryModel Load(UWGameSession pOSession, DataImport pOData, UWInventoryModel pOReplaced)
		{
			UWPlayerFile lOFile = pOSession != null ? pOSession.PlayerState.Record.FileUw2 : null;

			if (lOFile == null || pOData == null)
				return null;

			UWInventoryWorkspace lOWorkspace = UWInventoryWorkspace.Read(lOFile);

			lOWorkspace.AssignPictures(pOData.Textures);

			UWSessionPlayer lOPlayer = pOSession.PlayerState;
			UWSessionWorld lOWorld = pOSession.World;

			// A new model whenever the record is another; its carried light is the session player's light's.
			UWInventoryModel lOInventory = lOPlayer.MakeInventory(() => lOWorld.Data, () => lOWorld.CurrentLevel);

			lOInventory.LoadFromSlots(UWPlayerRecordUw2.IsLeftHanded(lOFile), lOWorkspace.Equipment, lOWorkspace.Backpack,
				UWPlayerRecordUw2.Weight(lOFile));
			lOInventory.LightBurnedOut += pOLight => UWObjectMechanics.Extinguish(pOLight, pOData.Textures);
			lOPlayer.Workspace = lOWorkspace;
			lOPlayer.WorkspaceFile = lOFile;

			// RESTOREPLAYERINV (E8e, D46): the carried things take their numbers in the level, in the save's chain - each thing
			// before its contents (InvRestoreNexts, inv/INVSAVE.C) - then room is made if the level is full.
			UWWorldEdit lOEdit = lOWorld.Edit;

			if (lOWorld.CurrentLevel != null && lOEdit != null && lOEdit.Level == lOWorld.CurrentLevel)
			{
				if (pOReplaced != null)
					UWCarriedSlots.ReturnSlots(lOEdit.Level, pOReplaced.CarriedRoots());

				UWTilePos lOTile = lOWorld.PlayerTile();

				UWLevelChangeRules.Arrive(lOEdit, lOWorkspace.Chain, lOWorld.CarriedObjectCount(), lOTile.X, lOTile.Y);
			}

			lOInventory.ApplyCarriedLight();

			return lOInventory;
		}

		/// <summary>The session's inventory written into the record it was made from (a save): the pointer's thing into the
		/// pack first; null when it went well, else what failed. Nothing for another record.</summary>
		public static string WriteInto(UWGameSession pOSession, UWPlayerFile pOFile)
		{
			UWSessionPlayer lOPlayer = pOSession != null ? pOSession.PlayerState : null;
			UWInventoryModel lOInventory = lOPlayer != null ? lOPlayer.Inventory : null;

			if (lOInventory == null || pOFile == null || pOFile != lOPlayer.WorkspaceFile || lOPlayer.Workspace == null)
				return null;

			// The thing on the pointer is not saved when the pack is full.
			if (lOInventory.CursorItem != null)
				lOInventory.DropCursorItemInFirstFreeBackpackSlot();

			UWLevel lOLevel = pOSession.World.CurrentLevel;
			DataImport lOData = pOSession.World.Data;

			return UWInventoryWorkspace.WriteInto(pOFile, lOInventory.GetSavegameEquipment(), lOInventory.Backpack,
				lOLevel != null ? lOLevel.Masterlist : null, lOPlayer.Workspace.Records,
				lOData != null && lOData.CommonObjectProperties != null
					? lOInventory.GetCarriedTenthStones(lOData.CommonObjectProperties) : UWPlayerRecordUw2.Weight(pOFile));
		}
	}
}
