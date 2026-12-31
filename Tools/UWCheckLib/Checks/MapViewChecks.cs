using System.Collections.Generic;
using UWDataImport;
using UWDataImport.Presentation;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// What the map shows (UWAutomapView) and the notes with the
    /// map's clicks (UWMapNotesModel), which the classic map (UWHudMap), the
    /// help window's map tab and the modern minimap read as one source. Pinned: the geometry the three
    /// places share, the per-run random hash, the click order of ManageDungeonMap (writing ends first, eraser, arrows,
    /// CLOSE, a new note), the note's start three pixels left
    /// of and below the click, Backspace, an empty line dropped, the layout and the quill; against the
    /// real data, the composed tiles and the player's mark byte for byte.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckAutomapView()
        {
            Check.Group("Automap view (UWAutomapView - cleanup step 5.11)");

            ExpectInt("map view: the block is 64 tiles of 3 pixels", UWAutomapView.BlockSize, 192);
            ExpectInt("map view: its left edge on the map screen", UWAutomapView.BlockLeft, 7);
            ExpectInt("map view: its top edge (200 - 4 - 192)", UWAutomapView.BlockTop, 4);
            ExpectInt("map view: the buffer, four bytes a pixel", UWAutomapView.BufferLength, 192 * 192 * 4);

            UWAutomapView.PlayerPixel(10, 10, out float pixelX, out float pixelY);
            ExpectBool("map view: the middle of tile 10/10 (y from the top, rows from the south)",
                pixelX == 38.5f && pixelY == 164.5f, true);

            UWAutomapView.PlayerPixel(0, 63, out pixelX, out pixelY);
            ExpectBool("map view: the north-west tile", pixelX == 8.5f && pixelY == 5.5f, true);

            uint seed = UWProgramRun.MapSeedFrom(12345);
            int roll = UWAutomapView.Random(seed, 2, 40, 50, UWAutomapPainter.RandomUse.Floor);

            ExpectBool("map view: a roll lies in 0..0x7FFF", roll >= 0 && roll <= 0x7FFF, true);
            ExpectInt("map view: the same pixel rolls the same on every redraw",
                UWAutomapView.Random(seed, 2, 40, 50, UWAutomapPainter.RandomUse.Floor), roll);
            ExpectBool("map view: what it is drawn for changes the roll",
                UWAutomapView.Random(seed, 2, 40, 50, UWAutomapPainter.RandomUse.Border) != roll
                || UWAutomapView.Random(seed, 2, 40, 50, UWAutomapPainter.RandomUse.Corner) != roll, true);

            // A parchment of index 5 everywhere, a palette whose entry n is n, n + 1, n + 2, one open
            // tile at 10/10.
            byte[] parchment = new byte[UWAutomapPainter.ScreenWidth * UWAutomapPainter.ScreenHeight];

            for (int at = 0; at < parchment.Length; at++)
                parchment[at] = 5;

            byte[] paletteData = new byte[256 * 3];

            for (int at = 0; at < 64; at++)
            {
                paletteData[at * 3] = (byte)at;
                paletteData[(at * 3) + 1] = (byte)(at + 1);
                paletteData[(at * 3) + 2] = (byte)(at + 2);
            }

            UWPalette palette = new UWPalette(paletteData);
            byte[] automap = new byte[64 * 64];
            automap[(10 * 64) + 10] = 0x01;

            byte[] rgba = new byte[UWAutomapView.BufferLength];

            UWAutomapView.PaintTiles(rgba, parchment, palette, automap, (x, y, use) => 0x7FFF, null, UWGame.Uw1);

            // Floor is parchment + 2..4; the palette's entry n is 4n, 4n + 4, 4n + 8.
            int floor = MapPixel(31, 31);

            ExpectBool("map view: a floor pixel of tile 10/10 is opaque in a palette colour above the parchment's",
                rgba[floor + 3] == 255 && rgba[floor + 1] == rgba[floor] + 4 && rgba[floor] > 5 * 4, true);
            ExpectInt("map view: the parchment elsewhere stays clear", rgba[MapPixel(100, 100) + 3], 0);

            UWColourFilter filter = new UWColourFilter();
            byte[] filtered = new byte[UWAutomapView.BufferLength];

            UWAutomapView.PaintTiles(filtered, parchment, palette, automap, (x, y, use) => 0x7FFF, filter, UWGame.Uw1);
            ExpectBool("map view: an inactive colour help changes nothing", SameBytes(rgba, filtered), true);

            filter.Set(UWColourFilter.ModeEnum.Red, 1f, 1f, 1f);
            UWAutomapView.PaintTiles(filtered, parchment, palette, automap, (x, y, use) => 0x7FFF, filter, UWGame.Uw1);

            byte red = rgba[floor];
            byte green = rgba[floor + 1];
            byte blue = rgba[floor + 2];

            filter.Apply(ref red, ref green, ref blue);
            ExpectBool("map view: the colour help runs over the tiles",
                filtered[floor] == red && filtered[floor + 1] == green && filtered[floor + 2] == blue, true);

            // A 3 by 2 mark: index 0 clear, its dagger column (1) on the tile's middle column, its
            // lowest row on the tile's lowest row.
            System.Array.Clear(rgba, 0, rgba.Length);
            UWAutomapView.DrawMarkPicture(rgba, 10, 10, new byte[] { 0, 7, 0, 8, 9, 0 }, 3, 2, palette);

            ExpectInt("map view: the mark's top (index 7) above the tile's lowest row",
                rgba[MapPixel(31, 31)], palette.Red[7]);
            ExpectInt("map view: its bottom row on the tile's lowest row (index 9)", rgba[MapPixel(31, 30)], palette.Red[9]);
            ExpectInt("map view: index 0 stays clear", rgba[MapPixel(30, 31) + 3], 0);

            // At the map's edge the mark is cut, not wrapped: on tile 63/63 only the lowest gold pixel
            // of its middle column (x 190, y 189 + 2) stays on the block.
            System.Array.Clear(rgba, 0, rgba.Length);
            UWAutomapView.DrawHandMadeMark(rgba, 63, 63);
            ExpectInt("map view: the hand-made mark's gold on the middle column", rgba[MapPixel(190, 191)], 230);
        }

        /// <summary>The byte index of map pixel x/y (y from the bottom).</summary>
        private static int MapPixel(int x, int y)
        {
            return ((y * UWAutomapView.BlockSize) + x) * UWUploadPixels.BytesPerPixel;
        }

        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;

            for (int at = 0; at < a.Length; at++)
            {
                if (a[at] != b[at])
                    return false;
            }

            return true;
        }

        private static void CheckMapNotesModel()
        {
            Check.Group("Map notes model (UWMapNotesModel - cleanup step 5.11)");

            Dictionary<int, List<UWLevel.MapNote>> pages = new Dictionary<int, List<UWLevel.MapNote>>();
            System.Func<int, List<UWLevel.MapNote>> notesOf = level =>
            {
                if (!pages.TryGetValue(level, out List<UWLevel.MapNote> notes))
                    pages[level] = notes = new List<UWLevel.MapNote>();

                return notes;
            };

            UWMapNotesModel model = new UWMapNotesModel(notesOf, text => text.Length * 4);
            UWRectInt erase = UWClassicLayout.Map.Erase;
            UWRectInt close = UWClassicLayout.Map.Close;
            UWRectInt up = UWClassicLayout.Map.PageUp;
            UWRectInt down = UWClassicLayout.Map.PageDown;

            model.Show(3);
            ExpectInt("map notes model: the map opens on the given page", model.ShownLevel, 3);

            // A note: its text starts at the clicked column, its top four rows above the click (y
            // from the bottom; AUTOMAP.C note->x = mx, note->y = my + 4).
            ExpectBool("map notes model: a click on the parchment starts a note",
                model.Click(100f, 50f) == UWMapNotesModel.ClickEnum.NoteStarted && model.IsWriting, true);
            ExpectBool("map notes model: ... at x and (199 - y) + 4 (the original's rows count up from 199, 2026-11-25)",
                notesOf(3)[0].X == 100 && notesOf(3)[0].Y == 153 && notesOf(3)[0].Text == string.Empty, true);

            int left;
            int top;

            ExpectBool("map notes model: the quill of an empty line stands at its start",
                model.TryGetQuill(out left, out top) && left == 100 && top == 46, true);
            ExpectBool("map notes model: typing upper-cases", model.Type('a') && model.Type('b') && notesOf(3)[0].Text == "AB", true);
            ExpectBool("map notes model: the quill right behind the text",
                model.TryGetQuill(out left, out top) && left == 100 + 8 && top == 46, true);
            ExpectBool("map notes model: '{' is refused", model.Type('{'), false);
            ExpectBool("map notes model: Backspace takes the last character", model.Backspace() && notesOf(3)[0].Text == "A", true);

            // Any click while writing only ends the note - also one on CLOSE.
            ExpectBool("map notes model: a click while writing only ends the note",
                model.Click(close.X + 1, close.Y + 1) == UWMapNotesModel.ClickEnum.NoteEnded && !model.IsWriting
                && notesOf(3).Count == 1, true);

            List<UWMapNotesModel.ShownNote> layout = model.Layout();

            ExpectBool("map notes model: the layout gives the label's top-left (y from the top) and width",
                layout.Count == 1 && layout[0].Index == 0 && layout[0].Left == 100 && layout[0].Top == 46
                && layout[0].Width == 4, true);

            // An empty line is dropped, also when confirmed.
            model.Click(150f, 60f);
            ExpectBool("map notes model: an empty line is not kept", model.End(true) && notesOf(3).Count == 1, true);

            model.Click(150f, 60f);
            model.Type('x');
            ExpectBool("map notes model: pbKeep false drops a written line", model.End(false) && notesOf(3).Count == 1, true);

            // The eraser: armed by ERASE, it erases on the SHOWN page and is put down after one click.
            ExpectBool("map notes model: ERASE arms the eraser",
                model.Click(erase.X, erase.Y + erase.Height) == UWMapNotesModel.ClickEnum.EraseArmed && model.IsErasing, true);
            ExpectBool("map notes model: a miss puts the eraser down anyway",
                model.Click(10f, 10f) == UWMapNotesModel.ClickEnum.Erased && !model.IsErasing && notesOf(3).Count == 1, true);

            model.Click(erase.X + 2, erase.Y + 2);
            ExpectBool("map notes model: the armed eraser takes the note under it",
                model.Click(101f, 48f) == UWMapNotesModel.ClickEnum.Erased && notesOf(3).Count == 0, true);

            // Paging, clamped to the note pages the game keeps.
            ExpectBool("map notes model: the top corner pages one level up",
                model.Click(up.X + 1, up.Y + 1) == UWMapNotesModel.ClickEnum.Paged && model.ShownLevel == 2, true);
            ExpectBool("map notes model: the bottom corner one down",
                model.Click(down.X + 1, down.Y + 1) == UWMapNotesModel.ClickEnum.Paged && model.ShownLevel == 3, true);

            model.Show(0);
            ExpectBool("map notes model: no page above the first",
                model.Click(up.X + 1, up.Y + 1) == UWMapNotesModel.ClickEnum.None && model.ShownLevel == 0, true);

            model.Show(UWLevArkFile.Uw1MapNoteLevelCount - 1);
            ExpectBool("map notes model: none below the last note page", model.PageBy(1), false);

            ExpectBool("map notes model: CLOSE closes", model.Click(close.X + close.Width, close.Y) == UWMapNotesModel.ClickEnum.Close, true);

            // Closing keeps the note being written and puts the eraser down.
            model.Show(5);
            model.Click(60f, 60f);
            model.Type('q');
            ExpectBool("map notes model: closing the map keeps the note being written",
                model.Close() && notesOf(5).Count == 1 && notesOf(5)[0].Text == "Q", true);

            model.Click(erase.X + 2, erase.Y + 2);
            model.Close();
            ExpectBool("map notes model: ... and puts the eraser down", model.IsErasing, false);

            // A hundred notes fill the page.
            for (int at = notesOf(6).Count; at < UWMapNoteRules.MaxNotesPerLevel; at++)
                notesOf(6).Add(new UWLevel.MapNote { Text = "N", X = 10, Y = 10 });

            model.Show(6);
            ExpectBool("map notes model: a full page starts no note",
                model.Click(60f, 60f) == UWMapNotesModel.ClickEnum.None && !model.IsWriting, true);

            // The pointer is rounded as Mathf.RoundToInt does (half to even).
            model.Show(7);
            model.Click(20.5f, 50f);
            ExpectInt("map notes model: x 20.5 rounds to 20", notesOf(7)[0].X, 20);
            model.End(false);

            List<UWMapNotesModel.ShownNote> shown = new List<UWMapNotesModel.ShownNote>();

            UWMapNotesModel.Layout(new List<UWLevel.MapNote>
            {
                new UWLevel.MapNote { Text = string.Empty, X = 1, Y = 1 },
                new UWLevel.MapNote { Text = "AB", X = 30, Y = 120 }
            }, text => 0, shown);

            ExpectBool("map notes model: an empty line has no label, a label is at least one pixel wide",
                shown.Count == 1 && shown[0].Index == 1 && shown[0].Width == 1 && shown[0].Top == 79, true);
            ExpectBool("map notes model: the key follows a note's text",
                UWMapNotesModel.Key(2, new List<UWLevel.MapNote> { new UWLevel.MapNote { Text = "A", X = 1, Y = 2 } })
                != UWMapNotesModel.Key(2, new List<UWLevel.MapNote> { new UWLevel.MapNote { Text = "B", X = 1, Y = 2 } }), true);

            // The original's leftovers after a note's zero (a SAVE0 it wrote: "A", 0,
            // then 01 F1 F1 01 F1 ...) go back unchanged; a changed text is written clean.
            byte[] record = new byte[54];
            byte[] leftover = { 0x41, 0x00, 0x01, 0xF1, 0xF1, 0x01, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1, 0xF1 };
            System.Array.Copy(leftover, record, leftover.Length);
            record[0x32] = 228;
            record[0x34] = 103;

            // Behind two bytes: offset 0 means "no block" to the reader.
            byte[] file = new byte[2 + record.Length];
            System.Array.Copy(record, 0, file, 2, record.Length);

            List<UWLevel.MapNote> read = UWLevel.ParseMapNotes(file, 2, file.Length);

            ExpectBool("map note block: a note the original wrote comes back byte for byte",
                read.Count == 1 && read[0].Text == "A" && SameRecord(UWSaveCodec.BuildMapNoteBlock(read), record), true);

            UWLevel.MapNote changed = read[0];
            changed.Text = "AB";
            read[0] = changed;
            byte[] changedBlock = UWSaveCodec.BuildMapNoteBlock(read);

            ExpectBool("map note block: a changed text is written clean after its zero",
                changedBlock[0] == 0x41 && changedBlock[1] == 0x42 && changedBlock[2] == 0 && changedBlock[3] == 0 && changedBlock[0x32] == 228, true);
        }

        private static bool SameRecord(byte[] left, byte[] right)
        {
            if (left == null || left.Length != right.Length)
                return false;

            for (int at = 0; at < left.Length; at++)
                if (left[at] != right[at])
                    return false;

            return true;
        }

        /// <summary>The composed tiles and the original's mark on the real parchment, palette and
        /// BUTTONS.GR, against the loops of the map's tile composition and mark drawing, written out here.</summary>
        private static void CheckAutomapViewData(DataImport data)
        {
            Check.Group("Automap view on the data (UWAutomapView - cleanup step 5.11)");

            UWTexture parchment = data.GameData.Textures.BitmapFiles[UWTexture.TextureTypes.BLNKMAP];
            UWPalette palette = parchment.Palettes.GetPalette(parchment.MainPaletteIndex);
            uint seed = UWProgramRun.MapSeedFrom(4711);
            System.Random random = new System.Random(5);
            byte[] automap = new byte[64 * 64];

            // Every tile type and display, discovered or not, at random.
            for (int at = 0; at < automap.Length; at++)
                automap[at] = (byte)random.Next(256);

            byte[] paintedPixels = new byte[UWAutomapView.BufferLength];

            UWAutomapView.PaintTiles(paintedPixels, parchment.PaletteIndices, palette, automap,
                (x, y, use) => UWAutomapView.Random(seed, 4, x, y, use), null, UWGame.Uw1);

            // The old loop, Color32 as four bytes, row 0 at the bottom.
            byte[] screen = (byte[])parchment.PaletteIndices.Clone();

            UWAutomapPainter.Paint(screen, automap, (x, y, use) => UWAutomapView.Random(seed, 4, x, y, use), UWGame.Uw1);

            byte[] old = new byte[UWAutomapView.BufferLength];
            int size = 64 * 3;
            int painted = 0;

            for (int y = 0; y < size; y++)
            {
                int row = (UWAutomapPainter.ScreenHeight - 1 - (y + UWAutomapPainter.CellBottom)) * UWAutomapPainter.ScreenWidth;

                for (int x = 0; x < size; x++)
                {
                    int at = row + x + UWAutomapPainter.CellLeft;
                    byte index = screen[at];

                    if (index == parchment.PaletteIndices[at])
                        continue;

                    UWColor32 colour = palette.GetUWColor(index);
                    int outIndex = ((y * size) + x) * 4;

                    old[outIndex] = colour.R;
                    old[outIndex + 1] = colour.G;
                    old[outIndex + 2] = colour.B;
                    old[outIndex + 3] = 255;
                    painted++;
                }
            }

            ExpectBool("map view data: something was painted", painted > 1000, true);
            ExpectBool("map view data: the tiles byte for byte as UWHudMap.fComposeMapTiles made them", SameBytes(paintedPixels, old), true);

            // The mark (BUTTONS.GR 0x3F in palette 1) on tile 20/30, against the mark loop written out here.
            byte[] markBuffer = new byte[UWAutomapView.BufferLength];

            ExpectBool("map view data: the original's mark is found", UWAutomapView.DrawPlayerMark(markBuffer, 20, 30, data.GameData), true);

            UWTexture mark = data.GameData.Textures.GetTextureByType(UWTexture.TextureTypes.BUTTONS, 0x3F);
            byte[] indices = mark.GetMainPaletteIndices();
            UWPalette mapPalette = data.GameData.Palettes.GetPalette(1);
            byte[] oldMark = new byte[UWAutomapView.BufferLength];
            int left = (20 * 3) + (3 / 2) - 1;
            int bottom = 30 * 3;

            for (int row = 0; row < mark.Height; row++)
            {
                for (int column = 0; column < mark.Width; column++)
                {
                    int at = (row * mark.Width) + column;

                    if (indices[at] == 0)
                        continue;

                    byte[] rgb = mapPalette.GetRGB(indices[at]);
                    int outIndex = (((bottom + (mark.Height - 1 - row)) * size) + left + column) * 4;

                    oldMark[outIndex] = rgb[0];
                    oldMark[outIndex + 1] = rgb[1];
                    oldMark[outIndex + 2] = rgb[2];
                    oldMark[outIndex + 3] = 255;
                }
            }

            ExpectBool("map view data: the mark byte for byte as fDrawOriginalPlayerMark drew it", SameBytes(markBuffer, oldMark), true);

            // Compose: level 1 with and without the mark differ only where the mark is.
            byte[] with = new byte[UWAutomapView.BufferLength];
            byte[] without = new byte[UWAutomapView.BufferLength];

            UWAutomapView.Compose(with, data.GameData, data.Session.World.Levels[0], 0, seed, null, true, 20, 30);
            UWAutomapView.Compose(without, data.GameData, data.Session.World.Levels[0], 0, seed, null, false, 0, 0);

            int differ = 0;

            for (int at = 0; at < with.Length; at++)
            {
                if (with[at] != without[at])
                    differ++;
            }

            ExpectBool("map view data: the mark changes only a few pixels", differ > 0 && differ <= mark.Width * mark.Height * 4, true);
        }
    }
}
