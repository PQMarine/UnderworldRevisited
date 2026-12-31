using System.Collections.Generic;
using System.Text;
using UWDataImport.UWData;

namespace UnderworldRevisited.Tools
{
    /// <summary>
    /// THE COMPASS'S TURN, PINNED: UWCompassTurn, both
    /// games' adjust_compass, shared by the first game's UWHudCompass and the second game's UWHudCompassUw2.Update.
    /// From every shown step to every goal, twelve updates of a tenth of a second at the
    /// classic step time (64/256 s), the steps shown, kept per start in Pins/compass-turn.txt.
    /// </summary>
    public sealed partial class SelfChecks
    {
        private static void CheckCompassTurnPin(CheckContext context)
        {
            Check.Group("The compass's turn (adjust_compass, both games)");

            SortedDictionary<string, string> now = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

            for (int start = 0; start < UWCompassTurn.Steps; start++)
            {
                StringBuilder text = new StringBuilder();

                for (int goal = 0; goal < UWCompassTurn.Steps; goal++)
                {
                    UWCompassTurn turn = new UWCompassTurn();

                    turn.Advance(start, 0f, UWClassicLayout.Compass.StepSeconds);

                    for (int tick = 0; tick < 12; tick++)
                        text.Append(turn.Advance(goal, 0.1f, UWClassicLayout.Compass.StepSeconds).ToString("X"));

                    text.Append(' ');
                }

                now["start " + start.ToString("D2")] = text.ToString().TrimEnd();
            }

            Check.Bool("the classic step times agree", UWClassicLayout.Compass.StepSeconds == UWClassicLayoutUw2.Compass.StepSeconds, true);

            ComparePins(context, "compass-turn.txt", "compass turn", now, key => key.Substring(0, key.IndexOf(' ')));
        }
    }
}
