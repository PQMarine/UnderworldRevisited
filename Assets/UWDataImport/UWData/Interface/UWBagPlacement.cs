#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE THE MODERN BAGS GO, engine-free, so that UW2 or another engine can reuse it.
    /// Screen pixels from the bottom left; sizes in original pixels times Scale.
    ///
    ///   - The BACKPACK where the layout put it (UWHudLayout), pushed out left of an open
    ///     character panel lying on it, and over the action bar when the push puts it there.
    ///   - The open bag windows STACKED UPWARDS above its load bar, a new column to the left when
    ///     the screen ends - a column over the action bar starts above it.
    ///     A backpack moved into the upper half stacks them DOWNWARDS; one in the left half starts
    ///     new columns to the right.
    ///   - A window that would lie on the open character panel or the minimap goes left of it, and
    ///     the rest of its column with it; one that would lie on the minimap with no room below or
    ///     above starts a new column - and so does one that would lie on the
    ///     panel above a window of its column WHERE IT WOULD HAVE TO MOVE MORE THAN HALF ITS WIDTH (the
    ///     column lies under the panel): the new column starts AT THE BOTTOM again, left of the last,
    ///     instead of going on beside the panel at the height it had reached. A column
    ///     that only grazes the panel's edge moves the little way left and goes on, so
    ///     the windows above a grazing column stay on it.
    /// </summary>
    public static class UWBagPlacement
    {
        /// <summary>The room an upward column keeps free at the screen's top, original pixels.</summary>
        private const int TopRoom = 24;

        public struct Input
        {
            public float ScreenWidth;

            public float ScreenHeight;

            /// <summary>The bags' own scale: the UI size times their percent.</summary>
            public float Scale;

            /// <summary>The UI size alone: the margin beside the panel and the minimap.</summary>
            public float PixelScale;

            /// <summary>The backpack with its load bar, where the layout put it.</summary>
            public UWRect Pack;

            /// <summary>Moved in the layout editor: then the stacking follows its half of the screen.</summary>
            public bool PackPlaced;

            /// <summary>The backpack window alone, without its load bar, original pixels.</summary>
            public int PackWindowHeight;

            /// <summary>Every bag window's width, original pixels.</summary>
            public int WindowWidth;

            /// <summary>The open bag windows' heights in their order, original pixels.</summary>
            public int[] BagHeights;

            /// <summary>The open character panel, the minimap and the action bar - width 0 for none.</summary>
            public UWRect Panel;

            public UWRect Minimap;

            public UWRect ActionBar;

            public int ScreenMargin;

            public int WindowGap;

            public int LoadBarRows;
        }

        /// <summary>A bag window's place: its bottom right corner.</summary>
        public struct Spot
        {
            public float Right;

            public float Bottom;
        }

        public struct Result
        {
            /// <summary>The backpack with its load bar, after the push.</summary>
            public UWRect Pack;

            /// <summary>The open bag windows, in the order of Input.BagHeights.</summary>
            public Spot[] Bags;
        }

        public static Result Place(Input input)
        {
            float scale = input.Scale;
            UWRect placed = input.Pack;

            if (input.Panel.Width > 0f && input.Panel.Overlaps(placed))
                placed.X = Math.Max(0f, input.Panel.XMin - (input.ScreenMargin * input.PixelScale) - placed.Width);

            // ON THE ACTION BAR - pushed there by the panel, here or already by the bags' view (it keeps
            // left of a panel at its height) - it climbs over it, as a column of bag windows does (the
            // help tab's wide panel puts it on the bar). Not where it was placed.
            UWRect bar = input.ActionBar;

            // Only where it really lies on it: a bar moved up elsewhere is left alone.
            if (!input.PackPlaced && bar.Width > 0f && bar.Overlaps(placed))
                placed.Y = bar.YMax + (input.WindowGap * scale);

            float right = placed.XMax;
            float bottom = placed.Y;

            // New columns start where the backpack would stand, not where it climbed to.
            float floor = input.Pack.Y;
            float width = input.WindowWidth * scale;
            UWRect packWindow = new UWRect(right - width, bottom, width, input.PackWindowHeight * scale);
            float barY = packWindow.YMax + (2 * scale);

            int[] heights = input.BagHeights ?? new int[0];
            Spot[] spots = new Spot[heights.Length];

            float columnRight = right;
            float columnWidth = packWindow.Width;
            float firstY = ColumnBottom(input, columnRight, columnWidth, barY + ((input.LoadBarRows + input.WindowGap) * scale));
            float y = firstY;
            float columnStart = firstY;
            float top = input.ScreenHeight - (TopRoom * scale);

            bool down = input.PackPlaced && packWindow.CenterY > input.ScreenHeight * 0.5f;
            float columnStep = (columnWidth + (input.WindowGap * scale))
                * (input.PackPlaced && packWindow.CenterX < input.ScreenWidth * 0.5f ? -1f : 1f);

            if (down)
            {
                float downStart = packWindow.YMin - (input.WindowGap * scale);

                y = downStart;

                for (int bag = 0; bag < heights.Length; bag++)
                {
                    float height = heights[bag] * scale;

                    // Below the screen's edge, or over the minimap: a new column.
                    if (y < downStart - 1f && (y - height < input.ScreenMargin * scale
                        || WindowOverlaps(input, input.Minimap, columnRight, y - height, height)
                        || UnderPanel(input, columnRight, y - height, height)))
                    {
                        columnRight -= columnStep;
                        y = downStart;
                    }

                    columnRight = Beside(input, input.Panel, columnRight, y - height, height);
                    columnRight = Beside(input, input.Minimap, columnRight, y - height, height);
                    spots[bag] = new Spot { Right = columnRight, Bottom = y - height };

                    y -= height + (input.WindowGap * scale);
                }
            }
            else
            {
                for (int bag = 0; bag < heights.Length; bag++)
                {
                    float height = heights[bag] * scale;

                    // Over the top, or over the minimap: a new column (moved left of the minimap the
                    // column was set off oddly).
                    if (y > columnStart + 1f && (y + height > top || WindowOverlaps(input, input.Minimap, columnRight, y, height)
                        || UnderPanel(input, columnRight, y, height)))
                    {
                        columnRight -= columnStep;
                        y = ColumnBottom(input, columnRight, columnWidth, floor);
                        columnStart = y;
                    }

                    columnRight = Beside(input, input.Panel, columnRight, y, height);
                    columnRight = Beside(input, input.Minimap, columnRight, y, height);
                    spots[bag] = new Spot { Right = columnRight, Bottom = y };

                    y += height + (input.WindowGap * scale);
                }
            }

            return new Result { Pack = placed, Bags = spots };
        }

        /// <summary>A bag window that would lie on the rect goes left of it.</summary>
        private static float Beside(Input input, UWRect rect, float right, float bottom, float height)
        {
            return WindowOverlaps(input, rect, right, bottom, height)
                ? Math.Min(right, rect.XMin - (input.ScreenMargin * input.PixelScale))
                : right;
        }

        /// <summary>Whether a bag window at this place would lie on the panel and have to move more than
        /// half its width to clear it - its column lies under the panel, not just at its edge.</summary>
        private static bool UnderPanel(Input input, float right, float bottom, float height)
        {
            if (!WindowOverlaps(input, input.Panel, right, bottom, height))
                return false;

            float move = right - (input.Panel.XMin - (input.ScreenMargin * input.PixelScale));

            return move > input.WindowWidth * input.Scale * 0.5f;
        }

        /// <summary>Whether a bag window at this place would lie on the rect.</summary>
        private static bool WindowOverlaps(Input input, UWRect rect, float right, float bottom, float height)
        {
            UWRect window = new UWRect(right - (input.WindowWidth * input.Scale), bottom, input.WindowWidth * input.Scale, height);

            return rect.Width > 0f && rect.Overlaps(window);
        }

        /// <summary>Where a column of bag windows starts: at fallback, or above the action bar
        /// when the column reaches over it AND the bar lies at the column's foot - a bar moved up the
        /// screen is no floor.</summary>
        private static float ColumnBottom(Input input, float right, float width, float fallback)
        {
            UWRect bar = input.ActionBar;

            if (bar.Width <= 0f)
                return fallback;

            bool over = right > bar.XMin && right - width < bar.XMax && bar.Y <= fallback + bar.Height;

            return over ? Math.Max(fallback, bar.YMax + (input.WindowGap * input.Scale)) : fallback;
        }
    }
}
