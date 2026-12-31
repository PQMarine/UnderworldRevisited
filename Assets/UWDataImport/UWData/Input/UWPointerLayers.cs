#nullable enable

using System;
using System.Collections.Generic;
using System.Text;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHAT CAN LIE UNDER THE POINTER, TOPMOST FIRST, in the order the windows are drawn over one another. The classic scheme's
    /// own panels are not here: they lie beside each other.
    /// </summary>
    public enum UWPointerLayer
    {
        /// <summary>The cinematic camera's window, a debug tool.</summary>
        CinematicCamera,

        DebugPanel,

        /// <summary>The setup bar and its windows, the effects window among them: an open one takes the whole screen.</summary>
        SetupBar,

        /// <summary>The modern game menu and its layout editor: the whole screen while open.</summary>
        ModernMenu,

        /// <summary>The help, beside the frame, over the picture or in the character panel; the manual read large takes the whole
        /// screen.</summary>
        Help,

        ModernQuestion,

        CombatLog,

        /// <summary>The bag windows, the backpack, the split box and a thing's menu.</summary>
        ModernBags,

        /// <summary>The minimap in the pinned character panel's head.</summary>
        MinimapInHead,

        RunePanel,

        CharacterPanel,

        ActionBar,

        Minimap,

        /// <summary>The original's character page in the modern scheme.</summary>
        InventoryPage,

        /// <summary>The compass, the heading, the active spells, the rune hollow, the flasks and the stats page.</summary>
        HudParts,

        /// <summary>The modern conversation. It covers nothing by itself: it only asks what lies over it.</summary>
        Conversation,

        /// <summary>The Classic Wide frame around its hole.</summary>
        ClassicFrame
    }

    /// <summary>What a layer does with the mouse's buttons.</summary>
    public sealed class UWPointerLayerRow
    {
        public UWPointerLayer Layer { get; }

        /// <summary>A press that begins on it is its own until every button is up, wherever the pointer goes and even when the
        /// window closes with it: neither the hold nor the release reaches what lies beneath.</summary>
        public bool KeepsPress { get; }

        /// <summary>No button reaches the game while the pointer is on it. The parts of the game's own interface leave that to the
        /// one who asks.</summary>
        public bool ShutsGame { get; }

        public UWPointerLayerRow(UWPointerLayer layer, bool keepsPress, bool shutsGame)
        {
            Layer = layer;
            KeepsPress = keepsPress;
            ShutsGame = shutsGame;
        }
    }

    /// <summary>The layers' rows, in the order of UWPointerLayer.</summary>
    public static class UWPointerLayerTable
    {
        private static readonly UWPointerLayerRow[] s_rows =
        {
            Window(UWPointerLayer.CinematicCamera),
            Window(UWPointerLayer.DebugPanel),
            Window(UWPointerLayer.SetupBar),
            Window(UWPointerLayer.ModernMenu),
            Window(UWPointerLayer.Help),
            Part(UWPointerLayer.ModernQuestion),

            // Its title bar is dragged and its corner sized, as a window's; the game's keys and buttons go on beside it.
            new UWPointerLayerRow(UWPointerLayer.CombatLog, true, false),

            // A thing is dragged from one of these onto another or into the world: none keeps the press.
            Part(UWPointerLayer.ModernBags),
            Part(UWPointerLayer.MinimapInHead),
            Part(UWPointerLayer.RunePanel),
            Part(UWPointerLayer.CharacterPanel),
            Part(UWPointerLayer.ActionBar),
            Part(UWPointerLayer.Minimap),
            Part(UWPointerLayer.InventoryPage),
            Part(UWPointerLayer.HudParts),
            Part(UWPointerLayer.Conversation),
            Part(UWPointerLayer.ClassicFrame)
        };

        public static IReadOnlyList<UWPointerLayerRow> Rows => s_rows;

        private static UWPointerLayerRow Window(UWPointerLayer layer)
        {
            return new UWPointerLayerRow(layer, true, true);
        }

        private static UWPointerLayerRow Part(UWPointerLayer layer)
        {
            return new UWPointerLayerRow(layer, false, false);
        }

        /// <summary>The table as text, a row a line: the record the self-check pins.</summary>
        public static string Describe()
        {
            StringBuilder text = new StringBuilder();

            foreach (UWPointerLayerRow row in s_rows)
            {
                text.Append(row.Layer).Append(" | keeps the press ").Append(row.KeepsPress).Append(" | shuts the game ")
                    .Append(row.ShutsGame).Append('\n');
            }

            return text.ToString();
        }
    }

    /// <summary>
    /// THE ONE LIST OF WHAT LIES UNDER THE POINTER, for both games: the topmost window there has the click and the wheel, those
    /// beneath it hear nothing. Every window joins its layer once and is asked whether it covers a point.
    ///
    /// FIXED AS THE FRAME BEGINS (Begin), before any window has acted on the click: a window that closes with it does not hand
    /// it to what comes to light. Another point than the pointer's is looked up as it is asked.
    /// </summary>
    public sealed class UWPointerLayers
    {
        private readonly List<Func<float, float, bool>>[] _covers = new List<Func<float, float, bool>>[UWPointerLayerTable.Rows.Count];

        private bool _isThere;

        private float _x;

        private float _y;

        private bool _wasDown;

        private UWPointerLayer? _kept;

        /// <summary>The topmost layer under the pointer this frame, or the one that keeps the press; null over none.</summary>
        public UWPointerLayer? Top { get; private set; }

        /// <summary>A window joins its layer: covers is asked from now on for points of the screen, x and y in pixels from the bottom
        /// left. Several may join one layer.</summary>
        public void Join(UWPointerLayer layer, Func<float, float, bool> covers)
        {
            (_covers[(int)layer] ??= new List<Func<float, float, bool>>()).Add(covers);
        }

        /// <summary>The frame begins. isThere: there is a free pointer, at x and y; pressed: a button went down this frame; down: one
        /// is held.</summary>
        public void Begin(bool isThere, float x, float y, bool pressed, bool down)
        {
            // The frame of the release is still the keeper's.
            if (!_wasDown)
                _kept = null;

            _isThere = isThere;
            _x = x;
            _y = y;
            Top = _kept ?? (isThere ? Find(x, y) : null);

            if (pressed && _kept == null && Top is UWPointerLayer top && UWPointerLayerTable.Rows[(int)top].KeepsPress)
                _kept = top;

            _wasDown = down;
        }

        /// <summary>The topmost layer at a point; null over none.</summary>
        public UWPointerLayer? At(float x, float y)
        {
            return _isThere && x == _x && y == _y ? Top : Find(x, y);
        }

        /// <summary>The pointer reaches the layer: nothing over it lies there. Whether the layer itself does is its own question.
        /// </summary>
        public bool Reaches(UWPointerLayer layer)
        {
            return IsNotOver(Top, layer);
        }

        /// <summary>Reaches for a point: where a dragged thing is let go, a slot is looked up.</summary>
        public bool Reaches(UWPointerLayer layer, float x, float y)
        {
            return IsNotOver(At(x, y), layer);
        }

        /// <summary>The press under way began on the layer (KeepsPress).</summary>
        public bool KeepsPress(UWPointerLayer layer)
        {
            return _kept == layer;
        }

        /// <summary>No button reaches the game: a window lies under the pointer or keeps the press.</summary>
        public bool ShutsGame => Top is UWPointerLayer top && UWPointerLayerTable.Rows[(int)top].ShutsGame;

        private static bool IsNotOver(UWPointerLayer? top, UWPointerLayer layer)
        {
            return top == null || top.Value >= layer;
        }

        private UWPointerLayer? Find(float x, float y)
        {
            for (int at = 0; at < _covers.Length; at++)
            {
                List<Func<float, float, bool>>? answers = _covers[at];

                if (answers == null)
                    continue;

                foreach (Func<float, float, bool> covers in answers)
                {
                    if (covers(x, y))
                        return (UWPointerLayer)at;
                }
            }

            return null;
        }
    }
}
