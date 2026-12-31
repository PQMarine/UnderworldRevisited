using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Places the objects of a level into the scene: free-standing items as
    /// billboards, wall decorations, switches, doors and bridges as meshes.
    ///
    /// An object's graphic can come from different files. OBJECTS.GR,
    /// DOORS.GR, TMOBJ.GR and TMFLAT.GR live in the object atlas; wall and floor textures
    /// on the other hand live in the Texture2DArray of the dungeon geometry. That is why
    /// resolution always goes through UWObject.Texture and not the object id - that one
    /// hits the wrong entry for doors, switches and pillars.
    /// </summary>
    public sealed class UWObjectSpawner
    {
        /// <summary>
        /// Model shade values (per-vertex D4 bytes, flat BC levels) to LIGHT.DAT levels: ONE TO ONE.
        /// In UW.EXE the D4 handler (segment 004, right after the loop at seg004_2BB4) adds each vertex's
        /// byte to colour register 10 and clamps at GouraudMaxLevel; the BC handler (before seg004_7DBC)
        /// adds a flat face's level to the same register and clamps at 15. Register 10 is the object's own
        /// shade level from distance and light (dseg_5c99_3172, filled by seg032_2DCA_597) - which our
        /// palette shader adds on its own (UWShadeLevel), so only the model's value comes in here.
        ///
        /// A factor of 2 would be wrong: the chest outline, flat level 5, shows at about LIGHT.DAT level 8
        /// in the original, which is 5 plus a distance level of 3, not a factor. With 2 the shrine's foot
        /// and loop top (values 5 to 7) would go nearly black.
        /// </summary>
        private const int ModelShadeToLightLevel = 1;

        /// <summary>The D4 handler clamps a Gouraud vertex at level 14 (0x0E), the flat faces go
        /// up to 15 - see ModelShadeToLightLevel.</summary>
        private const int GouraudMaxLevel = 14;

        private const int SpriteLayer = 8;
        private const int BridgeObjectId = UWObjectMechanics.BridgeObjectId;

        // Item id -> model mapping, from the object-to-model table in UW.EXE
        // (DS:0682, file 0x5E342 in the GOG build, 32 words indexed by id - 0x150).
        private const int ShrineObjectId = UWShrineRules.ShrineObjectId;
        private const int SmallBoulderObjectId = UWObjectIds.SmallBoulder;
        private const int MediumBoulderObjectId = UWObjectIds.MediumBoulder;
        private const int LargeBoulderObjectIdA = UWObjectIds.LargeBoulderA;
        private const int LargeBoulderObjectIdB = UWObjectIds.LargeBoulderB;
        private const int BenchObjectId = 0x0150;
        private const int PillarObjectId = 0x0160;

        /// <summary>
        /// A vertical four-cornered side reaching the ceiling, textured from the atlas: cut into
        /// pieces of one repeat of its picture (see the call in Spawn3DModel). The repeat is as
        /// tall as the picture's texels make it at the width the side gives them (square texels).
        /// The corners keep the model's order and U - top at U 0, top at U 1, bottom at U 1,
        /// bottom at U 0 for the pillar - so the winding stays. False when the face is not of that
        /// shape; the caller then builds it as before.
        /// </summary>
        private static bool AddRepeatedSide(UW3DModel model, UW3DModelFace face, float modelScale,
            float localCeiling, float baseY, UWTextureRef resolved, List<Vector3> verts, List<Vector3> uvs,
            List<Color32> colors, List<Vector2> paletteData, List<int> triangles)
        {
            Vector3[] corner = new Vector3[4];
            float[] u = new float[4];

            for (int i = 0; i < 4; i++)
            {
                int vertex = face.VertexIndices[i];
                UWVector3 v = model.Vertices[vertex];

                corner[i] = new Vector3(v.X * modelScale,
                    model.CeilingVertexIndices.Contains(vertex) ? localCeiling : v.Z * modelScale,
                    v.Y * modelScale);
                u[i] = face.Uvs[i].X;
            }

            // The side's two top corners and two bottom ones, each pair at the same height.
            if (!Mathf.Approximately(corner[0].y, corner[1].y) || !Mathf.Approximately(corner[2].y, corner[3].y)
                || corner[0].y <= corner[3].y || resolved.Size.x <= 0 || resolved.Size.y <= 0)
                return false;

            float width = Vector2.Distance(new Vector2(corner[0].x, corner[0].z), new Vector2(corner[1].x, corner[1].z));
            float texel = width / (Mathf.Abs(u[1] - u[0]) * resolved.Size.x);
            float repeat = texel * resolved.Size.y;

            if (repeat <= 0.01f)
                return false;

            float bottom = corner[3].y;
            float top = corner[0].y;
            Vector2 origin = resolved.UvRect.position;
            Vector2 size = resolved.UvRect.size;

            // Pieces between the multiples of the repeat in world height.
            float from = bottom;

            while (from < top - 0.001f)
            {
                float worldFrom = baseY + from;
                float start = Mathf.Floor((worldFrom + 0.001f) / repeat) * repeat;
                float to = Mathf.Min(top, start + repeat - baseY);
                float vFrom = (worldFrom - start) / repeat;
                float vTo = (baseY + to - start) / repeat;
                int baseIndex = verts.Count;

                // Top U0, top U1, bottom U1, bottom U0 - the model's order.
                verts.Add(new Vector3(corner[0].x, to, corner[0].z));
                verts.Add(new Vector3(corner[1].x, to, corner[1].z));
                verts.Add(new Vector3(corner[2].x, from, corner[2].z));
                verts.Add(new Vector3(corner[3].x, from, corner[3].z));

                uvs.Add(origin + Vector2.Scale(new Vector2(u[0], vTo), size));
                uvs.Add(origin + Vector2.Scale(new Vector2(u[1], vTo), size));
                uvs.Add(origin + Vector2.Scale(new Vector2(u[2], vFrom), size));
                uvs.Add(origin + Vector2.Scale(new Vector2(u[3], vFrom), size));

                for (int i = 0; i < 4; i++)
                {
                    colors.Add(new Color32(255, 255, 255, 255));
                    paletteData.Add(Vector2.zero);
                }

                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 1);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + 2);
                triangles.Add(baseIndex + 3);

                from = to;
            }

            return true;
        }
        private const int GravestoneObjectId = UWEndgameRules.GravestoneObjectId;
        private const int MoongateObjectId = UWObjectMechanics.MoongateObjectId;
        private const int TableObjectId = 0x0158;
        private const int ChestObjectId = UWObjectMechanics.ChestObjectId;
        private const int NightstandObjectId = UWObjectMechanics.NightstandObjectId;
        private const int BarrelObjectId = UWObjectMechanics.BarrelObjectId;
        private const int ChairObjectId = 0x015C;

        /// <summary>
        /// Crossbow bolt and arrow. They are not in the object-to-model table of UW.EXE
        /// (which lists model 0x08 for ids 0x151/0x152), but they still use model 0x08: in the original
        /// a fired bolt picked up and dropped again lies on the floor as a slim shaft with a tip, not
        /// as a flat image.
        /// </summary>
        private const int CrossbowBoltObjectId = UWObjectMechanics.CrossbowBoltObjectId;

        private const int ArrowObjectId = UWObjectMechanics.ArrowObjectId;
        private const int RunestoneFirstId = 232;
        private const int RunestoneLastId = 255;
        private const int RunestoneTextureIndex = 224;
        private const int DecalObjectId = 366;

        /// <summary>force field - a wall panel like 366/367 with the wall texture from the
        /// owner field (see UWLevel); on level 9 the black "nothing".</summary>
        private const int ForceFieldObjectId = UWObjectMechanics.ForceFieldObjectId;

        /// <summary>Range per brightness level. A tile is 64 units wide.</summary>
        private const float LightRangePerBrightness = 90f;
        /// <summary>
        /// Brightness at a distance of one tile. URP uses physical
        /// falloff, so the intensity scales with the square of the tile width.
        /// </summary>
        private const float LightBrightnessAtOneTile = 1.2f;

        private const float DoorHeight = UWDoorGeometry.DoorHeight;
        private const float DoorHalfWidth = UWDoorGeometry.DoorHalfWidth;

        /// <summary>Distance of the hinge axis from the door centre - half a tile width plus play.</summary>
        private const float DoorHingeOffset = 16.5f;

        /// <summary>Half thickness of the thickest door part - the bars of a
        /// portcullis (BarDepth 1.5). See GetDoorTranslation.</summary>
        private const float DoorAssemblyHalfDepth = 1.5f;

        /// <summary>Resolved texture of an object, together with the matching material.</summary>
        private struct UWTextureRef
        {
            /// <summary>Lives in the geometry's Texture2DArray instead of the object atlas.</summary>
            public bool IsArray;
            public int Slice;
            public Rect UvRect;
            public Vector2Int Size;
            public Material Material;
        }

        private readonly DataImport _data;
        private readonly UWObjectAtlas _atlas;
        private readonly Material _billboardMaterial;

        /// <summary>For sprites with translucent pixels (fog, ghosts - see
        /// UWTransparencyTables). Null if none was set; then the ordinary billboard
        /// material is used as before.</summary>
        private readonly Material _translucentBillboardMaterial;
        private readonly Material _decalMaterial;
        private readonly Material _dungeonMaterial;
        private readonly int _floorSliceOffset;

        /// <summary>
        /// 3D models interpreted from the original uw.exe (shrine/ankh, more in
        /// future) - null if no .exe is configured. Then the affected object
        /// falls back to its 2D sprite.
        /// </summary>
        private readonly UW3DModelImport _3DModels;

        private readonly Dictionary<long, Mesh> _quadCache = new Dictionary<long, Mesh>();

        /// <summary>Material copies with _DepthBias set, for the animated objects -
        /// see AnimatedBillboardDepthBias. One per source material, because an animated
        /// sprite can be opaque (fountain water) or translucent (fog).</summary>
        private readonly Dictionary<Material, Material> _animatedBillboardMaterials = new Dictionary<Material, Material>();

        /// <summary>A fountain consists of the basin (302) and the animated water (457),
        /// both at exactly the same spot in the tile. Coincident sprites fight over
        /// depth, and for us the basin would win - in the original the water is in front.
        /// This bias pulls animated sprites an eighth of a
        /// tile towards the camera; that settles the depth unambiguously and, with a
        /// tile width of 64, is not visible as a positional shift.
        ///
        /// Deliberately kept small: the bias also makes the sprite slightly larger,
        /// because it is closer to the camera. At 2 units and the usual viewing distance
        /// of one to two tiles that is about three percent.</summary>
        private const float AnimatedBillboardDepthBias = 2f;

        /// <summary>Palette index (palette 0) of the notch/reveal colour on hand-built
        /// geometry using the dungeon material (door frame narrow sides, door lintel underside) -
        /// determined by screenshot comparison with the original (target colour #171717, index 0xF7 =
        /// RGB(24,24,24) matches practically exactly).</summary>
        private const byte RevealPaletteIndex = 0xF7;

        /// <summary>The reveal's colour itself, #181818: the second game's palette has it at 207, its 0xF7 is a yellow
        /// brown (the inner side of the portcullis's frame and lintel would show yellow edges). Each
        /// game takes the slot of this colour in its palette 0; the first game's is 0xF7.</summary>
        private const byte RevealGrey = 0x18;

        /// <summary>The reveal's slot in this game's palette 0 (RevealGrey), RevealPaletteIndex without one.</summary>
        private static int RevealIndex(DataImport data)
        {
            UWPalette palette = data != null && data.GameData.Palettes != null ? data.GameData.Palettes.GetPalette(0) : null;

            return palette != null ? palette.GetNearestIndex(RevealGrey, RevealGrey, RevealGrey) : RevealPaletteIndex;
        }

        /// <summary>First slice of the 256 palette colour tiles in the Texture2DArray of the
        /// dungeon geometry, see UWTextureArrayBuilder.GetPaletteSliceOffset. -1 if
        /// no data is present.</summary>
        private readonly int _paletteSliceOffset;

        /// <summary>Slice of the notch/reveal colour (RevealPaletteIndex) in the Texture2DArray. -1
        /// if no data is present (then the affected faces show the wall texture itself
        /// as a substitute).</summary>
        private readonly int _revealSlice;

        /// <summary>
        /// Material for the solid-colour faces of baked-in 3D models - chests, barrels and
        /// similar.
        ///
        /// SEPARATE MATERIAL ON PURPOSE, although in the colour path it shows the same as the
        /// object material. Only these faces carry their palette index on the vertex instead
        /// of in a texture; in the palette renderer they therefore need their own shader
        /// (UW/ModelPalette), and a shader of its own needs a material of its own.
        ///
        /// The detour pays off because a shader that reads a vertex channel otherwise places an
        /// invisible requirement on every foreign mesh that uses it - that failed
        /// three times (see UW/ModelPalette).
        /// </summary>
        private readonly Material _modelSolidMaterial;

        /// <summary>Like _modelSolidMaterial, for the faces seen from one side.</summary>
        private readonly Material _modelSolidFrontMaterial;

        /// <summary>Material of the portcullis - like _modelSolidMaterial, except that the face
        /// FACING the viewer is omitted.</summary>
        private readonly Material _portcullisMaterial;

        public int SpawnedCount { get; private set; }

        private UWSceneObjects Scene { get; }

        private UWGameSession Session => Scene.Session;

        /// <summary>Objects whose texture could not be resolved.</summary>
        public int UnresolvedCount { get; private set; }

        /// <summary>For the scene's data, 3D models and materials (UWSceneObjects.Materials).</summary>
        public UWObjectSpawner(UWSceneObjects scene)
        {
            UWLevelMaterials materials = scene.Materials;

            Scene = scene;
            _data = scene.Data;
            _3DModels = scene.LevelArt.Models;
            _atlas = materials.Atlas;
            _billboardMaterial = materials.Billboard;
            _translucentBillboardMaterial = materials.TranslucentBillboard;
            _decalMaterial = materials.Decal;
            _dungeonMaterial = materials.Dungeon;
            _modelSolidMaterial = materials.ModelSolid;
            _modelSolidFrontMaterial = materials.ModelSolidFront;
            _portcullisMaterial = materials.Portcullis;
            _floorSliceOffset = UWTextureArrayBuilder.GetFloorSliceOffset(_data);
            _paletteSliceOffset = UWTextureArrayBuilder.GetPaletteSliceOffset(_data);
            _revealSlice = _paletteSliceOffset + RevealIndex(_data);
        }

        /// <summary>Releases the cached quads - once the level that used them
        /// has been torn down.</summary>
        public void DestroyCachedMeshes()
        {
            foreach (Mesh mesh in _quadCache.Values)
            {
                if (mesh != null)
                    Object.Destroy(mesh);
            }

            _quadCache.Clear();
        }

        public void Spawn(UWLevel level, Transform parent)
        {
            SpawnedCount = 0;
            UnresolvedCount = 0;
            _panelsOnWall.Clear();
            _bridgesInTile.Clear();

            for (int z = 0; z < UWWorldScale.TilesPerAxis; z++)
            {
                for (int x = 0; x < UWWorldScale.TilesPerAxis; x++)
                {
                    UWTile tile = level.GetTile(x, z);

                    if (tile.TileType == UWTile.TileTypeEnum.solid)
                        continue;

                    for (int i = 0; i < tile.ObjectsInTile.Count; i++)
                    {
                        if (!IsUw2)
                        {
                            SpawnObject(x, z, tile, tile.ObjectsInTile[i], parent);

                            continue;
                        }

                        // THE SECOND GAME'S SESSION: an object whose spawning
                        // reaches a rule of the first game's play - which the second game's profile
                        // refuses - is left out and reported, once per kind of failure,
                        // instead of ending the whole build (a secret door's
                        // hit points asked for the combat rules and the screen stayed black).
                        try
                        {
                            SpawnObject(x, z, tile, tile.ObjectsInTile[i], parent);
                        }
                        catch (System.Exception error)
                        {
                            ReportUw2Failure(tile.ObjectsInTile[i], x, z, error);
                        }
                    }
                }
            }

            if (IsUw2 && _uw2Failures.Count > 0)
                Debug.LogWarning("[Session] " + _uw2Failures.Count + " kind(s) of objects could not be spawned on level " + level.LevelNumber + ".");
        }

        /// <summary>Whether the data is the second game's.</summary>
        private bool IsUw2 => _data != null && _data.GameData != null && _data.GameData.Profile.Game == UWGame.Uw2;

        /// <summary>The failures reported so far, by exception and the place it came from.</summary>
        private readonly HashSet<string> _uw2Failures = new HashSet<string>();

        private void ReportUw2Failure(UWObject obj, int x, int z, System.Exception error)
        {
            // The first three frames: the second game's profile refusing, and who asked it.
            string[] frames = error.StackTrace != null ? error.StackTrace.Split('\n') : new string[0];
            string where = string.Join(" < ", System.Array.ConvertAll(frames, line => line.Trim()), 0, System.Math.Min(3, frames.Length));
            string key = error.GetType().Name + " " + where;

            if (!_uw2Failures.Add(key))
                return;

            Debug.LogWarning(string.Format("[Session] Object 0x{0:X3} at {1}/{2} not spawned: {3}: {4} ({5})",
                obj.ID, x, z, error.GetType().Name, error.Message, where));
        }

        /// <summary>For UWWorldView (original: dropping/throwing a single item
        /// after the level has already been built) - the same dispatch logic as the
        /// full level build (Spawn), just for one object instead of the whole tile list.</summary>
        public void SpawnSingleObject(int xPos, int zPos, UWTile tile, UWObject obj, Transform parent)
        {
            SpawnObject(xPos, zPos, tile, obj, parent, false);
        }

        /// <summary>
        /// An object that is NOT in its tile's list - a flying projectile, an effect (see
        /// UWWorldView.SpawnUnlisted) - drawn as if it were appended to it: the place after the
        /// last of the chain, and the tile counted as holding a model if it is one itself. This
        /// gives the picture the same sorting without touching the list.
        /// </summary>
        public void SpawnUnlistedObject(int xPos, int zPos, UWTile tile, UWObject obj, Transform parent)
        {
            SpawnObject(xPos, zPos, tile, obj, parent, true);
        }

        private void SpawnObject(int xPos, int zPos, UWTile tile, UWObject obj, Transform parent,
            bool asAppended = false)
        {
            if (obj == null)
                return;

            // OBJECTS.GR ends at 460: the second game's wisp (461) has no texture of its own, only its
            // ANIMO.GR frames, and SpawnBillboard takes those.
            if (obj.Texture == null && !(IsUw2 && GetAnimationTextures(obj.ID) != null))
                return;

            UWObject.ObjectCategoryEnum category = obj.GetCategory();

            // Traps/triggers are pure logic markers (see UWTrapRules), not
            // visible items - without this early exit they would fall through to
            // SpawnBillboard and be visible as floating, pickable sprites
            // (like every object <=460 they have an OBJECTS.GR texture assigned, see
            // UWLevel.load_object_list).
            // THE SECOND GAME'S RUNES ARE SEEN: do_obj (3d/DRAWOBJ.C) draws every object that is not invisible
            // (ID_INVIS, IsHidden), and a flam or tym rune a spell made is not - the level's traps carry the bit.
            if ((category == UWObject.ObjectCategoryEnum.Traps || category == UWObject.ObjectCategoryEnum.Triggers)
                && !(IsUw2 && UWRuneRulesUw2.IsRune(obj.ID) && !obj.IsHidden))
                return;

            // Where the object stands in its tile's chain, and whether a model of the tile is
            // sorted with it - see UWOwnTile.RegisterModelTile.
            _spawnAppended = asAppended;

            if (asAppended)
            {
                _spawnChainIndex = tile != null && tile.ObjectsInTile != null ? tile.ObjectsInTile.Count : -1;
                _spawnTileHasModel = HasModel(tile) || IsSortedModel(obj);
            }
            else
            {
                _spawnChainIndex = tile != null && tile.ObjectsInTile != null ? tile.ObjectsInTile.IndexOf(obj) : -1;
                _spawnTileHasModel = HasModel(tile);
            }

            if (category == UWObject.ObjectCategoryEnum.Doors)
                SpawnDoor(xPos, zPos, tile, obj, parent);
            else if (_3DModels != null && Get3DModelIndex(obj.ID) >= 0)
                Spawn3DModel(xPos, zPos, obj, parent, Get3DModelIndex(obj.ID));
            else if (category == UWObject.ObjectCategoryEnum.PillarSomeDecalsForceFieldSpecialTmapObj
                || category == UWObject.ObjectCategoryEnum.Switches)
                SpawnDecal(xPos, zPos, obj, parent);
            else
                SpawnBillboard(xPos, zPos, obj, parent);

            _spawnChainIndex = -1;
            _spawnTileHasModel = false;
            _spawnAppended = false;
        }

        /// <summary>The place in the tile's chain of the object being spawned, -1 outside
        /// SpawnObject (a sprite without one counts as the last of its tile).</summary>
        private int _spawnChainIndex = -1;

        private bool _spawnTileHasModel;

        /// <summary>Whether the object being spawned is in no tile list (SpawnUnlistedObject): a flight's picture.</summary>
        private bool _spawnAppended;

        private bool HasModel(UWTile tile)
        {
            if (_3DModels == null || tile == null || tile.ObjectsInTile == null)
                return false;

            for (int at = 0; at < tile.ObjectsInTile.Count; at++)
            {
                UWObject obj = tile.ObjectsInTile[at];

                if (IsSortedModel(obj))
                    return true;
            }

            return false;
        }

        /// <summary>A model that HasModel counts: any 3D model but the bridge.</summary>
        private bool IsSortedModel(UWObject obj)
        {
            return _3DModels != null && obj != null && obj.ID != BridgeObjectId
                && Get3DModelIndex(obj.ID) >= 0;
        }

        /// <summary>COMOBJ's "pickable" bit, byte 7 bit 5 (UWCommonObjectProperties.Entry.Pickable; not byte 3's "pickup"), false
        /// without the table's entry. It also keeps the fountain and the campfire where they stand, as in the
        /// original.</summary>
        private bool PickableByData(int objectId)
        {
            return _data != null && _data.GameData.CommonObjectProperties != null
                && _data.GameData.CommonObjectProperties.TryGet(objectId, out UWCommonObjectProperties.Entry entry) && entry.Pickable;
        }

        /// <summary>The COMOBJ radius of a big object (byte 1 bit 3), 0 for every other.</summary>
        private int GetBigRadius(int objectId)
        {
            if (_data != null && _data.GameData.CommonObjectProperties != null
                && _data.GameData.CommonObjectProperties.TryGet(objectId, out UWCommonObjectProperties.Entry common)
                && common.IsAnimated)
                return common.Radius;

            return 0;
        }

        /// <summary>
        /// THE SECOND GAME'S CREATURES MOVE: the first game's body and brain on its table; a creature
        /// with no row or no hit points stays a picture. A creature held at goal 15 (Paralyze, AI.C:1304) gets them too:
        /// the brain counts the hold down (UWCritterBrain, CountsDownHeldGoal), so one saved while held does not stay
        /// a picture for good after loading.
        /// </summary>
        private void AttachCritterBrainUw2(GameObject gameObject, UWNpc npc)
        {
            if (!UWCreatureMaking.TryGetRow(_data.GameData.ObjectClassProperties, npc.ID, out UWObjectClassProperties.Critter critter))
                return;

            AttachCritterViews(gameObject, npc, critter);
            gameObject.AddComponent<UWCritterRemains>().Initialise(critter, Scene);
        }

        /// <summary>
        /// THE CREATURE'S GAME SIDE IS THE CORE'S: the actor the level build made
        /// from the level data (UWLevelActors.BuildFrom) or the placing of a creature that comes later (a creation trap, a
        /// summon: UWLevelActors.Arrive) - in the world already; here only the views attach - the
        /// UWDamageable showing its body's hit points, the UWCritter showing the actor.
        /// </summary>
        private void AttachCritterViews(GameObject gameObject, UWObject creature, UWObjectClassProperties.Critter row)
        {
            UWLevelActors actors = Session.World.Actors;
            UWCreatureActor actor = actors != null ? actors.MadeFor(creature) : null;

            // The core made none (its making failed, or no session): the actor is made here and joined.
            if (actor == null)
            {
                actor = Session.CreatureMaking.Make(creature.ID, creature as UWNpc, row, _data.GameData.CommonObjectProperties,
                    IsUw2 ? UWGame.Uw2 : UWGame.Uw1, Session.World.Creatures);

                if (actors != null)
                    actors.JoinMade(creature, actor);
            }

            gameObject.AddComponent<UWDamageable>().Use(actor.Body);
            gameObject.AddComponent<UWCritter>().Attach(actor, Scene);
        }

        /// <summary>
        /// Attaches hit points to a creature. Both come from the creature table
        /// in OBJECTS.DAT: vitality and armour. Objects outside the creature range
        /// (0x40 to 0x7f) get nothing - a pile of bones should not have hit
        /// points.
        /// </summary>
        private void AttachCritterHealth(GameObject gameObject, UWObject creature)
        {
            if (_data == null || _data.GameData.ObjectClassProperties == null)
                return;

            // THE SECOND GAME'S CREATURES STAND (UW2 plan phase 2 step 3): their pictures, nothing of
            // the first game's body, mind or remains - those read the first game's rules, which a
            // second-game session does not have (UWGameSession.Rules).
            if (_data.GameData != null && _data.GameData.Profile.Game == UWGame.Uw2)
            {
                if (creature is UWNpc npcUw2 && UWObjectIds.IsCreature(creature.ID))
                {
                    AttachCritterBrainUw2(gameObject, npcUw2);
                    Scene.Add<UWCritterAnimator>(gameObject).InitialiseUw2(_data, npcUw2, _billboardMaterial, _translucentBillboardMaterial);

                    // Its body as in the first game, or a ray hits the widest picture of the whole
                    // set far beside it.
                    ApplyCritterFootprint(gameObject, creature.ID);
                }

                return;
            }

            if (!_data.GameData.ObjectClassProperties.TryGetCritter(creature.ID,
                out UWObjectClassProperties.Critter critter))
            {
                return;
            }

            if (critter.Vitality <= 0)
            {
                // No vitality in the table: the void creatures on level 9 (0x4F,
                // 0x7D, 0x7E - skull, lightning, eye) with goal 0xB. No hit points, no
                // combat - but animated images and drifting around (see UWVoidCreature).
                if (creature is UWNpc voidNpc && voidNpc.Goal == UWVoidCreature.VoidGoal)
                {
                    Scene.Add<UWCritterAnimator>(gameObject).Initialise(_data, creature.ID,
                        _billboardMaterial, _translucentBillboardMaterial);
                    Scene.Add<UWVoidCreature>(gameObject);
                }

                return;
            }

            // The body and the mind: the core makes them (UWCreatureMaking - the body's single armour value the row's body
            // part, the resistances COMOBJ's, the hit points the record's npc_hp or the table's vitality where it holds 0;
            // the reasons are written there), the views attach.
            AttachCritterViews(gameObject, creature, critter);

            // Animated images instead of a static sprite (see UWCritterAnimator). If the
            // creature finds no animation, it keeps the previous sprite.
            Scene.Add<UWCritterAnimator>(gameObject).Initialise(_data, creature.ID,
                _billboardMaterial, _translucentBillboardMaterial);

            // What is left behind on death - corpse, bones, pool of blood (see
            // UWCritterRemains).
            gameObject.AddComponent<UWCritterRemains>().Initialise(critter, Scene);

            ApplyCritterFootprint(gameObject, creature.ID);
        }

        /// <summary>
        /// Attaches the view of a thing's body (a door, a barrel, a chest, a bench). The body is the core's: the session
        /// world makes it by the data and keeps it under the object's slot in the level's list (UWBodies.MakeFor - the quality as hit points, COMOBJ's
        /// quality type and class, word 0 bit 13). WHICH THINGS HAVE
        /// ONE AND WHEN IT IS MADE are the core's too: UWBodies.HasBody, made with the level build (MakeAllFor) and as a thing
        /// is placed (UWWorldEdit). Here
        /// the picture finds it. Only a thing drawn outside the tile lists (a flight's picture) still gets it here, by the
        /// same rule; a LISTED thing found without one is a placement that went past UWWorldEdit, and is reported.
        /// </summary>
        private void AttachHealth(GameObject gameObject, UWObject obj)
        {
            UWCommonObjectProperties common = _data != null ? _data.GameData.CommonObjectProperties : null;
            UWBodies bodies = Session.World.Bodies;
            UWLevel level = Scene.Level;
            UWBody body = bodies != null ? bodies.Of(obj, null, level) : null;

            if (body == null)
            {
                if (!UWBodies.HasBody(obj, common))
                    return;

                if (bodies == null)
                    body = Session.World.Bodies.Make(obj, common);
                else
                {
                    if (!_spawnAppended)
                        Debug.LogWarning(string.Format("[Bodies] 0x{0:X3} at {1}/{2} was drawn without the body the data gives it: a placement past UWWorldEdit (made here)",
                            obj.ID, obj.TileX, obj.TileY));

                    body = bodies.MakeFor(obj, common, level);
                }
            }

            // Class 3 shrugs every blow off (reference: damage.DamageOtherObjectTypes returns
            // straight away for it) - the metal door, the portcullis, pillar and bridge; word 0
            // bit 13 as well (48 of the doors in LEV.ARK, wooden ones included). It gets its view
            // all the same: its condition is part of the look message.
            gameObject.AddComponent<UWDamageable>().Use(body);
        }

        /// <summary>
        /// THE DOOR ITSELF: its body's view (AttachHealth), then the core's
        /// door - the object, the leaf's motion (a door's swing or the portcullis' lift), the body - kept by the session
        /// world (UWDoorActors), and its views bound to it: UWDoor, by which rays and uses find it, and the leaf. What a
        /// broken door does is the actor's (BurstOpen); one that cannot be harmed never reports a destruction.
        /// </summary>
        private void BindDoor(GameObject gameObject, UWObject doorObject, UWDoorLeafView leaf)
        {
            AttachHealth(gameObject, doorObject);

            // THE DOOR IS THE CORE'S: the level build or the placing made its actor
            // (UWDoorActors.Arrive); a door drawn past both gets it here, with its picture's lift.
            UWDoorActors doors = Session.World.Doors;
            UWDoorActor actor = doors != null
                ? doors.ActorOf(doorObject) ?? doors.Arrive(doorObject, Scene.Level)
                : null;

            if (actor == null)
            {
                UWDamageable damageable = gameObject.GetComponent<UWDamageable>();

                actor = new UWDoorActor(doorObject, leaf is PortcullisMover ? UWDoorMotion.Portcullis() : UWDoorMotion.Door(),
                    damageable != null ? damageable.Body : null, Session.World.DoorHost);
            }

            UWDoor door = gameObject.GetComponent<UWDoor>();

            if (door != null)
                door.Bind(actor);

            if (leaf != null)
                leaf.Bind(actor, Scene);
        }

        /// <summary>
        /// Shifts a model that fills a whole tile so that its extent lies
        /// exactly on the tile. Anything narrower stays where it is.
        ///
        /// The threshold is nine tenths of a tile: bridge and door frame measure
        /// exactly one, table (0.6) and shrine (0.4) considerably less.
        ///
        /// The extent is turned by the engine's quaternion,
        /// whose quarter turns are a few millionths off.
        /// </summary>
        private static Vector3 AlignFullTileModel(Vector3 position, int tileX, int tileZ, Mesh mesh, float headingDegrees)
        {
            if (mesh == null)
                return position;

            Bounds bounds = mesh.bounds;

            float threshold = UWWorldScale.TileSize * 0.9f;

            if (bounds.size.x < threshold || bounds.size.z < threshold)
                return position;

            // After its position is set, the object is also rotated about the vertical axis -
            // so the extent rotates with it. Without the rotation here the alignment
            // would only be right for unrotated bridges.
            Vector3 centre = Quaternion.Euler(0f, headingDegrees, 0f) * bounds.center;

            // The centre of the extent should lie on the tile centre. The height stays as
            // it is - it comes from the object's ZPos and is correct.
            return new Vector3(
                UWUnits.TileCentreToWorldAxis(tileX) - centre.x,
                position.y,
                UWUnits.TileCentreToWorldAxis(tileZ) - centre.z);
        }
        /// <summary>Where a wall-mounted thing is drawn (the core's UWDrawnPlace.Decal).</summary>
        private static Vector3 GetDecalPosition(int xPos, int zPos, UWObject obj)
        {
            return UWViewpoint.ToEngine(UWDrawnPlace.Decal(xPos, zPos, obj));
        }

        /// <summary>The same calculation as GetObjectPosition, for callers outside the spawner - the detached
        /// camera uses it to place itself exactly where a visible object of the same trap
        /// would stand, instead of copying the formula a fourth time.</summary>
        public static Vector3 GetObjectWorldPosition(int tileX, int tileZ, UWObject obj)
        {
            return GetObjectPosition(tileX, tileZ, obj);
        }

        /// <summary>Where an object is drawn within its tile (the core's UWDrawnPlace.Object).</summary>
        private static Vector3 GetObjectPosition(int xPos, int zPos, UWObject obj)
        {
            return UWViewpoint.ToEngine(UWDrawnPlace.Object(xPos, zPos, obj));
        }

        /// <summary>The tiny offset against z-fighting (UWDrawnPlace.DrawOffset), for a body the spawner places
        /// itself.</summary>
        private static Vector3 GetDrawOffset()
        {
            return new Vector3(DrawOffset, 0f, DrawOffset);
        }

        private const float DrawOffset = UWDrawnPlace.DrawOffset;

        /// <summary>How far a bridge's face moves along the line of sight to settle a tie as the original's painter does
        /// (UWOwnTile.hlsl, UWModelOwnTileDepth): a fifth of a unit, below any pixel.</summary>
        private const float BridgeTieBias = 0.2f;

        /// <summary>
        /// TWO BRIDGES IN ONE TILE AT ONE HEIGHT (UW2 level 4, 56/13: the two decks would flicker into each
        /// other): the original has no depth buffer - do_objsort (GAMESORT.C) partitions a tile at its LAST bridge in the
        /// chain (z_part), and a bridge at the same height goes with the objects under it, drawn before. So the later bridge
        /// in the chain lies on top. Each bridge before it in the same tile adds this to its tie bias - still below a pixel.
        /// </summary>
        private const float BridgeStackBias = 0.1f;

        /// <summary>Bridges spawned per tile in this build, in chain order (Spawn clears it).</summary>
        private readonly System.Collections.Generic.Dictionary<int, int> _bridgesInTile = new System.Collections.Generic.Dictionary<int, int>();

        /// <summary>Hands a model the floor of the tile it stands in, for the own-tile rule
        /// (UWOwnTile): its origin may lie below that floor, the shrine's does. Only the model face
        /// material reads it; the other submeshes ignore the block.</summary>
        private static void SetModelDepthRange(Renderer renderer, float floorY, float tieBias)
        {
            if (renderer == null)
                return;

            MaterialPropertyBlock block = new MaterialPropertyBlock();

            renderer.GetPropertyBlock(block);
            block.SetFloat(UWShaderIds.ModelFloorY, floorY);
            block.SetFloat(UWShaderIds.TieBias, tieBias);
            renderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// The original's draw order for an object sprite (UWPainterOrder.hlsl, seg033_2EEF_43B):
        /// a BIG object (COMOBJ byte 1 bit 3, radius in bits 0-2) that pokes into the nearer row or
        /// the next inner column is drawn with that tile, and the animations 0x1C0-0x1FF sort one
        /// step nearer. The hit effects are both (radius 3): without this a blood splat would stay in
        /// the creature's own tile while the creature is handed to the nearer row, and the splat
        /// would show behind it. In a tile with a 3D model the sprite also gets
        /// its place in the tile's chain, for the ties with the models (UWOwnTile.RegisterModelTile).
        /// Items without any of it keep the material's values.
        /// </summary>
        private void SetPainterPlace(Renderer renderer, int objectId)
        {
            if (renderer == null)
                return;

            int radius = GetBigRadius(objectId);
            float keyBonus = (objectId & 0x1C0) == 0x1C0 ? -1f : 0f;
            // Every sprite with a place in its tile's chain carries it: for the ties with the tile's models, and for the
            // ties among sprites of one place (UWBillboardPalette's depth, the original's stable sort).
            bool chain = _spawnChainIndex >= 0;

            if (radius == 0 && keyBonus == 0f && !chain)
                return;

            MaterialPropertyBlock block = new MaterialPropertyBlock();

            renderer.GetPropertyBlock(block);
            block.SetFloat(UWShaderIds.BigRadius, radius);
            block.SetFloat(UWShaderIds.KeyBonus, keyBonus);

            if (chain)
                block.SetFloat(UWShaderIds.ChainIndex, Mathf.Min(_spawnChainIndex, UWOwnTile.MaxChainIndex));

            renderer.SetPropertyBlock(block);
        }

        /// <summary>How far an image on a diagonal wall stands out from the wall plane.</summary>
        private const float DiagonalDecalLift = 0.25f;

        /// <summary>
        /// A WALL PANEL IS SEEN FROM THE FRONT ONLY (the waterfall of
        /// level 3, 56/53: in the original one side can be seen through, the back not). The
        /// original draws 366/367 through the model renderer with model 0x16 (seg032_2DCA_3DA,
        /// minor class 2: a quad a tile wide and a tile high, 1/16 in front, ONE face) and its wall
        /// texture from the owner. The waterfall has two panels facing the passage and one, only
        /// the upper, facing back from the cave - so from the cave the lower part is open. Our
        /// decal material is double-sided; a panel gets a copy that culls its back.
        /// </summary>
        private Material GetSingleSided(Material material)
        {
            if (material == null || !material.HasFloat(UWShaderIds.Cull))
                return material;

            if (!_singleSided.TryGetValue(material, out Material copy))
            {
                copy = new Material(material);
                copy.name = material.name + " (front only)";
                copy.SetFloat(UWShaderIds.Cull, (float)UnityEngine.Rendering.CullMode.Back);
                _singleSided[material] = copy;
            }

            return copy;
        }

        private readonly Dictionary<Material, Material> _singleSided = new Dictionary<Material, Material>();

        /// <summary>Depth of the trigger box a panel of height 0 gets for looking and using -
        /// see SpawnDecal.</summary>
        private const float DecalPickDepth = 1f;

        /// <summary>Centre of the quad of models 0x10-0x12 along its X: (-1/16 + 3/16) / 2 of a
        /// tile, see SpawnDecal.</summary>
        private const float WallModelImageShift = UWWorldScale.TileSize / 16f;

        private const int LeverObjectId = 0x0161;
        private const int WallSwitchObjectId = 0x0162;

        private static bool IsOffCentreWallModel(int objectId)
        {
            return objectId == LeverObjectId || objectId == WallSwitchObjectId
                || objectId == UWObjectMechanics.WritingObjectId
                || objectId == DecalObjectId || objectId == DecalObjectId + 1;
        }

        /// <summary>How far a wall panel stands off its wall, once or twice by the parity of its
        /// tile, so that two panels of neighbouring tiles overlapping along a wall do not share a
        /// plane - see SpawnDecal.</summary>
        private const float WallPanelStagger = 0.15f;

        /// <summary>How far model 0x16's quad lies behind the panel's eighth: 1/16 of a tile (UW.EXE
        /// model nodes, y 0.0625) - see SpawnDecal.</summary>
        private const float WallModelBackOffset = UWWorldScale.TileSize / 16f;

        /// <summary>Whether a wall panel's plane lies on the edge of its tile on its back side, where
        /// a wall may stand behind it (within a unit); edge is the position moved onto that edge.
        /// Diagonal facings count as on the edge and keep their position.</summary>
        private static bool GetTileEdgeBehind(Vector3 position, int tileX, int tileZ, Vector3 front, out Vector3 edge)
        {
            edge = position;

            if (Mathf.Abs(front.x) > 0.5f && Mathf.Abs(front.z) > 0.5f)
                return true;

            if (Mathf.Abs(front.z) > 0.5f)
            {
                float edgeZ = UWViewpoint.TileToWorldAxis(tileZ) + (front.z > 0f ? 0f : UWWorldScale.TileSize);

                edge.z = edgeZ;

                return Mathf.Abs(position.z - edgeZ) < 1f;
            }

            float edgeX = UWViewpoint.TileToWorldAxis(tileX) + (front.x > 0f ? 0f : UWWorldScale.TileSize);

            edge.x = edgeX;

            return Mathf.Abs(position.x - edgeX) < 1f;
        }

        /// <summary>How many wall panels this spawner has put on a wall of a tile so far - see
        /// SpawnDecal.</summary>
        private readonly Dictionary<long, int> _panelsOnWall = new Dictionary<long, int>();

        /// <summary>How many wall panels (366/367) stand on this wall of this tile - the tile's whole list, those spawned
        /// later included (see SpawnDecalAt).</summary>
        private int PanelsOnWall(int tileX, int tileZ, int heading)
        {
            UWLevel level = Scene.Level;
            UWTile tile = level != null ? level.GetTile(tileX, tileZ) : null;
            int count = 0;

            if (tile == null || tile.ObjectsInTile == null)
                return 0;

            foreach (UWObject obj in tile.ObjectsInTile)
            {
                if (obj != null && (obj.ID == DecalObjectId || obj.ID == DecalObjectId + 1) && obj.Heading == heading)
                    count++;
            }

            return count;
        }

        /// <summary>Whether the tile at these coordinates of the level being built is a diagonal one.</summary>
        private bool IsDiagonalTile(int tileX, int tileZ)
        {
            UWLevel level = Scene.Level;

            UWTile tile = level != null ? level.GetTile(tileX, tileZ) : null;

            return tile != null && (tile.TileType == UWTile.TileTypeEnum.diagonal_ne
                || tile.TileType == UWTile.TileTypeEnum.diagonal_nw
                || tile.TileType == UWTile.TileTypeEnum.diagonal_se
                || tile.TileType == UWTile.TileTypeEnum.diagonal_sw);
        }

        /// <summary>
        /// Resolves an object's graphic. Wall and floor textures live in the
        /// geometry's Texture2DArray, everything else in the object atlas.
        /// </summary>
        private bool Resolve(UWTexture texture, bool billboard, out UWTextureRef result)
        {
            result = default(UWTextureRef);

            if (texture == null)
                return false;

            if (texture.TextureType == UWTexture.TextureTypes.WALL || texture.TextureType == UWTexture.TextureTypes.FLOOR)
            {
                // Billboards cannot carry array textures - the billboard shader
                // reads two-dimensional UVs. Does not occur in the data either.
                if (billboard || _dungeonMaterial == null)
                    return false;

                result.IsArray = true;
                result.Slice = texture.TextureType == UWTexture.TextureTypes.WALL
                    ? texture.Index
                    : _floorSliceOffset + texture.Index;
                result.Size = new Vector2Int(Mathf.Max(1, texture.Width), Mathf.Max(1, texture.Height));
                result.Material = _dungeonMaterial;

                return true;
            }

            UWObjectAtlas.Entry atlasEntry;

            if (_atlas == null || !_atlas.TryGetEntry(texture, out atlasEntry))
                return false;

            result.IsArray = false;
            result.UvRect = atlasEntry.UvRect;
            result.Size = atlasEntry.Size;

            // Sprites with translucent pixels need alpha blending instead of the hard
            // cutoff - see UWTransparencyTables and the material in
            // UWLevelMaterials.BuildObjectMaterials.
            result.Material = billboard
                ? (atlasEntry.IsTranslucent && _translucentBillboardMaterial != null
                    ? _translucentBillboardMaterial
                    : _billboardMaterial)
                : _decalMaterial;

            return result.Size.x > 0 && result.Size.y > 0;
        }

        /// <summary>
        /// Applies UVs to a mesh. The dungeon shader expects three-dimensional
        /// coordinates with the slice in z, the atlas shader two-dimensional ones.
        /// </summary>
        private static void ApplyUVs(Mesh mesh, Vector2[] normalised, UWTextureRef texture)
        {
            if (texture.IsArray)
            {
                List<Vector3> uVs = new List<Vector3>(normalised.Length);

                for (int i = 0; i < normalised.Length; i++)
                    uVs.Add(new Vector3(normalised[i].x, normalised[i].y, texture.Slice));

                mesh.SetUVs(0, uVs);
                return;
            }

            Vector2[] atlasUVs = new Vector2[normalised.Length];

            for (int i = 0; i < normalised.Length; i++)
            {
                atlasUVs[i] = new Vector2(
                    texture.UvRect.x + normalised[i].x * texture.UvRect.width,
                    texture.UvRect.y + normalised[i].y * texture.UvRect.height);
            }

            mesh.uv = atlasUVs;
        }

        /// <summary>
        /// Quad at original size, a pixel one world unit across. A sprite (sprite) stands five quarters of a
        /// unit per pixel high, as in_scalebm draws it (UWSpriteScale), and hangs on its
        /// point by the original's fixed hot spot (UWSpriteScale.AnchorX/AnchorY): its top
        /// 16 pixels above the point, its left edge 8 to the left - a 16 by 16 picture stands on the point,
        /// centred; a taller animation hangs below it. The things on walls stay square with the
        /// pivot at bottom centre - the original draws them as models 0x10 to 0x16, whose quads are as tall as
        /// wide. Built only once per texture
        /// source, index and kind.
        /// </summary>
        private Mesh GetQuad(UWTexture texture, UWTextureRef resolved, bool sprite)
        {
            long key = ((long)texture.TextureType << 32) | (uint)texture.Index | (sprite ? 1L << 62 : 0L);

            Mesh cached;

            if (_quadCache.TryGetValue(key, out cached))
                return cached;

            float halfWidth = resolved.Size.x * 0.5f;
            float height = resolved.Size.y * (sprite ? UWSpriteScale.PixelHeight : 1f);

            Mesh mesh = new Mesh();
            mesh.name = string.Format("UWQuad {0}_{1}", texture.TextureType, texture.Index);

            float left = sprite ? -UWSpriteScale.AnchorX : -halfWidth;
            float right = left + resolved.Size.x;
            float top = sprite ? UWSpriteScale.AnchorY * UWSpriteScale.PixelHeight : height;
            float bottom = top - height;

            mesh.vertices = new Vector3[]
            {
                new Vector3(left, bottom, 0f),
                new Vector3(right, bottom, 0f),
                new Vector3(right, top, 0f),
                new Vector3(left, top, 0f)
            };

            ApplyUVs(mesh, new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f)
            }, resolved);

            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.normals = new Vector3[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.RecalculateBounds();

            _quadCache[key] = mesh;

            return mesh;
        }

        /// <summary>Whether the tile at these coordinates of the level being built is a slope.</summary>
        private bool IsSlopeTile(int tileX, int tileZ)
        {
            UWLevel level = Scene.Level;

            UWTile tile = level != null ? level.GetTile(tileX, tileZ) : null;

            return tile != null && (tile.TileType == UWTile.TileTypeEnum.slope_n
                || tile.TileType == UWTile.TileTypeEnum.slope_e
                || tile.TileType == UWTile.TileTypeEnum.slope_s
                || tile.TileType == UWTile.TileTypeEnum.slope_w);
        }

        private void SpawnBillboard(int xPos, int zPos, UWObject obj, Transform parent)
        {
            UWTexture texture = obj.Texture;

            // Runestones all share one graphic.
            if (obj.ID >= RunestoneFirstId && obj.ID <= RunestoneLastId)
                texture = GetTexture(UWTexture.TextureTypes.OBJECTS, RunestoneTextureIndex) ?? texture;

            // Animated objects (fountain, fire, silver tree) do not show their single
            // OBJECTS.GR graphic but an image sequence from ANIMO.GR - the first frame
            // carries mesh, collider and material, the rest runs through
            // UWAnimatedBillboard.
            UWTexture[] animation = GetAnimationTextures(obj.ID);

            if (animation != null)
                texture = animation[0];

            UWTextureRef resolved;

            if (!Resolve(texture, true, out resolved))
            {
                UnresolvedCount++;
                return;
            }

            GameObject billboard = new GameObject("Obj " + obj.ID);
            billboard.layer = SpriteLayer;
            billboard.transform.SetParent(parent, false);
            billboard.transform.position = GetObjectPosition(xPos, zPos, obj);

            // ON A SLOPE AN OBJECT MUST NOT SINK INTO THE FLOOR. The stored height is counted in
            // whole zpos steps and the slope falls continuously, so an item can lie a few units
            // below our sloped floor: the skull on level 2, 59/14 (slope rising west, zpos 67 at
            // xpos 2 where the floor is about 69.5) would look sunk in. Only on
            // slopes, where the rounding happens; on flat floors the stored height stays exact.
            if (IsSlopeTile(xPos, zPos))
            {
                Vector3 at = billboard.transform.position;

                at.y = Mathf.Max(at.y, Scene.Session.World.Queries.FloorHeightAt(at.x, at.z));
                billboard.transform.position = at;
            }

            // In the data the fountain water sits one height step above its basin
            // (ZPos 49 versus 48, i.e. two world units). In the original that is a hint
            // about draw order - for us the depth bias in the shader handles that,
            // and applied as height the water would visibly float too high.
            // The compensation lives in UWSettings because its exact value
            // is judged by eye.
            if (animation != null)
                billboard.transform.position += new Vector3(0f, AnimatedHeightOffset(Scene.Tuning), 0f);

            MeshFilter filter = billboard.AddComponent<MeshFilter>();
            filter.sharedMesh = GetQuad(texture, resolved, true);
            billboard.AddComponent<MeshRenderer>().sharedMaterial = animation != null
                ? GetAnimatedBillboardMaterial(resolved.Material)
                : resolved.Material;

            SetPainterPlace(billboard.GetComponent<MeshRenderer>(), obj.ID);

            if (animation != null && animation.Length > 1)
            {
                AttachAnimation(billboard, filter, animation);
                ApplyAnimationFate(billboard, obj);
            }

            UWPickTarget pick = UWPickTarget.Attach(billboard);

            // Square in plan, not paper-thin: the sprite always turns towards the camera in the
            // shader, but its body does not - with a depth of 1 it would stand
            // rigidly in the world XY plane and be hard to hit from the side.
            // As tall as the picture (UWSpriteScale).
            float spriteHeight = resolved.Size.y * UWSpriteScale.PixelHeight;

            // Around the picture as it hangs on its point (GetQuad): for a 16 by 16 picture the old box. The
            // box does not turn with the picture, so across it reaches as far as the picture's farther side on
            // both sides (a wider picture reaches further right than left of its point).
            float across = 2f * Mathf.Max(UWSpriteScale.AnchorX, resolved.Size.x - UWSpriteScale.AnchorX);

            pick.SetBox(new Vector3(0f, (UWSpriteScale.AnchorY * UWSpriteScale.PixelHeight) - (spriteHeight * 0.5f), 0f),
                new Vector3(across, spriteHeight, across));

            // COMOBJ.DAT gives every object a height, and 0 there means "no collision".
            // Exactly the things you walk over in the original are at 0: bones,
            // sacks, poles, campfires - and the animated water of a fountain (457),
            // while the basin (302) with height 20 still blocks. Walked through, the
            // body remains for the pointer's ray (look, use, pick up still meet it).
            pick.WalkedThrough = HasNoCollision(obj.ID);

            // Walked over, a glowing rock joins the one the player carries (UWGlowingRockRules).
            if (UWGlowingRockRules.IsGatheredByTouch(obj.ID))
                billboard.AddComponent<UWTouchGather>().Initialise(Scene);

            UWEntityInfo info = billboard.AddComponent<UWEntityInfo>();

            // WHAT THE HAND TAKES IS THE DATA'S WORD, in both games (ui/INTERACT.C pick_3d: releaseable = co->pickable
            // && !IsMobElem(obj)): COMOBJ's "pickable" bit, byte 7 bit 5 (PickableByData). A hand-checked list of scenery
            // would give the same result: grass, stalactites, debris, campfire, fountain, orb, cauldron, urn ... are exactly
            // the things that have the bit clear.
            // Creatures are never pickable. That is not only self-evident,
            // it also matters here: UWLookService describes a pickable target like an item and
            // gives a creature its wording only when it is not pickable. A pickable goblin would
            // be described as an item.
            info.CanBePickedUp = !UWObjectIds.IsCreature(obj.ID) && PickableByData(obj.ID);

            AttachCritterHealth(billboard, obj);

            // A LOOSE THING WITH A BODY TAKES BLOWS, by the data alone as in the original (for mods as well): resolve_attack's
            // probe meets every object with a COMOBJ height and the touch bit (ObjectCheck), loose things too, and
            // damage_object wears it by its quality class - class 3 or word 0 bit 13 take the blow and no harm, as the models
            // below. In the second game's data the bottle 0x116 is the only loose thing with a height (in the original
            // it is hit, with the flash, and breaks - its own branch is UWDjinnRulesUw2); the fountain 0x12E
            // has one in both games, the first game's 0x117 too, both class 3.
            // Which things have a body is the core's (UWBodies.HasBody): no creature, a height.
            AttachHealth(billboard, obj);

            info.ObjectData = obj;
            // The +1: object ID 35 at tile (24,10) really is "leather leggings", exactly the text at
            // GetDescription(35+1), so Strings.Blocks[4] is indexed shifted by one relative to the object ID.
            // See UWArmorItemMap for the resulting correction of the table keys.
            DescribeByName(info, obj.ID + 1);

            AddLightIfSource(billboard, obj, spriteHeight);

            SpawnedCount++;
        }

        private float GetAnimatedFramesPerSecond()
        {
            return Scene.Tuning != null
                ? Scene.Tuning.AnimatedObjectFramesPerSecond
                : 4f;
        }

        /// <summary>The height correction every animated object gets on placement, for effects put
        /// down outside the spawner (the smoke of a blast, UWWorldPort).</summary>
        public static float AnimatedHeightOffset(UWSettings tuning)
        {
            return tuning != null ? tuning.AnimatedObjectHeightOffset : -4f;
        }

        /// <summary>
        /// Sets the footprint of the collider to the radius from COMOBJ.DAT.
        ///
        /// Otherwise the body comes from the image size, and for a creature that is the
        /// SPRITE width - 68 units for the goblin, i.e. more than a tile. It would stick out
        /// 34 units forward, and because a creature comes up to within 56 of the player,
        /// the player would regularly end up INSIDE the body. From inside, a body can be left in
        /// any direction - hence walking through.
        ///
        /// COMOBJ.DAT lists radius 2 for every creature. The docs do not name the unit;
        /// 6 world units per radius point are assumed, which gives a creature exactly the radius
        /// of the player (whose CharacterController has 12) - a humanoid figure being
        /// as wide as the player is the most obvious assumption.
        ///
        /// With 8 units per point you could no longer get past:
        /// Drog stands in front of a one-tile passage, his body would measure 32 and leave only
        /// 12 and 20 of the tile's 64 units free - the player needs 24. With 6, 16 and 24 remain,
        /// so you can get past on one side.
        ///
        /// The HEIGHT stays the image height: clicking depends on it, and for that the
        /// sprite height is the right one.
        /// </summary>
        private void ApplyCritterFootprint(GameObject gameObject, int objectId)
        {
            UWCommonObjectProperties.Entry entry;

            if (_data == null || _data.GameData.CommonObjectProperties == null
                || !_data.GameData.CommonObjectProperties.TryGet(objectId, out entry) || entry.Radius <= 0)
                return;

            UWPickTarget pick = gameObject.GetComponent<UWPickTarget>();

            if (pick == null || !pick.IsBox)
                return;

            float size = entry.Radius * 2f * GetCritterRadiusScale();

            // A LOW CREATURE MUST NOT BECOME A STEP. The collider is as tall as the picture,
            // one world unit per pixel, and the player's CharacterController climbs anything
            // up to 16 units - exactly one floor level. A flesh slug measures 15 pixels, a
            // rotworm 17, so you would walk onto them instead of into them. A WATER CREATURE needs considerably more:
            // a lurker is fought from the SHORE, which lies one floor level above the water,
            // so the player's feet are already 16 units up and climb
            // another 16 from there - only a body taller than 32 above the water floor is in
            // the way at all, and a whole tile leaves a margin.
            float minimum = IsSwimmingCritter(objectId)
                ? GetSwimmerMinimumHeight()
                : GetCritterMinimumHeight();

            float height = Mathf.Max(pick.BoxSize.y, minimum);

            pick.SetBox(new Vector3(0f, height * 0.5f, 0f), new Vector3(size, height, size));
        }

        /// <summary>Category 3 in the critter table is the swimmer - in uw1 only the lurker.
        /// </summary>
        private bool IsSwimmingCritter(int objectId)
        {
            UWObjectClassProperties.Critter critter;

            return _data != null && _data.GameData.ObjectClassProperties != null
                && _data.GameData.ObjectClassProperties.TryGetCritter(objectId, out critter)
                && critter.Category == SwimmingCritterCategory;
        }

        private const int SwimmingCritterCategory = 3;

        private float GetCritterMinimumHeight()
        {
            return Scene.Tuning != null
                ? Scene.Tuning.CritterMinimumColliderHeight
                : 24f;
        }

        private float GetSwimmerMinimumHeight()
        {
            return Scene.Tuning != null
                ? Scene.Tuning.SwimmerMinimumColliderHeight
                : 64f;
        }

        /// <summary>World units per radius point from COMOBJ.DAT - see
        /// ApplyCritterFootprint. The unit is not in any file, hence adjustable in
        /// UWSettings.</summary>
        private float GetCritterRadiusScale()
        {
            return Scene.Tuning != null
                ? Scene.Tuning.CritterRadiusScale
                : 6f;
        }

        /// <summary>
        /// Without any collision according to COMOBJ.DAT: height 0, or not SOLID (byte 6 bit 0,
        /// which the original's collision asks of the struck object before it stops the mover).
        /// The second applies only to the glowing rock - one walks through it and gathers it
        /// (UWGlowingRockRules). If the entry is missing, the object counts as solid -
        /// better one object too many in the way than one you walk through
        /// unintentionally.
        /// </summary>
        private bool HasNoCollision(int objectId)
        {
            UWCommonObjectProperties.Entry entry;

            if (_data == null || _data.GameData.CommonObjectProperties == null
                || !_data.GameData.CommonObjectProperties.TryGet(objectId, out entry))
                return false;

            return entry.Height == 0 || !entry.IsSolid;
        }

        /// <summary>
        /// The billboard material with depth bias set - a single copy per source material
        /// (opaque or translucent) shared by all animated objects, so they can still be drawn together.
        /// </summary>
        private Material GetAnimatedBillboardMaterial(Material source)
        {
            if (source == null)
                return null;

            Material variant;

            if (!_animatedBillboardMaterials.TryGetValue(source, out variant))
            {
                variant = new Material(source);
                variant.name = source.name + " (animated)";
                variant.SetFloat(UWShaderIds.DepthBias, AnimatedBillboardDepthBias);

                _animatedBillboardMaterials[source] = variant;
            }

            return variant;
        }

        /// <summary>
        /// The image sequence of an animated object (id 0x01C0 to 0x01CF) from ANIMO.GR,
        /// or null for everything else. Start frame and count are in the animation table
        /// of OBJECTS.DAT - see UWObjectClassProperties.AnimationObject, which also notes
        /// where the field meanings were derived from.
        /// </summary>
        private UWTexture[] GetAnimationTextures(int objectId)
        {
            if (_data == null || _data.GameData.ObjectClassProperties == null)
                return null;

            UWObjectClassProperties.AnimationObject animation;

            if (!_data.GameData.ObjectClassProperties.TryGetAnimationObject(objectId, out animation)
                || animation.FrameCount == 0)
                return null;

            List<UWTexture> frames = new List<UWTexture>(animation.FrameCount);

            for (int frame = 0; frame < animation.FrameCount; frame++)
            {
                UWTexture texture = GetTexture(UWTexture.TextureTypes.ANIMO, animation.StartFrame + frame);

                if (texture != null)
                    frames.Add(texture);
            }

            return frames.Count > 0 ? frames.ToArray() : null;
        }

        /// <summary>
        /// The level's animation list decides whether the sequence runs (UWAnimationOverlay.GetFate):
        /// an object of the level that the list does not hold shows its owner
        /// field's picture still, one with frames left plays them and then goes (UWAnimationExpiry)
        /// or stops. A view-only effect is no object of the level and keeps its own clock.
        /// </summary>
        private void ApplyAnimationFate(GameObject gameObject, UWObject obj)
        {
            UWLevel level = Scene.Level;
            UWAnimatedBillboard animated = gameObject.GetComponent<UWAnimatedBillboard>();

            if (level == null || level.Animations == null || animated == null || _data == null
                || _data.GameData.ObjectClassProperties == null
                || !_data.GameData.ObjectClassProperties.TryGetAnimationObject(obj.ID, out UWObjectClassProperties.AnimationObject classRow))
                return;

            bool ofTheLevel = level.Masterlist != null && level.Masterlist.Contains(obj);

            UWAnimationOverlay.Fate fate = level.Animations.GetFate(obj, ofTheLevel, classRow.Flags, out int length);

            switch (fate)
            {
                case UWAnimationOverlay.Fate.StandsStill:
                    // The owner field holds the picture's number in ANIMO.GR (add_animobj, do_animobj).
                    animated.Freeze(obj.Owner - classRow.StartFrame);
                    break;

                case UWAnimationOverlay.Fate.ExpiresAndGoes:
                case UWAnimationOverlay.Fate.ExpiresAndStops:
                    gameObject.AddComponent<UWAnimationExpiry>().Initialise(Scene, obj,
                        UWExplosionRules.LengthToPitTicks(length), fate == UWAnimationOverlay.Fate.ExpiresAndGoes);
                    break;
            }
        }

        /// <summary>
        /// Attaches its image sequence to a billboard. The frames all live in the
        /// same atlas, so the material stays the same over the whole sequence - only
        /// the mesh is swapped, since it carries the atlas UVs.
        /// </summary>
        private void AttachAnimation(GameObject gameObject, MeshFilter filter, UWTexture[] textures)
        {
            List<Mesh> frames = new List<Mesh>(textures.Length);

            for (int frame = 0; frame < textures.Length; frame++)
            {
                UWTextureRef resolved;

                if (Resolve(textures[frame], true, out resolved))
                    frames.Add(GetQuad(textures[frame], resolved, true));
            }

            if (frames.Count < 2)
                return;

            // All fountains of a level run in sync - in the original the
            // animations hang off a shared frame counter, not a separate clock per
            // object.
            UWAnimatedBillboard animated = gameObject.AddComponent<UWAnimatedBillboard>();
            animated.FramesPerSecond = GetAnimatedFramesPerSecond();
            animated.Initialise(filter, frames.ToArray(), 0f);
        }

        /// <summary>
        /// The force field (365) as per UW.EXE.
        ///
        /// IMAGE: model 22 ("tmap type 2"), drawn via RenderingObjects_seg032_2DCA_5,
        /// render type 3 (COMOBJ byte 9 &amp; 3), texture owner &amp; 0x3F from the level's wall list. The
        /// model is a single vertical quad, 1.0 x 1.0 (one tile), from x -0.4375
        /// to 0.5625 and offset forward by 0.0625; it is rotated via the object's heading
        /// in 45-degree steps (seg032_2DCA_597), not towards the viewer. With the usual
        /// sub-position 3 it therefore spans the full tile width on the tile centre -
        /// ASSUMPTION: sub-position + 0.5 as the centre, not verified.
        ///
        /// COLLISION: independently of that, a box (CreateColllisionRecord_seg026_A60): radius
        /// COMOBJ byte 1 &amp; 7 = 3 around the sub-position (so 0 to 6 of 8, at the tile corner),
        /// height from z to z + COMOBJ height 128. Not rotated. It blocks the player and
        /// creatures. Hence you cannot get through in the original, although the panel is thin.
        /// </summary>
        private void MakeForceField(GameObject forceField, int tileX, int tileZ, UWObject data, Mesh panel)
        {
            float fine = UWWorldScale.SubTileStep;
            float cornerX = UWUnits.TileToWorldAxis(tileX);
            float cornerZ = UWUnits.TileToWorldAxis(tileZ);
            float bottom = data.ZPos * UWWorldScale.ZPosStep;

            // Origin of the model: sub-position plus half a step.
            Vector3 origin = new Vector3(cornerX + ((data.XPos + 0.5f) * fine), bottom,
                cornerZ + ((data.YPos + 0.5f) * fine));

            // The quad from GetQuad is centred on its pivot; the model spans from
            // -0.4375 to 0.5625, so its centre lies 0.0625 tile to the side, and the face
            // 0.0625 tile forward.
            Quaternion rotation = Quaternion.Euler(0f, UWHeadings.EighthToDegrees(data.Heading), 0f);
            Vector3 localOffset = new Vector3(ForceFieldModelOffset * UWWorldScale.TileSize, 0f, ForceFieldModelOffset * UWWorldScale.TileSize);

            forceField.transform.SetPositionAndRotation(origin + (rotation * localOffset) + GetDrawOffset(), rotation);
            forceField.GetComponent<MeshFilter>().sharedMesh = panel;

            // The flat body of the panel is dropped - the body is the box.
            UWPickTarget flat = forceField.GetComponent<UWPickTarget>();

            if (flat != null)
                Object.DestroyImmediate(flat);

            int radius = ForceFieldFallbackRadius;
            int height = ForceFieldFallbackHeight;

            if (_data != null && _data.GameData.CommonObjectProperties != null
                && _data.GameData.CommonObjectProperties.TryGet(data.ID, out UWCommonObjectProperties.Entry common))
            {
                radius = common.Radius;
                height = common.Height;
            }

            // A separate child without rotation, because the box does not follow the heading. Look
            // meets it and finds the force field above it (UWPickTarget.Entity).
            GameObject box = new GameObject("ForceField-Collision");
            box.layer = forceField.layer;
            box.transform.SetParent(forceField.transform, false);

            float minX = cornerX + (Mathf.Max(0, data.XPos - radius) * fine);
            float maxX = cornerX + ((Mathf.Min(7, data.XPos + radius) + 1) * fine);
            float minZ = cornerZ + (Mathf.Max(0, data.YPos - radius) * fine);
            float maxZ = cornerZ + ((Mathf.Min(7, data.YPos + radius) + 1) * fine);
            float top = bottom + (height * UWWorldScale.ZPosStep);

            box.transform.SetPositionAndRotation(
                new Vector3((minX + maxX) * 0.5f, bottom, (minZ + maxZ) * 0.5f), Quaternion.identity);

            UWPickTarget.AttachBox(box, new Vector3(0f, (top - bottom) * 0.5f, 0f),
                new Vector3(maxX - minX, top - bottom, maxZ - minZ));
        }

        /// <summary>Offset of the centre of model 22 from its origin, sideways and
        /// forward, in tiles (UW.EXE model nodes: x -0.4375 to 0.5625, y 0.0625).</summary>
        private const float ForceFieldModelOffset = 0.0625f;

        /// <summary>COMOBJ values of 365 in case the table is missing: radius 3, height 0x80.</summary>
        private const int ForceFieldFallbackRadius = 3;

        private const int ForceFieldFallbackHeight = 0x80;

        /// <summary>A wall thing, drawn where it was meant to be when the original's data misplaced it
        /// (UWPlacementFixes, under "Fix bugs of the original"): its fine position and facing only for the drawing, the
        /// object keeps the original's values.</summary>
        private void SpawnDecal(int xPos, int zPos, UWObject obj, Transform parent)
        {
            UWLevel level = Scene.Level;
            UWRules rules = Session.Rules;

            if (level == null || _data == null || _data.GameData == null || rules == null || !rules.Deviations.MisplacedObjectsMoved
                || !UWPlacementFixes.TryGet(_data.GameData.Profile.Game, level.LevelNumber, xPos, zPos, obj,
                    out int x, out int y, out int heading, out float nudge))
            {
                SpawnDecalAt(xPos, zPos, obj, parent);
                return;
            }

            ushort wasX = obj.XPos;
            ushort wasY = obj.YPos;
            ushort wasHeading = obj.Heading;

            try
            {
                obj.XPos = (ushort)x;
                obj.YPos = (ushort)y;
                obj.Heading = (ushort)heading;
                _placementNudge = nudge * UWWorldScale.SubTileStep;
                SpawnDecalAt(xPos, zPos, obj, parent);
            }
            finally
            {
                _placementNudge = 0f;
                obj.XPos = wasX;
                obj.YPos = wasY;
                obj.Heading = wasHeading;
            }
        }

        /// <summary>How far the wall thing being spawned goes on towards the wall behind it (UWPlacementFixes Nudge), in
        /// world units; 0 for everything else.</summary>
        private float _placementNudge;

        private void SpawnDecalAt(int xPos, int zPos, UWObject obj, Transform parent)
        {
            UWTextureRef resolved;

            if (!Resolve(obj.Texture, false, out resolved))
            {
                UnresolvedCount++;
                return;
            }

            GameObject decal = new GameObject("Tmap " + obj.ID);
            decal.transform.SetParent(parent, false);

            Vector3 position = GetDecalPosition(xPos, zPos, obj);

            // A WALL PANEL (366/367) STANDS WHERE ITS MODEL PUTS IT (on level 3,
            // 56/53, looking east, the original leaves a gap on the right of the waterfall to look
            // through). Model 0x16 spans -7/16 to +9/16 of a tile along its X around the object's
            // position, so the panel does not cover its tile exactly unless its position is 4 (or 3,
            // by facing) - at 56/53 (position 5, facing 2) it leaves 8 units open at the south end.
            // It takes the shift of the other wall models below (IsOffCentreWallModel). Centring it in its
            // tile instead would make two panels overlap and flicker (level 2, 60/41 and 60/42); the overlap is
            // the original's too - its painter draws one over the other - so ours staggers them (WallPanelStagger).
            if (obj.ID == DecalObjectId || obj.ID == DecalObjectId + 1)
            {
                Vector3 front = Quaternion.Euler(0f, UWHeadings.EighthToDegrees(obj.Heading), 0f) * Vector3.back;

                // ACROSS ITS WALL TOO THE PANEL STANDS WHERE MODEL 0x16 PUTS IT (level 7, looking west from 18/35:
                // one can see through between a panel and the
                // pillar beside it). The model's quad lies 1/16 of a tile BEHIND the object's
                // eighth, towards its back: on 17/34/17/35 one panel (17/34, position 3/7, facing 0)
                // lies on the tile edge and the other (17/35, 3/1, facing 4) 8 units north of it,
                // and the pillar at the east end (17/35, 7/0, a sixteenth either way) fills exactly
                // those 8 units. The decal scale the plaques use (GetDecalPosition, 9 units a
                // step) would leave this panel 1.25 units off the pillar's face.
                Vector3 straight = new Vector3(Mathf.Round(front.x), 0f, Mathf.Round(front.z));

                if (Mathf.Abs(straight.x) + Mathf.Abs(straight.z) == 1f)
                {
                    bool alongZ = straight.z != 0f;
                    int tile = alongZ ? zPos : xPos;
                    int eighth = alongZ ? obj.YPos : obj.XPos;
                    float backStep = -(alongZ ? straight.z : straight.x);
                    float across = UWUnits.SubTileToWorldAxis(tile, eighth)
                        + (backStep * WallModelBackOffset) + DrawOffset;

                    if (alongZ)
                        position.z = across;
                    else
                        position.x = across;
                }

                // A SECOND PANEL ON THE SAME WALL OF THE SAME TILE steps further out again (the waterfall's
                // two panels on 56/53, at z 88 and 96, would flicker where
                // they overlap) - counted per tile and facing.
                long key = ((long)xPos << 20) | ((long)zPos << 8) | (long)obj.Heading;

                _panelsOnWall.TryGetValue(key, out int earlier);
                _panelsOnWall[key] = earlier + 1;

                // Where the panel lies on its tile's edge it is set the step in front of that edge, so
                // it stays in front of the wall behind; anywhere else the step goes back, so the
                // panel's ends stay inside what closes them (the pillar on 17/35) instead of leaving
                // a slit.
                float stagger = (((xPos + zPos) & 1) + 1 + (2 * earlier)) * WallPanelStagger;

                if (GetTileEdgeBehind(position, xPos, zPos, front, out Vector3 edge))
                    position = edge + (front * stagger);
                else
                    position -= front * stagger;
            }

            if (obj.Heading % 2 == 1 && IsDiagonalTile(xPos, zPos))
            {
                // ON A DIAGONAL WALL the image lies ON the wall. The diagonal runs through the tile
                // centre, but the stored position (on the decal scale) is an eighth grid point off
                // it: the plaque "Entrance to Mines" on level 2, 33/16 (xpos 3, ypos 3, facing 1)
                // would float about seven units in front of the wall. It is moved
                // along the image normal onto the plane through the tile centre, and a quarter unit
                // out to the front against z-fighting.
                Vector3 normal = Quaternion.Euler(0f, UWHeadings.EighthToDegrees(obj.Heading), 0f) * Vector3.back;
                Vector3 centre = new Vector3(UWUnits.TileCentreToWorldAxis(xPos), position.y, UWUnits.TileCentreToWorldAxis(zPos));

                position -= normal * Vector3.Dot(position - centre, normal);
                position += normal * DiagonalDecalLift;
            }

            // THE ORIGINAL DRAWS THESE AS A MODEL whose image is off its origin: lever 0x161,
            // switch 0x162 and writing 0x166 use models 0x10, 0x11 and 0x12 (object-to-model table
            // at DS:0682), all the same quad from -1/16 to +3/16 of a tile along the model's X. So
            // the image's centre lies 4 units (4 of its pixels) along the quad's right vector. The
            // plaques on level 6, 8/51 (facing 2) and 9/60 (facing 4) are
            // moved 4 original pixels, both to the right as one faces them.
            //
            // THE SWITCHES 0x170-0x17F ARE THE SAME QUAD: seg032_2DCA_3DA draws minor class 3 of
            // render type 3 through the model renderer with model 0x14, and
            // 0x14 holds exactly this quad, with a TMFLAT image (16 by 16). A shift by half
            // the width, 8, would put the plate 4 units too far to the right:
            // on level 2, 12/29 (0x175, facing 0, position 6/7) it would stick out past the east end of
            // the wall. Diagonal facings get the shift as well.
            if (IsOffCentreWallModel(obj.ID)
                || obj.GetCategory() == UWObject.ObjectCategoryEnum.Switches)
                position += (Quaternion.Euler(0f, UWHeadings.EighthToDegrees(obj.Heading), 0f) * Vector3.right) * WallModelImageShift;

            // IN FRONT OF A WALL PANEL ON THE SAME WALL (UW2 level 26, 18/45: "You find a
            // hidden button" shows the button 0x17A): a panel 0x16E/0x16F stands staggered off
            // the wall (WallPanelStagger), a button, lever or plaque nearer to it, so the panel would cover it. The original
            // draws the button over the marble panel; ours sets such a thing one step in front of the panels on that
            // wall of that tile. ALL OF THEM, WHEREVER THEY STAND IN THE CHAIN (UW2 level 25, 53/15: the lever 0x161
            // comes BEFORE its two stone panels in the tile's chain, so
            // none would be counted yet, the panels would stand in front of it and hide it; from the water side, where the
            // panels show their culled back, it would look turned round). Counted from the tile's own list
            // (PanelsOnWall), not only those spawned before.
            if (obj.ID != DecalObjectId && obj.ID != DecalObjectId + 1)
            {
                Vector3 wallFront = Quaternion.Euler(0f, UWHeadings.EighthToDegrees(obj.Heading), 0f) * Vector3.back;
                int panels = PanelsOnWall(xPos, zPos, obj.Heading);

                if (panels > 0 && GetTileEdgeBehind(position, xPos, zPos, wallFront, out Vector3 wallEdge))
                    position = wallEdge + (wallFront * ((2 + (2 * panels)) * WallPanelStagger));
            }

            if (_placementNudge != 0f)
                position -= (Quaternion.Euler(0f, UWHeadings.EighthToDegrees(obj.Heading), 0f) * Vector3.back) * _placementNudge;

            decal.transform.position = position;
            decal.transform.Rotate(Vector3.up, UWHeadings.EighthToDegrees(obj.Heading));

            Mesh mesh = GetQuad(obj.Texture, resolved, false);

            decal.AddComponent<MeshFilter>().sharedMesh = mesh;
            decal.AddComponent<MeshRenderer>().sharedMaterial =
                obj.ID == DecalObjectId || obj.ID == DecalObjectId + 1
                    ? GetSingleSided(resolved.Material)
                    : resolved.Material;

            // A PANEL OF HEIGHT 0 DOES NOT BLOCK (the waterfall on level 3,
            // 56/53 - two wall panels 0x16E with a water texture, standing in the open passage to
            // the cave on 57/53 - has to be swum through). COMOBJ.DAT
            // gives 0x16E, the writings and the switches height 0, and the original's motion
            // collides with nothing of height 0 (see HasNoCollision); 0x16F (height 32) and the
            // force field keep a solid body. The box still answers looking and using.
            UWPickTarget pick = UWPickTarget.Attach(decal);

            if (HasNoCollision(obj.ID))
            {
                // A WALL PANEL'S BOX LIES BEHIND IT, towards the wall (UW2 level 26,
                // 18/45: the button in front of the marble panel could not be looked at or used if the panel's box,
                // half of it in front of the panel, took the ray). Its local back (+z) points at the wall.
                bool panel = obj.ID == DecalObjectId || obj.ID == DecalObjectId + 1;

                pick.SetBox(new Vector3(0f, resolved.Size.y * 0.5f, panel ? DecalPickDepth * 0.5f : 0f),
                    new Vector3(resolved.Size.x, resolved.Size.y, DecalPickDepth));
                pick.WalkedThrough = true;
            }
            else
                pick.SetMesh(mesh);

            // The force field (365): panel and collision box as per UW.EXE, see MakeForceField.
            if (obj.ID == ForceFieldObjectId)
                MakeForceField(decal, xPos, zPos, obj, mesh);

            UWEntityInfo info = decal.AddComponent<UWEntityInfo>();
            info.ObjectData = obj;

            // Wall decoration 366/367 describes itself via its WALL TEXTURE (string block 10),
            // not via the object name - just like the door frame in SpawnFrame. For the
            // double gate on level 1 (tiles 31/1 and 32/1) that gives "the locked doors of
            // the Abyss"; the object name would be "force field" instead.
            //
            // All other decorations take the object name - with the project's usual +1,
            // as in SpawnBillboard.
            if (obj.ID == UWObjectMechanics.WritingObjectId)
            {
                // Wall inscription: in the original it shows its wording directly, with a matching
                // lead-in before it - no "You see some writing.". That is why the finished display
                // text is built here already.
                DescribeByWriting(info, obj);
                info.ShowDescriptionVerbatim = true;
            }
            else if ((obj.ID == ForceFieldObjectId || obj.ID == 366 || obj.ID == 367) && obj.Texture != null)
            {
                DescribeByTexture(info, obj.Texture.Index + 1);

                // When looked at, a window additionally shows an image in the view window. The
                // distinction goes via the texture, not the object id: 366 is
                // the same id as drain, stairs, banner or the Abyss double gate.
                //
                // The source is TERRAIN.DAT, which gives every wall texture a terrain type - there
                // exactly 127 and 142 are listed as Window, i.e. the same two we had
                // found earlier via the texture names. The constant list in
                // UWObjectMechanics stays as a fallback in case the file is missing.
                info.IsWindow = _data != null && _data.GameData.Terrain != null && _data.GameData.Terrain.IsLoaded
                    ? _data.GameData.Terrain.IsWindowWall(obj.Texture.Index)
                    : UWObjectMechanics.IsWindowTexture(obj.Texture.Index);
            }
            else
                DescribeByName(info, obj.ID + 1);

            // Switches (368-383): the second image of the same switch sits in TMFLAT.GR offset
            // by 8, so the partner is index XOR 8. XOR instead of "+ 8", because both halves occur as
            // the starting image (ID 375 -> 7, ID 377 -> 9) and "+ 8" would run out of the valid
            // range for the upper half. Switches with index 8-15 are visible and clickable,
            // and show both textures (the button on tile 16/35, ID 377).
            //
            // Lower half (0-7) = unpressed, upper (8-15) = pressed. Both images
            // are passed sorted accordingly, and the switch starts in the state its own image
            // shows; every use flips it (see UWSwitchVisual).
            if (obj.GetCategory() == UWObject.ObjectCategoryEnum.Switches)
            {
                int index = obj.ID & 0xF;
                UWTexture partnerTexture = GetTexture(UWTexture.TextureTypes.TMFLAT, index ^ 8);

                // BOTH IMAGES FROM THE ID, not the own one from obj.Texture: a used switch
                // gets a new ID on every use (UWObjectMechanics.FlipButton), but its
                // Texture stays the one it was loaded with. On the way back both quads would then be
                // the same image, and the lever on level 1, 9/36 would no longer change its image.
                UWTexture ownTexture = GetTexture(UWTexture.TextureTypes.TMFLAT, index);

                if (ownTexture != null && Resolve(ownTexture, false, out UWTextureRef ownResolved))
                {
                    mesh = GetQuad(ownTexture, ownResolved, false);
                    obj.Texture = ownTexture;
                    decal.GetComponent<MeshFilter>().sharedMesh = mesh;
                }

                if (partnerTexture != null && Resolve(partnerTexture, false, out UWTextureRef partnerResolved))
                {
                    Mesh partnerMesh = GetQuad(partnerTexture, partnerResolved, false);
                    bool ownImageIsPressed = index >= 8;

                    decal.AddComponent<UWSwitchVisual>().Initialise(
                        decal.GetComponent<MeshFilter>(),
                        ownImageIsPressed ? partnerMesh : mesh,
                        ownImageIsPressed ? mesh : partnerMesh);
                }
            }

            // Height lever (a_lever, ID 353): 8 positions (TMOBJ_4..TMOBJ_11, see
            // UWLevel.load_object_list) - prepare all eight quads so that UWHeightLever
            // only has to swap the mesh when used (see UWSwitchVisual pattern).
            if (obj.ID == 353)
            {
                Mesh[] positionMeshes = new Mesh[8];

                for (int i = 0; i < positionMeshes.Length; i++)
                {
                    UWTexture positionTexture = GetTexture(UWTexture.TextureTypes.TMOBJ, i + 4);

                    if (positionTexture != null && Resolve(positionTexture, false, out UWTextureRef positionResolved))
                        positionMeshes[i] = GetQuad(positionTexture, positionResolved, false);
                }

                // The lever keeps its position in the object's flags field, so it is
                // handed the object itself - see UWHeightLever.
                decal.AddComponent<UWHeightLever>().Initialise(decal.GetComponent<MeshFilter>(), positionMeshes, obj);
            }

            // A WALL THING'S BODY (a lever, a button, the force field): the core's, by the data (UWBodies.HasBody);
            // class 3, so it only takes a blow.
            AttachHealth(decal, obj);

            SpawnedCount++;
        }

        /// <summary>
        /// A MODEL'S TEXTURED FACES ON ITS OWN COPY OF THE DECAL MATERIAL, with the own-tile rule (UWOwnTile.Enable) the
        /// single-coloured faces have through their material: that rule brings a model's depth forward in its own tile, and a
        /// textured face without it loses against the model's own coloured faces behind it (the far
        /// leg of a table would show through its textured top). The wall pictures keep the plain decal material.
        /// </summary>
        private Material ModelFaceMaterial(Material material)
        {
            if (material == null || material != _decalMaterial)
                return material;

            if (_modelDecalMaterial == null)
            {
                _modelDecalMaterial = new Material(material) { name = material.name + " (model faces)" };
                UWOwnTile.Enable(_modelDecalMaterial);

                // The plain decal material casts no shadow (a wall picture); a model does (Remastered).
                _modelDecalMaterial.SetShaderPassEnabled(UWLevelMaterials.ShadowCasterPass, true);
            }

            return _modelDecalMaterial;
        }

        private Material _modelDecalMaterial;

        /// <summary>A DOOR LEAF ON ITS OWN COPY OF THE DECAL MATERIAL, with the shadow pass the wall pictures' material has
        /// switched off (the doors cast no Remastered shadow).</summary>
        private Material DoorLeafMaterial(Material material)
        {
            if (material == null || material != _decalMaterial)
                return material;

            if (_doorLeafMaterial == null)
            {
                _doorLeafMaterial = new Material(material) { name = material.name + " (door leaves)" };
                _doorLeafMaterial.SetShaderPassEnabled(UWLevelMaterials.ShadowCasterPass, true);
            }

            return _doorLeafMaterial;
        }

        private Material _doorLeafMaterial;

        /// <summary>The object atlas's spot for the first pixel of a wall texture (the secret door's sides,
        /// SpawnSecretDoor), false where the texture or the palette colour is missing.</summary>
        private bool TryGetWallFirstPixelUv(int wallTexture, out Vector2 uv)
        {
            uv = Vector2.zero;

            if (_atlas == null || _data == null || _data.GameData.Textures == null)
                return false;

            UWTexture wall = _data.GameData.Textures.GetOriginalTextureByType(UWTexture.TextureTypes.WALL, wallTexture);

            return wall != null && wall.HasPixels
                && _atlas.TryGetPaletteUv(wall.PaletteIndices[0], out uv);
        }

        /// <summary>The second game's bed model (do_rect's 0x1D), its blanket and pillow coloured by the owner field.</summary>
        private const int BedModel = 0x1D;

        /// <summary>
        /// Maps an object id to the matching original 3D model index, or -1 if the object has no such model: the first
        /// game's mapping (FirstGameModelIndex), and in the second game its own object-to-model table for the types the
        /// first game does not have (UW3DModelImport.GetObjectModel; e.g. the large blackrock gem, the
        /// shelves and the beds) - only a model with more than one face, since the one-face models are
        /// the flat wall things (lever, switch, writing) drawn as decals. The painting (model 13) is one too, with its
        /// picture from TMOBJ.GR.
        /// </summary>
        private int Get3DModelIndex(int objectId)
        {
            int modelIndex = FirstGameModelIndex(objectId);

            if (modelIndex >= 0 || !IsUw2 || _3DModels == null)
                return modelIndex;

            if (!_secondGameModels.TryGetValue(objectId, out modelIndex))
            {
                modelIndex = _3DModels.GetObjectModel(objectId);

                UW3DModel model = modelIndex >= 0 ? _3DModels.GetModel(modelIndex) : null;

                if (model == null || model.Faces == null || model.Faces.Count <= 1)
                    modelIndex = -1;

                _secondGameModels[objectId] = modelIndex;
            }

            return modelIndex;
        }

        /// <summary>The second game's object types and their models as Get3DModelIndex found them (-1 none).</summary>
        private readonly Dictionary<int, int> _secondGameModels = new Dictionary<int, int>();

        private static int FirstGameModelIndex(int objectId)
        {
            switch (objectId)
            {
                case ShrineObjectId: return UW3DModelImport.ModelIndex.Shrine;
                case SmallBoulderObjectId: return UW3DModelImport.ModelIndex.SmallBoulder;
                case MediumBoulderObjectId: return UW3DModelImport.ModelIndex.MediumBoulder;
                case LargeBoulderObjectIdA:
                case LargeBoulderObjectIdB: return UW3DModelImport.ModelIndex.LargeBoulder;
                case BridgeObjectId: return UW3DModelImport.ModelIndex.Bridge;
                case BenchObjectId: return UW3DModelImport.ModelIndex.Bench;
                case PillarObjectId: return UW3DModelImport.ModelIndex.Pillar;
                case GravestoneObjectId: return UW3DModelImport.ModelIndex.Gravestone;
                case MoongateObjectId: return UW3DModelImport.ModelIndex.Moongate;
                case TableObjectId: return UW3DModelImport.ModelIndex.Table;
                case ChestObjectId: return UW3DModelImport.ModelIndex.Chest;
                case NightstandObjectId: return UW3DModelImport.ModelIndex.Nightstand;
                case BarrelObjectId: return UW3DModelImport.ModelIndex.Barrel;
                case ChairObjectId: return UW3DModelImport.ModelIndex.Chair;
                case CrossbowBoltObjectId:
                case ArrowObjectId: return UW3DModelImport.ModelIndex.Arrow;
                default: return -1;
            }
        }

        /// <summary>
        /// Places a model at a free world position instead of in a tile - for
        /// flying projectiles (see UWEffectPictures.ShowFlying).
        ///
        /// Goes through the same build as a model in a tile; only position and rotation
        /// come from outside, and alignment to the tile centre is skipped.
        /// </summary>
        public GameObject SpawnModelAt(UWObject obj, int modelIndex, Vector3 position,
            Quaternion rotation, Transform parent)
        {
            // A flight's picture: in no tile list (AttachHealth).
            _spawnAppended = true;

            try
            {
                return Spawn3DModel(0, 0, obj, parent, modelIndex, position, rotation);
            }
            finally
            {
                _spawnAppended = false;
            }
        }

        /// <summary>How many bridges this build has spawned in the tile before this one (the chain's order), counting it.</summary>
        private int BridgesBefore(int x, int z)
        {
            int key = (z * UWWorldScale.TilesPerAxis) + x;

            _bridgesInTile.TryGetValue(key, out int before);
            _bridgesInTile[key] = before + 1;

            return before;
        }

        /// <summary>do_rect's rect_flagcol for the second game's bridge (uw2 3d/DRAWOBJ.C), by flags below the texture count.</summary>
        private static readonly int[] s_uw2BridgeFlagColours = { 0x8C, 0xC8 };

        /// <summary>The second game's bridge sides (register 0, do_rect's model 2): with flags of 2 and up the floor texture's
        /// first pixel (TxmCol, LOADGR.C load_tr_ems), else rect_flagcol by the flags; the face's own colour where neither is
        /// known.</summary>
        private static int Uw2BridgeSideColour(UWObject obj, int fallback)
        {
            if (obj.Flags < s_uw2BridgeFlagColours.Length)
                return s_uw2BridgeFlagColours[obj.Flags];

            byte[] pixels = obj.Texture != null ? obj.Texture.GetMainPaletteIndices() : null;

            return pixels != null && pixels.Length > 0 ? pixels[0] : fallback;
        }

        /// <summary>
        /// Shrine/ankh and boulders are some of the few objects that exist in the original as a
        /// real 3D model (baked into uw.exe, see
        /// UW3DModelImport) instead of a flat sprite. As with door frame and bridge,
        /// only the faces textured via original UVs carry the resolved
        /// 2D object graphic; faces without UV (node 007E) are solid-coloured in the original -
        /// here they point to the neutral white atlas tile, carry their palette colour as
        /// vertex colour and go into a separate submesh with _modelSolidMaterial.
        /// Falls back to the sprite (and returns null) if the model or the object's
        /// texture cannot be loaded.
        /// </summary>
        private GameObject Spawn3DModel(int xPos, int zPos, UWObject data, Transform parent, int modelIndex,
            Vector3? positionOverride = null, Quaternion? rotationOverride = null)
        {
            UW3DModel model = _3DModels.GetModel(modelIndex);

            if (model == null || model.Vertices.Count == 0 || model.Faces.Count == 0)
            {
                SpawnBillboard(xPos, zPos, data, parent);
                return null;
            }

            UWTextureRef resolved;

            // THE SECOND GAME'S MODEL TEXTURES (do_rect): a model whose colour record names textures draws its textured
            // faces with TMOBJ.GR's picture by the object's flags, not with the object's own picture (the shelf's is a
            // placeholder reading "shlf"); the first game's records have none. The bridge keeps its own rule (do_rect's
            // model 2 takes a floor texture when its flags pass the count).
            UWTexture modelPicture = data.Texture;

            if (IsUw2 && modelIndex != UW3DModelImport.ModelIndex.Bridge && _data != null && _data.GameData.Textures != null
                && _3DModels.TryGetModelTexture(modelIndex, data.Flags, out int tmObjIndex))
            {
                UWTexture tmObj = null;

                try
                {
                    tmObj = _data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.TMOBJ, tmObjIndex);
                }
                catch (System.Exception)
                {
                    tmObj = null;
                }

                if (tmObj != null)
                    modelPicture = tmObj;
            }

            if (!Resolve(modelPicture, false, out resolved))
            {
                SpawnBillboard(xPos, zPos, data, parent);
                return null;
            }

            // Some objects (e.g. the pillar) show a real wall texture in the original instead
            // of an object icon, and it can even differ from instance to instance
            // (see UWLevel.load_object_list, object id 352: the texture there comes via the
            // owner field from the wall texture list, not from the model itself). resolved.
            // IsArray indicates that - textured faces (00A8) then use the raw
            // model UV directly with the wall texture slice, no atlas rect.
            bool objectIsArrayTexture = resolved.IsArray && _dungeonMaterial != null;

            Vector3 position;
            System.Func<int, int> liveColour;
            List<int> liveKeys;
            List<Vector2> paletteData;
            int vertexCount;
            Mesh mesh = BuildModelMesh(xPos, zPos, data, modelIndex, model, resolved, modelPicture, objectIsArrayTexture,
                out position, out liveColour, out liveKeys, out paletteData, out vertexCount);

            // Models that fill a whole tile are structures and belong on the
            // tile grid, not on the object's sub-tile position.
            //
            // The bridge on level 1: its model spans -0.4 to +0.6 tiles in both
            // horizontal axes, so it is exactly one tile wide, but built offset by
            // a tenth of a tile. Together with the sub-tile position
            // (XY 3/3) the deck would end up one and a half units beside the tile - visible
            // as a gap at the transition from the rock ledge, and the creatures' ground ray
            // would fall through exactly there, so the goblin could not get onto the bridge.
            // Furniture such as chair or barrel stays untouched,
            // those rightly stand anywhere in the tile.
            // A freely placed model (projectile) brings its own position and is
            // not moved to the tile centre.
            if (!positionOverride.HasValue)
                position = AlignFullTileModel(position, xPos, zPos, mesh, UWHeadings.EighthToDegrees(data.Heading));

            GameObject obj = new GameObject("Model " + data.ID);
            obj.transform.SetParent(parent, false);
            obj.transform.position = positionOverride ?? position;

            if (rotationOverride.HasValue)
                obj.transform.rotation = rotationOverride.Value;
            else
                obj.transform.Rotate(Vector3.up, UWHeadings.EighthToDegrees(data.Heading));

            obj.AddComponent<MeshFilter>().sharedMesh = mesh;

            // The gem's and the moongate's colours follow the game; a repeated side would have added vertices without a
            // key, then the model keeps its first colours.
            if (liveColour != null && liveKeys.Count == vertexCount)
                obj.AddComponent<UWModelColourView>().Init(mesh, liveKeys, paletteData, _data, liveColour);

            // Submesh 0 (dungeon material) stays empty (0 triangles) if no wall/
            // floor-referencing face occurs - that is the vast majority of models
            // (shrine, boulder, bench, ...), but it costs nothing extra.
            Material solidMaterial = _modelSolidMaterial != null ? _modelSolidMaterial : resolved.Material;
            Material solidFrontMaterial = _modelSolidFrontMaterial != null && solidMaterial == _modelSolidMaterial
                ? _modelSolidFrontMaterial : GetSingleSided(solidMaterial);

            obj.AddComponent<MeshRenderer>().sharedMaterials = new Material[]
            {
                _dungeonMaterial != null ? _dungeonMaterial : resolved.Material,
                ModelFaceMaterial(resolved.Material),
                solidMaterial,
                GetSingleSided(ModelFaceMaterial(resolved.Material)),
                solidFrontMaterial
            };

            // ITS OWN TILE DOES NOT HIDE IT - floor, ceiling, walls; see UWOwnTile.
            // The model stays at its true height (the shrine on level 3, 28/44 at zpos 102, two
            // units in its floor and a little into the ceiling, as the original has it); the
            // shader only lets it win against those two planes. A projectile brings its own
            // position and is left alone.
            if (!positionOverride.HasValue)
                SetModelDepthRange(obj.GetComponent<MeshRenderer>(), Scene.Session.World.Queries.FloorHeightAt(position.x, position.z),
                    data.ID == BridgeObjectId ? BridgeTieBias + (BridgeStackBias * BridgesBefore(xPos, zPos)) : 0f);

            Vector3 boxCentre;
            Vector3 boxSize;

            // A BOX ROUND THE MODEL'S EXTENT is its body: the pointer's ray meets the box first and then the model's
            // drawn faces (UWPicker). The box is the core's (UWModelBody.Box): at least as tall and as wide as COMOBJ.DAT
            // says, and larger to be clicked for a model one walks over.
            ModelBox(mesh, data, resolved, out boxCentre, out boxSize);

            UWPickTarget pick = UWPickTarget.AttachBox(obj, boxCentre, boxSize);

            // A MODEL YOU WALK OVER behaves physically like a sprite. COMOBJ.DAT height 0 means "no collision" (see
            // HasNoCollision), and among the model objects that applies to ammunition: an arrow lies on the floor, you
            // walk over it, and it must block neither the player nor a creature's line of sight - hence walked through
            // and on the sprite layer, just like the sprite.
            if (HasNoCollision(data.ID))
            {
                pick.WalkedThrough = true;
                obj.layer = SpriteLayer;
            }

            // What lies under a bridge is covered by its deck - see UWOwnTile.RegisterBridge.
            if (data.ID == BridgeObjectId && !positionOverride.HasValue)
            {
                UWOwnTile.RegisterBridge(xPos, zPos, position.y);
                obj.AddComponent<UWBridgePlane>().Set(xPos, zPos);
            }
            else if (!positionOverride.HasValue)
                UWOwnTile.RegisterModelTile(xPos, zPos, data.XPos, data.YPos, GetBigRadius(data.ID),
                    _spawnChainIndex >= 0 ? _spawnChainIndex : UWOwnTile.MaxChainIndex);

            UWEntityInfo info = obj.AddComponent<UWEntityInfo>();
            info.ObjectData = data;
            info.IsModel = true;

            // A BRIDGE WITH A FLOOR TEXTURE IS NAMED AFTER THAT FLOOR (UWItemDescriptions.BridgeTextureDescription:
            // "a marble floor" in the first game, "a trapdoor" in the second).
            int bridgeTexture = UWItemDescriptions.BridgeTextureDescription(data);

            if (bridgeTexture >= 0)
            {
                DescribeByTexture(info, bridgeTexture);
                info.NamedByTexture = true;
            }
            else
                DescribeByName(info, data.ID + 1);

            // PICKABLE, BUT ONLY WHAT LIES ON THE FLOOR. Scenery
            // (shrine, bridge, pillar, barrel or table) is never taken along, but ammunition has a
            // model and can be dragged (the arrows on tile 2/9/44).
            //
            // The same gate as for the grab area above: only objects without collision
            // (COMOBJ.DAT height 0). Among the model objects those are exactly bolt and
            // arrow - scenery always has a height and therefore stays put.
            // ONLY THE AMMUNITION (the second game's shelf 0x169 has height 0 too, but cannot be taken in the
            // original): the arrow and the bolt are taken although COMOBJ's pickable bit is clear for them.
            info.CanBePickedUp = data.ID == ArrowObjectId || data.ID == CrossbowBoltObjectId;

            // A BLOW MEETS EVERY MODEL WITH A BODY: resolve_attack (UnderworldExhumed COMBAT.C)
            // takes any object its probe touches - every one with a height, the collision's test -
            // and do_damage gives it the hit sound and the flash; damage_object wears it by its
            // quality class, and a worn one becomes debris (remove_object, see UWThingDestruction).
            // A barrel or chest is smashed in and spills. A pillar or a bench is hit as well,
            // at the spot of the blow. Class 3 (pillar, shrine, boulders,
            // gravestone) takes the blow and no harm. THE BRIDGE stays out: height 2 under the
            // feet, and whether a stab on it meets it in the original is not known.
            // Which models have a body is the core's (UWBodies.HasBody: a height, not the bridge;
            // the arrow and the bolt have none).
            AttachHealth(obj, data);

            SpawnedCount++;

            return obj;
        }

        /// <summary>
        /// The mesh of a 3D model: the corners and triangles are the core's (UWModelShape), the pictures, the colours
        /// and the sorting of the faces onto the five submeshes are laid on here.
        /// Gives the object's place, the mesh's corner count, and what a model whose colours follow the game needs.
        /// </summary>
        private Mesh BuildModelMesh(int xPos, int zPos, UWObject obj, int modelIndex, UW3DModel model, UWTextureRef resolved,
            UWTexture modelPicture, bool objectIsArrayTexture, out Vector3 position, out System.Func<int, int> liveColour,
            out List<int> liveKeys, out List<Vector2> paletteData, out int vertexCount)
        {
            // Fallback UV in case the palette tiles are missing from the atlas (e.g. an old
            // atlas): the "most frequent pixel of the sprite graphic". The actual colour value comes
            // from the real palette (see below, _atlas.TryGetPaletteUv):
            // for solid-colour faces the original engine reads a fixed palette colour from
            // the model bytecode (nodes 0014/00BC/00BE/00D4/0016), not some pixel
            // of the object's 2D sprite graphic - the two have nothing to do with each other
            // content-wise.
            Vector2 fallbackSolid = new Vector2(0.5f, 0.5f);
            UWObjectAtlas.Entry entry;

            if (!objectIsArrayTexture && _atlas != null && _atlas.TryGetEntry(modelPicture, out entry) && entry.Size.y > 0)
            {
                fallbackSolid = new Vector2(
                    (entry.SolidPixel.x + 0.5f) / entry.Size.x,
                    (entry.SolidPixel.y + 0.5f) / entry.Size.y);
            }

            Vector2 uvOrigin = resolved.UvRect.position;
            Vector2 uvSize = resolved.UvRect.size;

            // Model space is normalised to 1.0 = one tile width (UWModelShape.ModelScale).
            const float ModelScale = UWModelShape.ModelScale;

            // Computed up front, because node 008C ("reach up to the ceiling", see below) needs
            // to know the object's Y position to derive the local target height from it.
            Vector3 modelPosition = UWViewpoint.ToEngine(UWDrawnPlace.Model(xPos, zPos, obj));

            float localCeiling = UWWorldScale.CeilingHeight - modelPosition.y;

            // Each face gets its own vertex copies instead of shared indices, since UVs
            // differ per face (textured vs. solid-coloured) - Unity only knows
            // one UV per vertex index, not per face corner. One shared vertex pool
            // for two submeshes: some models (e.g. the gravestone) mix wall-texture
            // faces with solid-coloured faces that run on different materials/shaders
            // (see TextureNumber resolution below) - a triangle only references
            // vertices, no reason to split the vertex pool.
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>(); // xy = UV, z = array slice (only relevant for submesh 0)
            // Vertex colour: always white for textured/array faces (no effect). For
            // solid-colour faces (see below) it carries the actual palette colour -
            // the UV there ALWAYS points to the same neutral white atlas tile, never directly to a
            // palette tile. Reason: two corners of a triangle with different
            // Gouraud brightness would otherwise have two different palette tiles as UV - the
            // GPU interpolates UVs linearly, and the path between two arbitrary atlas cells
            // runs right through completely unrelated neighbouring graphics (visible
            // garbage). Colour values, on the other hand, can be interpolated safely.
            List<Color32> colors = new List<Color32>();

            // Second UV set for the palette renderer: x the palette index, y the
            // additional darkening of the vertex PLUS ONE. The one is also the
            // marker: zero means "not a solid-colour face", there the shader takes the
            // index from the texture as usual.
            //
            // Two numbers instead of three so the channel stays narrow - it has to be present on
            // EVERY mesh the palette shader draws, including the
            // wall geometry (see UWChunkGeometry).
            //
            // A separate channel, because the colour path already uses UV set 0 and the vertex colour
            // differently: there the UV points to a white tile and the vertex colour
            // carries the final colour. Both paths have to share the same mesh.
            List<Vector2> paletteList = new List<Vector2>();
            List<int> arrayTriangles = new List<int>();
            List<int> atlasTriangles = new List<int>();

            // Separate submesh for the solid-colour faces, see _modelSolidMaterial.
            List<int> solidTriangles = new List<int>();

            // THE FACES SEEN FROM ONE SIDE (the inner sides of the Void's bridges are see-through in
            // the original): a face lying in the plane of its back-face test is wound towards the side the
            // test shows and goes on a material that culls its back (UW3DModelLayering.FaceFronts). The wall-texture faces
            // keep their submesh, whose material culls its back already.
            List<int> atlasFrontTriangles = new List<int>();
            List<int> solidFrontTriangles = new List<int>();

            // COLOURS THAT FOLLOW THE GAME (UWModelColourView): the large blackrock gem paints its facets and body by the
            // game's state (UWBlackrockGemLook), each vertex keeping its face's colour register; the moongate its link's
            // colour plus the clock step plus the record colour (UWMoongateLook), each vertex keeping its face's record colour.
            bool gem = IsUw2 && modelIndex == UWBlackrockGemLook.Model;
            bool moongate = modelIndex == UWMoongateLook.Model && UWMoongateLook.HasColourLink(obj);
            int gateLink = moongate ? obj.Quantity : 0;
            System.Func<int, int> liveColourOf = gem
                ? key => UWBlackrockGemView.ColourNow(Session.PlayerState.Record.FileUw2, key)
                : moongate ? key => UWMoongateLook.Colour(gateLink, key, UWModelColourView.GameTime) : (System.Func<int, int>)null;
            List<int> liveKeyList = liveColourOf != null ? new List<int>() : null;

            // THE CORNERS AND TRIANGLES OF EVERY FACE ARE THE CORE'S (UWModelShape):
            // the layered corners in the mesh's axes (the original paints in program order, e.g.
            // the chest's bands), the corners that reach the ceiling at this room's height, the fan or the ear clipping,
            // and the winding of a face seen from one side.
            UWModelShape shape = UWModelShape.Build(model, localCeiling);
            int faceAt = -1;

            foreach (UW3DModelFace face in model.Faces)
            {
                int baseIndex = verts.Count;
                faceAt++;

                // Textured faces (00A8/00B4/00CE/00A0) always show the graphic of the
                // object itself (obj.Texture) - for most models an atlas icon,
                // for some (pillar, see UWLevel.LoadObjectList ID 352) a real
                // wall texture that differs per instance (resolved.IsArray). The
                // model UV (Face.Uvs) only defines HOW the texture is laid over the geometry,
                // not WHICH one - the model's internal "TextureNumber" is not used.
                bool useArraySlice = face.Uvs != null && objectIsArrayTexture;

                // A TEXTURED SIDE UP TO THE CEILING (the pillar) REPEATS ITS PICTURE instead of
                // stretching it over the whole height (texels would be many times too tall). The
                // pillar's picture is TMOBJ.GR 0-3 (UWLevel, object 352), 8 by 32 texels; the
                // model lays its width across a side (U 0..1 over an eighth of a tile, one texel a
                // unit), and in the original the texels are square - so the picture repeats every
                // 32 units. In the atlas a texture cannot wrap, so the side is cut into pieces of
                // one repeat each, anchored at the world height as the walls are. A DELIBERATE
                // DEVIATION in the way: the original draws one quad whose
                // texture coordinates run in texel units over the whole height and wrap in its
                // rasterizer; the picture is the same.
                if (face.Uvs != null && !useArraySlice && face.VertexIndices.Count == 4
                    && face.VertexIndices.Exists(at => model.CeilingVertexIndices.Contains(at))
                    && AddRepeatedSide(model, face, ModelScale, localCeiling, modelPosition.y, resolved,
                        verts, uvs, colors, paletteList, atlasTriangles))
                    continue;

                for (int i = 0; i < face.VertexIndices.Count; i++)
                {
                    int vertexIndex = face.VertexIndices[i];

                    // The corner is the shape's - a corner that reaches the ceiling (node 008C) stands at this room's.
                    verts.Add(UWViewpoint.ToEngine(shape.Positions[shape.FaceStart[faceAt] + i]));

                    if (useArraySlice)
                    {
                        uvs.Add(new Vector3(face.Uvs[i].X, face.Uvs[i].Y, resolved.Slice));
                        colors.Add(new Color32(255, 255, 255, 255));
                        paletteList.Add(Vector2.zero);
                        liveKeyList?.Add(-1);
                    }
                    else if (face.Uvs != null)
                    {
                        // V mirrored (1-y): the model UV counts V from top to bottom as in the
                        // original, but the baked atlas tile (see UWObjectAtlasBuilder)
                        // follows Unity texture convention (V from bottom to top) - without
                        // the flip the gravestone graphic would be upside down. The model import
                        // reads the raw 16-bit value/65535, so it is already
                        // guaranteed to be clamped to 0..1 - no additional wrapping needed
                        // (folding by modulo BEFORE the flip would jump back to 1 instead of 0 at
                        // UV=1.0 and give visible image noise on bridge/gravestone - a plain flip is continuous).
                        uvs.Add(uvOrigin + Vector2.Scale(new Vector2(face.Uvs[i].X, 1f - face.Uvs[i].Y), uvSize));
                        colors.Add(new Color32(255, 255, 255, 255));
                        paletteList.Add(Vector2.zero);
                        liveKeyList?.Add(-1);
                    }
                    else
                    {
                        // Solid-colour faces (no UV in the original) carry a real palette colour
                        // in the original (see UW3DModelImport colour records/ColorIndex).
                        // GOURAUD FACES shade their BASE colour: in UW.EXE the Gouraud base
                        // comes from the D4 register and the rasterizer dithers that colour between
                        // adjacent shade levels per vertex. The AltColorIndex would only look right on the
                        // chest; the chair would get a grey seat and back instead of brown.
                        // The small per-vertex raw value from D4 (0-5 observed) is taken with a
                        // factor of 1 as a LIGHT.DAT level (ModelShadeToLightLevel). For solid-colour faces the
                        // UV always points to the neutral white tile (WhitePaletteIndex, see
                        // below) - the actual colour is carried by the vertex colour, so that two
                        // corners of different brightness do not need a UV interpolated across
                        // the atlas. The barrel is darkened by Gouraud like every other model.
                        int faceColor = face.ColorIndex;

                        // THE SECOND GAME'S BED (do_rect's model 0x1D): the original's beds have their own
                        // colours. Registers 2 and 3 come from the bed's owner field - 2 the owner * 4 + 5,
                        // 3 the owner * 4 - not from the colour record.
                        if (IsUw2 && modelIndex == BedModel && (face.ColorRegister == 2 || face.ColorRegister == 3))
                            faceColor = ((obj.Owner << 2) + (face.ColorRegister == 2 ? 5 : 0)) & 0xFF;

                        // THE SECOND GAME'S BRIDGE SIDES (do_rect's model 2, uw2 3d/DRAWOBJ.C): the Void's bridges have grey sides like their
                        // floor in the original.
                        // Register 0 is the floor texture's colour (TxmCol, its first pixel) when the flags pass the texture
                        // count, else rect_flagcol by the flags - not the colour record's 0x8F. The first game sets neither.
                        if (IsUw2 && modelIndex == UW3DModelImport.ModelIndex.Bridge && face.ColorRegister == 0)
                            faceColor = Uw2BridgeSideColour(obj, faceColor);

                        if (liveColourOf != null)
                        {
                            int key = gem ? face.ColorRegister : face.ColorIndex;
                            int keyColour = liveColourOf(key);

                            if (keyColour >= 0)
                                faceColor = keyColour;

                            liveKeyList.Add(key);
                        }

                        int paletteIndex = faceColor;

                        // Kept separate for the palette renderer: it does not need the
                        // already darkened colour but the RAW index and the
                        // darkening as a separate number - darkening happens only in the shader,
                        // together with the distance-based darkening.
                        int rawIndex = faceColor;
                        int extraDarkness = 0;

                        if (face.IsGouraud
                            && _data != null && _data.GameData.LightLevels != null
                            && model.VertexDarkValues.TryGetValue(vertexIndex, out byte dark))
                        {
                            int level = Mathf.Clamp(dark * ModelShadeToLightLevel, 0,
                                Mathf.Min(GouraudMaxLevel, UWLightLevels.LevelCount - 1));
                            paletteIndex = _data.GameData.LightLevels.Remap(level, faceColor);
                            extraDarkness = level;
                        }
                        else if (!face.IsGouraud && face.ShadeLevel > 0
                            && _data != null && _data.GameData.LightLevels != null)
                        {
                            // FLAT FACES are darkened by their shade level too: UW.EXE draws the
                            // BC colour through the same shade table (e.g.
                            // the chest outline at level 5, the inner sides of the chair legs at 2).
                            int level = Mathf.Clamp(face.ShadeLevel * ModelShadeToLightLevel, 0, UWLightLevels.LevelCount - 1);
                            paletteIndex = _data.GameData.LightLevels.Remap(level, faceColor);
                            extraDarkness = level;
                        }

                        paletteList.Add(new Vector2(rawIndex, extraDarkness + 1));

                        Vector2 whiteUv;

                        if (_atlas != null && _atlas.TryGetPaletteUv(UWObjectAtlas.WhitePaletteIndex, out whiteUv))
                            uvs.Add(whiteUv);
                        else
                            uvs.Add(uvOrigin + Vector2.Scale(fallbackSolid, uvSize));

                        UWColor32 resolvedColor = _data != null
                            ? _data.GameData.Palettes.GetPalette(0).GetUWColor(paletteIndex)
                            : new UWColor32(255, 255, 255, 255);

                        colors.Add(new Color32(resolvedColor.R, resolvedColor.G, resolvedColor.B, 255));
                    }
                }

                // Three targets: wall texture, atlas graphic, solid-colour face. The third
                // is recognised by the face having no UV at all in the model.
                bool oneSided = shape.FaceOneSided[faceAt];
                List<int> targetTriangles = useArraySlice
                    ? arrayTriangles
                    : face.Uvs != null
                        ? (oneSided ? atlasFrontTriangles : atlasTriangles)
                        : (oneSided ? solidFrontTriangles : solidTriangles);

                // The face's triangles are the shape's, as corner numbers within the face.
                foreach (int corner in shape.FaceTriangles[faceAt])
                    targetTriangles.Add(baseIndex + corner);
            }

            Mesh mesh = new Mesh();
            mesh.vertices = verts.ToArray();
            // No ApplyUVs here: the UVs above are already final atlas/array coordinates
            // (mixed from textured and palette faces), not a single
            // normalised set that would still have to be scaled by a single UvRect.
            // A single Vector3 channel for both submeshes: the decal shader
            // expects float2 and simply reads x/y only, the unused z (array slice) does
            // no harm.
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, paletteList);
            mesh.SetColors(colors);
            mesh.subMeshCount = 5;
            mesh.SetTriangles(arrayTriangles, 0);
            mesh.SetTriangles(atlasTriangles, 1);
            mesh.SetTriangles(solidTriangles, 2);
            mesh.SetTriangles(atlasFrontTriangles, 3);
            mesh.SetTriangles(solidFrontTriangles, 4);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            position = modelPosition;
            liveColour = liveColourOf;
            liveKeys = liveKeyList;
            paletteData = paletteList;
            vertexCount = verts.Count;

            return mesh;
        }

        /// <summary>The box of a model's body in the mesh's space (the core's UWModelBody.Box), from the mesh's bounds, the
        /// object's COMOBJ entry and its picture's size.</summary>
        private void ModelBox(Mesh mesh, UWObject obj, UWTextureRef resolved, out Vector3 centre, out Vector3 size)
        {
            UWCommonObjectProperties.Entry entry = default(UWCommonObjectProperties.Entry);
            bool table = _data != null && _data.GameData.CommonObjectProperties != null
                && _data.GameData.CommonObjectProperties.TryGet(obj.ID, out entry);
            Bounds bounds = mesh.bounds;
            UWVector3 boxCentre;
            UWVector3 boxSize;

            UWModelBody.Box(new UWVector3(bounds.center.x, bounds.center.y, bounds.center.z),
                new UWVector3(bounds.size.x, bounds.size.y, bounds.size.z), bounds.min.y, HasNoCollision(obj.ID), table,
                entry.Height, entry.Radius, resolved.Size.x, resolved.Size.y, out boxCentre, out boxSize);

            centre = UWViewpoint.ToEngine(boxCentre);
            size = UWViewpoint.ToEngine(boxSize);
        }

        private UWTexture GetTexture(UWTexture.TextureTypes source, int index)
        {
            try
            {
                return _data.GameData.Textures.GetTextureByType(source, index);
            }
            catch
            {
                return null;
            }
        }

        private string GetDescription(int stringIndex)
        {
            try
            {
                return _data.GameData.Strings.Blocks[4].Strings[stringIndex];
            }
            catch
            {
                return string.Empty;
            }
        }


        /// <summary>The world position of a door (the core's UWDrawnPlace.Door), with the editor's two switches: whether
        /// the door's sub-tile position counts at all, and the reference point it counts from.</summary>
        private Vector3 GetDoorTranslation(int xPos, int zPos, UWObject doorObject)
        {
            UWSettings settings = Scene.Tuning;

            return UWViewpoint.ToEngine(UWDrawnPlace.Door(xPos, zPos, doorObject,
                settings == null || settings.UseDoorSubTilePosition,
                settings != null ? settings.DoorSubTileReference : UWSettings.DefaultDoorSubTileReference,
                DoorAssemblyHalfDepth));
        }

        private void SpawnDoor(int xPos, int zPos, UWTile tile, UWObject doorObject, Transform parent)
        {
            // Secret door (327, 0x0147): according to game knowledge (not docs) it shows the tile's
            // wall texture instead of the door graphic - disguised as part of the wall. Needs
            // its own geometry/UV handling (Texture2DArray slice instead of object atlas rect),
            // see SpawnSecretDoor.
            // 335 is the same secret door open (see UWLevel: two groups of eight).
            if (UWObjectIds.IsSecretDoor(doorObject.ID))
            {
                SpawnSecretDoor(xPos, zPos, tile, doorObject, parent);
                return;
            }

            // The portcullis has no model in the reference either; its bars are built by hand. There is no grille graphic - all thirteen images
            // in DOORS.GR are solid doors, and the reference's formula (58 + id and 7)
            // reads past the end of the level table for the portcullis, which only has six
            // door entries (58 to 63). No differently coloured
            // portcullis is known in the original, so it is not the tile's wall texture either
            // as with the secret door. That leaves fixed geometry with a fixed colour - as here.
            //
            // Portcullis (326, 0x0146): not a sprite/quad like a normal door, but a
            // grille of bars which according to game knowledge (not docs) is pulled vertically up into the
            // ceiling instead of swinging open. The real grille geometry could not be found in
            // any of the accessible data sources (model table, DOORS.GR, TMOBJ.GR,
            // TMFLAT.GR), hence built procedurally.
            // 334 is the same portcullis open.
            if (UWObjectIds.IsPortcullis(doorObject.ID))
            {
                SpawnPortcullis(xPos, zPos, tile, doorObject, parent);
                return;
            }

            UWTextureRef resolved;

            if (!Resolve(doorObject.Texture, false, out resolved) || resolved.IsArray)
            {
                UnresolvedCount++;
                return;
            }

            float bottom;
            float height;
            Mesh mesh = BuildDoorMesh(doorObject, resolved, out bottom, out height);

            GameObject door = new GameObject(string.Format("Door ({0},{1})", xPos, zPos));
            door.transform.SetParent(parent, false);

            Vector3 translation = GetDoorTranslation(xPos, zPos, doorObject);
            door.transform.position = translation;
            door.transform.Rotate(Vector3.up, UWHeadings.EighthToDegrees(doorObject.Heading));

            door.AddComponent<MeshFilter>().sharedMesh = mesh;
            door.AddComponent<MeshRenderer>().sharedMaterial = DoorLeafMaterial(resolved.Material);
            UWPickTarget.AttachMesh(door, mesh);

            DoorMover mover = door.AddComponent<DoorMover>();
            mover.RotationPoint = (Quaternion.Euler(0f, UWHeadings.EighthToDegrees(doorObject.Heading), 0f) * new Vector3(-DoorHingeOffset, 0f, 0f)) + translation;
            mover.DoorDirection = doorObject.DoorDirection;

            door.AddComponent<UWDoor>();

            BindDoor(door, doorObject, mover);

            UWEntityInfo info = door.AddComponent<UWEntityInfo>();
            info.ObjectData = doorObject;
            info.IsDoor = true;
            DescribeByName(info, GetDoorStringIndex(doorObject));

            SpawnDoorFrames(xPos, zPos, tile, doorObject, bottom, height, parent, mover);

            SpawnedCount++;
        }

        /// <summary>
        /// The mesh of a door's leaf: the shape is the core's (UWDoorGeometry.Leaf), the picture is laid on here by each
        /// face's tag. Gives the leaf's bottom and height, which the frame
        /// is built to.
        /// </summary>
        private Mesh BuildDoorMesh(UWObject doorObject, UWTextureRef resolved, out float bottom, out float height)
        {
            // At the door's own height as the original draws it, not the tile's floor (UWDoorRecord.DrawnZPos).
            float meshBottom = UWUnits.ZPosToWorld(new UWDoorRecord(doorObject).DrawnZPos);

            // The door texture is 32x64, the door leaf only occupies its lower part.
            // Height, width and UV range come from the measured outline of the graphic.
            float meshHeight = DoorHeight;
            float halfWidth = DoorHalfWidth;
            float uMin = 0f;
            float uMax = 1f;
            float vMin = 0f;
            float vMax = 1f;

            UWObjectAtlas.Entry entry;

            if (_atlas != null && _atlas.TryGetEntry(doorObject.Texture, out entry) && entry.OpaqueSize.y > 0)
            {
                meshHeight = entry.OpaqueSize.y;
                halfWidth = entry.OpaqueSize.x * 0.5f;

                uMin = (float)entry.OpaqueMin.x / entry.Size.x;
                uMax = (float)(entry.OpaqueMin.x + entry.OpaqueSize.x) / entry.Size.x;
                vMin = (float)entry.OpaqueMin.y / entry.Size.y;
                vMax = (float)(entry.OpaqueMin.y + entry.OpaqueSize.y) / entry.Size.y;
            }

            // From here on we work with final atlas coordinates instead of normalised values, because
            // the narrow sides (see below) point to a different atlas tile than the
            // door graphic itself - a single UvRect scaling at the end (as otherwise via
            // ApplyUVs) would not be sufficient for that.
            Vector2 uvOrigin = resolved.UvRect.position;
            Vector2 uvSize = resolved.UvRect.size;

            // Narrow sides: in the original a real palette colour - THE DOOR LEAF MODEL'S (0xE, UW3DModelImport.ModelIndex.
            // DoorLeaf). The door frame's colour (model 1) is next to it in the first game (0xEB against 0xEC) but a much darker
            // brown in the second (0x93 against 0x8F) - and the frame itself is drawn in the wall's colour there anyway (rect_cols
            // flag 0x20). Not a pixel from the door graphic itself. Fallback to the "most frequent
            // sprite pixel" trick in case the palette tiles are ever missing from the atlas
            // or no model import (UW.EXE) is available.
            byte doorFrameColor = _3DModels != null
                ? _3DModels.GetPrimaryPaletteIndex(UW3DModelImport.ModelIndex.DoorLeaf)
                : (byte)0;
            Vector2 solid;

            if (_atlas == null || doorFrameColor == 0 || !_atlas.TryGetPaletteUv(doorFrameColor, out solid))
            {
                Vector2 fallbackNormalised = new Vector2(0.5f, 0.5f);

                if (_atlas != null && _atlas.TryGetEntry(doorObject.Texture, out entry) && entry.Size.y > 0)
                {
                    fallbackNormalised = new Vector2(
                        (entry.SolidPixel.x + 0.5f) / entry.Size.x,
                        (entry.SolidPixel.y + 0.5f) / entry.Size.y);
                }

                solid = uvOrigin + Vector2.Scale(fallbackNormalised, uvSize);
            }

            UWDoorShape shape = UWDoorGeometry.Leaf(halfWidth, meshBottom, meshBottom + meshHeight);

            Vector2 uvA = uvOrigin + Vector2.Scale(new Vector2(uMax, vMin), uvSize);
            Vector2 uvB = uvOrigin + Vector2.Scale(new Vector2(uMin, vMin), uvSize);
            Vector2 uvC = uvOrigin + Vector2.Scale(new Vector2(uMin, vMax), uvSize);
            Vector2 uvD = uvOrigin + Vector2.Scale(new Vector2(uMax, vMax), uvSize);

            // Both broad sides carry the same UVs. The door is a flat graphic: from
            // one side it reads correctly, from the other it is necessarily
            // mirrored - like a real door whose lock moves to the other side
            // when you walk around it.
            //
            // Narrow sides solid-coloured: in the original they do not show the door graphic.
            Vector2[] uVs = new Vector2[shape.Positions.Count];

            for (int quad = 0; quad < shape.QuadCount; quad++)
            {
                int at = quad * 4;

                switch (shape.QuadTags[quad])
                {
                    case UWDoorGeometry.LeafFront:
                        uVs[at] = uvA;
                        uVs[at + 1] = uvB;
                        uVs[at + 2] = uvC;
                        uVs[at + 3] = uvD;
                        break;

                    case UWDoorGeometry.LeafBack:
                        uVs[at] = uvB;
                        uVs[at + 1] = uvA;
                        uVs[at + 2] = uvD;
                        uVs[at + 3] = uvC;
                        break;

                    default:
                        uVs[at] = solid;
                        uVs[at + 1] = solid;
                        uVs[at + 2] = solid;
                        uVs[at + 3] = solid;
                        break;
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "Door";
            mesh.SetVertices(ToEngine(shape.Positions));
            mesh.SetTriangles(shape.Triangles, 0);

            // No ApplyUVs: uVs already contains final atlas coordinates (see above).
            mesh.uv = uVs;

            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            bottom = meshBottom;
            height = meshHeight;

            return mesh;
        }

        /// <summary>A core shape's corners as the engine's.</summary>
        private static List<Vector3> ToEngine(List<UWVector3> points)
        {
            List<Vector3> result = new List<Vector3>(points.Count);

            for (int i = 0; i < points.Count; i++)
                result.Add(UWViewpoint.ToEngine(points[i]));

            return result;
        }

        /// <summary>
        /// Portcullis (326, 0x0146): procedural bar grille (vertical + horizontal
        /// bars), striped in the palette slots 106 to 110 of the blue-grey row as measured on
        /// an original screenshot (see BuildPortcullisMesh). Moves vertically into the ceiling via PortcullisMover
        /// instead of swinging open like a door.
        /// </summary>
        private void SpawnPortcullis(int xPos, int zPos, UWTile tile, UWObject doorObject, Transform parent)
        {
            if (_decalMaterial == null)
            {
                UnresolvedCount++;
                return;
            }

            float bottom;
            float height;
            Mesh collisionMesh;
            Mesh mesh = BuildPortcullisMesh(doorObject, out bottom, out height, out collisionMesh);

            // Do not raise it by its full height - in the original a narrow strip of the grille
            // stays visible at the bottom of the frame (considerably less than 20%).
            //
            // It is not capped at (ceiling height - door height): that would practically eat up the lift on high
            // tiles. CeilingHeight is a flat 256, with a tile floor height of
            // 192 and DoorHeight 52 only 256-192-52 = 12 units of lift would remain instead of the
            // intended 46.8. The cap is also unnecessary - above the door opening there is
            // solid masonry including the lintel anyway (see SpawnDoorFrames), behind which
            // the raised part of the grille disappears. That is exactly how the
            // original hides it too.
            float liftHeight = height * 0.9f;

            GameObject portcullis = new GameObject(string.Format("Portcullis ({0},{1})", xPos, zPos));
            portcullis.transform.SetParent(parent, false);

            Vector3 translation = GetDoorTranslation(xPos, zPos, doorObject);
            portcullis.transform.position = translation;
            portcullis.transform.Rotate(Vector3.up, UWHeadings.EighthToDegrees(doorObject.Heading));

            portcullis.AddComponent<MeshFilter>().sharedMesh = mesh;
            // Separate material: like the one for solid-colour model faces, but without the face
            // facing the viewer (see UWLevelMaterials.Portcullis).
            portcullis.AddComponent<MeshRenderer>().sharedMaterial =
                _portcullisMaterial != null ? _portcullisMaterial : _decalMaterial;

            // TWO COLLIDERS WITH DIFFERENT JOBS.
            //
            // The ray for look, click and strike only hits the BARS - through
            // the gaps you reach what lies behind, as in the original. The
            // visual mesh is not directly suitable for that: its faces are deliberately wound
            // back to front (UWDoorGeometry.Portcullis), and rays only hit front faces. Hence a
            // separate collision mesh with every triangle in BOTH windings.
            //
            // The PLAYER, on the other hand, is stopped by a generous box that fills the whole
            // opening - just as the original presumably puts a rough frame around
            // closed doors and grilles. With Unity's one-sided movement collision
            // the visual mesh as collider would let you slip in through the front face and get stuck on the back face.
            //
            // That box is not an engine collider here, the player's motion is the core's; what is here is the
            // body the pointer's ray meets, the bars' own triangles.
            UWPickTarget.AttachMesh(portcullis, collisionMesh);

            PortcullisMover mover = portcullis.AddComponent<PortcullisMover>();
            mover.LiftHeight = liftHeight;
            mover.ShutSoundId = Session.Game.Facts.Sound.PortcullisShutSound;

            portcullis.AddComponent<UWDoor>();

            // A BODY FOR BLOWS (in the second game a blow at a portcullis wears the
            // weapon, and a special weapon's door power lifts it). The damage follows the
            // original's damage_object as for every door: COMOBJ gives the portcullis (0x146) quality class 3 in both
            // games, so it takes nothing and is never smashed - the blow lands, the weapon wears (frp_check, 2 * (id & 7)
            // in 12, always for it) and the powers fire.
            BindDoor(portcullis, doorObject, mover);

            UWEntityInfo info = portcullis.AddComponent<UWEntityInfo>();
            info.ObjectData = doorObject;
            info.IsDoor = true;
            DescribeByName(info, GetDoorStringIndex(doorObject));

            SpawnDoorFrames(xPos, zPos, tile, doorObject, bottom, height, parent, mover);

            SpawnedCount++;
        }

        /// <summary>
        /// The meshes of a portcullis: the bars' shape is the core's (UWDoorGeometry.Portcullis - the counts and measures
        /// and their accounts are there), the tones are laid on here by each
        /// stripe's tag. The second mesh is the one a ray meets: the same bars from both sides.
        /// </summary>
        private Mesh BuildPortcullisMesh(UWObject doorObject, out float bottom, out float height, out Mesh collisionMesh)
        {
            // At the door's own height as the original draws it, not the tile's floor (UWDoorRecord.DrawnZPos).
            float meshBottom = UWUnits.ZPosToWorld(new UWDoorRecord(doorObject).DrawnZPos);
            float meshHeight = DoorHeight;

            Vector2 whiteUv = Vector2.zero;

            if (_atlas != null)
                _atlas.TryGetPaletteUv(UWObjectAtlas.WhitePaletteIndex, out whiteUv);

            // MEASURED ON THE ORIGINAL (a screenshot with the lantern, directly in front of the
            // grille). The colour sequences of individual image rows and columns were evaluated; the pixels are
            // scaled up 3.33x horizontally and 4x vertically (320x200 to 4:3).
            //
            // ALL colours are slots of ONE blue-grey row (96 to 111), without any
            // scatter: 106 (#4D4D65), 107 (#414159), 108 (#393949), 109 (#31313D),
            // 110 (#242431). With lantern and zero distance brightness level 0 applies, which in
            // LIGHT.DAT is the identity - so the observed colours ARE the palette colours.
            //
            // EACH COLOUR IS A FACE OF ITS OWN, not a gradient: the colour sequences are
            // hard blocks with exact palette values, and a rendering glitch in the original shows the triangles per colour
            // twisted. Hence fixed stripes here.
            //
            // Vertical bar, 6 pixels wide, from left to right:
            //   110 110 108 106 106 109
            // Horizontal bar, 7 image rows high, from top to bottom, symmetrical:
            //   110 109 107 106 107 109 110
            // Identical in all three visible horizontal bars.
            //
            // NOT REPRODUCED: along a vertical bar the light stripe gets darker
            // towards the bottom (106 at the top, 107 from about the middle), while the horizontal
            // bars are equally bright at all heights. Where that comes from is open - a
            // distance shading that only affects the vertical ones makes no sense, and
            // a per-vertex darkening would contradict the fixed stripes. For us
            // the distance shading comes uniformly from the shader.
            //
            // About the row: LIGHT.DAT maps 106 over levels 0..7 to 106 106 107 107
            // 108 109 109 110 - so the stripe colours are exactly the ones a bar of
            // base colour 106 takes on with increasing darkening. The original still colours the
            // faces individually, which is why palette slots are listed here and not
            // darkening values.
            UWPalette barPalette2 = _data != null ? _data.GameData.Palettes.GetPalette(0) : null;

            // THE SECOND GAME: 106 to 110 are the shades of the
            // model's own colour (104 in UW.EXE) at five light levels; UW2.EXE colours the same model grey 202, and the
            // second game's slots 106 to 110 are a skin tone. UWPortcullisLook takes the levels of the model's colour
            // through the game's light table - the first game's are 106 to 110.
            int barBase = _3DModels != null ? _3DModels.GetPrimaryPaletteIndex(UW3DModelImport.ModelIndex.Portcullis) : UWPortcullisLook.FirstGameBase;
            int[] stripeIndices = UWPortcullisLook.StripeIndices(barBase != 0 ? barBase : UWPortcullisLook.FirstGameBase, _data != null ? _data.GameData.LightLevels : null);
            Color32 tone106 = GetPaletteColour(barPalette2, stripeIndices[0], new Color32(76, 76, 100, 255));
            Color32 tone107 = GetPaletteColour(barPalette2, stripeIndices[1], new Color32(64, 64, 88, 255));
            Color32 tone108 = GetPaletteColour(barPalette2, stripeIndices[2], new Color32(56, 56, 72, 255));
            Color32 tone109 = GetPaletteColour(barPalette2, stripeIndices[3], new Color32(48, 48, 60, 255));
            Color32 tone110 = GetPaletteColour(barPalette2, stripeIndices[4], new Color32(36, 36, 48, 255));

            // Stripes of equal width; two identical ones side by side make one of double
            // width. Horizontal from bottom to top.
            //
            // Vertical MIRRORED relative to the image: you see the FAR face of the
            // bar (UWDoorGeometry.Portcullis), and from that side its pattern appears
            // mirrored. The stripes are arranged here so that the image is right
            // again.
            Color32[] verticalStripes = { tone109, tone106, tone106, tone108, tone110, tone110 };
            Color32[] horizontalStripes = { tone110, tone109, tone107, tone106, tone107, tone109, tone110 };

            // One quad a stripe, tagged with the stripe's number across its bar and whether the bar lies. The picture is
            // the atlas's neutral white, the tone is the corners' colour.
            UWDoorShape shape = UWDoorGeometry.Portcullis(DoorHalfWidth, meshBottom, meshBottom + meshHeight);
            List<Vector3> verts = ToEngine(shape.Positions);
            List<int> triangles = shape.Triangles;
            List<Vector2> uvs = new List<Vector2>(verts.Count);
            List<Color32> colors = new List<Color32>(verts.Count);

            for (int quad = 0; quad < shape.QuadCount; quad++)
            {
                int tag = shape.QuadTags[quad];
                Color32[] stripes = (tag & UWDoorGeometry.PortcullisHorizontal) != 0 ? horizontalStripes : verticalStripes;
                Color32 tone = stripes[tag & UWDoorGeometry.PortcullisStripeMask];

                for (int corner = 0; corner < 4; corner++)
                {
                    uvs.Add(whiteUv);
                    colors.Add(tone);
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = "Portcullis";
            mesh.SetVertices(verts);
            mesh.SetTriangles(triangles, 0);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);

            // Second UV set for the palette renderer, derived from the vertex colours.
            //
            // This works in ONE pass, because every face of the grille already carries a
            // uniform colour (one separate quad per stripe, not a
            // gradient), as in the original, where every colour is a face of its own.
            //
            // The bar colours already are palette colours (slots 106 to 110, see above), so
            // the nearest palette slot gives back exactly those indices. Darkening zero - in the original these
            // faces are flat, not shaded.
            List<Vector2> paletteData = new List<Vector2>(colors.Count);

            UWPalette barPalette = _data != null ? _data.GameData.Palettes.GetPalette(0) : null;

            foreach (Color32 barColour in colors)
            {
                float index = barPalette != null
                    ? barPalette.GetNearestIndex(barColour.r, barColour.g, barColour.b)
                    : 0f;

                paletteData.Add(new Vector2(index, 1f));
            }

            mesh.SetUVs(1, paletteData);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            // The mesh a ray meets: every triangle in BOTH windings (see SpawnPortcullis, two colliders).
            Mesh colliderMesh = new Mesh();
            colliderMesh.name = "Portcullis (Collision)";
            colliderMesh.SetVertices(verts);

            List<int> bothSides = new List<int>(triangles);

            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                bothSides.Add(triangles[i]);
                bothSides.Add(triangles[i + 2]);
                bothSides.Add(triangles[i + 1]);
            }

            colliderMesh.SetTriangles(bothSides, 0);
            colliderMesh.RecalculateBounds();

            bottom = meshBottom;
            height = meshHeight;
            collisionMesh = colliderMesh;

            return mesh;
        }

        /// <summary>A palette colour, or the fallback value if there is no palette.</summary>
        private static Color32 GetPaletteColour(UWPalette palette, int index, Color32 fallback)
        {
            if (palette == null)
                return fallback;

            UWColor32 colour = palette.GetUWColor(index);

            return new Color32(colour.R, colour.G, colour.B, 255);
        }


        /// <summary>
        /// Secret door (327, 0x0147): instead of the door graphic from the object atlas it shows the
        /// wall texture of its own tile (Texture2DArray slice, as with the door frame in
        /// SpawnDoorFrames) - so it blends visually seamlessly into the wall. Otherwise
        /// the same geometry/mechanics as a normal door (DoorMover, frame).
        /// </summary>
        private void SpawnSecretDoor(int xPos, int zPos, UWTile tile, UWObject doorObject, Transform parent)
        {
            if (_dungeonMaterial == null)
            {
                UnresolvedCount++;
                return;
            }

            float bottom;
            float height;
            bool flatSides;
            Mesh mesh = BuildSecretDoorMesh(tile, doorObject, out bottom, out height, out flatSides);

            GameObject door = new GameObject(string.Format("SecretDoor ({0},{1})", xPos, zPos));
            door.transform.SetParent(parent, false);

            Vector3 translation = GetDoorTranslation(xPos, zPos, doorObject);
            door.transform.position = translation;
            door.transform.Rotate(Vector3.up, UWHeadings.EighthToDegrees(doorObject.Heading));

            door.AddComponent<MeshFilter>().sharedMesh = mesh;
            door.AddComponent<MeshRenderer>().sharedMaterials = flatSides
                ? new[] { _dungeonMaterial, DoorLeafMaterial(_decalMaterial) }
                : new[] { _dungeonMaterial };
            UWPickTarget.AttachMesh(door, mesh);

            DoorMover mover = door.AddComponent<DoorMover>();
            mover.RotationPoint = (Quaternion.Euler(0f, UWHeadings.EighthToDegrees(doorObject.Heading), 0f) * new Vector3(-DoorHingeOffset, 0f, 0f)) + translation;
            mover.DoorDirection = doorObject.DoorDirection;

            door.AddComponent<UWDoor>();

            BindDoor(door, doorObject, mover);

            UWEntityInfo info = door.AddComponent<UWEntityInfo>();
            info.ObjectData = doorObject;
            info.IsDoor = true;
            DescribeByName(info, GetDoorStringIndex(doorObject));

            SpawnDoorFrames(xPos, zPos, tile, doorObject, bottom, height, parent, mover);

            SpawnedCount++;
        }

        /// <summary>
        /// The mesh of a secret door's leaf: the shape is the core's (UWDoorGeometry.Leaf), the tile's wall picture is laid on here.
        /// With flatSides the narrow sides are a second submesh in
        /// one colour of the object atlas.
        /// </summary>
        private Mesh BuildSecretDoorMesh(UWTile tile, UWObject doorObject, out float bottom, out float height, out bool flatSides)
        {
            // At the door's own height as the original draws it, not the tile's floor (UWDoorRecord.DrawnZPos).
            float meshBottom = UWUnits.ZPosToWorld(new UWDoorRecord(doorObject).DrawnZPos);
            float meshHeight = DoorHeight;

            UWDoorShape shape = UWDoorGeometry.Leaf(DoorHalfWidth, meshBottom, meshBottom + meshHeight);
            List<Vector3> vertices = ToEngine(shape.Positions);

            // Both broad sides carry the same tile wall texture as the surroundings, but
            // according to the user's comparison with the original deliberately shifted slightly against it - in the
            // original a small recognisable offset stays visible in the joints (the
            // door is disguised but does not merge completely invisibly with the wall). Without
            // the offset it was completely invisible in testing.
            Vector2 secretDoorUvOffset = new Vector2(3f / 64f, 2f / 64f);

            // THE NARROW SIDES IN ONE COLOUR, THE WALL TEXTURE'S FIRST PIXEL (a flat brown strip in the original): do_door
            // draws the secret door as model 0xF, whose
            // colour is the caller's texture colour (rect_cols flag 0x20) - the first pixel of the tile's wall texture, in the
            // second game its TxmCol, filled the same way (UnderworldExhumed DRAWOBJ.C do_rect, LOADGR.C load_tr_ems). As the
            // door leaves' sides: a palette colour of the object atlas on the door leaf material, its own submesh. Without the
            // atlas colour the sides keep a point of the wall texture.
            Vector2 sideUv;
            bool hasFlatSides = TryGetWallFirstPixelUv(tile.TextureWall, out sideUv) && _decalMaterial != null;
            List<int> triangles = new List<int>();
            List<int> sideTriangles = hasFlatSides ? new List<int>() : triangles;
            List<Vector3> texCoords = new List<Vector3>(vertices.Count);

            for (int quad = 0; quad < shape.QuadCount; quad++)
            {
                int tag = shape.QuadTags[quad];
                bool face = tag == UWDoorGeometry.LeafFront || tag == UWDoorGeometry.LeafBack;

                // Without the atlas colour a narrow side keeps ONE point of the wall picture: that of a corner of the front
                // face (the first quad) - its second for the left side and the bottom, its first for the right, its third
                // for the top.
                int sideCorner = tag == UWDoorGeometry.LeafRight ? 0 : tag == UWDoorGeometry.LeafTop ? 2 : 1;

                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 uv;

                    if (face)
                        uv = GetWallUv(vertices[(quad * 4) + corner]) + secretDoorUvOffset;
                    else if (hasFlatSides)
                        uv = sideUv;
                    else
                        uv = GetWallUv(vertices[sideCorner]);

                    texCoords.Add(new Vector3(uv.x, uv.y, tile.TextureWall));
                }

                List<int> into = face ? triangles : sideTriangles;

                for (int index = 0; index < 6; index++)
                    into.Add(shape.Triangles[(quad * 6) + index]);
            }

            Mesh mesh = new Mesh();
            mesh.name = "SecretDoor";
            mesh.SetVertices(vertices);
            mesh.subMeshCount = hasFlatSides ? 2 : 1;
            mesh.SetTriangles(triangles, 0);

            if (hasFlatSides)
                mesh.SetTriangles(sideTriangles, 1);

            mesh.SetUVs(0, texCoords);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            bottom = meshBottom;
            height = meshHeight;
            flatSides = hasFlatSides;

            return mesh;
        }

        /// <summary>
        /// Where the raw description of a door lies (block 4), with the "_" between article and name.
        ///
        /// The condition word is not inserted here: the look (UWItemDescriptions) does it when
        /// LOOKING, because the condition changes with
        /// every hit, whereas here a value from spawn time would be frozen. Doing it in both places would
        /// also fail: the "_" is used up by the first insertion, the second
        /// finds no separator and prepends its word ("massive an sturdy open door").
        /// </summary>
        private static int GetDoorStringIndex(UWObject doorObject)
        {
            return doorObject.ID + 1;
        }

        // ------------------------------------------------- Descriptions read live
        //
        // An entity's description is read from the strings each time it is asked for, not frozen at
        // spawn time, so a language switched while the game runs names it anew
        // (UWEntityInfo.DescribeBy). What is read is the same string of
        // block 4 or 10 at the index of spawn time, the same wall writing.

        private void DescribeByName(UWEntityInfo info, int stringIndex)
        {
            info.DescribeBy(() => GetDescription(stringIndex));
        }

        private void DescribeByTexture(UWEntityInfo info, int index)
        {
            info.DescribeBy(() => GetTextureDescription(index));
        }

        private void DescribeByWriting(UWEntityInfo info, UWObject obj)
        {
            int prefix;
            int text;

            try
            {
                prefix = UWObjectMechanics.GetWritingPrefixIndex(obj);
                text = UWObjectMechanics.GetWritingTextIndex(obj);
            }
            catch
            {
                info.Description = string.Empty;

                return;
            }

            info.DescribeBy(() => BuildWritingText(prefix, text));
        }

        /// <summary>
        /// Frame left, right and above the door. They use the tile's wall texture
        /// and thus the geometry's Texture2DArray, not the object atlas.
        ///
        /// In the original the narrow sides do not show the wall texture but are
        /// solid-coloured - so all their corners are placed on the same texture point.
        ///
        /// The three parts are coupled to the door (door) and only block while it is closed -
        /// see the end of this method.
        /// </summary>
        private void SpawnDoorFrames(int xPos, int zPos, UWTile tile, UWObject doorObject, float bottom, float doorHeight, Transform parent, IUsableDoor door)
        {
            float textureShift = Scene.Tuning != null ? Scene.Tuning.DoorFrameTextureShift : 0.5f;

            // The door plane for the painter's partition of the tile's objects (UWOwnTile.ClearDoors).
            bool acrossX = doorObject.Heading == 2 || doorObject.Heading == 6;
            Vector3 doorAt = GetDoorTranslation(xPos, zPos, doorObject);

            UWOwnTile.RegisterDoor(xPos, zPos, acrossX, acrossX ? doorAt.x : doorAt.z);

            if (_dungeonMaterial == null)
                return;

            float top = bottom + doorHeight;
            float ceiling = UWWorldScale.CeilingHeight;

            // The three parts' shapes are the core's (UWDoorGeometry): the post
            // at x from -32 to -16, the post at x from 16 to 32 and the lintel above the door, each two faces with the
            // wall's picture and one narrow face towards the opening. Those narrow faces and the lintel's underside:
            // in the original solid dark grey (#171717, determined by screenshot comparison - see RevealPaletteIndex),
            // not the wall texture and not the 0xEB colour of the door leaf.
            UWPickTarget right = SpawnFrame(xPos, zPos, tile, doorObject, "DoorFrame right", parent, textureShift,
                UWDoorGeometry.FrameRight(bottom, top));
            UWPickTarget left = SpawnFrame(xPos, zPos, tile, doorObject, "DoorFrame left", parent, textureShift,
                UWDoorGeometry.FrameLeft(bottom, top));
            UWPickTarget lintel = SpawnFrame(xPos, zPos, tile, doorObject, "DoorLintel", parent, textureShift,
                UWDoorGeometry.Lintel(top, ceiling));

            // In the original frames have no collision of their own. They belong to the door object, and
            // its collision block sits 24 higher when the door is open - just above the head of the
            // character (see UWDoorRecord.OpenRaise). So you walk through under an open door including its frame,
            // but cannot get past a closed one.
            if (door != null)
            {
                // A missile on the frame hits the DOOR (UWEntityInfo.PartOf).
                UWEntityInfo doorInfo = door is Component doorComponent
                    ? doorComponent.GetComponent<UWEntityInfo>()
                    : null;

                foreach (UWPickTarget part in new[] { right, left, lintel })
                {
                    UWEntityInfo partInfo = part != null ? part.GetComponent<UWEntityInfo>() : null;

                    if (partInfo != null)
                        partInfo.PartOf = doorInfo;
                }
            }
        }

        private UWPickTarget SpawnFrame(int xPos, int zPos, UWTile tile, UWObject doorObject, string name, Transform parent, float textureShift, UWDoorShape shape)
        {
            GameObject frame = new GameObject(name);
            frame.transform.SetParent(parent, false);
            frame.transform.position = GetDoorTranslation(xPos, zPos, doorObject);
            frame.transform.Rotate(Vector3.up, UWHeadings.EighthToDegrees(doorObject.Heading));

            Mesh mesh = BuildFrameMesh(tile, name, textureShift, shape);

            frame.AddComponent<MeshFilter>().sharedMesh = mesh;
            frame.AddComponent<MeshRenderer>().sharedMaterial = _dungeonMaterial;
            UWPickTarget pick = UWPickTarget.AttachMesh(frame, mesh);

            UWEntityInfo info = frame.AddComponent<UWEntityInfo>();
            info.TileData = tile;
            DescribeByTexture(info, tile.TextureWall + 1);

            return pick;
        }

        /// <summary>The mesh of a frame part: the shape is the core's (UWDoorGeometry), the wall's picture or the reveal's
        /// one colour is laid on here by each face's tag.</summary>
        private Mesh BuildFrameMesh(UWTile tile, string name, float textureShift, UWDoorShape shape)
        {
            List<Vector3> vertices = ToEngine(shape.Positions);

            // Solid-colour corners point to the fixed notch/reveal slice instead of the
            // tile's wall texture. Without loaded .exe palette data (_revealSlice == -1)
            // it falls back to the wall texture instead of showing no face at all.
            int revealSlice = _revealSlice >= 0 ? _revealSlice : tile.TextureWall;

            List<Vector3> texCoords = new List<Vector3>(vertices.Count);

            for (int quad = 0; quad < shape.QuadCount; quad++)
            {
                bool solid = shape.QuadTags[quad] == UWDoorGeometry.FrameSolid;

                for (int corner = 0; corner < 4; corner++)
                {
                    float slice = solid ? revealSlice : tile.TextureWall;
                    Vector2 uv = solid ? new Vector2(0.5f, 0.5f) : GetWallUv(vertices[(quad * 4) + corner], textureShift);

                    texCoords.Add(new Vector3(uv.x, uv.y, slice));
                }
            }

            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.SetUVs(0, texCoords);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            return mesh;
        }

        /// <summary>Wall textures tile over 64 units, as with the dungeon geometry. shift moves
        /// the texture sideways by that many tiles (see UWSettings.DoorFrameTextureShift).</summary>
        private static Vector2 GetWallUv(Vector3 vertex, float shift = 0f)
        {
            return new Vector2((vertex.x / 64f) + shift, vertex.y / 64f);
        }


        private string GetTextureDescription(int index)
        {
            try
            {
                return _data.GameData.GetTextureDescription(index);
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>Finished display text of a wall inscription: lead-in ("The writing
        /// reads: ") plus the actual text, both from string block 8 - see
        /// UWObjectMechanics.GetWritingPrefixIndex/GetWritingTextIndex. Trailing
        /// line breaks are dropped, inner ones stay (some texts are multi-line).</summary>
        private string BuildWritingText(int prefixIndex, int textIndex)
        {
            try
            {
                string prefix = _data.GameData.GetReadableText(prefixIndex) ?? string.Empty;
                string text = _data.GameData.GetReadableText(textIndex) ?? string.Empty;

                // Built only to be shown (looked at or used): what the writing teaches (GitHub issue 19).
                Session.Knowledge.SawString(UWKnowledgeSources.WritingBlock, textIndex, null);

                return (prefix.TrimEnd('\r', '\n') + text).TrimEnd('\r', '\n');
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// Burning light sources get a point light. There are none in the nine levels of UW1
        /// - all light comes from the player's torch - but the
        /// case belongs here as soon as something burning is dropped.
        /// </summary>
        private void AddLightIfSource(GameObject host, UWObject obj, float height)
        {
            if (_data == null || _data.GameData.ObjectProperties == null)
                return;

            int brightness = _data.GameData.ObjectProperties.GetLightBrightness(obj.ID);

            if (brightness <= 0)
                return;

            GameObject lightObject = new GameObject("Light");
            lightObject.transform.SetParent(host.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);

            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.74f, 0.45f);
            light.range = brightness * LightRangePerBrightness;
            light.intensity = LightBrightnessAtOneTile * UWWorldScale.TileSize * UWWorldScale.TileSize;
            light.shadows = LightShadows.None;
        }
    }
}
