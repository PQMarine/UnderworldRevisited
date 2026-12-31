using System.Collections.Generic;
using UnderworldRevisited.Shared;
using UnderworldRevisited.Uw1;
using UnderworldRevisited.Uw2;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Setup
{
    /// <summary>The help's SPELLS tab: the rune spells circle by circle, with their rune pictures, a
    /// click to lay them into the casting hollow, and below them either the spells the manual does not
    /// name that the character has LEARNED, the half known ones and how many are still to find
    /// (UWKnowledge, GitHub issue 19) - or, with the Gameplay window's "Show every mantra and
    /// spell", all of them folded away.</summary>
    public sealed class UWHelpSpellsTab : UWHelpTab
    {
        /// <summary>The panel with what the manual does not name - closed until asked for.</summary>
        private bool _showMoreSpells;

        public override UWHelpTabId Id => UWHelpTabId.Spells;

        public override string TitleId => "help.tab.spells";

        /// <summary>The list, drawn through IUWHelpFlow.</summary>
        protected override void OnFlow(IUWHelpFlow flow)
        {
            DataImport data = Data();

            flow.Line(UWText.T("help.spells.title"), UWHelpLookEnum.Heading);
            flow.Line(UWText.T("help.spells.intro"), UWHelpLookEnum.Dim);

            DrawSpellList(flow, data, (spell, named) => named, null);

            // The second game has no notes from the first game's manual: every spell stands in the one list.
            if (SecondGame() != null)
                return;

            flow.Space(16f);

            if (!Scene.Settings.KnowledgeShowAll)
            {
                DrawLearned(flow, data);

                return;
            }

            if (flow.Fold(_showMoreSpells ? UWText.T("help.spells.hide_more")
                    : UWText.T("help.spells.show_more")))
                _showMoreSpells = !_showMoreSpells;

            if (_showMoreSpells)
                DrawSpellList(flow, data, (spell, named) => !named, null);
        }

        /// <summary>The hidden spells the character knows, each with where from; the half known ones with the
        /// runes known so far; how many are still to find.</summary>
        private void DrawLearned(IUWHelpFlow flow, DataImport data)
        {
            UWKnowledge known = Scene.Session.Knowledge;
            UWPlayerFile bag = data != null ? data.Session.PlayerState.Record.FileUw1 : null;
            int learned = 0;

            flow.Line(UWText.T("help.knowledge.learned"), UWHelpLookEnum.SubHeading);

            DrawSpellList(flow, data,
                (spell, named) => !named && known.SpellState(spell.Index, bag, out UWKnowledge.Entry _) == UWKnowledge.SpellStateEnum.Known,
                spell =>
                {
                    known.SpellState(spell.Index, bag, out UWKnowledge.Entry entry);
                    learned++;

                    return UWHelpKnowledge.SourceText(entry);
                });

            bool half = false;

            foreach (int spellIndex in UWKnowledgeSources.HiddenSpells)
            {
                if (known.SpellState(spellIndex, bag, out UWKnowledge.Entry _) != UWKnowledge.SpellStateEnum.Half
                    || spellIndex < 0 || spellIndex >= Scene.Session.RunicMagic.AllSpells.Count)
                    continue;

                string name = data != null ? UWRunicMagic.GetName(Scene.Session.RunicMagic.AllSpells[spellIndex], data.GameData.Strings) : string.Empty;

                flow.Line(string.Format("<b>{0}</b>   <color=#{1}>{2}</color>", name, UWGuiTheme.AccentHex,
                    UWKnowledgeSources.HalfRunes(spellIndex)), UWHelpLookEnum.Text);
                flow.Line(UWText.T("help.spells.half"), UWHelpLookEnum.Dim);
                flow.Space(EntrySpacing);
                half = true;
            }

            if (learned == 0 && !half)
                flow.Line(UWText.T("help.knowledge.none_yet"), UWHelpLookEnum.Dim);

            if (learned < UWKnowledgeSources.HiddenSpells.Length)
                flow.Line(UWText.F("help.knowledge.to_find", UWKnowledgeSources.HiddenSpells.Length - learned), UWHelpLookEnum.Dim);
        }

        /// <summary>
        /// The rune spells circle by circle - the ones the manual names, or the others.
        ///
        /// RUNE ICONS AND A CLICK TO EQUIP: each spell shows its runes as the game's rune pictures, grey
        /// where the rune is not in the bag yet. A left click on the row lays the runes into the casting
        /// hollow, replacing what lay there - only when all of them are in the bag, as the shelf itself
        /// only offers what the bag holds. The spell lying in the hollow right now is marked.
        /// </summary>
        private void DrawSpellList(IUWHelpFlow flow, DataImport data, System.Func<UWRunicMagic.Spell, bool, bool> show,
            System.Func<UWRunicMagic.Spell, string> underLine)
        {
            int circle = 0;
            UWPlayerFile player = data != null ? data.Session.PlayerState.Record.FileUw1 : null;
            UWGameUI ui = Scene.GameUi;
            IReadOnlyList<int> shelf = ui != null ? ui.Runes.Shelf.Selected : null;

            // THE SECOND GAME: its hollow is on UWGameScreenUw2, not on UWGameUI; its spell table is AllSpells already, and the first game's manual notes (keyed by the first game's
            // spell numbers) are not shown.
            UWPlayerRecordUw2 second = SecondGame();
            UWGameScreenUw2 screenUw2 = second != null ? Scene.Uw2.Screen : null;

            if (second != null)
                shelf = screenUw2 != null ? Scene.Session.PlayerState.RuneShelf.Selected : null;

            foreach (UWRunicMagic.Spell spell in Scene.Session.RunicMagic.AllSpells)
            {
                if (spell.RuneSequence == UWRunicMagic.EmptySequence)
                    continue;

                string note = null;
                bool named = second == null && UWHelpContent.ManualSpellNotes.TryGetValue(spell.Index, out note);

                if (second == null && !show(spell, named))
                    continue;

                if (Scene.Session.RunicMagic.CircleOf(spell) != circle)
                {
                    circle = Scene.Session.RunicMagic.CircleOf(spell);

                    flow.Space(10f);
                    flow.Line(UWText.F("help.spells.circle", circle, Scene.Session.RunicMagic.ManaCostOf(spell)), UWHelpLookEnum.SubHeading);
                }

                string name = data != null ? UWRunicMagic.GetName(spell, data.GameData.Strings) : string.Empty;
                List<int> runes = UWRuneShelfModel.RunesOf(spell.RuneSequence);
                bool allInBag = second != null ? HasRunesUw2(second, runes) : player != null && player.HasRunes(spell.RuneSequence);

                bool onShelf = IsOnShelf(shelf, runes);

                _icons.Clear();

                foreach (int rune in runes)
                {
                    bool inBag = second != null ? second.HasRune(rune)
                        : player != null && player.HasRune((UWRune)rune);

                    _icons.Add(RuneIcon(data, rune, !inBag));
                }

                // The rune pictures, then the name, the runes and whether they lie in the hollow; a press
                // on the row lays the runes there (IUWHelpFlow.RuneRow; the drawing is
                // UWHelpKitFlow's).
                string text = string.Format("<b>{0}</b>   <color=#{1}>{2}</color>{3}",
                    string.IsNullOrEmpty(name) ? "?" : name, UWGuiTheme.AccentHex,
                    UWRunicMagic.DescribeRunes(spell.RuneSequence),
                    onShelf ? "   <i>" + UWText.T("help.spells.in_hollow") + "</i>" : string.Empty);

                if (second != null)
                {
                    if (flow.RuneRow(_icons, text, allInBag && screenUw2 != null))
                        screenUw2.Hud.Runes.Put(runes);
                }
                else if (flow.RuneRow(_icons, text, allInBag && ui != null))
                    ui.Runes.PutOnShelf(runes);

                if (named)
                    flow.Line(UWText.T(note), UWHelpLookEnum.Dim);

                // Where a learned spell came from (DrawLearned).
                if (underLine != null)
                    flow.Line(underLine(spell), UWHelpLookEnum.Dim);

                // Room between the spells, so each stands apart.
                flow.Space(EntrySpacing);
            }
        }

        /// <summary>The second game's record while it is played, else null.</summary>
        private UWPlayerRecordUw2 SecondGame()
        {
            return Scene.Session.PlayerState.Record.FileUw2;
        }

        private static bool HasRunesUw2(UWPlayerRecordUw2 file, List<int> runes)
        {
            foreach (int rune in runes)
            {
                if (!file.HasRune(rune))
                    return false;
            }

            return true;
        }

        private static bool IsOnShelf(IReadOnlyList<int> shelf, List<int> runes)
        {
            if (shelf == null || shelf.Count != runes.Count)
                return false;

            for (int at = 0; at < runes.Count; at++)
            {
                if (shelf[at] != runes[at])
                    return false;
            }

            return true;
        }

        /// <summary>One spell's rune pictures (UWHelpFlowText.RuneIconSize holds their size since 8b.3).</summary>
        private readonly List<Texture2D> _icons = new List<Texture2D>();

        private readonly Texture2D[] _runeIcons = new Texture2D[UWRunicMagic.EmptyRune];

        private readonly Texture2D[] _greyRuneIcons = new Texture2D[UWRunicMagic.EmptyRune];

        /// <summary>A rune's picture (the rune stone object, 0xE8 + rune) in real colours - the
        /// panel's icon textures carry palette indices for a shader IMGUI does not have. Grey:
        /// desaturated and dimmed, for a rune not in the bag.</summary>
        private Texture2D RuneIcon(DataImport data, int rune, bool grey)
        {
            if (data == null || rune < 0 || rune >= _runeIcons.Length)
                return null;

            Texture2D[] cache = grey ? _greyRuneIcons : _runeIcons;

            if (cache[rune] != null)
                return cache[rune];

            UWTexture source = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.OBJECTS,
                UWPlayerFile.FirstRuneObjectId + rune);

            if (source == null)
                return null;

            Color32[] pixels = UWTextureFactory.Colours(source);

            if (grey)
            {
                for (int at = 0; at < pixels.Length; at++)
                {
                    Color32 pixel = pixels[at];
                    byte greyLevel = (byte)((((pixel.r * 30) + (pixel.g * 59) + (pixel.b * 11)) / 100) * 55 / 100);

                    pixels[at] = new Color32(greyLevel, greyLevel, greyLevel, pixel.a);
                }
            }

            Texture2D texture = UWTextureFactory.FromColours(pixels, source.Width, source.Height, FilterMode.Point,
                TextureWrapMode.Clamp, "UWHelpWindow rune " + rune + (grey ? " grey" : string.Empty));

            cache[rune] = texture;

            return texture;
        }
    }
}
