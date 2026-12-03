using System;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// THE PICTURE OF A LEVEL'S OBJECTS, following its data (cleanup step 2.12, 2026-10-12): the
/// engine-free UWWorldEdit changes the tile lists and raises events, this builds and destroys the
/// GameObjects for them - ObjectPlaced spawns the object through the spawner of the level build
/// (UWObjectSpawner), ObjectRemoved destroys its picture, LevelCleared all of them. Every object
/// it builds gets the active render path here, at the one exit (UWRenderPathHost.
/// OnObjectSpawned): without that, everything created at runtime stayed on the old path -
/// visible because it was the only thing the player light fell on.
///
/// It owns the registry from a data object to its picture (TryGetEntity), which UWLevelLoader
/// kept until then: data-driven triggers (UWTriggerSystem) have - unlike the player via raycast -
/// no click hit through which they could find a UWEntityInfo for the target tile, and all
/// objects hang flat under the object node, not grouped per tile.
///
/// THE REGISTRY IS KEPT BY THE OBJECT'S SLOT in the level's list (cleanup plan 2, phase D2 step W13e,
/// 2026-12-03, decision D17; a dictionary by the object's reference until then): UWSlotMap, with
/// its rest by reference for what has no slot - the picture of a thing in flight. TryGetEntityAt
/// answers the world's presentation members, which name an object by its index.
///
/// A moved object needs nothing here: a creature's picture follows its own motion.
///
/// One per level build; UWLevelLoader makes it with the object node and attaches it to the
/// level's UWWorldEdit.
/// </summary>
public sealed class UWWorldView
{
    private readonly Transform mOObjectRoot;

    private readonly Func<UWObjectSpawner> mFSpawner;

    private readonly Action<GameObject> mOApplyRenderMode;

    /// <summary>The pictures under the slot of their object (W13e).</summary>
    private readonly UWSlotMap<UWEntityInfo> mOBySlot = new UWSlotMap<UWEntityInfo>();

    private UWWorldEdit mOEdit;

    /// <summary>The level whose list gives the slots: the one this view follows.</summary>
    private UWLevel fLevel
    {
        get { return mOEdit != null ? mOEdit.Level : null; }
    }

    /// <summary>The pictures kept under a slot, and those kept by reference (their object has none).</summary>
    public int BySlotCount => mOBySlot.SlotCount;

    public int WithoutSlotCount => mOBySlot.RestCount;

    /// <summary>Whether the object's picture is kept under the slot the object holds in the level's list now - for
    /// the guard (UWWorld.CheckSlotTables): every lying object's is.</summary>
    public bool IsKeptBySlot(UWObject pOData)
    {
        return mOBySlot.IsKeptBySlot(fLevel, pOData);
    }

    /// <param name="pFSpawner">The spawner of the level build (UWLevelLoader keeps one per build
    /// and renews it when atlas or materials change).</param>
    /// <param name="pOApplyRenderMode">Puts a freshly built node on the active render path.</param>
    public UWWorldView(Transform pOObjectRoot, Func<UWObjectSpawner> pFSpawner, Action<GameObject> pOApplyRenderMode)
    {
        mOObjectRoot = pOObjectRoot;
        mFSpawner = pFSpawner;
        mOApplyRenderMode = pOApplyRenderMode;
    }

    /// <summary>The node every object's picture hangs under.</summary>
    public Transform ObjectRoot
    {
        get { return mOObjectRoot; }
    }

    /// <summary>Follows the changes of this level's data from now on (and no other's).</summary>
    public void Attach(UWWorldEdit pOEdit)
    {
        Detach();

        mOEdit = pOEdit;

        if (mOEdit == null)
            return;

        mOEdit.ObjectPlaced += fOnPlaced;
        mOEdit.ObjectRemoved += fOnRemoved;
        mOEdit.LevelCleared += fOnCleared;
    }

    public void Detach()
    {
        if (mOEdit == null)
            return;

        mOEdit.ObjectPlaced -= fOnPlaced;
        mOEdit.ObjectRemoved -= fOnRemoved;
        mOEdit.LevelCleared -= fOnCleared;
        mOEdit = null;
    }

