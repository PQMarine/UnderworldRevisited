#nullable enable

using System.IO;

namespace UWDataImport.UWData
{
    /// <summary>
    /// The colour translation tables from "xfer.dat" (uw-formats.txt 3.9). Certain colour indices
    /// do NOT overwrite the background, but tint it instead - that is how fog and
    /// ghosts become translucent and fire glows through.
    ///
    /// The method: the colour index of the pixel being drawn selects the table, the colour index
    /// of the existing background pixel is the index into it, and the value stored there
    /// replaces the background pixel.
    ///
    /// LOCATION OF THE TABLES, measured on the file: the docs name five tables
    /// of 0x80 bytes starting at 0x80 - that does not fit. XFER.DAT is 1536 bytes, so exactly
    /// SIX tables of 256 bytes starting at 0. Both readings were checked by applying each to palette
    /// 0 and comparing the mean target colour with the mean source colour.
    /// Six times 256 yields six clearly distinct directions, five times 128
    /// on the other hand mush (two practically identical tables, several without any identity mapping):
    ///
    ///   Table 0 @0x000  (106,94,74) -> ( 64, 55, 44)   darker    -> black
    ///   Table 1 @0x100  (106,94,74) -> (135,124, 97)   brighter  -> white
    ///   Table 2 @0x200  (106,94,74) -> (124, 70, 49)   towards red
    ///   Table 3 @0x300  (106,94,74) -> ( 76,114, 50)   towards green
    ///   Table 4 @0x400  (106,94,74) -> ( 68, 72,102)   towards blue
    ///   Table 5 @0x500  (106,94,74) -> (100, 24, 20)   towards dark red
    ///
    /// WHICH COLOUR INDEX TRIGGERS WHICH TABLE is established by measurement in the game and
    /// not taken from the docs. Their statement (0xF0 red, 0xF4 blue, 0xF8 green, white and
    /// black "????") did not survive any check: 0xF0 to 0xFA are ordinary dark colours in
    /// palette 0, and NO creature image of the game uses them. Counted
    /// over the auxiliary palettes of all CR??PAGE files, of the high indices
    /// exactly two occur, 0xFB and 0xFC, and both are conspicuous marker colours
    /// in the palette (100/88/168 and 112/28/64).
    ///
    /// The two pieces of evidence come from the game:
    ///
    ///   0xFC -> table 1: the fog cloud (object 449) consists only of this index and is
    ///           grey-white in the original (level 3 at tile 41/51).
    ///           The same applies to the ordinary ghost (object 97, auxiliary palette 0).
    ///
    ///   0xFB -> table 0: the dread spirit (object 113, auxiliary palette 3). Without 0xFB as
    ///           a blend colour the plain palette colour 100/88/168 would come out, a light violet.
    ///           In the original it is DARKER than the ordinary ghost - and table 0
    ///           is the only one that darkens the background.
    ///
    /// Together that is an ascending sequence from 0xFB. 0xFD (garish green 12/252/12,
    /// also a marker colour) would then be table 2 - not evidenced anywhere and therefore
    /// not entered either: a pixel that is wrongly translucent stands out, one that is
    /// wrongly opaque does not.
    ///
    /// ABOUT THE REFERENCE: for uw1, UnderworldGodot maps 0xFB to row 1 and 0xFC to row 2
    /// (viewport_combination.gdshader), i.e. shifted by one against our measurement. Its
    /// own comment in the same file, however, says "0 = shadows(251)" and
    /// thereby contradicts its own code. We stick with what can be seen in the game.
    /// </summary>
    public class UWTransparencyTables
    {
        public enum FadeTable
        {
            Black = 0,
            White = 1,
            Red = 2,
            Green = 3,
            Blue = 4,
            DarkRed = 5
        }

        /// <summary>Evidenced in the game: the dread spirit consists only of this index and
        /// darkens in the original.</summary>
        public const int FadeToShadowIndex = 0xFB;

        /// <summary>Evidenced in the game: the fog cloud consists only of this index and is
        /// grey-white in the original.</summary>
        public const int FadeToWhiteIndex = 0xFC;

        private const int TableSize = 256;

        private const int FirstTableOffset = 0;

        private const int TableCount = 6;

