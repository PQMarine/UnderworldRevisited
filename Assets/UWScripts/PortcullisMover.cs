using UnityEngine;
using UWDataImport.UWData;

/// <summary>
/// Portcullis (326, 0x0146) does not open like a normal door by swinging, according to game knowledge (not docs), but
/// is pulled vertically up into the ceiling. The view of the grate: it rises as far as the core's motion has it open
/// (UWDoorLeafView; UWDoorMotion.Portcullis measures in this lift since phase D step W9, 2026-12-02).
///
/// A raised grate has no player collision. With the portcullis this matters especially - even fully raised it still
/// reaches into the player capsule (lift is 90% of its own height, see UWObjectSpawner.fSpawnPortcullis), so with
/// collision you could not get through at all (reported per user, 2026-08-28: "But I can't get through portcullises").
/// Opening takes the collision away at once, closing brings it back only when the grate is down (per user on the
/// original, 2026-09-19); a grate does not come down onto the player (CONFIRMED by the user in game for the bounce
/// itself, 2026-09-19).
/// </summary>
public class PortcullisMover : UWDoorLeafView
{
    /// <summary>Distance the grate travels upwards when opening (90% of the grate's own height, see
    /// UWObjectSpawner.fSpawnPortcullis) - set on creation; the core's motion counts in parts of it.</summary>
    public float LiftHeight { get; set; }

    private Vector3 mvClosedPosition;

    protected override void RememberClosedPose()
    {
        mvClosedPosition = transform.position;
    }

    /// <summary>The core's motion counts the grate's lift in parts of it (UWDoorMotion.Portcullis, phase G step G-f1c); the
    /// picture rises by its own height's part.</summary>
    protected override void ShowOpenChange(float pfChange)
    {
        transform.Translate(0f, pfChange * LiftHeight, 0f, Space.World);
    }

    /// <summary>A grate that is down stands exactly where it started, as a shut door does (DoorMover.ShowShut).</summary>
    protected override void ShowShut()
    {
        transform.position = mvClosedPosition;
    }

    protected override int StartSound => UWSoundEffectId.Portcullis;

    /// <summary>The grate has come to rest down: the second game's own sound for a portcullis, the first game's door
    /// sound (UWSoundEffectId.DoorShut).</summary>
    protected override int ShutSound => UWGameSession.Current.Game.Sound.PortcullisShutSound;
}
