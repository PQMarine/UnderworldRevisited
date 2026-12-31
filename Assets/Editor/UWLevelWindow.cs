using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEditor;
using UnityEngine;
using UWDataImport;
using UWDataImport.Install;
using UWDataImport.UWData;

/// <summary>
/// Tool window for the level geometry: a preview in the editor, as the game builds its levels at runtime only.
/// </summary>
public sealed class UWLevelWindow : EditorWindow
{
    private const string PreviewRootName = "UW Level Preview";

    private static DataImport s_cachedData;
    private static string s_cachedDataPath;

    private UWSettings _settings;

    /// <summary>The window's own: outside play mode there is no program that holds one.</summary>
    private readonly UWInstallation _installation = MakeInstallation();

    private static UWInstallation MakeInstallation()
    {
        UWUserFolder folder = new UWUserFolder();

        return new UWInstallation(new UWInstallationPort(folder, new UWMods(folder), UWSettings.Load, new UWBusy()), new UWUserSettings(new UWUserSettingsPort(folder)));
    }

    private int _levelIndex;
    private string _status = string.Empty;
    private bool _addPickBodies = true;

    [MenuItem("Underworld Revisited/Level Tools")]
    public static void ShowWindow()
    {
        GetWindow<UWLevelWindow>("UW Level");
    }

    private void OnEnable()
    {
        FindSettings();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Data source", EditorStyles.boldLabel);

        _settings = (UWSettings)EditorGUILayout.ObjectField("Settings", _settings, typeof(UWSettings), false);

        if (_settings == null)
        {
            EditorGUILayout.HelpBox("No UWSettings found. One will be created under Assets/Resources.", MessageType.Info);

            if (GUILayout.Button("Create UWSettings"))
                CreateSettings();

            return;
        }

        EditorGUI.BeginChangeCheck();
        string path = EditorGUILayout.TextField("Data directory", _installation.DataPath ?? _settings.DataFolder);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(_settings, "Change data directory");
            _settings.DataFolder = path;
            EditorUtility.SetDirty(_settings);
        }

        if (!UWInstallation.IsDataFolder(_installation.DataPath))
        {
            EditorGUILayout.HelpBox("There is no LEV.ARK in the given directory, and no game in the usual locations.", MessageType.Error);

            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Level", EditorStyles.boldLabel);

        string[] levelNames = new string[9];
        for (int i = 0; i < 9; i++)
            levelNames[i] = "Level " + (i + 1);

        _levelIndex = EditorGUILayout.Popup("Level", _levelIndex, levelNames);
        _addPickBodies = EditorGUILayout.Toggle("Create pick bodies", _addPickBodies);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("The preview is not saved in the scene.", MessageType.None);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Create preview"))
                BuildPreview();

            if (GUILayout.Button("Remove preview"))
                ClearPreview();
        }

        if (!string.IsNullOrEmpty(_status))
        {
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(_status, MessageType.Info);
        }
    }

    private void FindSettings()
    {
        if (_settings != null)
            return;

        string[] guids = AssetDatabase.FindAssets("t:UWSettings");

        if (guids.Length > 0)
            _settings = AssetDatabase.LoadAssetAtPath<UWSettings>(AssetDatabase.GUIDToAssetPath(guids[0]));
    }

    private void CreateSettings()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        UWSettings settings = CreateInstance<UWSettings>();

        AssetDatabase.CreateAsset(settings, "Assets/Resources/" + UWSettings.ResourceName + ".asset");
        AssetDatabase.SaveAssets();

        _settings = settings;
        _status = "UWSettings created.";
    }

    /// <summary>
    /// Reading the original files takes noticeably long because all textures are
    /// unpacked. Within one editor session a single pass is enough.
    /// </summary>
    private DataImport GetData()
    {
        if (s_cachedData != null && s_cachedDataPath == _installation.DataPath)
            return s_cachedData;

        try
        {
            EditorUtility.DisplayProgressBar("UW data", "Reading original files...", 0.5f);
            s_cachedData = new DataImport(_installation.DataPath, null, null, _installation.Game);
            s_cachedDataPath = _installation.DataPath;
        }
        catch (System.Exception error)
        {
            s_cachedData = null;
            _status = "Data could not be read: " + error.Message;
            Debug.LogException(error);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        return s_cachedData;
    }

    private void ClearPreview()
    {
        GameObject existing = GameObject.Find(PreviewRootName);

        while (existing != null)
        {
            DestroyImmediate(existing);
            existing = GameObject.Find(PreviewRootName);
        }

        _status = "Preview removed.";
    }

    private void BuildPreview()
    {
        DataImport data = GetData();

        if (data == null)
            return;

        ClearPreview();

        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();

        int floorOffset = UWTextureArrayBuilder.GetFloorSliceOffset(data);

        UWChunkGeometry[] chunks = UWLevelMeshBuilder.Build(data.Session.Game, data.Session.World.Levels[_levelIndex], floorOffset);
        Texture2DArray textures = UWTextureArrayBuilder.Build(data, _settings.TextureFilterMode);
        Material material = UWLevelAssembler.CreateMaterial(textures, "UW Preview");

        if (material == null)
            return;

        MarkAsPreview(UWTextureArrayBuilder.AttachSwatches(material, data));
        material.SetFloat(UWShaderIds.AmbientFloor, _settings.AmbientFloor);

        GameObject root = UWLevelAssembler.CreateLevelRoot(PreviewRootName, chunks, material, _levelIndex, _addPickBodies);

        // So that the preview does not end up in the scene and disappears
        // without a trace on the next load.
        MarkAsPreview(root);
        MarkAsPreview(textures);
        MarkAsPreview(material);

        watch.Stop();

        _status = string.Format("Level {0}: {1} chunks, {2} triangles, {3} ms.",
            _levelIndex + 1, root.transform.childCount, UWLevelAssembler.CountTriangles(chunks), watch.ElapsedMilliseconds);

        Selection.activeGameObject = root;
        SceneView.FrameLastActiveSceneView();
    }

    private static void MarkAsPreview(Object preview)
    {
        preview.hideFlags = HideFlags.DontSave;

        GameObject gameObject = preview as GameObject;

        if (gameObject == null)
            return;

        foreach (Transform child in gameObject.transform)
            MarkAsPreview(child.gameObject);

        MeshFilter filter = gameObject.GetComponent<MeshFilter>();

        if (filter != null && filter.sharedMesh != null)
            filter.sharedMesh.hideFlags = HideFlags.DontSave;
    }
}
