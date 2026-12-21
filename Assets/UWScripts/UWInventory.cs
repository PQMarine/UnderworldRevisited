using System;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

/// <summary>
/// The player's inventory on the Unity side. The data and rules - equipment slots, backpack,
/// pointer item, containers, stacking, combining, weight, burning down - live engine-free in
/// UWInventoryModel (since 2026-09-17, P2 of the engine separation). This component owns one,
/// forwards the API unchanged, drives the burn tick with Unity's clock, sets the carried light
/// and handles what touches the world: dropping the pointer item into it and picking things up
/// from it.
///
/// Sits on the same GameObject as Interaction (created from there via AddComponent when needed,
/// see Interaction.Awake) - no manual wiring in the scene required.
/// </summary>
public class UWInventory : MonoBehaviour
{
    public const int BackpackSize = UWInventoryModel.BackpackSize;

    public const int ContainerSlotCount = UWInventoryModel.ContainerSlotCount;

    private UWLevelLoader mOLevelLoader;

    private UWInventoryModel mOModel;

    // The light sources burn on the player tick since 2026-09-24 (UWCharacter.fTickGameClock ->
    // UWInventoryModel.BurnTick); the own 25-second clock that was fitted to the torch measurement
    // of 2026-09-05 is gone - 21 seconds with the torch's rate of 3 fit that measurement as well.

    /// <summary>The engine-free inventory.</summary>
    public UWInventoryModel Model
    {
        get
        {
            fEnsureModel();
            return mOModel;
        }
    }

    private void Awake()
    {
        fEnsureModel();
    }

    /// <summary>
    /// The first game's inventory to the current session's player (phase E step E2a, 2026-12-04): by the character's Init
    /// before its vitals begin, and again by the loader once its UI is set up (UWFrontEndUw1.fInitialiseUi) - its carried
    /// light is the session player's light's from then on (G-f2). This component's Start handed it over too until G-f2,
    /// which before the session began was the last scene's. Not in the second game, whose inventory the session player
    /// makes (UWSessionControllerUw2).
    /// </summary>
    /// <summary>
    /// THE SESSION MADE IT (cleanup plan 2 G-f4a, 2026-12-20): a game's start makes the first game's inventory on the session
    /// player and loads it (UWSessionStart.StartFirstGame); this component shows and drives that one from the character's
    /// Init on. Without a start (the launch's main menu) it keeps its own, which HandToSession gives the session.
    /// </summary>
    public void TakeSessionModel()
    {
        UWInventoryModel lOModel = UWGameSession.Current != null ? UWGameSession.Current.PlayerState.Inventory : null;

        if (lOModel == null || UnderworldRevisited.UWSettings.Game.Game == UWGame.Uw2)
            return;

        mOLevelLoader = UWScene.LevelLoader;
        mOModel = lOModel;
    }

    public void HandToSession()
    {
        if (UnderworldRevisited.UWSettings.Game.Game != UWGame.Uw2)
            UWGameSession.Current.PlayerState.TakeInventory(Model);
    }

    private void fEnsureModel()
    {
        if (mOModel != null)
            return;

        mOLevelLoader = UWScene.LevelLoader;

        mOModel = new UWInventoryModel(
            () => mOLevelLoader != null ? mOLevelLoader.UWDataImporter : null,
            () => mOLevelLoader != null ? mOLevelLoader.CurrentLevel : null);
    }

    // ------------------------------------------------- State

    public UWObject[] EquipSlots => Model.EquipSlots;

    public UWObject[] Backpack => Model.Backpack;

    public UWArmorItemMap.BodySlot MainHandSlot => Model.MainHandSlot;

    public bool IsLeftHanded
    {
        get { return Model.IsLeftHanded; }
        set { Model.IsLeftHanded = value; }
    }

    public UWObject CursorItem => Model.CursorItem;

    public UWObject OpenContainer => Model.OpenContainer;

    public UWObject ParentContainer => Model.ParentContainer;

    public int ContainerScrollOffset => Model.ContainerScrollOffset;

    public int WeightOffsetTenthStones => Model.WeightOffsetTenthStones;

    public bool CanDecreaseContainerScrollOffset => Model.CanDecreaseContainerScrollOffset;

    public bool CanIncreaseContainerScrollOffset => Model.CanIncreaseContainerScrollOffset;

    public event Action InventoryChanged
    {
        add { Model.InventoryChanged += value; }
        remove { Model.InventoryChanged -= value; }
    }