    // ------------------------------------------------- The registry

    /// <summary>Every picture under the object node with its data, built anew - after the level
    /// build and after objects were caught up in a tile.</summary>
    public void RebuildRegistry()
    {
        mOBySlot.Clear();

        if (mOObjectRoot == null)
            return;

        List<KeyValuePair<UWObject, UWEntityInfo>> lOAll = new List<KeyValuePair<UWObject, UWEntityInfo>>();

        foreach (UWEntityInfo lOEntity in mOObjectRoot.GetComponentsInChildren<UWEntityInfo>(true))
        {
            if (lOEntity.ObjectData != null)
                lOAll.Add(new KeyValuePair<UWObject, UWEntityInfo>(lOEntity.ObjectData, lOEntity));
        }

        mOBySlot.SetAll(fLevel, lOAll);
    }

    /// <summary>The picture of a data object (the door trap finds the door's GameObject for a
    /// UWObject found via the target tile, without a player click hit) - by the object's slot in
    /// the level's list.</summary>
    public bool TryGetEntity(UWObject pOData, out UWEntityInfo pOEntity)
    {
        return mOBySlot.TryGet(fLevel, pOData, out pOEntity);
    }

    /// <summary>The picture of the object with this index in the level's list (W13e) - for the
    /// world's presentation members.</summary>
    public bool TryGetEntityAt(int piIndex, out UWEntityInfo pOEntity)
    {
        return mOBySlot.TryGetAt(fLevel, piIndex, out pOEntity);
    }

    /// <summary>Whether a live picture of the object is registered.</summary>
    public bool Holds(UWObject pOData)
    {
        return TryGetEntity(pOData, out UWEntityInfo lOEntity) && lOEntity != null;
    }

    /// <summary>All pictures with their data - for UWWorldSync. Also disabled ones, so that
    /// nothing currently hidden slips through.</summary>
    public UWEntityInfo[] GetWorldEntities()
    {
        return mOObjectRoot != null
            ? mOObjectRoot.GetComponentsInChildren<UWEntityInfo>(true)
            : new UWEntityInfo[0];
    }

    /// <summary>Into the registry: every UWEntityInfo below a freshly built node. Otherwise after
    /// a conversation nobody finds the newly created creature, and it never reads its new
    /// attitude: Garamon stayed friendly instead of mellow (per user, compared with SAVE4,
    /// 2026-09-13).</summary>
    private void fRegister(Transform pOSpawned)
    {
        if (pOSpawned == null)
            return;

        foreach (UWEntityInfo lOEntity in pOSpawned.GetComponentsInChildren<UWEntityInfo>(true))
        {
            if (lOEntity.ObjectData != null)
                mOBySlot.Set(fLevel, lOEntity.ObjectData, lOEntity);
        }
    }

    // ------------------------------------------------- Building

    /// <summary>The active render path for everything added under the object node since
    /// piChildCountBefore - the one exit every runtime picture passes.</summary>
    public void ApplyRenderModeFrom(int piChildCountBefore)
    {
        if (mOObjectRoot == null || mOApplyRenderMode == null)
            return;

        for (int liChild = piChildCountBefore; liChild < mOObjectRoot.childCount; liChild++)
            mOApplyRenderMode(mOObjectRoot.GetChild(liChild).gameObject);
    }

