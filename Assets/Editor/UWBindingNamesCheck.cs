using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnderworldRevisited.ModernUi;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnityEditor;
using UnityEngine;
using UWDataImport.UWData;
using UnityEngine.InputSystem;

/// <summary>
/// THE NAMES OF THE BINDINGS, RECORDED: what the Controls window, the
/// help's Controls tab (both schemes, the gamepad's sections too), the pad's hint strip, the
/// crosshair and the action bar's pad hints, the letter grid's hint line and the world's mouse
/// buttons show for every binding - with the built-in keys and with rebinds, in every button style
/// and with the sticks swapped or not - and where the easy steps lie in either scheme. The oracle of
/// the binding lookup in UWBindingInfo: the dump before and after a change must be the same, and with
/// rebinds only the easy steps may move (they follow their walk and turn keys).
///
/// Menu: UW / Check binding names. Batch: -executeMethod UWBindingNamesCheck.Run; UW_RECORD=1 records
/// Tools/Fixtures/bindings/names.expected.txt instead of comparing, UW_BINDING_NAMES_OUT writes the
/// dump to that file as well. The game's own settings are untouched: the settings data is swapped in
/// for the check (as UWSettingsFixtureCheck does) and put back afterwards; nothing is saved.
/// </summary>
public static class UWBindingNamesCheck
{
    private const string ExpectedFile = "Tools/Fixtures/bindings/names.expected.txt";

    /// <summary>The rebinds of the check, as settings.json keeps them ("Map|Action|BindingIndex|path"):
    /// none; one walk key moved (decision 18's example: Shift+T steps then, Shift+W no more); and many,
    /// keys onto mouse buttons and back, gamepad buttons, and an old line for an easy step's own
    /// binding, which no entry applies.</summary>
    private static readonly string[][] s_rebinds =
    {
        new string[0],
        new[] { "Player|Move|1|<Keyboard>/t" },
        new[]
        {
            "Player|Move|1|<Keyboard>/upArrow", "Player|Move|2|<Keyboard>/downArrow", "Player|Move|3|<Keyboard>/leftArrow",
            "Player|Move|4|<Keyboard>/rightArrow", "Player|Turn|1|<Keyboard>/q", "Player|Turn|2|<Keyboard>/e",
            "Player|Jump|1|<Keyboard>/k", "Player|CursorDrag|0|<Keyboard>/g", "Player|Interact|0|<Mouse>/middleButton",
            "Player|ToggleMap|0|<Keyboard>/numpad5", "Player|ModernUse|0|<Keyboard>/f", "Player|EasyModifier|0|<Keyboard>/rightAlt",
            "Player|WalkSlow|0|<Keyboard>/capsLock", "Player|ModernUse|1|<Gamepad>/dpad/left", "Player|PadClick|0|<Gamepad>/buttonNorth",
            "Player|Menu|1|<Gamepad>/select", "Player|PadBack|0|<Gamepad>/leftShoulder", "Player|PadPointer|0|<Gamepad>/leftStickPress",
            "Player|EasyForward|0|<Keyboard>/k", "Player|KeyFight|0|<Keyboard>/f5", "Player|KeyUse|0|"
        }
    };

    /// <summary>The gamepad entries the hints read (UWPadHintStrip, UWModernCrosshair, UWModernActionBar).</summary>
    private static readonly string[][] s_hintEntries =
    {
        new[] { "PadClick", "0" }, new[] { "PadBack", "0" }, new[] { "PadPointer", "0" }, new[] { "PadCast", "0" },
        new[] { "PadContext", "0" }, new[] { "PadSlotPrevious", "0" }, new[] { "PadSlotNext", "0" }, new[] { "PadSlotUse", "0" },
        new[] { "ModernUse", "1" }, new[] { "ModernLook", "1" }
    };

    private static readonly string[] s_gridPaths =
    {
        "<Gamepad>/buttonSouth", "<Gamepad>/buttonEast", "<Gamepad>/buttonWest", "<Gamepad>/buttonNorth", "<Gamepad>/start"
    };

    private static readonly string[] s_easyActions = { "EasyForward", "EasyWalkForward", "EasyBack", "EasyTurnLeft", "EasyTurnRight" };