    public event Action<UWObject> LightBurnedOut
    {
        add { Model.LightBurnedOut += value; }
        remove { Model.LightBurnedOut -= value; }
    }

    // ------------------------------------------------- Forwarded rules

    public int GetCarriedTenthStones(UWCommonObjectProperties pOProperties) { return Model.GetCarriedTenthStones(pOProperties); }

    public bool CanCarry(UWObject pOItem, int piCount = 0) { return Model.CanCarry(pOItem, piCount); }

    public void LoadFromPlayerData(UWPlayerData pOPlayer) { Model.LoadFromPlayerData(pOPlayer); }

    public bool IsInHandSlot(UWObject pOItem) { return Model.IsInHandSlot(pOItem); }

    public void NotifyChanged() { Model.NotifyChanged(); }

    public void ClearAll() { Model.ClearAll(); }

    public void ApplyCarriedLight() { Model.ApplyCarriedLight(); }

    public UWObject[] GetSavegameEquipment() { return Model.GetSavegameEquipment(); }

    public bool TakeFromStack(UWObject pOSource, int piCount) { return Model.TakeFromStack(pOSource, piCount); }

    public bool TryPlaceInFreeHandSlot(UWObject pOItem) { return Model.TryPlaceInFreeHandSlot(pOItem); }

    public bool TryConsumeOne(UWObject pOItem) { return Model.TryConsumeOne(pOItem); }

    public UWObject GetEquipped(UWArmorItemMap.BodySlot peSlot) { return Model.GetEquipped(peSlot); }

    public bool TryAddToBackpack(UWObject pOItem) { return Model.TryAddToBackpack(pOItem); }

    public void RemoveFromBackpack(int piSlot) { Model.RemoveFromBackpack(piSlot); }

    public void RemoveFromEquip(UWArmorItemMap.BodySlot peSlot) { Model.RemoveFromEquip(peSlot); }

    public void RemoveFromContainer(int piSlot) { Model.RemoveFromContainer(piSlot); }

    public void BeginDragFromBackpack(int piSlot) { Model.BeginDragFromBackpack(piSlot); }

    public void BeginDragFromEquip(UWArmorItemMap.BodySlot peSlot) { Model.BeginDragFromEquip(peSlot); }

    public bool TryStackInto(UWObject pOTarget) { return Model.TryStackInto(pOTarget); }

    public static bool CanStack(UWObject pOFirst, UWObject pOSecond, UWCommonObjectProperties pOProperties = null) { return UWInventoryModel.CanStack(pOFirst, pOSecond, pOProperties); }

    public bool TryCombineInto(UWObject pOTarget) { return Model.TryCombineInto(pOTarget); }

    public bool DropCursorItemInBackpack(int piSlot) { return Model.DropCursorItemInBackpack(piSlot); }

    public bool DropCursorItemInFirstFreeBackpackSlot() { return Model.DropCursorItemInFirstFreeBackpackSlot(); }

    public bool DropCursorItemInEquip(UWArmorItemMap.BodySlot peSlot, bool pbIntoContainerThere = true)
    {
        return Model.DropCursorItemInEquip(peSlot, pbIntoContainerThere);
    }

    public IEnumerable<UWObject> EnumerateAll() { return Model.EnumerateAll(); }

    public bool RemoveItem(UWObject pOItem) { return Model.RemoveItem(pOItem); }

    public void BeginDragFromExternal(UWObject pOItem) { Model.BeginDragFromExternal(pOItem); }

    public UWObject TakeCursorItem() { return Model.TakeCursorItem(); }

    public bool ReturnCursorItem(UWCursorOrigin pOOrigin, UWInventoryModel.ReturnEnum peWay)
    {
        return Model.ReturnCursorItem(pOOrigin, peWay);
    }

    public bool TryEquip(UWObject pOItem, UWArmorItemMap.BodySlot peSlot, out UWObject pODisplaced)
    {
        return Model.TryEquip(pOItem, peSlot, out pODisplaced);
    }

    public bool TryAutoEquip(UWObject pOItem) { return Model.TryAutoEquip(pOItem); }

    public bool TryUnequip(UWArmorItemMap.BodySlot peSlot) { return Model.TryUnequip(peSlot); }

    public bool TryUnequipAnywhere(UWArmorItemMap.BodySlot peSlot) { return Model.TryUnequipAnywhere(peSlot); }

    public bool TryStoreAnywhere(UWObject pOItem) { return Model.TryStoreAnywhere(pOItem); }