        /// <summary>The second game's file holds five tables (0x500 bytes, all it reads; Underworld
        /// Exhumed uw2 map/LIGHTING.C:94); the sixth row stays the identity.</summary>
        public const int Uw2TableCount = 5;

        /// <summary>The first colour that names a table: the first game's 0xFB, the second's 0xF9 - its
        /// translucent writer takes colour - 0xF9 as the table (uw2 gfx/SCALEBM.ASM:22, :595; uw1's
        /// 0xFB, uw1 gfx/SCALEBM.ASM:22). Its shadows are 0xFD, table 4, the first game's table 0
        /// (uw1 SCALEBM.ASM:540: "table 0 and 1 (UW2 tables 4 and 3)").</summary>
        public const int Uw1FirstFadeIndex = 0xFB;

        public const int Uw2FirstFadeIndex = 0xF9;

        private readonly byte[][] _tables = new byte[TableCount][];

        /// <summary>The game the tables belong to: it decides which colours name one.</summary>
        private readonly UWGame _game;

        public bool IsLoaded { get; private set; }

        /// <summary>The tables of either game (UW2 plan phase 2 step 3, the session's third test: the
        /// second game's creatures had pink shadows - its file of five tables was refused for not
        /// holding six, and its shadow colour 0xFD was drawn as itself).</summary>
        public UWTransparencyTables(string dataPath, UWGame game)
        {
            _game = game;

            string file = Path.Combine(dataPath, "XFER.DAT");
            int count = game == UWGame.Uw2 ? Uw2TableCount : TableCount;

            if (!File.Exists(file))
                return;

            byte[] data = File.ReadAllBytes(file);

            if (data.Length < FirstTableOffset + (count * TableSize))
                return;

            for (int table = 0; table < count; table++)
            {
                _tables[table] = new byte[TableSize];

                System.Array.Copy(data, FirstTableOffset + (table * TableSize),
                    _tables[table], 0, TableSize);
            }

            IsLoaded = true;
        }

        /// <summary>Whether this colour index tints the background instead of
        /// overwriting it.</summary>
        public bool IsFadeIndex(int colourIndex)
        {
            FadeTable table;

            return TryGetFadeTable(colourIndex, out table);
        }

        public bool TryGetFadeTable(int colourIndex, out FadeTable table)
        {
            // The second game: every colour from 0xF9 names its table (the names of FadeTable are the
            // first game's tables'; its shadow is table 4).
            if (_game == UWGame.Uw2)
            {
                table = (FadeTable)(colourIndex - Uw2FirstFadeIndex);

                return colourIndex >= Uw2FirstFadeIndex && colourIndex < Uw2FirstFadeIndex + Uw2TableCount;
            }

            switch (colourIndex)
            {
                case FadeToShadowIndex:
                    table = FadeTable.Black;
                    return true;

                case FadeToWhiteIndex:
                    table = FadeTable.White;
                    return true;

                default:
                    table = FadeTable.White;
                    return false;
            }
        }

        /// <summary>Replacement colour: table selects the table, backgroundColourIndex is
        /// the index into it.</summary>
        public byte Apply(FadeTable table, int backgroundColourIndex)
        {
            int tableIndex = (int)table;

            if (!IsLoaded || tableIndex < 0 || tableIndex >= TableCount || _tables[tableIndex] == null
                || backgroundColourIndex < 0 || backgroundColourIndex >= TableSize)
                return (byte)backgroundColourIndex;

            return _tables[tableIndex][backgroundColourIndex];
        }

        /// <summary>How many tables the file holds.</summary>
        public static int Count => TableCount;

        /// <summary>Cells per colour axis of the inverse lookup: the VGA's six bits, the precision
        /// the palette itself has.</summary>
        public const int InverseLookupSize = 64;

