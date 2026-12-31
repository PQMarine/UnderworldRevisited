using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UWDataImport.Audio;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// settings.json as data (UWUserData) and a table
    /// (UWUserSettingsTable). Three parts, all data-free:
    ///   - the table's shape: one entry per field of UWUserData in the file's order, each entry's
    ///     accessors on the field of its own key, the limits sane, the layout editor's snapshot set;
    ///   - every reading rule (the clamps and the legacy quirks) on crafted values, and that reading
    ///     never writes a value back;
    ///   - the fixtures of Tools/Fixtures/settings: each .json read through the table must read the
    ///     values the editor oracle recorded (.expected.txt, UWSettingsFixtureCheck), and written
    ///     again must give JsonUtility's bytes (.written) - so the file the game saves stays the
    ///     same byte for byte. The JSON reader and writer below mirror JsonUtility as far as these
    ///     files go (pretty print, four spaces, floats as their double's shortest form without an
    ///     exponent, non-ASCII letters as they are, a missing text as "").
    /// </summary>
    public sealed partial class SelfChecks
    {
        private const string SettingsFixturesFolder = "Tools/Fixtures/settings";

        /// <summary>The layout editor's snapshot (UWUserSettings.TakeLayoutSnapshot) as the list of
        /// names it holds. The table's Layout entries must be exactly these.</summary>
        private static readonly string[] s_snapshotKeys =
        {
            "ModernLayout", "ModernBacks", "ModernUiPercent", "ModernCompass", "ModernCompassDisc", "ModernCompassOutline",
            "ModernScroll", "ModernScrollLines", "ModernScrollWidth", "ModernMessageLines", "ModernMessageFade", "ModernGemApart", "ModernFlasksApart", "ModernStoneShelf", "ModernStoneShelfWidth",
            "ModernRuneHollow", "ModernRuneHollowOutline", "ModernSpellHollow", "ModernRuneTablet", "ModernStatsPanel", "ModernCharacterPage",
            "ModernConversationOriginal", "ModernConversationNoOutline", "ConversationTextPercent", "MinimapHidden", "MinimapTurns",
            "ActionBarHidden"
        };

        private static void CheckSettingsTable()
        {
            Check.Group("Settings table (UWUserData, UWUserSettingsTable - cleanup step 8.3)");

            CheckSettingsTableShape();
            CheckSettingsReadingRules();
            CheckSettingsFixtures();
        }

        private static void CheckSettingsTableShape()
        {
            FieldInfo[] fields = typeof(UWUserData).GetFields(BindingFlags.Public | BindingFlags.Instance);

            Array.Sort(fields, (left, right) => left.MetadataToken.CompareTo(right.MetadataToken));

            UWSettingDef[] defs = UWUserSettingsTable.All;

            Check.Int("table: one entry per field of UWUserData", defs.Length, fields.Length);

            StringBuilder order = new StringBuilder();
            StringBuilder access = new StringBuilder();
            HashSet<string> keys = new HashSet<string>();

            for (int at = 0; at < defs.Length && at < fields.Length; at++)
            {
                UWSettingDef def = defs[at];
                FieldInfo field = fields[at];

                if (def.Key != field.Name)
                    order.Append(at).Append(": ").Append(def.Key).Append(" vs field ").Append(field.Name).Append("; ");

                if (!keys.Add(def.Key))
                    order.Append("twice: ").Append(def.Key).Append("; ");

                // The accessors must reach the field of the entry's own key, both ways (a switch
                // both on and off, so that another switch's default cannot pass for it).
                foreach (object marker in SettingsMarkers(field.FieldType, at))
                {
                    UWUserData data = new UWUserData();

                    field.SetValue(data, marker);

                    if (!Equals(def.RawOf(data), marker))
                        access.Append(def.Key).Append(" reads another field; ");

                    UWUserData written = new UWUserData();

                    def.SetRaw(written, marker);

                    if (!Equals(field.GetValue(written), marker))
                        access.Append(def.Key).Append(" writes another field; ");
                }

                if (!Equals(def.Default, field.GetValue(new UWUserData())) && !(field.FieldType == typeof(List<string>)))
                    access.Append(def.Key).Append(" default differs; ");

                if (UWUserSettingsTable.Find(def.Key) != def)
                    access.Append(def.Key).Append(" not found by key; ");
            }

            Check.Str("table: the keys are the field names, in the file's order", order.ToString(), string.Empty);
            Check.Str("table: each entry reads and writes its own field", access.ToString(), string.Empty);

            // The limits: a fallback a rule reads must itself lie within the limits, so that the old
            // property's "fallback, unclamped" and the table's "fallback, clamped" read the same.
            StringBuilder limits = new StringBuilder();

            foreach (UWSettingDef def in defs)
            {
                if (def is UWFloatSettingDef floatDef && floatDef.Normalize != UWSettingNormalize.None)
                {
                    if (!(floatDef.Min <= floatDef.Max))
                        limits.Append(def.Key).Append(" min above max; ");

                    if (floatDef.Normalize == UWSettingNormalize.NotPositiveIsFallback && (floatDef.Fallback < floatDef.Min || floatDef.Fallback > floatDef.Max))
                        limits.Append(def.Key).Append(" fallback outside; ");
                }

                if (def is UWIntSettingDef intDef)
                {
                    if (intDef.Normalize == UWSettingNormalize.OneOfOrFallback && Array.IndexOf(intDef.Choices, intDef.Fallback) < 0)
                        limits.Append(def.Key).Append(" fallback no choice; ");

                    if (intDef.Normalize == UWSettingNormalize.InRangeOrFallback && (intDef.Fallback < intDef.Min || intDef.Fallback > intDef.Max))
                        limits.Append(def.Key).Append(" fallback outside; ");

                    if (intDef.Normalize == UWSettingNormalize.UnsetIsComputed && intDef.WhenUnset == null)
                        limits.Append(def.Key).Append(" nothing computes the unset value; ");
                }
            }

            Check.Str("table: fallbacks within the limits", limits.ToString(), string.Empty);

            List<string> layout = new List<string>();

            foreach (UWSettingDef def in UWUserSettingsTable.InStore(UWSettingStore.Layout))
                layout.Add(def.Key);

            List<string> expected = new List<string>(s_snapshotKeys);

            layout.Sort(StringComparer.Ordinal);
            expected.Sort(StringComparer.Ordinal);

            Check.Str("table: the layout snapshot takes the 26 layout settings",
                string.Join(",", layout), string.Join(",", expected));
            Check.Int("table: nothing in graphics.json or the asset yet",
                UWUserSettingsTable.InStore(UWSettingStore.Graphics).Length + UWUserSettingsTable.InStore(UWSettingStore.Live).Length, 0);
        }

        /// <summary>Values of the field's type that no default has, different per field; for a
        /// switch both on and off.</summary>
        private static object[] SettingsMarkers(Type type, int at)
        {
            if (type == typeof(bool))
                return new object[] { true, false };

            if (type == typeof(int))
                return new object[] { 7000 + at };

            if (type == typeof(float))
                return new object[] { 7000.5f + at };

            if (type == typeof(string))
                return new object[] { "marker " + at };

            return new object[] { new List<string> { "marker " + at } };
        }

        private static void CheckSettingsReadingRules()
        {
            UWUserData data = new UWUserData();

            // Mouse and stick speed: 0 or below was never written by an older build - reads 1.
            data.MouseLookSpeed = 0f;
            SettingsFloat("mouse speed 0 reads 1", UWUserSettingsTable.MouseLookSpeed.Read(data), 1f);
            data.MouseLookSpeed = -2f;
            SettingsFloat("mouse speed -2 reads 1", UWUserSettingsTable.MouseLookSpeed.Read(data), 1f);
            SettingsFloat("reading leaves the stored -2 alone", data.MouseLookSpeed, -2f);
            data.MouseLookSpeed = 0.01f;
            SettingsFloat("mouse speed 0.01 reads the minimum", UWUserSettingsTable.MouseLookSpeed.Read(data), 0.05f);
            data.MouseLookSpeed = 3f;
            SettingsFloat("mouse speed 3 reads the maximum", UWUserSettingsTable.MouseLookSpeed.Read(data), 2f);
            UWUserSettingsTable.MouseLookSpeed.Write(data, 9f);
            SettingsFloat("mouse speed 9 is stored as 2", data.MouseLookSpeed, 2f);
            UWUserSettingsTable.MouseLookSpeed.Write(data, 0f);
            SettingsFloat("mouse speed 0 is stored as the minimum", data.MouseLookSpeed, 0.05f);

            data.StickLookSpeed = 0f;
            SettingsFloat("stick speed 0 reads 1", UWUserSettingsTable.StickLookSpeed.Read(data), 1f);
            data.StickLookSpeed = 0.1f;
            SettingsFloat("stick speed 0.1 reads the minimum", UWUserSettingsTable.StickLookSpeed.Read(data), 0.25f);

            data.EasyMovementInterval = 0f;
            SettingsFloat("easy interval 0 reads the default", UWUserSettingsTable.EasyMovementInterval.Read(data), UWEasyMovement.DefaultRepeatSeconds);
            data.EasyMovementInterval = 0.05f;
            SettingsFloat("easy interval 0.05 reads the minimum", UWUserSettingsTable.EasyMovementInterval.Read(data), UWEasyMovement.MinRepeatSeconds);
            data.EasyMovementInterval = 0.9f;
            SettingsFloat("easy interval 0.9 reads the maximum", UWUserSettingsTable.EasyMovementInterval.Read(data), UWEasyMovement.MaxRepeatSeconds);

            data.LeftStickDeadzone = -0.5f;
            SettingsFloat("deadzone below 0 reads 0", UWUserSettingsTable.LeftStickDeadzone.Read(data), 0f);
            data.RightStickDeadzone = 2f;
            SettingsFloat("deadzone 2 reads half the deflection", UWUserSettingsTable.RightStickDeadzone.Read(data), 0.5f);

            data.HeadBobStrength = 0f;
            SettingsFloat("bob strength 0 reads 0.1", UWUserSettingsTable.HeadBobStrength.Read(data), 0.1f);
            data.SwimViewStrength = 3f;
            SettingsFloat("swim strength 3 reads 1", UWUserSettingsTable.SwimViewStrength.Read(data), 1f);

            data.MusicVolume = 1.7f;
            SettingsFloat("music volume 1.7 reads 1", UWUserSettingsTable.MusicVolume.Read(data), 1f);
            data.SoundVolume = -0.2f;
            SettingsFloat("sound volume -0.2 reads 0", UWUserSettingsTable.SoundVolume.Read(data), 0f);

            data.MusicDevice = 42;
            Check.Int("settings: music device 42 reads the MT-32", UWUserSettingsTable.MusicDevice.Read(data), (int)UWMusicDeviceId.Mt32);
            UWUserSettingsTable.MusicDevice.Write(data, -4);
            Check.Int("settings: music device -4 is stored as the AdLib", data.MusicDevice, (int)UWMusicDeviceId.AdLib);

            data.OriginalFrameTicks = 5;
            Check.Int("settings: frame ticks 5 read 8", UWUserSettingsTable.OriginalFrameTicks.Read(data), 8);
            data.OriginalFrameTicks = 12;
            Check.Int("settings: frame ticks 12 read 12", UWUserSettingsTable.OriginalFrameTicks.Read(data), 12);
            UWUserSettingsTable.OriginalFrameTicks.Write(data, 5);
            Check.Int("settings: frame ticks are stored as given", data.OriginalFrameTicks, 5);
            data.SmoothRampTicks = 0;
            Check.Int("settings: ramp 0 (at once) is a choice", UWUserSettingsTable.SmoothRampTicks.Read(data), 0);
            data.SmoothRampTicks = 3;
            Check.Int("settings: ramp 3 reads 8", UWUserSettingsTable.SmoothRampTicks.Read(data), 8);

            data.HeadBobMode = 9;
            Check.Int("settings: head bob 9 reads Original", UWUserSettingsTable.HeadBobMode.Read(data), (int)UWHeadBobRules.ModeEnum.Original);
            data.WeaponJitterMode = -1;
            Check.Int("settings: weapon jitter -1 reads Original", UWUserSettingsTable.WeaponJitterMode.Read(data), (int)UWHeadBobRules.ModeEnum.Original);
            data.SwimViewMode = 0;
            Check.Int("settings: swim view Off reads Off", UWUserSettingsTable.SwimViewMode.Read(data), (int)UWHeadBobRules.ModeEnum.Off);

            UWUserData preset = new UWUserData();

            Check.Int("settings: preset -1 without an own layout reads Modern", UWUserSettingsTable.InterfacePreset.Read(preset), 0);
            preset.ModernLayout = "0:0.5:0:12:0:100;";
            Check.Int("settings: preset -1 with an own layout reads Custom", UWUserSettingsTable.InterfacePreset.Read(preset), 1);
            preset.ModernLayout = string.Empty;
            preset.MinimapHidden = true;
            Check.Int("settings: preset -1 with the minimap hidden reads Custom", UWUserSettingsTable.InterfacePreset.Read(preset), 1);
            preset.InterfacePreset = 2;
            Check.Int("settings: a chosen preset reads as it is", UWUserSettingsTable.InterfacePreset.Read(preset), 2);

            // THE TEXTURES' LOOK: -1 reads from the two legacy xBR switches, a chosen look as it is.
            UWUserData look = new UWUserData();

            Check.Int("settings: textures -1 without xBR reads Pixels", UWUserSettingsTable.TextureLook.Read(look), (int)UWTextureLookEnum.Pixels);
            look.XbrSprites = true;
            Check.Int("settings: textures -1 with the sprites' xBR reads xBR", UWUserSettingsTable.TextureLook.Read(look), (int)UWTextureLookEnum.Xbr);
            look.XbrSprites = false;
            look.XbrTextures = true;
            Check.Int("settings: textures -1 with the walls' xBR reads xBR", UWUserSettingsTable.TextureLook.Read(look), (int)UWTextureLookEnum.Xbr);
            look.TextureLook = (int)UWTextureLookEnum.Smooth;
            Check.Int("settings: a chosen texture look reads as it is", UWUserSettingsTable.TextureLook.Read(look), (int)UWTextureLookEnum.Smooth);
            Check.Str("textures: the looks' xBR and filter",
                UWTextureLook.ScalesByXbr(UWTextureLookEnum.Smooth) + " " + UWTextureLook.ScalesByXbr(UWTextureLookEnum.Xbr) + " "
                + UWTextureLook.Filter(UWTextureLookEnum.Xbr) + " " + UWTextureLook.Filter(UWTextureLookEnum.Smooth) + " "
                + UWTextureLook.Of(9),
                "False True None Smooth Pixels");

            Check.Int("settings: control scheme -1 (not chosen) reads as it is", UWUserSettingsTable.ControlScheme.Read(new UWUserData()), -1);
            Check.Int("settings: display mode -1 (not chosen) reads as it is", UWUserSettingsTable.DisplayMode.Read(new UWUserData()), -1);

            data.MotionSmoothing = 5;
            Check.Bool("settings: motion smoothing 5 reads Smooth", UWUserSettingsTable.MotionSmoothing.ReadOn(data), true);
            UWUserSettingsTable.MotionSmoothing.WriteOn(data, false);
            Check.Int("settings: Original is stored as 0", data.MotionSmoothing, 0);
            UWUserSettingsTable.MotionViewStepped.WriteOn(data, true);
            Check.Int("settings: stepped is stored as 1", data.MotionViewStepped, 1);

            data.Mt32RomPath = null;
            Check.Str("settings: no ROM folder reads empty", UWUserSettingsTable.Mt32RomPath.Read(data), string.Empty);
            UWUserSettingsTable.GogInstallPath.Write(data, null);
            Check.Str("settings: no game folder is stored empty", data.GogInstallPath, string.Empty);
            Check.Bool("settings: the layout strings keep null", UWUserSettingsTable.ModernLayout.Read(new UWUserData()) == null, true);

            data.KeyBindings = null;

            List<string> bindings = UWUserSettingsTable.KeyBindings.Read(data);

            Check.Bool("settings: no key list reads a new empty one, which stays",
                bindings != null && bindings.Count == 0 && ReferenceEquals(data.KeyBindings, bindings), true);
        }

        private static void SettingsFloat(string name, float actual, float expected)
        {
            Check.Str("settings: " + name, actual.ToString("R", CultureInfo.InvariantCulture), expected.ToString("R", CultureInfo.InvariantCulture));
        }

        private static void CheckSettingsFixtures()
        {
            string root = CheckContext.ProjectRoot;

            if (root == null)
            {
                Check.Pass("settings fixtures", "outside the source tree, skipped");

                return;
            }

            string folder = Path.Combine(root, SettingsFixturesFolder.Replace('/', Path.DirectorySeparatorChar));
            string[] fixtures = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.json") : new string[0];

            Array.Sort(fixtures, StringComparer.Ordinal);

            Check.Bool("settings fixtures: found", fixtures.Length >= 5, true);

            foreach (string fixture in fixtures)
            {
                string name = Path.GetFileNameWithoutExtension(fixture);
                string writtenPath = Path.Combine(folder, name + ".written");
                string expectedPath = Path.Combine(folder, name + ".expected.txt");
                UWUserData data;

                try
                {
                    data = UWSettingsJson.Read(File.ReadAllText(fixture));
                }
                catch (Exception error)
                {
                    Check.Fail("settings fixture " + name + ": reads", error.Message);

                    continue;
                }

                if (File.Exists(writtenPath))
                {
                    string recorded = File.ReadAllText(writtenPath).Replace("\r\n", "\n");
                    string written = UWSettingsJson.Write(data);

                    Check.Str("settings fixture " + name + ": written as JsonUtility writes it", FirstDifference(written, recorded), string.Empty);
                    Check.Str("settings fixture " + name + ": the written file reads and writes again the same",
                        FirstDifference(UWSettingsJson.Write(UWSettingsJson.Read(recorded)), recorded), string.Empty);
                }
                else
                {
                    Check.Fail("settings fixture " + name + ": written", "no " + name + ".written - record with UWSettingsFixtureCheck");
                }

                if (File.Exists(expectedPath))
                    Check.Str("settings fixture " + name + ": reads what the editor oracle recorded", SettingsAgainstOracle(data, expectedPath), string.Empty);
                else
                    Check.Fail("settings fixture " + name + ": expected", "no " + name + ".expected.txt");
            }
        }

        /// <summary>The first line where two texts part, or empty when they are the same.</summary>
        private static string FirstDifference(string actual, string expected)
        {
            if (actual == expected)
                return string.Empty;

            string[] actualLines = actual.Split('\n');
            string[] expectedLines = expected.Split('\n');

            for (int at = 0; at < Math.Max(actualLines.Length, expectedLines.Length); at++)
            {
                string left = at < actualLines.Length ? actualLines[at] : "<end>";
                string right = at < expectedLines.Length ? expectedLines[at] : "<end>";

                if (left != right)
                    return "line " + (at + 1) + ": got " + left + ", expected " + right;
            }

            return "differs (line ends?)";
        }

        /// <summary>
        /// Compares every table entry's read value with the line UWSettingsFixtureCheck recorded for
        /// the UWUserSettings property of the same name (formatted as it formats them: bools as
        /// True/False, floats in their shortest form, the three modes by name, texts quoted, null as
        /// null). MotionSmoothing is the property MotionMode (the number); SaveSuspended is no setting.
        /// Returns the differences, empty when none.
        /// </summary>
        private static string SettingsAgainstOracle(UWUserData data, string expectedPath)
        {
            Dictionary<string, string> recordedValues = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string line in File.ReadAllLines(expectedPath))
            {
                int equals = line.IndexOf(" = ", StringComparison.Ordinal);

                if (equals > 0)
                    recordedValues[line.Substring(0, equals)] = line.Substring(equals + 3);
            }

            StringBuilder differences = new StringBuilder();
            int compared = 0;

            foreach (UWSettingDef def in UWUserSettingsTable.All)
            {
                string property = def.Key == "MotionSmoothing" ? "MotionMode" : def.Key;
                string read = SettingsOracleFormat(def, data);
                string recorded;

                if (!recordedValues.TryGetValue(property, out recorded))
                {
                    differences.Append(property).Append(" not recorded; ");

                    continue;
                }

                compared++;

                if (read != recorded)
                    differences.Append(property).Append(" reads ").Append(read).Append(", recorded ").Append(recorded).Append("; ");
            }

            if (compared != UWUserSettingsTable.All.Length)
                differences.Append("compared ").Append(compared).Append(" of ").Append(UWUserSettingsTable.All.Length);

            return differences.ToString();
        }

        private static string SettingsOracleFormat(UWSettingDef def, UWUserData data)
        {
            switch (def)
            {
                case UWBoolSettingDef boolDef:
                    return boolDef.Read(data) ? "True" : "False";

                case UWFloatSettingDef floatDef:
                    return floatDef.Read(data).ToString("R", CultureInfo.InvariantCulture);

                case UWIntSettingDef intDef when intDef.Normalize == UWSettingNormalize.NonZeroIsOn:
                    return intDef.ReadOn(data) ? "True" : "False";

                // The windows' theme and its ground read as their enums (the settings' properties, cleanup
                // phase 8d); the other InRangeOrFallback entries are the Off/Original/Smooth modes.
                // The motion mode reads as its number (Original, Smooth, Modern; the settings' MotionMode).
                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.MotionSmoothing:
                    return intDef.Read(data).ToString(CultureInfo.InvariantCulture);

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.WindowTheme:
                    return ((UWWindowThemeEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.WindowBackground:
                    return ((UWWindowBackgroundEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.CutsceneSubtitles:
                    return ((UWCutsceneSubtitlesEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.LizardWords:
                    return ((UWLizardWordsEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.SkillRaises:
                    return ((UWSkillRaiseEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.IceGrip:
                    return ((UWIceGripEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef == UWUserSettingsTable.TextureLook:
                    return UWTextureLook.Of(intDef.Read(data)).ToString();

                case UWIntSettingDef intDef when intDef.Normalize == UWSettingNormalize.InRangeOrFallback:
                    return ((UWHeadBobRules.ModeEnum)intDef.Read(data)).ToString();

                case UWIntSettingDef intDef:
                    return intDef.Read(data).ToString(CultureInfo.InvariantCulture);

                case UWTextSettingDef textDef:
                    string text = textDef.Read(data);

                    return text == null ? "null" : "\"" + text + "\"";

                case UWListSettingDef list:
                    List<string> parts = new List<string>();

                    foreach (string item in list.Read(data))
                        parts.Add("\"" + item + "\"");

                    return "[" + string.Join(", ", parts) + "]";

                default:
                    return "?";
            }
        }
    }
}