    public bool DropCursorItemAnywhere() { return Model.DropCursorItemAnywhere(); }

    public bool TryOpenContainer(UWObject pOContainer) { return Model.TryOpenContainer(pOContainer); }

    public void CloseContainer() { Model.CloseContainer(); }

    public void CloseAllContainers() { Model.CloseAllContainers(); }

    public bool DropCursorItemIntoContainerItem(UWObject pOContainer) { return Model.DropCursorItemIntoContainerItem(pOContainer); }

    public UWObject GetContainerItem(int piSlot) { return Model.GetContainerItem(piSlot); }

    public void BeginDragFromContainer(int piSlot) { Model.BeginDragFromContainer(piSlot); }

    public bool DropCursorItemInContainer(int piSlot) { return Model.DropCursorItemInContainer(piSlot); }

    public void BeginDragFromContainerItem(UWObject pOContainer, int piIndex) { Model.BeginDragFromContainerItem(pOContainer, piIndex); }

    public bool DropCursorItemInContainerAt(UWObject pOContainer, int piIndex) { return Model.DropCursorItemInContainerAt(pOContainer, piIndex); }

    public bool InsertCursorItemInContainer(UWObject pOContainer, int piIndex) { return Model.InsertCursorItemInContainer(pOContainer, piIndex); }

    /// <summary>Why the last attempt to put something into a container failed, see
    /// UWContainerCapacity.</summary>
    public UWContainerCapacity.ResultEnum LastContainerRejection => Model.LastContainerRejection;

    /// <summary>The container of the last rejection, for the message.</summary>
    public UWObject LastContainerRejectionContainer => Model.LastContainerRejectionContainer;

    public void ScrollContainer(int piDelta) { Model.ScrollContainer(piDelta); }

    // ------------------------------------------------- The world

    /// <summary>
    /// Drops the item at the pointer into the 3D world (original: release outside the backpack/
    /// paperdoll). False if nothing hangs at the pointer, no level is loaded, or the target tile is
    /// invalid (see UWLevelLoader.SpawnDroppedObject - solid, or with pbRequireFlatFloor
    /// sloped/diagonal). A throw goes through UWPlayerThrow and the motion core instead.
    /// </summary>
    /// <summary>
    /// UWInventoryModel.GiveToPlayer with its floor case presented: a thing that neither the
    /// pointer nor the backpack takes lies down at the player's feet, as the dead player's held
    /// item does (UWDeath). False only when nothing could be given at all - no item, or no
    /// level to lay it in.
    /// </summary>
    public bool GiveToPlayer(UWObject pOItem, bool pbPreferBags)
    {
        if (pOItem == null)
            return false;

        if (Model.GiveToPlayer(pOItem, pbPreferBags) != UWInventoryModel.GiveOutcome.Floor)
            return true;

        UWPlayerMotion lOMotion = UWSessionPlayer.Current != null ? UWSessionPlayer.Current.Motion : null;

        if (mOLevelLoader == null || lOMotion == null)
            return false;

        // The player's place in the game (G-c3, the motion core's params), not the drawn transform.
        Vector3 lOPlace = new Vector3(UWUnits.OriginalToWorldAxis(lOMotion.Params.X), 0f, UWUnits.OriginalToWorldAxis(lOMotion.Params.Y));
        Vector3 lOFloor = new Vector3(lOPlace.x, mOLevelLoader.GetFloorHeightAt(lOPlace), lOPlace.z);

        // Put down at the feet, at the tail of the tile's list (ReturnObject's Obj_AddEnd).
        return mOLevelLoader.SpawnDroppedObject(pOItem, lOFloor, false, UWWorldEdit.Arrival.PutDown);
    }

    public bool DropCursorItemInWorld(Vector3 pOWorldPosition, bool pbRequireFlatFloor, int? piHeading = null,
        int piRestZPos = -1)
    {
        if (CursorItem == null || mOLevelLoader == null)
            return false;

        // ReturnObject's Obj_AddEnd: at the tail of the tile's list (2026-10-18). piRestZPos: what can_place stood it on
        // (UWMobileWorld.FindDropSpot), -1 for the floor.
        if (!mOLevelLoader.SpawnDroppedObject(CursorItem, pOWorldPosition, pbRequireFlatFloor, UWWorldEdit.Arrival.PutDown,
                piHeading, true, true, piRestZPos))
            return false;

        Model.ReleaseCursorItem();
        return true;
    }
}
