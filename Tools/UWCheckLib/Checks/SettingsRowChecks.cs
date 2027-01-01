using System;
using System.Collections.Generic;
using System.Text;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What the settings table says about each setting's row - its
    /// texts and their ids, the choice texts per choice, the inverted switches, and the rules that
    /// grey a row or leave it out (the Motion dialog's rows by the motion mode, the volumes by their
    /// switches, the strengths by their modes, the factor by the resolution switch). Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckSettingsRows()
        {
            Check.Group("Settings rows (UWSettingDef texts and conditions - cleanup step 8.4)");

            CheckSettingsRowTexts();
            CheckSettingsRowConditions();
        }

        private static void CheckSettingsRowTexts()
        {
            StringBuilder problems = new StringBuilder();
            HashSet<string> ids = new HashSet<string>();
            int described = 0;

            foreach (UWSettingDef def in UWUserSettingsTable.All)
            {
                if ((def.LabelId == null) != (def.Label == null))
                    problems.Append(def.Key).Append(" label without id; ");

                if ((def.HintId == null) != (def.Hint == null))
                    problems.Append(def.Key).Append(" hint without id; ");

                if ((def.ChoiceIds == null) != (def.ChoiceLabels == null)
                    || (def.ChoiceIds != null && def.ChoiceIds.Length != def.ChoiceLabels.Length))
                    problems.Append(def.Key).Append(" choice texts and ids differ; ");

                if (def.Hint != null && def.Label == null)
                    problems.Append(def.Key).Append(" hint without label; ");

                foreach (string id in new[] { def.LabelId, def.HintId })
                {
                    if (id != null && !ids.Add(id))
                        problems.Append("id twice: ").Append(id).Append("; ");
                }

                if (def.ChoiceIds != null)
                {
                    foreach (string id in def.ChoiceIds)
                    {
                        if (!ids.Add(id))
                            problems.Append("id twice: ").Append(id).Append("; ");
                    }
                }

                if (def.Label != null)
                {
                    described++;

                    if (def.LabelId != "setting." + def.Key)
                        problems.Append(def.Key).Append(" id not from its key; ");

                    if (def.Label.StartsWith(" ") || def.Label.Length == 0)
                        problems.Append(def.Key).Append(" label with leading space or empty; ");
                }

                // As many choice texts as choices: per value among Choices, per mode, per switch two.
                if (def.ChoiceLabels != null)
                {
                    int wanted = -1;

                    if (def is UWIntSettingDef intDef && intDef.Choices != null)
                        wanted = intDef.Choices.Length;
                    else if (def is UWIntSettingDef mode && mode.Normalize == UWSettingNormalize.InRangeOrFallback)
                        wanted = mode.Max - mode.Min + 1;
                    else if (def.Kind == UWSettingKind.Bool)
                        wanted = 2;

                    if (wanted >= 0 && def.ChoiceLabels.Length != wanted)
                        problems.Append(def.Key).Append(" has ").Append(def.ChoiceLabels.Length).Append(" choice texts for ")
                            .Append(wanted).Append(" choices; ");
                }

                if (def.Invert && def.Kind != UWSettingKind.Bool)
                    problems.Append(def.Key).Append(" inverted but no switch; ");
            }

            Check.Str("rows: texts, ids and choices consistent", problems.ToString(), string.Empty);
            // The number of settings the table describes for the setup bar and the inspector.
            Check.Int("rows: settings described for the setup bar and the inspector", described, 112);

            // A few texts as the dialogs show them.
            Check.Str("rows: the frame rates' texts", string.Join(",", UWUserSettingsTable.OriginalFrameTicks.ChoiceLabels), "64,32,21,16");
            Check.Str("rows: the ramp's texts", string.Join(",", UWUserSettingsTable.SmoothRampTicks.ChoiceLabels), "0.6 s,0.3 s,0.15 s,At once");
            Check.Str("rows: a mode's texts", string.Join(",", UWUserSettingsTable.SwimViewMode.ChoiceLabels), "Off,Original,Smooth");
            Check.Str("rows: an id", UWUserSettingsTable.HeadBobMode.ChoiceIds[2], "setting.HeadBobMode.choice.smooth");

            // The ramp's and the frame rate's choices map to their ticks and back.
            UWUserData data = new UWUserData { SmoothRampTicks = 4, OriginalFrameTicks = 16 };

            Check.Int("rows: ramp 4 ticks is the third choice", UWUserSettingsTable.SmoothRampTicks.IndexOf(data), 2);
            Check.Int("rows: the fourth frame choice stores 16", UWUserSettingsTable.OriginalFrameTicks.ValueAt(3), 16);
            Check.Int("rows: frame 16 ticks is the fourth choice", UWUserSettingsTable.OriginalFrameTicks.IndexOf(data), 3);
            data.SmoothRampTicks = 5;
            Check.Int("rows: a ramp none of the choices reads 8, the second", UWUserSettingsTable.SmoothRampTicks.IndexOf(data), 1);
            Check.Int("rows: a mode stores its number", UWUserSettingsTable.HeadBobMode.ValueAt(2), 2);

            // Switches: index 1 is on, except where the entry is inverted (a part's Shown On / Off).
            data.ModernCompass = true;
            data.MinimapHidden = true;
            data.MotionSmoothing = 7;
            Check.Int("rows: the compass shown is Shown On", UWUserSettingsTable.SwitchIndex(UWUserSettingsTable.ModernCompass, data), 0);
            Check.Int("rows: the minimap hidden is Shown Off", UWUserSettingsTable.SwitchIndex(UWUserSettingsTable.MinimapHidden, data), 1);
            Check.Int("rows: MotionSmoothing 7 is Smooth", UWUserSettingsTable.SwitchIndex(UWUserSettingsTable.MotionSmoothing, data), 1);
            UWUserSettingsTable.WriteSwitch(UWUserSettingsTable.MotionSmoothing, data, false);
            Check.Int("rows: Original stores 0", data.MotionSmoothing, 0);
            UWUserSettingsTable.WriteSwitch(UWUserSettingsTable.ModernStoneShelf, data, true);
            Check.Bool("rows: a bool switch stores itself", data.ModernStoneShelf, true);
        }

        private static void CheckSettingsRowConditions()
        {
            UWUserData data = new UWUserData { MotionSmoothing = 1 };

            // Motion: the ramp belongs to Smooth, the picture and the frame rate to Original.
            Check.Bool("rows: Smooth - the ramp takes input", UWUserSettingsTable.SmoothRampTicks.IsEnabled(data), true);
            Check.Bool("rows: Smooth - the picture is greyed", UWUserSettingsTable.MotionViewStepped.IsEnabled(data), false);
            Check.Bool("rows: Smooth - the frame rate is greyed", UWUserSettingsTable.OriginalFrameTicks.IsEnabled(data), false);
            data.MotionSmoothing = 0;
            Check.Bool("rows: Original - the ramp is greyed", UWUserSettingsTable.SmoothRampTicks.IsEnabled(data), false);
            Check.Bool("rows: Original - the picture takes input", UWUserSettingsTable.MotionViewStepped.IsEnabled(data), true);
            Check.Bool("rows: Original - the frame rate takes input", UWUserSettingsTable.OriginalFrameTicks.IsEnabled(data), true);
            Check.Bool("rows: the motion switch itself always takes input", UWUserSettingsTable.MotionSmoothing.IsEnabled(data), true);

            // Modern (the character motor): its own ramp row in place of Smooth's, the
            // picture and the frame rate greyed; a number out of range reads Smooth.
            Check.Bool("rows: Original - no Modern ramp", UWUserSettingsTable.ModernRampTicks.IsVisible(data), false);
            Check.Bool("rows: Original - the Smooth ramp row shown", UWUserSettingsTable.SmoothRampTicks.IsVisible(data), true);
            data.MotionSmoothing = 2;
            Check.Bool("rows: Modern - its own ramp shown", UWUserSettingsTable.ModernRampTicks.IsVisible(data), true);
            Check.Bool("rows: Modern - the Smooth ramp row left out", UWUserSettingsTable.SmoothRampTicks.IsVisible(data), false);
            Check.Bool("rows: Modern - the picture is greyed", UWUserSettingsTable.MotionViewStepped.IsEnabled(data), false);
            Check.Bool("rows: Modern - the frame rate is greyed", UWUserSettingsTable.OriginalFrameTicks.IsEnabled(data), false);
            Check.Int("rows: Modern's ramp is at once by default", UWUserSettingsTable.ModernRampTicks.Read(new UWUserData()), 0);
            data.MotionSmoothing = 9;
            Check.Int("rows: motion 9 reads Smooth", UWUserSettingsTable.MotionSmoothing.Read(data), UWUserSettingsTable.MotionSmooth);
            Check.Bool("rows: ... with Smooth's ramp", UWUserSettingsTable.SmoothRampTicks.IsVisible(data) && UWUserSettingsTable.SmoothRampTicks.IsEnabled(data), true);
            data.MotionSmoothing = 0;

            // The strengths only under Smooth; a mode out of range reads Original.
            foreach (int mode in new[] { 0, 1, 2, 9 })
            {
                data.HeadBobMode = mode;
                data.WeaponJitterMode = mode;
                data.SwimViewMode = mode;

                bool wanted = mode == 2;

                Check.Bool("rows: head bob mode " + mode + " shows the strength", UWUserSettingsTable.HeadBobStrength.IsVisible(data), wanted);
                Check.Bool("rows: weapon mode " + mode + " shows the strength", UWUserSettingsTable.WeaponJitterStrength.IsVisible(data), wanted);
                Check.Bool("rows: swimming mode " + mode + " shows the strength", UWUserSettingsTable.SwimViewStrength.IsVisible(data), wanted);
            }

            // The volumes by their switches.
            data.MusicEnabled = false;
            data.SoundEnabled = true;
            Check.Bool("rows: music off greys its volume", UWUserSettingsTable.MusicVolume.IsEnabled(data), false);
            Check.Bool("rows: sound on leaves its volume", UWUserSettingsTable.SoundVolume.IsEnabled(data), true);
            data.MusicEnabled = true;
            data.SoundEnabled = false;
            Check.Bool("rows: music on leaves its volume", UWUserSettingsTable.MusicVolume.IsEnabled(data), true);
            Check.Bool("rows: sound off greys its volume", UWUserSettingsTable.SoundVolume.IsEnabled(data), false);

            // The factor's slider only at the original's resolution.
            data.OriginalWorldResolution = false;
            Check.Bool("rows: no factor at the full resolution", UWUserSettingsTable.OriginalWorldResolutionFactor.IsVisible(data), false);
            data.OriginalWorldResolution = true;
            Check.Bool("rows: the factor at the original's", UWUserSettingsTable.OriginalWorldResolutionFactor.IsVisible(data), true);

            // The windows' ground only for a carved theme.
            data.WindowTheme = (int)UWWindowThemeEnum.Plain;
            Check.Bool("rows: Plain greys the windows' ground", UWUserSettingsTable.WindowBackground.IsEnabled(data), false);
            data.WindowTheme = (int)UWWindowThemeEnum.Stone;
            Check.Bool("rows: Stone leaves the windows' ground", UWUserSettingsTable.WindowBackground.IsEnabled(data), true);

            // Everything else is always there and takes input.
            StringBuilder other = new StringBuilder();
            HashSet<UWSettingDef> conditional = new HashSet<UWSettingDef>
            {
                UWUserSettingsTable.SmoothRampTicks, UWUserSettingsTable.ModernRampTicks, UWUserSettingsTable.MotionViewStepped, UWUserSettingsTable.OriginalFrameTicks,
                UWUserSettingsTable.HeadBobStrength, UWUserSettingsTable.WeaponJitterStrength, UWUserSettingsTable.SwimViewStrength,
                UWUserSettingsTable.MusicVolume, UWUserSettingsTable.SoundVolume, UWUserSettingsTable.OriginalWorldResolutionFactor,
                UWUserSettingsTable.WindowBackground
            };

            foreach (UWSettingDef def in UWUserSettingsTable.All)
            {
                if (!conditional.Contains(def) && (def.EnabledWhen != null || def.VisibleWhen != null))
                    other.Append(def.Key).Append("; ");
            }

            Check.Str("rows: no other setting has a condition", other.ToString(), string.Empty);
        }
    }
}
