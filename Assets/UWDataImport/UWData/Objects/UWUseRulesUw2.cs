#nullable enable

namespace UWDataImport.UWData
{
    /// <summary>
    /// USING THINGS IN THE SECOND GAME'S WORLD: the parts of UseRect (uw2
    /// obj/USEITEMS.C) on the wall's things - the switches (minor 3, 0x170-0x17F) flip, the lever (0x161) and the switch
    /// picture (0x162) step their flags through 0 to 7 - and UseObj's checkTrap with mode 4 after the use (OBJUSE.C).
    /// Doors, the bed and the rest stay on the Unity side (UWWorldViewUw2); the chest dumped out in the world (UseCont,
    /// DumpTheBag) is not built yet.
    /// </summary>
    public sealed class UWUseRulesUw2
    {
        private readonly UWGameSession _session;

        /// <summary>The rules of one game session (UWGameSession.UseRulesUw2).</summary>
        public UWUseRulesUw2(UWGameSession session)
        {
            _session = session;
        }

        /// <summary>The lever of eight positions (minor 2, index 1).</summary>
        public const int LeverId = 0x161;

        /// <summary>The switch picture (minor 2, index 2), stepped as the lever.</summary>
        public const int SwitchPictureId = 0x162;

        private const int SwitchClassMask = 0x1F0;

        private const int SwitchClassBase = 0x170;

        /// <summary>flip_switch's state that always flips (UseRect's minor 3).</summary>
        private const int AlwaysFlip = 3;

        /// <summary>A thing UseRect moves: a switch, the lever or the switch picture.</summary>
        public static bool IsWallControl(UWObject obj)
        {
            return obj != null && ((obj.ID & SwitchClassMask) == SwitchClassBase || obj.ID == LeverId || obj.ID == SwitchPictureId);
        }

        /// <summary>
        /// UseRect on a wall control, then UseObj's checkTrap(who, obj, 4) with the same host: a switch flips (flip_switch
        /// with 3, its click; the record flips, the picture follows through IUWTrapHost.WallControlMoved), the lever and the switch picture take
        /// (flags + 1) &amp; 7 in the record (UWObjectMechanics.StepLever), the picture after it (IUWTrapHost.WallControlMoved).
        /// False when the thing is none of them.
        /// </summary>
        public bool UseWallControl(UWObject obj, IUWTrapHost? host)
        {
            if (!IsWallControl(obj) || host == null)
                return false;

            if ((obj.ID & SwitchClassMask) == SwitchClassBase)
                _session.TrapRulesUw2.FlipSwitch(obj, AlwaysFlip, host);
            else
            {
                UWObjectMechanics.StepLever(obj);
                host.WallControlMoved(obj);

                _session.TrapLog.Detail = string.Format("-> 0x{0:X} flags {1}", obj.ID, obj.Flags);
            }

            _session.TrapRulesUw2.CheckTrap(obj, UWTrapRulesUw2.UseMode, obj.TileX, obj.TileY, host);

            return true;
        }
    }
}
