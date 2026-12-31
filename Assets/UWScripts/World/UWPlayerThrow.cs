using UnderworldRevisited.Uw1;
using UnityEngine;
using UWDataImport;
using UWDataImport.UWData;

namespace UnderworldRevisited.World
{
    /// <summary>
    /// THE POINTER IN THE VIEW WINDOW AND THE MISSILE'S AIM FROM IT (InitPlayerProjectilesValues_seg025_D, player_settr): the
    /// screen's pointer mapped onto the original's view window - X from the left, Y from the BOTTOM - and the aim of a missile
    /// of the player from there, the throw and the spell projectile alike. The drop and the throw themselves are the session's
    /// hand (UWSessionHand.DropOrThrow, after DropOrThrowByPlayer_seg025_355 of the original).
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
        public static void GetPointerInView(UWGameUI gameUi, Vector2 mousePos, out int x, out int y)
        {
            int pixelX = Mathf.Min(Mathf.FloorToInt(gameUi.ClassicScreen.GetHorizontalFractionInGameArea(mousePos) * HoleWidthPixels),
                HoleWidthPixels - 1);
            int pixelY = Mathf.Min(Mathf.FloorToInt(gameUi.ClassicScreen.GetVerticalFractionInGameArea(mousePos) * HoleHeightPixels),
                HoleHeightPixels - 1);

            x = Mathf.Clamp(pixelX + HoleLeftInWindow, 0, ViewMaxX);
            y = Mathf.Clamp(pixelY + HoleBottomInWindow, 0, ViewMaxY);
        }

        /// <summary>
        /// The pointer in the view window's coordinates when the whole screen is the view (modern
        /// scheme): the screen's width and height stretched over the window's X 0 to 0xAC and Y 0 to
        /// 0x71 from the bottom.
        /// </summary>
        public static void GetPointerInFullScreenView(Vector2 mousePos, out int x, out int y)
        {
            float fractionX = Screen.width > 0 ? Mathf.Clamp01(mousePos.x / Screen.width) : 0.5f;
            float fractionY = Screen.height > 0 ? Mathf.Clamp01(mousePos.y / Screen.height) : 0.5f;

            x = Mathf.Clamp(Mathf.FloorToInt(fractionX * (ViewMaxX + 1)), 0, ViewMaxX);
            y = Mathf.Clamp(Mathf.FloorToInt(fractionY * (ViewMaxY + 1)), 0, ViewMaxY);
        }

        /// <summary>
        /// Where a missile of the player goes, from the pointer in view window coordinates
        /// (GetPointerInView) - the throw and the spell projectile alike: the original computes
        /// both in the same routine (InitPlayerProjectilesValues_seg025_D, called from
        /// DropOrThrowByPlayer_seg025_355 and ProjectileSpell_seg025_2B1).
        /// heading is absolute, in 256ths of the circle, 0 north clockwise; pitch is the
        /// missile pitch, positive up, clamped to the five-bit field.
        /// </summary>
        public static void GetMissileAim(UWGameSession session, int x, int y, out int heading, out int pitch)
        {
            // The core's aim from the motion core's yaw and the look's pitch, so the shake and
            // the swimmer's view do not move the aim.
            session.PlayerRangedRules.AimOfSessionPlayer(x, y, UWPlayerRangedRules.ViewCentreX, UWPlayerRangedRules.ViewCentreY,
                out heading, out pitch);
        }

        /// <summary>GetMissileAim from the pointer in the second game's window (player_settr, the same routine
        /// over another window, UWClassicLayoutUw2.MissileAim).</summary>
        public static void GetMissileAimUw2(UWGameSession session, int x, int y, out int heading, out int pitch)
        {
            session.PlayerRangedRules.AimOfSessionPlayer(x, y, UWClassicLayoutUw2.MissileAim.CentreX, UWClassicLayoutUw2.MissileAim.CentreY,
                out heading, out pitch);
        }
    }
}