    [MenuItem("UW/Check binding names")]
    public static void Run()
    {
        bool record = Environment.GetEnvironmentVariable("UW_RECORD") == "1";
        string outputPath = Environment.GetEnvironmentVariable("UW_BINDING_NAMES_OUT");
        string expected = Path.Combine(Directory.GetParent(Application.dataPath).FullName, ExpectedFile.Replace('/', Path.DirectorySeparatorChar));
        int failures = 0;
        string dump;

        try
        {
            dump = Dump();
        }
        catch (Exception error)
        {
            Debug.LogError("Binding names: the dump threw - " + error);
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
                Debug.Log("Binding names: recorded " + ExpectedFile);
            }
            else if (!File.Exists(expected))
            {
                Debug.LogError("Binding names: no " + ExpectedFile + " - record once with UW_RECORD=1");
                failures++;
            }
            else
            {
                string recorded = File.ReadAllText(expected).Replace("\r\n", "\n");

                if (recorded == dump)
                    Debug.Log("Binding names: every name as recorded");
                else
                {
                    failures++;
                    Debug.LogError("Binding names: differ from " + ExpectedFile + "\n" + Diff(recorded, dump));
                }
            }
        }

        if (Application.isBatchMode)
            EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    /// <summary>The whole record: per rebind set the keyboard's names, per set, button style and stick
    /// swap the gamepad's.</summary>
    public static string Dump()
    {
        UWUserSettings settings = UWProgramStart.Scene.Settings;
        FieldInfo dataField = typeof(UWUserSettings).GetField("_data", BindingFlags.NonPublic | BindingFlags.Instance);

        if (dataField == null || dataField.FieldType != typeof(UWUserData))
            throw new InvalidOperationException("UWUserSettings._data (a UWUserData) not found - the check needs updating");

        object before = dataField.GetValue(settings);
        StringBuilder text = new StringBuilder();

        try
        {
            for (int set = 0; set < s_rebinds.Length; set++)
            {
                for (int style = 0; style < 3; style++)
                {
                    for (int swap = 0; swap < 2; swap++)
                    {
                        UWUserData data = new UWUserData();

                        dataField.SetValue(settings, data);
                        settings.KeyBindings.AddRange(s_rebinds[set]);
                        settings.GamepadButtonStyle = style;
                        settings.GamepadSwapSticks = swap == 1;

                        UWControls controls = new UWControls(UWProgramStart.Scene);

                        try
                        {
                            text.Append("==== rebinds ").Append(set).Append(", style ").Append(style).Append(", sticks swapped ")
                                .Append(swap == 1).Append('\n');

                            // The keyboard's names do not hang on the pad's style: once per rebind set.
                            if (style == 0 && swap == 0)
                                DumpKeyboard(text, controls);

                            DumpPad(text);
                        }
                        finally
                        {
                            controls.Dispose();
                        }
                    }
                }
            }
        }
        finally
        {
            dataField.SetValue(settings, before);
        }

        return text.ToString();
    }

    private static UWInput Input => UWProgramStart.Scene.Input;

    private static void DumpKeyboard(StringBuilder text, UWControls controls)
    {
        text.Append("-- Controls window, keyboard\n");

        foreach (UWKeyBindings.Entry entry in UWKeyBindings.Entries)
            text.Append(entry.Key).Append(" | ").Append(Input.Names.Label(entry)).Append(" | ").Append(Input.Names.Name(entry)).Append('\n');

        DumpCommandKeysUw2(text, controls);

        DumpSections(text, "help, modern", new UWHelpControls(Input).Build(true));
        DumpSections(text, "help, classic", new UWHelpControls(Input).Build(false));

        text.Append("-- the world's mouse buttons\n");

        MethodInfo getPath = typeof(UWMouseButtons).GetMethod("GetPath", BindingFlags.NonPublic | BindingFlags.Instance);

        text.Append("CursorDrag = ").Append(getPath.Invoke(Input.Mouse, new object[] { "CursorDrag", "<Mouse>/leftButton" })).Append('\n');
        text.Append("Interact = ").Append(getPath.Invoke(Input.Mouse, new object[] { "Interact", "<Mouse>/rightButton" })).Append('\n');

        // Per scheme, as UWControlScheme.Apply puts them (decision 18: they follow the walk and turn
        // keys); the classic scheme's last, as ApplyTo left them without a scheme component.
        foreach (bool modern in new[] { true, false })
        {
            Input.Bindings.ApplyEasySteps(controls, modern);

            text.Append("-- the easy steps' keys (binding 0 in force), ").Append(modern ? "modern" : "classic")
                .Append(": ").Append(Input.Names.EasyStepKeyNames(modern)).Append('\n');

            foreach (string actionName in s_easyActions)
            {
                InputAction action = controls.FindAction("Player", actionName);

                text.Append(actionName).Append(" = ").Append(action.bindings[0].effectivePath).Append('\n');
            }
        }
    }

