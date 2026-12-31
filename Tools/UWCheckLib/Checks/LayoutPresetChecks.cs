using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The layout editor's starting points as tables
    /// (UWLayoutPresets). Each preset applied to settings whose every field holds a marker must give
    /// exactly what UWModernLayoutEditor.ChooseStart sets by hand - the values below are
    /// that method's lines - and must leave every other setting alone (the UI size, the font, the
    /// minimap's turning, the conversation's text size, the shelf's width the editor works out after
    /// the reload, and everything outside the layout).
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckLayoutPresets()
        {
            Check.Group("Layout presets (UWLayoutPresets - cleanup step 8.4)");

            Check.Str("presets: the segments' names", string.Join(",", UWLayoutPresets.StartNames), "Custom,Modern,Classic Modular");
            Check.Int("presets: Custom writes nothing", UWLayoutPresets.Values[UWLayoutStart.Custom].Length, 0);

            CheckLayoutPreset(UWLayoutStart.Custom, new Dictionary<string, object>());

            // ChooseStart, Modern (classic false): the own places cleared, every piece off, the
            // message box's lines back to its default (0).
            CheckLayoutPreset(UWLayoutStart.Modern, new Dictionary<string, object>
            {
                { "ModernLayout", string.Empty }, { "ModernCompass", false }, { "ModernCompassDisc", false }, { "ModernScroll", false },
                { "ModernGemApart", false }, { "ModernFlasksApart", false }, { "ModernStoneShelf", false }, { "ModernRuneHollow", false },
                { "ModernSpellHollow", false },
                { "ModernRuneTablet", false }, { "ModernStatsPanel", false }, { "ModernCharacterPage", false },
                { "ModernConversationOriginal", false }, { "MinimapHidden", false }, { "ActionBarHidden", false }, { "ModernMessageLines", 0 }
            });

            // ChooseStart, Classic Modular: its places and pieces, then the five scroll lines, the
            // two outlines on, the conversation's outline on (NoOutline false) and no backs.
            CheckLayoutPreset(UWLayoutStart.ClassicModular, new Dictionary<string, object>
            {
                { "ModernLayout", UWLayoutPresets.ClassicModularLayout }, { "ModernCompass", true }, { "ModernCompassDisc", true },
                { "ModernScroll", true }, { "ModernGemApart", true }, { "ModernFlasksApart", true }, { "ModernStoneShelf", true },
                { "ModernRuneHollow", true }, { "ModernSpellHollow", true }, { "ModernRuneTablet", true }, { "ModernStatsPanel", true },
                { "ModernCharacterPage", true },
                { "ModernConversationOriginal", true }, { "MinimapHidden", true }, { "ActionBarHidden", true }, { "ModernMessageLines", 0 },
                { "ModernScrollLines", 5 }, { "ModernScrollWidth", 0 }, { "ModernCompassOutline", true }, { "ModernRuneHollowOutline", true },
                { "ModernConversationNoOutline", false }, { "ModernBacks", string.Empty }
            });

            // THE SECOND GAME'S PLACES (UW2 plan stage U6 step 3): Classic Modular writes the game's own; the rest as the first.
            UWUserData second = new UWUserData();

            UWLayoutPresets.Apply(UWLayoutStart.ClassicModular, second, UWGame.Uw2);
            Check.Bool("presets: Classic Modular writes the second game's places there, the rest as the first game's",
                second.ModernLayout == UWLayoutPresets.ClassicModularLayoutUw2 && second.ModernSpellHollow && second.ModernCompass
                && second.ModernScrollWidth == UWLayoutPresets.ClassicModularScrollWidthUw2 && !second.ModernGemApart
                && UWLayoutPresets.ClassicModularLayoutOf(UWGame.Uw1) == UWLayoutPresets.ClassicModularLayout, true);

            // The places as laid out in the editor and taken over, pinned.
            Check.Str("presets: Classic Modular's places", UWLayoutPresets.ClassicModularLayout,
                "2:0.5:1:0:-4:100;3:0.5:0:-57.3:40:100;4:0:0:0:6:80;10:0.5:0:-0.12:5.9:100;11:0.5:0:45.42:5.73:100;12:0:0:0:0:100;"
                + "14:1:0:-100.3:5.7:100;15:1:0:-75.4:6:100;16:1:0:-127.6:5.7:100;17:0:0.5:-3.3:-35:100;18:1:0:0:0:100;19:1:0.5:-0.13:36:100;");

            // The second game's scroll, narrowed as laid out in the editor, pinned.
            Check.Int("presets: Classic Modular's scroll width on the second game", UWLayoutPresets.ClassicModularScrollWidthUw2, -48);

            // The second game's places, as laid out in the editor and taken over, pinned.
            Check.Str("presets: Classic Modular's places on the second game", UWLayoutPresets.ClassicModularLayoutUw2,
                "2:0.5:1:0:-4:100;3:0.5:0:-66.8:1.5:100;4:0:0:0:0:100;10:0.5:0:0.11:-5.79:100;11:0.5:0:45.42:5.73:100;12:0:0:0:0:100;"
                + "14:1:0:-93.75:0.25:100;15:1:0:-67.41:-1.19:100;16:0.5:0:66.54:0.5:100;17:0:0.5:0:-31.99:100;18:1:0:0:0:100;19:1:0.5:6.77:39.83:100;");
        }

        /// <summary>Applies the preset over markers in every field and compares every setting - twice,
        /// the switches' markers once on and once off, so that each written switch shows.</summary>
        private static void CheckLayoutPreset(UWLayoutStart start, Dictionary<string, object> wanted)
        {
            CheckLayoutPreset(start, wanted, 0);
            CheckLayoutPreset(start, wanted, 1);
        }

        private static void CheckLayoutPreset(UWLayoutStart start, Dictionary<string, object> wanted, int parity)
        {
            UWSettingDef[] defs = UWUserSettingsTable.All;
            UWUserData data = new UWUserData();
            UWUserData markers = new UWUserData();

            for (int at = 0; at < defs.Length; at++)
            {
                object marker = SettingsMarkers(defs[at].RawOf(data)?.GetType() ?? typeof(string), at)[0];

                if (marker is bool)
                    marker = ((at + parity) % 2) == 0;

                defs[at].SetRaw(data, marker);
                defs[at].SetRaw(markers, marker);
            }

            UWLayoutPresets.Apply(start, data, UWGame.Uw1);

            StringBuilder problems = new StringBuilder();
            int written = 0;

            foreach (UWSettingDef def in defs)
            {
                object actual = def.RawOf(data);
                object expected = wanted.TryGetValue(def.Key, out object value) ? value : def.RawOf(markers);

                if (wanted.ContainsKey(def.Key))
                    written++;

                if (!Equals(actual, expected))
                    problems.Append(def.Key).Append(" is ").Append(actual).Append(" not ").Append(expected).Append("; ");

                if (wanted.ContainsKey(def.Key) && def.Store != UWSettingStore.Layout)
                    problems.Append(def.Key).Append(" is no layout setting; ");
            }

            Check.Str("presets: " + start + " sets what ChooseStart set, nothing else (" + parity + ")", problems.ToString(), string.Empty);
            Check.Int("presets: " + start + " writes " + wanted.Count + " settings (" + parity + ")", UWLayoutPresets.Values[start].Length, wanted.Count);
            Check.Int("presets: " + start + " - all of them found (" + parity + ")", written, wanted.Count);
        }
    }
}
