#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE VIEW'S PITCH, THE SESSION PLAYER'S: in the original's units, 0x10000 a circle, positive up - the original's own
    /// pitch of the player's view, kept in its data segment and never in the save, 0 after every start and load.
    ///
    /// THE ORIGINAL'S LOOK (chg_plyp, uw1 game/PLAYER.C): steps of 0x400 (5.625 degrees), up to four either way (0x1000);
    /// 1 one step down, 3 one step up, 2 straight again (StepTo). THE SECOND GAME'S SWING (special spells 3 and 4,
    /// chg_plyp(+-3), uw2 game/PLAYER.C:540): mvcheck tests a step of 0x400 the other way for anything but -1 (sys/UTIL.C:19),
    /// so the swing moves the pitch when one more step up would stay within the bound and may carry the view past the four
    /// steps; the next look key brings it back (Swing). THE MODERN SCHEME'S FREE LOOK is a convenience the original does not
    /// have: it writes its pitch in, rounded to a unit (Take).
    ///
    /// NOT WHAT IS DRAWN: the shake and the swimmer's view move the camera around it (UWPlayerLook draws it).
    /// </summary>
    public sealed class UWViewPitch
    {
        /// <summary>One step of the original's look, 0x400 of 0x10000 (5.625 degrees).</summary>
        public const int StepUnits = 0x400;

        /// <summary>The original's look goes four steps either way (0x1000).</summary>
        public const int MaxSteps = 4;

        /// <summary>The pitch, positive up.</summary>
        public int Units { get; private set; }

        /// <summary>The pitch in whole steps of the original's look, positive up (the modern scheme's free pitch rounded
        /// towards zero).</summary>
        public int Steps => Units / StepUnits;

        /// <summary>The look keys: stepsUp steps up (negative down), held to the four steps. Returns whether the pitch
        /// changed.</summary>
        public bool StepTo(int stepsUp)
        {
            int steps = stepsUp < -MaxSteps ? -MaxSteps : stepsUp > MaxSteps ? MaxSteps : stepsUp;
            int units = steps * StepUnits;

            if (units == Units)
                return false;

            Units = units;

            return true;
        }

        /// <summary>chg_plyp(steps) with mvcheck: steps steps (positive up) when one more step up stays within the four.
        /// Returns whether it moved. From the pitch's whole steps: a free pitch of the modern scheme swings by its own rule
        /// (UWPlayerLook.Swing).</summary>
        public bool Swing(int steps)
        {
            int currentSteps = Steps;

            if (currentSteps + 1 > MaxSteps)
                return false;

            Units = (currentSteps + steps) * StepUnits;

            return true;
        }

        /// <summary>The modern scheme's free look writes its pitch in (positive up).</summary>
        public void Take(int units)
        {
            Units = units;
        }

        /// <summary>Straight ahead (a start, a load, a change of the scheme, the scene's end).</summary>
        public void Reset()
        {
            Units = 0;
        }
    }
}
