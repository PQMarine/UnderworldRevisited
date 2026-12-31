using System.IO;
using UnderworldRevisited.Shared;
using UnityEditor;
using UWDataImport.UWData;

/// <summary>
/// The editor's way to the port's languages (UWLanguage):
///
///   - Underworld Revisited / Text / Pseudo language: the built-in test language at the next Play -
///     every text of the port in brackets and about 40 % longer, so a text the table does not hold
///     shows without brackets and the places where a longer language clips show at once. Kept in
///     EditorPrefs until switched off; the command line and UR_LANGUAGE still come first.
///   - Underworld Revisited / Text / Write the English texts: the whole table as a language file
///     (id, TAB, text), the template a translator starts from. Written where one chooses, never
///     into the project. The same bytes as `uwdump text-template`
///     (UWTextTemplate), which needs no Unity and also updates an older translation (--from).
/// </summary>
public static class UWLanguageMenu
{
    private const string PseudoItem = "Underworld Revisited/Text/Pseudo language (long test texts)";

    [MenuItem(PseudoItem)]
    private static void TogglePseudo()
    {
        bool on = EditorPrefs.GetString(UWLanguage.EditorPrefsKey, string.Empty) == UWText.PseudoLanguage;

        EditorPrefs.SetString(UWLanguage.EditorPrefsKey, on ? string.Empty : UWText.PseudoLanguage);
    }

    [MenuItem(PseudoItem, true)]
    private static bool TogglePseudoCheck()
    {
        Menu.SetChecked(PseudoItem, EditorPrefs.GetString(UWLanguage.EditorPrefsKey, string.Empty) == UWText.PseudoLanguage);

        return true;
    }

    [MenuItem("Underworld Revisited/Text/Write the English texts...")]
    private static void WriteEnglish()
    {
        string path = EditorUtility.SaveFilePanel("The English texts as a language file", string.Empty, "en.tsv", "tsv");

        if (string.IsNullOrEmpty(path))
            return;

        // The same bytes as uwdump text-template (UWTextTemplate).
        File.WriteAllText(path, UWTextTemplate.English(), new System.Text.UTF8Encoding(false));
        EditorUtility.RevealInFinder(path);
    }
}
