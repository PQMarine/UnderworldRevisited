using System;
using System.Collections.Generic;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE PICTURE OF A LEVEL'S OBJECTS, following its data: the
    /// engine-free UWWorldEdit changes the tile lists and raises events, this builds and destroys the
    /// GameObjects for them - ObjectPlaced spawns the object through the spawner of the level build
    /// (UWObjectSpawner), ObjectRemoved destroys its picture, LevelCleared all of them. Every object
    /// it builds gets the active render path here, at the one exit (UWRenderPathHost.
    /// OnObjectSpawned): without that, everything created at runtime would stay on the old path.
    ///
    /// It owns the registry from a data object to its picture (TryGetEntity): data-driven triggers
    /// (UWTrapRules) have - unlike the player via raycast -
    /// no click hit through which they could find a UWEntityInfo for the target tile, and all
    /// objects hang flat under the object node, not grouped per tile.
    ///
    /// THE REGISTRY IS KEPT BY THE OBJECT'S SLOT in the level's list: UWSlotMap, with
    /// its rest by reference for what has no slot - the picture of a thing in flight. TryGetEntityAt
    /// answers the world's presentation members, which name an object by its index.
    ///
    /// A moved object needs nothing here: a creature's picture follows its own motion.
    ///
    /// THE SECOND GAME DRAWS NO INVISIBLE THING (do_obj, 3d/DRAWOBJ.C: ID_INVIS): its picture is built but switched off until
    /// a hack trap shows it (IUWWorldPort.ShowHidden) - the switches in the walls, the book and the sword a puzzle brings out.
    ///
    /// One per level build; UWLevelPicture makes it with the object node and attaches it to the
    /// level's UWWorldEdit.
    /// </summary>
    public sealed class UWWorldView
    {
        private readonly Transform _objectRoot;

        private readonly UWObjectSpawner _spawner;

        private readonly Action<GameObject> _applyRenderMode;

        private readonly bool _hidesInvisible;

        /// <summary>The pictures under the slot of their object.</summary>
        private readonly UWSlotMap<UWEntityInfo> _bySlot = new UWSlotMap<UWEntityInfo>();

        private UWWorldEdit _edit;

        /// <summary>The level whose list gives the slots: the one this view follows.</summary>
        private UWLevel Level
        {
            get { return _edit != null ? _edit.Level : null; }
        }

        /// <summary>The pictures kept under a slot, and those kept by reference (their object has none).</summary>
        public int BySlotCount => _bySlot.SlotCount;

        public int WithoutSlotCount => _bySlot.RestCount;

        /// <summary>Whether the object's picture is kept under the slot the object holds in the level's list now - for
        /// the smoke run's guard: every lying object's is.</summary>
        public bool IsKeptBySlot(UWObject data)
        {
            return _bySlot.IsKeptBySlot(Level, data);
        }

        /// <param name="spawner">The spawner of the level build: ONE per build, as a new one for every dropped item, every blood
        /// stain, every projectile would have its own quad cache, so a new mesh per object that is never released.</param>
        /// <param name="applyRenderMode">Puts a freshly built node on the active render path.</param>
        /// <param name="hidesInvisible">Whether the game draws no thing with the invisible bit.</param>
        public UWWorldView(Transform objectRoot, UWObjectSpawner spawner, Action<GameObject> applyRenderMode, bool hidesInvisible)
        {
            _objectRoot = objectRoot;
            _spawner = spawner;
            _applyRenderMode = applyRenderMode;
            _hidesInvisible = hidesInvisible;
        }

        /// <summary>The node every object's picture hangs under.</summary>
        public Transform ObjectRoot
        {
            get { return _objectRoot; }
        }

        /// <summary>Follows the changes of this level's data from now on (and no other's).</summary>
        public void Attach(UWWorldEdit edit)
        {
            Detach();

            _edit = edit;

            if (_edit == null)
                return;

            _edit.ObjectPlaced += OnPlaced;
            _edit.ObjectRemoved += OnRemoved;
            _edit.LevelCleared += OnCleared;
        }

        public void Detach()
        {
            if (_edit == null)
                return;

            _edit.ObjectPlaced -= OnPlaced;
            _edit.ObjectRemoved -= OnRemoved;
            _edit.LevelCleared -= OnCleared;
            _edit = null;
        }

        /// <summary>Another build's view follows: the level's changes are its, and the quads of this build go.</summary>
        public void Leave()
        {
            Detach();
            _spawner.DestroyCachedMeshes();
        }

        /// <summary>After the level build: the pictures it drew, the invisible ones switched off.</summary>
        public void TakeLevel()
        {
            RebuildRegistry();

            foreach (UWTile tile in Level.TileData)
            {
                if (tile == null || tile.ObjectsInTile == null)
                    continue;

                foreach (UWObject obj in tile.ObjectsInTile)
                    HideInvisible(obj);
            }
        }

        /// <summary>A thing with the invisible bit (IsHidden) loses its picture until the bit is cleared; a creature keeps
        /// it.</summary>
        private void HideInvisible(UWObject obj)
        {
            if (_hidesInvisible && obj != null && obj.IsHidden && !(obj is UWNpc) && TryGetEntity(obj, out UWEntityInfo entity) && entity != null)
                entity.gameObject.SetActive(false);
        }

        // ------------------------------------------------- The registry

        /// <summary>Every picture under the object node with its data, built anew - after the level
        /// build and after objects were caught up in a tile.</summary>
        private void RebuildRegistry()
        {
            _bySlot.Clear();

            if (_objectRoot == null)
                return;

            List<KeyValuePair<UWObject, UWEntityInfo>> all = new List<KeyValuePair<UWObject, UWEntityInfo>>();

            foreach (UWEntityInfo entity in _objectRoot.GetComponentsInChildren<UWEntityInfo>(true))
            {
                if (entity.ObjectData != null)
                    all.Add(new KeyValuePair<UWObject, UWEntityInfo>(entity.ObjectData, entity));
            }

            _bySlot.SetAll(Level, all);
        }

        /// <summary>The picture of a data object (the door trap finds the door's GameObject for a
        /// UWObject found via the target tile, without a player click hit) - by the object's slot in
        /// the level's list.</summary>
        public bool TryGetEntity(UWObject data, out UWEntityInfo entity)
        {
            return _bySlot.TryGet(Level, data, out entity);
        }

        /// <summary>The picture of the object with this index in the level's list - for the
        /// world's presentation members.</summary>
        public bool TryGetEntityAt(int index, out UWEntityInfo entity)
        {
            return _bySlot.TryGetAt(Level, index, out entity);
        }

        /// <summary>Whether a live picture of the object is registered.</summary>
        public bool Holds(UWObject data)
        {
            return TryGetEntity(data, out UWEntityInfo entity) && entity != null;
        }

        /// <summary>All pictures with their data. Also disabled ones, so that
        /// nothing currently hidden slips through.</summary>
        public UWEntityInfo[] GetWorldEntities()
        {
            return _objectRoot != null
                ? _objectRoot.GetComponentsInChildren<UWEntityInfo>(true)
                : new UWEntityInfo[0];
        }

        /// <summary>Into the registry: every UWEntityInfo below a freshly built node. Otherwise after
        /// a conversation nobody finds the newly created creature, and it never reads its new
        /// attitude: Garamon would stay friendly instead of mellow.</summary>
        private void Register(Transform spawned)
        {
            if (spawned == null)
                return;

            foreach (UWEntityInfo entity in spawned.GetComponentsInChildren<UWEntityInfo>(true))
            {
                if (entity.ObjectData != null)
                    _bySlot.Set(Level, entity.ObjectData, entity);
            }
        }

        // ------------------------------------------------- Building

        /// <summary>The active render path for everything added under the object node since
        /// childCountBefore - the one exit every runtime picture passes.</summary>
        private void ApplyRenderModeFrom(int childCountBefore)
        {
            if (_objectRoot == null || _applyRenderMode == null)
                return;

            for (int child = childCountBefore; child < _objectRoot.childCount; child++)
                _applyRenderMode(_objectRoot.GetChild(child).gameObject);
        }

        /// <summary>
        /// Builds the pictures of the objects a tile's list already holds - for a tile that was
        /// solid at the level build (the spawner skips those; behind the secret wall on level 3,
        /// tile 48/54, a secret door would otherwise stay invisible). ONLY for such tiles, or the
        /// visible objects would be built a second time.
        /// </summary>
        public void SpawnTileObjects(int tileX, int tileZ)
        {
            UWTile tile = Level != null ? Level.GetTile(tileX, tileZ) : null;

            if (_objectRoot == null || tile == null || tile.TileType == UWTile.TileTypeEnum.solid || tile.ObjectsInTile == null
                || tile.ObjectsInTile.Count == 0)
                return;

            // Via a copy: a spawner can add something to the tile list.
            UWObject[] objects = tile.ObjectsInTile.ToArray();

            int childCountBefore = _objectRoot.childCount;

            // A TILE THAT WAS OPEN BEFORE keeps its pictures (level 72: an oscillator closes
            // its square at height 16 and opens it again, and every opening would draw the bones and the blood a second time,
            // the old copy hanging at the height it closed at): only what has no picture yet is drawn.
            foreach (UWObject obj in objects)
            {
                if (Holds(obj))
                    continue;

                _spawner.SpawnSingleObject(tileX, tileZ, tile, obj, _objectRoot);
            }

            ApplyRenderModeFrom(childCountBefore);
            RebuildRegistry();

            foreach (UWObject obj in objects)
                HideInvisible(obj);
        }

        /// <summary>
        /// A model of its own at a free world point (UWObjectSpawner.SpawnModelAt), on the active render path, for what flies: in
        /// no tile list and not registered. Null when the model does not load.
        /// </summary>
        public GameObject SpawnModel(UWObject obj, int modelIndex, Vector3 at, Quaternion rotation)
        {
            int childCountBefore = _objectRoot.childCount;
            GameObject spawned = _spawner.SpawnModelAt(obj, modelIndex, at, rotation, _objectRoot);

            ApplyRenderModeFrom(childCountBefore);

            return spawned;
        }

        /// <summary>
        /// The picture of an object that is in no tile list - a flying projectile, an effect: drawn
        /// as if appended to tile (x, z)'s list (UWObjectSpawner.SpawnUnlistedObject), on the
        /// active render path, registered when register. Returns the new nodes (normally one).
        /// </summary>
        public List<GameObject> SpawnUnlisted(UWObject obj, int tileX, int tileZ, UWTile tile, bool register)
        {
            List<GameObject> spawned = new List<GameObject>();

            if (_objectRoot == null || obj == null)
                return spawned;

            int childCountBefore = _objectRoot.childCount;

            _spawner.SpawnUnlistedObject(tileX, tileZ, tile, obj, _objectRoot);

            ApplyRenderModeFrom(childCountBefore);

            for (int child = childCountBefore; child < _objectRoot.childCount; child++)
                spawned.Add(_objectRoot.GetChild(child).gameObject);

            if (register && spawned.Count > 0)
                Register(spawned[spawned.Count - 1].transform);

            return spawned;
        }

        /// <summary>The picture of a listed object built anew after its kind or its fields changed (the second game's
        /// hack traps): the old node goes, the spawner draws it again at its place in its tile. False when it
        /// had none.</summary>
        public bool Redraw(UWObject obj)
        {
            if (obj == null || !TryGetEntity(obj, out UWEntityInfo entity) || entity == null)
                return false;

            OnRemoved(obj);
            OnPlaced(obj, obj.TileX, obj.TileY);

            return true;
        }

        // ------------------------------------------------- The events of UWWorldEdit

        private void OnPlaced(UWObject obj, int tileX, int tileZ)
        {
            if (_objectRoot == null || _edit == null || _edit.Level == null)
                return;

            int childCountBefore = _objectRoot.childCount;

            _spawner.SpawnSingleObject(tileX, tileZ, _edit.Level.GetTile(tileX, tileZ), obj, _objectRoot);

            // SpawnSingleObject always appends new objects as the last child via SetParent - no
            // return value on the actual spawn path is needed to get at the freshly created
            // GameObject.
            Transform spawned = _objectRoot.childCount > childCountBefore
                ? _objectRoot.GetChild(_objectRoot.childCount - 1)
                : null;

            ApplyRenderModeFrom(childCountBefore);
            Register(spawned);
            HideInvisible(obj);
        }

        private void OnRemoved(UWObject obj)
        {
            if (!TryGetEntity(obj, out UWEntityInfo entity))
                return;

            if (entity != null)
                UnityEngine.Object.Destroy(entity.gameObject);

            _bySlot.Remove(Level, obj);
        }

        private void OnCleared()
        {
            if (_objectRoot != null)
            {
                for (int child = _objectRoot.childCount - 1; child >= 0; child--)
                    UnityEngine.Object.Destroy(_objectRoot.GetChild(child).gameObject);
            }

            _bySlot.Clear();
        }
    }
}
