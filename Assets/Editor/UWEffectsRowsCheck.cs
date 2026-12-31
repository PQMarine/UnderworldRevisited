using System;
using System.IO;
using System.Text;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnderworldRevisited.World;
using UnityEditor;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE REMASTERED EFFECTS' ROWS, RECORDED: the oracle of the effects
/// screen's rows on the kit. UWEffectsScreen.Describe writes every row's
/// label, kind and range, the text it shows and what a change leaves in the effect values and the
/// grime's two settings - set along the bar, a switch pressed twice, a choice row stepped round - and
/// ALL ON and ALL OFF. The record was made once from the 320x200 picture's own click and bar code; the kit window's rows
/// must give the same record.
///
/// Menu: UW / Check effects rows. Batch: -executeMethod UWEffectsRowsCheck.Run; UW_RECORD=1 records
/// Tools/Fixtures/effects/rows.expected.txt instead of comparing, UW_EFFECTS_ROWS_OUT writes the dump
/// to that file as well. The game's own settings are untouched: the rows write into a settings object of the
/// check's own; nothing is saved. The effect
/// values start from a fixed set of the check's own, not from the settings asset.
/// </summary>
public static class UWEffectsRowsCheck
{
    private const string ExpectedFile = "Tools/Fixtures/effects/rows.expected.txt";

    [MenuItem("UW/Check effects rows")]
    public static void Run()
    {
        bool record = Environment.GetEnvironmentVariable("UW_RECORD") == "1";
        string outputPath = Environment.GetEnvironmentVariable("UW_EFFECTS_ROWS_OUT");
        string expected = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ExpectedFile.Replace('/', Path.DirectorySeparatorChar));
        int failures = 0;
        string dump;

        try
        {
            dump = Dump();
        }
        catch (Exception error)
        {
            Debug.LogError("Effects rows: the dump threw - " + error);
            dump = null;
            failures++;
        }

        if (dump != null)
        {
            if (!string.IsNullOrEmpty(outputPath))
                File.WriteAllText(outputPath, dump);

            if (record)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(expected));
                File.WriteAllText(expected, dump);
                Debug.Log("Effects rows: recorded " + ExpectedFile);
            }
            else if (!File.Exists(expected))
            {
                Debug.LogError("Effects rows: no " + ExpectedFile + " - record once with UW_RECORD=1");
                failures++;
            }
            else
            {
                string recorded = File.ReadAllText(expected).Replace("\r\n", "\n");

                if (recorded == dump)
                    Debug.Log("Effects rows: every row as recorded");
                else
                {
                    failures++;
                    Debug.LogError("Effects rows: differ from " + ExpectedFile + "\n" + Diff(recorded, dump));
                }
            }
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    /// <summary>The record, in English, on fresh settings data and the check's own effect values.</summary>
    public static string Dump()
    {
        UWText.UseEnglish();

        return UWEffectsScreen.Describe(Shipped(), new UWUserSettings());
    }

    /// <summary>The "shipped" values of the check: each effect on and somewhere inside its range, none at
    /// an end, so every change shows.</summary>
    private static UWGraphicsDetail.EffectValues Shipped()
    {
        return new UWGraphicsDetail.EffectValues
        {
            TorchLights = true,
            TorchShadows = true,
            MaxShadowLights = 4,
            LavaLights = true,
            LightBrightness = 1.25f,
            NormalStrength = 1.5f,
            SpecularStrength = 0.75f,
            ParallaxDepth = 0.05f,
            SelfShadow = 0.5f,
            Cavity = 0.4f,
            EmissiveStrength = 2f,
            BloomIntensity = 1f,
            AmbientOcclusion = true,
            Tonemapping = UWSettings.RemasterTonemappingEnum.Neutral,
            SpriteGlow = 1f,
            FireFlicker = 0.3f,
            FireJitter = 0.2f,
            SpriteFlicker = 0.1f,
            FireSparks = 1f,
            FireSmoke = 0.5f,
            Dust = 1f,
            GroundShadow = 0.6f
        };
    }

    private static string Diff(string recorded, string now)
    {
        string[] recordedLines = recorded.Split('\n');
        string[] nowLines = now.Split('\n');
        StringBuilder text = new StringBuilder();
        int shown = 0;

        for (int line = 0; line < Math.Max(recordedLines.Length, nowLines.Length) && shown < 40; line++)
        {
            string was = line < recordedLines.Length ? recordedLines[line] : "<end>";
            string nowLine = line < nowLines.Length ? nowLines[line] : "<end>";

            if (was == nowLine)
                continue;

            text.Append("  line ").Append(line + 1).Append(" recorded: ").Append(was).Append('\n')
                .Append("  line ").Append(line + 1).Append(" now:      ").Append(nowLine).Append('\n');
            shown++;
        }

        return text.ToString();
    }
}
