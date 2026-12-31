using UnderworldRevisited.Shared;
using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE MODERN SCHEME'S OWN LAYOUT: the parts of the modern UI can be moved and sized in the layout editor
    /// (UWModernLayoutEditor, "Edit layout" in the game menu) - the action bar, the minimap, the heading strip, the
    /// active spells, the messages, the vitality and mana shelf and the bags (the backpack; the bag windows stack from
    /// it, away from the nearer screen edges). Everything is a part: the character panel and the rune panel too. Left
    /// where they are they stay DOCKED at their edges with their handles, sliding out and in; MOVED they are free
    /// windows without a handle that show and hide at once (C, Z, Escape). The right button in the editor docks them
    /// again. The minimap does not go into the character panel's head; placed freely it sits wherever one wants it.
    /// The CONVERSATION as well, through a preview with sample text the editor shows on its Dialog button
    /// (UWModernConversation; its text size stays its own, the - and + in its history).
    ///
    ///   - Each part computes its default place and size and asks Place for where it goes;
    ///     its own SIZE factor (Scale, 50 to 200 % of the UI size) it applies itself, so pictures and
    ///     text are drawn at that size, not stretched.
    ///   - A moved part is kept as an ANCHOR - the nearest corner, edge or the centre of the screen,
    ///     per axis by thirds - and its distance from it in original pixels at the UI size, so the
    ///     layout keeps its sense at another resolution or aspect.
    ///   - Kept in the settings (UWUserSettings.ModernLayout), for every game alike.
    ///   - Each part reports where it was drawn (Report), for the editor's frames and its snapping.
    ///
    /// The rules themselves - the anchors, Place, Move, the text in the settings - are engine-free in
    /// UWHudLayout, reusable for UW2 or another engine; here are the screen, the UI size, the settings and where the
    /// parts were drawn.
    /// </summary>
    public sealed class UWModernLayout
    {
        private readonly UWModernUi _modern;

        private readonly UWUserSettings _settings;

        public UWModernLayout(UWModernUi modern, UWUserSettings settings)
        {
            _modern = modern;
            _settings = settings;
        }

        /// <summary>Messages the modern message box shows: the original's five, or the layout editor's
        /// Lines (UWUserSettings.ModernMessageLines; GitHub issue 4), as few as the scroll's
        /// fewest and as many as the list keeps.</summary>
        public int MessageLines => Mathf.Clamp(
            _settings.ModernMessageLines > 0 ? _settings.ModernMessageLines : UWMessageLog.DefaultModernShownCount,
            UWModernScroll.MinLines, UWMessageLog.HistoryCount);

        /// <summary>
        /// THE INTERFACE PRESETS (under "Edit layout" in the game menu): Modern -
        /// the modern interface at its default places; Custom - the own layout of the layout editor,
        /// kept while another preset is chosen; Classic+ - the original's pieces freed as elements;
        /// Classic - the classic frame brought to the whole screen.
        /// </summary>
        public enum PresetEnum
        {
            Modern = 0,
            Custom = 1,
            ClassicPlus = 2,
            Classic = 3
        }

        public PresetEnum Preset
        {
            get
            {
                int presetNumber = _settings.InterfacePreset;

                return presetNumber >= 0 && presetNumber <= (int)PresetEnum.Classic ? (PresetEnum)presetNumber : PresetEnum.Modern;
            }
        }

        /// <summary>Chooses a preset; the parts take their places from it at once.</summary>
        public void ChoosePreset(PresetEnum preset)
        {
            _settings.InterfacePreset = (int)preset;
            _settings.Save();
            _layout = null;
        }

        /// <summary>The own layout read anew from the settings (after the layout editor put a snapshot
        /// back or started from a preset).</summary>
        public void Reload()
        {
            _layout = null;
        }

        /// <summary>The own layout is in force: only then are places read from and written to it.</summary>
        public bool IsCustom => Preset == PresetEnum.Custom;

        /// <summary>CLASSIC WIDE (UWModernClassicFrame): the classic frame over the whole screen, the
        /// pieces at its places, the modern parts away.</summary>
        public bool IsClassic => Preset == PresetEnum.Classic;

        /// <summary>Classic+ and Classic Wide bring the original's pieces by themselves.</summary>
        private bool IsClassicKind => Preset == PresetEnum.ClassicPlus || Preset == PresetEnum.Classic;

        /// <summary>The minimap hidden - a choice of the own layout only; Classic Wide has none.</summary>
        public bool IsMinimapHidden => IsClassic || Preset == PresetEnum.ClassicPlus || (IsCustom && _settings.MinimapHidden);

        /// <summary>The action bar hidden - a choice of the own layout only;
        /// Classic Wide has none.</summary>
        public bool IsActionBarHidden => IsClassic || Preset == PresetEnum.ClassicPlus || (IsCustom && _settings.ActionBarHidden);

        /// <summary>The original's compass shown (UWModernCompass) - switched on in the layout editor
        /// for the own layout; Classic+ will bring it by itself.</summary>
        public bool IsCompassShown => (IsCustom && _settings.ModernCompass) || IsClassicKind;

        /// <summary>The compass on its stone disc with the movement arrows on the pedestal's front
        /// instead of the free cross (UWModernCompass) - the own layout's
        /// choice, Classic+ brings it.</summary>
        public bool IsCompassDisc => (IsCustom && _settings.ModernCompassDisc) || Preset == PresetEnum.ClassicPlus;

        /// <summary>The original's message scroll in the messages' place (UWModernScroll) - as the
        /// compass: the own layout's choice, Classic+ will bring it.</summary>
        public bool IsScrollShown => (IsCustom && _settings.ModernScroll) || IsClassicKind;

        /// <summary>The power gem on a stand of its own instead of between the flasks (UWModernHud;
        /// the original's gem stands alone) - as the compass: the own layout's
        /// choice, Classic+ will bring it.</summary>
        public bool IsGemApart => IsGemOfTheCompass
            ? (IsCustom && _settings.ModernGemApart) || (IsFlasksApart && !IsCompassShown)
            : (IsCustom && (_settings.ModernGemApart || _settings.ModernFlasksApart)) || IsClassicKind;

        /// <summary>
        /// THE GAME'S GEM BELONGS IN ITS COMPASS (the second game: the power gem is in the compass, not on a pedestal): no
        /// stand of its own; it lies in the compass while the compass shows, else between the flasks. Alone, without a
        /// stand, where the own layout frees it (ModernGemApart) and where the flasks stand apart and no compass shows.
        /// Classic Modular keeps it in the compass.
        /// </summary>
        public bool IsGemOfTheCompass => _modern.Data != null
            && UWCompassGeometry.Of(_modern.Data.GameData.Textures).HasGem;

        /// <summary>The two flasks freed, each an element of its own, and no shelf (UWModernHud) - the gem then stands
        /// apart as well, the shelf having nothing left on it. The own layout's choice, Classic+ brings it.</summary>
        public bool IsFlasksApart => (IsCustom && _settings.ModernFlasksApart) || IsClassicKind;

        /// <summary>
        /// THE POWER GEM IN THE COMPASS (UW2 plan stage U6 step 1): the second game's frame has the gem in the compass's
        /// middle (UWCompassGeometry.HasGem), so while that game's compass shows and the gem is not apart, the compass
        /// element draws it and the vitals leave it out. Never on the first game.
        /// </summary>
        public bool IsGemInCompass => IsCompassShown && IsGemOfTheCompass && !IsGemApart;

        /// <summary>The stone shelf deco panel shown (UWModernHud) - the own
        /// layout's choice, Classic Modular brings it.</summary>
        public bool IsStoneShelfShown => (IsCustom && _settings.ModernStoneShelf) || Preset == PresetEnum.ClassicPlus;

        /// <summary>The active spells in the frame's hollow instead of a row (the second game's left hollow, UW2 plan stage U6
        /// step 2c) - the own layout's choice, Classic Modular brings it; only where the game has it.</summary>
        public bool IsSpellHollowShown => ((IsCustom && _settings.ModernSpellHollow) || Preset == PresetEnum.ClassicPlus) && HasSpellHollow;

        /// <summary>The running game's frame has the hollow (IUWModernArt.HasSpellHollow).</summary>
        public bool HasSpellHollow => _modern.Session != null && _modern.Session.Art.HasSpellHollow;

        /// <summary>The hollow with the prepared runes as an element (UWModernHud) - the own layout's
        /// choice, Classic+ brings it.</summary>
        public bool IsRuneHollowShown => (IsCustom && _settings.ModernRuneHollow) || IsClassicKind;

        /// <summary>The original's rune tablet as an always visible element in the rune panel's place
        /// (UWModernRunePanel) - the own layout's choice, Classic+ brings it.</summary>
        public bool IsRuneTabletShown => (IsCustom && _settings.ModernRuneTablet) || Preset == PresetEnum.ClassicPlus
            || (IsClassic && _modern.ClassicArea.Page == UWModernClassicArea.PageEnum.Runes);

        /// <summary>The original's stats panel as an always visible element (UWModernStatsPage) - the own
        /// layout's choice, Classic+ brings it.</summary>
        public bool IsStatsPanelShown => (IsCustom && _settings.ModernStatsPanel) || Preset == PresetEnum.ClassicPlus
            || (IsClassic && _modern.ClassicArea.Page == UWModernClassicArea.PageEnum.Stats);

        /// <summary>The original's character panel with its inventory as an always visible element
        /// (UWModernInventoryPage) - the own layout's choice, Classic+ brings it.</summary>
        public bool IsCharacterPageShown => (IsCustom && _settings.ModernCharacterPage) || IsClassicKind;

        /// <summary>The conversation in the original's look (UWModernConversation) - the own layout's
        /// choice, Classic+ brings it.</summary>
        public bool IsConversationOriginal => (IsCustom && _settings.ModernConversationOriginal) || IsClassicKind;

        public enum ElementEnum
        {
            ActionBar,
            Minimap,
            Heading,
            Spells,
            Messages,
            Vitals,
            Bags,
            CharacterPanel,
            RunePanel,
            Conversation,
            Compass,
            PowerGem,
            StoneShelf,
            /// <summary>The movement arrows as an element of their own. Unused: the compass's disc carries them. The
            /// index stays so stored layouts keep theirs.</summary>
            MoveArrows,
            HealthFlask,
            ManaFlask,
            RuneHollow,
            RuneTablet,
            StatsPanel,
            CharacterPage
        }

        public const int ElementCount = 20;

        /// <summary>The parts' names in the text table, by ElementEnum. Shown only - no name is stored or looked up.</summary>
        public static readonly string[] NameIds =
        {
            "editor.part.action_bar", "editor.part.minimap", "editor.part.heading", "editor.part.active_spells", "editor.part.messages",
            "editor.part.vitals", "editor.part.bags", "editor.part.character_panel", "editor.part.rune_panel", "editor.part.conversation",
            "editor.part.compass", "editor.part.power_gem", "editor.part.stone_shelf", "editor.part.movement_arrows",
            "editor.part.vitality_flask", "editor.part.mana_flask", "editor.part.rune_hollow", "editor.part.rune_tablet",
            "editor.part.stats_panel", "editor.part.character_page"
        };

        /// <summary>A part's name in the language in force.</summary>
        public static string Name(int element)
        {
            return UWText.T(NameIds[element]);
        }

        /// <summary>A panel left at its edge: it slides out and in on its handle.</summary>
        public bool IsDocked(ElementEnum element)
        {
            return (element == ElementEnum.CharacterPanel || element == ElementEnum.RunePanel) && !IsPlaced(element);
        }

        /// <summary>The stone shelf's width as set, in its own pixels.</summary>
        public int StoneShelfWidth => _modern.ClassicPlus.IsActive ? _modern.ClassicPlus.StoneShelfWidth
            : _settings.ModernStoneShelfWidth > 0 ? _settings.ModernStoneShelfWidth : UWModernStoneShelf.StoneShelfDefaultWidth;

        /// <summary>The widest stone shelf: the whole screen at its size, so the shelf can be pulled across the whole screen.</summary>
        public int StoneShelfMaxWidth => Mathf.Max(UWDataImport.Presentation.UWHudArt.StoneShelfMinWidth,
            Mathf.CeilToInt(Screen.width / Mathf.Max(0.01f, _modern.PixelScale * Scale(ElementEnum.StoneShelf) * UWModernHudArt.PixelAspectX)));

        public const int MinPercent = UWHudLayout.MinPercent;

        public const int MaxPercent = UWHudLayout.MaxPercent;

        public const int PercentStep = UWLayoutEditRules.PercentStep;

        private UWHudLayout _layout;

        /// <summary>The settings' layout this one was read from (UWUserSettings.LayoutStamp).</summary>
        private int _layoutStamp;

        private readonly Rect[] _rects = new Rect[ElementCount];

        // As long as the elements, each 'long ago', so an added element cannot run past them and take the layout editor down.
        private readonly int[] _rectFrames = LongAgo();

        private static int[] LongAgo()
        {
            int[] frames = new int[ElementCount];

            for (int at = 0; at < frames.Length; at++)
                frames[at] = -10;

            return frames;
        }

        /// <summary>The layout editor is open (the game menu's Layout page).</summary>
        public bool IsEditing => _modern.Menu != null && _modern.Menu.Page == UWModernGameMenu.PageEnum.Layout;

        public int Percent(ElementEnum element)
        {
            return Layout().Get((int)element).Percent;
        }

        /// <summary>The part's own size factor, on top of the UI size - in Classic Wide the frame's
        /// row size for every part, so they lie on it pixel for pixel.</summary>
        public float Scale(ElementEnum element)
        {
            if (IsClassic)
                return _modern.ClassicArea.RowScale / Mathf.Max(0.01f, _modern.PixelScale);

            return Percent(element) / 100f;
        }

        public bool IsPlaced(ElementEnum element)
        {
            return Layout().Get((int)element).Placed;
        }

        /// <summary>Where the part goes: its default rect (screen pixels from the bottom left, already
        /// at its own size) unless it was moved; kept on the screen.</summary>
        public Rect Place(ElementEnum element, Rect defaultRect)
        {
            // Classic Wide: the frame's places.
            if (IsClassic && _modern.ClassicArea.TryGetPlace(element, defaultRect, out Rect frame))
                return frame;

            if (!IsPlaced(element))
                return defaultRect;

            return Layout().Place((int)element, defaultRect.ToUW(), Screen.width, Screen.height, _modern.PixelScale).ToUnity();
        }

        /// <summary>Where the part was drawn this frame.</summary>
        public void Report(ElementEnum element, Rect rect)
        {
            _rects[(int)element] = rect;
            _rectFrames[(int)element] = Time.frameCount;
        }

        /// <summary>Where the part was drawn last - false when it did not show in the last frames.</summary>
        public bool TryGetRect(ElementEnum element, out Rect rect)
        {
            rect = _rects[(int)element];

            return Time.frameCount - _rectFrames[(int)element] <= 2 && rect.width > 0f;
        }

        /// <summary>The part moved to this rect: its anchor by thirds, its distance from it.</summary>
        public void Move(ElementEnum element, Rect rect, bool save = true)
        {
            Layout().Move((int)element, rect.ToUW(), Screen.width, Screen.height, _modern.PixelScale);

            if (save)
                SaveCustomLayout();
        }

        /// <summary>A docked panel's handle moved along its edge (the layout editor, the panel collapsed):
        /// it stays docked at that height (UWHudLayout.MoveDock).</summary>
        public void MoveDock(ElementEnum element, Rect handle, bool save = true)
        {
            Layout().MoveDock((int)element, handle.ToUW(), Screen.height, _modern.PixelScale);

            if (save)
                SaveCustomLayout();
        }

        /// <summary>Whether a docked panel's handle was moved along its edge (only the own layout keeps it).</summary>
        public bool IsDockMoved(ElementEnum element)
        {
            return Layout().Get((int)element).Docked;
        }

        /// <summary>The bottom of a docked panel's moved handle, kept between minY and maxY; false while
        /// it sits at its default height.</summary>
        public bool TryGetDockBottom(ElementEnum element, float handleHeight, float minY, float maxY, out float bottom)
        {
            return Layout().TryPlaceDock((int)element, handleHeight, Screen.height, _modern.PixelScale, minY, maxY, out bottom);
        }

        /// <summary>A new size: the part stays at its anchor point (where it was drawn when it had
        /// none yet) and grows away from it.</summary>
        public void SetPercent(ElementEnum element, int percent, Rect current, bool save = true)
        {
            Layout().SetPercent((int)element, percent, current.ToUW(), Screen.width, Screen.height, _modern.PixelScale);

            if (save)
                SaveCustomLayout();
        }

        /// <summary>Writes the layout - after a drag, which moves without writing every frame.</summary>
        public void Save()
        {
            SaveCustomLayout();
        }

        public void Reset(ElementEnum element)
        {
            Layout().Reset((int)element);
            SaveCustomLayout();
        }

        public void ResetAll()
        {
            Layout().ResetAll();
            SaveCustomLayout();
        }

        // ------------------------------------------------- Kept in the settings

        private UWHudLayout Layout()
        {
            // The settings' layout was replaced under this one (another game's, the defaults).
            if (_layoutStamp != _settings.LayoutStamp)
            {
                _layoutStamp = _settings.LayoutStamp;
                _layout = null;
            }

            // Custom its own places, Classic Modular its fixed ones, the others the default places.
            return _layout ??= UWHudLayout.Parse(IsCustom ? _settings.ModernLayout
                : _modern.ClassicPlus.IsActive ? _modern.ClassicPlus.Layout : null, ElementCount);
        }

        private void SaveCustomLayout()
        {
            if (!IsCustom)
                return;

            _settings.ModernLayout = Layout().ToString();
            _settings.Save();
        }
    }

    /// <summary>Unity's Rect and the data layer's UWRect (both from the bottom left on the screen).</summary>
    public static class UWRectConversion
    {
        public static UWRect ToUW(this Rect rect)
        {
            return new UWRect(rect.x, rect.y, rect.width, rect.height);
        }

        public static Rect ToUnity(this UWRect rect)
        {
            return new Rect(rect.X, rect.Y, rect.Width, rect.Height);
        }
    }
}