    /// <summary>The command keys with the second game chosen (UWCommandKeys): their names, and the paths on the controls.</summary>
    private static void DumpCommandKeysUw2(StringBuilder text, UWControls controls)
    {
        UWDataImport.Install.UWInstallation installation = UWProgramStart.Scene.Installation;
        IUWGameProfile before = installation.Game;

        text.Append("-- the second game's command keys\n");
        installation.Game = UWGameProfiles.Uw2;
        Input.Bindings.ApplySchemeKeys(controls, false);

        foreach (UWKeyBindings.Entry entry in UWKeyBindings.Entries)
        {
            if (entry.Command.HasValue)
                text.Append(entry.Key).Append(" | ").Append(Input.Names.Name(entry)).Append(" | ")
                    .Append(controls.FindAction(entry.Map, entry.Action).bindings[entry.Binding].effectivePath).Append('\n');
        }

        installation.Game = before;
        Input.Bindings.ApplySchemeKeys(controls, false);
    }

    private static void DumpPad(StringBuilder text)
    {
        text.Append("-- Controls window, gamepad\n");

        foreach (UWKeyBindings.Entry entry in UWKeyBindings.PadEntries)
        {
            text.Append(entry.Key).Append(" | ").Append(Input.Names.Label(entry)).Append(" | ").Append(Input.Names.Name(entry))
                .Append(" | ").Append(Name(Input.Names.ButtonGlyph(Input.Names.Path(entry)))).Append('\n');
        }

        MethodInfo modernPad = typeof(UWHelpControls).GetMethod("ModernPad", BindingFlags.NonPublic | BindingFlags.Instance);
        MethodInfo classicPad = typeof(UWHelpControls).GetMethod("ClassicPad", BindingFlags.NonPublic | BindingFlags.Instance);

        DumpSections(text, "help, modern pad", (List<UWHelpControls.Section>)modernPad.Invoke(new UWHelpControls(Input), null));
        DumpSections(text, "help, classic pad", (List<UWHelpControls.Section>)classicPad.Invoke(new UWHelpControls(Input), null));

        text.Append("-- the hints' pad entries\n");

        foreach (string[] hintEntry in s_hintEntries)
        {
            int binding = int.Parse(hintEntry[1]);
            string path = Input.Names.PadPath(hintEntry[0], binding);

            text.Append(hintEntry[0]).Append('|').Append(binding).Append(" = ").Append(path).Append(" | ")
                .Append(Input.Names.ButtonName(path)).Append(" | ").Append(Name(Input.Names.PadGlyph(hintEntry[0], binding))).Append('\n');
        }

        text.Append("-- the letter grid's hint line\n");

        foreach (string path in s_gridPaths)
            text.Append(path).Append(" = ").Append(Input.Names.ButtonName(path)).Append(" | ").Append(Name(Input.Names.ButtonGlyph(path))).Append('\n');
    }

    private static void DumpSections(StringBuilder text, string title, List<UWHelpControls.Section> sections)
    {
        text.Append("-- ").Append(title).Append('\n');

        foreach (UWHelpControls.Section section in sections)
        {
            text.Append("# ").Append(section.Title).Append(" / ").Append(section.Intro ?? "-").Append('\n');

            foreach (UWHelpControls.Row row in section.Rows)
            {
                text.Append(row.Keys).Append(" | ").Append(row.Text).Append(" |");

                if (row.Glyphs != null)
                {
                    foreach (Texture2D glyph in row.Glyphs)
                        text.Append(' ').Append(Name(glyph));
                }

                text.Append('\n');
            }
        }
    }

    private static string Name(Texture2D texture)
    {
        return texture != null ? texture.name : "(none)";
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
