#nullable enable

using System;
using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>What a setting is to the one who changes it: the kind
    /// of row it gets. The stored type is the def's own (UWIntSettingDef for a Choice, or for a
    /// switch kept as a number like MotionSmoothing).</summary>
    public enum UWSettingKind
    {
        /// <summary>On or off.</summary>
        Bool,

        /// <summary>A whole number.</summary>
        Int,

        Float,

        /// <summary>One of a few numbered choices: a mode, a device, a preset, a tab.</summary>
        Choice,

        Text,

        /// <summary>Lines of text (the changed key bindings).</summary>
        List
    }

    /// <summary>Where a setting lives.</summary>
    public enum UWSettingStore
    {
        /// <summary>settings.json, through UWUserSettings.</summary>
        User,

        /// <summary>settings.json as well, and part of the modern interface's layout: the layout
        /// editor's snapshot takes exactly these (UWUserSettings.TakeLayoutSnapshot).</summary>
        Layout,

        /// <summary>graphics.json (UWGraphicsDetail). No entries yet.</summary>
        Graphics,

        /// <summary>The live values of the UWSettings asset, the developer's tuning. No entries
        /// yet.</summary>
        Live
    }

    /// <summary>
    /// What the game makes of a stored value. Each rule is a reading rule of older
    /// settings files and must stay as it is (Tools/Fixtures/settings pins every one of them).
    /// Reading never writes the value back: a file keeps what it holds until the player changes the
    /// setting, so a file read and saved again stays the same byte for byte.
    /// </summary>
    public enum UWSettingNormalize
    {
        /// <summary>Read and written as stored.</summary>
        None,

        /// <summary>Read and written within Min to Max.</summary>
        Clamp,

        /// <summary>Zero or below reads as Fallback (a value an older build wrote before the
        /// setting existed, or never wrote: MouseLookSpeed, StickLookSpeed, EasyMovementInterval),
        /// anything else within Min to Max; written within Min to Max.</summary>
        NotPositiveIsFallback,

        /// <summary>A value that is not one of Choices reads as Fallback (OriginalFrameTicks,
        /// SmoothRampTicks); written as given.</summary>
        OneOfOrFallback,

        /// <summary>A value outside Min to Max reads as Fallback (the three Off/Original/Smooth
        /// modes read Original); written as given.</summary>
        InRangeOrFallback,

        /// <summary>A switch kept as a number: anything but 0 reads as on; written as 1 or 0
        /// (MotionSmoothing, MotionViewStepped).</summary>
        NonZeroIsOn,

        /// <summary>Below 0 is "not chosen yet" and reads as what WhenUnset works out from the
        /// other settings (InterfacePreset); written as given.</summary>
        UnsetIsComputed,

        /// <summary>No text reads and is written as the empty one.</summary>
        NullIsEmpty,

        /// <summary>No list reads as a new empty one, which stays (KeyBindings).</summary>
        NullIsNewList
    }

    /// <summary>How a row shows a number beside its slider or between its - and + . The drawer writes the text; the
    /// format also says by how much a value must move
    /// to count as changed, so the file is written once a shown step changes and not on every frame
    /// of a drag.</summary>
    public enum UWSettingFormat
    {
        /// <summary>No value shown.</summary>
        None,

        /// <summary>A share as whole per cent, "85 %": the volumes, the look speeds, the strengths,
        /// the deadzones. Changed when the per cent changes.</summary>
        Percent,

        /// <summary>"0.85": the colour help. Changed when the value moves at all.</summary>
        TwoDecimals,

        /// <summary>Seconds as whole milliseconds, "250 ms": the easy movement.</summary>
        Milliseconds,

        /// <summary>Whole degrees, "90°": the view angle.</summary>
        Degrees,

        /// <summary>A whole multiple, "2x": the world's resolution.</summary>
        Factor,

        /// <summary>The palette's shade steps, "1.5 steps", "Off" at 0. Changed when the value
        /// moves at all.</summary>
        ShadeSteps,

        /// <summary>A whole number kept as per cent, "120 %": the layout editor's sizes.</summary>
        WholePercent,

        /// <summary>A whole number as it is: the layout editor's widths and lines.</summary>
        Number
    }

    /// <summary>
    /// ONE SETTING OF settings.json, DESCRIBED: its key, which is the JSON field name and the UWUserData field and is
    /// never renamed,
    /// what kind of row it is, where it lives, its limits and the rule by which a stored value is
    /// read (Normalize). UWUserSettingsTable lists one per field of UWUserData, in the file's order.
    ///
    /// WHAT THE PLAYER SEES OF IT: its label, hint and choice texts
    /// with a stable id each (the text table, UWText, maps the ids), how a
    /// number is shown (Format), when its row is greyed (EnabledWhen) or left out (VisibleWhen),
    /// The setup dialogs' page
    /// tables (UWSetupPage) and the layout editor's inspector take them from here; a row may still
    /// say it otherwise where one setting has two rows. Nothing here draws.
    /// </summary>
    public abstract class UWSettingDef
    {
        /// <summary>The JSON field name and the UWUserData field - never renamed.</summary>
        public readonly string Key;

        public readonly UWSettingKind Kind;

        public UWSettingStore Store = UWSettingStore.User;

        public UWSettingNormalize Normalize = UWSettingNormalize.None;

        /// <summary>The row's label, its id for the text table ("setting.Key").</summary>
        public string? LabelId;

        /// <summary>The label in the language in force (UWText), null without an id.</summary>
        public string? Label => LabelId == null ? null : UWText.T(LabelId);

        /// <summary>The explanation under the row, null where it has none; its id
        /// ("setting.Key.hint").</summary>
        public string? HintId;

        public string? Hint => HintId == null ? null : UWText.T(HintId);

        /// <summary>A choice row's texts, one per choice in the order of the choices (for an int
        /// setting with Choices one per value there, else one per number from 0; for a switch first
        /// off, then on - unless Invert); their ids ("setting.Key.choice").</summary>
        public string[]? ChoiceIds;

        private string[]? _choiceLabels;

        private int _choiceLabelsOf = -1;

        /// <summary>The choice texts in the language in force, null without ids. Kept until the
        /// language changes (UWText.LanguageVersion): a row asks for them on every pass.</summary>
        public string[]? ChoiceLabels
        {
            get
            {
                if (ChoiceIds == null)
                    return null;

                if (_choiceLabels == null || _choiceLabelsOf != UWText.LanguageVersion)
                {
                    _choiceLabels = Array.ConvertAll(ChoiceIds, UWText.T);
                    _choiceLabelsOf = UWText.LanguageVersion;
                }

                return _choiceLabels;
            }
        }

        /// <summary>A switch shown the other way round: the stored true is the row's first choice
        /// (the layout's "hidden" switches shown as Shown On / Off).</summary>
        public bool Invert;

        public UWSettingFormat Format = UWSettingFormat.None;

        /// <summary>The row takes input only while this holds (null: always), else it is drawn
        /// greyed - a setting without effect is greyed.</summary>
        public Func<UWUserData, bool>? EnabledWhen;

        /// <summary>The row is there only while this holds (null: always).</summary>
        public Func<UWUserData, bool>? VisibleWhen;

        /// <summary>Whether the row is greyed for these settings.</summary>
        public bool IsEnabled(UWUserData data)
        {
            return EnabledWhen == null || EnabledWhen(data);
        }

        public bool IsVisible(UWUserData data)
        {
            return VisibleWhen == null || VisibleWhen(data);
        }

        protected UWSettingDef(string key, UWSettingKind kind)
        {
            Key = key;
            Kind = kind;
        }

        /// <summary>The stored value, boxed, exactly as the file holds it - for the layout
        /// snapshot and the self-check. The game reads through the typed Read.</summary>
        public abstract object? RawOf(UWUserData data);

        /// <summary>Puts a stored value back as it was taken by RawOf.</summary>
        public abstract void SetRaw(UWUserData data, object? value);

        /// <summary>The value a fresh start has (the field's initializer in UWUserData).</summary>
        public object? Default
        {
            get { return RawOf(new UWUserData()); }
        }

        /// <summary>Mathf.Clamp's rule, without the engine: below the minimum the minimum, above
        /// the maximum the maximum, anything else (NaN too) as it is.</summary>
        public static float Clamp(float value, float min, float max)
        {
            if (value < min)
                return min;

            if (value > max)
                return max;

            return value;
        }

        public static int Clamp(int value, int min, int max)
        {
            if (value < min)
                return min;

            if (value > max)
                return max;

            return value;
        }

        public override string ToString()
        {
            return Key;
        }
    }

    /// <summary>A setting kept as a float.</summary>
    public sealed class UWFloatSettingDef : UWSettingDef
    {
        public float Min;

        public float Max;

        /// <summary>What a slider and its arrows move by; 0 = no step of its own.</summary>
        public float Step;

        /// <summary>What NotPositiveIsFallback reads instead of zero or below.</summary>
        public float Fallback;

        private readonly Func<UWUserData, float> _get;

        private readonly Action<UWUserData, float> _set;

        public UWFloatSettingDef(string key, Func<UWUserData, float> get, Action<UWUserData, float> set)
            : base(key, UWSettingKind.Float)
        {
            _get = get;
            _set = set;
        }

        /// <summary>The setting as the game uses it.</summary>
        public float Read(UWUserData data)
        {
            return ReadValue(_get(data));
        }

        /// <summary>Stores a new value, within the limits where the setting has them.</summary>
        public void Write(UWUserData data, float value)
        {
            _set(data, WriteValue(value));
        }

        /// <summary>A stored number as the game reads it.</summary>
        public float ReadValue(float stored)
        {
            switch (Normalize)
            {
                case UWSettingNormalize.Clamp:
                    return Clamp(stored, Min, Max);

                case UWSettingNormalize.NotPositiveIsFallback:
                    return Clamp(stored <= 0f ? Fallback : stored, Min, Max);

                default:
                    return stored;
            }
        }

        /// <summary>A number as it is stored.</summary>
        public float WriteValue(float value)
        {
            return Normalize == UWSettingNormalize.None ? value : Clamp(value, Min, Max);
        }

        public override object? RawOf(UWUserData data)
        {
            return _get(data);
        }

        public override void SetRaw(UWUserData data, object? value)
        {
            if (value is float number)
                _set(data, number);
        }
    }

    /// <summary>A setting kept as an int: a number, a numbered choice, or a switch kept as a
    /// number (NonZeroIsOn).</summary>
    public sealed class UWIntSettingDef : UWSettingDef
    {
        public int Min;

        public int Max;

        /// <summary>What OneOfOrFallback and InRangeOrFallback read instead of a value they do not
        /// take.</summary>
        public int Fallback;

        /// <summary>The values OneOfOrFallback takes.</summary>
        public int[]? Choices;

        /// <summary>The number that means "not chosen yet" when the setting has one (-1), else
        /// null. ControlScheme and DisplayMode read it as it is - their owners decide what it
        /// means (UWControlScheme, UWDisplayMode); InterfacePreset works it out (WhenUnset).</summary>
        public int? Unset;

        /// <summary>What UnsetIsComputed reads for a stored value below 0.</summary>
        public Func<UWUserData, int>? WhenUnset;

        private readonly Func<UWUserData, int> _get;

        private readonly Action<UWUserData, int> _set;

        public UWIntSettingDef(string key, UWSettingKind kind, Func<UWUserData, int> get, Action<UWUserData, int> set)
            : base(key, kind)
        {
            _get = get;
            _set = set;
        }

        /// <summary>The setting as the game uses it.</summary>
        public int Read(UWUserData data)
        {
            int stored = _get(data);

            switch (Normalize)
            {
                case UWSettingNormalize.Clamp:
                    return Clamp(stored, Min, Max);

                case UWSettingNormalize.OneOfOrFallback:
                    return Array.IndexOf(Choices, stored) >= 0 ? stored : Fallback;

                case UWSettingNormalize.InRangeOrFallback:
                    return stored >= Min && stored <= Max ? stored : Fallback;

                case UWSettingNormalize.UnsetIsComputed:
                    return stored < 0 && WhenUnset != null ? WhenUnset(data) : stored;

                default:
                    return stored;
            }
        }

        /// <summary>Stores a new value, within the limits where the setting has them.</summary>
        public void Write(UWUserData data, int value)
        {
            _set(data, Normalize == UWSettingNormalize.Clamp ? Clamp(value, Min, Max) : value);
        }

        /// <summary>A switch kept as a number (NonZeroIsOn): anything but 0 is on.</summary>
        public bool ReadOn(UWUserData data)
        {
            return _get(data) != 0;
        }

        /// <summary>Stores a switch kept as a number: 1 or 0.</summary>
        public void WriteOn(UWUserData data, bool on)
        {
            _set(data, on ? 1 : 0);
        }

        /// <summary>The choice a row shows for the stored value: its place among Choices where the
        /// setting has them (-1 for none of them), else the number itself.</summary>
        public int IndexOf(UWUserData data)
        {
            int value = Read(data);

            return Choices != null ? Array.IndexOf(Choices, value) : value;
        }

        /// <summary>The value a row's choice stores: the one at that place among Choices, else the
        /// number itself.</summary>
        public int ValueAt(int index)
        {
            return Choices != null ? Choices[index] : index;
        }

        public override object? RawOf(UWUserData data)
        {
            return _get(data);
        }

        public override void SetRaw(UWUserData data, object? value)
        {
            if (value is int number)
                _set(data, number);
        }
    }

    /// <summary>A switch kept as a bool.</summary>
    public sealed class UWBoolSettingDef : UWSettingDef
    {
        private readonly Func<UWUserData, bool> _get;

        private readonly Action<UWUserData, bool> _set;

        public UWBoolSettingDef(string key, Func<UWUserData, bool> get, Action<UWUserData, bool> set)
            : base(key, UWSettingKind.Bool)
        {
            _get = get;
            _set = set;
        }

        public bool Read(UWUserData data)
        {
            return _get(data);
        }

        public void Write(UWUserData data, bool value)
        {
            _set(data, value);
        }

        public override object? RawOf(UWUserData data)
        {
            return _get(data);
        }

        public override void SetRaw(UWUserData data, object? value)
        {
            if (value is bool on)
                _set(data, on);
        }
    }

    /// <summary>A text: a path, or one of the layout's opaque strings (ModernLayout, ModernBacks -
    /// their owners read them, the table only keeps them).</summary>
    public sealed class UWTextSettingDef : UWSettingDef
    {
        private readonly Func<UWUserData, string?> _get;

        private readonly Action<UWUserData, string?> _set;

        public UWTextSettingDef(string key, Func<UWUserData, string?> get, Action<UWUserData, string?> set)
            : base(key, UWSettingKind.Text)
        {
            _get = get;
            _set = set;
        }

        public string? Read(UWUserData data)
        {
            string? stored = _get(data);

            return Normalize == UWSettingNormalize.NullIsEmpty ? stored ?? string.Empty : stored;
        }

        public void Write(UWUserData data, string? value)
        {
            _set(data, Normalize == UWSettingNormalize.NullIsEmpty ? value ?? string.Empty : value);
        }

        public override object? RawOf(UWUserData data)
        {
            return _get(data);
        }

        public override void SetRaw(UWUserData data, object? value)
        {
            _set(data, (string?)value);
        }
    }

    /// <summary>Lines of text, changed in place by their owner (UWKeyBindings).</summary>
    public sealed class UWListSettingDef : UWSettingDef
    {
        private readonly Func<UWUserData, List<string>> _get;

        private readonly Action<UWUserData, List<string>> _set;

        public UWListSettingDef(string key, Func<UWUserData, List<string>> get, Action<UWUserData, List<string>> set)
            : base(key, UWSettingKind.List)
        {
            _get = get;
            _set = set;
        }

        /// <summary>The list itself, to change in place; NullIsNewList puts an empty one in where
        /// there is none.</summary>
        public List<string>? Read(UWUserData data)
        {
            List<string> list = _get(data);

            if (list == null && Normalize == UWSettingNormalize.NullIsNewList)
            {
                list = new List<string>();
                _set(data, list);
            }

            return list;
        }

        public override object? RawOf(UWUserData data)
        {
            return _get(data);
        }

        public override void SetRaw(UWUserData data, object? value)
        {
            if (value is List<string> list)
                _set(data, list);
        }
    }
}
