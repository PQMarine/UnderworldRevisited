using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE ONE OWNER OF THE WORLD'S DERIVED TEXTURE ARRAYS: the index array
    /// (UWTextureArrayBuilder.BuildIndexed, the palette index per pixel of every wall and floor),
    /// the normal and height array (BuildNormals) and Remastered's material lookup. They are shared
    /// by both render paths (the palette toggle, UWPaletteEffects and UWRemasterRenderPath), kept
    /// across scenes (they depend on the game data only).
    ///
    /// OWNERSHIP: the cache creates and destroys these textures, nobody else does - the callers hold
    /// references only, or a texture would be destroyed twice. Before it destroys one it drops it
    /// from UWShaderGlobals (Invalidate), since the palette effects set the normal array as a global.
    ///
    /// STALENESS: the normal array is built for one height strength (UWSettings
    /// RemasterHeightStrength); asked for another, it is built again. Both arrays are built again
    /// for another game data set (another DATA folder), and dropped with the old one (Clear).
    ///
    /// ONE FOR THE PROGRAM (UWSceneObjects.TextureCache). It keeps the installation's data it was built from, no session.
    /// </summary>
    public sealed class UWTextureCache
    {
        private UWGameData _data;

        private Texture2DArray _indexArray;

        private Texture2DArray _normalArray;

        /// <summary>The height strength the normal array was built with.</summary>
        private float _normalStrength;

        /// <summary>The water's normal maps per rotation step for the normal array in force (UWTextureArrayBuilder.
        /// BuildAnimatedNormals), built with it; UWAnimatedTextures copies them at each step.</summary>
        private System.Collections.Generic.List<UWTextureArrayBuilder.AnimatedSlice> _animatedNormals;

        /// <summary>The normal array in force (null before the first GetNormalArray) and its moving slices.</summary>
        public Texture2DArray NormalArray => _normalArray;

        public System.Collections.Generic.List<UWTextureArrayBuilder.AnimatedSlice> AnimatedNormals => _animatedNormals;

        private Texture2D _materialLookup;

        private Texture2D _iceSliceTable;

        /// <summary>The game _materialLookup was built for.</summary>
        private UWGame _materialLookupGame;

        /// <summary>The palette indices of every wall and floor (R8, linear, no mipmaps, Point - see
        /// UWTextureArrayBuilder.BuildIndexed), built when first asked for.</summary>
        public Texture2DArray GetIndexArray(DataImport data)
        {
            if (data == null)
                return null;

            FollowData(data);

            if (_indexArray == null)
                _indexArray = UWTextureArrayBuilder.BuildIndexed(data);

            return _indexArray;
        }

        /// <summary>The normals and heights for this height strength, built when first asked for and
        /// again when the strength changes - the old array is destroyed then, so a caller must ask
        /// again (IsCurrentNormalArray) instead of keeping what it got.</summary>
        public Texture2DArray GetNormalArray(DataImport data, float heightStrength)
        {
            if (data == null)
                return null;

            FollowData(data);

            if (_normalArray != null && Mathf.Approximately(_normalStrength, heightStrength))
                return _normalArray;

            Destroy(ref _normalArray);

            float start = Time.realtimeSinceStartup;

            _normalArray = UWTextureArrayBuilder.BuildNormals(data, heightStrength);
            _normalStrength = heightStrength;
            DestroyAnimatedNormals();
            _animatedNormals = UWTextureArrayBuilder.BuildAnimatedNormals(data, heightStrength);

            Debug.Log(string.Format("Texture cache: built normals from {0} textures in {1:0} ms.",
                _normalArray.depth, (Time.realtimeSinceStartup - start) * 1000f));

            return _normalArray;
        }

        /// <summary>Whether this array is the one GetNormalArray would hand out for this data and
        /// strength now - false for a destroyed one.</summary>
        public bool IsCurrentNormalArray(Texture2DArray array, DataImport data, float heightStrength)
        {
            return array != null && array == _normalArray && data != null && ReferenceEquals(data.GameData, _data)
                && Mathf.Approximately(_normalStrength, heightStrength);
        }

        /// <summary>The second game's ice slices (UWTextureArrayBuilder.BuildIceSliceTable), built when first asked for.</summary>
        public Texture2D GetIceSliceTable(DataImport data)
        {
            if (data == null)
                return null;

            FollowData(data);

            if (_iceSliceTable == null)
                _iceSliceTable = UWTextureArrayBuilder.BuildIceSliceTable(data);

            return _iceSliceTable;
        }

        /// <summary>Remastered's gloss and glow per palette index (UWTextureFactory.MaterialLookup) of the game game;
        /// depends on no data but the game.</summary>
        public Texture2D GetMaterialLookup(UWGame game)
        {
            // Built for the game asked for: the lava and water ranges are the first game's (UWPaletteRotation),
            // and the cache outlives the scene restart a game switch makes.
            UWGame askedGame = game;

            if (_materialLookup == null || _materialLookupGame != askedGame)
            {
                if (_materialLookup != null)
                    Object.Destroy(_materialLookup);

                _materialLookup = UWTextureFactory.MaterialLookup(askedGame);
                _materialLookupGame = askedGame;
            }

            return _materialLookup;
        }

        /// <summary>Another data set: what was built from the old one goes.</summary>
        private void FollowData(DataImport data)
        {
            if (ReferenceEquals(data.GameData, _data))
                return;

            Clear();
            _data = data.GameData;
        }

        /// <summary>What was built from the data goes, and the data with it (UWLevelArt reads another installation or
        /// another game text).</summary>
        public void Clear()
        {
            Destroy(ref _indexArray);
            Destroy(ref _normalArray);
            DestroyAnimatedNormals();

            if (_iceSliceTable != null)
                Object.Destroy(_iceSliceTable);

            _iceSliceTable = null;
            _data = null;
        }

        private void DestroyAnimatedNormals()
        {
            if (_animatedNormals != null)
            {
                foreach (UWTextureArrayBuilder.AnimatedSlice slice in _animatedNormals)
                    foreach (Texture2D state in slice.States)
                        if (state != null)
                            Object.Destroy(state);
            }

            _animatedNormals = null;
        }

        private static void Destroy(ref Texture2DArray array)
        {
            if (array != null)
            {
                UWShaderGlobals.Invalidate(array);
                Object.Destroy(array);
            }

            array = null;
        }
    }
}