        /// <summary>
        /// THE PICTURE BACK TO ITS INDICES, for applying a table the way the original does
        /// (the smoke, made of 0xFC only, is better to see this way). The original draws into an 8-bit frame: the pixel behind a translucent
        /// one IS a palette index, and the table replaces it. A modern renderer holds colours
        /// there - but in the palette renderer every one of them is some palette colour, so the
        /// index can be recovered: this cube maps every colour (six bits per channel, red along
        /// x, green along y, blue along z) to the nearest of colours, index 0 left out (it is
        /// the transparency marker; black is index 1). The screen buffer may hold the colour with
        /// less precision than eight bits, which is why the cube holds the NEAREST index for
        /// every cell and not only the exact ones.
        /// </summary>
        public static byte[] BuildInverseLookup(UWColor32[] colours)
        {
            int size = InverseLookupSize;
            byte[] cube = new byte[size * size * size];

            if (colours.Length < 2)
                return cube;

            int count = System.Math.Min(colours.Length, TableSize);

            // The palette in cell units (0..63), scaled by 4 to stay in integers.
            int[] r = new int[count];
            int[] g = new int[count];
            int[] b = new int[count];

            for (int i = 1; i < count; i++)
            {
                r[i] = (colours[i].R * (size - 1) * 4 + 127) / 255;
                g[i] = (colours[i].G * (size - 1) * 4 + 127) / 255;
                b[i] = (colours[i].B * (size - 1) * 4 + 127) / 255;
            }

            for (int z = 0; z < size; z++)
            {
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        int best = 1;
                        int bestDistance = int.MaxValue;

                        for (int i = 1; i < count; i++)
                        {
                            int dr = r[i] - (x * 4);
                            int dg = g[i] - (y * 4);
                            int db = b[i] - (z * 4);
                            int distance = (dr * dr) + (dg * dg) + (db * db);

                            if (distance < bestDistance)
                            {
                                bestDistance = distance;
                                best = i;
                            }
                        }

                        cube[x + (y * size) + (z * size * size)] = (byte)best;
                    }
                }
            }

            return cube;
        }

        /// <summary>
        /// Expresses a table as an ordinary alpha blend:
        ///
        ///   result = layer colour * opacity + background * (1 - opacity)
        ///
        /// This is exactly the approach uw-formats.txt suggests for modern systems that no
        /// longer draw through a palette. It is computed as a linear least-squares fit
        /// over all 256 entries: plotting the target colour against the source colour
        /// per colour channel, the slope is (1 - opacity) and the intercept is
        /// layer colour * opacity. Together they give the values sought, without
        /// anything having to be guessed.
        /// </summary>
        public bool TryGetBlend(FadeTable table, UWPalette palette, out UWColor32 colour, out float alpha)
        {
            colour = default;
            alpha = 0f;

            int tableIndex = (int)table;

            if (!IsLoaded || palette == null || tableIndex < 0 || tableIndex >= TableCount)
                return false;

            double[] slope = new double[3];
            double[] intercept = new double[3];

            for (int channel = 0; channel < 3; channel++)
            {
                double sumX = 0, sumY = 0, sumXX = 0, sumXY = 0;

                for (int i = 0; i < TableSize; i++)
                {
                    double x = Channel(palette.GetUWColor(i), channel);
                    double y = Channel(palette.GetUWColor(_tables[tableIndex][i]), channel);

                    sumX += x;
                    sumY += y;
                    sumXX += x * x;
                    sumXY += x * y;
                }

                double denominator = (TableSize * sumXX) - (sumX * sumX);

                if (System.Math.Abs(denominator) < 1e-6)
                    return false;

                slope[channel] = ((TableSize * sumXY) - (sumX * sumY)) / denominator;
                intercept[channel] = (sumY - (slope[channel] * sumX)) / TableSize;
            }

            // One opacity for all three channels: the layer is one colour with one
            // opacity, not three separate ones.
            double blendAlpha = 1.0 - ((slope[0] + slope[1] + slope[2]) / 3.0);

            if (blendAlpha <= 0.001)
                return false;

            alpha = (float)System.Math.Min(1.0, blendAlpha);

            colour = new UWColor32
            {
                R = ClampByte(intercept[0] / blendAlpha),
                G = ClampByte(intercept[1] / blendAlpha),
                B = ClampByte(intercept[2] / blendAlpha),
                A = 255
            };

            return true;
        }

        private static double Channel(UWColor32 colour, int channel)
        {
            if (channel == 0)
                return colour.R;

            return channel == 1 ? colour.G : colour.B;
        }

        private static byte ClampByte(double value)
        {
            if (value < 0)
                return 0;

            if (value > 255)
                return 255;

            return (byte)value;
        }
    }
}
