using UnderworldRevisited.Shared;
using UnityEditor;
using UnityEngine;

/// <summary>
/// THE LINE HEIGHT TEMPLATES for fonts built at run time (UWUiFonts): a Font made in code has no
/// line height (Unity sets it only through the asset's serialized m_LineSpacing, and at run time it
/// stays 0, so every line of a Text lands on the first). These empty font
/// assets carry nothing but a line height of 1 to MaxLineHeight pixels and an ascent as high (the
/// glyphs then stand above the baseline like a normal font's - with an ascent of 0 every text hung
/// a line low and measured 0 high);
/// UWUiFonts copies the one it needs and fills in the glyphs from the player's own FONT*.SYS, so no
/// original art is in them. Made once with this menu entry (or -executeMethod
/// UWFontTemplates.Create); they live in Resources/UWFontTemplates.
/// </summary>
public static class UWFontTemplates
{
    public const int MaxLineHeight = 96;

    private const string Folder = "Assets/Resources/UWFontTemplates";

    [MenuItem("Underworld Revisited/Fonts/Create line height templates")]
    public static void Create()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Resources", "UWFontTemplates");

        for (int height = 1; height <= MaxLineHeight; height++)
        {
            string path = Folder + "/LineHeight" + height + ".fontsettings";
            Font font = AssetDatabase.LoadAssetAtPath<Font>(path);

            if (font == null)
            {
                font = new Font("LineHeight" + height);
                AssetDatabase.CreateAsset(font, path);
            }

            SerializedObject serialized = new SerializedObject(font);

            serialized.FindProperty("m_LineSpacing").floatValue = height;
            serialized.FindProperty("m_Ascent").floatValue = height;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        AssetDatabase.SaveAssets();
        Debug.Log("UWFontTemplates: " + MaxLineHeight + " line height templates in " + Folder);
    }
}
