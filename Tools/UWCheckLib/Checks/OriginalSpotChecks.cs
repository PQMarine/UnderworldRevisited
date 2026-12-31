using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    public sealed partial class SelfChecks
    {
        /// <summary>
        /// MODERN'S PLACE AS THE ORIGINAL ACCEPTS IT (UWPlayerMotion.OriginalSpot): gog:SAVE3
        /// puts the player at fine 66/25 of a tile whose south neighbour is a diagonal open to the
        /// north-east and whose west neighbour is rock. The original's box of radius 2 reaches into the diagonal's
        /// closed half there and the player is stuck; Modern's round body is not.
        /// </summary>
        private void CheckOriginalSpot(DataImport data)
        {
            Check.Group("Modern's place as the original accepts it (UWPlayerMotion.OriginalSpot)");

            FakeMotionWorld world = new FakeMotionWorld(_context);

            // The corner of level 10 at 29/30, moved to 10/10: rock to the west, the diagonal (type 4) to the south.
            world.Type[9, 10] = 0;
            world.Type[10, 9] = 4;

            UWPlayerMotion player = MakeModernPlayer(world, data, 10, 10);
            int z = player.Params.Z;

            player.PlaceAt((10 << 8) | 66, (10 << 8) | 25, z, 0);

            bool found = player.OriginalSpot(out int x, out int y, out int spotZ);
            int dx = ((x & 0xFF) - 66) / 0x20;
            int dy = ((y & 0xFF) - 25) / 0x20;

            ExpectBool("original spot: the saved corner does not pass, a place is found", found && (x != ((10 << 8) | 66) || y != ((10 << 8) | 25)), true);
            ExpectBool("original spot: the shift is whole eighths, at most two, in the same tile",
                (x >> 8) == 10 && (y >> 8) == 10 && ((x & 0xFF) - 66) % 0x20 == 0 && ((y & 0xFF) - 25) % 0x20 == 0
                && (dx * dx) + (dy * dy) <= 4, true);
            ExpectBool("original spot: the height stays on this floor", spotZ == z, true);

            player.PlaceAt(x, y, spotZ, 0);
            player.OriginalSpot(out int againX, out int againY, out int _);

            ExpectBool("original spot: the place found passes itself", againX == x && againY == y, true);

            player.PlaceAt((10 << 8) | 0x80, (10 << 8) | 0x80, z, 0);
            player.OriginalSpot(out int centreX, out int centreY, out int _);

            ExpectBool("original spot: the middle of the tile stays", centreX == ((10 << 8) | 0x80) && centreY == ((10 << 8) | 0x80), true);

            player.PlaceAt((10 << 8) | 66, (10 << 8) | 25, z, 0);

            ExpectBool("original spot: leaving Modern moves the player there", player.MoveToOriginalSpot()
                && (player.Params.X & 0xFFFF) == x && (player.Params.Y & 0xFFFF) == y, true);
        }
    }
}
