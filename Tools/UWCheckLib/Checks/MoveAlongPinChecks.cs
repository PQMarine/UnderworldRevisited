using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// MOVE_ALONG, PINNED: the shared step (UWAreaSpellRules.MoveAlong) for every heading of 256 at the
    /// distances 1 to 10, kept per distance in Pins/move-along.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckMoveAlongPin(CheckContext context)
        {
            Check.Group("move_along (the death gem's step and the area's)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int distance = 1; distance <= 10; distance++)
            {
                StringBuilder area = new StringBuilder();

                for (int heading = 0; heading < 256; heading++)
                {
                    UWTilePos at = UWAreaSpellRules.MoveAlong(new UWTilePos(32, 32), heading, distance);

                    area.Append(at.X - 32).Append(',').Append(at.Y - 32).Append(' ');
                }

                now["area distance " + distance.ToString("D2")] = area.ToString().TrimEnd();
            }

            ComparePins(context, "move-along.txt", "move along", now, key => key.Substring(0, key.IndexOf(' ')));
        }
    }
}
