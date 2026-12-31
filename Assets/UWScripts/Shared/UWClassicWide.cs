using System.Collections.Generic;
using UnityEngine;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Shared
{
    /// <summary>
    /// THE CLASSIC SCHEME WIDE (the classic scheme always at 4:3, the checkbox
    /// for widescreen): the classic frame (UWGameUI._gameFrame, 320 x 200 in its own units) widened
    /// to the window's width by the cuts of Classic Wide (UWHudArt.BuildClassicWideFrame,
    /// ClassicWideShiftX) - the frame picture grown, its hole wider, every part on it moved with its
    /// band, the message box longer.
    ///
    ///   - EXTRA, the columns put in, follows the window (the frame's height fills it, a column 5/6
    ///     of a row, the classic scheme's 4:3); it is 0 while the setting is off, in the modern
    ///     scheme, while the conversation frame (CONV.BYT) or the big map show, and while the help
    ///     window squeezes the frame - those keep the original's 320.
    ///   - THE PARTS: the frame's direct children are moved once a frame, just before the canvases
    ///     are drawn, by their own place's band (x of their anchored position, the row from its y);
    ///     a part placed anew afterwards keeps its new place as its original one. The view's contents (the
    ///     weapon, the window picture) move with the hole's middle (InHole), the message box grows
    ///     (Widened).
    ///   - The rest reads Extra: the frame's width (UWUiFit.FrameWidth, UWGameUI), the camera's area,
    ///     the original's point of a click (OriginalX).
    ///   - THE GAME'S CUTS: the frame attached says whose (UWClassicWideGeometry; the
    ///     second game's classic screen is UWGameScreenUw2) - the parts move by that game's bands. A part whose
    ///     place belongs to another band than its own top-left pixel (the second game's active spells reach above their
    ///     hollow) moves as the place named (PlacedAs).
    /// </summary>
    public static class UWClassicWide
    {
        /// <summary>The columns the classic frame is wider than 320, this frame.</summary>
        public static int Extra { get; private set; }

        public static int Left => Extra / 2;

        private static RectTransform s_frame;

        private static readonly HashSet<RectTransform> s_inHole = new HashSet<RectTransform>();

        private static readonly HashSet<RectTransform> s_widened = new HashSet<RectTransform>();

        /// <summary>Nodes anchored to the frame's corners whose place lies in the original's frame (the
        /// panel's pivot, UWHudPanel; the container window, UWHudInventory): they keep the original's
        /// size, moved by the band of the place named; their own offsets at registration.</summary>
        private struct FrameNode
        {
            public Vector2Int Place;
            public float BaseMin;
            public float BaseMax;
        }

        private static readonly Dictionary<RectTransform, FrameNode> s_frameSized = new Dictionary<RectTransform, FrameNode>();

        private struct Placed
        {
            public Vector2 Set;
            public Vector2 Shift;
            public float Width;
            public float BaseWidth;
        }

        private static readonly Dictionary<RectTransform, Placed> s_placed = new Dictionary<RectTransform, Placed>();

        private static bool s_hooked;

        /// <summary>The attached frame's game's cuts (the first game's unless given).</summary>
        private static UWClassicWideGeometry s_geometry = UWClassicWideGeometry.Uw1;

        /// <summary>Parts that move as another place of the original than their own (PlacedAs).</summary>
        private static readonly Dictionary<RectTransform, Vector2Int> s_placedAs = new Dictionary<RectTransform, Vector2Int>();

        /// <summary>The frame whose parts are moved, and its game's cuts (the first game's unless given).</summary>
        public static void Attach(RectTransform frame, UWClassicWideGeometry geometry = null)
        {
            s_frame = frame;
            s_geometry = geometry ?? UWClassicWideGeometry.Uw1;

            if (!s_hooked)
            {
                Canvas.willRenderCanvases += Apply;
                s_hooked = true;
            }
        }

        /// <summary>A part in the view's hole: it moves with the hole's middle.</summary>
        public static void InHole(RectTransform rect)
        {
            if (rect != null)
                s_inHole.Add(rect);
        }

        /// <summary>A part that moves as the original's place x/row, not as its own top-left pixel.</summary>
        public static void PlacedAs(RectTransform rect, int x, int row)
        {
            if (rect != null)
                s_placedAs[rect] = new Vector2Int(x, row);
        }

        /// <summary>A part as wide as the frame's middle: it grows by Extra.</summary>
        public static void Widened(RectTransform rect)
        {
            if (rect != null)
                s_widened.Add(rect);
        }

        /// <summary>A node anchored to the frame's corners (its offsets as they are now, the original's)
        /// whose place lies in the original's frame: it keeps its size, moved as the original place
        /// x/row.</summary>
        public static void FrameSized(RectTransform rect, int x, int row)
        {
            if (rect != null)
                s_frameSized[rect] = new FrameNode { Place = new Vector2Int(x, row), BaseMin = rect.offsetMin.x, BaseMax = rect.offsetMax.x };
        }

        /// <summary>Puts every part moved so far back at its original place and forgets it - before a
        /// part goes under another node (the panel's pivot, UWHudPanel), which then moves it, and
        /// before its place is read as the original's.</summary>
        public static void ReleaseAll()
        {
            foreach (KeyValuePair<RectTransform, Placed> entry in s_placed)
            {
                RectTransform rect = entry.Key;

                if (rect == null)
                    continue;

                if (rect.anchoredPosition == entry.Value.Set)
                    rect.anchoredPosition = entry.Value.Set - entry.Value.Shift;

                if (Mathf.Approximately(rect.sizeDelta.x, entry.Value.Width))
                    rect.sizeDelta = new Vector2(entry.Value.BaseWidth, rect.sizeDelta.y);
            }

            s_placed.Clear();

            // The frame-sized nodes too: their own offsets again (a node going under another keeps
            // its rect relative to a frame-filling parent).
            foreach (KeyValuePair<RectTransform, FrameNode> entry in s_frameSized)
            {
                RectTransform rect = entry.Key;

                if (rect == null || rect.parent != s_frame)
                    continue;

                rect.offsetMin = new Vector2(entry.Value.BaseMin, rect.offsetMin.y);
                rect.offsetMax = new Vector2(entry.Value.BaseMax, rect.offsetMax.y);
            }
        }

        /// <summary>
        /// Once a frame from UWGameUI, before anything reads it. WITH THE HELP WINDOW ("the UI only needs to
        /// close up as far as needed") the frame keeps as many
        /// columns as leave the help its full width beside it (UWHelpLayout.MaxWidthPerHeight) - set
        /// at once when the help opens and kept until it has closed, so the frame is built once and
        /// only slides; on a window too narrow for that the original's 320.
        /// </summary>
        public static void Update(bool widens)
        {
            if (!widens || Screen.height <= 0)
            {
                Extra = 0;
                return;
            }

            float canvasWidth = Screen.width / (Screen.height / UWUiFit.FrameHeight);
            int full = ColumnsFor(canvasWidth);

            if (UWHelpLayout.IsOpen || UWHelpLayout.Blend > 0f)
                full = Mathf.Min(full, ColumnsFor(canvasWidth - (UWHelpLayout.MaxWidthPerHeight * UWUiFit.FrameHeight)));

            Extra = full;
        }

        /// <summary>The columns beyond 320 a frame of this width (canvas units) has at 4:3.</summary>
        private static int ColumnsFor(float width)
        {
            return Mathf.Max(0, Mathf.FloorToInt(width / UWClassicScreen.VgaPixelAspectCorrection) - (int)UWUiFit.FrameWidthUnits);
        }

        /// <summary>The cuts of the game in force (the first game's until a game sets its own).</summary>
        public static UWClassicWideGeometry Geometry => s_geometry;

        /// <summary>
        /// An original column from a column of the widened frame at a row from the top: -1 in the
        /// columns put in (they belong to no area of the original's click table). The rule is
        /// UWClassicGeometry.OriginalColumn's, with this frame's Extra;
        /// by the attached frame's game's cuts
        /// (UWClassicWideGeometry.OriginalColumn).
        /// </summary>
        public static int OriginalX(int x, int row)
        {
            return s_geometry.OriginalColumn(x, row, Extra);
        }

        /// <summary>Moves the frame's parts by their bands, the hole's by its middle, and widens the
        /// message box.</summary>
        private static void Apply()
        {
            if (s_frame == null)
                return;

            int extra = Extra;

            for (int at = 0; at < s_frame.childCount; at++)
            {
                RectTransform rect = s_frame.GetChild(at) as RectTransform;

                if (rect == null)
                    continue;

                // Stretched over the frame: the frame picture and the background follow its size, a
                // frame-sized node keeps the original's width at its moved place.
                if (rect.anchorMin != rect.anchorMax)
                {
                    if (s_frameSized.TryGetValue(rect, out FrameNode node))
                    {
                        float move = extra > 0 ? s_geometry.ShiftX(node.Place.x, node.Place.y, extra) : 0f;
                        Vector2 min = new Vector2(node.BaseMin + move, rect.offsetMin.y);
                        Vector2 max = new Vector2(node.BaseMax + move - extra, rect.offsetMax.y);

                        if (rect.offsetMin != min)
                            rect.offsetMin = min;

                        if (rect.offsetMax != max)
                            rect.offsetMax = max;
                    }

                    continue;
                }

                Vector2 position = rect.anchoredPosition;
                Vector2 basePosition = position;
                float baseWidth = rect.sizeDelta.x;

                if (s_placed.TryGetValue(rect, out Placed placed))
                {
                    // Unchanged since it was moved: its original place is that minus the move.
                    if (position == placed.Set)
                        basePosition = position - placed.Shift;

                    if (Mathf.Approximately(rect.sizeDelta.x, placed.Width))
                        baseWidth = placed.BaseWidth;
                }

                float shift = extra <= 0 ? 0f
                    : s_inHole.Contains(rect) ? extra / 2
                    : s_placedAs.TryGetValue(rect, out Vector2Int placedAs) ? s_geometry.ShiftX(placedAs.x, placedAs.y, extra)
                    : s_geometry.ShiftX(Mathf.FloorToInt(basePosition.x), Mathf.FloorToInt(-basePosition.y), extra);
                Vector2 offset = new Vector2(shift, 0f);
                Vector2 newPosition = basePosition + offset;
                float width = s_widened.Contains(rect) ? baseWidth + extra : baseWidth;

                if (rect.anchoredPosition != newPosition)
                    rect.anchoredPosition = newPosition;

                if (!Mathf.Approximately(rect.sizeDelta.x, width))
                    rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);

                s_placed[rect] = new Placed { Set = newPosition, Shift = offset, Width = width, BaseWidth = baseWidth };
            }
        }
    }
}
