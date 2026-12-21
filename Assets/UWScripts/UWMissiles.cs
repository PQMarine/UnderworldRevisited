using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// THE MISSILES' AIM FROM THE ENGINE'S DIRECTION. What the flying objects do in the game is the core's UWMissileWorld, the
/// session's since cleanup plan 2 phase G step G-f3b (2026-12-19; UWSessionWorld.Motion.Missiles); its picture and the scene
/// it asks are UWMotionHost's. Until G-f3b this class was the missiles' host (IUWMissileWorldHost) with the launches' entry
/// points for their callers; only the aim from a ray of the engine and the boulder's spot stay here.
/// </summary>
public static class UWMissiles
{
    /// <summary>The boulder of the quake (UWMissileWorld.BoulderSpawnZPos).</summary>
    public const int BoulderSpawnZPos = UWMissileWorld.BoulderSpawnZPos;

    public const int BoulderSubTile = UWMissileWorld.BoulderSubTile;

    /// <summary>The session's missiles (UWSessionWorld.Motion.Missiles); null before the first level's build.</summary>
    public static UWMissileWorld Session
    {
        get
        {
            UWSessionMotion lOMotion = UWMotionHost.Motion;

            return lOMotion != null ? lOMotion.Missiles : null;
        }
    }

    /// <summary>The heading (1/256 of a turn, 0 north) and the pitch of a missile flying along a direction at this speed
    /// byte: the pitch is the vertical part in units of 64 against the horizontal speed byte * 0x2F
    /// (UWPlayerThrow.GetMissileDirection the other way round). The heading ROUNDS and is not
    /// UWHeadings.DegreesToHeadingByte on purpose: that one truncates the player's yaw as the original shifts its facing,
    /// while the original derives these headings from its arctangent table, not from the player (decision 23 of the
    /// cleanup plan, 2026-10-12).</summary>
    public static void AimFromDirection(Vector3 pODirection, int piSpeedByte, out int piHeading, out int piPitch)
    {
        float lfHorizontal = Mathf.Sqrt((pODirection.x * pODirection.x) + (pODirection.z * pODirection.z));

        piHeading = lfHorizontal > 0.0001f
            ? Mathf.RoundToInt(Mathf.Atan2(pODirection.x, pODirection.z) * Mathf.Rad2Deg * 256f / 360f) & 0xFF
            : 0;

        if (lfHorizontal > 0.0001f)
            piPitch = Mathf.RoundToInt(pODirection.y / lfHorizontal * piSpeedByte * 0x2F / 64f);
        else
            piPitch = pODirection.y > 0f ? 15 : -16;

        piPitch = Mathf.Clamp(piPitch, -16, 15);
    }
}
