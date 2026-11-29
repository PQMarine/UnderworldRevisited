using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// THE ONE OWNER OF THE WORLD'S DERIVED TEXTURE ARRAYS (cleanup step 6.2, 2026-10-24): the index
/// array (UWTextureArrayBuilder.BuildIndexed, the palette index per pixel of every wall and floor),
/// the normal and height array (BuildNormals) and Remastered's material lookup. Until 2026-10-24
/// the palette toggle and UWRemasterRenderer each built an index array of their own, and
/// UWPaletteEffects and UWRemasterRenderer each a normal array - the same function with the same
/// strength, twice the memory, and rebuilt with every loaded save. Now there is one of each,
/// shared by both render paths, kept across scenes (they depend on the game data only).
///
/// OWNERSHIP: the cache creates and destroys these textures, nobody else does - the callers hold
/// references only (section 11 of the cleanup plan, "Texture ownership": moved in one step, or
/// a texture is destroyed twice). Before it destroys one it drops it from UWShaderGlobals
/// (Invalidate), since the palette effects set the normal array as a global.
///
/// STALENESS: the normal array is built for one height strength (UWSettings
/// RemasterHeightStrength); asked for another, it is built again (B25 - the palette effects'
/// copy stayed at the first strength until 2026-10-11). Both arrays are built again for another
/// game data set (another DATA folder), and dropped with the old one.
/// </summary>
public static class UWTextureCache
{
    private static DataImport msOData;

    private static Texture2DArray msOIndexArray;

    private static Texture2DArray msONormalArray;

    /// <summary>The height strength the normal array was built with.</summary>
    private static float msfNormalStrength;

    /// <summary>The water's normal maps per rotation step for the normal array in force (UWTextureArrayBuilder.
    /// BuildAnimatedNormals), built with it; UWAnimatedTextures copies them at each step.</summary>
    private static System.Collections.Generic.List<UWTextureArrayBuilder.AnimatedSlice> msOAnimatedNormals;

    /// <summary>The normal array in force (null before the first GetNormalArray) and its moving slices.</summary>
    public static Texture2DArray CurrentNormalArray => msONormalArray;

    public static System.Collections.Generic.List<UWTextureArrayBuilder.AnimatedSlice> CurrentAnimatedNormals => msOAnimatedNormals;

    private static Texture2D msOMaterialLookup;

    private static Texture2D msOIceSliceTable;

    /// <summary>The game msOMaterialLookup was built for.</summary>
    private static UWGame meMaterialLookupGame;

    /// <summary>A new play session starts with an empty cache (the editor may keep statics with
    /// domain reload off; the textures of the last session are gone then).</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void fReset()
    {
        msOData = null;
        msOIndexArray = null;
        msONormalArray = null;
        msOAnimatedNormals = null;
        msfNormalStrength = 0f;
        msOMaterialLookup = null;
        msOIceSliceTable = null;
    }

    /// <summary>The palette indices of every wall and floor (R8, linear, no mipmaps, Point - see
    /// UWTextureArrayBuilder.BuildIndexed), built when first asked for.</summary>
    public static Texture2DArray GetIndexArray(DataImport pOData)
    {
        if (pOData == null)
            return null;

        fFollowData(pOData);

        if (msOIndexArray == null)
            msOIndexArray = UWTextureArrayBuilder.BuildIndexed(pOData);

        return msOIndexArray;
    }

    /// <summary>The normals and heights for this height strength, built when first asked for and
    /// again when the strength changes - the old array is destroyed then, so a caller must ask
    /// again (IsCurrentNormalArray) instead of keeping what it got.</summary>
    public static Texture2DArray GetNormalArray(DataImport pOData, float pfHeightStrength)
    {
        if (pOData == null)
            return null;

        fFollowData(pOData);

        if (msONormalArray != null && Mathf.Approximately(msfNormalStrength, pfHeightStrength))
            return msONormalArray;

        fDestroy(ref msONormalArray);

        float lfStart = Time.realtimeSinceStartup;

        msONormalArray = UWTextureArrayBuilder.BuildNormals(pOData, pfHeightStrength);
        msfNormalStrength = pfHeightStrength;
        fDestroyAnimatedNormals();
        msOAnimatedNormals = UWTextureArrayBuilder.BuildAnimatedNormals(pOData, pfHeightStrength);

        Debug.Log(string.Format("Texture cache: built normals from {0} textures in {1:0} ms.",
            msONormalArray.depth, (Time.realtimeSinceStartup - lfStart) * 1000f));

        return msONormalArray;
    }

    /// <summary>Whether this array is the one GetNormalArray would hand out for this data and
    /// strength now - false for a destroyed one.</summary>
    public static bool IsCurrentNormalArray(Texture2DArray pOArray, DataImport pOData, float pfHeightStrength)
    {
        return pOArray != null && pOArray == msONormalArray && ReferenceEquals(pOData, msOData)
            && Mathf.Approximately(msfNormalStrength, pfHeightStrength);
    }

    /// <summary>The second game's ice slices (UWTextureArrayBuilder.BuildIceSliceTable), built when first asked for.</summary>
    public static Texture2D GetIceSliceTable(DataImport pOData)
    {
        if (pOData == null)
            return null;

        fFollowData(pOData);

        if (msOIceSliceTable == null)
            msOIceSliceTable = UWTextureArrayBuilder.BuildIceSliceTable(pOData);

        return msOIceSliceTable;
    }

    /// <summary>Remastered's gloss and glow per palette index (UWTextureFactory.MaterialLookup) of the game peGame;
    /// depends on no data but the game.</summary>
    public static Texture2D GetMaterialLookup(UWGame peGame)
    {
        // Built for the game asked for: the lava and water ranges are the first game's (UWPaletteRotation),
        // and the cache outlives the scene restart a game switch makes.
        UWGame leGame = peGame;

        if (msOMaterialLookup == null || meMaterialLookupGame != leGame)
        {
            if (msOMaterialLookup != null)
                Object.Destroy(msOMaterialLookup);

            msOMaterialLookup = UWTextureFactory.MaterialLookup(leGame);
            meMaterialLookupGame = leGame;
        }

        return msOMaterialLookup;
    }

    /// <summary>Another data set: what was built from the old one goes.</summary>
    private static void fFollowData(DataImport pOData)
    {
        if (ReferenceEquals(pOData, msOData))
            return;

        fDestroy(ref msOIndexArray);
        fDestroy(ref msONormalArray);
        fDestroyAnimatedNormals();

        if (msOIceSliceTable != null)
            Object.Destroy(msOIceSliceTable);

        msOIceSliceTable = null;
        msOData = pOData;
    }

    private static void fDestroyAnimatedNormals()
    {
        if (msOAnimatedNormals != null)
        {
            foreach (UWTextureArrayBuilder.AnimatedSlice lOSlice in msOAnimatedNormals)
                foreach (Texture2D lOState in lOSlice.States)
                    if (lOState != null)
                        Object.Destroy(lOState);
        }

        msOAnimatedNormals = null;
    }

    private static void fDestroy(ref Texture2DArray pOArray)
    {
        if (pOArray != null)
        {
            UWShaderGlobals.Invalidate(pOArray);
            Object.Destroy(pOArray);
        }

        pOArray = null;
    }
}
