#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// WHERE A NEW GAME STARTS, AS THE PROGRAM SAYS (for the randomizer of the
    /// Underworld Editor (Avalonia), whose "Mark as start" writes it there): the original's main
    /// menu calls player_setup(0x20, 2, 1) after making the character (Exhumed ui/MAINMENU.C), compiled as
    ///
    ///   6A 01        push 1      (how)
    ///   6A yy        push y      (2)
    ///   6A xx        push x      (0x20)
    ///   9A D1 06 48 00  call far player_setup (0048:06D1)
    ///   83 C4 06     add sp, 6
    ///
    /// The square is read from those pushes - only where the pattern stands exactly once in the program,
    /// else none. The call's target is part of the pattern: the GOG program holds a second call of the same
    /// shape (push 1, 0x40, 0x40, call far 00C0:0005 at 0x7F967) to another routine; a randomizer changes
    /// the pushes, never the target. A rule set that changes story.start still wins over the program
    /// (UWCharacterGeneration). The first
    /// game only: the second keeps its start in its profile (UWGameProfileUw2).
    /// </summary>
    public static class UWStartSquare
    {
        /// <summary>The square of the first game's unchanged program.</summary>
        public const int OriginalX = 0x20;

        public const int OriginalY = 2;

        /// <summary>player_setup's far address as the call holds it (offset 06D1, segment 0048).</summary>
        private static readonly byte[] s_playerSetup = { 0xD1, 0x06, 0x48, 0x00 };

        /// <summary>The square from the program's call, false where the call is not found or not unique.</summary>
        public static bool TryRead(byte[] program, out int x, out int y)
        {
            x = 0;
            y = 0;

            int found = -1;

            for (int i = 0; i + 14 <= program.Length; i++)
            {
                if (program[i] != 0x6A || program[i + 1] != 0x01 || program[i + 2] != 0x6A || program[i + 4] != 0x6A
                    || program[i + 6] != 0x9A || program[i + 11] != 0x83 || program[i + 12] != 0xC4 || program[i + 13] != 0x06
                    || program[i + 7] != s_playerSetup[0] || program[i + 8] != s_playerSetup[1]
                    || program[i + 9] != s_playerSetup[2] || program[i + 10] != s_playerSetup[3])
                    continue;

                // A second call of the same shape: no telling which is the start.
                if (found >= 0)
                    return false;

                found = i;
            }

            if (found < 0)
                return false;

            y = program[found + 3];
            x = program[found + 5];

            // A level is 64 by 64 squares; a push of more is no square.
            return x < 64 && y < 64;
        }

        /// <summary>
        /// THE HEIGHT A NEW CHARACTER STANDS AT: player_setup puts the player on the square's floor, z = hgt_val[height]
        /// - 0x40 a step, but 0 for the heights 14 and 15 (a possible bug of the original, Exhumed motion-findings;
        /// no open square of the shipped levels has them, kept as the original) - and half a step more on a slope
        /// (tile_walls & 0x20, the types 6 to 9). In eighths of a z step, as PLAYER.DAT's 0x58 holds it; the
        /// original's 32/2 (height 12, open) gives 0x300.
        /// </summary>
        public static int HeightOnTile(int floorHeight, int tileType)
        {
            int z = floorHeight >= 0 && floorHeight <= 13 ? floorHeight * 0x40 : 0;

            if (tileType >= 6 && tileType <= 9)
                z += 0x20;

            return z;
        }

        /// <summary>The first level's square in a LEV.ARK as the program reads it: its floor height and type (block 0,
        /// 64 by 64 words of 32 bits, the type in bits 0 to 3, the height in 4 to 7); false where the file is short.</summary>
        public static bool TryReadFirstLevelTile(byte[] levArk, int x, int y, out int floorHeight, out int tileType)
        {
            floorHeight = 0;
            tileType = 0;

            if (levArk.Length < 6 || x < 0 || y < 0 || x >= 64 || y >= 64)
                return false;

            long block = levArk[2] | (levArk[3] << 8) | (levArk[4] << 16) | ((long)levArk[5] << 24);
            long at = block + (((y * 64) + x) * 4);

            if (at + 4 > levArk.Length)
                return false;

            tileType = levArk[at] & 0x0F;
            floorHeight = (levArk[at] >> 4) & 0x0F;

            return true;
        }
    }
}
