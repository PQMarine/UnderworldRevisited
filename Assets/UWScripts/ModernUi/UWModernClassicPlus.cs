using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.ModernUi
{
    /// <summary>
    /// THE CLASSIC MODULAR PRESET (the enum keeps its old name ClassicPlus): the original's pieces
    /// freed as elements over the whole screen. Its layout was laid out in the layout editor and
    /// is the preset:
    ///
    ///   - the stone shelf along the bottom from the left edge to the stats panel in the bottom right
    ///     corner, the message scroll (80 %, five lines) on it at the left, the active spells, the
    ///     compass on its disc and the power gem in the middle, the rune hollow and the flasks at the
    ///     right;
    ///   - the rune tablet at the left edge and the character page at the right edge, both a little
    ///     above the middle; the heading strip at the top in the middle;
    ///   - the compass and the rune hollow with their outlines, no generated backs; the conversation
    ///     in the original's look at its default place, at the top in the middle.
    ///
    /// Kept as the own layout's text (UWHudLayout), so it keeps its sense at another resolution or
    /// aspect like the own layout does. The shelf is the one part that adapts beyond that: as wide as
    /// the screen leaves beside the stats panel (493 on a 16:9 screen).
    /// </summary>
    public sealed class UWModernClassicPlus
    {
        private readonly UWModernUi _modern;

        private readonly UWUserSettings _settings;

        public UWModernClassicPlus(UWModernUi modern, UWUserSettings settings)
        {
            _modern = modern;
            _settings = settings;
        }

        public bool IsActive => _modern.Layout.Preset == UWModernLayout.PresetEnum.ClassicPlus;

        /// <summary>The places, as the own layout keeps them (UWUserSettings.ModernLayout); the preset
        /// table holds them (UWLayoutPresets), the editor's start copies them. The running game's.</summary>
        public string Layout => UWLayoutPresets.ClassicModularLayoutOf(Game);

        /// <summary>The running game (the first without data).</summary>
        public UWGame Game => _modern.Data != null && _modern.Data.GameData.Textures != null ? _modern.Data.GameData.Textures.Game : UWGame.Uw1;

        /// <summary>The stats page's width, which the shelf leaves beside it: the game's PANELS.GR page.</summary>
        public int PageWidth => UWStatsPageGeometry.Of(_modern.Data != null ? _modern.Data.GameData.Textures : null).PageWidth;

        /// <summary>Lines of text the message scroll holds.</summary>
        public const int ScrollLines = UWLayoutPresets.ClassicModularScrollLines;

        /// <summary>The columns the message scroll is wider than the game's original: the running game's (the second
        /// game's narrowed, as the user laid it out).</summary>
        public int ScrollWidth => UWLayoutPresets.ClassicModularScrollWidthOf(Game);

        /// <summary>The stone shelf's width in its own pixels: the screen beside the stats panel.</summary>
        public int StoneShelfWidth => Mathf.Max(UWHudArt.StoneShelfMinWidth, _modern.Layout.StoneShelfMaxWidth - PageWidth);

        /// <summary>The compass disc's outline: on in Classic Modular, else the own layout's choice.</summary>
        public bool CompassOutline => IsActive || _settings.ModernCompassOutline;

        /// <summary>The rune hollow's outline: on in Classic Modular, off in Classic Wide (the frame is
        /// round it there; an outline would show a black rim the original has not), else
        /// the own layout's choice.</summary>
        public bool RuneHollowOutline => IsActive || (!_modern.Layout.IsClassic && _settings.ModernRuneHollowOutline);

        /// <summary>The conversation's outline: on in Classic Modular, else the own layout's choice.</summary>
        public bool ConversationOutline => IsActive || !_settings.ModernConversationNoOutline;
    }
}
