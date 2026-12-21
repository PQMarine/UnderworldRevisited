using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;
using UnderworldRevisited.Build;

/// <summary>
/// THE POINTER IN THE VIEW WINDOW AND THE MISSILE'S AIM FROM IT (InitPlayerProjectilesValues_seg025_D, player_settr): the
/// screen's pointer mapped onto the original's view window - X from the left, Y from the BOTTOM - and the aim of a missile
/// of the player from there, the throw and the spell projectile alike. The drop and the throw themselves are the session's
/// hand since cleanup plan 2 phase G step G-f3e-1 (2026-12-19, UWSessionHand.DropOrThrow; this class carried the first
/// game's sequence until then, DropOrThrowByPlayer_seg025_355).
/// </summary>
public static class UWPlayerThrow
{
    /// <summary>Size of the view window in the original's pointer coordinates, after
    /// clamping: X 0 to 0xAC, Y 0 to 0x71 (InitPlayerProjectilesValues_seg025_D).</summary>
    private const int ViewMaxX = 0xAC;

    private const int ViewMaxY = 0x71;

    /// <summary>
    /// Offsets UW.EXE subtracts from the screen pointer: 0x34 horizontally, 0x43 vertically
    /// (counted from the bottom of the 320x200 screen).
    ///
    /// Our view hole was measured at X 50-225 and Y 17-137 from the top (UWGameUI), i.e. 176
    /// by 121 pixels. Its left edge is therefore X = 50 - 52 = -2, its bottom edge
    /// Y = (200 - 137) - 67 = -4. Both clamp to zero, so the corners of the hole are the
    /// corners of the original's window.
    /// </summary>
    private const int HoleWidthPixels = 176;

    private const int HoleHeightPixels = 121;

    private const int HoleLeftInWindow = -2;

    private const int HoleBottomInWindow = -4;

    /// <summary>
    /// The pointer in the original's view window coordinates: X 0 to 172 from the left,
    /// Y 0 to 113 from the BOTTOM.
    /// </summary>
    public static void GetPointerInView(UWGameUI pOGameUi, Vector2 pOMousePos, out int piX, out int piY)
    {
        int liPixelX = Mathf.Min(Mathf.FloorToInt(pOGameUi.ClassicScreen.GetHorizontalFractionInGameArea(pOMousePos) * HoleWidthPixels),
            HoleWidthPixels - 1);
        int liPixelY = Mathf.Min(Mathf.FloorToInt(pOGameUi.ClassicScreen.GetVerticalFractionInGameArea(pOMousePos) * HoleHeightPixels),
            HoleHeightPixels - 1);

        piX = Mathf.Clamp(liPixelX + HoleLeftInWindow, 0, ViewMaxX);
        piY = Mathf.Clamp(liPixelY + HoleBottomInWindow, 0, ViewMaxY);
    }

    /// <summary>
    /// The pointer in the view window's coordinates when the whole screen is the view (modern
    /// scheme): the screen's width and height stretched over the window's X 0 to 0xAC and Y 0 to
    /// 0x71 from the bottom.
    /// </summary>
    public static void GetPointerInFullScreenView(Vector2 pOMousePos, out int piX, out int piY)
    {
        float lfX = Screen.width > 0 ? Mathf.Clamp01(pOMousePos.x / Screen.width) : 0.5f;
        float lfY = Screen.height > 0 ? Mathf.Clamp01(pOMousePos.y / Screen.height) : 0.5f;

        piX = Mathf.Clamp(Mathf.FloorToInt(lfX * (ViewMaxX + 1)), 0, ViewMaxX);
        piY = Mathf.Clamp(Mathf.FloorToInt(lfY * (ViewMaxY + 1)), 0, ViewMaxY);
    }

    /// <summary>
    /// Where a missile of the player goes, from the pointer in view window coordinates
    /// (GetPointerInView) - the throw and the spell projectile alike: the original computes
    /// both in the same routine (InitPlayerProjectilesValues_seg025_D, called from
    /// DropOrThrowByPlayer_seg025_355 and ProjectileSpell_seg025_2B1).
    /// piHeading is absolute, in 256ths of the circle, 0 north clockwise; piPitch is the
    /// missile pitch, positive up, clamped to the five-bit field.
    /// </summary>
    public static void GetMissileAim(int piX, int piY, out int piHeading, out int piPitch)
    {
        // The core's (UWPlayerRangedRules.AimFromPointer) from the motion core's yaw and the look's pitch since cleanup
        // plan 2 phase G step G-b5 (2026-12-18, D121 (b)); from the main camera's angles until then, so the shake and
        // the swimmer's view moved the aim.
        UWPlayerRangedRules.AimOfSessionPlayer(piX, piY, UWPlayerRangedRules.ViewCentreX, UWPlayerRangedRules.ViewCentreY,
            out piHeading, out piPitch);
    }

    /// <summary>GetMissileAim from the pointer in the second game's window (player_settr, the same routine
    /// over another window, UWClassicLayoutUw2.MissileAim).</summary>
    public static void GetMissileAimUw2(int piX, int piY, out int piHeading, out int piPitch)
    {
        UWPlayerRangedRules.AimOfSessionPlayer(piX, piY, UWClassicLayoutUw2.MissileAim.CentreX, UWClassicLayoutUw2.MissileAim.CentreY,
            out piHeading, out piPitch);
    }

    /// <summary>
    /// The camera pitch as the original's 16 bit angle, positive is up. ROUNDED to the unit since 2026-12-04: the
    /// camera gives an angle back a hair short - three steps down of the classic look, 16.875 degrees, as 16.874998 -
    /// and the truncation this had made 0xBFF of the original's 0xC00, of which the aim's part (a 0x300th) is 3 and
    /// not 4. Found by the smoke run's measure of cleanup plan 2, phase E step E2c; the smoke step 'throw aim'
    /// checks every step of the classic look. The same trap as the yaw's (UWHeadings.DegreesToAngleUnits).
    /// </summary>
    public static int GetOriginalCameraPitch(Transform pOCamera)
    {
        float lfPitch = pOCamera.eulerAngles.x;

        if (lfPitch > 180f)
            lfPitch -= 360f;

        return -Mathf.RoundToInt(lfPitch * UWWorldScale.FullCircleUnits / 360f);
    }
}
