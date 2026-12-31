using System;
using System.IO;
using System.Text;
using UnderworldRevisited.Shared;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// THE TYPING LOCK'S SET, RECORDED: which actions of a live UWControls
/// fall silent while text is typed (UWInput.SetTextEntryActive) and which stay - every action of
/// the three maps in their order, with its binding count, once without the lock and once with it. The
/// oracle of the lock's definition on the input contexts (UWInputContexts): the dump
/// before and after a change must be the same. It also pins the maps' action names and binding counts that
/// settings.json's "Map|Action|BindingIndex|path" lines and UWActionTable depend on.
///
/// Menu: UW / Check input lock. Batch: -executeMethod UWInputLockCheck.Run; UW_RECORD=1 records
/// Tools/Fixtures/input/typing-lock.expected.txt instead of comparing, UW_INPUT_LOCK_OUT writes the
/// dump to that file as well. Nothing is read from or written to the game's settings beyond what a new
/// UWControls reads (the rebinds in force, which do not change what is enabled).
/// </summary>
public static class UWInputLockCheck
{
    private const string ExpectedFile = "Tools/Fixtures/input/typing-lock.expected.txt";

    [MenuItem("UW/Check input lock")]
    public static void Run()
    {
        bool record = Environment.GetEnvironmentVariable("UW_RECORD") == "1";
        string outputPath = Environment.GetEnvironmentVariable("UW_INPUT_LOCK_OUT");
        string expected = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ExpectedFile.Replace('/', Path.DirectorySeparatorChar));
        int failures = 0;
        string dump;

        try
        {
            dump = Dump();
        }
        catch (Exception error)
        {
            Debug.LogError("Input lock: the dump threw - " + error);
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
                Debug.Log("Input lock: recorded " + ExpectedFile);
            }
            else if (!File.Exists(expected))
            {
                Debug.LogError("Input lock: no " + ExpectedFile + " - record once with UW_RECORD=1");
                failures++;
            }
            else
            {
                string recorded = File.ReadAllText(expected).Replace("\r\n", "\n");

                if (recorded == dump)
                    Debug.Log("Input lock: every action as recorded");
                else
                {
                    failures++;
                    Debug.LogError("Input lock: differs from " + ExpectedFile + "\n" + Diff(recorded, dump));
                }
            }
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    /// <summary>Every action per map: "Map|Action (bindings) free|silent", without the lock, then
    /// with it. The lock is the program's (UWInput); it is put back as it was.</summary>
    public static string Dump()
    {
        UWSceneObjects scene = UWProgramStart.Scene;
        bool before = scene.Input.IsTextEntryActive;
        StringBuilder text = new StringBuilder();
        UWControls controls = new UWControls(scene);

        try
        {
            controls.Enable();

            foreach (bool locked in new[] { false, true })
            {
                scene.Input.SetTextEntryActive(locked);

                text.Append("==== ").Append(locked ? "typing" : "not typing").Append('\n');

                foreach (string mapName in new[] { "Player", "Noclip", "Debug" })
                {
                    InputActionMap map = controls.FindAction(mapName, FirstAction(mapName)).actionMap;

                    foreach (InputAction action in map.actions)
                    {
                        text.Append(mapName).Append('|').Append(action.name).Append(" (").Append(action.bindings.Count)
                            .Append(") ").Append(action.enabled ? "free" : "silent").Append('\n');
                    }
                }
            }
        }
        finally
        {
            scene.Input.SetTextEntryActive(before);
            controls.Dispose();
        }

        return text.ToString();
    }

    /// <summary>An action every map has first, to reach the map through FindAction.</summary>
    private static string FirstAction(string map)
    {
        return map == "Debug" ? "ToggleOverlay" : "Move";
    }

    /// <summary>The first lines that differ, for the log.</summary>
    private static string Diff(string recorded, string now)
    {
        string[] recordedLines = recorded.Split('\n');
        string[] nowLines = now.Split('\n');
        StringBuilder text = new StringBuilder();
        int shown = 0;

        for (int line = 0; line < Math.Max(recordedLines.Length, nowLines.Length) && shown < 20; line++)
        {
            string was = line < recordedLines.Length ? recordedLines[line] : "<none>";
            string nowLine = line < nowLines.Length ? nowLines[line] : "<none>";

            if (was == nowLine)
                continue;

            text.Append("line ").Append(line + 1).Append(": recorded '").Append(was).Append("', now '").Append(nowLine).Append("'\n");
            shown++;
        }

        return text.ToString();
    }
}
