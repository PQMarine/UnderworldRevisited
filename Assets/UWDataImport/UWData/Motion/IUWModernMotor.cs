#nullable enable

using System;

namespace UWDataImport.UWData
{
    /// <summary>
    /// THE MODERN MOTOR AS THE RULES SEE IT: the modern motion's character motor is float by design and has no
    /// original behind it, so every engine keeps its own and a C++ twin mirrors only the rules. UWPlayerMotion drives
    /// it through this interface; the motion world makes one (IUWMotionWorld.CreateModernMotor), UWCharacterMotor is
    /// ours - listed with the engine's own parts in Core/UWUiModels.txt, outside Core/Rules/UWRules.csproj.
    /// </summary>
    public interface IUWModernMotor
    {
        /// <summary>The position in tiles (X, Y) and in height units (Zf).</summary>
        double X { get; }

        double Y { get; }

        double Zf { get; }

        /// <summary>The speed per tick: across in tiles, up in height units.</summary>
        double Vx { get; set; }

        double Vy { get; set; }

        double Vz { get; set; }

        /// <summary>The fall's pull per tick (0 before a jump or a fall).</summary>
        double Gravity { get; set; }

        bool Grounded { get; }

        /// <summary>The bounce off walls (an elasticity, -1 slides along them).</summary>
        int WallBounce { get; set; }

        bool HoldAtLedges { get; set; }

        bool NoFall { get; set; }

        bool OnObject { get; }

        int GroundTerrain { get; }

        double LandedVz { get; }

        double WallImpact { get; }

        bool Touched { get; }

        int Height { get; set; }

        /// <summary>Whether the motor lets a body through (UWCreaturePass).</summary>
        Func<int, UWMotionBody, bool>? PassesThrough { get; set; }

        void Place(double x, double y, double z);

        void Jump(double vz, double gravity);

        bool Advance(double ticks);

        void DropSpeedIntoContacts();

        /// <summary>How far the body is clear of the world (below zero: it overlaps).</summary>
        double Clearance();

        bool TryStand(double x, double y, bool mayDrop, out double ground, out bool onObject, out int terrain);
    }

    /// <summary>The modern motor's numbers the rules share with it.</summary>
    public static class UWModernMotors
    {
        /// <summary>The fall's pull when the motor has none yet (UWCharacterMotor.FallGravity).</summary>
        public const int FallGravity = -4;
    }
}
