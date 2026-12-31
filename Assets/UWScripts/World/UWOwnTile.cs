using UnityEngine;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// The shader rule "what stands in a tile is not covered by that tile's own floor, ceiling or
    /// walls" (Assets/UWShaders/UWOwnTile.hlsl). Its names live in UWShaderIds (OwnTileKeyword, OwnTile, BigRadius,
    /// KeyBonus, ChainIndex, ModelFloorY and the globals), with every other shader name of the game; its globals are
    /// written through UWShaderGlobals.
    ///
    /// The original paints tile by tile from the back to the front, and what stands in a tile after
    /// that tile. Who uses the rule: every creature (UWCritterAnimator; the lurker in its water, a goblin's arm at a
    /// wall), the item sprites, thrown ones included
    /// (UWLevelMaterials), and the single-coloured faces of the 3D models - the shrine on level 3, 28/44
    /// (UWLevelMaterials, UWPaletteRenderPath, UWObjectSpawner). The palette copies of a material take
    /// the keyword over from their source (UWPaletteRenderPath.GetPaletteBillboard).
    /// </summary>
    public static class UWOwnTile
    {
        private static Texture2D s_floorHeights;

        /// <summary>
        /// The floor height of every tile of the level, for the sprite rule (a thrown mushroom falling past a ledge, its
        /// centre still over the higher tile but already below its floor, would show over that floor - in the original it
        /// is covered). A sprite whose
        /// pivot lies below its own tile's floor keeps its true depth, so the floor covers it; the
        /// original never has an object below its tile's floor, only our physics passes through that
        /// state. Set on every level build and every rebuild after a height change (UWLevelPicture).
        /// Solid tiles count as the ceiling. The second channel holds the tile type (0 solid to 9,
        /// UWTile.TileTypeEnum), for the line of sight through diagonals (UWOwnTileBehindRock).
        /// </summary>
        public static void SetFloorHeights(UWDataImport.UWData.UWLevel level, UWDataImport.UWData.UWTileQueries queries)
        {
            if (level == null)
            {
                UWShaderGlobals.SetFloat(UWShaderIds.FloorHeightsReady, 0f);
                return;
            }

            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_floorHeights == null)
            {
                s_floorHeights = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);
                s_floorHeights.name = "UW Floor Heights";
                s_floorHeights.filterMode = FilterMode.Point;
                s_floorHeights.wrapMode = TextureWrapMode.Clamp;
            }

            Color[] pixels = new Color[size * size];

            // The third channel names the liquid, 1 water and 2 lava - the palette renderer's grime
            // leaves those floors alone (UWPaletteEffects.hlsl, UWGrimeLevel).
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    UWDataImport.UWData.UWTile tile = level.GetTile(x, y);
                    float floor = tile == null || tile.TileType == UWDataImport.UWData.UWTile.TileTypeEnum.solid
                        ? UWDataImport.UWData.UWWorldScale.CeilingHeight : tile.FloorHeight;

                    float type = tile == null ? 0f : (float)(int)tile.TileType;

                    float liquid = queries == null || tile == null ? 0f
                        : queries.IsWaterTile(tile) ? 1f
                        : queries.IsLavaTile(tile) ? 2f
                        : 0f;

                    pixels[(y * size) + x] = new Color(floor, type, liquid, 0f);
                }
            }

            s_floorHeights.SetPixels(pixels);
            s_floorHeights.Apply(false, false);
            UWShaderGlobals.SetTexture(UWShaderIds.FloorHeights, s_floorHeights);
            UWShaderGlobals.SetFloat(UWShaderIds.FloorHeightsReady, 1f);
        }

        private static Texture2D s_doorPlanes;

        private static Color[] s_doorPixels;

        /// <summary>
        /// THE DOOR OF EVERY TILE, for the painter's partition (creatures behind a door must not show over the door and
        /// its lintel). The original sorts the objects of a
        /// tile with a door into those beyond the door plane, the door, and those on the viewer's
        /// side (seg033_2EEF_43B, seg033_2EEF_281) - and a big creature just behind the door is
        /// handed to the door's tile. Per tile: r = 1 with a door, g = 1 when the door plane lies
        /// across the X axis (heading 2 or 6), b = the plane's world coordinate on that axis.
        /// Cleared before a level's objects are spawned, filled by UWObjectSpawner, applied after.
        /// </summary>
        public static void ClearDoors()
        {
            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_doorPixels == null)
                s_doorPixels = new Color[size * size];
            else
                System.Array.Clear(s_doorPixels, 0, s_doorPixels.Length);

            if (s_modelPixels == null)
                s_modelPixels = new Color[size * size];
            else
                System.Array.Clear(s_modelPixels, 0, s_modelPixels.Length);

            s_doorsApplied = false;
            DoorPlanesGeneration++;
            UWShaderGlobals.SetFloat(UWShaderIds.DoorPlanesReady, 0f);
        }

        /// <summary>Counts the level builds, so a bridge destroyed with the old level does not clear
        /// the new level's tile (UWBridgePlane).</summary>
        public static int DoorPlanesGeneration { get; private set; }

        /// <summary>Whether the level build has applied the planes; a bridge registered or removed
        /// later (a trap, a respawn) applies them again itself.</summary>
        private static bool s_doorsApplied;

        /// <summary>A door in tile x/z (world grid); the last one of a tile wins, as in the
        /// original.</summary>
        public static void RegisterDoor(int tileX, int tileZ, bool acrossX, float plane)
        {
            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_doorPixels == null || tileX < 0 || tileZ < 0 || tileX >= size || tileZ >= size)
                return;

            int at = (tileZ * size) + tileX;

            s_doorPixels[at] = new Color(1f, acrossX ? 1f : 0f, plane, s_doorPixels[at].a);
        }

        private const float BridgePlaneMargin = 1f;

        /// <summary>
        /// A BRIDGE'S DECK AS A LEVEL PLANE (the Wine of Compassion on level 6, 27/50, must not show
        /// through the floor plate over it). In the original the bridge, later in the
        /// tile's chain, is painted over what lies under it; the sprite test lets every sprite win against the
        /// geometry of its own tile. The deck height goes into the same per-tile plane as a door's
        /// (g = 2: the plane lies across Y), so what lies below the deck, seen from above, is covered
        /// by the tile's nearer surfaces - and the other way round. A door of the tile keeps its plane.
        /// </summary>
        public static void RegisterBridge(int tileX, int tileZ, float deckY)
        {
            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_doorPixels == null || tileX < 0 || tileZ < 0 || tileX >= size || tileZ >= size)
                return;

            int at = (tileZ * size) + tileX;

            if (s_doorPixels[at].r >= 0.5f)
                return;

            // A unit below the deck, so what lies on it (its pivot at the deck's height) stays on the
            // eye's side whatever the rounding.
            s_doorPixels[at] = new Color(1f, 2f, deckY - BridgePlaneMargin, s_doorPixels[at].a);

            if (s_doorsApplied)
                ApplyDoors();
        }

        /// <summary>The tile a world point lies in, as the shaders count it (UWPainterTileOf).</summary>
        public static Vector2Int TileOf(Vector3 world)
        {
            float size = UWDataImport.UWData.UWWorldScale.TileSize;

            return new Vector2Int(Mathf.FloorToInt((world.x + (size * 0.5f)) / size), Mathf.FloorToInt((world.z + (size * 0.5f)) / size));
        }

        /// <summary>The deck plane of a bridge in the tile of a world point (RegisterBridge, the plane a unit below the deck),
        /// false without one - for UWWorldPicker, which must not take what the deck covers.</summary>
        public static bool TryGetDeck(Vector3 world, out float planeY)
        {
            planeY = 0f;

            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;
            Vector2Int tile = TileOf(world);

            if (s_doorPixels == null || tile.x < 0 || tile.y < 0 || tile.x >= size || tile.y >= size)
                return false;

            Color plane = s_doorPixels[(tile.y * size) + tile.x];

            if (plane.r < 0.5f || plane.g < 1.5f)
                return false;

            planeY = plane.b;

            return true;
        }

        /// <summary>The bridge of the tile is gone (the plate over the Wine of Compassion is removed
        /// by a delete trap when lifted): what lay under it is free again. Called by UWBridgePlane
        /// when the bridge's object is destroyed, only for the level it was registered in.</summary>
        public static void UnregisterBridge(int tileX, int tileZ, int generation)
        {
            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_doorPixels == null || generation != DoorPlanesGeneration
                || tileX < 0 || tileZ < 0 || tileX >= size || tileZ >= size)
                return;

            int at = (tileZ * size) + tileX;

            if (s_doorPixels[at].r < 0.5f || s_doorPixels[at].g < 1.5f)
                return;

            // The model flag (alpha) stays - see RegisterModelTile.
            s_doorPixels[at] = new Color(0f, 0f, 0f, s_doorPixels[at].a);

            if (s_doorsApplied)
                ApplyDoors();
        }

        /// <summary>
        /// A 3D MODEL STANDS IN THE TILE (alpha of the tile's plane pixel; a flask of lamp oil behind a barrel of its own
        /// tile must not show through the barrel). The sprite test lets every sprite win against the surfaces of its own
        /// tile - right
        /// for the tile's floor and walls, which the original paints before its objects, wrong for
        /// a model among those objects, which the original sorts with them (seg033_2EEF_3CD). In a
        /// tile with a model a sprite is therefore covered by whatever of the tile is nearer than it
        /// (the door rule in UWPainterSpriteVisible), so the barrel in front hides the flask and one
        /// behind does not.
        ///
        /// BUT ONLY BY A MODEL THE ORIGINAL PAINTS AFTER THE SPRITE (level 7,
        /// 17/34: the ruby set into a gravestone must not be cut in half by the stone's front face; in the
        /// original it shows whole). Both stand on the same eighth, so their keys are equal, and the
        /// stable sort of seg033_2EEF_43B keeps the chain order: the gravestone comes first in the
        /// tile, the ruby is painted over it. So every model of the tile is noted with its eighth in
        /// the world (0 to 7 east and north), its radius when COMOBJ calls it big, and its place in
        /// the tile's chain, and the shader compares them with the sprite's (_ChainIndex, see
        /// UWObjectSpawner.SetPainterPlace). Four models per tile are kept; a fifth makes the tile
        /// fall back to the depth rule alone.
        /// </summary>
        public static void RegisterModelTile(int tileX, int tileZ, int eighthX, int eighthZ, int bigRadius,
            int chainIndex)
        {
            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_doorPixels == null || tileX < 0 || tileZ < 0 || tileX >= size || tileZ >= size)
                return;

            int at = (tileZ * size) + tileX;

            s_doorPixels[at].a = 1f;

            float model = 1f + Mathf.Clamp(eighthX, 0, 7) + (8 * Mathf.Clamp(eighthZ, 0, 7))
                + (64 * Mathf.Clamp(bigRadius, 0, 7)) + (512 * Mathf.Clamp(chainIndex, 0, MaxChainIndex));
            Color models = s_modelPixels[at];

            // r below zero: more than four, the tile keeps the depth rule alone.
            if (models.r >= 0f)
            {
                if (models.r == 0f)
                    models.r = model;
                else if (models.g == 0f)
                    models.g = model;
                else if (models.b == 0f)
                    models.b = model;
                else if (models.a == 0f)
                    models.a = model;
                else
                    models.r = -1f;
            }

            s_modelPixels[at] = models;

            if (s_doorsApplied)
                ApplyDoors();
        }

        /// <summary>The highest chain place kept; a sprite without one counts as the last.</summary>
        public const int MaxChainIndex = 63;

        private static Texture2D s_modelOrder;

        private static Color[] s_modelPixels;

        public static void ApplyDoors()
        {
            int size = UWDataImport.UWData.UWWorldScale.TilesPerAxis;

            if (s_doorPixels == null)
                return;

            if (s_doorPlanes == null)
            {
                s_doorPlanes = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);
                s_doorPlanes.name = "UW Door Planes";
                s_doorPlanes.filterMode = FilterMode.Point;
                s_doorPlanes.wrapMode = TextureWrapMode.Clamp;
            }

            s_doorPlanes.SetPixels(s_doorPixels);
            s_doorPlanes.Apply(false, false);

            if (s_modelOrder == null)
            {
                s_modelOrder = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);
                s_modelOrder.name = "UW Model Order";
                s_modelOrder.filterMode = FilterMode.Point;
                s_modelOrder.wrapMode = TextureWrapMode.Clamp;
            }

            if (s_modelPixels != null)
            {
                s_modelOrder.SetPixels(s_modelPixels);
                s_modelOrder.Apply(false, false);
            }

            UWShaderGlobals.SetTexture(UWShaderIds.ModelOrder, s_modelOrder);
            s_doorsApplied = true;
            UWShaderGlobals.SetTexture(UWShaderIds.DoorPlanes, s_doorPlanes);
            UWShaderGlobals.SetFloat(UWShaderIds.DoorPlanesReady, 1f);
        }

        /// <summary>Switches the rule on for a material.</summary>
        public static void Enable(Material material)
        {
            if (material == null)
                return;

            if (material.HasProperty(UWShaderIds.OwnTile))
                material.SetFloat(UWShaderIds.OwnTile, 1f);

            material.EnableKeyword(UWShaderIds.OwnTileKeyword);
        }

        /// <summary>Copies the switch from one material to another (the palette copies).</summary>
        public static void CopyTo(Material source, Material target)
        {
            if (source != null && target != null && source.IsKeywordEnabled(UWShaderIds.OwnTileKeyword))
                Enable(target);
        }

        /// <summary>The size of a tile and the height of the ceiling the shaders need to build the
        /// box. Without them the rule knows only the ground.</summary>
        public static void SetGlobals()
        {
            UWShaderGlobals.SetFloat(UWShaderIds.OwnTileSize, UWDataImport.UWData.UWWorldScale.TileSize);
            UWShaderGlobals.SetFloat(UWShaderIds.OwnTileCeilingY, UWDataImport.UWData.UWWorldScale.CeilingHeight);
        }
    }
}
