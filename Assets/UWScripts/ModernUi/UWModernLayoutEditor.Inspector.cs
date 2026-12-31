using System;
using System.Collections.Generic;
using UnderworldRevisited.Setup;
using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;
using Defs = UWDataImport.UWData.UWUserSettingsTable;
using Element = UnderworldRevisited.ModernUi.UWModernLayout.ElementEnum;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE INSPECTOR'S ROWS AS LISTS PER PART: what the inspector offers with nothing selected, for each part, and for
    /// every part's back.
    ///
    /// A ROW THAT IS A SETTING names its entry of the settings table (UWUserSettingsTable) and takes its
    /// label, its two names and which of them is "on" from there (the entry's Invert: a part's Shown
    /// On / Off); a row may name them otherwise where one setting has two rows (the compass as the
    /// heading's "Direction", the flasks' and the gem's "Stands"). Each row is made anew in every pass
    /// (GatherItems) from the settings as they are, and its change is written through the table and
    /// saved (in memory while the editor's session holds the file, UWUserSettings.SaveSuspended).
    /// </summary>
    public partial class UWModernLayoutEditor
    {
        /// <summary>One row of a list: whether it is there now, and the item it shows for a part.</summary>
        private sealed class InspectorRow
        {
            /// <summary>The row's stable id, for the text table.</summary>
            public string Id;

            /// <summary>There only while this holds (null: always).</summary>
            public Func<bool> VisibleWhen;

            public Func<Element, InspectorItem> Make;
        }

        /// <summary>With nothing selected: the settings of the whole interface, then the
        /// parts switched off, to be switched on again.</summary>
        private InspectorRow[] _overviewRows;

        /// <summary>The language the inspector's rows were built in (UWText.LanguageVersion).</summary>
        private int _inspectorLanguage = -1;

        /// <summary>The game the rows were built for (UWTextures.Game boxed, null without data).</summary>
        private object _inspectorGame;

        /// <summary>Each part's own rows, between its Size and its back.</summary>
        private Dictionary<Element, InspectorRow[]> _partRows;

        /// <summary>A part's back: shape, colour, pattern, border (OffersBack says which parts have one).</summary>
        private InspectorRow[] _backRows;

        private void BuildInspectorRows()
        {
            _overviewRows = new[]
            {
                // The font is set in the Interface window for every preset, not in the editor.
                Show(UWText.T("editor.part.minimap"), Defs.MinimapHidden, true),
                Show(UWText.T("editor.part.action_bar"), Defs.ActionBarHidden, true),
                // The tablet is the rune panel's own mode, its page per game.
                Show(UWText.T("editor.part.compass"), Defs.ModernCompass, false),
                Show(UWText.T("editor.part.stone_shelf"), Defs.ModernStoneShelf, false),
                Show(UWText.T("editor.part.rune_hollow"), Defs.ModernRuneHollow, false),
                Show(UWText.T("editor.part.rune_tablet"), Defs.ModernRuneTablet, false),
                Show(UWText.T("editor.part.stats_panel"), Defs.ModernStatsPanel, false),
                Show(UWText.T("editor.part.character_page"), Defs.ModernCharacterPage, false)
            };

            InspectorRow[] flaskStands =
            {
                // Apart or back on the shelf; the part being inspected stands apart (it is shown).
                Switch(Defs.ModernFlasksApart, UWText.T("editor.stands"), Stands(), true, 0)
            };

            _partRows = new Dictionary<Element, InspectorRow[]>
            {
                // Off hides the bar and its keys; Show brings it back.
                { Element.ActionBar, new[] { Switch(Defs.ActionBarHidden) } },
                { Element.Minimap, new[] { Switch(Defs.MinimapHidden), Switch(Defs.MinimapTurns) } },
                { Element.Heading, new[] { Switch(Defs.ModernCompass, UWText.T("editor.direction"),
                    new[] { UWText.T("editor.direction.text"), UWText.T("editor.direction.compass") }, false) } },
                {
                    Element.Compass, new[]
                    {
                        Switch(Defs.ModernCompass),
                        // The free cross or the original's stone disc with the movement arrows; the
                        // second game's compass lies in a hollow of its frame, so there the choice says so.
                        Switch(Defs.ModernCompassDisc, names: CompassLooks()),
                        // The disc's black outline, as the original's in the frame.
                        Switch(Defs.ModernCompassOutline, visibleWhen: () => Modern.Layout.IsCompassDisc),
                        // The second game's gem in the compass or apart, alone.
                        Switch(Defs.ModernGemApart, names: new[] { UWText.T("setting.ModernGemApart.choice.compass"), UWText.T("setting.ModernGemApart.choice.apart") },
                            visibleWhen: () => Modern.Layout.IsGemOfTheCompass && Modern.Layout.IsCompassShown)
                    }
                },
                {
                    Element.Vitals, new[]
                    {
                        // The power gem between the flasks (Modern) or on a stand of its own (the
                        // original's). The stand and the shelf are the first game's art.
                        // Where the gem lies in the compass (the second game's while it shows) the compass offers it.
                        Switch(Defs.ModernGemApart, visibleWhen: () => !IsGemBackInCompass()),
                        // The flasks freed one by one - the shelf goes, the gem stands apart.
                        Switch(Defs.ModernFlasksApart)
                    }
                },
                {
                    Element.Conversation, new[]
                    {
                        // The original's look.
                        Switch(Defs.ModernConversationOriginal),
                        // The history's and the answers' text size: set here only.
                        new InspectorRow { Id = Defs.ConversationTextPercent.LabelId, Make = ConversationTextRow },
                        // The original look's black outline, on by default.
                        Switch(Defs.ModernConversationNoOutline, visibleWhen: () => Modern.Layout.IsConversationOriginal)
                    }
                },
                // A part being inspected is shown: its Shown row reads On (review F 2.8, as before).
                { Element.CharacterPage, new[] { Switch(Defs.ModernCharacterPage, fixedCurrent: 0) } },
                { Element.StatsPanel, new[] { Switch(Defs.ModernStatsPanel, fixedCurrent: 0) } },
                // Off brings the rune panel back.
                { Element.RuneTablet, new[] { Switch(Defs.ModernRuneTablet, fixedCurrent: 0) } },
                {
                    Element.RuneHollow, new[]
                    {
                        Switch(Defs.ModernRuneHollow, fixedCurrent: 0),
                        // A black outline, as the compass disc's.
                        Switch(Defs.ModernRuneHollowOutline)
                    }
                },
                // The active spells as a row or in the frame's hollow, where the game has one (UW2 plan stage U6 step 2c).
                { Element.Spells, new[] { Switch(Defs.ModernSpellHollow, visibleWhen: () => Modern.Layout.HasSpellHollow) } },
                { Element.HealthFlask, flaskStands },
                { Element.ManaFlask, flaskStands },
                {
                    // Back on the shelf takes the flasks back as well: without them there is none. Back into the second
                    // game's compass, while it shows, leaves the flasks as they are.
                    Element.PowerGem, new[]
                    {
                        Only(Switch(Defs.ModernGemApart, UWText.T("editor.stands"), Stands(), true, 0, at =>
                        {
                            if (at == 1)
                                Settings.ModernFlasksApart = false;
                        }), () => !IsGemBackInCompass()),
                        Only(Switch(Defs.ModernGemApart, UWText.T("editor.stands"),
                            new[] { UWText.T("editor.stands.apart"), UWText.T("editor.stands.in_compass") }, true, 0), IsGemBackInCompass)
                    }
                },
                {
                    // A deco panel: shown or not, and its width in the shelf's own
                    // pixels, a tile (12) at a time. The edges can be dragged with the mouse too (GripAt).
                    Element.StoneShelf, new[]
                    {
                        Switch(Defs.ModernStoneShelf, fixedCurrent: 0),
                        new InspectorRow { Id = Defs.ModernStoneShelfWidth.LabelId, Make = ShelfWidthRow }
                    }
                },
                {
                    Element.Messages, new[]
                    {
                        // The original's scroll, from each game's own frame (the second game's since UW2 plan stage U6 step 2b).
                        Switch(Defs.ModernScroll),
                        // The lines the scroll shows are its paper's rows, one more than the setting counts
                        // (UWModernScrollSize.Rows).
                        new InspectorRow { Id = Defs.ModernScrollLines.LabelId, VisibleWhen = () => Settings.ModernScroll, Make = ScrollLinesRow },
                        // Its width (GitHub issue 29): the paper between the rollers, WidthStep at a time; its
                        // right edge can be dragged too (ScrollGripAt).
                        new InspectorRow { Id = Defs.ModernScrollWidth.LabelId, VisibleWhen = () => Settings.ModernScroll, Make = ScrollWidthRow },
                        // The dark box's lines (GitHub issue 4).
                        new InspectorRow { Id = Defs.ModernMessageLines.LabelId, VisibleWhen = () => !Settings.ModernScroll, Make = BoxLinesRow },
                        // The box's lines fade out after a time (GitHub issue 18); never by default.
                        new InspectorRow { Id = Defs.ModernMessageFade.LabelId, VisibleWhen = () => !Settings.ModernScroll, Make = BoxFadeRow }
                    }
                },
                { Element.CharacterPanel, new[] { new InspectorRow { Id = "layout.window", Make = DockRow } } },
                { Element.RunePanel, new[] { new InspectorRow { Id = "layout.window", Make = DockRow } } }
            };

            _backRows = BackRows();
        }

        /// <summary>The compass's two looks: the cross, and the disc (the first game) or the hollow (the second, which has no
        /// disc - UWCompassGeometry.HasArrows tells the games apart, the disc carrying the arrows).</summary>
        private string[] CompassLooks()
        {
            string[] names = (string[])Defs.ModernCompassDisc.ChoiceLabels.Clone();
            UWDataImport.DataImport data = Modern.Data;

            if (names.Length > 1 && data != null && !UWCompassGeometry.Of(data.GameData.Textures).HasArrows)
                names[1] = UWText.T("editor.compass.hollow");

            return names;
        }

        /// <summary>A row shown only while the game has its part.</summary>
        private static InspectorRow Only(InspectorRow row, Func<bool> has)
        {
            Func<bool> before = row.VisibleWhen;

            row.VisibleWhen = before == null ? has : () => has() && before();

            return row;
        }

        /// <summary>Whether the gem goes back into the compass, not onto the shelf: the second game's, while its compass
        /// shows (UWModernLayout.IsGemOfTheCompass).</summary>
        private bool IsGemBackInCompass()
        {
            return Modern.Layout.IsGemOfTheCompass && Modern.Layout.IsCompassShown;
        }

        /// <summary>The flasks' and the gem's Stands row: apart, or back on the shelf.</summary>
        private static string[] Stands()
        {
            return new[] { UWText.T("editor.stands.apart"), UWText.T("editor.stands.on_shelf") };
        }

        /// <summary>
        /// A switch of the settings table as two named segments: the entry's label and names unless
        /// given, "on" the second unless inverted. fixedCurrent: the segment shown as chosen whatever
        /// the setting holds; after: what else a choice sets, before the file is written.
        /// </summary>
        private InspectorRow Switch(UWBoolSettingDef def, string label = null, string[] names = null, bool? invert = null,
            int fixedCurrent = -1, Action<int> after = null, Func<bool> visibleWhen = null)
        {
            bool effectiveInvert = invert ?? def.Invert;
            string effectiveLabel = label ?? def.Label;
            string[] effectiveNames = names ?? def.ChoiceLabels;

            return new InspectorRow
            {
                Id = def.LabelId,
                VisibleWhen = visibleWhen,
                Make = element => Choice(effectiveLabel, effectiveNames,
                    fixedCurrent >= 0 ? fixedCurrent : (def.Read(Settings.Data) != effectiveInvert ? 1 : 0),
                    at =>
                    {
                        def.Write(Settings.Data, (at == 1) != effectiveInvert);

                        if (after != null)
                            after(at);

                        SaveSettings();
                    })
            };
        }

        /// <summary>A part switched off, with Show to switch it on again: there while the setting holds
        /// hidden.</summary>
        private InspectorRow Show(string part, UWBoolSettingDef def, bool hidden)
        {
            return new InspectorRow
            {
                Id = def.LabelId + ".show",
                VisibleWhen = () => def.Read(Settings.Data) == hidden,
                Make = element => ActionItem(part, UWText.T("editor.show"), at => { def.Write(Settings.Data, !hidden); SaveSettings(); })
            };
        }

        /// <summary>A number of the settings table with - and +, written in its format.</summary>
        private static InspectorItem Stepper(UWSettingDef def, int value, bool canDown, bool canUp, Action<int> choose)
        {
            return Stepper(def.Label, UWSetupPageDrawer.FormatOf(def.Format)(value), canDown, canUp, choose);
        }

        private InspectorItem ConversationTextRow(Element element)
        {
            int textPercent = Modern.Conversation.TextPercent;

            return Stepper(Defs.ConversationTextPercent, textPercent, textPercent > UWModernConversation.MinTextPercent,
                textPercent < UWModernConversation.MaxTextPercent, at =>
                {
                    Settings.ConversationTextPercent = Mathf.Clamp(textPercent
                        + (at == 0 ? -UWModernConversation.TextPercentStep : UWModernConversation.TextPercentStep),
                        UWModernConversation.MinTextPercent, UWModernConversation.MaxTextPercent);
                    SaveSettings();
                });
        }

        private InspectorItem ShelfWidthRow(Element element)
        {
            int max = Modern.Layout.StoneShelfMaxWidth;
            int width = Mathf.Min(Modern.Layout.StoneShelfWidth, max);

            return Stepper(Defs.ModernStoneShelfWidth, width, width > UWHudArt.StoneShelfMinWidth, width < max, at =>
            {
                Settings.ModernStoneShelfWidth = Mathf.Clamp(width + (at == 0 ? -12 : 12), UWHudArt.StoneShelfMinWidth, max);
                SaveSettings();
            });
        }

        private InspectorItem ScrollLinesRow(Element element)
        {
            int lines = Modern.ScrollSize.Lines;

            return Stepper(Defs.ModernScrollLines, lines + 1, lines > UWModernScroll.MinLines, lines < UWModernScroll.MaxLines, at =>
            {
                Settings.ModernScrollLines = Mathf.Clamp(lines + (at == 0 ? -1 : 1), UWModernScroll.MinLines, UWModernScroll.MaxLines);
                SaveSettings();
            });
        }

        private InspectorItem ScrollWidthRow(Element element)
        {
            int extra = Modern.ScrollSize.ExtraWidth;

            // Wider or narrower to the right only, as the grip at its right edge.
            // The number is the scroll's own width (320 the original's); narrower too (GitHub issue 29).
            return Stepper(Defs.ModernScrollWidth, Modern.ScrollSize.OwnWidth, extra > UWModernScroll.MinExtraWidth, extra < UWModernScroll.MaxExtraWidth, at =>
            {
                int to = extra + (at == 0 ? -UWModernScroll.WidthStep : UWModernScroll.WidthStep);

                if (Modern.Layout.TryGetRect(UWModernLayout.ElementEnum.Messages, out Rect rect))
                    SetScrollWidth(rect, extra, to, true);
                else
                {
                    Settings.ModernScrollWidth = Mathf.Clamp(to, UWModernScroll.MinExtraWidth, UWModernScroll.MaxExtraWidth);
                    SaveSettings();
                }
            });
        }

        private InspectorItem BoxLinesRow(Element element)
        {
            int lines = Modern.Layout.MessageLines;

            return Stepper(Defs.ModernMessageLines, lines, lines > UWModernScroll.MinLines, lines < UWMessageLog.HistoryCount, at =>
            {
                StepModernMessageLines(at == 0 ? -1 : 1);
                SaveSettings();
            });
        }

        /// <summary>The message box's fade: Never, then the seconds of UWMessageLogModel.FadeChoices.</summary>
        private InspectorItem BoxFadeRow(Element element)
        {
            int fade = UWMessageLogModel.StepFade(Settings.ModernMessageFade, 0);
            int[] choices = UWMessageLogModel.FadeChoices;
            string value = fade <= 0 ? UWText.T("editor.fade.never") : UWText.F("editor.fade.seconds", fade);

            return Stepper(Defs.ModernMessageFade.Label, value, fade > choices[0], fade < choices[choices.Length - 1], at =>
            {
                Settings.ModernMessageFade = UWMessageLogModel.StepFade(fade, at == 0 ? -1 : 1);
                SaveSettings();
            });
        }

        /// <summary>A panel moved is a free window; Dock puts it back at its edge.</summary>
        private InspectorItem DockRow(Element element)
        {
            // Docked with its handle moved along the edge, Dock puts the handle back at its height too.
            bool docked = Modern.Layout.IsDocked(element) && !Modern.Layout.IsDockMoved(element);

            return ActionItem(UWText.T("editor.window"), docked ? UWText.T("editor.window.docked") : UWText.T("editor.window.dock"), at => Modern.Layout.Reset(element), !docked);
        }

        /// <summary>
        /// A part's generated back (UWModernBacks, UWBackdropArt): its shape, and
        /// once it has one the colour, the pattern and the border - colour and pattern apart.
        /// Every part has it; a leather part chooses between its leather and a back in its place, which
        /// is always a rectangle.
        /// </summary>
        private InspectorRow[] BackRows()
        {
            return new[]
            {
                // "Background" written out ("Back" also reads as "go back"), "Default" for the leather -
                // the modern scheme's default, not the original's look -, "Custom" for a back of the part's own.
                new InspectorRow
                {
                    Id = "layout.back.shape",
                    Make = element =>
                    {
                        UWModernBacks.Back back = Modern.BackOf(element);

                        if (UWModernBacks.IsLeatherPart(element))
                        {
                            return Choice(UWText.T("editor.back"), new[] { UWText.T("editor.back.default"), UWText.T("editor.back.custom") }, back.Shape == UWBackdropArt.ShapeEnum.None ? 0 : 1, at =>
                            {
                                UWModernBacks.Back changed = Modern.BackOf(element);

                                changed.Shape = at == 0 ? UWBackdropArt.ShapeEnum.None : UWBackdropArt.ShapeEnum.Rect;
                                UWModernBacks.Set(Settings, element, changed);
                            });
                        }

                        return Choice(UWText.T("editor.back"), new[] { UWText.T("editor.back.none"), UWText.T("editor.back.oval"), UWText.T("editor.back.rect") }, (int)back.Shape, at =>
                        {
                            UWModernBacks.Back changed = Modern.BackOf(element);

                            changed.Shape = (UWBackdropArt.ShapeEnum)at;
                            UWModernBacks.Set(Settings, element, changed);
                        });
                    }
                },
                // Each choice shown as a sample of itself: the colours in the pattern chosen, the patterns in the colour chosen.
                new InspectorRow
                {
                    Id = "layout.back.colour",
                    Make = element =>
                    {
                        UWModernBacks.Back back = Modern.BackOf(element);
                        InspectorItem colours = Radio(UWText.T("editor.back.colour"), 4, (int)back.Colour, at =>
                        {
                            UWModernBacks.Back changed = Modern.BackOf(element);

                            changed.Colour = (UWBackdropArt.ColourEnum)at;
                            UWModernBacks.Set(Settings, element, changed);
                        }, back.Shape != UWBackdropArt.ShapeEnum.None);

                        colours.Previews = new Texture2D[4];

                        for (int at = 0; at < 4; at++)
                            colours.Previews[at] = BackPreview(at, (int)back.Pattern);

                        return colours;
                    }
                },
                new InspectorRow
                {
                    Id = "layout.back.pattern",
                    Make = element =>
                    {
                        UWModernBacks.Back back = Modern.BackOf(element);
                        InspectorItem patterns = Radio(UWText.T("editor.back.pattern"), 4, (int)back.Pattern, at =>
                        {
                            UWModernBacks.Back changed = Modern.BackOf(element);

                            changed.Pattern = (UWBackdropArt.PatternEnum)at;
                            UWModernBacks.Set(Settings, element, changed);
                        }, back.Shape != UWBackdropArt.ShapeEnum.None);

                        patterns.Previews = new Texture2D[4];

                        for (int at = 0; at < 4; at++)
                            patterns.Previews[at] = BackPreview((int)back.Colour, at);

                        return patterns;
                    }
                },
                new InspectorRow
                {
                    Id = "layout.back.border",
                    Make = element =>
                    {
                        UWModernBacks.Back back = Modern.BackOf(element);

                        return Choice(UWText.T("editor.back.border"), new[] { UWText.T("editor.back.border.on"), UWText.T("editor.back.border.off") }, back.Border ? 0 : 1, at =>
                        {
                            UWModernBacks.Back changed = Modern.BackOf(element);

                            changed.Border = at == 0;
                            UWModernBacks.Set(Settings, element, changed);
                        }, back.Shape != UWBackdropArt.ShapeEnum.None);
                    }
                }
            };
        }

        /// <summary>What the inspector offers for the selection now: the overview with nothing
        /// selected, else the part's size, its own rows, its back where it has one, and Reset part.</summary>
        private void GatherItems()
        {
            // Built anew when the language changed: some rows take their texts when they are built
            // (a language switched while the game runs).
            // And when another game runs: rows take the game's words too (the compass's recess, UW2 plan stage U6 step 1).
            UWDataImport.DataImport data = Modern.Data;
            object game = data != null && data.GameData.Textures != null ? (object)data.GameData.Textures.Game : null;

            if (_overviewRows == null || _inspectorLanguage != UWText.LanguageVersion || !Equals(_inspectorGame, game))
            {
                _inspectorLanguage = UWText.LanguageVersion;
                _inspectorGame = game;
                BuildInspectorRows();
            }

            _items.Clear();

            if (_selected < 0)
            {
                AddRows(_overviewRows, default(Element));

                if (_items.Count == 1)
                    _items.Add(Info(UWText.T("editor.overview_hint")));

                return;
            }

            Element element = (Element)_selected;
            int percent = Modern.Layout.Percent(element);

            _items.Add(Stepper(UWText.T("editor.size"), percent + " %", true, true, at =>
            {
                if (Modern.Layout.TryGetRect(element, out Rect rect))
                    Modern.Layout.SetPercent(element, percent + (at == 0 ? -UWModernLayout.PercentStep : UWModernLayout.PercentStep), rect);
            }));

            if (_partRows.TryGetValue(element, out InspectorRow[] rows))
                AddRows(rows, element);

            if (OffersBack(element))
                AddRows(_backRows, element);

            _items.Add(ActionItem(string.Empty, UWText.T("editor.reset_part"), at => Modern.Layout.Reset(element)));
        }

        private void AddRows(InspectorRow[] rows, Element element)
        {
            foreach (InspectorRow row in rows)
            {
                if (row.VisibleWhen == null || row.VisibleWhen())
                    _items.Add(row.Make(element));
            }
        }
    }
}
