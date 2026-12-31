#nullable enable

using System.Collections.Generic;

namespace UWDataImport.UWData
{
    /// <summary>What the layout editor's "Preset" starts from (the numbers are its segments' order).</summary>
    public enum UWLayoutStart
    {
        /// <summary>The own layout as saved.</summary>
        Custom = 0,

        /// <summary>The modern interface at its default places, no original pieces.</summary>
        Modern = 1,

        /// <summary>The original's pieces freed as elements (UWModernClassicPlus).</summary>
        ClassicModular = 2
    }

    /// <summary>
    /// THE LAYOUT EDITOR'S STARTING POINTS AS TABLES: for each preset the layout settings it copies into the own layout,
    /// entry and value. UWModernLayoutEditor.ChooseStart applies them.
    ///
    /// "Preset" puts the own layout back as it was saved first, then writes these; Custom writes
    /// nothing. Modern clears the own places and every original piece and switch; Classic Modular
    /// brings its places, its pieces with their outlines, five scroll lines and no generated backs.
    /// The UI size and the font stay as they are. The one value no table can hold - the stone shelf as wide as the screen
    /// leaves beside the stats panel - the editor works out after the layout is reloaded.
    ///
    /// Tools/UWSelfCheck pins every value (LayoutPresets).
    /// </summary>
    public static class UWLayoutPresets
    {
        /// <summary>Classic Modular's places, as the own layout keeps them (UWUserSettings.ModernLayout,
        /// UWHudLayout's text).</summary>
        public const string ClassicModularLayout =
            "2:0.5:1:0:-4:100;3:0.5:0:-57.3:40:100;4:0:0:0:6:80;10:0.5:0:-0.12:5.9:100;11:0.5:0:45.42:5.73:100;12:0:0:0:0:100;"
            + "14:1:0:-100.3:5.7:100;15:1:0:-75.4:6:100;16:1:0:-127.6:5.7:100;17:0:0.5:-3.3:-35:100;18:1:0:0:0:100;19:1:0.5:-0.13:36:100;";

        /// <summary>
        /// THE SECOND GAME'S CLASSIC MODULAR PLACES: the layout laid out
        /// in the second game's own layout from the editor's Classic Modular start.
        /// </summary>
        public const string ClassicModularLayoutUw2 =
            "2:0.5:1:0:-4:100;3:0.5:0:-66.8:1.5:100;4:0:0:0:0:100;10:0.5:0:0.11:-5.79:100;11:0.5:0:45.42:5.73:100;12:0:0:0:0:100;"
            + "14:1:0:-93.75:0.25:100;15:1:0:-67.41:-1.19:100;16:0.5:0:66.54:0.5:100;17:0:0.5:0:-31.99:100;18:1:0:0:0:100;19:1:0.5:6.77:39.83:100;";

        /// <summary>Classic Modular's places for a game.</summary>
        public static string ClassicModularLayoutOf(UWGame game)
        {
            return game == UWGame.Uw2 ? ClassicModularLayoutUw2 : ClassicModularLayout;
        }

        /// <summary>Lines of text Classic Modular's message scroll holds.</summary>
        public const int ClassicModularScrollLines = 5;

        /// <summary>The columns Classic Modular's scroll is wider than the game's original (UWModernScrollSize.ExtraWidth): the
        /// first game's the original's own width.</summary>
        public const int ClassicModularScrollWidth = 0;

        /// <summary>The second game's, narrowed to go with its places (ClassicModularLayoutUw2).</summary>
        public const int ClassicModularScrollWidthUw2 = -48;

        /// <summary>Classic Modular's scroll width for a game.</summary>
        public static int ClassicModularScrollWidthOf(UWGame game)
        {
            return game == UWGame.Uw2 ? ClassicModularScrollWidthUw2 : ClassicModularScrollWidth;
        }

        /// <summary>The segments' ids for the text table (UWTextEnglish.Editor.cs).</summary>
        public static readonly string[] StartIds = { "layout.preset.custom", "layout.preset.modern", "layout.preset.classicmodular" };

