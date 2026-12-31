using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE LEVEL AS IT IS DRAWN, on the level object: its geometry, built from the tile data and mended where a lever, a plate or
    /// a trap changed the tiles, and the pictures of its objects (UWWorldView, one per build). The level itself is the core's;
    /// UWLevelPort hands its steps on. The materials are UWLevelMaterials', the pictures that belong to no tile
    /// UWEffectPictures'.
    /// </summary>
    public sealed class UWLevelPicture : UWSceneBehaviour, IUWTickLoop
    {
        private GameObject _levelRoot;

        /// <summary>The pictures of the level's objects, following its data; null before a level is drawn.</summary>
        public UWWorldView Objects { get; private set; }

        /// <summary>The marks of the laid Runes of Warding.</summary>
        public UWWardRuneMarks WardRunes { get; private set; }

        /// <summary>
        /// Counts every build and rebuild of the level's geometry (EnterLevel, RebuildGeometry), the
        /// one exit after the tiles changed (a terrain trap, a lever). The palette path's sweep mask
        /// reads the tile types, so it is built again when this moves (UWSweepMaskDriver); a standing eye
        /// does not rebuild it.
        /// </summary>
        public int GeometryRevision { get; private set; }

        /// <summary>The game tick runs this loop's stage.</summary>
        protected override void Entered()
        {
            Scene.Stages.Join(this, UWTickStage.Doors);
            WardRunes = new UWWardRuneMarks(Scene);
        }

        private void OnDestroy()
        {
            WardRunes?.Dispose();
        }

        // ------------------------------------------------- The pictures of the objects

        /// <summary>All world objects of the current level with their data. Also
        /// disabled ones, so that nothing currently hidden slips through.</summary>
        public UWEntityInfo[] GetWorldEntities()
        {
            return Objects != null ? Objects.GetWorldEntities() : new UWEntityInfo[0];
        }

        private void DrawObjects(Transform parent)
        {
            GameObject objectRoot = new GameObject("Objects");
            objectRoot.transform.SetParent(parent, false);

            // The view of the last build and its cached quads go.
            if (Objects != null)
                Objects.Leave();

            // THE LEVEL IS THE CORE'S: the creatures, the things' bodies and the
            // doors are made by the core's build (UWLevelBuild) before this; the spawner draws the pictures and binds them to what
            // the core made.
            // The doors register their planes while they are spawned (UWOwnTile.ClearDoors).
            UWObjectSpawner spawner = new UWObjectSpawner(Scene);

            UWOwnTile.ClearDoors();
            spawner.Spawn(Scene.Level, objectRoot.transform);
            UWOwnTile.ApplyDoors();

            if (spawner.UnresolvedCount > 0)
                Debug.LogWarning(spawner.UnresolvedCount + " objects without texture on level " + (Scene.LevelIndex + 1));

            // The view of this build follows the level's data from now on (UWWorldView).
            Objects = new UWWorldView(objectRoot.transform, spawner, ApplyRenderModeTo, Scene.Session.Game.Facts.Objects.HidesInvisibleThings);
            Objects.Attach(Scene.Session.World.Edit);
            Objects.TakeLevel();
        }

        /// <summary>
        /// Makes the objects of a tile visible that were skipped during the level
        /// build.
        ///
        /// The spawner skips SOLID tiles - what is inside a wall cannot be seen.
        /// If a terrain trap opens such a tile, that has to be caught up: behind the
        /// secret wall on level 3 (tile 48/54) there is a secret door that would otherwise stay
        /// invisible (see UWTrapRules).
        /// </summary>
        public void SpawnPendingObjectsInTile(int tileX, int tileY)
        {
            if (Scene.Session.World.IsLevelBuilt && Objects != null)
                Objects.SpawnTileObjects(tileX, tileY);
        }

        // ------------------------------------------------- The render path

        /// <summary>The palette renderer's material swap remembers the level number. If it stays the same - a jump within the
        /// same level - it would otherwise miss the rebuild and the fresh geometry would stay on URP.</summary>
        public void RefreshRenderPath()
        {
            UWRenderPathHost renderPaths = Scene.RenderPaths;

            if (renderPaths != null)
                renderPaths.OnLevelBuilt();
        }

        /// <summary>
        /// Applies the currently active render path to a freshly built node - the geometry after a
        /// rebuild, and every object picture through UWWorldView, the one exit for those.
        ///
        /// The palette renderer's material swap runs once per level over everything that
        /// exists then (see UWPaletteRenderPath.OnObjectSpawned). Without this follow-up
        /// every object created at runtime stays on the old path - visible because
        /// it is the only thing the player light falls on.
        /// </summary>
        private void ApplyRenderModeTo(GameObject built)
        {
            UWRenderPathHost renderPaths = Scene.RenderPaths;

            if (built != null && renderPaths != null)
                renderPaths.OnObjectSpawned(built);
        }

        // ------------------------------------------------- The level

        /// <summary>The level entered: the scene's world stands, the old level's pictures go.</summary>
        public void EnterLevel()
        {
            // A level's build: the smoke run and the sweep count them.
            GeometryRevision++;

            UWWorld.Of(Scene);
            UWMotionHost.Ensure(Scene);

            if (_levelRoot != null)
            {
                // Deactivate first, then destroy: Destroy only takes effect at the end of the frame, until then
                // the old transition triggers would still fire.
                _levelRoot.SetActive(false);
                Destroy(_levelRoot);
                UnloadUnusedSoon();
            }

            _levelRoot = new GameObject("Level " + (Scene.LevelIndex + 1));
            _levelRoot.transform.SetParent(transform, false);
        }

        /// <summary>The geometry and the pictures of what the core made.</summary>
        public void Draw()
        {
            BuildGeometry(_levelRoot.transform);
            DrawObjects(_levelRoot.transform);
            WardRunes.Follow(Scene.Session.World.Edit, _levelRoot.transform);

            // NO TRIGGER VOLUMES: the player's motion meets a move trigger on the motion
            // core (UWSessionMotion.TriggerMove), as the creatures' does.
        }

        /// <summary>
        /// Builds the level's geometry from the tile data (UWLevelMeshBuilder) - that takes about half a second per level.
        /// </summary>
        private void BuildGeometry(Transform parent)
        {
            // The floor heights the sprite rule reads (UWOwnTile.SetFloorHeights).
            UWOwnTile.SetFloorHeights(Scene.Level, Scene.Session.World.Queries);

            // THE GEOMETRY IS BUILT FROM THE DATA at every load, as after every lever and for the maze navigation: the palette path
            // paints in the original's order and needs the tile and kind of every face in the mesh
            // (UV channel 1, UWChunkGeometry.TileInfo), which prebuilt geometry would not carry.
            UWChunkGeometry[] chunks = UWLevelMeshBuilder.Build(Scene.Data.Session.Game, Scene.Level, UWTextureArrayBuilder.GetFloorSliceOffset(Scene.Data));

            GameObject root = UWLevelAssembler.CreateLevelRoot("Geometry", chunks, Scene.Materials.Dungeon, Scene.LevelIndex, true);
            root.transform.SetParent(parent, false);

            // What the geometry was built from, for the rebuilds after a floor change (RebuildChangedGeometry).
            _geometryDirty = false;
            _tileSignatures.Take(Scene.Level, null);
        }

        // ------------------------------------------------- The rebuild after a change of the tiles

        /// <summary>What each tile's faces were last built from, and which chunks a change touches (the core's).</summary>
        private readonly UWTileGeometrySignatures _tileSignatures = new UWTileGeometrySignatures();

        /// <summary>A rebuild is asked for and runs once after the doors' stage or in LateUpdate (RebuildGeometry).</summary>
        private bool _geometryDirty;

        /// <summary>
        /// THE DOOR CLOCK: the world's time steps the moving doors on the original's grid
        /// (UWDoorActors.Advance); a held clock (conversation, options, prompt, menu) passes none. The doors' step runs at the
        /// doors' stage of the game tick (the original's update_animobj before the player's move);
        /// the geometry follows it here, and what the later stages change follows in LateUpdate.
        /// </summary>
        bool IUWTickLoop.BeforeRule(UWTickStage stage)
        {
            return true;
        }

        void IUWTickLoop.AfterRule(UWTickStage stage, bool result)
        {
            if (_geometryDirty)
                RebuildChangedGeometry();
        }

        /// <summary>The tiles the frame's later stages changed (a lever, a plate, a lift's trigger) are rebuilt at the frame's end,
        /// after the game tick's late part.</summary>
        private void LateUpdate()
        {
            if (_geometryDirty)
                RebuildChangedGeometry();

            WardRunes.Tick();
        }

        /// <summary>For the height levers (original: a lever raises its own
        /// tile): rebuilds the level geometry after a
        /// runtime change has mutated `UWTile.FloorHeight`. Deliberately builds from the current tile data, like the first
        /// load (BuildGeometry), so the mutation is kept. Replaces only the "Geometry" child, not the whole level (objects/
        /// player stay untouched).</summary>
        public void RebuildGeometry()
        {
            // ONCE A FRAME, ONLY WHAT CHANGED: a terrain change would otherwise rebuild the whole level at once - 16 chunk meshes and their
            // colliders, the floor heights, the palette materials - and six lifts due on the same step would do it six times in a
            // frame (UW2's lifts on level 3); the original only writes the tile bytes. So the request is kept and LateUpdate rebuilds the
            // chunks whose tiles (or a neighbour's) changed since the last build, once (RebuildChangedGeometry).
            if (_levelRoot == null)
                return;

            _geometryDirty = true;
        }

        /// <summary>The rebuild asked for this frame: the chunks of the tiles that changed (and their neighbours), else the
        /// whole geometry when there is none to mend.</summary>
        private void RebuildChangedGeometry()
        {
            _geometryDirty = false;

            if (_levelRoot == null || Scene.Level == null)
                return;

            Transform geometry = _levelRoot.transform.Find("Geometry");
            int chunksPerAxis = UWWorldScale.TilesPerAxis / UWChunkGeometry.ChunkSizeInTiles;
            bool[] dirty = new bool[chunksPerAxis * chunksPerAxis];
            bool hadSignatures = _tileSignatures.HasAny;

            if (!_tileSignatures.Take(Scene.Level, dirty))
                return;

            if (geometry == null || !hadSignatures)
            {
                RebuildAllGeometry();

                return;
            }

            GeometryRevision++;

            UWChunkGeometry[] chunks = UWLevelMeshBuilder.Build(Scene.Data.Session.Game, Scene.Level, UWTextureArrayBuilder.GetFloorSliceOffset(Scene.Data), dirty);

            for (int at = 0; at < chunks.Length; at++)
            {
                if (!dirty[at])
                    continue;

                UWChunkGeometry chunk = chunks[at];
                Transform old = geometry.Find(UWLevelAssembler.ChunkName(chunk.ChunkX, chunk.ChunkZ));

                // Taken out at once (see RebuildAllGeometry): a later find by name must not meet the old chunk.
                if (old != null)
                {
                    old.gameObject.SetActive(false);
                    old.SetParent(null, false);
                    DestroyMeshes(old.gameObject);
                    Destroy(old.gameObject);
                }

                if (chunk.IsEmpty)
                    continue;

                GameObject chunkObject = UWLevelAssembler.CreateChunk(chunk, geometry, Scene.Materials.Dungeon, Scene.LevelIndex, true);

                // The render path's material on the new chunk, as on a whole rebuild.
                ApplyRenderModeTo(chunkObject);
            }

            UWOwnTile.SetFloorHeights(Scene.Level, Scene.Session.World.Queries);
            WardRunes.FloorChanged();
            Scene.Session.Terrain.InvalidateBand();
        }

        /// <summary>The whole geometry anew (the first rebuild of a level without signatures, or without a "Geometry").</summary>
        private void RebuildAllGeometry()
        {
            Transform existing = _levelRoot.transform.Find("Geometry");

            // TAKEN OUT AT ONCE, not only destroyed: Destroy waits for the end of the frame, and a
            // second rebuild in the same frame would find the OLD geometry again by name and leave the
            // first rebuild standing. The lever on level 3, 52/13, fires three
            // change terrain traps in a row, and the floor must show the last state.
            if (existing != null)
            {
                existing.gameObject.SetActive(false);
                existing.SetParent(null, false);
                DestroyMeshes(existing.gameObject);
                Destroy(existing.gameObject);
            }

            GeometryRevision++;

            UWChunkGeometry[] chunks = UWLevelMeshBuilder.Build(Scene.Data.Session.Game, Scene.Level, UWTextureArrayBuilder.GetFloorSliceOffset(Scene.Data));
            GameObject rebuilt = UWLevelAssembler.CreateLevelRoot("Geometry", chunks, Scene.Materials.Dungeon, Scene.LevelIndex, true);
            rebuilt.transform.SetParent(_levelRoot.transform, false);

            // The fresh chunks carry the URP material again. Without this follow-up the
            // WHOLE level would fall back to the old render path as soon as a lever or a
            // terrain trap rebuilds the geometry - the material swap itself only runs on
            // a level change.
            ApplyRenderModeTo(rebuilt);

            // A lever or a terrain trap changed heights - the sprite rule reads them too.
            UWOwnTile.SetFloorHeights(Scene.Level, Scene.Session.World.Queries);
            WardRunes.FloorChanged();

            // ... and the map writes what is in view anew (UWLevel.MarkTileVisited).
            Scene.Session.Terrain.InvalidateBand();
        }

        // ------------------------------------------------- The meshes of what went

        /// <summary>
        /// THE MESHES OF A LEVEL LEFT: the level's chunks, objects and creature frames are
        /// meshes made at runtime (UWChunkGeometry, UWObjectSpawner, UWCritterAnimator), assets of
        /// their own that outlive the destroyed root - without this only a scene load (a save game) unloads them.
        /// One frame after the old root is gone - Destroy takes effect at the frame's end - the
        /// unused assets are unloaded, as the scene load does; what the scripts still hold (the
        /// caches) stays. Several rebuilds in one frame ask once.
        /// </summary>
        private void UnloadUnusedSoon()
        {
            if (_unloadPending)
                return;

            _unloadPending = true;
            StartCoroutine(UnloadUnusedNextFrame());
        }

        private bool _unloadPending;

        private System.Collections.IEnumerator UnloadUnusedNextFrame()
        {
            yield return null;

            _unloadPending = false;
            Resources.UnloadUnusedAssets();
        }

        /// <summary>The meshes of a geometry built for it alone (RebuildGeometry's chunks), destroyed
        /// with it at once - a lever or a terrain trap rebuilds in play, where the full unload would
        /// stall a frame.</summary>
        private static void DestroyMeshes(GameObject root)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null)
                    Destroy(filter.sharedMesh);
            }
        }
    }
}
