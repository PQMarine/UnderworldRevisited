using System;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The automap: how far it discovers and how UW.EXE paints it.
    /// </summary>
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// HOW FAR THE AUTOMAP DISCOVERS (UWExplorationRules.IsBrightEnoughToDiscover on the shade of
        /// UWRenderSweep's grid): a drawn cell only below shade 8 of the light level's table with the
        /// doubled distance. In the original, in the dark only the tile walked on is discovered,
        /// with a torch (light level 2) also the ring at distance 1.
        /// </summary>
        private static void CheckMapReveal(DataImport data)
        {
            Check.Group("Map reveal");

            byte[] dark = data.GameData.Shades != null ? data.GameData.Shades.GetShadeTable(0, true) : null;
            byte[] torch = data.GameData.Shades != null ? data.GameData.Shades.GetShadeTable(2, true) : null;
            byte[] bright = data.GameData.Shades != null ? data.GameData.Shades.GetShadeTable(7, true) : null;

            if (dark == null || torch == null || bright == null)
            {
                Fail("map reveal", "SHADES.DAT not loaded");
                return;
            }

            ExpectBool("map reveal: dark, the own tile", IsBright(dark, 0, 0), true);
            ExpectBool("map reveal: dark, not the tile ahead", IsBright(dark, 1, 0), false);
            ExpectBool("map reveal: torch, the tile ahead", IsBright(torch, 1, 0), true);
            ExpectBool("map reveal: torch, diagonal ahead", IsBright(torch, 1, 1), true);
            ExpectBool("map reveal: torch, not two ahead", IsBright(torch, 2, 0), false);
            ExpectBool("map reveal: torch, not two aside", IsBright(torch, 0, 2), false);
            ExpectBool("map reveal: brightest, two ahead", IsBright(bright, 2, 0), true);
            ExpectBool("map reveal: brightest, not three ahead", IsBright(bright, 3, 0), false);

            // THE ORIGINAL'S SWEEP (UWRenderSweep, seg031_121A). Positions in the original's units,
            // the tile centre 128/128.
            UWLevel level = data.Session.World.Levels != null && data.Session.World.Levels.Count > 0 ? data.Session.World.Levels[0] : null;
            UWLevel level6 = data.Session.World.Levels != null && data.Session.World.Levels.Count > 5 ? data.Session.World.Levels[5] : null;

            if (level == null || level6 == null)
            {
                Fail("map reveal", "levels 1 and 6 not loaded");
                return;
            }

            UWRenderSweep sweep = new UWRenderSweep();

            // Level 6, 5/54 looking north with a lantern: ahead the diagonal 5/55 turns its closed back, so the view
            // ends in the own row - and in that row the original discovers the diagonal 4/54 beside the player,
            // whose open side faces him.
            sweep.Run(level6, (5 << 8) | 128, (54 << 8) | 128, 0, torch);
            ExpectInt("map reveal: level 6, 5/54 north, the view ends in the own row", sweep.Depth, 0);
            ExpectBool("map reveal: level 6, 5/54 north, the own tile is drawn", sweep.IsDrawn(0, 0), true);
            ExpectBool("map reveal: level 6, 5/54 north, the diagonal 4/54 beside is drawn", sweep.IsDrawn(0, -1), true);
            ExpectBool("map reveal: level 6, 5/54 north, the rock 6/54 is not", sweep.IsDrawn(0, 1), false);

            // The walled chamber of level 1 (29..34 / 29..34): a solid ring with diagonal corners
            // open to the corridor, the chamber's own corners diagonals open to the inside. Seen
            // from the corridor corner 28/35 looking south in the brightest light (right is west,
            // so east is a negative column), nothing of the chamber may show.
            sweep.Run(level, (28 << 8) | 128, (35 << 8) | 128, 0x8000, bright);
            ExpectBool("map reveal: level 1 chamber, the corridor ahead is drawn", sweep.IsDrawn(4, 0), true);
            ExpectBool("map reveal: level 1 chamber, the ring's diagonal corner is drawn", sweep.IsDrawn(1, -1), true);
            ExpectBool("map reveal: level 1 chamber, not the chamber's diagonal 30/33", sweep.IsDrawn(2, -2), false);
            ExpectBool("map reveal: level 1 chamber, not the chamber 31/32", sweep.IsDrawn(3, -3), false);
            ExpectBool("map reveal: level 1 chamber, not the chamber 30/31", sweep.IsDrawn(4, -2), false);

            // The dark run from the start of level 1: straight north from 32/2 to 32/10, the original discovers
            // from y 6 on only x 32. Replayed in steps of 4 fine units on an empty map, the sweep matches all 4096 bytes
            // of the original's save; here the corridor part of it.
            level.EnsureAutomap();

            byte[] kept = (byte[])level.AutomapTiles.Clone();

            Array.Clear(level.AutomapTiles, 0, level.AutomapTiles.Length);

            for (int sweepY = (2 << 8) | 128; sweepY <= ((10 << 8) | 191); sweepY += 4)
            {
                sweep.Run(level, (32 << 8) | 128, sweepY, 0, dark);
                UWExplorationRules.EvaluateSweep(level, sweep, (x, y) => 0);
            }

            string discovered = string.Empty;

            for (int y = 6; y <= 10; y++)
            {
                for (int x = 28; x <= 36; x++)
                {
                    byte tileByte = level.AutomapTiles[(y * 64) + x];

                    if (tileByte != 0 && (tileByte & 0xF) < 0xA)
                        discovered += x + "/" + y + " ";
                }
            }

            Array.Copy(kept, level.AutomapTiles, kept.Length);
            const string DarkRunExpected = "32/6 32/7 32/8 32/9 32/10";

            if (discovered.Trim() == DarkRunExpected)
                Pass("map reveal: the dark run discovers only the corridor walked", DarkRunExpected);
            else
                Fail("map reveal: the dark run discovers only the corridor walked",
                    "got " + discovered.Trim() + ", expected " + DarkRunExpected);
        }

        /// <summary>The shade test for one cell of the grid, the shades alone (no level: the sweep
        /// draws nothing, its shade grid is filled all the same).</summary>
        private static bool IsBright(byte[] shadeTable, int row, int column)
        {
            UWRenderSweep sweep = new UWRenderSweep();

            sweep.Run(null, 0, 0, 0, shadeTable);

            return UWExplorationRules.IsBrightEnoughToDiscover(sweep.GetShade(row, column));
        }

        /// <summary>
        /// THE MAP IS PAINTED AS UW.EXE PAINTS IT (UWAutomapPainter, ovr092_1E5 and helpers):
        /// on palette indices, each pixel the parchment plus a step. With every random value at
        /// 16383: floor +3, a wall border or a diagonal's wall pixel +7, a border towards
        /// undiscovered open floor +2, a corner +4 per step. A tile's cell starts at (3x + 7, 3y + 4) from
        /// the bottom of the 320x200 screen.
        /// </summary>
        private static void CheckMapPainter()
        {
            Check.Group("Map painting");

            // One open tile at 10/10, undiscovered open floor north of it, nothing elsewhere.
            byte[] automap = new byte[64 * 64];
            automap[(10 * 64) + 10] = 0x01;
            automap[(11 * 64) + 10] = 0x0B;

            byte[] screen = Paint(automap);

            ExpectInt("map paint: floor is parchment +2..4", ScreenAt(screen, 38, 35), 3);
            ExpectInt("map paint: border towards undiscovered floor +0..3", ScreenAt(screen, 38, 37), 2);
            ExpectInt("map paint: border towards a wall +6..7", ScreenAt(screen, 40, 35), 7);
            // A lone tile: north+east AND east+south both step the north-east corner, so twice.
            ExpectInt("map paint: north-east corner stepped twice", ScreenAt(screen, 40, 37), 8);
            ExpectInt("map paint: south-west corner stepped twice", ScreenAt(screen, 36, 33), 8);
            ExpectInt("map paint: no south-east corner (the original's offset)", ScreenAt(screen, 40, 33), 0);

            // Two diagonals side by side: open SE at 10/10, open NW at 11/10. No border between
            // them, and both solid halves stay parchment - no knob.
            automap = new byte[64 * 64];
            automap[(10 * 64) + 10] = 0x02;
            automap[(10 * 64) + 11] = 0x05;
            screen = Paint(automap);

            ExpectInt("map paint: SE diagonal, wall pixel on the diagonal", ScreenAt(screen, 37, 34), 7);
            ExpectInt("map paint: SE diagonal, its solid corner untouched", ScreenAt(screen, 37, 36), 0);
            ExpectInt("map paint: NW diagonal, its solid corner untouched", ScreenAt(screen, 42, 34), 0);
            ExpectInt("map paint: SE diagonal, no west border", ScreenAt(screen, 36, 35), 0);
            ExpectInt("map paint: SE diagonal, south border", ScreenAt(screen, 38, 33), 7);
        }

        private static byte[] Paint(byte[] automap)
        {
            byte[] screen = new byte[UWAutomapPainter.ScreenWidth * UWAutomapPainter.ScreenHeight];

            UWAutomapPainter.Paint(screen, automap, (x, y, use) => 16383, UWGame.Uw1);

            return screen;
        }

        /// <summary>
        /// THE SECOND GAME'S MAP SCREEN (UWAutomapScreenUw2, uw2 ui/AUTOMAP.C): what a click means, the
        /// gem's regions with the swap of 6 and 7, and that the arrows stay in the world. Points worked by
        /// hand from ManageDungeonMap and true_gem_region; y from the bottom.
        /// </summary>
        private static void CheckMapScreenUw2()
        {
            Check.Group("Map screen, second game");

            ExpectMapClick("close", 0x100, 0x20, UWAutomapScreenUw2.ClickEnum.Close, -1);
            ExpectMapClick("eraser", 0x100, 0x40, UWAutomapScreenUw2.ClickEnum.Erase, -1);
            ExpectMapClick("upper corner", 0x120, 0xB0, UWAutomapScreenUw2.ClickEnum.PreviousLevel, -1);
            ExpectMapClick("lower corner", 0x120, 0x10, UWAutomapScreenUw2.ClickEnum.NextLevel, -1);
            ExpectMapClick("the map", 10, 10, UWAutomapScreenUw2.ClickEnum.Note, -1);
            ExpectMapClick("left of the pen's reach", -1, 10, UWAutomapScreenUw2.ClickEnum.None, -1);
            ExpectMapClick("over the top row", 10, 0xC8, UWAutomapScreenUw2.ClickEnum.None, -1);
            ExpectMapClick("gem, middle", 0x116, 0x77, UWAutomapScreenUw2.ClickEnum.Gem, 0);
            ExpectMapClick("gem, top", 0x113, 0x90, UWAutomapScreenUw2.ClickEnum.Gem, 1);
            ExpectMapClick("gem, left: region 7 is world 6", 0x100, 0x77, UWAutomapScreenUw2.ClickEnum.Gem, 6);

            ExpectInt("map screen: up stops at the world's first level", UWAutomapScreenUw2.Previous(9), 9);
            ExpectInt("map screen: up one level", UWAutomapScreenUw2.Previous(10), 9);
            ExpectInt("map screen: down one level", UWAutomapScreenUw2.Next(7), 8);
            ExpectInt("map screen: down stops at the world's last level", UWAutomapScreenUw2.Next(8), 8);
            ExpectInt("map screen: the same depth in another world", UWAutomapScreenUw2.InWorld(10, 3), 26);
            ExpectInt("map screen: Britannia is the gem's middle", UWAutomapScreenUw2.FacetOf(1), UWClassicLayoutUw2.Map.MiddleFacet);
            ExpectInt("map screen: the second world is facet 0", UWAutomapScreenUw2.FacetOf(9), 0);
            ExpectInt("map screen: the number within the world", UWAutomapScreenUw2.NumberInWorld(16), 8);
            ExpectBool("map screen: the first scrap slot has no map", UWAutomapScreenUw2.HasMap(UWAutomapScreenUw2.FirstScrapLevel), false);
            ExpectBool("map screen: no level 80", UWAutomapScreenUw2.HasMap(UWAutomapScreenUw2.LevelCount), false);
        }

        /// <summary>
        /// THE SECOND GAME'S AUTOMAP THAT CAN BE OFF AND ITS SCRAPS (UWAutomapStateUw2): the flag and map_scrap
        /// through a trap, the Void and a known tile, map_section's sections and update_map_scraps. Values worked
        /// by hand from uw2 ui/AUTOMAP.C.
        /// </summary>
        private static void CheckMapStateUw2()
        {
            Check.Group("Map state, second game");

            UWPlayerRecordUw2 file = UWPlayerRecordUw2.NewWithoutSave();

            ExpectBool("map state: on from the start", file.Automap.IsOn, true);
            ExpectInt("map state: on, the map opens on the player's level", file.Automap.OpeningLevel(5), 5);

            file.Automap.StopByTrap(12);
            ExpectBool("map state: a trap stops it", file.Automap.IsOn, false);
            ExpectInt("map state: off, the map opens on the level left", file.Automap.OpeningLevel(30), 12);

            file.Automap.StopByTrap(13);
            ExpectInt("map state: a second trap keeps the level", file.Automap.OpeningLevel(30), 12);

            file.Automap.LeaveMap(15);
            ExpectInt("map state: off, the level last shown", file.Automap.OpeningLevel(30), 15);

            file.Automap.OpenOnScrap(51);
            ExpectInt("map state: a scrap's level overrides", file.Automap.OpeningLevel(30), 51);
            ExpectInt("map state: the switch is taken back", file.Automap.OpeningLevel(30), 51);

            file.Automap.EnterTile(0x0B);
            ExpectBool("map state: a tile only seen does nothing", file.Automap.IsOn, false);
            file.Automap.EnterTile(0x00);
            ExpectBool("map state: an empty tile does nothing", file.Automap.IsOn, false);
            file.Automap.EnterTile(0x41);
            ExpectBool("map state: a known tile starts it", file.Automap.IsOn, true);

            file.Automap.ChangeLevel(64, 65);
            ExpectBool("map state: arriving in the Void stops it", file.Automap.IsOn, false);
            file.Automap.ChangeLevel(65, 66);
            ExpectBool("map state: on inside the Void it stays off", file.Automap.IsOn, false);
            file.Automap.ChangeLevel(66, 3);
            ExpectBool("map state: leaving the Void gives it back", file.Automap.IsOn, true);

            ExpectInt("map section: the middle", UWAutomapStateUw2.Section(0, 0), 0);
            ExpectInt("map section: nine out is the middle", UWAutomapStateUw2.Section(9, 0), 0);
            ExpectInt("map section: east", UWAutomapStateUw2.Section(10, 0), 1);
            ExpectInt("map section: north", UWAutomapStateUw2.Section(0, 10), 2);
            ExpectInt("map section: north-east", UWAutomapStateUw2.Section(10, 10), 1);
            ExpectInt("map section: west", UWAutomapStateUw2.Section(-10, 0), 4);
            ExpectInt("map section: south", UWAutomapStateUw2.Section(0, -10), 6);
            ExpectInt("map section: south-east", UWAutomapStateUw2.Section(10, -10), 7);

            byte[] scrap = new byte[0x1000];

            scrap[(32 * 64) + 32] = 0x41;
            scrap[(32 * 64) + 45] = 0x41;
            scrap[(32 * 64) + 46] = 0x02;
            scrap[(32 * 64) + 47] = 0x07;

            byte[] shown = UWAutomapStateUw2.ScrapShown(scrap, 1);

            ExpectInt("map scrap: in the section as it is", shown[(32 * 64) + 32], 0x41);
            ExpectInt("map scrap: outside, type 1 turns unseen", shown[(32 * 64) + 45], 0x4B);
            ExpectInt("map scrap: outside, the OR makes type 2 0xE", shown[(32 * 64) + 46], 0x0E);
            ExpectInt("map scrap: outside, type 7 ORed with 0xB", shown[(32 * 64) + 47], 0x0F);
            ExpectInt("map scrap: outside, an empty tile turns 0xA", shown[(10 * 64) + 10], 0x0A);

            byte[] level = new byte[0x1000];

            level[(32 * 64) + 33] = 0x11;
            scrap[(32 * 64) + 33] = 0x12;
            level[(32 * 64) + 34] = 0x0B;
            scrap[(32 * 64) + 34] = 0x03;

            System.Collections.Generic.List<UWLevel.MapNote> notes = new System.Collections.Generic.List<UWLevel.MapNote>
            {
                new UWLevel.MapNote { Text = "IN", X = (32 * 3) + 10, Y = (32 * 3) + 7 },
                new UWLevel.MapNote { Text = "OUT", X = (45 * 3) + 10, Y = (32 * 3) + 7 }
            };
            System.Collections.Generic.List<UWLevel.MapNote> into = new System.Collections.Generic.List<UWLevel.MapNote>();

            // Level 51: 7 a tile. 63 rows of 62 tiles, less the one the level knows: 3905 tiles.
            int experience = UWAutomapStateUw2.CopyScrap(scrap, notes, 1, 51, level, into);

            ExpectInt("map scrap: a twentieth of the tiles' worth", experience, 3905 * 7 / 20);
            ExpectInt("map scrap: a new tile comes over", level[(32 * 64) + 32], 0x41);
            ExpectInt("map scrap: a known tile stays", level[(32 * 64) + 33], 0x11);
            ExpectInt("map scrap: a seen tile takes what the scrap knows", level[(32 * 64) + 34], 0x03);
            ExpectInt("map scrap: only the note in the section", into.Count, 1);
            ExpectBool("map scrap: that note", into[0].Text == "IN", true);
        }

        private static void ExpectMapClick(string name, int x, int y, UWAutomapScreenUw2.ClickEnum click, int gem)
        {
            ExpectInt("map screen click: " + name, (int)UWAutomapScreenUw2.ClickAt(x, y, out int clickedGem), (int)click);
            ExpectInt("map screen gem: " + name, clickedGem, gem);
        }

        /// <summary>A pixel of the painted screen, y from the bottom as the painter counts.</summary>
        private static int ScreenAt(byte[] screen, int x, int y)
        {
            return screen[((UWAutomapPainter.ScreenHeight - 1 - y) * UWAutomapPainter.ScreenWidth) + x];
        }
    }
}
