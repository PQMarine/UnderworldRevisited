using UnderworldRevisited.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sets up the URP settings that the "Remastered" render mode needs (stage 2 of the
/// plan: bloom, occlusion, tonemapping). Once run, it is stored in the project.
///
/// THREE THINGS WERE MISSING, all to be set only once and all without effect on the other
/// two render modes:
///
///   1. The renderer had NO postProcessData - without it URP runs no
///      post-processing at all, not even bloom. The default version from the URP package
///      is hooked in.
///   2. It had no occlusion feature (SSAO). It is created, but SWITCHED OFF -
///      UWRenderPathHost only switches it on while a render path wants it.
///   3. Colour grading was set to LDR. Tonemapping is meant for HDR; since
///      post-processing is completely off in the other modes, the change makes no
///      difference there.
///
/// Added later (see the comments in the code): the occlusion radius is scaled to our
/// world (TuneAmbientOcclusion), the renderer is switched to Forward+ for the torch
/// lights, and the pipeline gets point light shadows, soft shadows and a larger shadow
/// distance.
///
/// The camera switches its post-processing on and off by itself at runtime, see
/// UWRemasterRenderPath - in Modern and Palette it stays off so the image there
/// remains unchanged.
/// </summary>
public static class UWRemasterSetup
{
    private const string RendererPath = "Assets/Settings/UWUniversalRenderer.asset";

    private const string PipelinePath = "Assets/Settings/UWRenderPipeline.asset";

    private const string PostProcessDataPath =
        "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

    [MenuItem("Underworld Revisited/Remastered/Set up URP")]
    public static void Run()
    {
        bool changed = SetUpRenderer();

        changed |= SetUpPipeline();

        if (changed)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        Debug.Log(changed ? "Remastered: URP set up." : "Remastered: URP was already set up.");
    }

    private static bool SetUpRenderer()
    {
        UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);

        if (data == null)
        {
            Debug.LogError("Remastered: " + RendererPath + " not found.");
            return false;
        }

        SerializedObject serialized = new SerializedObject(data);
        bool changed = false;

        SerializedProperty postProcess = serialized.FindProperty("postProcessData");

        if (postProcess != null && postProcess.objectReferenceValue == null)
        {
            Object asset = AssetDatabase.LoadAssetAtPath<Object>(PostProcessDataPath);

            if (asset == null)
                Debug.LogError("Remastered: " + PostProcessDataPath + " not found - without it there is no post-processing.");
            else
            {
                postProcess.objectReferenceValue = asset;
                changed = true;
            }
        }

        if (!HasAmbientOcclusion(data))
        {
            AddAmbientOcclusion(data, serialized);
            changed = true;
        }

        changed |= TuneAmbientOcclusion(data);

        // FORWARD+ for the torch light (UWRemasterLights): in plain Forward each object
        // gets at most four additional lights, and in our port an object is a whole
        // chunk of 16 by 16 tiles. Forward+ looks up the lights per screen cluster. The
        // three lit shaders got the cluster loop for this; the palette path
        // uses no lights at all and is unaffected.
        SerializedProperty mode = serialized.FindProperty("m_RenderingMode");

        if (mode != null && mode.intValue != 2)
        {
            mode.intValue = 2;
            changed = true;
        }

        if (changed)
        {
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
        }

        return changed;
    }

    private static bool HasAmbientOcclusion(UniversalRendererData data)
    {
        if (data.rendererFeatures == null)
            return false;

        for (int at = 0; at < data.rendererFeatures.Count; at++)
        {
            if (data.rendererFeatures[at] is ScreenSpaceAmbientOcclusion)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Creates the occlusion feature - exactly the way the inspector does it (see
    /// ScriptableRendererDataEditor.AddComponent): as a sub-object of the renderer asset,
    /// entered in both lists, the second one holding the local file identifier.
    /// </summary>
    private static void AddAmbientOcclusion(UniversalRendererData data, SerializedObject serialized)
    {
        ScreenSpaceAmbientOcclusion feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();

        feature.name = "ScreenSpaceAmbientOcclusion";
        feature.hideFlags |= HideFlags.HideInHierarchy;

        // Off until Remastered mode switches it on.
        feature.SetActive(false);

        AssetDatabase.AddObjectToAsset(feature, data);

        string guid;
        long localId;

        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out guid, out localId);

        SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
        SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");

        features.arraySize++;
        features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;

        map.arraySize++;
        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
    }

    /// <summary>
    /// Brings the occlusion to OUR SCALE. URP ships a radius of 0.035 -
    /// that suits a world in metres. In our port a tile is 64 units wide and
    /// a figure about 30 tall; with the default value the shadow in the corner would be
    /// thinner than a texture pixel and simply invisible.
    ///
    /// It is only touched while the radius is still the tiny default value - whoever set it
    /// in the inspector should keep it.
    /// </summary>
    private static bool TuneAmbientOcclusion(UniversalRendererData data)
    {
        for (int at = 0; at < data.rendererFeatures.Count; at++)
        {
            ScreenSpaceAmbientOcclusion feature = data.rendererFeatures[at] as ScreenSpaceAmbientOcclusion;

            if (feature == null)
                continue;

            SerializedObject serialized = new SerializedObject(feature);
            SerializedProperty radius = serialized.FindProperty("m_Settings.Radius");

            if (radius == null || radius.floatValue >= 1f)
                return false;

            radius.floatValue = 4f;

            SerializedProperty intensity = serialized.FindProperty("m_Settings.Intensity");

            if (intensity != null)
                intensity.floatValue = 1.5f;

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(feature);

            return true;
        }

        return false;
    }

    /// <summary>Colour grading to HDR - tonemapping is made for it. Also switches on
    /// point light and soft shadows and raises the shadow distance to ShadowDistance.</summary>
    private static bool SetUpPipeline()
    {
        UniversalRenderPipelineAsset pipeline =
            AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);

        if (pipeline == null)
        {
            Debug.LogError("Remastered: " + PipelinePath + " not found.");
            return false;
        }

        SerializedObject serialized = new SerializedObject(pipeline);
        bool changed = false;

        changed |= SetInt(serialized, "m_ColorGradingMode", 1);

        // Shadows for point lights: the player light and the torches of Remastered mode.
        // In the other modes no light casts shadows, so it costs nothing there.
        changed |= SetInt(serialized, "m_AdditionalLightShadowsSupported", 1);
        changed |= SetInt(serialized, "m_SoftShadowsSupported", 1);

        // The shadow distance was set to 50 - URP works in metres, for us that is less than
        // one tile. Shadows beyond it simply disappeared.
        SerializedProperty distance = serialized.FindProperty("m_ShadowDistance");

        if (distance != null && distance.floatValue < ShadowDistance)
        {
            distance.floatValue = ShadowDistance;
            changed = true;
        }

        if (!changed)
            return false;

        serialized.ApplyModifiedProperties();
        EditorUtility.SetDirty(pipeline);

        return true;
    }

    /// <summary>Sixteen tiles - no torch reaches further.</summary>
    private const float ShadowDistance = 1024f;

    private static bool SetInt(SerializedObject serialized, string name, int value)
    {
        SerializedProperty property = serialized.FindProperty(name);

        if (property == null || property.intValue == value)
            return false;

        property.intValue = value;

        return true;
    }
}
