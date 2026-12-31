using System;
using System.Collections.Generic;
using System.Reflection;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// UWClassicLayout, the classic screen's layout table. Every entry
    /// carries its source tag; the table is consistent in itself (the pieces lie on the screen,
    /// the bands and cuts ascend, the derived entries follow their sources); the art builders read
    /// the same numbers (UWHudArt, UWAutomapPainter); with the data, the colours the table names
    /// are the palette's.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckClassicLayout()
        {
            Check.Group("Classic layout (UWClassicLayout - the classic screen's places, sizes and colours)");

            CheckClassicLayoutTags();
            CheckClassicLayoutConsistency();
            CheckClassicLayoutUsers();
            CheckClassicLayoutVariants();
        }

        /// <summary>
        /// THE TABLES AS THE GAMES' VARIANTS: each profile hands out its table,
        /// which names its game and hands out the game's pieces
        /// and the frame's measures; without data the first game's.
        /// </summary>
        private static void CheckClassicLayoutVariants()
        {
            foreach (IUWGameProfile game in UWGameProfiles.All)
            {
                IUWClassicLayout layout = UWClassicLayouts.Of(game.Game);
                bool isUw2 = game.Game == UWGame.Uw2;
                string name = "layout variant " + game.Game + ": ";

                Check.Bool(name + "the profile's table names its game", layout.Game == game.Game, true);
                Check.Bool(name + "its pieces are the game's",
                    layout.Paperdoll == (isUw2 ? UWPaperdollGeometry.Uw2 : UWPaperdollGeometry.Uw1)
                    && layout.Compass == (isUw2 ? UWCompassGeometry.Uw2 : UWCompassGeometry.Uw1)
                    && layout.StatsPage == (isUw2 ? UWStatsPageGeometry.Uw2 : UWStatsPageGeometry.Uw1)
                    && layout.RuneTablet == (isUw2 ? UWRuneTabletGeometry.Uw2 : UWRuneTabletGeometry.Uw1)
                    && layout.ClassicWide == (isUw2 ? UWClassicWideGeometry.Uw2 : UWClassicWideGeometry.Uw1)
                    && layout.Conversation == (isUw2 ? UWConversationLook.Uw2 : UWConversationLook.Uw1)
                    && layout.ConversationMeasures == (isUw2 ? UWConversationMeasures.Uw2 : UWConversationMeasures.Uw1)
                    && layout.Conversation.Measures == layout.ConversationMeasures, true);
                Check.Bool(name + "the frame's measures are the game's",
                    layout.FrameIsWholeScreen == isUw2
                    && layout.LeatherFrame == (isUw2 ? UWLeatherBuilder.Uw2Frame : UWLeatherBuilder.Uw1Frame)
                    && layout.GargoyleHead == (isUw2 ? UWHudMasks.GargoyleHeadUw2 : UWHudMasks.GargoyleHead)
                    && layout.RuneHollow.Equals(isUw2 ? UWClassicLayoutUw2.RuneHollow.Place : UWFrameCutBuilder.RuneHollowUw1), true);
                Check.Bool(name + "the named switches that replaced IsSecondGame",
                    layout.Paperdoll.UsesDisplayTable == isUw2 && layout.Paperdoll.PicturesOpaque == isUw2
                    && layout.Compass.DiscIsRecess == isUw2 && layout.RuneTablet.TabletOpaque == isUw2
                    && layout.ClassicWide.PanelSlides == isUw2, true);
            }

            Check.Bool("layout variant: without data the first game's", UWClassicLayouts.LayoutOf(null) == UWClassicLayouts.Of(UWGame.Uw1), true);
            Check.Int("layout: the picture words' options pitch is the layout's (phase C step 7 keeps a copy)", UWPictureWords.OptionsEntryPitch,
                UWClassicLayout.Options.EntryPitch);
        }

        /// <summary>Every public field of every area carries exactly one source tag, with a note;
        /// a user-tuned one starts with its date.</summary>
        private static void CheckClassicLayoutTags()
        {
            int fields = CheckTags(typeof(UWClassicLayout), "layout: every entry tagged");

            Check.Bool("layout: the table has entries", fields > 100, true);

            // The second game's table beside it (UW2 plan phase 3), with the same tags.
            CheckTags(typeof(UWClassicLayoutUw2), "layout: every entry of the second game's table tagged");
        }

        private static int CheckTags(Type table, string check)
        {
            int fields = 0;
            List<string> problems = new List<string>();

            foreach (Type area in table.GetNestedTypes(BindingFlags.Public))
            {
                if (typeof(Attribute).IsAssignableFrom(area))
                    continue;

                foreach (FieldInfo field in area.GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    fields++;

                    string name = area.Name + "." + field.Name;
                    object[] tags = field.GetCustomAttributes(typeof(UWClassicLayout.SourceAttribute), false);

                    if (tags.Length != 1)
                    {
                        problems.Add(name + " has " + tags.Length + " tags");

                        continue;
                    }

                    UWClassicLayout.SourceAttribute tag = (UWClassicLayout.SourceAttribute)tags[0];

                    if (string.IsNullOrWhiteSpace(tag.Note))
                        problems.Add(name + " has an empty note");
                    else if (tag is UWClassicLayout.UserTunedAttribute
                        && !(tag.Note.StartsWith("20") || tag.Note.StartsWith("before 20")))
                        problems.Add(name + " is user-tuned without a date");
                }
            }

            if (problems.Count == 0)
                Check.Pass(check, fields + " entries, each with one source and a note");
            else
                Check.Fail(check, string.Join("; ", problems));

            return fields;
        }

        private static bool OnScreen(UWRectInt rect)
        {
            return rect.X >= 0 && rect.Y >= 0 && rect.Width > 0 && rect.Height > 0
                && rect.X + rect.Width <= UWClassicLayout.Screen.Width
                && rect.Y + rect.Height <= UWClassicLayout.Screen.Height;
        }

        private static void CheckClassicLayoutConsistency()
        {
            // The frame and its hole.
            ExpectInt("layout: the hole is 176 wide", UWClassicLayout.Frame.WindowHoleWidth, 176);
            ExpectInt("layout: ... and 121 high", UWClassicLayout.Frame.WindowHoleHeight, 121);
            ExpectInt("layout: inclusive 177 x 122", UWClassicLayout.Frame.WindowHoleWidthInclusive * 1000
                + UWClassicLayout.Frame.WindowHoleHeightInclusive, 177122);

            UWRectInt hole = UWClassicLayout.ClassicWide.Hole;

            Check.Bool("layout: Classic Wide's hole lies in the window hole",
                hole.X >= UWClassicLayout.Frame.WindowHoleLeft && hole.Y >= UWClassicLayout.Frame.WindowHoleTop
                && hole.X + hole.Width - 1 <= UWClassicLayout.Frame.WindowHoleRight
                && hole.Y + hole.Height - 1 <= UWClassicLayout.Frame.WindowHoleBottom, true);
            Check.Bool("layout: the gargoyle's head on the screen", OnScreen(UWClassicLayout.Frame.GargoyleHead), true);

            // Classic Wide's bands ascend; each band's two cuts ascend and lie on the screen; the
            // view's band cuts inside the hole's black columns.
            Check.Bool("layout: Classic Wide's bands ascend",
                0 < UWClassicLayout.ClassicWide.TopRows && UWClassicLayout.ClassicWide.TopRows < UWClassicLayout.ClassicWide.LedgeTop
                && UWClassicLayout.ClassicWide.LedgeTop < UWClassicLayout.ClassicWide.ScrollTop
                && UWClassicLayout.ClassicWide.ScrollTop < UWClassicLayout.Screen.Height, true);
            ExpectInt("layout: four bands of cuts", UWClassicLayout.ClassicWide.Cuts.GetLength(0) * 10
                + UWClassicLayout.ClassicWide.Cuts.GetLength(1), 42);

            bool cuts = true;

            for (int band = 0; band < UWClassicLayout.ClassicWide.Cuts.GetLength(0); band++)
                cuts &= 0 < UWClassicLayout.ClassicWide.Cuts[band, 0]
                    && UWClassicLayout.ClassicWide.Cuts[band, 0] < UWClassicLayout.ClassicWide.Cuts[band, 1]
                    && UWClassicLayout.ClassicWide.Cuts[band, 1] < UWClassicLayout.Screen.Width;

            Check.Bool("layout: each band's cuts ascend on the screen", cuts, true);
            Check.Bool("layout: the view's band cuts within the hole",
                UWClassicLayout.ClassicWide.Cuts[1, 0] > hole.X
                && UWClassicLayout.ClassicWide.Cuts[1, 1] <= hole.X + hole.Width, true);

            // The panel and the page on it.
            Check.Bool("layout: the panel on the screen", OnScreen(new UWRectInt(UWClassicLayout.Panel.Left,
                UWClassicLayout.Panel.Top, UWClassicLayout.Panel.Width, UWClassicLayout.Panel.Height)), true);
            ExpectInt("layout: the paperdoll page starts at the panel's left", UWClassicLayout.Paperdoll.Page.X, UWClassicLayout.Panel.Left);
            ExpectInt("layout: ... and top", UWClassicLayout.Paperdoll.Page.Y, UWClassicLayout.Panel.Top);
            Check.Bool("layout: the page within the panel",
                UWClassicLayout.Paperdoll.Page.Width <= UWClassicLayout.Panel.Width
                && UWClassicLayout.Paperdoll.Page.Height <= UWClassicLayout.Panel.Height, true);

            // The backpack grid on the panel; the container panel's corner from the prefab values.
            int gridRight = UWClassicLayout.Backpack.GridLeft
                + (UWClassicLayout.Backpack.Columns * UWClassicLayout.Backpack.SlotSize)
                + ((UWClassicLayout.Backpack.Columns - 1) * UWClassicLayout.Backpack.SpacingX);

            Check.Bool("layout: the backpack grid within the panel",
                UWClassicLayout.Backpack.GridLeft >= UWClassicLayout.Panel.Left
                && gridRight <= UWClassicLayout.Panel.Left + UWClassicLayout.Panel.Width, true);
            ExpectInt("layout: the backpack holds eight", UWClassicLayout.Backpack.Columns * UWClassicLayout.Backpack.Rows, 8);

            double containerLeft = (UWClassicLayout.Screen.Width / 2.0) + UWClassicLayout.Container.PanelAnchoredX
                - ((UWClassicLayout.Screen.Width + UWClassicLayout.Container.PanelSizeDeltaX) / 2.0);
            double containerTop = (UWClassicLayout.Screen.Height / 2.0) - UWClassicLayout.Container.PanelAnchoredY
                - ((UWClassicLayout.Screen.Height + UWClassicLayout.Container.PanelSizeDeltaY) / 2.0);

            Check.Near("layout: the container panel's left from the prefab values", containerLeft, UWClassicLayout.Container.FrameLeft, 0.01);
            Check.Near("layout: ... and its top", containerTop, UWClassicLayout.Container.FrameTop, 0.01);

            // The rune hollow holds the three runes; the shelf's grid lies on the panel.
            Check.Bool("layout: three 14-pixel runes fit the hollow",
                UWClassicLayout.RuneHollow.RuneLeft > UWClassicLayout.RuneHollow.Left
                && UWClassicLayout.RuneHollow.RuneLeft + (2 * UWClassicLayout.RuneHollow.RunePitch) + UWClassicLayout.RuneShelf.Cell
                    <= UWClassicLayout.RuneHollow.Left + UWClassicLayout.RuneHollow.Width, true);
            Check.Bool("layout: the rune shelf's grid within the panel",
                UWClassicLayout.RuneShelf.SlotLeft + ((UWClassicLayout.RuneShelf.Columns - 1) * UWClassicLayout.RuneShelf.PitchX)
                    + UWClassicLayout.RuneShelf.Cell <= UWClassicLayout.Panel.Width
                && UWClassicLayout.RuneShelf.ClearTop < UWClassicLayout.RuneShelf.ClearBottom
                && UWClassicLayout.RuneShelf.ClearBottom <= UWClassicLayout.Panel.Height, true);

            // The stats page's paging spans the panel's width in its bottom 8 rows.
            ExpectInt("layout: the paging areas meet at 37", UWClassicLayout.Stats.PageBack.X + UWClassicLayout.Stats.PageBack.Width,
                UWClassicLayout.Stats.PageForward.X);
            ExpectInt("layout: ... and end at the panel's edge", UWClassicLayout.Stats.PageForward.X + UWClassicLayout.Stats.PageForward.Width,
                UWClassicLayout.Panel.Width);
            ExpectInt("layout: ... in its bottom 8 rows", UWClassicLayout.Stats.PageBack.Y + UWClassicLayout.Stats.PageBack.Height,
                UWClassicLayout.Panel.Height);

            // The message scroll and its colours; the conversation's answers in the same box.
            Check.Bool("layout: the message box on the screen", OnScreen(new UWRectInt(UWClassicLayout.MessageLog.Left,
                UWClassicLayout.MessageLog.Top, UWClassicLayout.MessageLog.Width, UWClassicLayout.MessageLog.Height)), true);
            ExpectInt("layout: seven colour codes", UWClassicLayout.MessageLog.ColourIndices.Length, 7);
            ExpectInt("layout: the edges' centre row is the box's middle", (int)(UWClassicLayout.MessageLog.EdgeCentreY * 2),
                (2 * UWClassicLayout.MessageLog.Top) + (int)UWClassicLayout.MessageLog.EdgeHeight);
            ExpectInt("layout: the answers in the message box", UWClassicLayout.Conversation.ChoicesTop * 1000 + UWClassicLayout.Conversation.ChoicesLeft,
                UWClassicLayout.MessageLog.Top * 1000 + UWClassicLayout.MessageLog.Left);

            // The compass's needles; the dragons' pairs.
            ExpectInt("layout: sixteen needles left", UWClassicLayout.Compass.NeedleLeft.Length, 16);
            ExpectInt("layout: ... and top", UWClassicLayout.Compass.NeedleTop.Length, 16);
            Check.Bool("layout: the compass on the ledge band",
                UWClassicLayout.Compass.Top >= UWClassicLayout.ClassicWide.LedgeTop
                && UWClassicLayout.Compass.Top < UWClassicLayout.ClassicWide.ScrollTop, true);
            ExpectInt("layout: two dragons' necks, heads and tails", UWClassicLayout.Dragons.Neck.Length
                + UWClassicLayout.Dragons.Head.Length + UWClassicLayout.Dragons.Tail.Length, 6);
            ExpectInt("layout: two sides by three animations", UWClassicLayout.Dragons.Overlay.Length, 6);

            // The map: the tiles' block on the screen, its top as far down as its bottom is up.
            int block = UWWorldScale.TilesPerAxis * UWClassicLayout.Map.TileSize;

            ExpectInt("layout: the map's tiles end above the bottom by CellBottom",
                UWClassicLayout.Map.TilesTop + block, UWClassicLayout.Screen.Height - UWClassicLayout.Map.CellBottom);
            Check.Bool("layout: ... and fit the width", UWClassicLayout.Map.CellLeft + block <= UWClassicLayout.Screen.Width, true);
            Check.Bool("layout: the map's click areas on the screen",
                OnScreen(UWClassicLayout.Map.Close) && OnScreen(UWClassicLayout.Map.PageUp)
                && OnScreen(UWClassicLayout.Map.PageDown) && OnScreen(UWClassicLayout.Map.Erase), true);

            // The conversation: the parchment under the header, the trade tables as long as the trade.
            ExpectInt("layout: the parchment starts under the header", UWClassicLayout.Conversation.Parchment.Y,
                UWClassicLayout.Conversation.Header.Y + UWClassicLayout.Conversation.Header.Height);
            Check.Bool("layout: header and parchment on the screen",
                OnScreen(UWClassicLayout.Conversation.Header) && OnScreen(UWClassicLayout.Conversation.Parchment), true);
            ExpectInt("layout: the name frame at the header's left", UWClassicLayout.Conversation.NpcNameFrameLeft,
                UWClassicLayout.Conversation.Header.X);
            ExpectInt("layout: four trade slots each", UWClassicLayout.Conversation.NpcTradeSlots.Length
                + UWClassicLayout.Conversation.PlayerTradeSlots.Length, 2 * UWConversationTrade.SlotCount);
            ExpectInt("layout: four trade crosses each", UWClassicLayout.Conversation.NpcTradeCrosses.Length
                + UWClassicLayout.Conversation.PlayerTradeCrosses.Length, 2 * UWConversationTrade.SlotCount);
            ExpectInt("layout: three vine edges", UWClassicLayout.Conversation.EdgeTops.Length, 3);
            ExpectInt("layout: the history's 13 lines of six", UWClassicLayout.Conversation.HistoryHeight / 6, 13);

            // The options' entries fit the panel picture (35 x 108).
            Check.Bool("layout: seven option entries on the 108-row panel",
                UWClassicLayout.Options.EntryTop + ((UWClassicLayout.Options.EntryCount - 1) * UWClassicLayout.Options.EntryPitch) + 14
                    <= UWClassicLayout.Options.PanelTop + 108, true);
            ExpectInt("layout: four main menu buttons", UWClassicLayout.MainMenu.Buttons.Length, 4);
        }

        /// <summary>The engine-free users read the table's numbers (the Unity users name the same
        /// entries; the compile is their check).</summary>
        private static void CheckClassicLayoutUsers()
        {
            ExpectInt("layout users: the automap's screen", UWAutomapPainter.ScreenWidth * 1000 + UWAutomapPainter.ScreenHeight,
                UWClassicLayout.Screen.Width * 1000 + UWClassicLayout.Screen.Height);
            ExpectInt("layout users: the automap's cell", UWAutomapPainter.TileSize * 100 + UWAutomapPainter.CellLeft * 10 + UWAutomapPainter.CellBottom,
                UWClassicLayout.Map.TileSize * 100 + UWClassicLayout.Map.CellLeft * 10 + UWClassicLayout.Map.CellBottom);

            ExpectInt("layout users: the rune hollow's left", UWHudArt.RuneHollowX, UWClassicLayout.RuneHollow.Left);
            ExpectInt("layout users: the first rune in it", UWHudArt.RuneHollowX + UWHudArt.RuneHollowRuneX, UWClassicLayout.RuneHollow.RuneLeft);
            ExpectInt("layout users: ... and its row", UWHudArt.RuneHollowY + UWHudArt.RuneHollowRuneY, UWClassicLayout.RuneHollow.RuneTop);
            ExpectInt("layout users: the compass disc's top", UWHudArt.CompassDiscY, UWClassicLayout.Compass.Top);
            ExpectInt("layout users: the paperdoll's body", UWHudArt.PaperdollBodyX * 1000 + UWHudArt.PaperdollBodyY,
                UWClassicLayout.Paperdoll.BodyLeft * 1000 + UWClassicLayout.Paperdoll.BodyTop);
            Check.Bool("layout users: the paperdoll page", SameRect(UWHudArt.PaperdollPage, UWClassicLayout.Paperdoll.Page), true);
            Check.Bool("layout users: the conversation header", SameRect(UWHudArt.ConversationHeader, UWClassicLayout.Conversation.Header), true);
            Check.Bool("layout users: the conversation parchment", SameRect(UWHudArt.ConversationParchment, UWClassicLayout.Conversation.Parchment), true);
            Check.Bool("layout users: Classic Wide's hole", SameRect(UWHudArt.ClassicWideHole, UWClassicLayout.ClassicWide.Hole), true);
            ExpectInt("layout users: Classic Wide's camera", UWHudArt.ClassicWideCameraLeft * 1000 + UWHudArt.ClassicWideCameraRight,
                UWClassicLayout.Frame.WindowHoleLeft * 1000 + UWClassicLayout.Frame.WindowHoleRight);
            ExpectInt("layout users: ... rows", UWHudArt.ClassicWideCameraTop * 1000 + UWHudArt.ClassicWideCameraBottom,
                UWClassicLayout.Frame.WindowHoleTop * 1000 + UWClassicLayout.Frame.WindowHoleBottom);

            int[] bandRows = { 0, UWClassicLayout.ClassicWide.TopRows, UWClassicLayout.ClassicWide.LedgeTop, UWClassicLayout.ClassicWide.ScrollTop };
            bool cuts = true;
            bool shift = true;

            for (int band = 0; band < bandRows.Length; band++)
            {
                int cut0 = UWClassicLayout.ClassicWide.Cuts[band, 0];
                int cut1 = UWClassicLayout.ClassicWide.Cuts[band, 1];

                cuts &= UWHudArt.ClassicWideCut(bandRows[band], 0) == cut0 && UWHudArt.ClassicWideCut(bandRows[band], 1) == cut1;

                // The shift jumps exactly at the cuts: none left of the first, half between, all right of the second.
                shift &= UWHudArt.ClassicWideShiftX(cut0 - 1, bandRows[band], 100) == 0
                    && UWHudArt.ClassicWideShiftX(cut0, bandRows[band], 100) == 50
                    && UWHudArt.ClassicWideShiftX(cut1 - 1, bandRows[band], 100) == 50
                    && UWHudArt.ClassicWideShiftX(cut1, bandRows[band], 100) == 100;
            }

            Check.Bool("layout users: Classic Wide's cuts by band", cuts, true);
            Check.Bool("layout users: Classic Wide's shift jumps at the cuts", shift, true);
            ExpectInt("layout users: the compass moves with the ledge's middle",
                UWHudArt.ClassicWideShiftX(UWClassicLayout.Compass.Left, UWClassicLayout.Compass.Top, 100), 50);
        }

        private static bool SameRect(UWRectInt a, UWRectInt b)
        {
            return a.X == b.X && a.Y == b.Y && a.Width == b.Width && a.Height == b.Height;
        }

        /// <summary>With the data: the colours the table names as RGB are the palette's at the
        /// indices the classic screen draws them with.</summary>
        private static void CheckClassicLayoutColours(DataImport data)
        {
            Check.Group("Classic layout colours (UWClassicLayout against palette 0)");

            UWPalette palette = data != null && data.GameData.Palettes != null ? data.GameData.Palettes.GetPalette(0) : null;

            if (palette == null)
            {
                Check.Fail("layout colours: palette 0", "not loaded");

                return;
            }

            Check.Str("layout colours: the partner's text is CONV.BYT's sample index",
                UWClassicLayout.Conversation.SampleTextIndex.ToString(), UWClassicLayout.Conversation.NpcInk.ToString());
            Check.Str("layout colours: ... and the message log's code 0",
                UWClassicLayout.MessageLog.ColourIndices[0].ToString(), UWClassicLayout.Conversation.NpcInk.ToString());
            Check.Str("layout colours: the names' index and the modern look's colour",
                Hex(palette.GetRGB(UWClassicLayout.Conversation.NameColourIndex)), Hex(UWClassicLayout.Conversation.NameColour));
        }

        private static string Hex(byte[] rgb)
        {
            return rgb == null || rgb.Length < 3 ? "none" : rgb[0].ToString("X2") + rgb[1].ToString("X2") + rgb[2].ToString("X2");
        }

        private static string Hex(UWColor32 colour)
        {
            return colour.R.ToString("X2") + colour.G.ToString("X2") + colour.B.ToString("X2");
        }
    }
}
