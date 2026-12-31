using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// features.json BESIDE THE BUILT GAME, for the Underworld Editor (Avalonia)'s mod manager, which needs
/// a machine-readable version and capability answer: a small file beside UR.exe or UR.x86_64 that another program
/// reads instead of guessing from file names. A Unity player with a window writes nothing to a console, so a file is the
/// dependable answer. Written after every player build, so the release packages carry it (MakeReleaseZip packs the
/// build folder). Docs/MOD-TOOLS.md describes the fields; featuresFormat goes up when one changes its meaning.
/// </summary>
public sealed class UWFeaturesBuildFile : IPostprocessBuildWithReport
{
    public const string FileName = "features.json";

    public int callbackOrder => 1;

    public void OnPostprocessBuild(BuildReport report)
    {
        string executable = report.summary.outputPath;

        if (string.IsNullOrEmpty(executable))
            return;

        string folder = Path.GetDirectoryName(executable);
        string company = PlayerSettings.companyName;
        string product = PlayerSettings.productName;

        StringBuilder json = new StringBuilder();

        json.Append("{\n");
        json.Append("  \"featuresFormat\": 1,\n");
        json.Append("  \"name\": \"").Append(Escape(product)).Append("\",\n");
        json.Append("  \"version\": \"").Append(Escape(PlayerSettings.bundleVersion)).Append("\",\n");
        json.Append("  \"executable\": \"").Append(Escape(Path.GetFileName(executable))).Append("\",\n");
        json.Append("  \"games\": [\"uw1\", \"uw2\"],\n");
        json.Append("  \"preview\": [\"uw2\"],\n");
        // The editor's own package format number ("format" in a .uwmod's mod.json), from the constant the loader checks.
        json.Append("  \"uwmod\": { \"formats\": [").Append(UWModManifest.EditorFormat).Append("], \"games\": [\"uw1\", \"uw2\"] },\n");
        json.Append("  \"mods\": { \"folder\": \"Mods\", \"order\": \"Mods/order.json\", \"sameFileInTwoPackages\": \"laterRefused\", \"folderArgument\": \"-mods\" },\n");
        json.Append("  \"userFolder\": {\n");
        json.Append("    \"windows\": \"%USERPROFILE%\\\\AppData\\\\LocalLow\\\\").Append(Escape(company)).Append("\\\\").Append(Escape(product)).Append("\",\n");
        json.Append("    \"linux\": \"~/.config/unity3d/").Append(Escape(company)).Append("/").Append(Escape(product)).Append("\",\n");
        json.Append("    \"portable\": \"UserData\",\n");
        json.Append("    \"portableWhen\": [\"portable.txt beside the executable\", \"UserData beside the executable\", \"-portable\"]\n");
        json.Append("  },\n");
        json.Append("  \"doc\": \"https://github.com/PQMarine/UnderworldRevisited/blob/main/Docs/MOD-TOOLS.md\"\n");
        json.Append("}\n");

        File.WriteAllText(Path.Combine(folder, FileName), json.ToString(), new UTF8Encoding(false));
        Debug.Log("UWFeaturesBuildFile: " + FileName + " written to " + folder);
    }

    private static string Escape(string text)
    {
        return (text ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
