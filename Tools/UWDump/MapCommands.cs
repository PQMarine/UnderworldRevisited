using System;
using System.Collections.Generic;
using System.IO;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// The pictures: a level's automap (the values and, with --png, an image) and a top view of
    /// every level with doors, teleports and searched objects in colour. The colours are for
    /// comparison only, not the original's. The PNGs are written bottom-up
    /// (so tile 0/0 is at the bottom left, X to the right, Y upwards - as in the tile numbering
    /// of the other commands).
    /// </summary>
    public static partial class Program
    {
        private const int AutomapPixelsPerTile = 6;

        private const int MapPixelsPerTile = 8;

        private struct Rgba
        {
            public byte R;
            public byte G;
            public byte B;
            public byte A;

            public Rgba(byte r, byte g, byte b, byte a)
            {
                R = r;
                G = g;
                B = b;
                A = a;
            }
        }

        private static readonly Rgba s_mapSolid = new Rgba(18, 18, 22, 255);
        private static readonly Rgba s_mapDoor = new Rgba(80, 140, 255, 255);
        private static readonly Rgba s_mapTeleport = new Rgba(60, 220, 120, 255);
        private static readonly Rgba s_mapHighlight = new Rgba(255, 60, 40, 255);
        private static readonly Rgba s_mapGrid = new Rgba(0, 0, 0, 60);

        // ------------------------------------------------------------------ automap

        /// <summary>
        /// The automap of a level (1 by default): how often each value of the low nibble (tile
        /// type) and the high nibble (display kind) occurs - the test of the interpretation of
        /// uw-formats.txt 4.7 - and with --png the map as a picture. The pristine data holds an
        /// undiscovered map; --save reads a save game's.
        /// </summary>
        private static int PrintAutomap(DumpContext context, List<string> args)
        {
            string png = TakeOption(args, "--png");
            UWLevel level = Level(context, Argument(args, 0, 1));

            if (level == null)
                return 4;

            Console.WriteLine("Savegame: " + (context.SavePath ?? "none, the pristine world"));
            Console.WriteLine("Level " + level.LevelNumber);

            if (level.AutomapTiles == null)
            {
                // DATA\LEV.ARK holds none; the original makes one when the level is entered.
                Console.Error.WriteLine("No automap for level " + level.LevelNumber
                    + " in this LEV.ARK - the pristine data has none; read a save game with --save <SAVEn folder>.");

                return 4;
            }

            int[] lowCount = new int[16];
            int[] highCount = new int[16];

            foreach (byte tile in level.AutomapTiles)
            {
                lowCount[tile & 0xF]++;
                highCount[(tile >> 4) & 0xF]++;
            }

            Console.WriteLine();
            Console.WriteLine("Low nibble (tile type):");

            for (int at = 0; at < 16; at++)
            {
                if (lowCount[at] > 0)
                    Console.WriteLine(string.Format("  {0,2} = {1}", at, lowCount[at]));
            }

            Console.WriteLine();
            Console.WriteLine("High nibble (display):");

            for (int at = 0; at < 16; at++)
            {
                if (highCount[at] > 0)
                    Console.WriteLine(string.Format("  {0,2} = {1}", at, highCount[at]));
            }

            if (png != null)
            {
                WriteAutomap(level, png);
                Console.WriteLine();
                Console.WriteLine("Picture in " + png);
            }

            return 0;
        }

        private static void WriteAutomap(UWLevel level, string path)
        {
            const int Tiles = UWWorldScale.TilesPerAxis;
            int size = Tiles * AutomapPixelsPerTile;
            Rgba[] pixels = new Rgba[size * size];

            for (int tileY = 0; tileY < Tiles; tileY++)
            {
                for (int tileX = 0; tileX < Tiles; tileX++)
                {
                    Rgba colour = AutomapColour(level.AutomapTiles[(tileY * Tiles) + tileX]);

                    Fill(pixels, size, tileX, tileY, AutomapPixelsPerTile, colour);
                }
            }

            PngWriter.Write(path, size, size, ToBytes(pixels), true);
        }

        /// <summary>Colours for comparison only, not those of the original.
        ///
        /// The display values in UW1 are DIFFERENT from those described in uw-formats.txt - that
        /// lists the Underworld 2 version. In UW1: 1 water, 2 lava, 4 door, 9 and 10 bridge,
        /// 12 stairs (per the reference, automaptileinfo).</summary>
        private static Rgba AutomapColour(byte tile)
        {
            int type = tile & 0xF;
            int display = (tile >> 4) & 0xF;

            if (type > 9)
                return new Rgba(0, 0, 0, 255);

            if (display == 1)
                return new Rgba(70, 90, 220, 255);

            if (display == 2)
                return new Rgba(220, 90, 40, 255);

            if (display == 4)
                return new Rgba(200, 60, 60, 255);

            if (display == 12)
                return new Rgba(80, 220, 120, 255);

            if (display == 9 || display == 10)
                return new Rgba(180, 140, 60, 255);

            return type == 0
                ? new Rgba(60, 50, 45, 255)
                : new Rgba(200, 175, 140, 255);
        }

        // ------------------------------------------------------------------ maps

        /// <summary>
        /// A top view of every level as Level01.png to Level09.png in --out: walkable light,
        /// solid dark, the brightness following the floor height; doors blue, teleport traps
        /// green, the --highlight ids red (Tiles listed). A grid line every eight Tiles, so that
        /// coordinates can be counted off. For finding things again in the original - and the
        /// pictures are the original's level layout: never into the repository.
        /// </summary>
        private static int RenderMaps(DumpContext context, List<string> args)
        {
            string outFolder = TakeOption(args, "--out");
            List<int> highlight = new List<int>();
            int at = args.FindIndex(a => string.Equals(a, "--highlight", StringComparison.OrdinalIgnoreCase));

            if (at >= 0)
            {
                args.RemoveAt(at);

                while (at < args.Count && !args[at].StartsWith("--", StringComparison.Ordinal))
                {
                    if (!Parse(args[at], out int id))
                    {
                        Console.Error.WriteLine("Not an object id: " + args[at]);

                        return 1;
                    }

                    highlight.Add(id);
                    args.RemoveAt(at);
                }
            }

            if (outFolder == null)
            {
                Console.Error.WriteLine("Where to? For example: uwdump maprender <path> --out maps --highlight 1");

                return 1;
            }

            Directory.CreateDirectory(outFolder);

            foreach (UWLevel level in context.Data.Session.World.Levels)
            {
                if (level == null || level.TileData == null)
                    continue;

                List<string> found = new List<string>();
                int size = UWWorldScale.TilesPerAxis * MapPixelsPerTile;
                Rgba[] pixels = RenderLevel(level, highlight, found);

                PngWriter.Write(Path.Combine(outFolder, string.Format("Level{0:00}.png", level.LevelNumber)),
                    size, size, ToBytes(pixels), true);

                Console.WriteLine(string.Format("Level {0}: {1}", level.LevelNumber,
                    found.Count == 0 ? "nothing highlighted" : string.Join(", ", found)));
            }

            return 0;
        }

        private static Rgba[] RenderLevel(UWLevel level, List<int> highlight, List<string> found)
        {
            const int Tiles = UWWorldScale.TilesPerAxis;
            int size = Tiles * MapPixelsPerTile;
            Rgba[] pixels = new Rgba[size * size];

            for (int tileY = 0; tileY < Tiles; tileY++)
            {
                for (int tileX = 0; tileX < Tiles; tileX++)
                {
                    UWTile tile = level.GetTile(tileX, tileY);
                    Rgba colour = TileColour(tile);

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null)
                            continue;

                        if (obj.GetCategory() == UWObject.ObjectCategoryEnum.Doors)
                            colour = s_mapDoor;

                        if (obj.ID == UWTrapRules.TeleportTrapId)
                            colour = s_mapTeleport;
                    }

                    foreach (UWObject obj in tile.ObjectsInTile)
                    {
                        if (obj == null || !highlight.Contains(obj.ID))
                            continue;

                        colour = s_mapHighlight;

                        found.Add(string.Format("{0} at {1}/{2}", obj.ID, tileX, tileY));
                    }

                    Fill(pixels, size, tileX, tileY, MapPixelsPerTile, colour);
                }
            }

            DrawGrid(pixels, size);

            return pixels;
        }

        /// <summary>Walkable light, solid dark; brightness follows floor height, so that
        /// different heights within the level can be told apart. Diagonals and slopes slightly
        /// green, so the shape stays recognisable.
        ///
        /// The products are taken in double precision on the float factors: that is what the
        /// editor's version computed under Mono, and in single precision a shade like 220 * 0.7f
        /// rounds up to 154 where the editor's pictures have 153.</summary>
        private static Rgba TileColour(UWTile tile)
        {
            if (tile.TileType == UWTile.TileTypeEnum.solid)
                return s_mapSolid;

            float height = Math.Clamp(tile.FloorHeight / 192f, 0f, 1f);

            byte shade = (byte)(90 + (height * (double)130f));

            bool special = tile.TileType != UWTile.TileTypeEnum.open;

            return special
                ? new Rgba((byte)(shade * (double)0.8f), shade, (byte)(shade * (double)0.7f), 255)
                : new Rgba(shade, shade, (byte)(shade * (double)0.92f), 255);
        }

        /// <summary>One tile's square; the rows start at the bottom (tile 0/0 bottom left).</summary>
        private static void Fill(Rgba[] pixels, int size, int tileX, int tileY, int pixelsPerTile, Rgba colour)
        {
            int baseX = tileX * pixelsPerTile;
            int baseY = tileY * pixelsPerTile;

            for (int y = 0; y < pixelsPerTile; y++)
            {
                for (int x = 0; x < pixelsPerTile; x++)
                    pixels[((baseY + y) * size) + baseX + x] = colour;
            }
        }

        private static void DrawGrid(Rgba[] pixels, int size)
        {
            for (int tile = 0; tile <= UWWorldScale.TilesPerAxis; tile += 8)
            {
                int pixel = Math.Min(size - 1, tile * MapPixelsPerTile);

                for (int at = 0; at < size; at++)
                {
                    pixels[(at * size) + pixel] = Blend(pixels[(at * size) + pixel], s_mapGrid);
                    pixels[(pixel * size) + at] = Blend(pixels[(pixel * size) + at], s_mapGrid);
                }
            }
        }

        /// <summary>The grid's colour over a pixel, in double precision as in TileColour.</summary>
        private static Rgba Blend(Rgba under, Rgba over)
        {
            double alpha = over.A / 255f;

            return new Rgba(
                (byte)((under.R * (1.0 - alpha)) + (over.R * alpha)),
                (byte)((under.G * (1.0 - alpha)) + (over.G * alpha)),
                (byte)((under.B * (1.0 - alpha)) + (over.B * alpha)),
                255);
        }

        private static byte[] ToBytes(Rgba[] pixels)
        {
            byte[] bytes = new byte[pixels.Length * 4];

            for (int at = 0; at < pixels.Length; at++)
            {
                bytes[(at * 4) + 0] = pixels[at].R;
                bytes[(at * 4) + 1] = pixels[at].G;
                bytes[(at * 4) + 2] = pixels[at].B;
                bytes[(at * 4) + 3] = pixels[at].A;
            }

            return bytes;
        }
    }
}
