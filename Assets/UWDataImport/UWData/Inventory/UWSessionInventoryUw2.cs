#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE SECOND GAME'S INVENTORY FROM THE RECORD AND BACK: the workspace read, the inventory made for the session's
    /// player and loaded from it, the carried things given their numbers in the level (RESTOREPLAYERINV), the
    /// carried light applied; and the inventory written into the record for a save.
    /// </summary>
    public sealed class UWSessionInventoryUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The service of one game session (UWGameSession.InventoryUw2).</summary>
        public UWSessionInventoryUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>
        /// The inventory of the session's second-game record made (at the start, and when the record is replaced within the
        /// session: replaced, whose numbers go back to the level first). Null without a record.
        /// </summary>
        public UWInventoryModel? Load(DataImport data, UWInventoryModel? replaced)
        {
            UWPlayerRecordUw2? file = _session.PlayerState.Record.FileUw2;

            if (file == null || data == null)
                return null;

            UWInventoryWorkspace workspace = UWInventoryWorkspace.Read(file);

            workspace.AssignPictures(data.GameData.Textures);

            UWSessionPlayer player = _session.PlayerState;
            UWSessionWorld world = _session.World;

            // A new model whenever the record is another; its carried light is the session player's light's.
            UWInventoryModel inventory = player.MakeInventory(() => world.Data, () => world.CurrentLevel);

            inventory.LoadFromSlots(file.IsLeftHanded, workspace.Equipment, workspace.Backpack,
                file.Weight);
            inventory.LightBurnedOut += light => UWObjectMechanics.Extinguish(light, data.GameData.Textures);
            player.Workspace = workspace;
            player.WorkspaceFile = file;

            // RESTOREPLAYERINV: the carried things take their numbers in the level, in the save's chain - each thing
            // before its contents (InvRestoreNexts, inv/INVSAVE.C) - then room is made if the level is full.
            UWWorldEdit edit = world.Edit;

            if (world.CurrentLevel != null && edit != null && edit.Level == world.CurrentLevel)
            {
                if (replaced != null)
                    UWCarriedSlots.ReturnSlots(edit.Level, replaced.CarriedRoots());

                UWTilePos tile = world.PlayerTile();

                edit.ArriveInLevel(workspace.Chain, world.CarriedObjectCount(), tile.X, tile.Y);
            }

            inventory.ApplyCarriedLight();

            return inventory;
        }

        /// <summary>The session's inventory written into the record it was made from (a save): the pointer's thing into the
        /// pack first; null when it went well, else what failed. Nothing for another record.</summary>
        public string? WriteInto(UWPlayerRecordUw2? file)
        {
            UWSessionPlayer player = _session.PlayerState;
            UWInventoryModel? inventory = player.Inventory;

            if (inventory == null || file == null || file != player.WorkspaceFile || player.Workspace == null)
                return null;

            // The thing on the pointer is not saved when the pack is full.
            if (inventory.CursorItem != null)
                inventory.DropCursorItemInFirstFreeBackpackSlot();

            DataImport? data = _session.World.Data;

            return UWInventoryWorkspace.WriteInto(file, inventory.GetSavegameEquipment(), inventory.Backpack,
                data != null
                    ? inventory.GetCarriedTenthStones() : file.Weight);
        }
    }
}
