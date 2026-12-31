using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnderworldRevisited.Shared;
using UnityEditor;
using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// Loads every settings.json fixture under Tools/Fixtures/settings, reads every public property
/// of UWUserSettings from it and compares the values with the recorded file next to the fixture
/// (the .expected.txt), and what JsonUtility writes back with the .written file.
/// The oracle of the settings table: a fixture written by an old version must read the same
/// values as the settings table gives, legacy quirks included (a mouse speed
/// of 0 reads as 1, an invalid frame count as 8).
///
/// Menu: UW / Check settings fixtures. Batch: -executeMethod UWSettingsFixtureCheck.Run with
/// UW_RECORD=1 in the environment to record instead of compare, and UW_SETTINGS_FIXTURES to
/// point at another folder. The game's own settings are untouched: each fixture gets a settings object of its own.
/// </summary>
public static class UWSettingsFixtureCheck
{
    private const string DefaultFolder = "Tools/Fixtures/settings";

    [MenuItem("UW/Check settings fixtures")]
    public static void Run()
    {
        string folder = Environment.GetEnvironmentVariable("UW_SETTINGS_FIXTURES");
        bool record = Environment.GetEnvironmentVariable("UW_RECORD") == "1";

        if (string.IsNullOrEmpty(folder))
            folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, DefaultFolder.Replace('/', Path.DirectorySeparatorChar));

        int failures = RunOn(folder, record);

        if (Application.isBatchMode)
            EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    /// <summary>Returns the number of fixtures that differ (or could not be read).</summary>
    public static int RunOn(string folder, bool record)
    {
        if (!Directory.Exists(folder))
        {
            Debug.LogError("Settings fixtures: no folder " + folder);

            return 1;
        }

        int failures = 0;
        int checkedCount = 0;

        foreach (string fixture in Directory.GetFiles(folder, "*.json"))
        {
            string expected = Path.ChangeExtension(fixture, null) + ".expected.txt";
            string name = Path.GetFileName(fixture);
            UWUserData data;

            try
            {
                data = JsonUtility.FromJson<UWUserData>(File.ReadAllText(fixture));
            }
            catch (Exception error)
            {
                Debug.LogError("Settings fixture " + name + ": not read - " + error.Message);
                failures++;

                continue;
            }

            string values = DumpProperties(new UWUserSettings(new UWUserSettingsPort(new UWUserFolder()), data));
            string writtenPath = Path.ChangeExtension(fixture, null) + ".written";
            string written = JsonUtility.ToJson(data, true);

            checkedCount++;

            if (record)
            {
                File.WriteAllText(expected, values);
                File.WriteAllText(writtenPath, written);
                Debug.Log("Settings fixture " + name + ": recorded " + Path.GetFileName(expected) + " and " + Path.GetFileName(writtenPath));

                continue;
            }

            // What the game writes back after reading the fixture:
            // JsonUtility's own bytes, the file the engine-free self-check's settings codec has
            // to reproduce (SettingsTableChecks) - so the settings.json the game saves stays the
            // same byte for byte when the data class changes. Line ends aside: git may check the
            // recorded file out with CRLF, JsonUtility writes LF.
            if (!File.Exists(writtenPath))
            {
                Debug.LogError("Settings fixture " + name + ": no " + Path.GetFileName(writtenPath) + " - record once with UW_RECORD=1");
                failures++;

                continue;
            }

            string recordedWritten = File.ReadAllText(writtenPath).Replace("\r\n", "\n");

            if (recordedWritten != written)
            {
                failures++;
                Debug.LogError("Settings fixture " + name + ": JsonUtility writes other bytes than " + Path.GetFileName(writtenPath)
                    + "\n" + Diff(recordedWritten, written));

                continue;
            }

            if (!File.Exists(expected))
            {
                Debug.LogError("Settings fixture " + name + ": no " + Path.GetFileName(expected) + " - record once with UW_RECORD=1");
                failures++;

                continue;
            }

            string recorded = File.ReadAllText(expected).Replace("\r\n", "\n");

            if (recorded == values)
            {
                Debug.Log("Settings fixture " + name + ": every property as recorded");

                continue;
            }

            failures++;
            Debug.LogError("Settings fixture " + name + ": differs from " + Path.GetFileName(expected) + "\n" + Diff(recorded, values));
        }

        Debug.Log(string.Format("Settings fixtures: {0} checked, {1} failed", checkedCount, failures));

        return failures;
    }

    /// <summary>Every public property of the settings with a getter but the data itself and the layout's count, name = value, sorted.</summary>
    private static string DumpProperties(UWUserSettings settings)
    {
        SortedDictionary<string, string> values = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (PropertyInfo property in typeof(UWUserSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0 || property.Name == nameof(UWUserSettings.Data)
                || property.Name == nameof(UWUserSettings.LayoutStamp))
                continue;

            string value;

            try
            {
                value = Format(property.GetValue(settings));
            }
            catch (Exception error)
            {
                value = "<threw " + (error.InnerException ?? error).GetType().Name + ">";
            }

            values[property.Name] = value;
        }

        StringBuilder text = new StringBuilder();

        foreach (KeyValuePair<string, string> entry in values)
            text.Append(entry.Key).Append(" = ").Append(entry.Value).Append('\n');

        return text.ToString();
    }

    private static string Format(object value)
    {
        if (value == null)
            return "null";

        if (value is string text)
            return "\"" + text + "\"";

        if (value is float floatValue)
            return floatValue.ToString("R", CultureInfo.InvariantCulture);

        if (value is double doubleValue)
            return doubleValue.ToString("R", CultureInfo.InvariantCulture);

        if (value is IEnumerable list && !(value is string))
        {
            List<string> parts = new List<string>();

            foreach (object item in list)
                parts.Add(Format(item));

            return "[" + string.Join(", ", parts) + "]";
        }

        if (value is IFormattable formattable)
            return formattable.ToString(null, CultureInfo.InvariantCulture);

        return value.ToString();
    }

    private static string Diff(string recorded, string now)
    {
        HashSet<string> recordedLines = new HashSet<string>(recorded.Split('\n'));
        HashSet<string> nowLines = new HashSet<string>(now.Split('\n'));
        StringBuilder text = new StringBuilder();

        foreach (string line in recordedLines)
            if (line.Length > 0 && !nowLines.Contains(line))
                text.Append("  recorded: ").Append(line).Append('\n');

        foreach (string line in nowLines)
            if (line.Length > 0 && !recordedLines.Contains(line))
                text.Append("  now:      ").Append(line).Append('\n');

        return text.ToString();
    }
}
