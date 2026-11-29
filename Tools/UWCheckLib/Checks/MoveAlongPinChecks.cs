using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// MOVE_ALONG, PINNED (cleanup plan 2 phase B step 11, its twelfth cluster, 2026-11-29): the shared step (UWAreaSpellRules.MoveAlong; the
    /// second game's death gem had a copy in floating point, UWDeathRulesUw2.MoveAlong, the same for every heading) for every heading of 256 at the
    /// distances 1 to 10, kept per distance in Pins/move-along.txt. Recorded with both before the second game's copy went.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckMoveAlongPin(CheckContext pOContext)
        {
            Check.Group("move_along (the death gem's step and the area's)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int liDistance = 1; liDistance <= 10; liDistance++)
            {
                StringBuilder lOArea = new StringBuilder();

                for (int liHeading = 0; liHeading < 256; liHeading++)
                {
                    UWTilePos lOAt = UWAreaSpellRules.MoveAlong(new UWTilePos(32, 32), liHeading, liDistance);

                    lOArea.Append(lOAt.X - 32).Append(',').Append(lOAt.Y - 32).Append(' ');
                }

                lONow["area distance " + liDistance.ToString("D2")] = lOArea.ToString().TrimEnd();
            }

            fComparePins(pOContext, "move-along.txt", "move along", lONow, psKey => psKey.Substring(0, psKey.IndexOf(' ')));
        }
    }
}
