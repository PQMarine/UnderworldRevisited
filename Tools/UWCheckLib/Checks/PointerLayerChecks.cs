using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE WINDOWS UNDER THE POINTER (UWPointerLayers): the topmost one there has the click and the wheel, a press begun on a
    /// window stays its own until the buttons are up, and the list's order is the drawing order of the canvases (UWUiSorting).
    /// The table is pinned (Pins/pointer-layers.txt). Data-free.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>The canvas each layer is drawn on, topmost first: UWUiSorting's names. The flasks and the stats page are on the
        /// HUD's.</summary>
        private static readonly (UWPointerLayer Layer, string Canvas)[] s_pointerCanvases =
        {
            (UWPointerLayer.CinematicCamera, "CinematicCamera"),
            (UWPointerLayer.DebugPanel, "DebugPanel"),
            (UWPointerLayer.SetupBar, "KitWindows"),
            (UWPointerLayer.ModernMenu, "ModernGameMenu"),
            (UWPointerLayer.Help, "HelpWindow"),
            (UWPointerLayer.ModernQuestion, "ModernQuestion"),
            (UWPointerLayer.CombatLog, "ModernCombatLog"),
            (UWPointerLayer.ModernBags, "ModernBags"),
            (UWPointerLayer.MinimapInHead, "ModernMinimapInHead"),
            (UWPointerLayer.RunePanel, "ModernRunePanel"),
            (UWPointerLayer.CharacterPanel, "ModernCharacterPanel"),
            (UWPointerLayer.ActionBar, "ModernActionBar"),
            (UWPointerLayer.Minimap, "ModernMinimap"),
            (UWPointerLayer.InventoryPage, "ModernInventoryPage"),
            (UWPointerLayer.HudParts, "ModernHud"),
            (UWPointerLayer.Conversation, "ModernConversation"),
            (UWPointerLayer.ClassicFrame, "ClassicWideFrame")
        };

        private static string Under(UWPointerLayer? layer)
        {
            return layer.HasValue ? layer.Value.ToString() : "-";
        }

        private static void CheckPointerLayers(CheckContext context)
        {
            Check.Group("Windows under the pointer (UWPointerLayers)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);
            int rowNumber = 0;

            foreach (string line in UWPointerLayerTable.Describe().Split('\n'))
            {
                if (line.Length > 0)
                    now[string.Format("{0:00}", rowNumber++)] = line;
            }

            ComparePins(context, "pointer-layers.txt", "pointer layers", now, key => "rows");
            Check.Int("every layer has a row", UWPointerLayerTable.Rows.Count, System.Enum.GetValues(typeof(UWPointerLayer)).Length);

            for (int at = 0; at < UWPointerLayerTable.Rows.Count; at++)
            {
                if ((int)UWPointerLayerTable.Rows[at].Layer != at)
                    Check.Fail("the rows in the layers' order: " + UWPointerLayerTable.Rows[at].Layer, "row " + at);
            }

            CheckPointerDrawingOrder();

            // ------------------------------------------------- The topmost has it

            // The bags from 0 to 10, the bar from 5 to 20, the log from 8 to 12.
            bool isLogOpen = true;
            UWPointerLayers layers = new UWPointerLayers();

            layers.Join(UWPointerLayer.ActionBar, (x, y) => x >= 5f && x < 20f);
            layers.Join(UWPointerLayer.ModernBags, (x, y) => x >= 0f && x < 10f);
            layers.Join(UWPointerLayer.CombatLog, (x, y) => isLogOpen && x >= 8f && x < 12f);

            layers.Begin(true, 6f, 0f, false, false);
            Check.Str("a bag over the bar: the bag", Under(layers.Top), "ModernBags");
            Check.Bool("a bag over the bar: the bar hears nothing", layers.Reaches(UWPointerLayer.ActionBar), false);
            Check.Bool("a bag over the bar: the bag hears it", layers.Reaches(UWPointerLayer.ModernBags), true);
            Check.Bool("a bag over the bar: what would lie over the bag is free too", layers.Reaches(UWPointerLayer.Help), true);
            Check.Bool("a bag over the bar: a part of the interface leaves the game's buttons", layers.ShutsGame, false);
            Check.Str("another point: the bar alone", Under(layers.At(15f, 0f)), "ActionBar");
            Check.Str("another point: the log over the bag", Under(layers.At(9f, 0f)), "CombatLog");
            Check.Str("another point: the world", Under(layers.At(30f, 0f)), "-");
            Check.Bool("a thing let go on the log: not for the bags", layers.Reaches(UWPointerLayer.ModernBags, 9f, 0f), false);

            layers.Begin(true, 30f, 0f, false, false);
            Check.Bool("the world: everything is reached", layers.Reaches(UWPointerLayer.ClassicFrame), true);

            layers.Begin(false, 6f, 0f, false, false);
            Check.Str("no free pointer: nothing under it", Under(layers.Top), "-");
            Check.Str("no free pointer: a point is still looked up", Under(layers.At(6f, 0f)), "ModernBags");

            // ------------------------------------------------- Fixed for the frame

            layers.Begin(true, 9f, 0f, false, false);
            isLogOpen = false;
            Check.Str("the log closed with the click: it is still the log's this frame", Under(layers.At(9f, 0f)), "CombatLog");
            layers.Begin(true, 9f, 0f, false, false);
            Check.Str("the next frame: the bag beneath", Under(layers.Top), "ModernBags");

            // ------------------------------------------------- The press kept

            bool isPanelOpen = true;

            layers.Join(UWPointerLayer.DebugPanel, (x, y) => isPanelOpen && x >= 100f);

            layers.Begin(true, 110f, 0f, true, true);
            Check.Bool("a press on the debug panel shuts the game", layers.ShutsGame, true);
            isPanelOpen = false;
            layers.Begin(true, 6f, 0f, false, true);
            Check.Str("dragged off it and closed: the press is still its own", Under(layers.Top), "DebugPanel");
            Check.Bool("dragged off it: it keeps the press", layers.KeepsPress(UWPointerLayer.DebugPanel), true);
            layers.Begin(true, 6f, 0f, false, false);
            Check.Str("the release as well", Under(layers.Top), "DebugPanel");
            layers.Begin(true, 6f, 0f, false, false);
            Check.Str("the frame after: the bag", Under(layers.Top), "ModernBags");

            isPanelOpen = true;
            layers.Begin(true, 6f, 0f, true, true);
            layers.Begin(true, 15f, 0f, false, true);
            Check.Str("a drag from a bag to the bar: the bar is under it", Under(layers.Top), "ActionBar");
            layers.Begin(true, 110f, 0f, false, true);
            Check.Bool("the drag passes over the debug panel: the panel does not keep it", layers.KeepsPress(UWPointerLayer.DebugPanel), false);
            layers.Begin(true, 15f, 0f, false, false);
            Check.Str("the drag let go on the bar", Under(layers.Top), "ActionBar");

            layers.Begin(true, 110f, 0f, true, false);
            layers.Begin(true, 6f, 0f, true, true);
            Check.Str("down and up within a frame, then a press on a bag: the bag's", Under(layers.Top), "ModernBags");
        }

        /// <summary>The layers' order is the drawing order: each lies on a canvas under the one before it.</summary>
        private static void CheckPointerDrawingOrder()
        {
            string root = CheckContext.ProjectRoot;
            string scripts = root != null ? Path.Combine(root, "Assets", "UWScripts") : null;

            if (scripts == null || !Directory.Exists(scripts))
            {
                Check.Pass("the drawing order", "no source tree here, nothing to check");

                return;
            }

            string path = Path.Combine(scripts, "Shared", "UWUiSorting.cs");

            if (!File.Exists(path))
            {
                Check.Fail("the drawing order", "UWUiSorting.cs is not in Assets/UWScripts/Shared");

                return;
            }

            Dictionary<string, int> orders = new Dictionary<string, int>();

            foreach (Match order in Regex.Matches(File.ReadAllText(path), @"public const int (\w+) = (\d+);"))
                orders[order.Groups[1].Value] = int.Parse(order.Groups[2].Value);

            Check.Int("every layer has a canvas", s_pointerCanvases.Length, UWPointerLayerTable.Rows.Count);

            for (int at = 0; at < s_pointerCanvases.Length; at++)
            {
                (UWPointerLayer layer, string canvas) = s_pointerCanvases[at];

                if ((int)layer != at || !orders.TryGetValue(canvas, out int order))
                    Check.Fail("the canvas of " + layer, canvas);
                else if (at > 0)
                    Check.Bool("drawn over " + layer + ": " + s_pointerCanvases[at - 1].Layer, orders[s_pointerCanvases[at - 1].Canvas] > order, true);
            }
        }
    }
}