        /// <summary>The segments' names in the language in force, in the order of UWLayoutStart.</summary>
        public static string[] StartNames => System.Array.ConvertAll(StartIds, UWText.T);

        /// <summary>Each preset's entries and values, in the order ChooseStart writes them.</summary>
        public static readonly IReadOnlyDictionary<UWLayoutStart, KeyValuePair<UWSettingDef, object>[]> Values =
            new Dictionary<UWLayoutStart, KeyValuePair<UWSettingDef, object>[]>
            {
                { UWLayoutStart.Custom, new KeyValuePair<UWSettingDef, object>[0] },
                { UWLayoutStart.Modern, Start(false) },
                { UWLayoutStart.ClassicModular, Start(true) }
            };

        /// <summary>Writes the preset's values into the settings (nothing for Custom); Classic Modular's places and scroll
        /// width are the game's (ClassicModularLayoutOf, ClassicModularScrollWidthOf).</summary>
        public static void Apply(UWLayoutStart start, UWUserData data, UWGame game)
        {
            foreach (KeyValuePair<UWSettingDef, object> value in Values[start])
                value.Key.SetRaw(data, value.Value);

            if (start == UWLayoutStart.ClassicModular && game != UWGame.Uw1)
            {
                UWUserSettingsTable.ModernLayout.SetRaw(data, ClassicModularLayoutOf(game));
                UWUserSettingsTable.ModernScrollWidth.SetRaw(data, ClassicModularScrollWidthOf(game));

                // The second game's gem stays in its compass (UWModernLayout.IsGemOfTheCompass); "apart" frees it there.
                UWUserSettingsTable.ModernGemApart.SetRaw(data, false);
            }
        }

        /// <summary>Modern clears what Classic Modular brings; Classic Modular adds its scroll's
        /// lines, the outlines and no generated backs.</summary>
        private static KeyValuePair<UWSettingDef, object>[] Start(bool classic)
        {
            List<KeyValuePair<UWSettingDef, object>> values = new List<KeyValuePair<UWSettingDef, object>>
            {
                Value(UWUserSettingsTable.ModernLayout, classic ? ClassicModularLayout : string.Empty),
                Value(UWUserSettingsTable.ModernCompass, classic),
                Value(UWUserSettingsTable.ModernCompassDisc, classic),
                Value(UWUserSettingsTable.ModernScroll, classic),
                Value(UWUserSettingsTable.ModernGemApart, classic),
                Value(UWUserSettingsTable.ModernFlasksApart, classic),
                Value(UWUserSettingsTable.ModernStoneShelf, classic),
                Value(UWUserSettingsTable.ModernRuneHollow, classic),
                Value(UWUserSettingsTable.ModernSpellHollow, classic),
                Value(UWUserSettingsTable.ModernRuneTablet, classic),
                Value(UWUserSettingsTable.ModernStatsPanel, classic),
                Value(UWUserSettingsTable.ModernCharacterPage, classic),
                Value(UWUserSettingsTable.ModernConversationOriginal, classic),
                Value(UWUserSettingsTable.MinimapHidden, classic),
                Value(UWUserSettingsTable.ActionBarHidden, classic),
                Value(UWUserSettingsTable.ModernMessageLines, 0)
            };

            if (classic)
            {
                values.Add(Value(UWUserSettingsTable.ModernScrollLines, ClassicModularScrollLines));
                values.Add(Value(UWUserSettingsTable.ModernScrollWidth, ClassicModularScrollWidth));
                values.Add(Value(UWUserSettingsTable.ModernCompassOutline, true));
                values.Add(Value(UWUserSettingsTable.ModernRuneHollowOutline, true));
                values.Add(Value(UWUserSettingsTable.ModernConversationNoOutline, false));
                values.Add(Value(UWUserSettingsTable.ModernBacks, string.Empty));
            }

            return values.ToArray();
        }

        private static KeyValuePair<UWSettingDef, object> Value(UWSettingDef def, object value)
        {
            return new KeyValuePair<UWSettingDef, object>(def, value);
        }
    }
}
