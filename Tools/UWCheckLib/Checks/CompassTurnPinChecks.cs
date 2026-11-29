using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE COMPASS'S TURN, PINNED (cleanup plan 2 phase B step 11, its sixteenth cluster, 2026-11-29): UWCompassTurn, both
    /// games' adjust_compass since the first game's UWHudCompass and the second game's UWGameScreenUw2.fUpdateCompass gave
    /// up their copies of the same loop. From every shown step to every goal, twelve updates of a tenth of a second at the
    /// classic step time (64/256 s), the steps shown, kept per start in Pins/compass-turn.txt.
    /// </summary>
    public static partial class SelfChecks
    {
        private static void fCheckCompassTurnPin(CheckContext pOContext)
        {
            Check.Group("The compass's turn (adjust_compass, both games)");

            SortedDictionary<string, string> lONow = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int liStart = 0; liStart < UWCompassTurn.Steps; liStart++)
            {
                StringBuilder lOText = new StringBuilder();

                for (int liGoal = 0; liGoal < UWCompassTurn.Steps; liGoal++)
                {
                    UWCompassTurn lOTurn = new UWCompassTurn();

                    lOTurn.Advance(liStart, 0f, UWClassicLayout.Compass.StepSeconds);

                    for (int liTick = 0; liTick < 12; liTick++)
                        lOText.Append(lOTurn.Advance(liGoal, 0.1f, UWClassicLayout.Compass.StepSeconds).ToString("X"));

                    lOText.Append(' ');
                }

                lONow["start " + liStart.ToString("D2")] = lOText.ToString().TrimEnd();
            }

            Check.Bool("the classic step times agree", UWClassicLayout.Compass.StepSeconds == UWClassicLayoutUw2.Compass.StepSeconds, true);

            fComparePins(pOContext, "compass-turn.txt", "compass turn", lONow, psKey => psKey.Substring(0, psKey.IndexOf(' ')));
        }
    }
}
