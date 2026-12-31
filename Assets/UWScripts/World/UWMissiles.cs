using UnityEngine;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE MISSILES' AIM FROM THE ENGINE'S DIRECTION. What the flying objects do in the game is the core's UWMissileWorld, the
    /// session's (UWSessionWorld.Motion.Missiles); its pictures are the motion's port's (UWMotionPort). Only the aim from a
    /// ray of the engine and the boulder's spot are here.
    /// </summary>
    public static class UWMissiles
    {
        /// <summary>The boulder of the quake (UWMissileWorld.BoulderSpawnZPos).</summary>
        public const int BoulderSpawnZPos = UWMissileWorld.BoulderSpawnZPos;

        public const int BoulderSubTile = UWMissileWorld.BoulderSubTile;

        /// <summary>The heading (1/256 of a turn, 0 north) and the pitch of a missile flying along a direction at this speed
        /// byte: the pitch is the vertical part in units of 64 against the horizontal speed byte * 0x2F
        /// (UWPlayerThrow.GetMissileAim the other way round). The heading ROUNDS and is not
        /// UWHeadings.DegreesToHeadingByte on purpose: that one truncates the player's yaw as the original shifts its facing,
        /// while the original derives these headings from its arctangent table, not from the player.</summary>
        public static void AimFromDirection(Vector3 direction, int speedByte, out int heading, out int pitch)
        {
            float horizontal = Mathf.Sqrt((direction.x * direction.x) + (direction.z * direction.z));

            heading = horizontal > 0.0001f
                ? Mathf.RoundToInt(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg * 256f / 360f) & 0xFF
                : 0;

            if (horizontal > 0.0001f)
                pitch = Mathf.RoundToInt(direction.y / horizontal * speedByte * 0x2F / 64f);
            else
                pitch = direction.y > 0f ? 15 : -16;

            pitch = Mathf.Clamp(pitch, -16, 15);
        }
    }
}