    /// <summary>
    /// Builds the pictures of the objects a tile's list already holds - for a tile that was
    /// solid at the level build (the spawner skips those; behind the secret wall on level 3,
    /// tile 48/54, a secret door would otherwise stay invisible). ONLY for such tiles, or the
    /// visible objects would be built a second time. Returns how many objects were handed to
    /// the spawner.
    /// </summary>
    public int SpawnTileObjects(int piTileX, int piTileZ, UWTile pOTile)
    {
        if (mOObjectRoot == null || pOTile == null || pOTile.ObjectsInTile == null)
            return 0;

        UWObjectSpawner lOSpawner = mFSpawner();

        // Via a copy: a spawner can add something to the tile list.
        UWObject[] lOObjects = pOTile.ObjectsInTile.ToArray();

        int liChildCountBefore = mOObjectRoot.childCount;
        int liSpawned = 0;

        // A TILE THAT WAS OPEN BEFORE keeps its pictures (found 2026-11-15, per user on level 72: an oscillator closes
        // its square at height 16 and opens it again, and every opening drew the bones and the blood a second time,
        // the old copy hanging at the height it closed at): only what has no picture yet is drawn.
        foreach (UWObject lOObject in lOObjects)
        {
            if (Holds(lOObject))
                continue;

            lOSpawner.SpawnSingleObject(piTileX, piTileZ, pOTile, lOObject, mOObjectRoot);
            liSpawned++;
        }

        ApplyRenderModeFrom(liChildCountBefore);
        RebuildRegistry();

        return liSpawned;
    }

    /// <summary>
    /// The picture of an object that is in no tile list - a flying projectile, an effect: drawn
    /// as if appended to tile (x, z)'s list (UWObjectSpawner.SpawnUnlistedObject), on the
    /// active render path, registered when pbRegister. Returns the new nodes (normally one).
    /// </summary>
    public List<GameObject> SpawnUnlisted(UWObject pOObject, int piTileX, int piTileZ, UWTile pOTile, bool pbRegister)
    {
        List<GameObject> lONew = new List<GameObject>();

        if (mOObjectRoot == null || pOObject == null)
            return lONew;

        int liChildCountBefore = mOObjectRoot.childCount;

        mFSpawner().SpawnUnlistedObject(piTileX, piTileZ, pOTile, pOObject, mOObjectRoot);

        ApplyRenderModeFrom(liChildCountBefore);

        for (int liChild = liChildCountBefore; liChild < mOObjectRoot.childCount; liChild++)
            lONew.Add(mOObjectRoot.GetChild(liChild).gameObject);

        if (pbRegister && lONew.Count > 0)
            fRegister(lONew[lONew.Count - 1].transform);

        return lONew;
    }

    /// <summary>The picture of a listed object built anew after its kind or its fields changed (the second game's
    /// hack traps, G3 part H6c): the old node goes, the spawner draws it again at its place in its tile. False when it
    /// had none.</summary>
    public bool Redraw(UWObject pOObject, int piTileX, int piTileZ)
    {
        if (pOObject == null || !TryGetEntity(pOObject, out UWEntityInfo lOEntity) || lOEntity == null)
            return false;

        fOnRemoved(pOObject);
        fOnPlaced(pOObject, piTileX, piTileZ);

        return true;
    }

    // ------------------------------------------------- The events of UWWorldEdit

    private void fOnPlaced(UWObject pOObject, int piTileX, int piTileZ)
    {
        if (mOObjectRoot == null || mOEdit == null || mOEdit.Level == null)
            return;

        int liChildCountBefore = mOObjectRoot.childCount;

        mFSpawner().SpawnSingleObject(piTileX, piTileZ, mOEdit.Level.GetTile(piTileX, piTileZ), pOObject, mOObjectRoot);

        // SpawnSingleObject always appends new objects as the last child via SetParent - no
        // return value on the actual spawn path is needed to get at the freshly created
        // GameObject.
        Transform lOSpawned = mOObjectRoot.childCount > liChildCountBefore
            ? mOObjectRoot.GetChild(mOObjectRoot.childCount - 1)
            : null;

        ApplyRenderModeFrom(liChildCountBefore);
        fRegister(lOSpawned);
    }

    private void fOnRemoved(UWObject pOObject)
    {
        if (!TryGetEntity(pOObject, out UWEntityInfo lOEntity))
            return;

        if (lOEntity != null)
            UnityEngine.Object.Destroy(lOEntity.gameObject);

        mOBySlot.Remove(fLevel, pOObject);
    }

    private void fOnCleared()
    {
        if (mOObjectRoot != null)
        {
            for (int liChild = mOObjectRoot.childCount - 1; liChild >= 0; liChild--)
                UnityEngine.Object.Destroy(mOObjectRoot.GetChild(liChild).gameObject);
        }

        mOBySlot.Clear();
    }
}
