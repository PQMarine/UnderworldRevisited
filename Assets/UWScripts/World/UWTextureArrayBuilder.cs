using System.Collections.Generic;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// Builds a single Texture2DArray with all wall and floor textures of the game.
    ///
    /// Previously every single face got its own Texture2D - with around 1800
    /// walkable tiles that meant thousands of copies, each with its own material and thus
    /// without any batching.
    ///
    /// Deliberately shared across all nine levels instead of one array per level: the
    /// texture pool is global, one array per level would be nine nearly identical copies.
    /// The slice index is therefore directly the global texture id, which also saves
    /// converting table indices.
    ///
    /// Array instead of atlas, because walls tile their texture across the wall height
    /// (UV greater than 1). In an atlas that would bleed into the neighbouring texture.
    /// </summary>
    public static class UWTextureArrayBuilder
    {
        /// <summary>Edge length of all slices. Floors are 32x32 in the original and get doubled.</summary>
        public const int SliceResolution = UWDataImport.UWData.UWHeightMap.Size;

        /// <summary>Number of palette colour slices, see GetPaletteSliceOffset.</summary>
        private const int PaletteSwatchCount = 256;

        /// <summary>
        /// The floor textures start at this slice. Equals the number of wall textures;
        /// the floor textures follow directly.
        /// </summary>
        public static int GetFloorSliceOffset(DataImport data)
        {
            return data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL).Count;
        }

        /// <summary>
        /// From this slice on lie 256 solid-colour slices, one per palette index of the
        /// main palette (palette 0) - for parts that show a real palette colour in the
        /// original instead of a wall texture, but have to run on the same material/shader
        /// as the dungeon geometry: hand-built geometry like door frame narrow sides
        /// (see UWObjectSpawner.SpawnFrame) and solid-colour faces of real 3D models whose
        /// other faces show a wall texture (see UWObjectSpawner.Spawn3DModel - a textured
        /// and a solid-colour face in the same model must end up on the same material). Follows directly after the floor textures.
        /// NOT IN THE COLOUR ARRAY (Build): the dungeon shader takes their colour from the 256x1 table of
        /// BuildSwatchColours (AttachSwatches); the normal and index arrays still hold them as slices.
        /// </summary>
        public static int GetPaletteSliceOffset(DataImport data)
        {
            return GetFloorSliceOffset(data) + data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR).Count;
        }

        /// <param name="scalePasses">THE xBR TEXTURE SCALING: 0 the slices as they are, 2 every wall
        /// and floor scaled by xBR twice to 4x (UWXbrScaler). The shader reads the array by its 0..1 coordinate, so nothing
        /// else changes. Walls and floors only: the 256 palette colour slices, a third of the array at 4x, come from
        /// BuildSwatchColours.</param>
        /// <param name="smoothEnlarge">THE TEXTURES' LOOK SMOOTH: a texture smaller than a slice - the floors, 32 square - is brought to the
        /// slice's size bilinear instead of by the nearest pixel, so the filter has no 2x2 blocks to keep.</param>
        public static Texture2DArray Build(DataImport data, FilterMode filterMode = FilterMode.Point, int scalePasses = 0,
            bool smoothEnlarge = false)
        {
            List<UWTexture> walls = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);

            int paletteBase = walls.Count + floors.Count;
            int sliceCount = paletteBase;
            int size = SliceResolution << scalePasses;

            Texture2DArray array = new Texture2DArray(size, size, sliceCount, TextureFormat.RGBA32, true);
            array.name = scalePasses > 0 ? "UWTextures (xBR)" : "UWTextures";
            array.filterMode = filterMode;
            array.wrapMode = TextureWrapMode.Repeat;

            // The source pixels first (Unity's own calls stay on this thread), then the scaling on every core.
            Color32[][] slices = new Color32[paletteBase][];

            for (int i = 0; i < walls.Count; i++)
                slices[i] = GetPixels(walls[i], smoothEnlarge);

            for (int i = 0; i < floors.Count; i++)
                slices[walls.Count + i] = GetPixels(floors[i], smoothEnlarge);

            if (scalePasses > 0)
                System.Threading.Tasks.Parallel.For(0, paletteBase, i => slices[i] = Scaled(slices[i], scalePasses));

            for (int i = 0; i < paletteBase; i++)
                array.SetPixels32(slices[i], i);

            array.Apply(true, false);

            return array;
        }

        /// <summary>
        /// The normals for the "Remastered" render mode (see UWRemasterRenderPath).
        ///
        /// Same slice layout as Build, so the same meshes and UVs fit; the shader
        /// reads with the same coordinate. RGB holds the normal in tangent space,
        /// B the roughness (see GetNormalPixels), A the height, which the parallax in
        /// UWDungeon.shader reads.
        ///
        /// The height comes from UWHeightMapBuilder, from the detected
        /// JOINTS. Brightness only determines roughness.
        ///
        /// The Sobel operator WRAPS AROUND (modulo instead of clamping): the textures tile,
        /// a clamped edge would give a visible seam at every tile border.
        ///
        /// LINEAR, not sRGB - a normal is not a colour. Mipmaps, on the other hand, are
        /// wanted here: unlike the palette path, the average of two normals is a
        /// usable normal, and without mipmaps the relief shimmers in the distance.
        /// </summary>
        public static Texture2DArray BuildNormals(DataImport data, float strength)
        {
            List<UWTexture> walls = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);

            int paletteBase = walls.Count + floors.Count;
            int sliceCount = paletteBase + PaletteSwatchCount;

            Texture2DArray array = new Texture2DArray(SliceResolution, SliceResolution,
                sliceCount, TextureFormat.RGBA32, true, true);

            array.name = "UWTextures (normals)";
            array.filterMode = FilterMode.Trilinear;
            array.wrapMode = TextureWrapMode.Repeat;

            for (int i = 0; i < walls.Count; i++)
                array.SetPixels32(GetNormalPixels(walls[i], data.GameData.Profile.Game, strength, i), i);

            for (int i = 0; i < floors.Count; i++)
                array.SetPixels32(GetNormalPixels(floors[i], data.GameData.Profile.Game, strength, -1), walls.Count + i);

            // The solid-colour palette slices are flat - a face without a pattern has no
            // relief, and a derived one would be pure noise.
            Color32[] flat = GetFlatNormalPixels();

            for (int i = 0; i < PaletteSwatchCount; i++)
                array.SetPixels32(flat, paletteBase + i);

            array.Apply(true, false);

            return array;
        }

        /// <summary>
        /// THE SECOND GAME'S ICE SLICES (UWHeightMap.IceTexturesUw2), for the shader's own relief depth
        /// there (_IceRelief): one texel per slice of the colour array, 255 for an ice texture's wall or floor slice,
        /// 0 for anything else. In the second game a texture's number in either list is its T64.TR number. All 0 in the
        /// first game.
        ///
        /// THE SECOND GAME'S LAVA SLICES in the second channel (G): its lava is no palette range - its colours 16 to 23, the
        /// first game's lava, are none (UWPaletteRotation.IsLavaIndex) - but a texture TERRAIN.DAT gives the lava class
        /// (UWTerrainUw2.ClassLava: 60, 177 and 178). Such a slice glows as a whole, walls and floors.
        /// </summary>
        public static Texture2D BuildIceSliceTable(DataImport data)
        {
            List<UWTexture> walls = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);
            int sliceCount = walls.Count + floors.Count + PaletteSwatchCount;
            byte[] table = new byte[sliceCount * 2];

            if (data.GameData.Profile.Game == UWGame.Uw2)
            {
                foreach (int texture in UWHeightMap.IceTexturesUw2)
                {
                    if (texture < walls.Count)
                        table[texture * 2] = 255;

                    if (texture < floors.Count)
                        table[(walls.Count + texture) * 2] = 255;
                }

                UWTerrainUw2 terrain = data.GameData.Terrain != null ? data.GameData.Terrain.Uw2 : null;

                for (int texture = 0; terrain != null && texture < UWTerrainUw2.TextureCount; texture++)
                {
                    if (terrain.Class(texture) != UWTerrainUw2.ClassLava)
                        continue;

                    if (texture < walls.Count)
                        table[(texture * 2) + 1] = 255;

                    if (texture < floors.Count)
                        table[((walls.Count + texture) * 2) + 1] = 255;
                }
            }

            Texture2D tableTexture = new Texture2D(sliceCount, 1, TextureFormat.RG16, false, true);

            tableTexture.name = "UWTextures (ice slices)";
            tableTexture.filterMode = FilterMode.Point;
            tableTexture.wrapMode = TextureWrapMode.Clamp;
            tableTexture.SetPixelData(table, 0);
            tableTexture.Apply(false, false);

            return tableTexture;
        }

        /// <summary>The normal per pixel from the gradient of the height map
        /// (UWHeightMapBuilder); the blue channel carries the roughness from brightness.</summary>
        /// <param name="wall">The wall's number (its slice), -1 for a floor (UWHeightMapBuilder).</param>
        private static Color32[] GetNormalPixels(UWTexture texture, UWGame game, float strength, int wall)
        {
            Color32[] colours = GetPixels(texture);
            Color32[] target = new Color32[colours.Length];

            // Brightness is only used for roughness now - the shape comes from the joints.
            float[] brightness = new float[colours.Length];

            for (int i = 0; i < colours.Length; i++)
                brightness[i] = ((colours[i].r * 0.299f) + (colours[i].g * 0.587f)
                    + (colours[i].b * 0.114f)) / 255f;

            float[] heights = UWHeightMapBuilder.Build(colours, GetIndexPixels(texture), game, wall).Heights;

            for (int y = 0; y < SliceResolution; y++)
            {
                for (int x = 0; x < SliceResolution; x++)
                {
                    float left = SampleHeight(heights, x - 1, y - 1) + (2f * SampleHeight(heights, x - 1, y))
                        + SampleHeight(heights, x - 1, y + 1);
                    float right = SampleHeight(heights, x + 1, y - 1) + (2f * SampleHeight(heights, x + 1, y))
                        + SampleHeight(heights, x + 1, y + 1);
                    float down = SampleHeight(heights, x - 1, y - 1) + (2f * SampleHeight(heights, x, y - 1))
                        + SampleHeight(heights, x + 1, y - 1);
                    float up = SampleHeight(heights, x - 1, y + 1) + (2f * SampleHeight(heights, x, y + 1))
                        + SampleHeight(heights, x + 1, y + 1);

                    float slopeX = (right - left) * 0.25f;
                    float slopeY = (up - down) * 0.25f;

                    Vector3 normal = new Vector3(-slopeX * strength, -slopeY * strength, 1f).normalized;

                    // The blue channel does NOT hold the normal's Z - the shader reconstructs
                    // it from X and Y, since the normal always points out of the surface.
                    // The slot carries the ROUGHNESS instead.
                    target[(y * SliceResolution) + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(((normal.x * 0.5f) + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(((normal.y * 0.5f) + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(GetRoughness(brightness, x, y) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(heights[(y * SliceResolution) + x] * 255f), 0, 255));
                }
            }

            return target;
        }

        /// <summary>
        /// How rough a spot is, measured by how much its nine neighbours differ from each other.
        ///
        /// WHY: a specular highlight that is equally strong everywhere makes every surface
        /// look WET. Real stone only shines where it is smooth.
        /// A coarse-grained patch in the texture is rough stone, a calm area a polished
        /// or damp spot - the assumption is that bright is raised and dark is a joint, one
        /// derivative further. The values passed in are brightness, not heights.
        ///
        /// Nothing becomes fully smooth: the lower bound keeps even calm surfaces matte enough
        /// that they do not look like plastic.
        /// </summary>
        private static float GetRoughness(float[] heights, int x, int y)
        {
            float sum = 0f;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                    sum += SampleHeight(heights, x + dx, y + dy);
            }

            float mean = sum / 9f;
            float deviation = 0f;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                    deviation += Mathf.Abs(SampleHeight(heights, x + dx, y + dy) - mean);
            }

            deviation /= 9f;

            return Mathf.Lerp(RoughnessFloor, 1f, Mathf.Clamp01(deviation * RoughnessScale));
        }

        /// <summary>Even a completely calm spot is still this rough.</summary>
        private const float RoughnessFloor = 0.55f;

        /// <summary>From this brightness difference on, a spot counts as fully rough.</summary>
        private const float RoughnessScale = 8f;

        /// <summary>Wrap around instead of clamping - the textures tile.</summary>
        private static float SampleHeight(float[] heights, int x, int y)
        {
            int wrappedX = ((x % SliceResolution) + SliceResolution) % SliceResolution;
            int wrappedY = ((y % SliceResolution) + SliceResolution) % SliceResolution;

            return heights[(wrappedY * SliceResolution) + wrappedX];
        }

        /// <summary>A flat surface: normal straight out, half height.</summary>
        private static Color32[] GetFlatNormalPixels()
        {
            Color32[] target = new Color32[SliceResolution * SliceResolution];
            Color32 flat = new Color32(128, 128, 255, 128);

            for (int i = 0; i < target.Length; i++)
                target[i] = flat;

            return target;
        }

        /// <summary>
        /// FOR THE PALETTE RENDERER (used by UWPaletteRenderPath and UWRemasterRenderPath). Builds the same
        /// array as Build, but instead of finished colours each pixel holds the
        /// PALETTE INDEX in the red channel. The colour only arises in the shader via the
        /// colour table from UWShadePalette - only this makes the lighting of the
        /// original possible, which computes on indices and not on RGB.
        ///
        /// Same slice layout as Build, so GetFloorSliceOffset and
        /// GetPaletteSliceOffset apply unchanged. A palette colour slice here is simply
        /// its own index throughout.
        ///
        /// NO MIPMAPS, and that is deliberate: an averaged intermediate level of two
        /// indices is a third, completely unrelated index. The original had none
        /// anyway, it draws pixelated in the distance too. But in exchange we get
        /// shimmering on distant floors that does not exist today.
        ///
        /// LINEAR, not sRGB - otherwise Unity puts a gamma curve on the index.
        ///
        /// ONE BYTE per pixel, not four: an index needs no more, and the
        /// whole array thus costs a quarter of the colour array. Walls and floors are always
        /// opaque, so no second channel for transparency is needed -
        /// for sprites that will be different, see UWShadePalette.
        /// </summary>
        public static Texture2DArray BuildIndexed(DataImport data)
        {
            List<UWTexture> walls = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);

            int paletteBase = walls.Count + floors.Count;
            int sliceCount = paletteBase + PaletteSwatchCount;

            Texture2DArray array = new Texture2DArray(SliceResolution, SliceResolution,
                sliceCount, TextureFormat.R8, false, true);

            array.name = "UWTextures (indices)";
            array.filterMode = FilterMode.Point;
            array.wrapMode = TextureWrapMode.Repeat;

            for (int i = 0; i < walls.Count; i++)
                array.SetPixelData(GetIndexPixels(walls[i]), 0, i);

            for (int i = 0; i < floors.Count; i++)
                array.SetPixelData(GetIndexPixels(floors[i]), 0, walls.Count + i);

            for (int i = 0; i < PaletteSwatchCount; i++)
                array.SetPixelData(GetConstantIndexPixels((byte)i), 0, paletteBase + i);

            array.Apply(false, false);

            return array;
        }

        /// <summary>Like GetPixels, but the palette index is stored instead of its
        /// colour. Same flip and same upscaling of the 32x32 floors, so that the
        /// UVs fit unchanged.</summary>
        private static byte[] GetIndexPixels(UWTexture texture)
        {
            byte[] target = new byte[SliceResolution * SliceResolution];

            if (texture == null)
                return target;

            byte[] indices = texture.GetMainPaletteIndices();

            int width = texture.Width;
            int height = texture.Height;

            if (indices == null || width <= 0 || height <= 0
                || indices.Length < width * height)
                return target;

            for (int y = 0; y < SliceResolution; y++)
            {
                int sourceY = Mathf.Min(height - 1, (SliceResolution - 1 - y) * height / SliceResolution);

                for (int x = 0; x < SliceResolution; x++)
                {
                    int sourceX = Mathf.Min(width - 1, x * width / SliceResolution);

                    target[y * SliceResolution + x] = indices[sourceY * width + sourceX];
                }
            }

            return target;
        }

        /// <summary>A slice holding the same palette index everywhere.</summary>
        private static byte[] GetConstantIndexPixels(byte index)
        {
            byte[] target = new byte[SliceResolution * SliceResolution];

            for (int i = 0; i < target.Length; i++)
                target[i] = index;

            return target;
        }

        /// <summary>
        /// A texture that moves via palette rotation: its slice in the array and
        /// the finished images of all rotation steps.
        ///
        /// BECOMES OBSOLETE WITH THE PALETTE RENDERER: there the rotation table in
        /// UWShadePalette rotates the whole palette at once, and a single number as a
        /// uniform suffices instead of pre-baked images per texture.
        /// </summary>
        public struct AnimatedSlice
        {
            public int Slice;

            public Texture2D[] States;
        }

        /// <summary>
        /// THE WATER'S RELIEF MOVES WITH ITS COLOURS: for every wall and floor texture with the banks that rotate downwards (the first game's water, the second
        /// game's 0xE0 to 0xEF) the normal map of each rotation step, from the rotated colours and indices as BuildNormals
        /// makes it - the same states and cycle as BuildAnimatedSlices' colours, so UWAnimatedTextures copies both at one
        /// step. Lava stays flat (its glow takes the relief off in the shader anyway).
        /// </summary>
        public static List<AnimatedSlice> BuildAnimatedNormals(DataImport data, float strength)
        {
            List<AnimatedSlice> result = new List<AnimatedSlice>();
            List<UWTexture> walls = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);
            UWGame game = data.GameData.Profile.Game;

            for (int i = 0; i < walls.Count; i++)
                AddAnimatedNormals(game, walls[i], i, i, strength, result);

            for (int i = 0; i < floors.Count; i++)
                AddAnimatedNormals(game, floors[i], walls.Count + i, -1, strength, result);

            return result;
        }

        private static void AddAnimatedNormals(UWGame game, UWTexture texture, int slice, int wall, float strength, List<AnimatedSlice> result)
        {
            if (texture == null || !texture.HasPixels)
                return;

            bool lava = false;
            bool water = false;

            for (int i = 0; i < texture.PaletteIndices.Length; i++)
            {
                byte index = texture.PaletteIndices[i];

                if (UWPaletteRotation.IsUpIndex(game, index))
                    lava = true;
                else if (UWPaletteRotation.IsDownIndex(game, index))
                    water = true;
            }

            if (!water)
                return;

            // The colours' cycle (BuildAnimatedSlices), lava's banks counted where a texture has both.
            int cycle = UWPaletteRotation.GetCycleLength(lava, water);

            if (cycle <= 1)
                return;

            Texture2D[] states = new Texture2D[cycle];

            for (int step = 0; step < cycle; step++)
            {
                byte[] rotated = new byte[texture.PaletteIndices.Length];

                for (int i = 0; i < rotated.Length; i++)
                    rotated[i] = (byte)UWPaletteRotation.GetSourceIndex(game, texture.PaletteIndices[i], step);

                Texture2D state = new Texture2D(SliceResolution, SliceResolution, TextureFormat.RGBA32, true, true);

                state.name = string.Format("UWRotation normals {0}_{1} step {2}", texture.TextureType, texture.Index, step);
                state.filterMode = FilterMode.Trilinear;
                state.wrapMode = TextureWrapMode.Repeat;
                state.SetPixels32(GetNormalPixels(texture.WithPixels(rotated), game, strength, wall));
                state.Apply(true, false);
                states[step] = state;
            }

            result.Add(new AnimatedSlice { Slice = slice, States = states });
        }

        /// <summary>
        /// Finds all wall and floor textures that use colours from the rotating
        /// palette ranges, and pre-builds the images of all rotation steps for each
        /// (see UWPaletteRotation). At runtime only the matching image is then
        /// copied into the slice - no computing per image.
        ///
        /// On level 1 these include the waterfalls, the lavafall and the water
        /// and lava floors; textures with just a few drops of the colour (the drain, for
        /// example) are included as well, because they rotate along in the original too.
        /// </summary>
        public static List<AnimatedSlice> BuildAnimatedSlices(DataImport data, FilterMode filterMode, int scalePasses = 0,
            bool smoothEnlarge = false)
        {
            List<AnimatedSlice> result = new List<AnimatedSlice>();

            List<UWTexture> walls = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.WALL);
            List<UWTexture> floors = data.GameData.Textures.GetTexturesByType(UWTexture.TextureTypes.FLOOR);

            // Each state's pixels are gathered first and scaled on every core afterwards, as in Build: one state after the
            // other on this thread would make the xBR switch stand still for seconds (the second game has 62 moving
            // textures with 358 states).
            List<Texture2D> pending = new List<Texture2D>();
            List<Color32[]> pendingPixels = new List<Color32[]>();
            UWGame game = data.GameData.Profile.Game;

            for (int i = 0; i < walls.Count; i++)
                AddIfAnimated(game, walls[i], i, filterMode, scalePasses, smoothEnlarge, result, pending, pendingPixels);

            for (int i = 0; i < floors.Count; i++)
                AddIfAnimated(game, floors[i], walls.Count + i, filterMode, scalePasses, smoothEnlarge, result, pending,
                    pendingPixels);

            if (scalePasses > 0)
                System.Threading.Tasks.Parallel.For(0, pendingPixels.Count, i => pendingPixels[i] = Scaled(pendingPixels[i], scalePasses));

            for (int i = 0; i < pending.Count; i++)
            {
                pending[i].SetPixels32(pendingPixels[i]);
                pending[i].Apply(true, false);
            }

            return result;
        }

        private static void AddIfAnimated(UWGame game, UWTexture texture, int slice, FilterMode filterMode, int scalePasses, bool smoothEnlarge,
            List<AnimatedSlice> result, List<Texture2D> pending, List<Color32[]> pendingPixels)
        {
            if (texture == null || !texture.HasPixels)
                return;

            bool lava = false;
            bool water = false;

            for (int i = 0; i < texture.PaletteIndices.Length; i++)
            {
                byte index = texture.PaletteIndices[i];

                // The banks that rotate, by game (the second game's are no lava or water, UWPaletteRotation).
                if (UWPaletteRotation.IsUpIndex(game, index))
                    lava = true;
                else if (UWPaletteRotation.IsDownIndex(game, index))
                    water = true;
            }

            int cycle = UWPaletteRotation.GetCycleLength(lava, water);

            if (cycle <= 1)
                return;

            UWPalette palette = texture.Palettes.GetPalette(texture.MainPaletteIndex);

            if (palette == null)
                return;

            Texture2D[] states = new Texture2D[cycle];

            for (int step = 0; step < cycle; step++)
            {
                int size = SliceResolution << scalePasses;
                Texture2D state = new Texture2D(size, size, TextureFormat.RGBA32, true);
                state.name = string.Format("UWRotation {0}_{1} step {2}", texture.TextureType, texture.Index, step);
                state.filterMode = filterMode;
                state.wrapMode = TextureWrapMode.Repeat;
                pending.Add(state);
                pendingPixels.Add(GetRotatedPixels(game, texture, palette, step, smoothEnlarge));

                states[step] = state;
            }

            result.Add(new AnimatedSlice { Slice = slice, States = states });
        }

        /// <summary>
        /// Like GetPixels, but the colour does not come from the baked texture; it is
        /// taken fresh from the palette via the rotated palette index.
        /// </summary>
        private static Color32[] GetRotatedPixels(UWGame game, UWTexture texture, UWPalette palette, int step, bool smoothEnlarge = false)
        {
            Color32[] target = new Color32[SliceResolution * SliceResolution];

            int width = texture.Width;
            int height = texture.Height;
            byte[] indices = texture.PaletteIndices;

            if (width <= 0 || height <= 0 || indices == null || indices.Length < width * height)
                return target;

            for (int y = 0; y < SliceResolution; y++)
            {
                // Same flip as in GetPixels - otherwise the texture would be upside down.
                int sourceY = Mathf.Min(height - 1, (SliceResolution - 1 - y) * height / SliceResolution);

                for (int x = 0; x < SliceResolution; x++)
                {
                    int sourceX = Mathf.Min(width - 1, x * width / SliceResolution);
                    int index = indices[sourceY * width + sourceX];

                    UWColor32 pixel = palette.GetUWColor(UWPaletteRotation.GetSourceIndex(game, index, step));
                    target[y * SliceResolution + x] = new Color32(pixel.R, pixel.G, pixel.B, 255);
                }
            }

            if (smoothEnlarge && (width < SliceResolution || height < SliceResolution))
            {
                UWColor32[] colours = new UWColor32[width * height];

                for (int i = 0; i < colours.Length; i++)
                {
                    colours[i] = palette.GetUWColor(UWPaletteRotation.GetSourceIndex(game, indices[i], step));
                    colours[i].A = 255;
                }

                return EnlargedSmooth(colours, width, height);
            }

            return target;
        }

        /// <summary>
        /// A texture smaller than a slice brought to the slice's size BILINEAR (the textures' look Smooth):
        /// each target texel's middle mapped into the source, the four source texels around it mixed, wrapping round as the
        /// textures repeat; row 0 of the source at the top as GetPixels flips it.
        /// </summary>
        private static Color32[] EnlargedSmooth(UWColor32[] source, int width, int height)
        {
            Color32[] target = new Color32[SliceResolution * SliceResolution];

            for (int y = 0; y < SliceResolution; y++)
            {
                float sourceY = (((SliceResolution - 1 - y) + 0.5f) * height / SliceResolution) - 0.5f;
                int y0 = Mathf.FloorToInt(sourceY);
                float by = sourceY - y0;
                int row0 = ((y0 % height) + height) % height;
                int row1 = (row0 + 1) % height;

                for (int x = 0; x < SliceResolution; x++)
                {
                    float sourceX = ((x + 0.5f) * width / SliceResolution) - 0.5f;
                    int x0 = Mathf.FloorToInt(sourceX);
                    float bx = sourceX - x0;
                    int col0 = ((x0 % width) + width) % width;
                    int col1 = (col0 + 1) % width;

                    UWColor32 texel00 = source[row0 * width + col0];
                    UWColor32 texel10 = source[row0 * width + col1];
                    UWColor32 texel01 = source[row1 * width + col0];
                    UWColor32 texel11 = source[row1 * width + col1];

                    target[y * SliceResolution + x] = new Color32(
                        Mix(texel00.R, texel10.R, texel01.R, texel11.R, bx, by), Mix(texel00.G, texel10.G, texel01.G, texel11.G, bx, by),
                        Mix(texel00.B, texel10.B, texel01.B, texel11.B, bx, by), Mix(texel00.A, texel10.A, texel01.A, texel11.A, bx, by));
                }
            }

            return target;
        }

        private static byte Mix(byte channel00, byte channel10, byte channel01, byte channel11, float bx, float by)
        {
            float top = channel00 + ((channel10 - channel00) * bx);
            float bottom = channel01 + ((channel11 - channel01) * bx);

            return (byte)Mathf.Clamp(Mathf.RoundToInt(top + ((bottom - top) * by)), 0, 255);
        }

        /// <summary>A slice's pixels (SliceResolution square) scaled by xBR passes times (UWXbrScaler); 0 returns
        /// them as they are. Alpha stays opaque, as every wall and floor slice is.</summary>
        public static Color32[] Scaled(Color32[] pixels, int passes)
        {
            if (passes <= 0 || pixels == null)
                return pixels;

            uint[] source = new uint[pixels.Length];

            for (int i = 0; i < pixels.Length; i++)
                source[i] = 0xFF000000u | ((uint)pixels[i].b << 16) | ((uint)pixels[i].g << 8) | pixels[i].r;

            uint[] scaled = UWXbrScaler.Scale(source, SliceResolution, SliceResolution, passes);
            Color32[] result = new Color32[scaled.Length];

            for (int i = 0; i < scaled.Length; i++)
                result[i] = new Color32((byte)scaled[i], (byte)(scaled[i] >> 8), (byte)(scaled[i] >> 16), 255);

            return result;
        }

        /// <summary>The 256 palette colours of the main palette (palette 0) in a row, one texel each: the colour of the
        /// palette colour slices (GetPaletteSliceOffset), which the colour array does not hold. sRGB like the array,
        /// point filtered.</summary>
        public static Texture2D BuildSwatchColours(DataImport data)
        {
            UWPalette palette = data.GameData.Palettes.GetPalette(0);
            Color32[] pixels = new Color32[PaletteSwatchCount];

            for (int i = 0; i < PaletteSwatchCount; i++)
            {
                UWColor32 color = palette.GetUWColor(i);
                pixels[i] = new Color32(color.R, color.G, color.B, 255);
            }

            Texture2D table = new Texture2D(PaletteSwatchCount, 1, TextureFormat.RGBA32, false);
            table.name = "UWSwatchColours";
            table.filterMode = FilterMode.Point;
            table.wrapMode = TextureWrapMode.Clamp;
            table.SetPixels32(pixels);
            table.Apply(false, true);

            return table;
        }

        /// <summary>Hands the dungeon material (UW/Dungeon) the palette colour table and the slice it starts at
        /// (_SwatchColours, _SwatchBase); returns the table.</summary>
        public static Texture2D AttachSwatches(Material material, DataImport data)
        {
            Texture2D table = BuildSwatchColours(data);

            material.SetTexture(UWShaderIds.SwatchColours, table);
            material.SetFloat(UWShaderIds.SwatchBase, GetPaletteSliceOffset(data));

            return table;
        }

        /// <summary>The colours of a texture at slice size, as they lie in the array.</summary>
        public static Color32[] GetSlicePixels(UWTexture texture)
        {
            return GetPixels(texture);
        }

        /// <summary>The palette indices of a texture at slice size.</summary>
        public static byte[] GetSliceIndices(UWTexture texture)
        {
            return GetIndexPixels(texture);
        }

        /// <summary>
        /// Returns the pixels of a texture brought to slice size. Floor textures are
        /// 32x32 and are upscaled by pixel doubling, because all slices of an
        /// array must have the same size. With point filtering this is visually
        /// identical to the original.
        /// </summary>
        private static Color32[] GetPixels(UWTexture texture, bool smoothEnlarge = false)
        {
            Color32[] target = new Color32[SliceResolution * SliceResolution];

            if (texture == null)
                return target;

            UWColor32[] source;

            try
            {
                source = texture.GetUWColor32();
            }
            catch
            {
                return target;
            }

            int width = texture.Width;
            int height = texture.Height;

            if (source == null || width <= 0 || height <= 0 || source.Length < width * height)
                return target;

            if (smoothEnlarge && (width < SliceResolution || height < SliceResolution))
                return EnlargedSmooth(source, width, height);

            for (int y = 0; y < SliceResolution; y++)
            {
                // Row 0 of the source is at the top, Unity starts at the bottom. Without this
                // flip all wall and floor textures are upside down. With
                // masonry this is barely noticeable, with wall decorations like the
                // entrance door immediately - its stone arch ends up at the bottom.
                int sourceY = Mathf.Min(height - 1, (SliceResolution - 1 - y) * height / SliceResolution);

                for (int x = 0; x < SliceResolution; x++)
                {
                    int sourceX = Mathf.Min(width - 1, x * width / SliceResolution);
                    UWColor32 pixel = source[sourceY * width + sourceX];
                    target[y * SliceResolution + x] = new Color32(pixel.R, pixel.G, pixel.B, pixel.A);
                }
            }

            return target;
        }
    }
}
