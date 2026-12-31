using System.IO;
using UnderworldRevisited.Shared;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE LANGUAGE FILES BESIDE THE BUILT GAME: UWLanguage reads
/// Languages/&lt;code&gt;.tsv beside the executable (in the editor beside the project), so after a player
/// build the project's Languages/*.tsv are copied into the folder of the executable, Languages
/// beside UR.exe or UR.x86_64. The game-text packs (&lt;code&gt;.strings.tsv) are never copied: the
/// game's own texts are the rights holders' and do not travel with a build (the player lays his
/// own pack beside the game; Tools/Release/MakeReleaseZip.ps1 refuses a package that holds one).
/// </summary>
public sealed class UWLanguageBuildCopy : IPostprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        string source = Path.Combine(Path.GetDirectoryName(Application.dataPath), UWLanguage.FolderName);
        string executable = report.summary.outputPath;

        if (!Directory.Exists(source) || string.IsNullOrEmpty(executable))
            return;

        string target = Path.Combine(Path.GetDirectoryName(executable), UWLanguage.FolderName);
        int copied = 0;

        Directory.CreateDirectory(target);

        foreach (string file in Directory.GetFiles(source, "*.tsv"))
        {
            if (file.EndsWith(UWGameTextPack.FileSuffix, System.StringComparison.OrdinalIgnoreCase))
                continue;

            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            copied++;
        }

        Debug.Log("UWLanguageBuildCopy: " + copied + " language files copied to " + target);
    }
}
